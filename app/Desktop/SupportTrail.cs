using System.IO.Compression;
using System.Text.RegularExpressions;
namespace Tide;

// No free-form logging entry point. Never serialize Exception, OCR strings or the game window title.
internal enum Signal {
    Started,Closing,StartupError,UiError,Fatal,ThemeChanged,ThemeFailed,
    AttachedPC,AttachedWindow,Emulator,Detached,NoImage,CaptureFailed,ImportFailed,
    MapRead,StageRead,Uncertain,ManualRead,TabHelperFailed,Opened,PositionFailed,Hidden,
    NoteReadFailed,NoteWriteFailed,ReviewFailed,ReviewCancelled,CheckFailed,
    PackageRejected,UpdateFailed,Installed,UpdateStopped,ExportFailed
}
internal sealed class SupportTrail {
    internal static SupportTrail? Live;
    internal const int Limit=240;
    internal const string Pref="诊断偏好.json", Log="诊断日志.json";
    internal sealed record Event(long At,Signal Code,int Theme,int Kind,int Result,int Frame);
    readonly string pref,file;
    readonly object state=new(),disk=new();
    readonly List<Event> events=new();
    internal bool Enabled{get;private set;}
    internal volatile bool Unsaved;
    bool queued,dirty;
    public SupportTrail(string root){
        pref=Path.Combine(root,Pref);file=Path.Combine(root,Log);
        try {
            Enabled=!File.Exists(pref)||new FileInfo(pref).Length<64&&File.ReadAllText(pref).Trim()=="true";
            if(!File.Exists(file))return;
            if(new FileInfo(file).Length>128000){Unsaved=true;return;}
            var values=JsonSerializer.Deserialize<Event?[]>(File.ReadAllText(file));
            if(values==null)return;
            var now=Now();
            events.AddRange(values.OfType<Event>().Where(e=>Recent(e,now)&&Enum.IsDefined(typeof(Signal),e.Code)
                &&e.Theme is >=0 and <=4&&e.Kind is >=0 and <=10).OrderBy(e=>e.At).TakeLast(Limit));
            if(events.Count!=values.Length){if(events.Count==0)Atomic(file,"[]");else{dirty=true;Flush();}}
        }catch(Exception){Unsaved=true;}
    }
    static long Now()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    static bool Recent(Event e,long now)=>e.At<=now&&e.At>now-7*86400;
    static int Topic(string key)=>key switch{"sami"=>1,"sarkaz"=>2,"blackflow"=>3,"sui"=>4,_=>0};
    static readonly string[] Themes={"应用","萨米","萨卡兹","黑流树海","界园"};
    static readonly string[] Errors={"","文件权限","文件不存在","内容异常","磁盘读写","网络","超时","数据库","数据解析","操作无效","其他异常"};
    static int Kind(Exception? e)=>e switch{
        null=>0,UnauthorizedAccessException=>1,FileNotFoundException=>2,InvalidDataException=>3,
        IOException=>4,System.Net.Http.HttpRequestException=>5,TimeoutException=>6,
        Microsoft.Data.Sqlite.SqliteException=>7,JsonException=>8,InvalidOperationException=>9,_=>10};
    static int Frame(Exception? ex){
        if(ex!=null)try{
            foreach(var item in new StackTrace(ex,false).GetFrames()){
                var method=item.GetMethod();
                if(method?.Module==typeof(Shell).Module)return method.MetadataToken;
            }
        }catch(Exception){}
        return 0;
    }
    static void Atomic(string target,string body){
        string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool mine=false;
        try{
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                mine=true;
                using var w=new StreamWriter(stream,new UTF8Encoding(false));w.Write(body);
            }
            File.Move(tmp,target,true);mine=false;
        }finally{if(mine)try{File.Delete(tmp);}catch(Exception){}}
    }
    internal bool SetEnabled(bool value){
        lock(disk)try{
            Atomic(pref,value?"true":"false");
            lock(state)Enabled=value;
            return true;
        }catch(Exception){
            // Honor the local pause even on read-only media. Never imply it was saved.
            if(!value)lock(state)Enabled=false;
            return false;
        }
    }
    internal bool Clear(){
        lock(disk)lock(state){
            events.Clear();dirty=false;
            try{File.Delete(file);Unsaved=false;return true;}catch(Exception){Unsaved=true;return false;}
        }
    }
    internal void Mark(Signal code,string topic="",Exception? error=null){
        try{
            if(!Enum.IsDefined(typeof(Signal),code))return;
            lock(state){
                if(!Enabled)return;
                var e=new Event(Now(),code,Topic(topic),Kind(error),error?.HResult??0,Frame(error));
                if(events.Count>0&&events[^1] is {} prev&&e.At>=prev.At&&e.At-prev.At<30&&(prev with{At=e.At})==e)return;
                events.RemoveAll(v=>!Recent(v,e.At));
                events.Add(e);
                if(events.Count>Limit)events.RemoveAt(0);
                dirty=true;
                if(queued)return;
                queued=true;
            }
            _=Task.Run(Flush);
        }catch(Exception){Unsaved=true;}
    }
    internal void Flush(){
        lock(disk){
            Event[] copy;
            lock(state){queued=false;if(!dirty)return;dirty=false;events.RemoveAll(v=>!Recent(v,Now()));copy=events.ToArray();}
            if(copy.Length==0)return;
            try{Atomic(file,JsonSerializer.Serialize(copy));Unsaved=false;}
            catch(Exception){lock(state)dirty=true;Unsaved=true;}
        }
    }
    internal Event[] Snapshot(string? topic=null){
        int selected=topic==null?0:Topic(topic);
        lock(state){long now=Now();return events.Where(e=>Recent(e,now)&&(topic==null||e.Theme==0||e.Theme==selected)).ToArray();}
    }
    static string Caption(Signal code)=>code switch{
        Signal.Started=>"启动",Signal.Closing=>"退出",Signal.StartupError=>"启动异常",Signal.UiError=>"界面异常",
        Signal.Fatal=>"程序异常退出",Signal.ThemeChanged=>"切换主题",Signal.ThemeFailed=>"主题加载失败",
        Signal.AttachedPC=>"连接官服",Signal.AttachedWindow=>"手选窗口",Signal.Emulator=>"模拟器裁边已应用",
        Signal.Detached=>"断开窗口",Signal.NoImage=>"窗口无画面",Signal.CaptureFailed=>"读取画面失败",Signal.ImportFailed=>"导入失败",
        Signal.MapRead=>"识别地图",Signal.StageRead=>"确认关卡",Signal.Uncertain=>"识别结果有歧义",Signal.ManualRead=>"手动识图",
        Signal.TabHelperFailed=>"快捷键辅助不可用",Signal.Opened=>"展开浮栏",Signal.PositionFailed=>"浮栏定位失败",Signal.Hidden=>"收起浮栏",
        Signal.NoteReadFailed=>"笔记读取失败",Signal.NoteWriteFailed=>"笔记保存失败",Signal.ReviewFailed=>"复盘失败",
        Signal.ReviewCancelled=>"复盘取消或超时",Signal.CheckFailed=>"检查更新失败",Signal.PackageRejected=>"更新校验失败",
        Signal.UpdateFailed=>"安装更新失败",Signal.Installed=>"安装到新目录",Signal.UpdateStopped=>"更新取消或超时",
        Signal.ExportFailed=>"诊断包写入失败",_=>"其他"};
    internal static string Render(Event[] rows)=>string.Join("\r\n",rows.Select(e=>{
        string time=DateTimeOffset.FromUnixTimeSeconds(e.At).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        string code=e.Kind==0?"":$" · {Errors[e.Kind]} 0x{e.Result:X8}";
        string frame=e.Frame==0?"":$" · 方法 0x{e.Frame:X8}";
        return $"{time}  {Themes[e.Theme]}  {Caption(e.Code)} [{e.Code}]{code}{frame}";
    }));
}
internal sealed record SupportReport(string Description,string LogText,string Script="",IssuePhoto? Photo=null){
    // A second guard for common secrets pasted into the manually entered description.
    // People must still review their free text before sharing.
    internal static string Clean(string content,int limit=3000){
        string input=content[..Math.Min(content.Length,limit)].Replace("\r\n","\n").Replace('\r','\n').Replace('\t',' ');
        // Strip hidden separators before matching, preserving Chinese punctuation and emoji.
        var line=new StringBuilder();
        foreach(var c in input.EnumerateRunes()){
            var category=Rune.GetUnicodeCategory(c);
            if(c.Value=='\n'||category is System.Globalization.UnicodeCategory.ParagraphSeparator or System.Globalization.UnicodeCategory.LineSeparator)line.Append('\n');
            else if(category is not (System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.Format))line.Append(c.ToString());
        }
        if(Regex.IsMatch(line.ToString(),@"(?i)-----BEGIN|PRIVATE KEY|openssh-key|ssh-(rsa|ed25519)"))return "[包含密钥标记，已隐藏整段内容]";
        string v=Regex.Replace(line.ToString(),@"(?i)(?:(?<![a-z0-9])(?:(?:[a-z0-9]{1,20}[_-]){0,4}(?:api[ _-]?key|cdk|token|password|passwd|secret|accesskey|authorization|bearer|cookie|sessdata|uid|openid|mobile|phone|e-?mail))(?![a-z])|密钥|口令|密码|验证码|手机号?|邮箱|账号|帐号|用户编号|游戏编号|兑换码)[ ""'：:=]+[^\n]*","[敏感字段已隐藏]");
        v=Regex.Replace(v,@"(?i)(?:https?://|file:/+|[A-Z]:[\\/]|\\\\|/(?:Users|home|mnt|storage)/)[^\n]*|[A-Za-z0-9_.+%-]+@[A-Za-z0-9.-]+|(?:sk-|gh[pousr]_|github_pat_)[A-Za-z0-9_-]{6,}|[A-Za-z0-9_-]{22,}|(?<!\d)\d{8,}(?!\d)","[已隐藏]");
        v=Regex.Replace(v,@"(?i)\b(?:\d{1,3}\.){3}\d{1,3}\b|(?<!\d)\+?\d{1,3}[ -]?\(?\d{3}\)?[ -]?\d{3}[ -]?\d{4}\b|(?<!\w)@[A-Za-z0-9-]+","[已隐藏]");
        return v.Trim().Replace("\n","\r\n");
    }
    internal string Text=>Description+(LogText.Length==0?"":"\r\n\r\n【诊断日志 · 本机时间】\r\n"+LogText)+(Script.Length==0?"":"\r\n\r\n【脚本 · 已过滤常见敏感字段】\r\n"+Script);
    internal void WriteZip(string path){
        string full=Path.GetFullPath(path);
        string tmp=Path.Combine(Path.GetDirectoryName(full)!,".bento-"+Guid.NewGuid().ToString("N")+".tmp");
        bool owned=false;
        try{
            using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                owned=true;
                using var zip=new ZipArchive(output,ZipArchiveMode.Create,false,Encoding.UTF8);
                void Add(string name,string text){
                    using var w=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));
                    w.Write(text);
                }
                Add("反馈说明.txt",Description);
                if(LogText.Length!=0)Add("诊断日志.txt",LogText);
                if(Script.Length!=0)Add("复现脚本.txt",Script);
                if(Photo!=null){using var image=zip.CreateEntry("截图.jpg").Open();image.Write(Photo.Bytes);}
            }
            File.Move(tmp,full,false);owned=false;
        }finally{
            if(owned)try{File.Delete(tmp);}catch(Exception){}
        }
    }
}
