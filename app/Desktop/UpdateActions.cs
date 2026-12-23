using System.Threading;
using System.Net.Http;
namespace Tide;
public sealed partial class Shell {
    bool SuspendGameInput=>deskWindow!=null;
    string updateStatus="";
    string gitRead="";
    CancellationTokenSource? transferStop;
    TextBlock? activeStatus;
    ProgressBar? activeMeter;
    double transferPercent=-1;
    void ReleaseStatus(string text){
        updateStatus=text;
        if(activeStatus is {IsLoaded:true} status){status.Visibility=Visibility.Visible;status.Text=text;}
    }
    void RefreshRelease(){
        if(closed)return;
        if(optionsSection==7&&(deskWindow!=null||currentPage==5))Nav(5);
        else if(updateStatus!="")Say(updateStatus);
    }
    void ConfigureNext(bool schedule,bool restart=false,bool rollback=false){
        if(!MayInstall||transferStop!=null||activeRelease!=null)return;
        if(restart&&Occupied){ReleaseStatus("请先保存笔记、结束识图或复盘并收起浮栏。也可以下次启动时再启用。");return;}
        try{
            if(rollback&&MessageBox.Show(deskWindow??this,"将切换到上一版程序，继续使用当前档案。下次启动前自动备份，不会用历史存档覆盖本局。","回退程序",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            UpdateSlots.Player.Schedule(schedule,rollback);
            ReleaseStatus(schedule?"下次启动时切换。退出前可以继续本局。":"已暂停切换，保留已校验的更新。");
            if(restart){
                UpdateSlots.Restart=true;
                deskWindow?.Close();Close();
                if(!closed)UpdateSlots.Restart=false;
            }else RefreshRelease();
        }catch{UpdateSlots.Restart=false;ReleaseStatus("切换未完成，请核对版本选择。当前记录仍在原目录。");}
    }
    UIElement TransferPanel(){
        var section=V();
        var status=WrapText(updateStatus,13,Mint,M(0,4,0,5));
        activeStatus=status;activeMeter=null;
        if(!testing&&!example){
            if(transferStop!=null){
                section.Children.Add(Pair(status,B("取消准备",()=>transferStop?.Cancel(),Lift,Ink)));
                activeMeter=new ProgressBar{Height=5,Maximum=100,IsIndeterminate=transferPercent<0,Value=Math.Max(0,transferPercent),Foreground=C(Mint),Background=C(Lift),Margin=M(0,6,0,7)};
                section.Children.Add(activeMeter);
                return section;
            }
            try{
                var state=UpdateSlots.Player.Read();
                if(state!=null){
                    if(updateStatus=="")status.Text=state.Message;
                    if(state.Pending is {} next){
                        section.Children.Add(T($"v{next.Number}    /    "+(state.Scheduled?"下次启动启用":"已校验 · 等待启用"),15,Mint,true));
                        section.Children.Add(H(B("立即重启",()=>ConfigureNext(true,true),Skin.Banner,Skin.InkOnAccent),
                            MarginOf(B(state.Scheduled?"取消自动切换":"下次启动启用",()=>ConfigureNext(!state.Scheduled),Lift,Ink),M(7))));
                    }
                    if(state.Previous is {} old&&state.Pending!=old)
                        section.Children.Add(MarginOf(B("回退到 v"+old.Number,()=>ConfigureNext(true,false,true),Lift,Sub),M(0,6,0,3)));
                }
            }catch{status.Text="版本记录无法读取。请保留便携目录和存档，检查文件是否完整。";}
        }
        if(status.Text=="")status.Visibility=Visibility.Collapsed;
        section.Children.Add(status);return section;
    }
    UIElement DownloadButtons(BentoReleases.Build full){
        var box=V();
        string size(BentoReleases.Build b)=>$"{b.Bytes/1048576d:0.00} MiB";
        var choices=new WrapPanel();
        if(full.Patch is {} diff)choices.Children.Add(MarginOf(B("增量更新  "+size(diff),()=>RunInstaller(diff,null),Skin.Banner,Skin.InkOnAccent),M(0,0,8,5)));
        choices.Children.Add(B("完整更新  "+size(full),()=>RunInstaller(full,null),Slate,Mint));
        box.Children.Add(choices);
        if(full.Notes!="")box.Children.Add(WrapText(full.Notes,12,Sub,M(0,6,0,3)));
        return box;
    }
    void RunInstaller(BentoReleases.Build file,string? path){
        if(!MayInstall||transferStop!=null||activeRelease!=null||
            (path==null&&(!CanUpdate(ReleaseChannel)||file.Source!=BentoReleases.Names[ReleaseChannel])))return;
        string hint=path!=null?"校验所选本地文件":$"从 {file.Source} 下载 {file.Bytes/1048576d:0.00} MiB";
        if(MessageBox.Show(deskWindow??this,hint+"。只准备新版文件，本局可继续。启用前会备份存档，原快捷方式不变。","准备 v"+file.Version,MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
        if(MayInstall&&transferStop==null&&(path!=null||CanUpdate(ReleaseChannel)))_=PrepareRelease(file,path);
    }
    async Task PrepareRelease(BentoReleases.Build file,string? path,bool schedule=false){
        if(transferStop!=null||!MayInstall||path==null&&!CanUpdate(ReleaseChannel))return;
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(60));
        transferStop=stop;transferPercent=path==null?0:-1;
        string auth=gitRead;
        IProgress<double> meter=new Progress<double>(n=>{
            if(transferStop!=stop)return;
            transferPercent=n;
            if(activeMeter!=null){activeMeter.IsIndeterminate=n<0;activeMeter.Value=Math.Max(0,n);}
        });
        IProgress<string> progress=new Progress<string>(s=>{if(transferStop==stop)ReleaseStatus(s);});
        try{
            updateStatus="正在准备 v"+file.Version+"，可离开设置页。";RefreshRelease();
            var slot=await Task.Run(async ()=>{
                var slots=UpdateSlots.Player;slots.Create();
                var input=path??await BentoReleases.Download(file,auth,slots.Folder,progress,stop.Token,meter).ConfigureAwait(false);
                meter.Report(-1);
                try{
                    using var data=new FileStream(input,FileMode.Open,FileAccess.Read,FileShare.Read);
                    var ready=slots.Prepare(UpdateSlots.Running,file,data,stop.Token,progress);
                    if(schedule&&!stop.IsCancellationRequested)slots.Schedule(true);
                    return ready;
                }finally{if(path==null){try{File.Delete(input);}catch(IOException){}catch(UnauthorizedAccessException){}}}
            });
            Track(Signal.Installed);
            updateStatus="v"+slot.Number+(schedule?" 已校验，下次启动时切换。":" 已校验，可立即重启或下次启动启用。");
            knownBuild=null;updateHint="";localPackage=null;
            QueuePrepared(slot,schedule);
        }catch(Exception e){
            Track(e is OperationCanceledException?Signal.UpdateStopped:e is InvalidDataException?Signal.PackageRejected:Signal.UpdateFailed,e);
            updateStatus=e switch{
                OperationCanceledException=>"已取消。未下载完的部分可在重新下载时续传。",
                HttpRequestException h=>BentoReleases.NetworkHint(h),
                BentoReleases.TargetConflict=>"同版目录内容有变化，已停止，未覆盖任何文件。",
                InvalidDataException or BadImageFormatException or JsonException=>"更新校验失败，未切换程序。"+(file.IsDelta?"请改用完整包。":"请核对包和校验值。"),
                _=>"更新准备失败。请检查磁盘、目录权限或网络。"+(file.IsDelta?"也可选择完整包。":"")
            };
        }finally{transferStop=null;RefreshRelease();}
    }
}
