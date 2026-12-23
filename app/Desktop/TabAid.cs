using System.Threading;
using WL=Tide.WindowsList;
namespace Tide;

// A missed key is not a permission test. All error text comes from observed
// startup, foreground or registration states. No checking the player's input.
internal enum TabFault { None, Declined, Missing, Mismatch, Unavailable, NotElevated, WrongGame, WrongDirectory, Duplicate, Exited, Busy }
internal enum TabState { Hidden, Intro, Manual, Waiting, Starting, Slow, Ready, Passive, Cancelled, File, Window, Failure }
internal readonly record struct TabNotice(TabState State,string Head,string Text,string Retry="")
{
    internal bool Banner=>State is not (TabState.Hidden or TabState.Ready);
    internal bool MayRetry=>!string.IsNullOrEmpty(Retry);
    internal static TabFault Exit(int code)=>code switch{
        3=>TabFault.NotElevated,4=>TabFault.WrongGame,5=>TabFault.WrongDirectory,
        6=>TabFault.Duplicate,_=>TabFault.Exited
    };
    internal static TabFault Error(Exception ex)=>ex switch{
        System.ComponentModel.Win32Exception {NativeErrorCode:1223}=>TabFault.Declined,
        FileNotFoundException or DirectoryNotFoundException or System.ComponentModel.Win32Exception {NativeErrorCode:2 or 3}=>TabFault.Missing,
        _=>TabFault.Unavailable
    };
    internal static bool Supported(bool demo,bool official,string key)=>!demo&&official&&key=="Tab";
    internal static TabNotice Describe(TabFault fault,bool sent,bool launched,bool ready,bool active,bool passive,
        bool delayed,bool manual,int registration=0)
    {
        string fallback=registration==1409?" 系统报告按键已占用。可改用 F7–F10。":
            registration!=0?" 系统未能注册 Tab，已尝试备用检测。":" 已保留普通按键检测。";
        const string use="只给独立热键助手 Tide.Tab.exe 管理员权限，主程序保持普通权限。";
        if(fault!=TabFault.None)return fault switch{
            TabFault.Declined=>new(TabState.Cancelled,"Tab 辅助权限已取消","若游戏内没反应，点「重新授权」，核对 Windows 管理员提示中的 Tide.Tab.exe 后选「是」。"+fallback,"重新授权"),
            TabFault.Missing=>new(TabState.File,"没有找到 Tide.Tab.exe","请从同一版本完整压缩包重新解压到新目录，核对安全软件的记录。"+fallback,"重新检查"),
            TabFault.Mismatch=>new(TabState.File,"Tab 助手与主程序版本不符","已停止启动。请使用同一版本完整解压的文件，勿混用其他目录的助手。"+fallback,"重新检查"),
            TabFault.WrongDirectory=>new(TabState.File,"助手未能核对安装目录","请从同一目录启动完整版本，并确认没有混用旧文件。"+fallback,"重新检查"),
            TabFault.WrongGame=>new(TabState.Window,"请重新选择游戏窗口","官服 PC 游戏窗口已失效或无法核对。请在「选择窗口」里重新连接。"),
            TabFault.NotElevated=>new(TabState.Failure,"Tab 助手未取得授权",use+fallback,"重新授权"),
            TabFault.Duplicate=>new(TabState.Failure,"同一窗口已有热键助手","请确认另一份便当已正常退出，再重新连接。"+fallback,"重新连接"),
            TabFault.Busy=>new(TabState.Waiting,"另一次权限请求尚未结束","请先处理原来的 Windows 确认窗口，不要重复授权。"),
            _=>new(TabState.Failure,"Tab 助手未能运行","请核对同目录的 Tide.Tab.exe 和目标游戏窗口。"+fallback,"重新连接")
        };
        if(!sent)return manual?
            new(TabState.Manual,"Tab 没反应？",use+" 也可改用 F7–F10。"+fallback,"授权助手"):
            new(TabState.Intro,"即将请求 Tab 辅助权限",use+" 请在 Windows 提示中核对文件名。");
        if(!ready){
            if(!launched)return new(TabState.Waiting,"等待 Windows 确认","如出现权限提示，请核对 Tide.Tab.exe 后再选择。取消后仍可改键。");
            if(delayed)return new(TabState.Slow,"Tab 助手尚未就绪","进程已启动，连接还未完成。可稍候或点「重新连接」，也可先改用 F7。","重新连接");
            return new(TabState.Starting,"正在连接 Tab 助手","等待助手就绪，无需再次授权。");
        }
        if(passive)return new(TabState.Passive,"Tab 未能独占",(active?"助手仍在检测按键。":"切回游戏可重新检查。")+"请检查其他程序的快捷键，或改用 F7–F10。");
        return new(TabState.Ready,"Tab 助手已就绪",active?"在游戏内单按 Tab。先松开 Alt、Ctrl、Shift 和 Windows 键。":
            "请切回已连接的游戏，松开组合键后单按 Tab。窗口在后台或最小化时快捷键暂停。");
    }
}

