using WL=Tide.WindowsList;
namespace Tide;

public sealed partial class Shell{
    [DllImport("user32.dll")]static extern bool PostThreadMessageW(uint thread,uint message,IntPtr param,IntPtr data);
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    static void CheckSystemShortcut(Action<bool,string> check){
        // Test the actual Windows queue using a throwaway chord. Never reserve
        // Tab on the user's desktop or send any key events to another program.
        const uint vk=0x87,mods=7;
        const int other=0x5442;
        int enabled=1,hits=0,error=-1;
        using var ready=new System.Threading.ManualResetEventSlim();
        using var worker=new ForegroundHotkey(()=>System.Threading.Volatile.Read(ref enabled)!=0,
            ()=>System.Threading.Interlocked.Increment(ref hits),e=>{error=e;ready.Set();},vk,mods);
        bool Send(uint flags)=>PostThreadMessageW(worker.ThreadId,0x312,new IntPtr(ForegroundHotkey.Id),new IntPtr((vk<<16)|flags));
        bool Available(){
            if(!RegisterHotKey(IntPtr.Zero,other,mods,vk))return false;
            UnregisterHotKey(IntPtr.Zero,other);return true;
        }
        worker.Start();
        check(ready.Wait(1000)&&error==0&&!Available(),"Windows 测试热键由独立队列独占，使用测试组合键");
        check(Send(0)&&Send(mods)&&Send(mods)&&System.Threading.SpinWait.SpinUntil(()=>System.Threading.Volatile.Read(ref hits)==2,800),
            "向本进程队列投递两次有效通知，忽略不匹配的组合键");
        ready.Reset();System.Threading.Volatile.Write(ref enabled,0);
        check(System.Threading.SpinWait.SpinUntil(Available,800)&&hits==2,"离开目标前台时释放系统热键，主窗口阻塞也能释放");
        Send(mods);System.Threading.Volatile.Write(ref enabled,1);
        check(ready.Wait(1000)&&error==0&&!Available()&&hits==2,"重新进入后成功注册，忽略失焦期间的旧通知");
        worker.Dispose();
        check(Available(),"关闭助手后系统热键已释放");
    }
    void CheckTabSession(Action<bool,string> check){
        using(var exe=File.OpenRead(TabSession.HelperPath)){
            check(TabSession.MatchesBuild(exe),"自动启动的辅助程序与编译时嵌入的版本一致");
            using var wrong=new MemoryStream(new byte[exe.Length]);
            check(!TabSession.MatchesBuild(wrong),"拒绝同名同大小但内容不符的辅助程序");
        }
        var gate=new TabGate();
        using var link=new TabSession(target!);
        using var ready=System.Threading.EventWaitHandle.OpenExisting(link.Prefix+"ready");
        using var press=System.Threading.EventWaitHandle.OpenExisting(link.Prefix+"press");
        using var stop=System.Threading.EventWaitHandle.OpenExisting(link.Prefix+"stop");
        ready.Set();
        check(link.Ready&&!link.TakePress()&&tabSession==null,"测试窗口只用隔离信号，不启动提权或自动触发");
        int count=0;
        void Sample(long ms,bool down,bool modified=false){
            if(gate.Sample(ms,down,modified))press.Set();
            if(link.TakePress()){count++;ToggleFloating("Tab");}
        }
        Sample(0,true);Sample(400,true);
        check(count==0,"切回游戏时忽略已经按住的 Tab");
        Sample(410,false);Sample(490,false);Sample(500,true,true);Sample(720,true);
        check(count==0,"Alt+Tab 松开 Alt 后仍不触发");
        Sample(730,false);Sample(800,false);Sample(900,true);
        Sample(950,false);Sample(970,true);Sample(1088,true);Sample(1621,true);Sample(3300,true);
        check(count==1&&floating&&!link.TakePress(),"一次按住，短暂抖动和第 188、721 毫秒的重复按下均不二次触发");
        Sample(3400,false);Sample(3470,false);Sample(3490,true);
        check(count==2&&!floating,"稳定松开再按正常收起");
        Sample(3500,false);Sample(3570,false);Sample(3678,true);
        check(count==2&&!floating,"188 毫秒内额外的按下边沿被过滤");
        Sample(3690,false);Sample(3770,false);Sample(3800,true);
        Sample(3830,false);Sample(3910,false);Sample(4100,true);
        check(count==4&&!floating,"间隔 300 毫秒的两次独立短按均能触发");
        gate.Reset();Sample(5000,true);
        check(count==4,"失焦后不能从按住状态重新触发");
        link.Dispose();check(stop.WaitOne(0),"断开连接通知辅助程序退出");
    }
    internal async Task SamiWindowCheck(string path,string file){
        void Check(bool x,string name){
            if(!x)throw new Exception(name+" "+status.Text);
            File.AppendAllText(Path.Combine(path,"sami-window.txt"),"通过  "+name+Environment.NewLine);
        }
        ShowActivated=false;ShowInTaskbar=false;Opacity=0;WindowStartupLocation=WindowStartupLocation.Manual;
        Left=-6000;Top=-6000;var before=WL.GetForegroundWindow();Show();
        var args=new HwndSourceParameters("萨米本地测试",1280,720){
            WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080|0x80000,PositionX=-5000,PositionY=-5000,UsesPerPixelOpacity=true
        };
        using var fixture=new HwndSource(args);
        fixture.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
        var img=TestSurface(file);
        fixture.RootVisual=img;
        WL.SetWindowPos(fixture.Handle,new IntPtr(1),FixtureLeft,15,1280,720,0x50);img.UpdateLayout();await Task.Delay(330);
        RevealOnConnect=true;Bind(new WL.Target(fixture.Handle,(uint)Environment.ProcessId,"萨米地图测试"));
        Check(pendingHud&&!RevealOnConnect,"免按键启动仅在首次连接时等待呼出");ArmHud(false);
        await Capture(true);Check(live?.floor==4&&iceFrames.ContainsKey(4),"自建窗口 WGC 读取第四层，保留本局内存回看");
        HotkeyEdge(true,false);Check(panel!=null&&projection==null&&floating,"萨米快捷栏没有加载黑流投影");
        Canvas Surface(){
            panel!.UpdateLayout();
            return (Canvas)((Viewbox)panel.Content).Child;
        }
        var inside=Surface();
        var dock=(StackPanel)inside.Children[inside.Children.Count-1];
        var row=((StackPanel)dock.Children[0]).Children.OfType<Button>().ToArray();
        static string NameOf(Button b)=>System.Windows.Automation.AutomationProperties.GetName(b);
        var buttons=row.Where(b=>dockOrder.Contains(NameOf(b))||NameOf(b)=="收起小刻浮栏").ToArray();
        Check(row.Select(NameOf).SequenceEqual(new[]{"结局路线","本局参谋"}.Concat(dockOrder).Append("收起小刻浮栏"))&&
            row.Length==10,"地图上结局、本局参谋、七个图标与收起按钮各出现一次");
        Check(topSpace==0&&buttons.Length==8&&buttons.All(b=>{
            var point=b.TranslatePoint(new Point(0,0),inside);
            return point.X>1100&&point.X+b.ActualWidth<=inside.Width&&b.ActualWidth>=36&&
                point.Y>=80&&b.ActualHeight>=34&&point.Y+b.ActualHeight<136;
        }),"七个入口和红色收起按钮均在画面右上方，留出顶部操作区");
        var start=row[0].TranslatePoint(new Point(),inside);
        Check(start.X>=0&&start.Y>=80&&start.Y+row[0].ActualHeight<136&&row[0].ActualWidth>=380&&
            row[1].ActualWidth>=94&&row.All(b=>{
                var pt=b.TranslatePoint(new Point(),inside);
                return pt.X>=0&&pt.X+b.ActualWidth<=inside.Width&&pt.Y>=80&&b.ActualHeight>=34&&pt.Y+b.ActualHeight<136;
            })&&row.Zip(row.Skip(1)).All(x=>x.First.TranslatePoint(new Point(x.First.ActualWidth,0),inside).X<=
                x.Second.TranslatePoint(new Point(),inside).X),"结局、参谋与八个图标均未越界，十个热区互不遮挡");
        WL.SetWindowPos(fixture.Handle,new IntPtr(1),FixtureLeft,180,1280,720,0x50);Place();
        var outer=Surface();var upperDock=(StackPanel)outer.Children[outer.Children.Count-1];
        var pw=new WindowInteropHelper(panel!).Handle;
        Check(topSpace>0&&Canvas.GetTop(upperDock)+upperDock.ActualHeight<=topSpace&&
            WL.GetWindowRect(pw,out var topBounds)&&topBounds.y==180-bounds.add&&topBounds.b==900,
            "窗口上方空间足够时整排按钮移至窗外，不向底部延伸");
        var hoverY=detailLayer?.TranslatePoint(new Point(0,0),outer).Y??double.NaN;
        Check(Math.Abs(hoverY-topSpace)<0.01,
            $"上移快捷栏不改变节点悬停层与游戏客户区的对齐，坐标 {hoverY:F3} / {topSpace:F3}");
        WL.SetWindowPos(fixture.Handle,new IntPtr(1),FixtureLeft,15,1280,720,0x50);Place();
        Check(topSpace==0&&bounds.add==0,"窗口移回屏幕顶端时按钮回到画面右上方");
        var active=Surface();
        var currentDock=(StackPanel)active.Children[active.Children.Count-1];
        var mealKey=((StackPanel)currentDock.Children[0]).Children.OfType<Button>().Single(b=>NameOf(b)=="本局参谋");
        mealKey.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        panel!.UpdateLayout();
        var assist=Surface();var assistDock=(StackPanel)assist.Children[assist.Children.Count-1];
        Check(mode=="参谋"&&lunchTab==0&&Canvas.GetTop(assistDock)+assistDock.ActualHeight<Canvas.GetTop(assist.Children[0]),
            "通过本局参谋入口进入路线，快捷栏未压住参谋面板");
        Check((WL.GetStyle(pw,-20).ToInt64()&0x08000000)!=0&&before==WL.GetForegroundWindow(),"查看参谋保留前台窗口");
        TogglePanel("地图");panel!.UpdateLayout();Check(panel.Content is Viewbox{ActualHeight:>100}&&mode=="地图","地图浮窗实际布局");
        var mapLayer=Surface();var mapDock=(StackPanel)mapLayer.Children[mapLayer.Children.Count-1];
        Check(Canvas.GetTop(mapDock)+mapDock.ActualHeight<Canvas.GetTop(mapLayer.Children[0]),"快捷栏不遮挡地图面板");
        OpenCoach(true,0);panel.UpdateLayout();
        Check((WL.GetStyle(pw,-20).ToInt64()&0x08000000)!=0&&before==WL.GetForegroundWindow(),"查看打法不获取游戏焦点");
        foreach(int tab in new[]{1,2}){
            OpenCoach(true,tab);panel.UpdateLayout();
            Check((WL.GetStyle(pw,-20).ToInt64()&0x08000000)==0&&before==WL.GetForegroundWindow(),
                (tab==1?"本局干员":"下一张券")+"允许点击输入，展开时不切前台");
        }
        OpenCoach(true,3);panel.UpdateLayout();
        Check((WL.GetStyle(pw,-20).ToInt64()&0x08000000)!=0&&before==WL.GetForegroundWindow(),"实战时码恢复免激活状态");
        OpenCoach(true,4);panel.UpdateLayout();
        Check((WL.GetStyle(pw,-20).ToInt64()&0x08000000)!=0&&before==WL.GetForegroundWindow(),"影语集查阅不抢焦点");
        coachView=0;ShowIcePanel(true,0);
        bagTab=1;TogglePanel("藏品");panel.UpdateLayout();Check(mode=="藏品","浮窗切到密文板");
        HotkeyEdge(false,false);HotkeyEdge(true,false);Check(!floating&&before==WL.GetForegroundWindow(),"收起后前台窗口未变");
        bool fg=false,held=false,modifier=false;
        using(var probe=new GameShortcut("Tab",()=>fg,key=>key==9?held:key==0x12&&modifier,()=>ToggleFloating("Tab"))){
            held=true;probe.Sample();Check(!floating,"模拟按键 · 非游戏前台不响应");
            fg=true;modifier=true;probe.Sample();modifier=false;probe.Sample();
            Check(!floating,"模拟按键 · Alt 加 Tab 松开修饰键后不会误开");
            held=false;probe.Sample();held=true;probe.Sample();probe.Sample();
            Check(floating&&panel!=null&&shortcutNotice.Text.Contains("Tab"),"模拟按键 · 单次边沿创建浮栏并显示触发状态，长按不重复");
            var handle=new WindowInteropHelper(panel!).Handle;
            WL.SetWindowPos(handle,new IntPtr(-1),-4000,-4000,1,1,0x10);Place();
            Check(WL.GetWindowRect(handle,out var pos)&&pos.x==FixtureLeft&&pos.y==15&&pos.r-pos.x==1280&&pos.b-pos.y==720+bounds.add,
                "模拟跨屏错位后读回浮层边界并复位");
            held=false;probe.Sample();held=true;probe.Sample();Check(!floating,"模拟按键 · 再次按下关闭");
        }
        AskForHud();Check(pendingHud&&!floating,"点击呼出浮栏时先等待目标回到前台");
        ConsumeHud();Check(!pendingHud&&floating&&lastHudResult.Contains("手动呼出"),"回到游戏时仅消费一次手动呼出");
        Off();ConsumeHud();Check(!floating,"手动呼出不反复触发");
        ToggleFloating("测试");focused=true;Tick();
        Check(pendingHud&&!floating,"前台切走保留已展开的意图，暂时隐藏浮层");
        ConsumeHud();Check(floating&&!pendingHud,"返回后可恢复，主动关闭不再自动打开");Off();
        AskForHud();AskForHud();ConsumeHud();Check(!pendingHud&&!floating,"可取消下一次呼出");
        // No simulated system input. Check the actual Windows registration, then
        // exercise the decoder synchronously with in-memory make/break pairs.
        bool game=false;
        var host=(HwndSource)PresentationSource.FromVisual(this);
        using(var tab=new GameShortcut("Tab",()=>game,_=>false,()=>ToggleFloating("Tab"))){
            tab.Start(true,host);
            Check(tab.TabAttached&&GameShortcut.KeyboardOwner()==host.Handle,"Tab 通知注册到助手窗口");
            using(var other=new GameShortcut("Tab",()=>false,_=>false,()=>{})){
                other.Start(true,fixture);
                Check(!other.TabAttached&&GameShortcut.KeyboardOwner()==host.Handle,"已有输入接收窗口时保留原注册");
            }
            tab.TabEvent(9,15,0);tab.TabEvent(9,15,1);
            Check(!floating,"离开游戏时忽略 Tab 通知");
            game=true;
            foreach(int vk in new[]{0x12,0x10,0x11,0x5B,0x5C}){
                tab.TabEvent(vk,0,0);tab.TabEvent(9,15,0);tab.TabEvent(vk,0,1);
                tab.TabEvent(9,15,0);tab.TabEvent(9,15,1);
                Check(!floating,"组合键不触发，松开修饰键后长按也不触发 "+vk);
            }
            tab.TabEvent(9,15,0);tab.TabEvent(9,15,0);
            Check(floating&&panel!.IsVisible,"轮询读数始终为零时，Tab 通知打开一次浮栏");
            tab.TabEvent(9,15,1);tab.TabEvent(9,15,0);tab.TabEvent(9,15,1);
            Check(!floating,"两次快速单按分别展开和收起");
        }
        Check(GameShortcut.KeyboardOwner()==IntPtr.Zero,"暂停后释放 Tab 通知");
        ToggleFloating("鼠标");ToggleFloating("鼠标");
        string history=System.Windows.Automation.AutomationProperties.GetHelpText(shortcutNotice);
        Check(lastHudResult.Contains("鼠标")&&history.Contains("Tab · 浮栏已创建")&&history.Contains("Tab · 浮栏已收起"),
            "鼠标操作不会覆盖此前的两次 Tab 结果");
        CheckSystemShortcut(Check);
        CheckTabSession(Check);
        using(var heldTab=new GameShortcut("Tab",()=>true,k=>k==9,()=>ToggleFloating("Tab"))){
            heldTab.Start(true,host);heldTab.TabEvent(9,15,0);
            Check(heldTab.TabAttached&&!floating,"重新接入时忽略已经按住的 Tab");
        }
        int triggers=0;
        using(var entered=new System.Threading.ManualResetEventSlim()){
            using var poll=new GameShortcut("F8",()=>true,key=>key==119,()=>{System.Threading.Interlocked.Increment(ref triggers);entered.Set();});
            poll.Start();Check(entered.Wait(800)&&triggers==1,"窗口线程等待时，独立采样器仍可捕获模拟 F8");
        }
        Check(before==WL.GetForegroundWindow(),"新增悬浮验证未改变实际前台");
        Bind(null);
        File.WriteAllText(db.NotePath("测试"),"萨米");
        ChangeTheme?.Invoke();await ThemeTask;
        var black=(Shell)Application.Current.MainWindow;
        Check(!Catalog.Sami&&black!=this&&black.run.Map==null&&black.ReadNote("测试")=="","切到黑流未混入萨米地图与笔记");
        File.WriteAllText(black.db.NotePath("测试"),"黑流");
        black.ChangeTheme?.Invoke();await black.ThemeTask;var restored=(Shell)Application.Current.MainWindow;
        await Task.Delay(130);
        Check(Catalog.Sami&&restored.run.Map?.floor==4&&restored.ReadNote("测试")=="萨米","切回萨米成功恢复同名笔记与地图");
        Check(WL.GetForegroundWindow()==before,"后台切换主题验证保持前台不变");restored.Close();
    }
    internal void SamiCheck(string path,string[] samples,bool focusIntel=false){
        void Test(bool x,string name){
            if(!x)throw new Exception(name);
            File.AppendAllText(Path.Combine(path,"sami-checks.txt"),"通过  "+name+Environment.NewLine);
        }
        void Render(UIElement element,string name,int w=1140,int h=732){
            System.Windows.Documents.TextElement.SetFontFamily(element,FontFamily);
            element.Measure(new Size(w,h));element.Arrange(new Rect(0,0,w,h));element.UpdateLayout();
            var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);image.Render(element);
            LocalVision.Save(image,Path.Combine(path,name+".png"));
        }
        Button? DisplayButton(Shell app,string prefix){
            var root=(FrameworkElement)app.Content;
            root.Measure(new Size(950,580));root.Arrange(new Rect(0,0,950,580));root.UpdateLayout();
            return Find(root);
            Button? Find(DependencyObject item){
                if(item is Button button&&button.Content is TextBlock text&&text.Text.StartsWith(prefix))return button;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++){
                    var hit=Find(VisualTreeHelper.GetChild(item,i));if(hit!=null)return hit;
                }
                return null;
            }
        }
        void Tap(Shell instance,string prefix){
            var b=DisplayButton(instance,prefix);
            if(b==null||!b.IsEnabled)throw new Exception("无法点选测试按钮 "+prefix);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        if(!focusIntel){CheckProbes(path,Test,Render,Tap);if(samples.FirstOrDefault()=="--probe")return;}
        IceIntelTest(Test,Render,path);
        IceAllTest(Test,Render,path);
        if(focusIntel)return;
        Test(Catalog.Stages.Length==99&&Catalog.Stages.All(s=>s.id.StartsWith("ro3_"))&&Catalog.Stages.Select(s=>s.name).Distinct().Count()==63,"萨米 63 个关名与 99 个独立配置");
        Test(Catalog.Items.Length==354&&Catalog.Items.Count(x=>x.type=="密文板")==43,"311 条收藏品及支援道具和 43 种密文板");
        Test(Catalog.Stages.SelectMany(x=>x.enemies).All(e=>V2.ImageFor("icons/"+e.id)!=null)&&Catalog.Items.All(g=>V2.ImageFor("icons/"+g.id)!=null),"所有萨米物品、敌人图片均可读取");
        Test(TotemCounts()==(421,169),"421 种可配组合和 169 种协语");
        Test(TotemPair("伤痕","空无")== (true,true)&&!TotemPair("伤痕","歌唱").valid&&TotemPair("到来","巡视").synergy&&!TotemPair("英雄","疑惑").synergy,"专属、视相和异色组合");
        var rr=new Run{Bag=new(){new("英雄","密文板"),new("歌唱","密文板"),new("歌唱","密文板")}};
        Test(!DeclareTotems(rr,"伤痕","空无")&&!DeclareTotems(rr,"英雄","歌唱","循环")&&rr.Steps.Count==0,"未持有和修辞错侧拒绝记账");
        Test(DeclareTotems(rr,"英雄","歌唱","延续")&&!rr.Bag[0].used&&rr.Bag[1].used&&!DeclareTotems(rr,"英雄","歌唱","延续"),"延续只允许首次保留布局");
        Test(DeclareTotems(rr,"英雄","歌唱")&&rr.Bag.All(x=>x.used)&&rr.Steps.Count==2,"第二次宣告正常消耗两块，按份记录");
        Test(IceData.Level(0,15)==3&&IceData.Level(1,15)==4&&IceData.Level(12,23)==7&&IceData.Level(15,25)==8&&IceData.Level(-1,23)==-1,"N0 与 N1+ 坍缩阈值边界，未设难度不推断");
        Test(IceData.Info.events.Length==40&&IceData.Info.chaos.Length==20&&IceData.Picks.Length==8,"事件、范式和八职业券资料");
        var root=(FrameworkElement)Content;Render(root,"home");
        SamiMemoryTests.Check(Test);PublicRouteTests.Check(Test,path);SamiEvents.Check(Test);SamiReach.Check(Test);TestTabletRoutes(Test);
        PlayerReview.Check(Test);
        FilmStudy.Check(Test,path);
        AnnualTests.Check(Test,path);
        SamiCoachChecks.Check(Test);
        CheckTacticUI(path,Test,Render,Tap);
        CheckWeights(path,Test,Render,Tap);
        Render(FloorPanel(),"sami082-floor",790,650);
        using(var session082=new Journal(Path.Combine(path,"scout-test"))){
            var a=new Shell(session082,true);
            var map=SamiCoachChecks.Fixture();
            var body=(FrameworkElement)a.Content;
            a.run.Difficulty=15;a.run.Floor=map.floor;a.run.HudStats["抗干扰指数"]="1";
            a.run.Steps.Add(new(DateTime.Now,"岔路检查",3,"",map));
            a.learnMaps=true;a.routeRun=a.run.Id;a.routeOption=2;a.Nav(0);
            Render(body,"sami082-route",1180,740);
            bool Has(DependencyObject item,string word){
                if(item is TextBlock text&&text.Text.Contains(word))return true;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)
                    if(Has(VisualTreeHelper.GetChild(item,i),word))return true;
                return false;
            }
            Test(Has(body,"探路参考"),"专项 · 地图页面实际显示探路说明");
            a.run.Log("校正资源 · 抗干扰指数 1");a.Nav(0);
            Render(body,"sami082-links",1100,690);
            Test(Has(body,"实线纵移"),"专项 · 确认点数后在探路参考下显示实线备选");
            a.routeOption=3;a.run.MerchantGone=true;a.Nav(0);Render(body,"sami082-gone",950,580);
            Test(!Has(body,"探路参考"),"专项 · 已离开的行商不再推荐");
            a.run.MerchantGone=false;
            {
                var linear=SamiCoachChecks.Fixture();
                linear.edges.RemoveAt(1);linear.edges.Add(new[]{1,2});
                a.run.Take(linear);a.routeOption=4;
                var diagnostics=new MemoryReport();
                for(int j=1;j<=3;j++)diagnostics.Hints[j]=new(){ScoutScores=j==3?
                    new[]{.02,.02,.83,.02,.11}:new[]{.04,.03,.02,.02,.89}};
                var box=new StackPanel{Background=new SolidColorBrush(System.Windows.Media.Color.FromRgb(17,33,39))};var mapView=new IceBoard(linear);
                string old=linear.Signature();
                void See(string name,int points,bool expected){
                    a.run.HudStats["抗干扰指数"]=points.ToString();
                    a.run.Log("校正资源 · 抗干扰指数 "+points);
                    var steps=a.run.Steps.Count;
                    var select=a.RouteInspector(linear,diagnostics,mapView,box);
                    Test(!Has(box,"弱线索"),"专项 · 未选入口不突出单条推测 "+points);
                    select(1);Render(box,name,342,920);
                    Test(Has(box,"进迷境另留 1 点")&&!Has(box,SamiRoute.TreeEntryNote),"专项 · 探路时只提示一次入洞预留 "+points);
                    Test(Has(box,"实线纵移")&&Has(box,"共需 3 点")==expected&&Has(box,"弱线索")==expected&&
                        linear.Signature()==old&&steps==a.run.Steps.Count&&SamiRoute.Budget(a.run)==points,
                        "专项 · 实际路线面板单前路两条竖线，核对树篱预留 "+points);
                }
                See("scout-gate-two",2,false);
                See("scout-gate-three",3,true);
                a.routeOption=3;
            }
            a.run.Team=new(){"伊内丝"};a.run.HudStats["希望"]="12";a.run.CoachTicket="近卫";
            a.CoachGoal(false,"2");a.iceTab=6;a.coachView=2;a.coachOffers="玛恩纳 锏";a.Nav(0);
            Render(body,"sami082-draft",1080,720);
            Test(Has(body,"同券参考"),"专项 · 实际券面显示先有队友的同券证据");
            a.Close();
        }
        BossTests.Check(Test);
        CommunityChecks.Check(Test);
        RouteChecks.Check(Test);
        using(var routeJournal=new Journal(Path.Combine(path,"entry-test"))){
            var demo=new Shell(routeJournal,true);
            var map=RouteChecks.EntrySurvey();
            demo.run.Floor=3;demo.run.Difficulty=15;demo.run.HudStats["抗干扰指数"]="6";
            demo.run.Steps.Add(new(DateTime.Now,"入口试算",3,"",map));demo.Nav(0);
            string before=JsonSerializer.Serialize(demo.run);
            Tap(demo,"比较入口");
            Render((FrameworkElement)demo.Content,"entry",950,580);
            Tap(demo,"查看备选");
            Render((FrameworkElement)demo.Content,"entryother",950,580);
            Tap(demo,"回到建议");
            var beforeReach=JsonSerializer.Serialize(demo.run);
            Tap(demo,"四类连走");
            Render((FrameworkElement)demo.Content,"reach",950,580);
            Tap(demo,"树篱并入洞");
            Render((FrameworkElement)demo.Content,"reachhedge",950,580);
            Tap(demo,"回到规划");
            Test(beforeReach==JsonSerializer.Serialize(demo.run),"四类明牌单查和连走只改变查看的金线，不改资源和历史");
            IceBoard? FindRouteView(DependencyObject d){
                if(d is IceBoard board&&board.SelectSpot!=null)return board;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(d);i++)
                    if(FindRouteView(VisualTreeHelper.GetChild(d,i)) is {} child)return child;
                return null;
            }
            Tap(demo,"核对连线");
            var rv=FindRouteView((FrameworkElement)demo.Content)??throw new Exception("没有可点选的路线图");
            rv.SelectSpot!(map.nodes[5]);rv.SelectSpot!(map.nodes[6]);Tap(demo,"排除此线");
            rv.SelectSpot!(map.nodes[4]);rv.SelectSpot!(map.nodes[5]);Tap(demo,"补竖线");
            Render((FrameworkElement)demo.Content,"linefix",950,580);
            Test(rv.TrialLines?.Count==2&&rv.TrialLines.Added(4,5),"手补竖线和排除误连可同时试算");
            Tap(demo,"恢复识别");Tap(demo,"完成核线");
            Test(rv.TrialLines==null,"恢复后继续按原线试算");
            rv.SelectSpot!(map.nodes.First(x=>x.type==KeyNodes.Tree));
            Tap(demo,"密文回补");
            Render((FrameworkElement)demo.Content,"tablettrial",950,580);
            Tap(demo,"迁徙协语 回满");
            Tap(demo,"密文回补");Tap(demo,"普通迁徙 +1");
            Tap(demo,"密文回补");
            Render((FrameworkElement)demo.Content,"tabletstack",950,580);
            Tap(demo,"撤最后一项");
            Tap(demo,"密文回补");
            Test(DisplayButton(demo,"清除此格")!=null,"同格叠加第二项，撤回后保留第一项");
            rv.SelectSpot!(map.nodes.First(x=>x.type==KeyNodes.Shop));
            Tap(demo,"密文回补");
            Test(DisplayButton(demo,"迁徙协语 回满")==null,"未核为树篱的格子不能套用迁徙回满");
            Tap(demo,"掠夺协语 +1");
            Render((FrameworkElement)demo.Content,"tabletplan",1090,715);
            Tap(demo,"清除回补");
            Test(DisplayButton(demo,"清除回补")==null&&JsonSerializer.Serialize(demo.run)==before,
                "同图分格试算迁徙和掠夺可一次撤回，原图和本局收支保持不变");
            Tap(demo,"已走过");Render((FrameworkElement)demo.Content,"skipshop",950,580);
            Test(rv.TrialLines?.Skipped==1&&DisplayButton(demo,"恢复此格")!=null&&
                DisplayButton(demo,"从这里走")==null,"手记已走行商不再被选作下一步");
            Tap(demo,"恢复此格");Tap(demo,"已走过");Tap(demo,"全部恢复");
            Test(rv.TrialLines==null,"撤销已走标记后恢复原始连线");
            Test(JsonSerializer.Serialize(demo.run)==before&&map.Here==null,"入口对照、切换备选和回到建议不改实际位置、资源与足迹");
            demo.run.Bag.AddRange(TrialBag("眼睛","惊讶","水面","源石","迁徙","繁衍").Bag);
            string beforeCipher=JsonSerializer.Serialize(demo.run);
            Tap(demo,"四类连走");Tap(demo,"密文改路");
            var tv=FindRouteView((FrameworkElement)demo.Content)??throw new Exception("缺少试配地图");
            tv.SelectSpot!(map.nodes[6]);
            tv.SelectSpot!(map.nodes[10]);
            Render((FrameworkElement)demo.Content,"shopconvert",950,580);
            Tap(demo,"树洞");
            Render((FrameworkElement)demo.Content,"treeconvert",950,580);
            Tap(demo,"失与得");Tap(demo,"缺板试配");
            Render((FrameworkElement)demo.Content,"lostconvert",950,580);
            Tap(demo,"自动比较");Tap(demo,"返回连走");Tap(demo,"回到规划");
            Test(JsonSerializer.Serialize(demo.run)==beforeCipher,"单格密文指定落点、切换改法和缺板试配不消费本局物品，不改原图或样本");
            demo.run.Bag.RemoveRange(demo.run.Bag.Count-6,6);
            demo.bagPending="shop";demo.Nav(2);
            Render((FrameworkElement)demo.Content,"shopsetting",950,580);
            CheckBox? FindMerchant(DependencyObject d){
                if(d is CheckBox c&&c.Content?.ToString()?.Contains("已洗劫")==true)return c;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(d);i++)
                    if(FindMerchant(VisualTreeHelper.GetChild(d,i)) is {} child)return child;
                return null;
            }
            var merchant=FindMerchant((FrameworkElement)demo.Content)??throw new Exception("行商状态未显示");
            merchant.IsChecked=true;Tap(demo,"保存");
            Test(demo.run.MerchantGone&&routeJournal.Current.MerchantGone,"行商离开状态可以手动保存");
            demo.Undo();Test(!demo.run.MerchantGone,"撤销行商状态恢复有商品的走法");
            demo.bagPending="status";demo.Nav(2);
            Render((FrameworkElement)demo.Content,"signal",950,580);
            TextBox? SignalField(DependencyObject d){
                if(d is TextBox t&&t.Tag as string=="抗干扰指数")return t;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(d);i++)
                    if(SignalField(VisualTreeHelper.GetChild(d,i)) is {} field)return field;
                return null;
            }
            var amount=SignalField((FrameworkElement)demo.Content)??throw new Exception("缺少抗干扰录入框");
            amount.Text="-1";Tap(demo,"保存");
            Test(SamiRoute.Budget(demo.run)==6,"负数不能写入抗干扰");
            amount.Text="8";Tap(demo,"保存");
            Test(SamiRoute.Budget(demo.run)==8&&SamiRoute.Budget(routeJournal.Current)==8&&
                SamiRoute.SignalStatus(demo.run).Contains("超出 2 点"),"本局资源允许实际超上限读数，保存八点并显示超出两点");
            demo.Nav(0);Tap(demo,"比较入口");Render((FrameworkElement)demo.Content,"entry8",950,580);
            demo.Undo();Test(SamiRoute.Budget(demo.run)==6,"撤销资源录入恢复六点");
            demo.Close();
        }
        using(var tmpBossJournal=new Journal(Path.Combine(path,"coach-test"))){
            var a=new Shell(tmpBossJournal,true);var body=(FrameworkElement)a.Content;
            a.Nav(0);Tap(a,"本局打法");Render(body,"coachstart",950,580);
            Test(a.iceTab==6&&a.run.Team.Count==0,"首次进入本局打法不会借用上一局或账号名单");
            a.run.Difficulty=15;
            a.CoachGoal(false,"ro3_b_6_b");
            Tap(a,"登记干员");
            a.CoachPut(false,new[]{"异德","奶羊","芬","伊内丝","锏","逻各斯","黍","夜刀","新约能天使"});
            foreach(string n in new[]{"芬","伊内丝","锏","纯烬艾雅法拉","黍","逻各斯"})CoachAdd(a.run,n,true);
            foreach(string n in new[]{"纯烬艾雅法拉","黍","逻各斯","锏"})BossGuide.SetRank(a.run,n,2);
            a.run.HudStats["希望"]="3";a.run.CoachTicket="先锋";
            a.Nav(0);Render(body,"roster",1100,720);
            Tap(a,"看打法");Render(body,"coach",1190,740);Render(body,"coachmin",950,580);
            Tap(a,"编队 ");Test(a.coachTeam,"编队模式单独核对上场人选");Render(body,"coachteam",950,580);
            Tap(a,"比较下一张券");Render(body,"coachticket",1100,710);Render(body,"ticketmin",950,580);
            TextBox? PriceInput(DependencyObject item,string name){
                if(item is TextBox t&&t.Name==name)return t;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++){
                    var hit=PriceInput(VisualTreeHelper.GetChild(item,i),name);
                    if(hit!=null)return hit;
                }
                return null;
            }
            var quote=DisplayButton(a,"已进阶")??DisplayButton(a,"已招到");
            var initial=JsonSerializer.Serialize(a.run);
            foreach(string field in new[]{"CurrentHope","CurrentOffers"}){
                var entry=PriceInput((FrameworkElement)a.Content,field)??throw new Exception("未找到输入框 "+field);
                string before=entry.Text;entry.Text=field=="CurrentHope"?"0":"极境";
                Test(quote!=null&&!quote.IsEnabled,"改价或改名单后旧按钮立即停用 · "+field);
                quote!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Test(initial==JsonSerializer.Serialize(a.run)&&a.coachView==2,"旧报价不会写入本局 · "+field);
                entry.Text=before;
            }
            Tap(a,"实战时码");Render(body,"coachclip",1190,743);
            if(AnnualStudy.Ready&&AnnualStudy.Parts.Any(p=>p.bv=="BV1NjEx6AEZt"))
                Test(BossFilms.Cases.Any(r=>r.Data.stage=="哨兵")&&DisplayButton(a,"开战 ")!=null,"有哨兵原片时码且关联年度片源");
            if(DisplayButton(a,"战前抓位 ")!=null){
                string priorRun=JsonSerializer.Serialize(a.run);
                Tap(a,"战前抓位 ");Render(body,"coachtrail",950,580);
                Test(a.coachHistory&&DisplayButton(a,"选卡 ")!=null&&DisplayButton(a,"结果 ")!=null&&
                    priorRun==JsonSerializer.Serialize(a.run),"战前记录有选卡和结果双时码且不写本局");
                Tap(a,"场上操作 ");
                Test(!a.coachHistory&&DisplayButton(a,"开战 ")!=null,"返回操作时码");
            }
            var communityRun=JsonSerializer.Serialize(a.run);
            Tap(a,"影语集");Render(body,"community",950,580);
            Test(a.coachView==4&&DisplayButton(a,"打法复盘")!=null&&DisplayButton(a,"原片")!=null,"影语集按哨兵目标列出时码");
            Tap(a,"对照阵容");Render(body,"communityunits",1100,710);
            Test(a.communityUnits&&communityRun==JsonSerializer.Serialize(a.run),"核对分享阵容没有写入本局");
            Tap(a,"打法复盘");a.communityStage="ro3_e_5_8";a.OpenCoach(false,4);Render(body,"communitylevel",950,580);
            Test(!a.communityUnits&&DisplayButton(a,"阵表")!=null&&communityRun==JsonSerializer.Serialize(a.run),"影语集切换紧急关卡不改当前攻略目标");
            a.communityFilter=3;a.communityStage="ro3_e_5_3";a.communityBv="BV1U1Kez3Ewe";a.OpenCoach(false,4);
            Render(body,"communitysplice",950,580);
            Test(DisplayButton(a,"阵表")!=null&&communityRun==JsonSerializer.Serialize(a.run),"带拼接附注的片段可单独查阅");
            a.communityStage="ro3_n_5_8";a.OpenCoach(false,4);Tap(a,"重看全部条件");
            Test(a.communityFilter==0&&a.communityStage=="ro3_n_5_8"&&communityRun==JsonSerializer.Serialize(a.run),"筛选空结果可恢复且保留选中的作战");
            a.communityStage="ro3_n_5_6";a.OpenCoach(false,4);
            Render(body,"communitylost",950,580);
            Test(DisplayButton(a,"查看站内阵表")!=null&&DisplayButton(a,"原片")==null&&
                DisplayButton(a,"对照阵容")==null&&communityRun==JsonSerializer.Serialize(a.run),
                "原作不可见时只给站内索引，不能把失效片段和同名紧急关当成普通实战");
            a.communityStage="";a.communityBv="";
            a.CoachGoal(false,"2");Render(body,"coachwood",1110,690);
            a.CoachGoal(false,"ro3_b_5_b");Render(body,"coachwoodb",1110,690);
            a.Nav(1);
            Reading Shot(string heading,bool candidate,params string[] persons)=>
                new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),0,1280,720){
                    RosterCandidates=new(heading,persons,candidate)};
            var scan=Shot("编队",true,"伊内丝","锏","玛恩纳","新约能天使","纯烬艾雅法拉","桃金娘","缄默德克萨斯");
            var origin=JsonSerializer.Serialize(a.run);
            a.ApplyIce(scan,true,true);
            Test(a.iceTab==6&&a.currentPage==0&&a.coachView==1&&a.coachInbox.ContainsKey("玛恩纳")&&
                JsonSerializer.Serialize(a.run)==origin,"从关卡页导入完整编队只出现待核名单");
            Render(body,"coachread",950,580);
            a.ApplyIce(Shot("编队",true,"艾拉","锏","芬"),false,false);
            Tap(a,"校对整队 7");
            Test(a.coachReplace&&a.coachSearch.Contains("伊内丝")&&!a.coachSearch.Contains("芬")&&JsonSerializer.Serialize(a.run)==origin,
                "锁定屏幕上看到的编队，后来的帧不能偷换候选");
            Render(body,"coachconfirm",950,580);
            Tap(a,"确认编队");
            Test(a.run.Team.Count==7&&a.run.Team.Contains("桃金娘")&&!a.run.Team.Contains("芬")&&a.run.Roster.Contains("芬")&&
                a.run.Roster.Contains("黍")&&BossGuide.Rank(a.run,"黍")==2&&a.coachTeam,"整队确认后原干员保留在替补且不丢精英记录");
            a.Undo();
            Test(JsonSerializer.Serialize(a.run)==origin&&a.coachSquad.Length==0&&a.coachInbox.Count==0,"一次撤销恢复完整名单，候选作废");
            var offers=Shot("招募列表",false,"伊内丝","极境","凛御银灰");
            a.ApplyIce(offers,false,false);
            Test(a.coachInbox.Count==0&&a.coachOffers==""&&a.iceTab==0,"自动读到招募券不视为已招，也不跳页");
            a.ApplyIce(offers,true,true);
            Test(a.iceTab==6&&a.coachView==2&&a.coachOffers.Contains("极境")&&a.coachInbox.Count==0&&
                !a.run.Roster.Contains("极境")&&a.run.HudStats["希望"]=="3","手动读招募券只比较，不改变余额和名单");
            a.ApplyIce(scan,false,false);
            Test(a.coachInbox.ContainsKey("桃金娘")&&a.coachView==2&&!a.run.Roster.Contains("桃金娘"),"编队自动读取只暂存候选，不自动加入");
            a.ApplyIce(Shot("获得或进阶",true,"艾拉"),true,true);
            Test(a.coachInbox.ContainsKey("艾拉")&&!a.run.Roster.Contains("艾拉"),"获得或进阶画面只提名候选");
            Tap(a,"+ 艾拉");
            Test(a.run.Roster.Contains("艾拉")&&!a.run.Team.Contains("艾拉")&&BossGuide.Rank(a.run,"艾拉")==-1,
                "单独确认招募结果不自动上阵，也不猜精英阶段");
            a.db.NewRun();a.ResetSami();a.Nav(0);
            Test(a.run.Team.Count==0&&a.run.Roster.Count==0&&a.run.Elite.Count==0&&a.run.BossGoal==""&&
                a.coachInbox.Count==0&&a.coachOffers==""&&a.coachSquad.Length==0&&a.db.Recent().Single().Team.Count==6,
                "重新探索隔离本局、替补、目标、精英阶段和识别缓存，旧局可回查");
            a.Close();
        }
        ReplayBatch.Check();Test(true,"批量录像 · 去重、断点、切局、重点标签和密文隔离");
        if(Environment.GetEnvironmentVariable("TIDE_SMOKE_REVIEW") is {Length:>0} reviewFile){
            var imported=ReplayBatch.LoadReview(reviewFile,default);
            var pair=imported.Pairs.Single();
            var approved=ReplayImport.Read(JsonSerializer.Serialize(new[]{imported}));
            var steps=ReplayImport.History(approved).Single().Steps;
            Test(imported.Fps==2&&pair.Labels().Any(s=>s.EndsWith(KeyNodes.Scout))&&
                steps.First().time==DateTime.UnixEpoch.AddSeconds(2.5)&&steps.Last().time==DateTime.UnixEpoch.AddSeconds(3.5),
                "正式批处理结果 → 复核数据 → 学习记录，合成片半秒时码与先行一步一致");
        }
        ReplayImport.Check();Test(true,"本地录像单局抽取、两帧确认、配对去重、关名和改写隔离");
        if(Environment.GetEnvironmentVariable("TIDE_SMOKE_VIDEO") is {Length:>0} video){
            Task.Run(()=>ReplayImport.CheckVideo(video)).GetAwaiter().GetResult();
            Test(true,"FFmpeg 离线解码五秒合成 MP4 并验证取消");
        }
        Box Tx(string n)=>new(n,10,12,120,35);
        Test(Catalog.Match(new[]{Tx("死囚之夜")},out bool amb)==null&&amb,"同名不猜测关卡");
        Test(Catalog.Match(new[]{Tx("死囚之夜"),Tx("紧急作战")},out _)?.id=="ro3_e_1_1"&&Catalog.Match(new[]{Tx("死囚之夜"),Tx("作战")},out _)?.id=="ro3_n_1_1","萨米普通与紧急消歧");
        Test(Catalog.Match(new[]{Tx("猎犬病原"),Tx("紧急作战")},out _)==null,"黑流关卡不进入萨米记录");
        var direct=Catalog.Stages.First(s=>s.id=="ro3_n_1_4");
        Test(direct.countOptions.Single()==21&&Catalog.Stages.First(s=>s.id=="ro3_e_1_4").countOptions.Single()==25,"待宰的兽群 21 人和紧急 25 人");
        var fixture=Boxed(V(T("紧急作战",35,Ink,true,M(20,15)),T("死囚之夜",56,Ink,true,M(20,35))),Bg,0,50);
        Render(fixture,"stage-ocr",1280,720);
        Reading Read(string file)=>Task.Run(()=>SamiScale.ReadAsync(LocalVision.Load(file),0,true)).GetAwaiter().GetResult();
        var stage=Read(Path.Combine(path,"stage-ocr.png"));
        Test(stage.Match?.id=="ro3_e_1_1","合成战前文字经系统 OCR 匹配紧急变体");
        Apply(stage,false,false);Test(run.Stage==null,"自动查关首帧待核");Apply(stage,false,false);
        Test(run.StageId=="ro3_e_1_1","自动查关连续两帧入账");
        foreach(var s in samples){
            var scan=Read(s);string file=Path.GetFileNameWithoutExtension(s);
            File.WriteAllText(Path.Combine(path,file+"-read.json"),JsonSerializer.Serialize(scan));
            if(s.EndsWith("l3.png")){Test(scan.Map==null,"黑流截图不触发萨米地图识别");continue;}
            Test(scan.Map?.floor==4&&scan.Map.Here==null,file+" 识别积冰岩骸，不猜位置");
            if(file=="16591-0"){
                // UI scale changes the top bar independently of the map.
                var original=scan.Frame!;
                var layer=new DrawingVisual();
                using(var g=layer.RenderOpen()){
                    g.DrawImage(original,new Rect(0,0,1280,720));
                    g.PushClip(new RectangleGeometry(new Rect(0,0,1280,91)));
                    g.DrawImage(original,new Rect(64,0,1152,648));
                    g.Pop();
                }
                var inset=new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);
                inset.Render(layer);inset.Freeze();
                var missed=new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),0){Frame=inset};
                Reading Retry(Reading weaker)=>Task.Run(()=>SamiScale.Retry(inset,weaker)).GetAwaiter().GetResult();
                Test(SamiScale.LooksInset(inset)&&SignalReader.Read(inset)==0,"合成九成标题可读原始 0 点");
                var recovered=Retry(missed);
                Test(recovered.Map is {floor:4} m && m.nodes.Count==4 && m.edges.Count==4&&
                     m.gold==null&&m.rewrite&&recovered.Frame==inset,
                     "合成九成标题缺字时找回四层四个节点和四条线，不挪用源石锭");
                Test(Retry(missed with{Floor=3}).Map==null&&Retry(missed with{Event="不期而遇"}).Map==null&&
                     ReferenceEquals(Retry(scan),scan),"冲突层、活动面板、已有地图不覆盖");
            }
            if(file is "16591-0" or "18405-0"){
                var meter=new SignalMeter();
                Test(SignalReader.Read(scan.Frame)==0&&!meter.Observe(scan.Frame,false,true,0)&&meter.Verified==null,file+" 抗干扰 0，首帧只作提示");
                Test(meter.Observe(scan.Frame,true,true,2200)&&meter.Get(scan.Frame)==(0,true),file+" 同视角两帧零点可用于试算");
                Test(meter.Observe(scan.Frame,true,true,15100)&&meter.Verified==null,file+" 超时不借旧帧确认抗干扰");
                meter.Observe(scan.Frame,true,false,17300);
                Test(meter.Verified==null&&meter.Get(scan.Frame)==(0,false),file+" 手工导图只显示单帧读数");
                var expected=file=="16591-0"?"0,1;0,2;1,3;2,3":"0,2;1,2";
                Test(string.Join(";",scan.Map!.edges.Select(e=>string.Join(",",e)))==expected,file+" 识别横向路线与纵向点线，排除未相连的相邻格");
                var clear=IceReading.Detect(scan.Frame!,scan.Words.Where(word=>!word.text.Contains("密文在此")).ToArray());
                Test(scan.Map.rewrite&&clear.Map?.rewrite==true,file+" 密文提示即使原始 OCR 漏字也排除");
                int v=file=="16591-0"?0:1;
                Test(SamiLinks.Neighbors(scan.Map,v).Contains("下行")&&SamiLinks.Neighbors(scan.Map,v+1).Contains("上行"),
                    file+" 同列连接上下两端都可查");
            }
            if(file=="16591-0")Test(scan.Map!.gold==22&&scan.Map.nodes.Any(n=>n.type=="紧急作战")&&scan.Map.nodes.Any(n=>n.type=="不期而遇"),"原始 1280 样本读出 22 源石锭、紧急作战和不期而遇");
            if(file=="18405-0")Test(scan.Map!.gold==null&&scan.Map.nodes.Any(n=>n.type=="先行一步"),"低清样本保留先行一步，未猜测源石锭");
            var before=run.Steps.Count;Apply(scan,false,false);Test(run.Steps.Count==before,"首帧地图待核");
            Apply(scan,false,false);Apply(scan,false,false);Test(run.Steps.Count==before+1&&iceFrames.ContainsKey(4),"地图去重及内存回看");
            if(file is "16591-0" or "18405-0"){
                Test(SignalFor(run.Map!)==(0,true),file+" 地图读数绑定当前画面");
                Tap(this,"规划路线");Render(root,"meter-"+file);
            }
            Render(root,"private-"+file);
        }
        var picture=LocalVision.Load(Path.Combine(path,"stage-ocr.png"));
        Box[] frost={
            new("|初霜湖泽",643,46,92,28),new("×苔手",666,299,52,17),new("×死囚之夜",629,420,89,17),
            new("诡秘的预感",1079,239,88,17),new("诡秘的预感",1079,360,88,17),new("诡秘的预感",1079,481,88,17),
            new("密文板",861,662,64,20),new("编队",1100,689,40,19),new("苔手",680,299,38,18)
        };
        CheckMapSymbols(Test,picture,frost);
        var frostMap=IceReading.Detect(picture,frost,"",Array.Empty<Box>());
        Test(frostMap.Map is {floor:1,nodes.Count:5} fb&&fb.nodes.Count(n=>n.type=="诡秘的预感")==3&&
            fb.nodes.Any(n=>n.type=="苔手")&&fb.nodes.Any(n=>n.type=="死囚之夜")&&frostMap.Match==null&&!frostMap.Ambiguous,
            "官服 4K 坐标归一回放，辅助标题缺失时通过区域和 HUD 识别两个关名与三个预感，重复标签去重");
        Test(frostMap.Map!.edges.Count==0,"仅有节点坐标，无连线像素时不猜边");
        var replayView=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(frostMap.Map))!;
        replayView.edges=new(){new[]{0,2},new[]{1,3},new[]{1,4},new[]{2,3}};
        var diagram=new IceBoard(replayView){Badges=new[]{2,3,4}};diagram.Mark(2);
        Render(diagram,"links",910,472);
        Test(IceReading.Detect(picture,frost,"",new[]{frost[0]}).Map?.nodes.Count==5&&
            IceReading.Detect(picture,frost.Take(6).ToArray(),"",Array.Empty<Box>()).Map==null,"复核标题有效，缺少区域佐证不盲收");
        Test(IceReading.Detect(picture,new[]{frost[1],frost[2],Tx("作战")}).Match==null,"多个关名不误当战前");
        using(var isolated=new Journal(Path.Combine(path,"learning-test"))){
            var learner=new Shell(isolated,true);
            Reading Route()=>IceReading.Detect(picture,frost) with {Frame=null};
            learner.Apply(Route(),true,true);learner.Apply(Route(),false,false);
            Test(learner.run.Steps.Count==1&&!learner.run.Map!.observed,"导入画面不能充当窗口双帧或训练样本");
            learner.Apply(Route(),false,false);learner.Apply(Route(),false,false);
            Test(learner.run.Steps.Count==2&&learner.run.Map!.observed&&learner.MemoryFor(learner.run.Map).Views==1,
                "双帧实测成为样本，持续静止不重复学习");
            Test(learner.run.Forecasts.Count==3&&learner.run.Forecasts.All(q=>!q.Known&&q.Guess=="")&&
                learner.MemoryFor(learner.run.Map).Hints[2].Prior.Contains("第 2 / 3 列"),"实况坐标回放 · 三个诡秘均为中间列，不伪造商店或遭遇");
            learner.Nav(0);Render((FrameworkElement)learner.Content,"frost",950,580);
            if(AnnualStudy.Ready){
                Test(DisplayButton(learner,"诡意行商")==null,"第一层不套用二至五层年度样本");
                int difficulty=learner.run.Difficulty,area=learner.iceArea;
                learner.iceArea=2;learner.Nav(0);
                Render((FrameworkElement)learner.Content,"minlookup",950,580);
                learner.samplePage=1;learner.sampleFloor=4;
                Tap(learner,"诡意行商");
                Test(learner.iceTab==5&&learner.learnTab==4&&learner.sampleChoice==1&&learner.sampleFloor==1&&
                    learner.samplePage==0&&learner.run.Difficulty==difficulty&&learner.run.Forecasts.Count==3,
                    "从二层地图直达年度行商样本，不修改难度或预测");
                Render((FrameworkElement)learner.Content,"minshop",950,580);
                learner.learnTab=0;learner.iceArea=area;
            }
            learner.iceTab=5;learner.Nav(0);Render((FrameworkElement)learner.Content,"cold",950,580);learner.iceTab=0;
            learner.Undo();Test(learner.run.Forecasts.Count==0&&learner.MemoryFor(learner.run.Map).Views==0,"撤销后样本撤回，重新加载匹配缓存");
            learner.learnMaps=false;learner.Apply(Route(),false,false);learner.Apply(Route(),false,false);
            Test(!learner.run.Map!.observed&&learner.MemoryFor(learner.run.Map).Hints.Count==0,"关闭记忆后继续读图但不学习或提示");
            learner.Close();
        }
        if(AnnualStudy.Parts.Length>=14){
            using var dbSide=new Journal(Path.Combine(path,"branches-test"));
            var viewer=new Shell(dbSide,true);
            var sample=new Board{template="sami",floor=3,ok=true,auto=true,observed=true,source="窗口 · 可见节点"};
            for(int col=0;col<3;col++){
                for(int row=0;row<4;row++){
                    sample.nodes.Add(new Spot{col=col,row=row,x=.13+PublicRoutes.DX*col,y=.23+PublicRoutes.DY*row,
                        type=col==1&&row==1?KeyNodes.Mystery:"凶戾的预感"});
                    if(col>0)sample.edges.Add(new[]{(col-1)*4+row,col*4+row});
                }
            }
            viewer.run.Floor=3;viewer.run.Difficulty=14;
            viewer.run.Steps.Add(new(DateTime.Now,"年度对照模拟",3,"",sample));
            viewer.Nav(0);
            Test(DisplayButton(viewer,"连线对照")==null,"低难度不查 N15 相似连线");
            viewer.run.Difficulty=15;viewer.Nav(0);
            Tap(viewer,"连线对照");
            Test(DisplayButton(viewer,"隐藏 ")!=null&&DisplayButton(viewer,"下一格")?.IsEnabled==true,
                "地图展开连线对照，提供原片时码");
            Tap(viewer,"下一格");
            Test(DisplayButton(viewer,"上一格")?.IsEnabled==true&&viewer.run.Forecasts.Count==0&&
                 sample.nodes[5].type==KeyNodes.Mystery,"连线对照翻页不写预测或地图");
            Render((FrameworkElement)viewer.Content,"branchlookup");
            Tap(viewer,"连线对照");
            Test(DisplayButton(viewer,"下一格")==null,"再次点击收起连线对照");
            viewer.Close();
        }
        var pathReplay=Path.Combine(path,"reveal-test");
        // Use separate journal lifetimes so that a result must survive a real SQLite reload.
        for(int i=1;i<=3;i++){
            using var dbReplay=new Journal(pathReplay);if(i>1)dbReplay.NewRun();
            var replay=new Shell(dbReplay,true);
            void PairOfFrames(string caption){
                var source=frost.ToArray();source[3]=new(caption,1079,239,88,17);
                for(int k=0;k<2;k++)replay.Apply(IceReading.Detect(picture,source) with {Frame=null},false,false);
            }
            PairOfFrames("诡秘的预感");
            var map=replay.run.Map!;
            Test(replay.run.Forecasts.Count==3&&replay.run.Forecasts[0].Guess==(i==3?"不期而遇":"")&&
                (i==1||dbReplay.Recent().First().LocalReview!=""),"隔离探索 · 预测入库和局末复盘 "+i);
            var firstHint=replay.MemoryFor(map).Hints[2];
            Test(firstHint.Total==i-1&&firstHint.Lead==(i==3?"不期而遇":"")&&map.nodes[2].type=="诡秘的预感",
                $"隔离档案第 {i} 局 · 仅用前面已揭晓的独立局次，当前节点保持隐藏");
            if(i<3){
                PairOfFrames("不期而遇");PairOfFrames("诡秘的预感");
                Test(replay.MemoryFor(replay.run.Map).Hints[2].Recall=="不期而遇",
                    $"第 {i} 局 · 先隐藏、后揭晓、再隐藏，本局曾见可回查");
            }else{
                var liveCard=new Canvas();replay.HoverIce(map,map.nodes[2].x*1600,map.nodes[2].y*900,liveCard);
                Test(liveCard.Children.Count==1&&replay.run.StageId=="","悬停显示线索，未自动选择关卡");
                PairOfFrames("不期而遇");
                Test(replay.run.Forecasts.Count==3&&replay.run.Forecasts.Single(t=>t.Known).Hit,"隔离三局 · 开局前两局为训练，第三局晚到揭晓核验");
                replay.iceTab=5;
                for(int t=0;t<6;t++){
                    replay.learnTab=t;replay.Nav(0);
                    Render((FrameworkElement)replay.Content,"review"+t);
                    Render((FrameworkElement)replay.Content,"minrev"+t,950,580);
                }
                if(AnnualStudy.Ready&&AnnualStudy.Parts.Any(p=>p.bv=="BV1pTZcBSEFc"))
                    Test(DisplayButton(replay,"原揭晓 ")!=null&&DisplayButton(replay,"改写后 ")!=null&&
                        DisplayButton(replay,"揭晓 ")!=null,"预测边界保留相似反例与改写前后的原片入口");
                string savedRun=JsonSerializer.Serialize(replay.run);
                if(FieldNotes.Current!=null){
                    Tap(replay,"抗干扰复盘");
                    Render((FrameworkElement)replay.Content,"passage");
                    Render((FrameworkElement)replay.Content,"minrev7",950,580);
                    Tap(replay,"只看收支");
                    Render((FrameworkElement)replay.Content,"passagepay",950,580);
                    Test(replay.costsOnly&&DisplayButton(replay,"› ")!=null&&savedRun==JsonSerializer.Serialize(replay.run),
                        "抗干扰复盘可筛收支、定位原片，不改当前对局");
                    Tap(replay,"完整经过");
                }
                Tap(replay,"路线试走");Render((FrameworkElement)replay.Content,"minrev6",950,580);
                Tap(replay,"切换路线");Tap(replay,"重新选入口");
                Tap(replay,"4 层试走");Render((FrameworkElement)replay.Content,"survey4",950,580);
                Tap(replay,"5 层试走");Render((FrameworkElement)replay.Content,"survey5",950,580);
                Tap(replay,"看实走");Render((FrameworkElement)replay.Content,"surveyfacts",950,580);
                Tap(replay,"回到试算");
                Tap(replay,"连走三格");Render((FrameworkElement)replay.Content,"survey8",950,580);
                Tap(replay,"看实走");Render((FrameworkElement)replay.Content,"survey8facts",950,580);
                Tap(replay,"下行进迷境");Render((FrameworkElement)replay.Content,"hedge2",950,580);
                Tap(replay,"看实走");Render((FrameworkElement)replay.Content,"hedgefacts",950,580);
                Tap(replay,"失与得接行商");Render((FrameworkElement)replay.Content,"lossshop",950,580);
                Tap(replay,"回到起点");Tap(replay,"看实走");Render((FrameworkElement)replay.Content,"lossshopfacts",950,580);
                Tap(replay,"四次纵移");Render((FrameworkElement)replay.Content,"fourmoves",950,580);
                Tap(replay,"看实走");Render((FrameworkElement)replay.Content,"ledger",950,580);
                Tap(replay,"29:27");Render((FrameworkElement)replay.Content,"ledgerbuy",950,580);
                Tap(replay,"看完整路线");Tap(replay,"回到试算");
                Tap(replay,"路网接失与得");Render((FrameworkElement)replay.Content,"networkfirst",950,580);
                Tap(replay,"看宣告后");Render((FrameworkElement)replay.Content,"network",950,580);
                Tap(replay,"看实走");Render((FrameworkElement)replay.Content,"networkfacts",950,580);
                Tap(replay,"27:02");Render((FrameworkElement)replay.Content,"networkpay",950,580);
                Tap(replay,"回到试算");Tap(replay,"回宣告前");
                Tap(replay,"异德归队");Render((FrameworkElement)replay.Content,"return3",950,580);
                Tap(replay,"只带 2 点试走");Render((FrameworkElement)replay.Content,"return2",950,580);
                Tap(replay,"换成 3 点试走");Tap(replay,"看实走");Tap(replay,"10:37");
                Render((FrameworkElement)replay.Content,"returnfee",950,580);
                Tap(replay,"双树篱");Tap(replay,"只带 1 点");
                Render((FrameworkElement)replay.Content,"doublecredit",950,580);
                Tap(replay,"按普通树篱");Render((FrameworkElement)replay.Content,"doubleplain",950,580);
                Tap(replay,"恢复迁徙协语");Tap(replay,"看实走");Tap(replay,"1:19:43");
                Render((FrameworkElement)replay.Content,"doublefact",950,580);
                Tap(replay,"商后追失");Tap(replay,"只剩 1 点");
                Render((FrameworkElement)replay.Content,"chase1",950,580);
                Tap(replay,"留足 2 点");Render((FrameworkElement)replay.Content,"chase2",950,580);
                Tap(replay,"看实走");Tap(replay,"1:02:47");
                Render((FrameworkElement)replay.Content,"chasepay",950,580);
                Tap(replay,"出洞上行");Tap(replay,"看实走");
                Render((FrameworkElement)replay.Content,"aftermaze",950,580);
                Tap(replay,"进店绕紧急");Tap(replay,"只带 1 点");
                Render((FrameworkElement)replay.Content,"beforeurgent",950,580);
                Tap(replay,"上行进迷境");
                Render((FrameworkElement)replay.Content,"plainclimb",950,580);
                Tap(replay,"只带 1 点");
                Render((FrameworkElement)replay.Content,"saveclimb",950,580);
                Test(savedRun==JsonSerializer.Serialize(replay.run),"复盘进层图与中途分岔、切换路线、查看实走不污染当前对局");
                using var verify=new Journal(pathReplay);
                Test(verify.Current.Forecasts.Single(t=>t.Known).Hit,"重开 SQLite 保留首次预测和精确揭晓");
                replay.learnTab=0;replay.Nav(0);
                int floor=map.floor;
                Tap(replay,"排除 "+floor+" 层");
                using(var checkMask=new Journal(pathReplay)){
                    Test(checkMask.Current.Ignores(floor)&&checkMask.Current.Forecasts.Single(t=>t.Known).Hit&&
                        !checkMask.Current.ActiveForecasts.Any()&&FogAudit.Evidence(checkMask.Current)==""&&
                        replay.MemoryFor(map).Hints.Count==0&&replay.status.Text.Contains("已排除整层")&&
                        replay.hudMessage.Contains("已排除整层"),"漏拍宣告 · 重开保留手动排除，更新主窗与浮栏，原始答案仍在");
                }
                Render((FrameworkElement)replay.Content,"exclude",950,580);
                Tap(replay,"恢复 "+floor+" 层");
                Test(replay.run.ActiveForecasts.Single(t=>t.Known).Hit&&replay.MemoryFor(map).Hints[2].Total==2,
                    "恢复本层后继续按首次预测复盘");
                replay.Undo();replay.Undo();
                replay.iceTab=5;replay.learnTab=0;replay.reviewId=1;replay.Nav(0);
                Tap(replay,"排除 "+floor+" 层");
                Test(!replay.run.Ignores(floor)&&verify.Recent().Single(x=>x.Id==1).Ignores(floor)&&
                    replay.MemoryFor(replay.run.Steps.First(s=>s.board!=null).board).Hints[2].Total==1,
                    "指定历史局排除时只撤回那一局的票，同时清理缓存");
                Tap(replay,"恢复 "+floor+" 层");replay.reviewId=0;
                Test(!verify.Recent().Single(x=>x.Id==1).Ignores(floor)&&
                    replay.MemoryFor(replay.run.Steps.First(s=>s.board!=null).board).Hints[2].Total==2,
                    "重新启用历史局，现有对局预测不重写");
                replay.Undo();Test(replay.run.Forecasts.All(t=>!t.Known),"撤销揭晓后同步撤回命中");
            }
            if(AnnualStudy.Ready&&i==3){
                replay.iceTab=5;replay.learnTab=4;replay.sampleChoice=5;replay.Nav(0);
                Render((FrameworkElement)replay.Content,"mincatalog",950,580);
                if(AnnualStudy.Parts.Length>10){
                    Tap(replay,"下一页");
                    Test(replay.samplePage==1&&DisplayButton(replay,"上一页")?.IsEnabled==true,"年度片单可翻页并回看");
                    Tap(replay,"诡意行商 ");
                    Test(replay.samplePage==0&&replay.sampleChoice==1&&DisplayButton(replay,"揭晓 ")!=null,
                        "更换重点格后返回首页，出现揭晓原片按钮");
                }
                replay.sampleChoice=1;replay.sampleSightings=true;replay.Nav(0);
                Render((FrameworkElement)replay.Content,"minsightings",950,580);
                Tap(replay,"失与得 ");
                Test(replay.sampleChoice==0&&DisplayButton(replay,"出现 ")!=null,"同层记录按重点格筛选，保留原片入口");
            }
            replay.Close();
        }
        // Source-only builds may run with no optional map images. Provide the
        // previous state for the event transition without claiming an OCR pass.
        if(run.Map==null)run.Take(new Board{floor=4,ok=true,template="sami",source="测试前置地图"});
        var found=IceReading.Detect(picture,new[]{Tx("木裂前兆")});
        Apply(found,true,true);Test(iceTab==2&&iceEvent=="木裂前兆"&&run.Map?.floor==4,"事件页面匹配并保留上次地图");
        Test(IceReading.Detect(picture,new[]{Tx("英雄")}).Goods.Any(x=>x.name=="英雄"&&x.type=="密文板"),"密文板文字作为待确认候选");
        using var profile=new Journal(Path.Combine(path,"demo-test"));
        SeedIce(profile);SeedIce(profile);
        var other=new Shell(profile,true,true);var content=(FrameworkElement)other.Content;
        Test(other.MemoryFor(other.run.Map).Hints.Values.Any(h=>h.Lead=="大迁徙")&&profile.Recent().Count==0,
            "独立演示三局样例仅在内存生成，不写入对局档案");
        Test(other.run.Bag.Count==47&&other.run.Floor==4&&other.run.Stage!=null,"演示仅初始化一次并独立保存");
        Test(RelicBridge.Current(other.run).Length==1,"萨米演示仅一件支援道具在用");
        for(int i=0;i<6;i++){other.iceTab=i;other.Nav(0);Render(content,"ice"+i);Render(content,"small"+i,950,580);}
        var savedStats=other.run.HudStats;
        var savedEvent=other.iceEvent;
        other.run.HudStats=new(savedStats){["抗干扰指数"]="3"};
        other.iceTab=2;other.iceEvent="鲍勃杂货店";other.Nav(0);Render(content,"eventgate",950,580);
        other.iceEvent="负伤的主树";other.Nav(0);Render(content,"eventgain",950,580);
        other.run.HudStats=savedStats;other.iceEvent=savedEvent;
        other.iceTab=4;
        if(AnnualStudy.Ready){
            other.Nav(0);
            Tap(other,"先锋  ›");
            Test(other.draftSection==6&&IceData.Picks[other.draftJob].ticket=="先锋","六星总览直接进入所选职业的录像抓位");
            Tap(other,"特种");
            Test(IceData.Picks[other.draftJob].ticket=="特种"&&DisplayButton(other,"选中 ")!=null,
                "录像抓位切换职业券，保留选中动作的原片入口");
        }
        for(int t=1;t<DraftGuide.Sections.Length;t++){
            other.draftSection=t;other.Nav(0);Render(content,"draft"+t);Render(content,"minpick"+t,950,580);
        }
        other.draftSection=0;
        Test(DraftGuide.Cost(-1,6)==null&&DraftGuide.Cost(5,6)==6&&DraftGuide.Cost(6,6)==7&&DraftGuide.Cost(15,5)==4&&DraftGuide.Cost(15,4)==3&&DraftGuide.Cost(15,3)==0,"抓位首招门槛、未知与 N6 边界");
        Test(DraftGuide.Cost(15,6,true,2)==0&&DraftGuide.Cost(15,6,false,1)==5&&DraftGuide.Cost(15,6,true)==3,"特训、对应职业与普通进阶费用");
        var draftCheck=new Run{Difficulty=15};
        draftCheck.HudStats["希望"]="8/6";Test(DraftGuide.Hope(draftCheck)==null,"异常希望不采纳");
        draftCheck.HudStats["希望"]="5／6";Test(DraftGuide.Hope(draftCheck)==5&&DraftGuide.Context(draftCheck).Contains("进阶"),"剩余希望与进阶建议");
        string pickNames=string.Join(" ",Enumerable.Range(0,6).SelectMany(k=>DraftGuide.Rows(k,15,0)).SelectMany(k=>k));
        Test(new[]{"莫菲丝","罗兰","初旬","引星棘刺","蕾缪安"}.All(pickNames.Contains),"近期新增干员和模组出现在抓位页");
        var demoReport=other.MemoryFor(other.run.Map);
        var priorityList=Targets(other.run.Map!,demoReport);
        Test(priorityList.Length==1&&demoReport.Hints[priorityList[0]].Lead==KeyNodes.Tree&&
            !MemoryText(new Spot{type="凶戾的预感"},new MemoryHint{Lead="大迁徙"}).Contains("大迁徙"),
            "地图和浮窗优先树洞预测，作战不占编号且不报隐藏关名");
        other.iceTab=0;
        foreach(int i in Enumerable.Range(1,5)){other.Nav(i);Render(content,"tab"+i);}
        other.recStats=true;other.Nav(4);Render(content,"stats");other.recStats=false;
        other.bagTab=1;other.Nav(2);Render(content,"totem");Render(content,"totemSmall",950,580);
        other.Demo();Render(other.DemoHud(),"dock",1440,810);
        other.TogglePanel("藏品");Render(other.DemoHud("藏品"),"boards",1600,900);
        other.TogglePanel("地图");Render(other.DemoHud("地图"),"area",1600,900);
        other.Demo();
        other.Nav(2);
        other.Change(r=>DeclareTotems(r,"英雄","歌唱"));Test(other.run.Bag.Count(x=>x.used)==2,"密文宣告进入档案");
        other.Undo();Test(!other.run.Bag.Any(x=>x.used),"撤销宣告恢复两块板");
        other.Close();
        using(var load=new Journal(path))Test(load.Current.StageId==run.StageId&&load.Current.Steps.Count==run.Steps.Count,"萨米记录重启恢复");
        Catalog.Set(false);Test(Catalog.Stages.Length==127&&Catalog.Items.Length==357,"切回黑流资料完整");
        Catalog.Set(true);Test(Catalog.Stages.Length==99&&Catalog.Theme=="探索者的银凇止境","再切回萨米");
    }
}
