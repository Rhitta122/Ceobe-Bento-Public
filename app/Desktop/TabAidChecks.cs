using System.ComponentModel;
using System.Threading;
using WL=Tide.WindowsList;

namespace Tide;
public sealed partial class Shell
{
    void CheckTabAid(Action<bool,string> ok,Action<string,int,int> draw,Action<string> tap,Func<string,Button> button,
        Action<FrameworkElement,int,int,string> paint)
    {
        ok(testing&&!example&&forceOffline&&tabSession==null&&tabLink?.Visibility==Visibility.Collapsed,"独立档案未连接时不提示权限");
        string saved=JsonSerializer.Serialize(run);
        var game=new WL.Target(new IntPtr(10),123,"明日方舟");
        ok(!TabSession.Eligible(game with{Handle=IntPtr.Zero}),"无效窗口不能启动助手");
        ok(TabSession.IsGame("明日方舟","Arknights")&&TabSession.IsGame("Arknights","ARKNIGHTS")&&
            !TabSession.IsGame("明日方舟","ArknightsEmulator")&&!TabSession.IsGame("其他","Arknights"),"只接受与助手一致的官服进程");
        ok(TabSession.Same(game,game with{Title="Arknights"})&&!TabSession.Same(game,game with{Pid=124})&&
            !TabSession.Same(game,game with{Handle=new IntPtr(11)}),"换主题复用同一连接，换进程或窗口不复用");
        foreach(bool sample in new[]{false,true})foreach(bool pc in new[]{false,true})
            foreach(var key in new[]{"Tab","F7","F8","F9","F10"}){
                bool y=TabNotice.Supported(sample,pc,key);
                ok(y==(!sample&&pc&&key=="Tab"),"请求范围 "+sample+" / "+pc+" / "+key);
                if(!y)ok(!ShortcutHint(sample,true,key,pc).Contains("授权"),"模拟器、改键与演示不提示授权");
            }
        var clock=new TabInvitation();
        ok(!clock.Request(150,true)&&!clock.Request(3949,true)&&clock.Request(3950,true),"授权前可见说明至少 3.8 秒");
        ok(!clock.Request(5000,true)&&!clock.Request(5001,true,true),"已请求后切主题或连点不重复");
        var deferred=new TabInvitation();
        ok(!deferred.Request(11,true)&&!deferred.Request(13,false)&&!deferred.Request(4000,true)&&
            deferred.Request(4100,true,true),"切走、后台或最小化不主动请求");
        var returned=new TabInvitation(true);
        ok(!returned.Request(6,true)&&!returned.Request(12000,true)&&returned.Request(12001,true,true),"同局改键后再切回需主动确认");
        ok(TabNotice.Error(new Win32Exception(1223))==TabFault.Declined&&TabNotice.Error(new UnauthorizedAccessException())!=TabFault.Declined,
            "仅 Windows 1223 按取消授权处理");
        ok(TabNotice.Error(new FileNotFoundException())==TabFault.Missing&&TabNotice.Error(new Win32Exception(2))==TabFault.Missing,"缺文件不误报取消");
        ok(TabNotice.Exit(3)==TabFault.NotElevated&&TabNotice.Exit(4)==TabFault.WrongGame&&TabNotice.Exit(5)==TabFault.WrongDirectory&&
            TabNotice.Exit(6)==TabFault.Duplicate&&TabNotice.Exit(7)==TabFault.Exited,"核对助手退出原因");
        using(var f=File.OpenRead(TabSession.HelperPath)){
            ok(TabSession.MatchesBuild(f)&&!TabSession.MatchesBuild(new MemoryStream(new byte[f.Length])),"重试沿用同版本校验");
        }
        using(var old=new TabSession(game)){
            using var ended=EventWaitHandle.OpenExisting(old.Prefix+"stop");
            using var dirty=EventWaitHandle.OpenExisting(old.Prefix+"press");
            dirty.Set();old.Dispose();
            using var again=new TabSession(game,true);
            ok(ended.WaitOne(0)&&old.Prefix!=again.Prefix&&!again.TakePress()&&!again.Ready,"重连发出终止信号且旧按键不进入新会话");
        }
        // No actual window, system registration, elevation or external writes.
        void shot(string name,int w=1366,int h=768)=>draw(name,w,h);
        bool Visible()=>tabBanner.Visibility==Visibility.Visible;
        TabNotice State(TabFault f=TabFault.None,bool sent=true,bool launched=false,bool ready=false,
            bool active=false,bool passive=false,bool delayed=false,bool manual=false,int registration=0)=>
                TabNotice.Describe(f,sent,launched,ready,active,passive,delayed,manual,registration);
        void Set(TabNotice n)=>SetTabAid(n);
        var demo=new Shell(db,true,true,true,true){ShowActivated=false,ShowInTaskbar=false,target=game,tabFixture=game};
        demo.SyncTabSession();
        ok(demo.tabLink?.Visibility==Visibility.Collapsed&&tabSession==null&&demo.simulatedStarts==0,"演示模式不接管按键或提示权限");
        demo.Close();
        hotkey="Tab";tabFixture=game;target=game;tabOffered.Remove(game.Pid);
        showOnReturn!.Visibility=Visibility.Visible;
        Bar();Say("测试连接 · 未连接真实游戏");
        SyncTabSession();
        var trigger=tabAid;
        ok(trigger.State==TabState.Intro&&!ReadTab(game,out _),"说明阶段仍接普通按键");
        void Cancel(){tabSession!.Fault=TabNotice.Error(new Win32Exception(1223));RefreshTabAid(false);}
        void Online(){
            using var e=EventWaitHandle.OpenExisting(tabSession!.Prefix+"ready");
            e.Set();RefreshTabAid(false);
        }
        shot("intro",950,580);
        ok(tabLink!.ActualWidth>70&&Visible()&&tabBanner.ActualHeight<=90&&trigger.Text.Contains("Tide.Tab.exe"),"标题旁自助入口与用途可见");
        tap("连接 · Tab · 暂不授权");
        ok(simulatedStarts==0&&tabAid.State==TabState.Manual&&tabAid.MayRetry,"跳过后只提供手动入口");
        tap("连接 · Tab · 授权助手");
        ok(simulatedStarts==1&&!tabAid.MayRetry&&tabAid.State==TabState.Waiting,"等待权限答复不显示重复申请");
        var cancel=State(TabFault.Declined);
        Cancel();var declined=tabSession;
        SyncTabSession();RefreshTabAid();
        ok(declined==tabSession&&tabAid==cancel&&simulatedStarts==1&&!ReadTab(game,out _),"取消后切主题不循环授权，恢复普通检测");
        shot("cancelled");shot("cancelled-small",950,580);
        ok(Visible()&&cancel.Text.Contains("Windows")&&cancel.Text.Contains("Tide.Tab.exe")&&cancel.Text.Contains("普通按键"),"取消后有恢复入口与普通检测说明");
        var stale=button("连接 · Tab · 重新授权");
        tap("连接 · Tab · 重新授权");
        stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ok(simulatedStarts==2&&declined!=tabSession&&tabAid.State==TabState.Waiting&&ReadTab(game,out var pressed)&&!pressed,
            "旧按钮二次点击无效，等待时不同时启用两个监听");
        var connected=tabSession;
        SyncTabSession();
        ok(connected==tabSession&&simulatedStarts==2,"等待阶段切主题不重开连接");
        Set(State(launched:true));shot("connecting");
        ok(!tabAid.MayRetry&&tabAid.State==TabState.Starting,"尚未连接时不猜权限错误");
        Set(State(launched:true,delayed:true));shot("slow",950,580);
        ok(tabAid.MayRetry&&tabAid.State==TabState.Slow,"进程已启动且迟迟未就绪可重连");
        Online();
        ok(!Visible()&&tabAid.State==TabState.Ready&&tabAid.Text.Contains("切回"),"重试成功清除主窗口错误并提示前台条件");
        tap("Tab 没反应？");shot("ready",950,580);
        ok(optionsSection==1&&currentPage==5&&tabHelpPane?.Visibility==Visibility.Visible,"标题可直达设置第二组快捷键");
        Set(State(launched:true,ready:true,active:true));
        ok(tabAid.Text.Contains("Ctrl")&&!tabAid.MayRetry,"助手已就绪仅排查组合键，不推断授权失败");
        Set(State(launched:true,ready:true,active:true,passive:true));
        ok(tabAid.State==TabState.Passive&&!tabAid.Text.Contains("已占用"),"非独占不直接断言冲突");
        Set(State(TabFault.Declined,registration:1409));
        ok(tabAid.Text.Contains("已占用"),"系统明确报告冲突才显示占用");
        Set(State(TabFault.Declined,registration:5));
        ok(!tabAid.Text.Contains("已占用")&&tabAid.Text.Contains("备用检测"),"其他错误不误报占用");
        foreach(var fail in Enum.GetValues<TabFault>().Where(f=>f!=TabFault.None)){
            Set(State(fail,ready:true));
            ok(Visible()&&tabAid.State!=TabState.Ready&&tabAid.MayRetry==(fail is not (TabFault.WrongGame or TabFault.Busy)),
                "故障压过旧就绪信号 "+fail);
        }
        Set(State(TabFault.Missing));shot("missing",950,580);
        ok(tabAid.Retry=="重新检查"&&tabAid.Text.Contains("解压"),"文件缺失提示完整解压");
        Set(State(TabFault.Mismatch));shot("mismatch");
        ok(tabAid.Head.Contains("版本")&&!tabAid.Text.Contains("取消"),"版本不符不诱导直接提权");
        Cancel();tap("连接 · Tab · 收起");shot("settings",950,580);shot("settings-150",1280,720);
        ok(!Visible()&&tabHelpPane?.Visibility==Visibility.Visible,"主界面收起后设置仍可重试");
        tap("设置 · Tab · 重新授权");ok(simulatedStarts==3,"设置重试一次");
        deskWindow=new Window{ShowActivated=false,ShowInTaskbar=false};FillDesk();
        paint(deskBody,940,584,"detached");
        var retry=tabHelpPane!.Child;
        Online();
        ok(!Visible()&&tabHelpPane.Child!=retry&&tabAid.State==TabState.Ready,"独立设置打开时同步刷新");
        deskBody.Child=null;deskWindow.Close();deskWindow=null;Cancel();Nav(5);
        tap("设置 · Tab · 改用 F7");shot("other-key",950,580);
        ok(hotkey=="F7"&&!Visible()&&tabLink.Visibility==Visibility.Collapsed&&tabHelpPane!.Visibility==Visibility.Collapsed&&
            db.Setting("key")=="F7"&&simulatedStarts==3,"改键清理提示且不再申请");
        ok(tabSession==null,"改键时旧会话已释放");
        SetGameKey("Tab");RefreshTabAid();
        ok(tabAid.State==TabState.Manual&&simulatedStarts==3,"同一游戏从 F7 改回 Tab 不自动弹出");
        target=game with{Pid=122};SyncTabSession();
        ok(!Visible()&&tabSession==null&&tabLink.Visibility==Visibility.Collapsed,"切到模拟器不沿用前一窗口授权");
        target=null;tabFixture=null;tabOffered.Remove(game.Pid);
        ok(!Visible()&&tabSession==null&&JsonSerializer.Serialize(run)==saved,"测试与演示零提权，探索档案不变");
    }
}
