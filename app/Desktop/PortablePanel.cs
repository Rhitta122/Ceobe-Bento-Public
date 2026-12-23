using System.Threading;
using Microsoft.Win32;
namespace Tide;

public sealed partial class Shell {
    string? localPackage;
    BentoReleases.Build? knownBuild;
    bool MayInstall=>!testing&&!example&&!closed&&!installingBuild;
    bool Occupied=>busy||memoDrafts.Count!=0||astraBusy||floating||ThemeLoading||previewHud;
    static bool ZipPath(string path)=>path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
    void RegisterPackageDrop(Window host,bool images){
        host.AllowDrop=true;
        static string[] Files(DragEventArgs e)=>e.Data.GetData(DataFormats.FileDrop,false) as string[]??Array.Empty<string>();
        host.PreviewDragOver+=(_,e)=>{
            var paths=Files(e);
            if(!paths.Any(ZipPath))return;
            e.Handled=true;e.Effects=paths.Length==1&&MayInstall?DragDropEffects.Copy:DragDropEffects.None;
        };
        host.PreviewDrop+=(_,e)=>{
            var paths=Files(e);
            if(paths.Length==0)return;
            if(paths.Any(ZipPath)){
                e.Handled=true;
                if(paths.Length==1)ChoosePackage(paths[0]);
                else Say("请一次拖入一个 Windows 桌面更新包。");
            }else if(images&&!installingBuild){e.Handled=true;_=OpenImage(paths[0]);}
        };
    }
    void ChoosePackage(string path){
        if(!MayInstall){Say("请在正式模式使用本地更新。");return;}
        
        activeRelease?.Cancel();
        showResources=false;localPackage=path;optionsSection=7;Nav(5);
    }
    UIElement LocalRelease(){
        var select=Named(B("选择 ZIP",()=>{
            if(!MayInstall)return;
            var pick=new OpenFileDialog{Filter="Windows 桌面更新包|*.zip",CheckFileExists=true,Multiselect=false};
            if(pick.ShowDialog(deskWindow??this)==true)ChoosePackage(pick.FileName);
        },Lift,Ink,35),"选择本地更新包");
        select.IsEnabled=MayInstall;
        var box=V(Pair(T("本地更新",15,Ink,true),select),
            WrapText("拖入 Windows 完整包或与当前版本匹配的 .delta.zip。请保留原文件名。",12,Sub,M(0,3,0,6)));
        if(localPackage is not string path)return box;
        Version version;
        try{version=BentoReleases.LocalVersion(path);}
        catch(Exception){box.Children.Add(WrapText("包名或版本不匹配。请选择更高版本的 Windows x64 桌面包，并保留原文件名。",13,Amber));return box;}
        box.Children.Add(WrapText(Path.GetFileName(path),14,Mint,M(0,3,0,6)));
        var digest=Input("","发布页列出的 64 位 SHA-256");digest.MaxLength=128;
        var info=WrapText("核对版本后继续。",12,Sub,M(0,6,0,4));
        var confirm=Named(B("校验并更新",()=>{},Skin.Banner,Skin.InkOnAccent,36),"校验本地更新包");
        confirm.IsEnabled=MayInstall;
        bool Known()=>knownBuild?.Version==version&&BentoReleases.Match(knownBuild,path)!=null;
        box.Children.Add(WrapText(Known()?"已取得此版本的 GitHub 校验值，可直接核验。":
            offline?"严格离线。请从可信发布页另行复制此包的 SHA-256，不要使用包内的校验值。":
            "留空会向 GitHub 核对版本，不上传文件。无法连接时，可粘贴可信发布页另行提供的 SHA-256。",12,Sub,M(0,3,0,7)));
        if(!Known())box.Children.Add(digest);
        box.Children.Add(MarginOf(confirm,M(0,6,0,0)));box.Children.Add(info);
        confirm.Click+=async(_,_)=>{
            if(!MayInstall||!box.IsLoaded)return;
            if(activeRelease!=null){info.Text="正在检查版本，请稍后再试。";return;}
            var input=digest.Text.Trim();
            if(input!=""&&!BentoReleases.TrustedDigest(input)){info.Text="请输入完整的 64 位 SHA-256。";return;}
            confirm.IsEnabled=false;
            try{
                if(!Known()&&input==""){
                    if(!CanUpdate(0)){info.Text="离线校验需要发布页提供的 SHA-256。";return;}
                    info.Text="正在核对 GitHub 发布记录…";
                    using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20));
                    activeRelease=stop;
                    try{
                        var next=await BentoReleases.Check(0,gitRead,stop.Token);
                        if(!CanUpdate(0)||!box.IsLoaded||stop.IsCancellationRequested)return;
                        if(next?.Version!=version||BentoReleases.Match(next,path)==null){info.Text="未找到与最新稳定版匹配的更新包，请核实版本或填写发布页校验值。";return;}
                        knownBuild=next;
                    }finally{activeRelease=null;}
                }
                if(!MayInstall||!box.IsLoaded)return;
                var build=BentoReleases.LocalBuild(path,input,Known()?BentoReleases.Match(knownBuild,path):null);
                RunInstaller(build,path);
            }catch(OperationCanceledException){info.Text="已取消核对或连接超时。";}
            catch(System.Net.Http.HttpRequestException ex){info.Text=BentoReleases.NetworkHint(ex);}
            catch(Exception e){Track(Signal.PackageRejected,e);info.Text="无法核对安装包，请检查版本、大小和来源。";}
            finally{confirm.IsEnabled=MayInstall;}
        };
        return box;
    }
    UIElement ShortcutOption(){
        var hint=WrapText("仅在你点击时创建。移动文件夹后可以重新创建。",12,Sub,M(0,4,0,6));
        var create=Named(B("创建桌面快捷方式",()=>{
            if(!MayInstall)return;
            try{
                string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if(!Directory.Exists(desktop))throw new DirectoryNotFoundException();
                var target=Path.Combine(UpdateSlots.Home,"小刻的肉鸽便当.exe");
                var link=Path.Combine(desktop,"小刻的肉鸽便当.lnk");
                if(!File.Exists(target))throw new FileNotFoundException();
                if(File.Exists(link)){hint.Text="已有同名快捷方式。请先核对或移走旧快捷方式，再创建。";return;}
                var id=Type.GetTypeFromProgID("WScript.Shell")??throw new InvalidOperationException();
                dynamic shell=Activator.CreateInstance(id)!;
                string tmp=Path.Combine(desktop,".bento-"+Guid.NewGuid().ToString("N")+".lnk");
                try{
                    dynamic shortcut=shell.CreateShortcut(tmp);
                    shortcut.TargetPath=target;shortcut.WorkingDirectory=UpdateSlots.Home;
                    shortcut.Description="小刻的肉鸽便当";shortcut.Save();
                    File.Move(tmp,link,false);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
                hint.Text="已创建桌面快捷方式。";
            }catch(Exception){hint.Text="无法创建。请从解压目录启动小刻的肉鸽便当.exe。";}
        },Lift,Ink,35),"创建桌面快捷方式");
        create.IsEnabled=MayInstall;
        return V(Rule(11),Pair(T("便携版",15,Ink,true),create),hint);
    }
}
