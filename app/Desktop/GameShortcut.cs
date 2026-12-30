using WL=Tide.WindowsList;
using System.Threading;
namespace Tide;

// The official client uses a foreground-only system shortcut. If registration
// fails, fall back to input notifications or polling. Only one path may fire.
internal sealed partial class GameShortcut : IDisposable {
    readonly Timer timer;
    ForegroundHotkey? systemTab;
    readonly Func<bool> active;
    readonly Func<int,bool> down;
    readonly Action fire;
    readonly int key;
    int ticking;
    bool held;
    volatile bool stopped;
    internal static int Code(string value)=>value switch{"F7"=>118,"F8"=>119,"F9"=>120,"F10"=>121,_=>9};
    public GameShortcut(string name,Func<bool> active,Func<int,bool> down,Action fire){
        this.active=active;this.down=down;this.fire=fire;key=Code(name);
        timer=new Timer(_=>Sample(),null,Timeout.Infinite,Timeout.Infinite);
    }
    internal void StartSystemTab(Action<int> report){
        systemTab=new ForegroundHotkey(active,fire,report);
        systemTab.Start();
    }
    public void Start(bool ignoreHeld=false,HwndSource? receiver=null){
        held=ignoreHeld&&active()&&down(key);
        if(key==9&&receiver!=null&&AttachTab(receiver))return;
        timer.Change(0,8);
    }
    internal void Sample(){
        if(stopped||Interlocked.Exchange(ref ticking,1)!=0)return;
        try{
            if(stopped||!active())return;
            Edge(down(key));
        }finally{Volatile.Write(ref ticking,0);}
    }
    void Edge(bool pressed){
        if(pressed==held)return;
        held=pressed;
        if(!pressed||modifiers!=0||down(0x12)||down(0x11)||down(0x10)||down(0x5B)||down(0x5C)||stopped)return;
        fire();
    }
    public void Dispose(){stopped=true;systemTab?.Dispose();timer.Dispose();DetachTab();}
}

