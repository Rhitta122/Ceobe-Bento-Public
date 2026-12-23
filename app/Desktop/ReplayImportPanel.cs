using System.Threading;
using Microsoft.Win32;
using static Tide.V2;
using Clip=Tide.ReplayImport.Clip;
using Pairing=Tide.ReplayImport.Pairing;

namespace Tide;

public sealed partial class Shell {
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int StrCmpLogicalW(string first,string second);
    List<Run> ReplayHistory(){
        if(example||!Catalog.Sami)return new();
        try{return ReplayImport.History(ReplayImport.Read(db.Setting(ReplayImport.Key)));}
        catch{return new();} // Never use incomplete, damaged or obsolete samples.
    }
    UIElement ReplayTools(){
        if(example||!Catalog.Sami)return WrapText("独立演示不读取或导入录像样本。",12,Sub);
        List<Clip> clips=new();bool invalid=false;
        try{clips=ReplayImport.Read(db.Setting(ReplayImport.Key));}catch{invalid=true;}
        void Save(List<Clip> rows,string message){
            if(example||closed||!Catalog.Sami)return;
            db.Set(ReplayImport.Key,rows.Count==0?"":JsonSerializer.Serialize(rows));
            ForgetReport();Nav(0);RefreshHud();Say(message);
        }
        void Delete(Clip? item){
            var msg=item==null?"清除全部录像和截图学习样本？":"删除这局的全部录像学习样本？";
            if(MessageBox.Show(this,msg+"\n原始文件和正式对局保持不变。","小刻的肉鸽便当 · 录像复盘",
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{Save(item==null?new():clips.Where(c=>c.Key!=item.Key).ToList(),"已移除所选学习样本。");}
            catch{Say("未能保存变更，请检查本地存档。");}
        }
        var title=T(invalid?"录像样本异常，已停用":$"录像学习　{clips.Count} 局 · {clips.Sum(c=>c.Pairs.Count)} 组揭晓",14,invalid?Amber:Ink,true);
        var body=V(clips.Count==0&&!invalid?title:Pair(title,Pill("清空",()=>Delete(null))),
            WrapText("一局一段。优先复核失与得、先行一步、树篱之途和诡意行商。只保存确认的节点与连线，不计实战成绩。",12,Sub,M(0,5,0,8)));
        if(invalid)return body;
        var controls=new WrapPanel();
        void Start(bool video){
            if(example||closed||!Catalog.Sami)return;
            try{
                var select=new OpenFileDialog{Title=video?"选择本地录像，每段须为不同的一局":"选择同一局连续截图，按文件名自然顺序识别",
                    Multiselect=true,CheckFileExists=true,Filter=video?
                    "本地录像|*.mp4;*.mov;*.m4v;*.mkv;*.webm":"连续截图|*.png;*.jpg;*.jpeg;*.bmp"};
                if(select.ShowDialog(this)!=true)return;
                string? exe=null;
                if(video){
                    exe=ReplayImport.Decoder();
                    if(exe==null){
                        var choose=new OpenFileDialog{Title="未找到本机解码器，请选择可信的 ffmpeg.exe",Filter="FFmpeg|ffmpeg.exe"};
                        if(choose.ShowDialog(this)!=true){Say("录像需要本机 FFmpeg。连续截图可直接导入。");return;}
                        exe=choose.FileName;
                    }
                }
                var files=select.FileNames;
                if(!video){
                    if(files.Length<4){Say("至少选四张连续截图，隐藏和揭晓各需两帧。");return;}
                    Array.Sort(files,StrCmpLogicalW);
                }
                ReviewReplays(files,exe,clips,Save);
            }catch{Say("无法打开本地导入窗口，请检查文件是否可用。");}
        }
        controls.Children.Add(Pill("导入录像",()=>Start(true),true));
        controls.Children.Add(Pill("连续截图",()=>Start(false)));
        controls.Children.Add(Pill("批量结果",()=>{
            if(example||closed||!Catalog.Sami)return;
            try{
                var pick=new OpenFileDialog{Title="选择 review 目录中的单局结果，可多选",
                    Filter="单局复核结果|*.json",CheckFileExists=true,Multiselect=true};
                if(pick.ShowDialog(this)!=true)return;
                if(pick.FileNames.Length>64){Say("请分批选择，每次最多 64 份单局结果。");return;}
                ReviewReplays(pick.FileNames,null,clips,Save,true);
            }catch{Say("无法打开批量结果。");}
        }));
        body.Children.Add(controls);
        if(clips.Count>0){
            var list=V();
            foreach(var c in clips.OrderByDescending(c=>c.Added)){
                var summary=$"{c.Added:MM-dd HH:mm}　{c.Pairs.Count} 组 · "+string.Join("、",c.Pairs.Select(p=>Catalog.IceAreas[p.Before.Floor]).Distinct());
                var label=T(summary,12,Sub);label.ToolTip=string.Join("\n",c.Pairs.SelectMany(p=>p.Labels()));
                list.Children.Add(Pair(label,Pill("移除",()=>Delete(c),false,false,24)));
            }
            body.Children.Add(Gap(6));body.Children.Add(new ScrollViewer{Content=list,MaxHeight=88,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        }
        return body;
    }

    void ReviewReplays(string[] files,string? exe,List<Clip> clips,Action<List<Clip>,string> save,bool imported=false){
        bool video=exe!=null;
        var batches=video||imported?files.Select(f=>new[]{f}).ToArray():new[]{files};
        var dialog=new Window{Title="小刻的肉鸽便当 · 萨米录像复盘",Owner=this,ShowInTaskbar=false,Background=C(Bg),
            Foreground=C(Ink),FontFamily=FontFamily,Width=720,Height=560,MinWidth=520,MinHeight=360,
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        using var stop=new CancellationTokenSource();var token=stop.Token;
        var rows=V();var progress=T("准备读取…",13,Mint);
        var pending=new List<(Clip clip,Pairing pair,CheckBox keep)>();
        var known=clips.Select(c=>c.Key).ToHashSet();
        var sources=clips.Where(c=>c.SourceHash!="").Select(c=>(c.SourceHash.ToUpperInvariant(),c.Segment)).ToHashSet();
        var seenPairs=clips.SelectMany(c=>c.Pairs).Select(p=>p.Shape()).ToHashSet();
        var cancel=B("取消",dialog.Close);
        var confirm=Key("确认导入",()=>{
            if(token.IsCancellationRequested||closed||example||!Catalog.Sami)return;
            var selected=pending.Where(x=>x.keep.IsChecked==true).GroupBy(x=>x.clip.Key)
                .Select(g=>g.First().clip with{Added=DateTime.Now,Pairs=g.Select(x=>x.pair).ToList()}).ToList();
            if(selected.Count==0)return;
            try{
                save(clips.Concat(selected).ToList(),$"已加入 {selected.Count} 局录像学习样本，共 {selected.Sum(c=>c.Pairs.Count)} 组揭晓。");
                dialog.Close();
            }catch{progress.Text="未能保存变更，请检查本地存档。";}
        });
        confirm.IsEnabled=false;
        bool finished=false;
        void Refresh(){
            if(!finished)return;
            int count=pending.Count(x=>x.keep.IsChecked==true);
            progress.Text=pending.Count==0?"没有可导入的新样本。请查看下方原因。":$"可复核 {pending.Count} 组，已勾选 {count} 组。";
            confirm.IsEnabled=count>0;
        }
        var heading=V(T("复核隐藏节点",20,Ink,true),Gap(5),
            WrapText(imported?"批量结果仅供核验。时间按原片采样位置显示，请确认每段属于独立的一局。":
                video?"每段录像须为不同的一局，约每秒取一帧。":"同一局按文件名自然排序，隐藏和揭晓各需两张不同的截图。",13),
            WrapText("请按原片核对位置和名称，只勾选确认无误的组。跳过密文改写、重复对局与剪辑拼接。只在本机识别，不保存画面。",12,Amber),Rule(9));
        dialog.Content=Boxed(Area(heading,Scroll(rows),V(Rule(9),Pair(progress,H(cancel,MarginOf(confirm,M(8)))))),Bg,0,18);
        dialog.Closed+=(_,_)=>stop.Cancel();
        dialog.Loaded+=async (_,_)=>{
            for(int i=0;i<batches.Length;i++){
                var batch=batches[i];int number=i+1;
                var headingRow=T(video||imported?Path.GetFileName(batch[0]):$"{batch.Length} 张截图 · {Path.GetFileName(batch[0])} 至 {Path.GetFileName(batch[^1])}",14,Ink,true,M(0,7));
                rows.Children.Add(headingRow);
                try{
                    IProgress<string> report=new Progress<string>(s=>{if(!finished&&!token.IsCancellationRequested)progress.Text=s;});
                    void Show(int n,int max,int hits)=>report.Report($"第 {number}/{batches.Length} 段 · 第 {n} 帧"+
                        (max>0?$" / 约 {max} 帧":"")+$" · {hits} 组揭晓");
                    Clip clip;
                    if(imported){
                        progress.Text=$"正在复核第 {number}/{batches.Length} 份结果";
                        clip=await Task.Run(()=>ReplayBatch.LoadReview(batch[0],token),token);
                        if(token.IsCancellationRequested)return;
                        headingRow.ToolTip=headingRow.Text;
                        headingRow.Text=$"原片 {clip.SourceHash[..12]}　·　第 {clip.Segment} 段　·　每秒 {clip.Fps} 帧";
                        if(pending.Count+clip.Pairs.Count>512){
                            rows.Children.Add(T("单次最多复核 512 组，请将此文件另行导入。",12,Amber));continue;
                        }
                    }else{
                        var scanned=await Task.Run(()=>ReplayImport.Scan(batch,exe,Show,token),token);
                        clip=new(ReplayImport.Fingerprint(scanned),DateTime.Now,scanned);
                    }
                    if(token.IsCancellationRequested)return;
                    var pairs=clip.Pairs;
                    if(pairs.Count==0)rows.Children.Add(WrapText("未找到可确认的隐藏 → 揭晓。请使用完整 16∶9 游戏画面，两侧各需连续两帧和同区相邻节点。",12,Sub));
                    else if(imported&&!sources.Add((clip.SourceHash,clip.Segment))||!known.Add(clip.Key)||pairs.All(p=>seenPairs.Contains(p.Shape())))rows.Children.Add(T("已存在相同片段或揭晓记录，跳过。",12,Amber));
                    else foreach(var p in pairs.OrderByDescending(p=>p.Labels().Any(line=>KeyNodes.Names.Any(n=>line.EndsWith(n,StringComparison.Ordinal))))){
                        if(!seenPairs.Add(p.Shape()))continue;
                        string At(int i){
                            if(!video&&!imported)return Path.GetFileName(batch[i-1]);
                            var time=TimeSpan.FromTicks((i-1)*TimeSpan.TicksPerSecond/clip.Fps);
                            return (video?"约 ":"")+$"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}"+
                                (clip.Fps>1?$".{time.Milliseconds:000}":"");
                        }
                        var label=T($"{Catalog.IceAreas[p.Before.Floor]}　{At(p.Before.Tick)} → {At(p.After.Tick)}",12,Sub);
                        label.MaxWidth=Math.Max(280,dialog.ActualWidth-130);
                        var detail=V(label);
                        foreach(var line in p.Labels()){
                            bool important=KeyNodes.Names.Any(n=>line.EndsWith(n,StringComparison.Ordinal));
                            detail.Children.Add(T((important?"重点  ":"")+line,14,important?Amber:Ink,true));
                        }
                        var box=new CheckBox{Content=detail,IsChecked=false};
                        box.Checked+=(_,_)=>Refresh();box.Unchecked+=(_,_)=>Refresh();
                        pending.Add((clip,p,box));
                        rows.Children.Add(Boxed(box,StyleKit.Panel,0,10,M(0,5)));
                    }
                }catch(Exception e){
                    if(token.IsCancellationRequested)return;
                    rows.Children.Add(WrapText("此段未导入。"+e.Message,12,Amber));
                }
            }
            finished=true;Refresh();
        };
        dialog.ShowDialog();
    }
}
