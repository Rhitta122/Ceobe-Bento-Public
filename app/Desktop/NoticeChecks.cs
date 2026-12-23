namespace Tide;
public sealed partial class Shell {
    void CheckNotices(Action<bool,string> check,Action<string,int,int> paint,Action<string> tap){
        if(!testing||!example||IsLoaded||ReferenceEquals(sharedNews,news))throw new InvalidOperationException();
        string original=JsonSerializer.Serialize(run);
        bool drop=AllowDrop;
        offline=false; // Isolated CLI test + demo guards still prevent all network access.
        bool Has(string text)=>ThemeElements<TextBlock>(noticeLayer).Any(x=>x.Text.Contains(text));
        void Fit(int w,int h,string title){
            paint(title,w,h);
            var panel=(Border)noticeLayer.Child;
            check(panel.ActualWidth<=w-30&&panel.ActualHeight<=h-24&&panel.ActualWidth>450&&panel.ActualHeight>145,
                title+" · 弹窗尺寸");
            foreach(var b in ThemeElements<Button>(panel)){
                check(b.ActualWidth>8&&b.ActualHeight>=28&&b.ActualWidth<=panel.ActualWidth,title+" · "+System.Windows.Automation.AutomationProperties.GetName(b));
            }
        }
        check(!Reading&&BoardDue&&!File.Exists(NoticeFile)&&!CanPrompt(false),"初次启动待显示，后台不弹");
        floating=true;check(!CanPrompt(true),"浮栏期间暂缓");floating=false;
        previewHud=true;check(!CanPrompt(true),"预览期间暂缓");previewHud=false;
        PresentNotice();
        Fit(1366,768,"first");
        check(IsBoard&&Has("警惕仿冒")&&Has(BentoReleases.Repository)&&!AllowDrop,"公告首屏含警示、发布仓库，挡住误拖入");
        Fit(950,580,"small");
        check(ThemeElements<ScrollViewer>(noticeLayer).First().ScrollableHeight<1,"窄屏首屏完整可读");
        foreach(var topic in NoticeTopics.Skip(1))tap("公告分类 · "+topic);
        check(Has("使用与风险提示")&&Has("AI 复盘"),"公告内可重读使用声明");
        tap("公告分类 · 长期公告");check(Has("非官方助手"),"长期公告");
        tap("公告分类 · 安全警示");Fit(1120,684,"safety");
        check(Has("UID")&&Has("验证码"),"安全提示涵盖反馈脱敏");
        muteBox!.IsChecked=true;tap("公告分类 · 使用指南");
        check(Has("Tab")&&muteBox!.IsChecked==true,"切页保持勾选");
        tap("确认公告");check(!Reading&&AllowDrop==drop&&!BoardDue,"关闭还原窗口，当前会话不重复");
        news=new();noticePref=null;
        check(!BoardDue&&Notices.Muted==NoticeStamp,"从隔离目录重读已确认公告");
        tap("打开公告");check(muteBox!.IsChecked==true,"可从标题栏重新打开");
        muteBox.IsChecked=false;tap("关闭公告");news=new();noticePref=null;
        check(BoardDue,"取消勾选后下次启动显示");
        PresentNotice();muteBox!.IsChecked=true;DismissNotice();news=new();
        var local=BentoReleases.Current;
        var future=new Version(local.Major,local.Minor,local.Build+1);
        string Feed(Version v,string body,bool draft=false,bool pre=false,bool wrong=false){
            var name=BentoReleases.Filename(v);
            var url="https://github.com/"+(wrong?"other/fork":BentoReleases.Repository)+"/releases/download/v"+v+"/"+name;
            return JsonSerializer.Serialize(new[]{new{tag_name="v"+v,body,draft,prerelease=pre,
                assets=new[]{new{name,state="uploaded",browser_download_url=url,size=244541144,digest="sha256:"+new string('b',64)}}}});
        }
        string marked="<!-- bento:notice -->\n演示 · 请先检查本局记录。\n<!-- /bento:notice -->";
        string? Text(string s)=>BentoReleases.InstalledBulletin(s);
        check(Text(Feed(local,marked,true))==null&&Text(Feed(local,marked,pre:true))==null&&
            Text(Feed(local,marked,wrong:true))==null&&Text(Feed(future,marked))==null,"拒绝草稿、预发版、其他仓库及其他版本的同版公告");
        check(Text(Feed(local,marked[..35]))==null&&Text(Feed(local,marked.Replace("演示",new string('a',1500))))==null&&
            Text(Feed(local,marked.Replace("演示","\u202e")))==null&&Text("[{}]")==null,"公告缺损、过长、方向控制和无关条目不采用");
        ReceiveBulletin(Text(Feed(local,marked))!);
        check(BoardDue,"内容变化后恢复提示");PresentNotice();
        Fit(1050,660,"amendment");
        check(Has("请先检查本局")&&!muteBox!.IsChecked.GetValueOrDefault(),"同版新公告未继承免打扰");
        muteBox!.IsChecked=true;DismissNotice();news=new();noticePref=null;
        ReceiveBulletin(Text(Feed(local,marked))!);
        check(!BoardDue&&Notices.Message.Contains("演示"),"离线缓存和相同正文免重复");
        ReceiveBulletin("");news=new();noticePref=null;
        check(Notices.Message==""&&!BoardDue,"撤下公告后下次启动仍尊重原选择");
        var build=BentoReleases.DesktopFeed(Feed(future,"演示 · 本地模拟版本，本次没有联网下载。"),out _)!;
        check(build.Version==future&&build.Notes.Contains("演示")&&!CanUpdate(0),"复用桌面正式版解析，演示档禁连");
        news.Offer=build;PresentNotice();Fit(1100,660,"available");
        check(!IsBoard&&Has("发现新版本")&&Has("模拟版本")&&!Has("新版已校验"),"已静音公告不能阻止新版提示");
        tap("更新稍后");PresentNotice();check(!Reading&&news.Later==OfferId,"稍后不重复提示同一版本");
        news.Later="";PresentNotice();tap("查看更新");
        check(currentPage==5&&optionsSection==7&&!showResources&&!Reading,"查看更新进入程序更新页");
        Nav(HomeIndex);
        tap("打开公告");
        var slot=new UpdateSlots.Slot(future,build.Digest);
        QueuePrepared(slot);PresentNotice();
        check(IsBoard,"校验完成不叠加公告");
        tap("确认公告");PresentNotice();Fit(950,580,"ready");
        check(!IsBoard&&Has("新版已校验")&&Has("备份")&&news.Pending==slot,"完成提示区分发现与就绪");
        bool restart=UpdateSlots.Restart;
        tap("立即重启小刻");
        check(Reading&&UpdateSlots.Restart==restart,"测试模式禁止真实重启");
        tap("更新稍后");PresentNotice();check(!Reading&&news.Pending==slot,"稍后保留已校验文件");
        news=new();QueuePrepared(slot,true);PresentNotice();Fit(1150,670,"scheduled");
        check(Has("已按你的设置")&&Has("管理更新"),"自动启用已安排时仍告知玩家");
        tap("管理更新");check(!Reading&&optionsSection==7&&!showResources,"已安排的更新可回设置调整");
        news=new();
        offline=true;tap("打开公告");tap("公告分类 · 版本更新");
        Fit(950,580,"offline");
        check(Has("严格离线")&&!CanUpdate(0)&&!ResourceOnline,"离线仅显示本地更新说明");
        tap("公告 · 资源更新");check(showResources&&optionsSection==7&&!Reading,"前往资源更新");
        File.WriteAllText(NoticeFile,"{");noticePref=null;news=new();
        check(BoardDue&&Notices.Message==""&&original==JsonSerializer.Serialize(run),"损坏偏好退回内置公告，不改本局存档");
    }
}