public sealed partial class Shell {
    GameShortcut? watcher;
    bool pendingHud;
    string lastHudResult="";
    readonly TextBlock shortcutNotice=T("",11,Mint,true);
    // Keep recent overlay actions for this window only. A mouse click or restore
    // must not erase the answer to "did my last two Tab presses arrive?".
    readonly Queue<string> tabHistory=new();
    string lastTabRoute="";
    void TabStatus(string result){
        if(tabHistory.Count>=8)tabHistory.Dequeue();
        tabHistory.Enqueue($"{DateTime.Now:HH:mm:ss.fff}  {result}");
        string details=string.Join(Environment.NewLine,tabHistory);
        shortcutNotice.ToolTip=details;
        System.Windows.Automation.AutomationProperties.SetHelpText(shortcutNotice,details);
    }
    void TabRoute(string route){
        if(route==lastTabRoute)return;
        lastTabRoute=route;TabStatus(route);
        if(lastHudResult=="")shortcutNotice.Text=route+"     ";
    }
    Button? showOnReturn;
    void PauseKey(){
        watcher?.Dispose();watcher=null;
    }
    void WatchGame(WL.Target t){
        if(watcher!=null||testing||example)return;
        GameShortcut? source=null;
        source=new GameShortcut(hotkey,()=>WL.GetForegroundWindow()==t.Handle&&!WL.IsIconic(t.Handle)&&WL.Alive(t),
            key=>WL.GetAsyncKeyState(key)<0,()=>{
                Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
                    if(closed||target!=t)return;
                    if(watcher!=source||!WL.Alive(t)||WL.GetForegroundWindow()!=t.Handle||WL.IsIconic(t.Handle)){
                        if(hotkey=="Tab")TabStatus("Tab · 窗口已切换，已忽略");
                        return;
                    }
                    ToggleFloating(hotkey);
                }));
            });
        watcher=source;
        void Passive(int error=0){
            source.Start(ignoreHeld:true,receiver:PresentationSource.FromVisual(this) as HwndSource);
            if(hotkey!="Tab")return;
            registrationError=error;
            if(error!=0)TabStatus($"Tab · 系统热键注册失败 ({error})");
            TabRoute(source.TabAttached?"Tab · 按键通知已连接":"Tab · 备用检测");
        }
        if(hotkey!="Tab"||!WL.Official(t)){Passive();return;}
        source.StartSystemTab(error=>Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
            if(closed||watcher!=source||target!=t)return;
            if(error==0){registrationError=0;TabRoute("Tab · 系统热键已就绪");}
            else Passive(error);
        })));
    }
    void ToggleFloating(string via){
        guideMuteUntil=floating?Environment.TickCount64+5200:0;
        if(floating)Off();
        else{
            if(previewHud)Nav(currentPage);
            floating=true;RefreshHud();
            if(autoScan&&focused&&!busy&&!run.Done)nextCapture=0;
        }
        string message=floating&&panel is {IsVisible:true}&&bounds.w>0?"浮栏已创建":floating?"浮栏定位失败":"浮栏已收起";
        Track(!floating?Signal.Hidden:panel is {IsVisible:true}&&bounds.w>0?Signal.Opened:Signal.PositionFailed);
        lastHudResult=$"{DateTime.Now:HH:mm:ss}  {via}  ·  {message}";
        if(via=="Tab")TabStatus("Tab · "+message);
        shortcutNotice.Text=lastHudResult+"     ";
        Say(lastHudResult);
    }
    void ArmHud(bool on){
        pendingHud=on;
        if(showOnReturn==null)return;
        showOnReturn.Content=T(on?"取消呼出":"呼出浮栏",13,on?Bg:Mint,true);
        showOnReturn.Background=C(on?Mint:Slate);
    }
    void AskForHud(){
        if(example){Demo();return;}
        if(pendingHud){ArmHud(false);Say("已取消下次呼出。");return;}
        if(target==null||!WL.Alive(target))TryAuto();
        if(target==null||!WL.Alive(target)){Say("请先在「选择窗口」里连接明日方舟。");return;}
        ArmHud(true);Say("已准备好，切回游戏即显示浮栏，无需按键。");
    }
    void ConsumeHud(){
        if(!pendingHud)return;
        ArmHud(false);if(!floating)ToggleFloating("手动呼出");
    }
    // A separate opaque surface remains usable if full-sized layered windows aren't composited.
    Window? stripWindow;
    long verifyOrderAt;
    (int x,int y,int w,int h) stripBounds;
    void CloseStrip(){
        stripWindow?.Close();stripWindow=null;stripBounds=default;
    }
    void PositionStrip(int x,int y,int width,int height){
        if(!floating||mode!=""||testing){CloseStrip();return;}
        if(stripWindow==null){
            var map=B("",()=>TogglePanel("地图"),Mint,Bg,34,null,0);
            map.Content=H(Skin.Emblem(21,Skin.InkOnAccent),T("小刻   地图",14,Bg,true,M(8)));
            map.ToolTip="打开"+Skin.Name+"地图";map.BorderThickness=M(0,0,0,2);map.BorderBrush=C(Skin.Tab);
            map.Width=115;map.Focusable=false;
            var hide=B("",()=>ToggleFloating("鼠标"),"#99292F",Ink,34,"\uE8BB",0);hide.Width=32;hide.Focusable=false;
            System.Windows.Automation.AutomationProperties.SetName(map,"小刻地图");
            System.Windows.Automation.AutomationProperties.SetName(hide,"收起浮栏");
            var strip=new Window{WindowStyle=WindowStyle.None,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,
                ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Background=C(Mint),
                Left=-3000,Top=-3000,Width=147,Height=34,FontFamily=FontFamily,Topmost=true,Title="小刻的肉鸽便当快捷入口",
                Content=new Viewbox{Stretch=Stretch.Fill,Child=H(map,hide)}};
            strip.SourceInitialized+=(_,_)=>{
                var h=new WindowInteropHelper(strip).Handle;
                WL.SetStyle(h,-20,new IntPtr(WL.GetStyle(h,-20).ToInt64()|0x08000080L));
            };
            stripWindow=strip;strip.Show();
        }
        int sw=Math.Clamp((int)(width*.105),130,360),sh=(int)Math.Round(sw*34/147d);
        var wanted=(x+Math.Max(8,width/80),y+height/8,sw,sh);
        if(wanted==stripBounds&&Environment.TickCount64<verifyOrderAt)return;
        var hwnd=new WindowInteropHelper(stripWindow).Handle;
        if(WL.SetWindowPos(hwnd,new IntPtr(-1),wanted.Item1,wanted.Item2,sw,sh,0x50))stripBounds=wanted;
        verifyOrderAt=Environment.TickCount64+1800;
    }
}
