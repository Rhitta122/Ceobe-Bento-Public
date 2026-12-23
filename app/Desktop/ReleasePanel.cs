using System.Threading;
namespace Tide;

public sealed partial class Shell {
    sealed record SourceChoice(int Channel,bool Notify,bool AutoDownload=false,bool AutoApply=false);
    string SourceFile=>Path.Combine(testing||example?db.Root:UpdateSlots.Home,"更新偏好.json");
    SourceChoice? sourceChoice;
    SourceChoice Choice(){
        if(sourceChoice!=null)return sourceChoice;
        try{
            if(new FileInfo(SourceFile) is {Exists:true,Length:<4096}&&JsonSerializer.Deserialize<SourceChoice>(File.ReadAllText(SourceFile)) is {Channel:>=0 and <=2} stored)
                return sourceChoice=stored;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){}
        return sourceChoice=new(0,true);
    }
    int ReleaseChannel=>Choice().Channel;
    void SaveSource(int channel,bool notify,bool? download=null,bool? apply=null){
        var pick=new SourceChoice(channel,notify,download??Choice().AutoDownload,apply??Choice().AutoApply);
        string tmp=SourceFile+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))JsonSerializer.Serialize(f,pick);
            File.Move(tmp,SourceFile,true);sourceChoice=pick;updateHint="";
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){
            updateHint="程序目录无法写入，更新偏好未保存。";
        }
    }
    bool CanUpdate(int source)=>!testing&&!example&&!offline&&!closed&&BentoReleases.Ready(source);
    bool installingBuild=>transferStop!=null;
    string updateHint="";
    static DateTime lastReleaseCheck;
    static string VersionTip(BentoReleases.Build next)=>$"发现桌面版 v{next.Version}，在设置中选择「版本更新」。";
    async Task StartupRelease(){
        int source=ReleaseChannel;
        if(!CanUpdate(source)||!Choice().Notify||activeRelease!=null||DateTime.UtcNow-lastReleaseCheck<TimeSpan.FromMinutes(15))return;
        lastReleaseCheck=DateTime.UtcNow;
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(12));
        activeRelease=stop;
        try{
            string? bulletin=null;
            var next=await BentoReleases.Check(source,"",stop.Token,s=>bulletin=s);
            if(stop.IsCancellationRequested||!CanUpdate(source)||ReleaseChannel!=source||!Choice().Notify)return;
            if(bulletin!=null)ReceiveBulletin(bulletin);
            if(next!=null){
                knownBuild=next;updateHint=VersionTip(next);Say(updateHint);
                if(Choice().AutoDownload&&next.Url!=null&&source==0&&UpdateSlots.Player.AllowAutomatic(next.Version)){
                    activeRelease=null;await PrepareRelease(next.Patch??next,null,Choice().AutoApply);
                }
            }
        }catch(System.Net.Http.HttpRequestException e){
            if(CanUpdate(source)&&ReleaseChannel==source)updateHint=BentoReleases.NetworkHint(e);Track(Signal.CheckFailed,e);
        }catch(Exception e){if(!stop.IsCancellationRequested)Track(Signal.CheckFailed,e);}
        finally {activeRelease=null;OfferReleaseNotice();if(!closed&&!showResources&&optionsSection==7&&localPackage==null&&(currentPage==5||deskWindow!=null)&&(knownBuild!=null||updateHint!=""))Nav(5);}
    }
    bool showResources;
    StackPanel ReleaseSettings(){
        var tabs=H();
        void Option(string title,bool resource){
            bool on=showResources==resource;
            var button=Named(B(title,()=>{
                if(showResources==resource||installingBuild)return;
                showResources=resource;Nav(5);
            },on?Skin.Banner:Lift,on?Skin.InkOnAccent:Ink,34),"版本更新 · "+title);
            button.IsEnabled=on||!installingBuild;
            tabs.Children.Add(MarginOf(button,M(0,0,6,0)));
        }
        Option("程序更新",false);Option("资源更新",true);
        return V(Pair(tabs,T("v"+BentoReleases.Current+"   /   x64",13,Sub,true)),Rule(11),
                 showResources?FoodPanel():ProgramUpdates());
    }
    StackPanel ProgramUpdates(){
        int source=ReleaseChannel;
        bool ready=BentoReleases.Ready(source);
        string state=offline?"严格离线":!ready?"等待接入":example?"演示模式":"可检查";
        var view=V(WrapText("Windows 便携版    ·    程序按版本存放，存档始终保留在原目录。",13,Sub,M(0,2,0,6)),Rule(12),
            Pair(T("更新来源",15,Ink,true),T(state,13,ready?Mint:Amber,true)));
        view.Children.Insert(1,TransferPanel());
        var local=LocalRelease();
        if(localPackage!=null)view.Children.Insert(0,V(local,Rule(13)));
        var quick=V();quick.Margin=M(0,9,0,0);view.Children.Add(quick);
        var buttons=new WrapPanel{Margin=M(0,10,0,4)};
        for(int i=0;i<3;i++){
            int k=i;
            var click=Named(B(BentoReleases.Names[i],()=>{
                if(installingBuild||k==source)return;
                activeRelease?.Cancel();knownBuild=null;gitRead="";SaveSource(k,Choice().Notify);Nav(5);
            },source==k?Skin.Banner:Lift,source==k?Skin.InkOnAccent:Ink,36),"更新源 · "+BentoReleases.Names[k]);
            click.IsEnabled=BentoReleases.Ready(k)&&!installingBuild;
            buttons.Children.Add(MarginOf(click,M(0,0,7,5)));
        }
        view.Children.Add(buttons);
        view.Children.Add(WrapText(source switch {
            0=>ready?"从 GitHub Releases 检查桌面版，跳过策略源码、图册和预发布版本。":"项目尚未绑定 GitHub 发布仓库。当前版本不会向 GitHub 发送更新请求。",
            1=>"留空只查版本。填写 CDK 后会一并申请下载地址，可能消耗当天次数。CDK 不保存。",
            _=>ready?"从项目维护者指定的国内地址下载完整包。":"为无法直连 GitHub 的玩家预留。待项目提供国内发布地址后即可使用，无需镜像 CDK。"
        },13,Sub));
        var cdk=new PasswordBox{Height=34,VerticalContentAlignment=VerticalAlignment.Center,Padding=M(8,0,8,0),Background=C(Bg),
            Foreground=C(Ink),BorderBrush=C(Line),MaxLength=180,IsEnabled=CanUpdate(source)};
        if(source==0&&!testing&&!example){
            cdk.MaxLength=240;
            var github=V(WrapText("可选，仅限有仓库权限的账号。使用仅授权本仓库 Contents 读取的细粒度令牌。令牌只用于本次会话，切换来源、主题或启用离线时清除。程序无法验证令牌的授权范围，请自行确认只读权限。请勿填写 AI 密钥。",12,Sub,M(0,2,0,7)),cdk);
            var set=B("本次使用",()=>{
                var token=cdk.Password.Trim();cdk.Clear();
                if(!CanUpdate(0)||activeRelease!=null||installingBuild)return;
                if(token.Length==0||!BentoReleases.ValidAccess(token)){ReleaseStatus("需要 GitHub 细粒度只读令牌。");return;}
                gitRead=token;knownBuild=null;updateHint="已设置临时授权，点击检查更新验证。";Nav(5);
            },Lift,Mint);
            var clear=B("清除",()=>{activeRelease?.Cancel();gitRead="";knownBuild=null;cdk.Clear();updateHint="";Nav(5);},Lift,Sub);
            set.IsEnabled=clear.IsEnabled=CanUpdate(0)&&!installingBuild;
            github.Children.Add(H(set,MarginOf(clear,M(7))));
            view.Children.Add(new Expander{Header=gitRead==""?"私有仓库授权  /  可选":"私有仓库授权  /  已设置",Foreground=C(Sub),Content=github,Margin=M(0,6,0,2)});
            forgetMirror=()=>cdk.Clear();cdk.Unloaded+=(_,_)=>cdk.Clear();
        }
        if(source==1){
            view.Children.Add(T("Mirror酱 CDK    /    可选",13,Sub,false,M(0,9,0,5)));view.Children.Add(cdk);
            forgetMirror=()=>cdk.Clear();
            cdk.Unloaded+=(_,_)=>{cdk.Clear();forgetMirror=null;};
        }
        bool startup=Choice().Notify;
        var toggle=StateSwitch("启动时检查",startup,()=>{
            if(installingBuild)return;SaveSource(source,!startup);
            if(startup){activeRelease?.Cancel();if(automaticFood)foodStop?.Cancel();}
            Nav(5);
        });
        toggle.IsEnabled=!installingBuild&&(CanUpdate(source)||startup);
        view.Children.Add(Rule(11));view.Children.Add(Pair(T("启动时检查",15,Ink,true),toggle));
        if(source==0){
            bool auto=Choice().AutoDownload,apply=Choice().AutoApply;
            var get=StateSwitch("后台下载",auto,()=>{SaveSource(source,startup,!auto,false);Nav(5);});
            get.IsEnabled=startup&&CanUpdate(0)&&!installingBuild;
            view.Children.Add(Pair(T("有新版时后台下载",14,Ink,true),get));
            var use=StateSwitch("启动时启用",apply,()=>{SaveSource(source,startup,true,!apply);Nav(5);});
            use.IsEnabled=startup&&auto&&CanUpdate(0)&&!installingBuild;
            view.Children.Add(Pair(T("下次启动启用自动下载的版本",14,Ink,true),use));
        }
        view.Children.Add(WrapText("有匹配的增量包时可少下载，仍需一份完整程序和存档备份的磁盘空间。始终从便携根目录启动。离线可拖入 ZIP。",12,Sub,M(0,3,0,10)));
        var result=WrapText(updateHint!=""?updateHint:!ready?"此来源尚未启用。":offline?"请先关闭严格离线。":"可手动检查最新稳定版。",13,Sub,M(0,9,0,4));
        var install=new Border{Margin=M(0,5,0,3)};
        var check=B("检查更新",()=>{},Skin.Banner,Skin.InkOnAccent);
        if(source==1)cdk.PasswordChanged+=(_,_)=>{using var k=cdk.SecurePassword;check.ToolTip=k.Length==0?"仅查版本":"同时申请下载地址，可能消耗镜像次数";};
        check.IsEnabled=CanUpdate(source)&&!installingBuild;
        var cancel=B("取消",()=>activeRelease?.Cancel(),Lift,Sub);cancel.Visibility=Visibility.Collapsed;
        check.Click+=(_,_)=>_ = Run();
        quick.Children.Add(H(check,MarginOf(cancel,M(10))));quick.Children.Add(result);quick.Children.Add(install);
        if(localPackage==null){view.Children.Add(Rule(10));view.Children.Add(local);}
        view.Children.Add(ShortcutOption());
        if(knownBuild is {Url:not null} remembered&&CanUpdate(source)&&remembered.Source==BentoReleases.Names[source]){
            result.Text="发现桌面版 v"+remembered.Version;
            install.Child=DownloadButtons(remembered);
        }
        view.Unloaded+=(_,_)=>{if(!installingBuild)activeRelease?.Cancel();};
        async Task Run(){
            if(!CanUpdate(source)||ReleaseChannel!=source||activeRelease!=null||!view.IsLoaded)return;
            if(source==1){
                using var key=cdk.SecurePassword;
                if(key.Length!=0&&MessageBox.Show(deskWindow??this,"将向 Mirror酱 申请完整包地址，可能消耗当天下载次数。仅查看版本请取消后清空 CDK。","申请镜像下载地址",MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
                if(activeRelease!=null||!CanUpdate(source)||!view.IsLoaded)return;
            }
            using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(20));
            activeRelease=cts;check.IsEnabled=false;install.Child=null;cancel.Visibility=Visibility.Visible;
            try{
                result.Text="正在检查…";
                var next=await BentoReleases.Check(source,source==1?cdk.Password:source==0?gitRead:"",cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                if(!CanUpdate(source)||ReleaseChannel!=source||!view.IsLoaded)return;
                knownBuild=source==1?null:next;updateHint="";
                if(next==null){result.Text="暂未发现更高版本的 Windows 稳定包。";return;}
                
                result.Text=$"发现 v{next.Version}    ·    "+(next.Url==null?"填写有效 CDK 或切换更新源。":$"{next.Bytes/1048576d:0.0} MiB    ·    完整包");
                if(next.Url!=null)install.Child=DownloadButtons(next);
            }catch(BentoReleases.MirrorError error){Track(Signal.CheckFailed,error);result.Text=error.Message;}
            catch(InvalidDataException e){Track(Signal.PackageRejected,e);result.Text="来源、版本或完整性校验未通过。已停止安装，旧版保留。";}
            catch(System.Net.Http.HttpRequestException e){Track(Signal.CheckFailed,e);result.Text=source==0?BentoReleases.NetworkHint(e):"当前更新源无法连接。请切换来源或稍后再试。";}
            catch(OperationCanceledException){Track(Signal.UpdateStopped);result.Text="操作已取消或超时，旧版保留。";}
            catch(Exception e){Track(Signal.CheckFailed,e);result.Text="未完成。请检查来源、下载权限、磁盘空间或切换更新源。旧版保留。";}
            finally{cdk.Clear();activeRelease=null;cancel.Visibility=Visibility.Collapsed;check.IsEnabled=CanUpdate(source)&&!installingBuild;}
        }
        return view;
    }
}
