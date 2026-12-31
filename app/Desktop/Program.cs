using System.Threading;
namespace Tide;
public static partial class Entry{
    static int Start(string[] args){
        bool checkAssets=AssetStartup.IsCheck(args);
        if(checkAssets && !AssetStartup.LocalCheck(AppContext.BaseDirectory))return AssetStartup.Incomplete;
        if(args.Length>=2&&args[0]=="--check-ui")return Shell.ReviewThemes(args);
        if(args.Length>0&&args[0]=="--replay-batch")return ReplayBatch.Run(args);
        bool test=args.Length>=2&&args[0] is "--test" or "--window-test" or "--test-sami" or "--test-intel-sami" or "--window-sami" or "--test-sarkaz" or "--window-sarkaz" or "--test-sui" or "--window-sui";
        bool demo=args.Contains("--demo");
        bool sessionOffline=args.Contains("--offline");
        string profiles;
        try{profiles=test?Path.GetFullPath(args[1]):UpdateSlots.Home;}
        catch{
            if(!test)MessageBox.Show("找不到共用存档目录。请保留便当版本文件夹，从原便携根目录启动，勿单独移动新版。","小刻的肉鸽便当");
            return 1;
        }
        string pref=Path.Combine(profiles,"上次主题.txt");
        string FolderFor(string theme)=>Path.Combine(profiles,(theme=="sui"?"界园-":theme=="sami"?"萨米-":theme=="sarkaz"?"萨卡兹-":"")+(demo?"演示记录":"我的记录"));
        string LastTopic(){
            try{return File.ReadAllText(pref).Trim() switch{"sui"=>"sui","blackflow"=>"blackflow","sarkaz"=>"sarkaz",_=>"sami"};}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){return "sami";}
        }
        string choice=test?args[0].EndsWith("-sui")?"sui":args[0].EndsWith("-sarkaz")?"sarkaz":args[0].EndsWith("-sami")?"sami":"blackflow":
            args.Contains("--sui")?"sui":args.Contains("--sarkaz")?"sarkaz":args.Contains("--sami")?"sami":args.Contains("--blackflow")?"blackflow":
            demo||!File.Exists(pref)?"sami":LastTopic();
        bool ice=choice=="sami";
        string root=test&&args[0] is not ("--window-sui" or "--window-sami" or "--window-sarkaz")?Path.GetFullPath(args[1]):FolderFor(choice);
        if(!test&&demo&&sessionOffline&&args.Contains("--panorama-demo"))
            root=Path.Combine(profiles,(ice?"萨米":choice)+"-整层演示记录");
        try{
            using var single=new Mutex(true,test?"Local\\Tide_Check_"+Environment.ProcessId:demo?"Local\\Tide_Demo_02":"Local\\Tide_IS_BlackFlow_01",out bool owner);
            if(!owner){MessageBox.Show("已有同类助手在运行，请从任务栏打开。","小刻的肉鸽便当");return 0;}
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            if(!test&&!demo&&UpdateSlots.Player.Redirect(args))return 0;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            UseTheme(app);
            if(!test&&!demo){
                if(!UseStatement.Enter(profiles,choice,ref args)){
                    UpdateSlots.Player.DeferUnconfirmedLaunch(UpdateSlots.Running);
                    app.Shutdown();return 0;
                }
                sessionOffline=args.Contains("--offline");
            }
            if(!checkAssets&&!AssetStartup.Prepare(app,AppContext.BaseDirectory,choice,args,w=>w.Show()))return AssetStartup.Incomplete;
            if(!test&&!demo&&!checkAssets)ModelResources.Boot(Path.Combine(profiles,"便当资源"));
            app.ShutdownMode=ShutdownMode.OnMainWindowClose;
            if(!test&&!demo){
                var trail=SupportTrail.Live=new SupportTrail(UpdateSlots.Home);
                trail.Mark(Signal.Started,choice);
                AppDomain.CurrentDomain.UnhandledException+=(_,error)=>{
                    trail.Mark(Signal.Fatal,"",error.ExceptionObject as Exception);trail.Flush();
                };
            }

            app.Exit+=(_,_)=>{SupportTrail.Live?.Mark(Signal.Closing);SupportTrail.Live?.Flush();Shell.EndTabSession();};


            Catalog.Set(choice);
            using var db=new Journal(root,demo?Shell.SeedExample:null);
            bool armed=!test&&!demo&&(args.Contains("--arm")||args.Contains("--background"));
            var shell=new Shell(db,test,demo,armed||args.Contains("--map")?false:null,sessionOffline);
            if(!test&&demo&&args.Contains("--hud"))shell.Demo();
            if(!test&&demo&&sessionOffline&&args.Contains("--panorama-demo")){if(ice)shell.PreviewSweep();else shell.PreviewAtlas();}
            if(armed){
                shell.ShowActivated=false;shell.WindowState=WindowState.Minimized;shell.RevealOnConnect=args.Contains("--arm");
            }
            app.MainWindow=shell;
            Connect(shell);
            if(test&&(args[0]=="--window-sui"||args[0]=="--window-test"||args[0]=="--window-sami"||args[0]=="--window-sarkaz")){
                app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                app.Startup+=async (_,_)=>{
                    try{if(Catalog.Sui)await shell.GardenWindowCheck(root,args.Skip(2).ToArray());else if(Catalog.Sarkaz)await shell.StoryWindowCheck(root,args.Skip(2).ToArray());else if(ice)await shell.SamiWindowCheck(root,args[2]);else await shell.WindowCheck(root,args[2]);app.Shutdown(0);}
                    catch(Exception e){File.WriteAllText(Path.Combine(root,"最近错误.txt"),e.ToString());app.Shutdown(1);}
                };
                return app.Run();
            }
            if(test){
                if(Catalog.Sui)shell.GardenCheck(root,args.Skip(2).ToArray());else if(Catalog.Sarkaz)shell.StoryCheck(root,args.Skip(2).ToArray());else if(ice)shell.SamiCheck(root,args.Skip(2).ToArray(),args[0]=="--test-intel-sami");else shell.Check(root,args.Skip(2).ToArray());return 0;
            }
            void Connect(Shell current){
                current.ChangeTheme=()=>{
                    string before=Catalog.Topic;
                    string target=current.ThemeRequest??(before=="sami"?"blackflow":"sami");
                    current.ThemeRequest=null;
                    current.SwitchTo(target,FolderFor,(topic,data,automatic)=>{
                        Shell? next=null;
                        try{
                            Catalog.Set(topic);
                            next=new Shell(data,test,demo,current.OnHome,sessionOffline){WindowStartupLocation=WindowStartupLocation.Manual,
                                Left=current.RestoreBounds.Left,Top=current.RestoreBounds.Top,Width=current.RestoreBounds.Width,Height=current.RestoreBounds.Height,WindowState=current.WindowState};
                            if(test){next.Opacity=0;next.ShowActivated=false;next.ShowInTaskbar=false;}
                            Connect(next);next.RestoreSection(current);next.ContinueGame(current,automatic);
                            app.MainWindow=next;next.Show();SupportTrail.Live?.Mark(Signal.ThemeChanged,topic);
                        }catch{
                            app.MainWindow=current;
                            next?.Close();
                            Catalog.Set(before);ExpeditionSkin.SetResources(app);current.RestoreTransitions();throw;
                        }
                        next.Closed+=(_,_)=>data.Dispose();
                        current.Close();
                        if(!demo)try{File.WriteAllText(pref,Catalog.Topic);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){/* active theme stays */ }
                    });
                };
            }
            app.DispatcherUnhandledException+=(_,e)=>{
                SupportTrail.Live?.Mark(Signal.UiError,Catalog.Topic,e.Exception);SupportTrail.Live?.Flush();
                MessageBox.Show("本次操作未完成。可在「设置 → 问题反馈」中查看诊断信息。","小刻的肉鸽便当");e.Handled=true;
            };
            if(!demo)shell.Loaded+=(_,_)=>{
                try{UpdateSlots.Player.Healthy();}
                catch{
                    MessageBox.Show("无法写入启用确认。请检查便携目录的剩余空间和写入权限，修复后从根目录重开。存档仍在原位置。","小刻的肉鸽便当");
                    app.Shutdown(1);
                }
            };
            var exit=app.Run(shell);
            if(!demo&&exit==0&&UpdateSlots.Restart)UpdateSlots.Start(UpdateSlots.Home,sessionOffline?new[]{"--offline"}:Array.Empty<string>());
            return exit;
        }catch(Exception e){
            if(test)try{Directory.CreateDirectory(root);File.WriteAllText(Path.Combine(root,"最近错误.txt"),e.ToString());}catch{}
            else{SupportTrail.Live?.Mark(Signal.StartupError,choice,e);SupportTrail.Live?.Flush();}
            if(!test)MessageBox.Show("启动失败，请保留原便携目录和本地记录，检查版本文件及写入权限。\n错误码 0x"+e.HResult.ToString("X8"),"小刻的肉鸽便当");return 1;
        }
    }
}
public sealed partial class Shell{
 internal void Check(string dir,string[] args){
    var results=new List<string>();
    void Assert(bool ok,string text){if(!ok)throw new Exception(text);results.Add("通过  "+text);}
    var root=(FrameworkElement)Content;
    void Render(UIElement element,int w,int h,string path){
        if(element is FrameworkElement fe&&element!=root)System.Windows.Documents.TextElement.SetFontFamily(fe,FontFamily);
        element.Measure(new Size(w,h));element.Arrange(new Rect(0,0,w,h));element.UpdateLayout();
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(element);LocalVision.Save(bmp,Path.Combine(dir,path+".png"));
    }
    Assert(Catalog.Maps.Length==43&&Catalog.Maps.All(m=>Board.Preview(m).Valid()),"43 个构型可绘制");
    Assert(Catalog.Stages.Length==127&&Catalog.Stages.Select(s=>s.id).Distinct().Count()==127,"关卡 ID 互异");
    Assert(Catalog.Items.Length==357,"物品与实托邦目录");
    Box Tx(string name)=>new(name,0,0,20,20);
    Assert(Catalog.Match(new[]{Tx("猎犬病原")},out var amb)==null&&amb,"同名拒绝猜测");
    Assert(Catalog.Match(new[]{Tx("猎犬病原"),Tx("紧急作战")},out _)?.id=="ro6_e_1_1","紧急消歧");
    Assert(Catalog.Match(new[]{Tx("猎犬病原"),Tx("作战")},out _)?.id=="ro6_n_1_1","普通消歧");
    Assert(Catalog.Stages.First(s=>s.id=="ro6_n_1_1").enemies.Sum(a=>a.count)==15&&Catalog.Stages.First(s=>s.id=="ro6_e_1_1").enemies.Sum(a=>a.count)==14,"固定数量 15 / 14");
    Render(root,1140,732,"home");
    Render(Brand(),36,36,"brand");
    foreach(var file in args){
        var pic=LocalVision.Load(file);
        var read=Task.Run(()=>Scanner.ReadAsync(pic,0,true)).GetAwaiter().GetResult();
        File.WriteAllText(Path.Combine(dir,"read.json"),JsonSerializer.Serialize(read));
        Assert(read.Map?.nodes.Count==35&&read.Map.edges.Count==37&&read.Map.floor==3&&read.Map.Here is {row:1,col:1},"真实第三层截图经 Windows OCR 与完整识图组件 → 35 格、37 条边、当前位置 (1,1)");
        Assert(read.Map?.gold==15,"地图源石锭读数为 15");
        Assert(read.Map?.Distance(read.Map.nodes.FindIndex(n=>n.current))==0,"地图步数起点");
        Apply(read,true,true);var size=run.Steps.Count;Apply(read,true,true);
        Assert(run.Steps.Count==size,"重复导入不重复记步");
        Render(root,1140,732,"map");
        Render(root,950,580,"small");
        Demo();
        Render(DemoHud(),1280,720,"bar");
        var board=run.Map!;int clueIdx=board.nodes.FindIndex(n=>n.row==3&&n.col==4);
        Assert(clueIdx>=0&&Clues.Candidates(board,clueIdx).Contains("误入奇境")&&Clues.Frequency(board,clueIdx,"误入奇境")=="53.1%"&&Clues.Events(board,clueIdx).Length==14,"节点候选、同类步数频率与本层 14 个事件");
        var mock=Hud("地图");mock.Measure(new Size(1600,900));mock.Arrange(new Rect(0,0,1600,900));mock.UpdateLayout();
        var pos=mock.Children.OfType<BoardView>().Single().Position(clueIdx);
        FloatAt(mock,ClueCard(board,clueIdx,()=>{},810),pos,1600,850);
        Render(mock,1600,900,"hover");
        TogglePanel("地图");Render(DemoHud(),1280,720,"sheet");Demo();
        Apply(new Reading(null,null,false,"无地图",Array.Empty<Box>(),Array.Empty<Item>(),0),true,true);
        Assert(live==null&&run.Map?.floor==3,"离开地图保留回看");
    }
    Nav(1);UseStage(Catalog.Stages[0]);UseStage(Catalog.Stages[1]);Nav(1);
    Assert(run.StageId=="ro6_e_1_1","关卡页重复选择并切换变体");
    var count0=run.Steps.Count;UseStage(Catalog.Stages[1]);Assert(count0==run.Steps.Count,"重复确认不重复记录");
    Assert(Share.Build(Catalog.Stages[0].tomimi,15,5,new[]{"黑流地脉","追忆","探测先锋","探测先锋","探测先锋","怦然信标"},out var missed,100).EndsWith("AQUPAwAHAwQAD2QF")&&missed.Length==0,"Tomimi 本局参数匹配上游测试码");
    int prev=run.Bag.Count;
    Change(r=>{r.Bag.Add(new Goods("回声玉米","零件",64));r.Bag.Add(new Goods("回声玉米","零件",43));r.Log("验收 · 两个独立零件");});
    Assert(run.Bag.Count==prev+2&&run.Bag.TakeLast(2).Sum(x=>x.value)==107,"不同估价独立记账");
    Demo();Render(DemoHud("TOMIMI"),1280,720,"barstage");Demo();
    for(int k=1;k<=5;k++){Nav(k);Render(root,1140,732,"tab"+k);}
    Nav(3);
    IEnumerable<T> Controls<T>(DependencyObject o) where T:DependencyObject {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++){
            var child=VisualTreeHelper.GetChild(o,i);if(child is T x)yield return x;
            foreach(var sub in Controls<T>(child))yield return sub;
        }
    }
    Render(root,1140,732,"notes");
    var ed=Controls<TextBox>(page).Single();ed.Text="第一条笔记"; Assert(ReadNote(noteKey)==ed.Text,"笔记自动保存");
    File.WriteAllText(db.NotePath(noteKey),"外部内容");ed.Text="第二条笔记";
    Assert(ReadNote(noteKey)==ed.Text&&Directory.GetFiles(Path.Combine(db.Root,"笔记"),"*外部版本*.md").Length>0,"外部修改另存");
    Undo();Assert(run.Bag.Count==prev,"回退背包变化");
    using(var verify=new Journal(dir))Assert(verify.Current.StageId==run.StageId&&verify.Current.Steps.Count==run.Steps.Count,"SQLite 持久化复查");
    var original=JsonSerializer.Serialize(run);
    foreach(string key in new[]{"收藏品","零件"}){
        int n=0;
        foreach(var x in Catalog.Items.Where(x=>x.type==key).Skip(2).Take(key=="零件"?14:60)){
            run.Bag.Add(new Goods(x.name,key,key=="零件"?38+n*3:null,"",x.id,n++==3&&key!="零件"));
        }
    }
    run.HudStats=new(){{"目标生命值","8/16"},{"护盾","6"},{"指挥等级","9"},{"希望","4/11"},{"行动力","2"},{"零件容量","17"}};
    run.Team.AddRange(new[]{"芬","克洛丝","斑点"});run.Roster.AddRange(run.Team);
    run.Log("验收样本");
    Nav(2);Render(root,1140,732,"bag");Render(root,950,580,"bagSmall");
    Demo();TogglePanel("藏品");Render(DemoHud(),1440,810,"inventory");
    bagDensity=3;RefreshHud();Render(DemoHud(),1440,810,"dense");
    bagTab=1;RefreshHud();Render(DemoHud(),1440,810,"parts");
    bagTab=2;RefreshHud();Render(DemoHud(),1280,720,"team");
    bagTab=3;RefreshHud();Render(DemoHud(),1280,720,"roster");
    bagTab=0;bagDensity=0;TogglePanel("备忘录");Render(DemoHud(),1440,810,"memo");
    TogglePanel("计算器");Render(DemoHud(),1280,720,"calc");Render(root,1140,732,"demoCalc");
    void Press(string label){
        var b=Controls<Button>(page).First(b=>b.Content is TextBlock t&&t.Text==label);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    Press("9");Press("×");Press("7");Press("=");Assert(Controls<TextBlock>(page).Any(x=>x.Text=="63"),"快捷栏计算器 9 × 7 = 63");
    Press("÷");Press("0");Press("=");Assert(Controls<TextBlock>(page).Any(x=>x.Text=="无法计算"),"计算器拒绝除零");
    Demo();old=run;Nav(4);Render(root,1140,732,"replay");old=null;recStats=true;Nav(4);Render(root,1140,732,"stats");
    recStats=false;
    db.Restore(original);
    var item=Catalog.Items.First(g=>g.name=="悲伤的红");
    var itemBox=new Box(item.name,900,540,240,72);
    var itemFrame=new Reading(null,null,false,"",new[]{itemBox},new[]{item},0,3840,2160);
    var layer=new Canvas{Width=1600,Height=900};
    TrackItem(itemFrame,400,240,100,layer);TrackItem(itemFrame,400,240,949,layer);
    Assert(layer.Children.Count==0,"悬停不足 850 毫秒不显示物品提示");
    TrackItem(itemFrame,400,240,950,layer);
    Assert(layer.Children.Count==1&&run.Bag.Count==prev,"4K 识别框坐标换算正确，850 毫秒显示物品说明，未入包");
    Render(layer.Children[0],330,180,"item-tooltip");
    TrackItem(null,400,240,5101,layer);Assert(layer.Children.Count==0,"物品名称离开画面即撤销提示");
    var oldNo=run.Id;
    db.NewRun();
    Assert(run.Id>oldNo&&run.Bag.Count==0&&run.Map==null&&run.Stage==null&&db.Recent().First().Id==oldNo,"新局清空现场并保留历史");
    Assert(ReadNote(noteKey)=="第二条笔记","跨局保留笔记");
    var fixture=Boxed(V(T("紧急作战",35,Ink,true,M(20,15)),T("猎犬病原",56,Ink,true,M(20,35))),Bg,0,50);
    Render(fixture,1280,720,"stage-test");
    var image=LocalVision.Load(Path.Combine(dir,"stage-test.png"));
    var found=Task.Run(()=>Scanner.ReadAsync(image,0,false)).GetAwaiter().GetResult();
    Assert(found.Match?.id=="ro6_e_1_1","合成战前文字图经 Windows OCR 匹配紧急关卡");
    Apply(found,false,false);Assert(run.Stage==null,"初次自动读关需复核");
    Apply(found,false,false);Assert(run.Stage?.kind=="紧急","连续两次读关后确认");
    foreach(int pageIndex in Enumerable.Range(0,6)){Nav(pageIndex);Render(root,950,580,"narrow"+pageIndex);}
    var snapshot=JsonSerializer.Serialize(run);
    using(var demoStore=new Journal(Path.Combine(dir,"示例自测"))){
        SeedExample(demoStore);SeedExample(demoStore);
        var demo=new Shell(demoStore,true,true);
        demo.Demo();
        Assert(demo.run.Bag.Count==79&&demo.run.Floor==3&&demo.run.Stage?.enemies.Length==7&&demo.offline,"独立演示档案两次打开不会重复入包，默认离线");
        Render((FrameworkElement)demo.Content,1140,732,"example");
        var labeled=Controls<Button>(demo.page).Select(System.Windows.Automation.AutomationProperties.GetName);
        Assert(dockOrder.All(label=>labeled.Contains(label)),"七个快捷入口渲染可用");
        void DockClick(string name){
            Controls<Button>(demo.page).First(x=>System.Windows.Automation.AutomationProperties.GetName(x)==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render((FrameworkElement)demo.Content,1140,732,"demo-active");
            Assert(demo.mode==name,"点击打开"+name);
        }
        DockClick("藏品");
        Render(demo.DemoHud("藏品"),1600,900,"inventory");
        Controls<Slider>(demo.page).Single().Value=3;
        Assert(demo.bagDensity==3,"滑块切换至十二列");
        Render(demo.DemoHud(),1600,900,"dense");
        demo.bagTab=1;
        Render(demo.DemoHud(),1600,900,"parts");
        DockClick("地图");Render(demo.DemoHud("地图"),1600,900,"sheet");
        DockClick("备忘录");Render(demo.DemoHud(),1600,900,"memo");
        DockClick("计算器");
        demo.Demo();
        demo.Nav(4);Render((FrameworkElement)demo.Content,1140,732,"records");
        demo.bagTab=0;demo.bagPending="catalog";demo.Nav(2);Render((FrameworkElement)demo.Content,950,580,"catalog");
        var initialSupport=RelicBridge.Current(demo.run);
        var busySupport=Controls<Button>(demo.page).Single(x=>x.ToolTip?.ToString()?.StartsWith("正在使用 支援")==true);
        Assert(initialSupport.Length==1&&!busySupport.IsEnabled,"演示仅一件支援道具在用，禁用重复添加");
        var hit=Controls<Button>(demo.page).First(x=>x.ToolTip?.ToString()?.StartsWith("添加 ")==true);
        hit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(demo.run.Bag.Count==80,"图鉴中点选物品仅增加一件");demo.Undo();
        Assert(demo.run.Bag.Count==79&&JsonSerializer.Serialize(run)==snapshot,"撤销演示物品，正式测试档案未受影响");
        demo.bagTab=0;demo.bagPending="catalog";demo.Nav(2);Render((FrameworkElement)demo.Content,950,580,"switch-tool");
        var replacement=Controls<Button>(demo.page).First(x=>x.ToolTip?.ToString()?.StartsWith("换用 支援")==true);
        Assert(replacement.IsEnabled&&replacement.ToolTip.ToString()!.Contains(initialSupport.Single()),"图鉴换用前标明会换下的支援道具");
        replacement.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var activeSupport=RelicBridge.Current(demo.run);
        Assert(activeSupport.Length==1&&!activeSupport.SequenceEqual(initialSupport)&&demo.run.Bag.Count==80,"换用后仅新支援道具生效");
        demo.Undo();
        Assert(demo.run.Bag.Count==79&&RelicBridge.Current(demo.run).SequenceEqual(initialSupport)&&JsonSerializer.Serialize(run)==snapshot,"撤销换用后原支援道具恢复，正式测试档案未受影响");
        demo.Close();
    }
    File.WriteAllLines(Path.Combine(dir,"checks.txt"),results);
 }
}
