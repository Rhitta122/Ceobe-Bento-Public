using System.Security.Cryptography;
namespace Tide;
public sealed partial class Shell{
    void CheckPortable(string folder,Action<bool,string> ok,Action<string,int,int> draw,Action<FrameworkElement,int,int,string,int> paint){
        if(!testing||!example||SupportTrail.Live!=null)throw new InvalidOperationException();
        optionsSection=7;Nav(5);draw("portable-demo",950,580);
        ok(AllowDrop&&Choice().Notify&&!CanUpdate(0)&&!MayInstall,"演示和测试模式禁用更新");
        using var journal=new Journal(Path.Combine(folder,"isolated"));
        using(var safety=new Journal(Path.Combine(folder,"session-only"))){
            var locked=new Shell(safety,sessionOffline:true){ShowActivated=false,ShowInTaskbar=false};
            try{
                ok(locked.forceOffline&&locked.offline&&!locked.CanUpdate(0)&&!locked.ResourceOnline&&locked.OnHome&&safety.Setting("offline")!="1",
                    "命令行离线在窗口初始化时生效，不写主题偏好");
            }finally{locked.Close();}
        }
        var normal=new Shell(journal){ShowActivated=false,ShowInTaskbar=false,optionsSection=7,sourceChoice=new(0,true)};
        bool Reject(Action act){try{act();return false;}catch(InvalidDataException){return true;}}
        var next=new Version(99,7,4);
        var file=BentoReleases.Filename(next);
        var localName=BentoReleases.FullName(next);
        try{
            var surface=(FrameworkElement)normal.Content;
            void Page(string key,int w=1366,int h=768){paint(surface,w,h,key,96);}
            ok(!normal.IsLoaded&&normal.OnHome&&!normal.example&&normal.showNavigator&&normal.CuteMode&&normal.RandomFaces&&
               normal.FaceChoices.Count()==25&&normal.CurrentFace.Art!=null&&normal.run.Map==null&&normal.run.Steps.Count==0,
               "新用户启动默认小刻主题首页，25 张随机，空记录");
            string face=normal.CurrentFace.Id;
            Page("first-launch");Page("first-launch-small",950,580);
            ok(normal.CurrentFace.Id==face&&normal.OnHome&&!normal.IsLoaded&&normal.target==null&&normal.hotkey=="Tab"&&normal.autoScan,
                "首屏缩放保留小刻，默认识图及 Tab，未连接外部窗口");
            normal.Nav(5);Page("portable");Page("small",950,580);
            ok(!normal.IsLoaded&&normal.CanUpdate(0)&&!normal.CanUpdate(1)&&!normal.CanUpdate(2),"默认仓库独立于未开通镜像");
            var delta=BentoReleases.DeltaName(BentoReleases.Current,next);
            var assetUrl="https://github.com/"+BentoReleases.Repository+"/releases/download/v"+next+"/";
            normal.knownBuild=new BentoReleases.Build(next,"GitHub",new Uri(assetUrl+file),243562940,new string('a',64)){
                Patch=new BentoReleases.Build(next,"GitHub",new Uri(assetUrl+delta),3700148,new string('b',64)){IsDelta=true},
                Notes="本地测试样例 · 支持增量下载，启用时自动备份。"
            };
            normal.Nav(5);Page("available");
            ok(BentoReleases.Match(normal.knownBuild,delta)?.IsDelta==true&&BentoReleases.LocalVersion(delta)==next,"增量只认当前基准和对应摘要");
            ok(!normal.Choice().AutoDownload&&!normal.Choice().AutoApply,"后台下载与自动切换默认关闭");
            normal.gitRead="github_pat_"+new string('j',32);normal.StopExternal();
            ok(normal.gitRead.Length==0&&normal.knownBuild==null,"关闭外联清除临时授权和下载选择");
            normal.showResources=true;normal.ChoosePackage("Source-code.zip");Page("wrong");
            ok(!normal.showResources&&normal.localPackage=="Source-code.zip"&&normal.optionsSection==7,"拖放路由进入更新页，不向识图传 ZIP");
            normal.offline=true;normal.ChoosePackage(file);Page("offline-standard");
            normal.ChoosePackage(localName);Page("offline");Page("offline-small",950,580);
            ok(!normal.CanUpdate(0)&&normal.MayInstall&&normal.localPackage==localName&&ZipPath(localName)&&!ZipPath("a.png"),"严格离线保留本地核验及原截图入口");
            normal.offline=false;normal.ChoosePackage(localName);Page("zip");
            normal.deskWindow=new Window();normal.RegisterPackageDrop(normal.deskWindow,false);
            normal.FillDesk();paint(normal.deskBody,960,585,"detached",96);
            ok(normal.deskWindow.AllowDrop&&normal.SuspendGameInput,"独立设置窗口可拖入，打开时保留输入焦点");
            normal.deskWindow.Close();normal.deskWindow=null;
            normal.localPackage=null;normal.offline=false;
            normal.ChoosePackage(delta);Page("delta-zip",960,585);
            ok(normal.localPackage==delta&&normal.MayInstall,"当前基准增量可进入校验，尚未启用");
            using(var stop=new System.Threading.CancellationTokenSource()){
                normal.transferStop=stop;normal.transferPercent=48;normal.updateStatus="下载中，测试进度";
                normal.Nav(5);Page("partial",950,580);
                ok(!normal.SuspendGameInput&&!normal.MayInstall&&normal.activeMeter?.Value==48,"独立准备程序期间，游戏识别及热键继续，不能叠加安装");
                normal.StopExternal();
                ok(stop.IsCancellationRequested,"关闭外联也取消在途下载");
                normal.transferStop=null;
            }
        }finally{normal.Close();}
        ok(BentoReleases.LocalVersion(localName)==next,"本地更新兼容中文包名");
        ok(BentoReleases.LocalVersion(file)==next,"标准桌面包与中文包共用同一校验");
        var needed=BentoReleases.RequiredPlayerFiles().ToHashSet(StringComparer.Ordinal);
        ok(needed.Count(k=>k.StartsWith("data/themes/ceobe/"))==31&&BentoReleases.PlayerAssets(needed),"统一版保留 31 张小刻");
        foreach(var key in new[]{"data/themes/ceobe/sami.png","data/themes/guide-sui.png","data/meal/effects.json","Tide.Tab.exe","vision/scan.py","Bento.Unified"})
            ok(needed.Remove(key)&&!BentoReleases.PlayerAssets(needed)&&needed.Add(key),"拒绝缺组件更新 "+key);
        var adviceFiles=BentoReleases.RequiredAdviceFiles().ToHashSet(StringComparer.Ordinal);
        ok(adviceFiles.Count==25&&adviceFiles.Count(x=>x.EndsWith(".npz"))==13&&
            adviceFiles.Contains("vision/corridor.onnx")&&adviceFiles.Contains("data/sami/year-study.json")&&
            adviceFiles.Contains("data/sarkaz/replays.json"),"完整包与增量必须保留全部视觉、策略及原始回看入口");
        foreach(var key in adviceFiles)
            ok(needed.Remove(key)&&!BentoReleases.PlayerAssets(needed)&&needed.Add(key),"拒绝遗漏模型或决策资料 "+key);
        ok(needed.Add("Bento.Public")&&!BentoReleases.PlayerAssets(needed),"旧精简程序不得替换玩家版");
        ok(Reject(()=>BentoReleases.LocalVersion(BentoReleases.FullName(BentoReleases.Current))),"禁止同版覆盖");
        foreach(var name in new[]{"source.zip","strategy-v99.7.4.zip","Ceobe-Bento-v99.7.4-gallery.zip",BentoReleases.Filename(BentoReleases.Current),
                "Ceobe-Bento-v0.0.1-win-x64.zip","Ceobe-Bento-v99.7.4-beta-win-x64.zip","Ceobe-Bento-v99.7.4-win-arm64.zip"})
            ok(Reject(()=>BentoReleases.LocalVersion(name)),"拒绝误包或回退 "+name);
        object Release(string tag,string name,bool prerelease=false,bool draft=false)=>new {
            tag_name=tag,prerelease,draft,assets=new[]{new{name,state="uploaded",digest="sha256:"+new string('a',64),size=153,
                browser_download_url="https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/"+tag+"/"+name}}};
        var list=JsonSerializer.Serialize(new[]{Release("strategy-v99.9.9","code.zip"),Release("v99.8.1","gallery.zip"),
            Release("v99.7.4",file),Release("v99.9.0",BentoReleases.Filename(new Version(99,9,0)),true),
            Release("v99.9.1",BentoReleases.Filename(new Version(99,9,1)),false,true),Release("v99.1.2",BentoReleases.Filename(new Version(99,1,2)))});
        ok(BentoReleases.DesktopFeed(list,out var size)?.Version==next&&size==6,"只选最高稳定桌面完整包，排除策略、图册、草稿和测试版");
        ok(BentoReleases.DesktopFeed(JsonSerializer.Serialize(new[]{Release("strategy-v99.7.4",file)}),out _)==null,"仅有策略源码时不提示桌面更新");
        string mixed=JsonSerializer.Serialize(new[]{
            Release("v099.9.8","strategy-source.zip"),Release("v99.7.4",file),
            Release("v99.07.9","helper.zip"),Release("v99.10.1","Ceobe-Bento-v99.10.0-win-x64.zip")});
        ok(BentoReleases.DesktopFeed(mixed,out _)?.Version==next,"非标准版本和资产错配不遮住有效桌面包");
        ok(Reject(()=>BentoReleases.DesktopFeed(list.Replace("Rhitta122","someone"),out _))&&
           Reject(()=>BentoReleases.DesktopFeed(list.Replace("sha256:","invalid:"),out _)),"拒绝仓库错配和无效摘要");
        var selected=BentoReleases.DesktopFeed(list,out _);
        ok(selected!=null&&BentoReleases.MatchesAsset(selected,file)&&VersionTip(selected).Contains("桌面版"),"标准桌面包进入统一升级流程");
        var full=BentoReleases.DesktopFeed(JsonSerializer.Serialize(new[]{Release("v99.7.4",localName)}),out _);
        ok(full!=null&&BentoReleases.MatchesAsset(full,localName)&&VersionTip(full)==VersionTip(selected!),"中英文文件名使用相同的版本提示");
        string local=Path.Combine(folder,localName);
        File.WriteAllBytes(local,new byte[]{1,2,3,4});
        ok(Reject(()=>BentoReleases.LocalBuild(local,"",null))&&Reject(()=>BentoReleases.LocalBuild(local,"not a checksum",null)),"离线没有可信摘要不可更新");
        ok(Reject(()=>BentoReleases.LocalBuild(local,new string('f',64),selected)),"不同文件名不可混用摘要");
        var standard=Path.Combine(folder,file);
        File.WriteAllBytes(standard,new byte[153]);
        ok(BentoReleases.LocalBuild(standard,"",selected)==selected&&Reject(()=>BentoReleases.LocalBuild(standard,"",full)),
           "标准包摘要绑定确切的文件名");
        var item=BentoReleases.LocalBuild(local,new string('f',64),null);
        var old=Path.Combine(folder,"prev");Directory.CreateDirectory(old);
        using var stream=File.OpenRead(local);
        ok(Reject(()=>BentoReleases.LegacyFixtureCommit(old,item,stream,default))&&!Directory.EnumerateDirectories(folder,".bento-*").Any(),"错误摘要清除暂存目录");
        if(Catalog.Sami){
            string fixture=Path.Combine(AppContext.BaseDirectory,"update-fixture");
            if(Directory.Exists(fixture))TestUpgrade(folder,fixture,ok);
        }
    }
    static void TestUpgrade(string folder,string fixture,Action<bool,string> ok){
        var path=Directory.EnumerateFiles(fixture,"*.zip").Single();
        var digest=File.ReadAllText(Path.Combine(fixture,"expected.sha256")).Trim();
        var build=BentoReleases.LocalBuild(path,digest,null);
        string home=Path.Combine(folder,"before");
        string[] records={"我的记录","萨米-我的记录","萨卡兹-我的记录","界园-我的记录"};
        foreach(var name in records){
            using var j=new Journal(Path.Combine(home,name));
            File.WriteAllText(j.NotePath("fixture"),name);
            j.Set("ceobe-shuffle","sami|alt-sami");j.Set("ceobe-style","classic");
        }
        File.WriteAllText(Path.Combine(home,"更新偏好.json"),"{\"Channel\":0,\"Notify\":false}");
        File.WriteAllText(Path.Combine(home,SupportTrail.Log),"test");
        using var input=File.OpenRead(path);
        using var stop=new System.Threading.CancellationTokenSource();
        stop.Cancel();
        try{BentoReleases.LegacyFixtureCommit(home,build,input,stop.Token);ok(false,"未拦截取消");}catch(OperationCanceledException){}
        ok(!Directory.EnumerateDirectories(folder,".bento-*").Any(),"取消完整升级后清理暂存");
        string target=BentoReleases.LegacyFixtureCommit(home,build,input,default);
        foreach(var name in records){
            using var j=new Journal(Path.Combine(target,name));
            ok(File.ReadAllText(j.NotePath("fixture"))==name&&j.Setting("ceobe-style")=="classic"&&j.Setting("ceobe-shuffle")=="sami|alt-sami"&&
                File.Exists(Path.Combine(home,name,"探索.db")),"完整包四主题笔记与旧档保留 "+name);
        }
        ok(!File.Exists(Path.Combine(target,SupportTrail.Log))&&File.Exists(Path.Combine(target,"更新偏好.json")),"旧日志隔离，更新偏好保留");
        try{BentoReleases.LegacyFixtureCommit(home,build,input,default);ok(false,"重复安装未拦截");}
        catch(BentoReleases.TargetConflict){ok(true,"已有同名目录时不覆盖");}
    }
}