// The initial explanation must be visible in the active assistant window.
// Background launches and returning from a cancelled request never auto-prompt.
internal sealed class TabInvitation
{
    const int NoticeMilliseconds=3800;
    long since=-1;
    internal bool ManualOnly{get;private set;}
    internal bool Sent{get;private set;}
    internal TabInvitation(bool manual=false){ManualOnly=manual;}
    internal void Later(){if(!Sent)ManualOnly=true;}
    internal bool Request(long now,bool visible,bool click=false)
    {
        if(Sent)return false;
        if(!click){
            if(!visible){Later();return false;}
            if(ManualOnly)return false;
            if(since<0)since=now;
            if(now-since<NoticeMilliseconds)return false;
        }
        Sent=true;return true;
    }
}

public sealed partial class Shell
{
    TabNotice tabAid;
    TabState? tabMuted;
    readonly Border tabBanner=new(){Visibility=Visibility.Collapsed};
    Border? tabHelpPane;
    Button? tabLink;
    void ShowTabHelp(){optionsSection=1;Nav(5);}
    void SetGameKey(string name){
        if(hotkey==name)return;
        PauseKey();hotkey=name;db.Set("key",hotkey);
        lastHudResult=lastTabRoute=shortcutNotice.Text="";
        SetTabAid(default);SyncTabSession();Nav(5);
    }
    static string ShortcutHint(bool demo,bool connected,string key,bool eligible){
        if(demo)return "演示模式只预览浮栏，不接管键盘。";
        if(!connected)return "选择游戏窗口后，切回游戏单按 "+key+"。可用主窗口「呼出浮栏」代替按键。";
        if(!eligible||key!="Tab")return "切回所选游戏窗口单按 "+key+"。若与游戏冲突，请换一个按键。";
        return "只在官服 PC 游戏前台单按 Tab。悬停底栏查看本次按键记录。";
    }
    void SetTabAid(TabNotice next){
        if(tabAid==next)return;
        if(tabAid.State!=next.State||tabAid.Head!=next.Head)tabMuted=null;
        tabAid=next;
        bool enabled=next.State!=TabState.Hidden;
        if(tabLink!=null){
            tabLink.Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
            tabLink.ToolTip=enabled?next.Head+"\n"+next.Text:null;
            SetWindowLabel();
        }
        RenderTabBanner();
        RenderTabPane();
    }
    void RenderTabPane(){
        if(tabHelpPane==null)return;
        bool visible=tabAid.State!=TabState.Hidden;
        tabHelpPane.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        tabHelpPane.Child=visible?TabAidRow(true):null;
    }
    void RenderTabBanner(){
        bool show=tabAid.Banner&&tabMuted!=tabAid.State;
        tabBanner.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        tabBanner.Child=show?TabAidRow(false):null;
    }
    UIElement TabAidRow(bool sheet){
        var note=tabAid;
        var group=H();
        var link=tabSession;
        int generation=epoch;
        bool Current()=>!closed&&tabAid==note&&generation==epoch&&hotkey=="Tab"&&link==tabSession;
        string tag=sheet?"设置 · Tab · ":"连接 · Tab · ";
        void ButtonFor(string title,Action fn,bool primary=false){
            var b=Named(B(title,()=>{if(Current())fn();},primary?Skin.Banner:Skin.Tile,primary?Skin.InkOnAccent:Ink,30,null,11),tag+title);
            b.Margin=M(6,0,0,0);
            group.Children.Add(b);
        }
        void Invite(bool later)=>RetryHelper(later);
        if(note.MayRetry)ButtonFor(note.Retry,()=>Invite(false),true);
        if(note.State==TabState.Intro)ButtonFor("暂不授权",()=>Invite(true));
        if(sheet){
            ButtonFor("改用 F7",()=>SetGameKey("F7"));
            ButtonFor(pendingHud?"取消呼出":"呼出浮栏",()=>{
                if(testing||example)return;
                AskForHud();
                if(deskWindow!=null)deskWindow.Close();else RenderTabPane();
            });
        }else{
            ButtonFor("改键",ShowTabHelp);
            if(note.State!=TabState.Intro){
                var close=Named(B("",()=>{if(Current()){tabMuted=note.State;RenderTabBanner();}},"Transparent",Sub,30,"\uE8BB",8),tag+"收起","收起提示，随时可从右上角查看");
                group.Children.Add(MarginOf(close,M(6)));
            }
        }
        string accent=note.State is TabState.Ready or TabState.Intro or TabState.Manual or TabState.Starting or TabState.Waiting?Skin.Accent:Amber;
        var title=T(note.Head,14,accent,true);
        var description=WrapText(note.Text,sheet?13:12,Ink,M(0,2,8,0));
        UIElement body;
        if(sheet){
            var detail=WrapText("仅 Tide.Tab.exe 需管理员权限。也可点「呼出浮栏」后切回游戏，或用 F7–F10。",12,Sub,M(0,4,0,10));
            body=V(title,description,detail,group);
        }else{
            group.VerticalAlignment=VerticalAlignment.Center;
            body=Pair(V(title,description),group);
        }
        return new Border{Child=body,Padding=sheet?M(14,11,14,12):M(12,6,9,6),BorderBrush=C(accent),
            BorderThickness=M(3),Background=C(sheet?Skin.Tile:Skin.Surface),Margin=M(0,0,0,sheet?15:0)};
    }
}
