using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Data.Sqlite;
namespace Tide;

// Only the publisher-approved desktop channel is enabled.
// Exact full or delta artifacts. Authorization never changes the trusted repository.
internal static partial class BentoReleases {
    internal static readonly string Repository="Rhitta122/Ceobe-Bento-Public";
    internal static readonly string MirrorResource="";
    internal static readonly string DomesticManifest="";
    internal static readonly string[] DownloadHosts=Array.Empty<string>();
    internal static readonly Version Current=new(typeof(Shell).Assembly.GetName().Version!.ToString(3));
    internal static readonly string[] Names={"GitHub","Mirror酱","国内备用源"};
    const long Max=1024L*1024*1024;
    internal record Build(Version Version,string Source,Uri? Url,long Bytes,string Digest){
        internal bool IsDelta {get;init;}
        internal long AssetId {get;init;}
        internal Build? Patch {get;init;}
        internal string Notes {get;init;}="";
    }
    internal static bool Ready(int channel)=>channel switch{
        0=>Regex.IsMatch(Repository,@"^[A-Za-z0-9_-]+/[\w.-]+$"),
        1=>Regex.IsMatch(MirrorResource,@"^[a-zA-Z0-9_-]+$"),
        2=>Uri.TryCreate(DomesticManifest,UriKind.Absolute,out var u)&&Secure(u),
        _=>false
    };
    static bool Secure(Uri u)=>u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&u.Fragment==""&&!u.IsLoopback&&u.HostNameType==UriHostNameType.Dns;
    static bool Allowed(Uri u,int channel){
        if(!Secure(u))return false;
        if(channel==0)return u.Host is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com";
        return DownloadHosts.Contains(u.IdnHost,StringComparer.OrdinalIgnoreCase)
            ||channel==2&&Ready(2)&&u.Host==new Uri(DomesticManifest).Host;
    }
    static void Ensure(bool ok){if(!ok)throw new InvalidDataException("版本、来源或完整性不符合要求。");}
    static string Str(JsonElement o,string k)=>o.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    static Version Stable(string name){
        Ensure(Regex.IsMatch(name,@"^v?(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})\z"));
        return Version.Parse(name.TrimStart('v'));
    }
    internal sealed class MirrorError : Exception {
        internal MirrorError(int code):base(code switch{
            7001=>"CDK 已过期。可更换 CDK 或切换来源。",
            7002=>"CDK 无效，请重新填写。",
            7003=>"今日镜像下载次数已用完，可切换来源或明天再试。",
            7004=>"CDK 不适用于此应用。请核对类型。",
            7005=>"该 CDK 已停用。请联系 Mirror酱。",
            8001=>"镜像尚无 Windows 稳定版，请切换来源。",
            _=>"镜像服务暂不可用，请切换来源。"
        }){}
    }
    internal static Build? Parse(string json,int source,string repo){
        using var doc=JsonDocument.Parse(json);
        JsonElement o=doc.RootElement;
        Ensure(source is >=0 and <=2);
        if(source==0)Ensure(!o.GetProperty("prerelease").GetBoolean()&&!o.GetProperty("draft").GetBoolean());
        if(source==1){
            var code=o.GetProperty("code").GetInt32();
            if(code!=0)throw new MirrorError(code);
            o=o.GetProperty("data");
        }
        var label=Str(o,source==0?"tag_name":"version_name");
        var version=Stable(label);
        if(version<=Current)return null;
        var release=o;
        if(source==0){
            o=o.GetProperty("assets").EnumerateArray().Single(e=>DesktopName(Str(e,"name"),version));
            string file=Str(o,"name");
            Ensure(Str(o,"state")=="uploaded");
            Ensure(Str(o,"digest").StartsWith("sha256:",StringComparison.Ordinal));
            var raw=new Uri(Str(o,"browser_download_url"));
            Ensure(raw.Host=="github.com"&&raw.Query==""&&Uri.UnescapeDataString(raw.AbsolutePath)==$"/{repo}/releases/download/{label}/{file}");
        }else{
            Ensure(Str(o,"update_type") is "" or "full");
            Ensure(Str(o,"channel") is "" or "stable");
            Ensure(Str(o,"arch") is "" or "amd64");
            Ensure(Str(o,"os") is "" or "windows");
        }
        string link=Str(o,source==0?"browser_download_url":"url");
        if(source==1&&link=="")return new(version,Names[1],null,0,"");
        var url=new Uri(link);
        Ensure(Allowed(url,source));
        var hash=source==0?Str(o,"digest")[7..]:Str(o,"sha256");
        var bytes=o.GetProperty(source==0?"size":"filesize").GetInt64();
        Ensure(Regex.IsMatch(hash,@"\A[a-fA-F0-9]{64}\z")&&bytes is >0 and <=Max);
        var full=new Build(version,Names[source],url,bytes,hash);
        return source==0?AttachDelta(full,release,o,repo):full;
    }
    static HttpClient Client(){
        var c=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){MaxResponseContentBufferSize=2000000};
        c.DefaultRequestHeaders.UserAgent.ParseAdd("CeobeBento/"+Current);return c;
    }
    internal static async Task<Build?> Check(int channel,string cdk,CancellationToken ct,Action<string>? installedNotice=null){
        Ensure(Ready(channel));
        string address=channel switch{
            0=>"",
            1=>$"https://mirrorchyan.com/api/resources/{MirrorResource}/latest?cdk={Uri.EscapeDataString(cdk)}&os=windows&arch=amd64&channel=stable&current_version=&user_agent=ceobe_bento",
            _=>DomesticManifest
        };
        using var http=Client();
        if(channel==0)return await GithubDesktop(http,ct,cdk,installedNotice).ConfigureAwait(false);
        using var response=await http.GetAsync(address,ct).ConfigureAwait(false);
        string json=await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if(channel==1&&!response.IsSuccessStatusCode){
            using var doc=JsonDocument.Parse(json);
            if(doc.RootElement.TryGetProperty("code",out var code)&&code.TryGetInt32(out var n))throw new MirrorError(n);
        }
        response.EnsureSuccessStatusCode();
        return Parse(json,channel,Repository);
    }
    internal static void Extract(Build build,Stream zip,string destination,CancellationToken ct){
        Ensure(build.Version>Current&&zip.Length==build.Bytes&&zip.Length<=Max);
        zip.Position=0;using var hash=SHA256.Create();
        Ensure(Convert.ToHexString(hash.ComputeHash(zip)).Equals(build.Digest,StringComparison.OrdinalIgnoreCase));
        zip.Position=0;
        using var archive=new ZipArchive(zip,ZipArchiveMode.Read,true);
        Ensure(archive.Entries.Count is >0 and <65000);
        string prefix="小刻的肉鸽便当-v"+build.Version+"/";
        if(archive.Entries.Any(x=>x.FullName=="Tide.exe"))prefix="";
        else if(build.IsDelta||archive.Entries.Any(x=>x.FullName=="Ceobe-Bento-v"+build.Version+"/Tide.exe"))prefix="Ceobe-Bento-v"+build.Version+"/";
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files=new List<(ZipArchiveEntry item,string dest)>();
        var home=Path.GetFullPath(destination)+Path.DirectorySeparatorChar;
        long total=0;
        foreach(var e in archive.Entries){
            ct.ThrowIfCancellationRequested();
            Ensure(e.FullName.StartsWith(prefix,StringComparison.Ordinal)&&((e.ExternalAttributes>>16)&0xf000)!=0xa000);
            string key=e.FullName[prefix.Length..];
            if(key=="")continue;
            Ensure(!key.Contains("//")&&(e.ExternalAttributes&(int)FileAttributes.ReparsePoint)==0);
            var parts=key.TrimEnd('/').Split('/');
            Ensure(parts.All(k=>k.Length is >0 and <241&&k==k.Trim()&&!k.EndsWith('.')&&k.IndexOfAny(Path.GetInvalidFileNameChars())<0
                &&!Regex.IsMatch(k,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)",RegexOptions.IgnoreCase)));
            Ensure(!Same(parts[0],UpdateSlots.Store)&&!parts[0].EndsWith("记录")&&!parts.Any(IsDiagnostic)&&!Preferences.Contains(parts[0],StringComparer.OrdinalIgnoreCase)&&!key.Contains('\\'));
            if(key.EndsWith('/'))continue;
            var full=Path.GetFullPath(Path.Combine(home,key));
            Ensure(full.StartsWith(home,StringComparison.OrdinalIgnoreCase)&&used.Add(key));
            total=checked(total+e.Length);Ensure(total<=Max*3&&e.Length<=Max);
            files.Add((e,full));
        }
        Ensure(build.IsDelta==used.Contains(DeltaMeta)&&(!build.IsDelta||used.Contains(Table)));
        if(!build.IsDelta){
        foreach(var f in new[]{"小刻的肉鸽便当.exe","Tide.exe","Tide.dll","Tide.runtimeconfig.json","Tide.Tab.exe","data/stages.json","data/sami/stages.json","data/sarkaz/stages.json","data/sui/stages.json"})Ensure(used.Contains(f));
        // A split archive may retain the project backgrounds. Verify the exact image set
        // against the target assembly and its own catalog after unpacking, before any reuse.
        Ensure(PlayerAssets(used)||(
            used.Contains(Table)&&used.Contains(Inventory)
            &&!used.Contains("Bento.Public")&&RequiredPlayerFiles().Where(k=>!k.EndsWith(".png",StringComparison.OrdinalIgnoreCase)).All(used.Contains)));
        }
        foreach(var (item,dest) in files){
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            using var from=item.Open();using var to=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            var buf=new byte[65536];int n;long written=0;
            while((n=from.Read(buf,0,buf.Length))>0){ct.ThrowIfCancellationRequested();Ensure((written+=n)<=item.Length);to.Write(buf,0,n);}
            Ensure(written==item.Length);
        }
        if(!build.IsDelta&&!PlayerAssets(used)){
            var rows=Rows(destination);
            Ensure(used.Count==rows.Count+1&&rows.Keys.All(used.Contains));
            Ensure(ValidateDistribution(destination,rows)!=null);
        }
    }
    static readonly string[] Preferences={"上次主题.txt","跟随游戏地图.txt","更新偏好.json",SupportTrail.Pref};
    static bool IsDiagnostic(string name)=>name is SupportTrail.Pref or SupportTrail.Log or "诊断日志.txt" or "反馈说明.txt" or "最近错误.txt"
        ||name.StartsWith("小刻的肉鸽便当-反馈-",StringComparison.OrdinalIgnoreCase)&&name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
    static void Local(string file){Ensure((File.GetAttributes(file)&FileAttributes.ReparsePoint)==0);}
    internal static void CopyRecords(string prev,string next){
        foreach(var topic in new[]{"","萨米-","萨卡兹-","界园-"}){
            string name=topic+"我的记录",dir=Path.Combine(prev,name),target=Path.Combine(next,name);
            if(!Directory.Exists(dir)){Ensure(!File.Exists(dir));continue;}
            Local(dir);Directory.CreateDirectory(target);
            void Copy(string src,string dst){
                foreach(var f in Directory.EnumerateFileSystemEntries(src)){
                    Local(f);var fn=Path.GetFileName(f);
                    if(IsDiagnostic(fn)||fn.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))continue;
                    string outPath=Path.Combine(dst,fn);
                    if(Directory.Exists(f)){Directory.CreateDirectory(outPath);Copy(f,outPath);continue;}
                    if(fn is "探索.db-shm" or "探索.db-wal" or "探索.db-journal"){
                        Ensure(File.Exists(Path.Combine(src,"探索.db")));continue;
                    }
                    if(fn=="探索.db"){
                        Ensure(new FileInfo(f).Length>0);
                        using var reader=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=f,Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
                        using var writer=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=outPath,Pooling=false}.ToString());
                        reader.Open();writer.Open();reader.BackupDatabase(writer);
                        using var c=writer.CreateCommand();c.CommandText="PRAGMA quick_check";Ensure((string?)c.ExecuteScalar()=="ok");
                    }else File.Copy(f,outPath,false);
                }
            }
            Copy(dir,target);
        }
        foreach(string name in Preferences){
            var last=Path.Combine(prev,name);
            if(File.Exists(last)){
                Local(last);
                if(name==SupportTrail.Pref){
                    // Migrate a boolean, never the arbitrary contents of a settings file.
                    bool enabled=new FileInfo(last).Length<64&&File.ReadAllText(last).Trim()=="true";
                    using var w=new StreamWriter(new FileStream(Path.Combine(next,name),FileMode.CreateNew,FileAccess.Write,FileShare.None));
                    w.Write(enabled?"true":"false");
                }else File.Copy(last,Path.Combine(next,name),false);
            }
        }
    }
    // Legacy full-package migration fixture used only by PortableChecks. Player paths go through UpdateSlots.
    internal static string LegacyFixtureCommit(string home,Build file,Stream download,CancellationToken ct){
        var target=CheckTarget(home,file.Version);
        string parent=Directory.GetParent(home)!.FullName;
        var pending=Path.Combine(parent,".bento-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pending);
        try{
            Extract(file,download,pending,ct);
            var actual=System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(pending,"Tide.dll")).Version!;
            Ensure(actual.ToString(3)==file.Version.ToString());
            VerifyContents(pending,ct);
            CopyRecords(home,pending);
            ct.ThrowIfCancellationRequested();
            Directory.Move(pending,target);
            return target;
        }finally{
            if(Directory.Exists(pending)&&Directory.GetParent(pending)?.FullName==parent){
                try{Local(pending);Directory.Delete(pending,true);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
            }
        }
    }
}
