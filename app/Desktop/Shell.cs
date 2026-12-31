using Microsoft.Win32;
using System.Windows.Shell;
using WL=Tide.WindowsList;
namespace Tide;

public sealed partial class Shell:Window
{
    // Read the built label, including a local preview suffix. Update checks
    // still compare the numeric assembly version, never this display text.
    static readonly string VersionLabel=typeof(Shell).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false)
        .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0]
        ??typeof(Shell).Assembly.GetName().Version?.ToString(3)??"";
    internal Action? ChangeTheme;
    internal string? ThemeRequest;
    readonly Journal db;
    Run run=>db.Current;
    readonly Border page=new(),rail=new(),statusHolder=new();
    readonly TextBlock status=T("",12,Sub), state=T("",12,Mint,true);
    readonly LinkedList<string> undo=new();
    readonly string[] titles={"地图","关卡","藏品","备忘录","个人数据","设置"};
    int currentPage; bool offline;
    internal bool testing,example;
    readonly bool forceOffline;
    public Shell(Journal journal,bool test=false,bool demo=false,bool? landing=null,bool sessionOffline=false){
        example=demo;
        automaticResults=journal.Setting("bento-auto","1")=="1";
        if(journal.Current.Done||journal.Current.Id>1&&journal.Current.Steps.Count==0)
            settlement.WaitForDeparture();
        db=journal;testing=test; forceOffline=sessionOffline; offline=forceOffline||db.Setting("offline")=="1"; autoScan=db.Setting("scan","1")=="1";hotkey=db.Setting("key","Tab");
        guideEnabled=db.Setting("sweep-tips","1")=="1";guideLearned=db.Setting("sweep-learned")=="1";
        storyLearn=Catalog.Sarkaz&&db.Setting("sarkaz-memory","1")=="1";
        learnMaps=Catalog.Sami&&db.Setting("sami-memory","1")=="1";
        InitFood();
        selectedStage=run.Stage??Catalog.Stages[0];
        Title=AppName+(example?"  ·  独立演示":"  ·  集成战略助手"); Background=C(Bg);Foreground=C(Ink);FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei");FontSize=14;
        UseLayoutRounding=true;SnapsToDevicePixels=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        MinWidth=950; MinHeight=580; Width=test?1140:Math.Clamp(SystemParameters.WorkArea.Width-40,MinWidth,1440);
        Height=test?732:Math.Clamp(SystemParameters.WorkArea.Height-38,MinHeight,900);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=44,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
        Transit.Enabled=motion=db.Setting("motion","1")=="1";
        showNavigator=db.Setting("navigator","1")=="1";followGame=FollowEnabled();
        night=db.Setting("aurora","0")=="1";
        ExpeditionSkin.SetResources(Application.Current);
        var theme=Pick(Catalog.Theme,ExpeditionSkin.Keys.Select(k=>ExpeditionSkin.For(k).Title),i=>RequestTopic(ExpeditionSkin.Keys[i]),182);
        theme.Height=31;theme.ToolTip="切换肉鸽与本局记录    Ctrl + 1 / 2 / 3 / 4";
        var home=B("",OpenHome,"Transparent",Ink,40,null,0);
        home.ToolTip=AppName+"首页    Alt + Home";
        System.Windows.Automation.AutomationProperties.SetName(home,AppName+"首页");
        var crest=Boxed(Brand(),"Transparent",0,1);crest.Width=38;
        var logo=V(Latin("CEOBE'S   BENTO",10,Alloy),T(AppName,15,Ink,true));logo.VerticalAlignment=VerticalAlignment.Center;
        home.Content=H(crest,MarginOf(logo,M(9,0,11)));
        var title=H(home,MarginOf(Skin.Emblem(22),M(3,0,4)),theme,T(example?"独立演示":"",12,Amber,true,M(9)));
        WindowChrome.SetIsHitTestVisibleInChrome(home,true);
        WindowChrome.SetIsHitTestVisibleInChrome(theme,true);
        var win=H(B("",()=>WindowState=WindowState.Minimized,"Transparent",Sub,32,"\uE921"),B("",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized,"Transparent",Sub,32,"\uE922"),Named(B("",AskToExit,"Transparent",Ink,32,"\uE8BB"),"窗口关闭选项"));
        showOnReturn=B("呼出浮栏",AskForHud,Slate,Mint,30,null,10);
        showOnReturn.ToolTip="点击后切回游戏，无需按快捷键即可打开浮栏";
        state.MaxWidth=114;
        SizeChanged+=(_,e)=>{if(e.WidthChanged)SetWindowLabel();};
        tabLink=Named(B("Tab 没反应？",ShowTabHelp,Slate,Mint,30,null,8),"Tab 没反应？");
        tabLink.Visibility=Visibility.Collapsed;tabLink.Margin=M(7);
        var feedbackLink=Named(B("反馈",FeedbackHome,Slate,Mint,30,null,8),"打开问题反馈中心");
        feedbackLink.ToolTip="填写问题，选择诊断日志和附件";feedbackLink.Margin=M(6,0,0,0);
        var ctl=H(state,tabLink,NoticeButton(),feedbackLink,MarginOf(B("选择窗口",SelectTarget,Lift,Ink,30,"\uE8B0",10),M(10,0,5)),MarginOf(showOnReturn,M(0,0,8)),win);
        showOnReturn.Visibility=example?Visibility.Collapsed:Visibility.Visible;
        WindowChrome.SetIsHitTestVisibleInChrome(ctl,true);
        var top=Boxed(Pair(title,ctl),Skin.Header,0);
        top.Background=ExpeditionSkin.Gradient(Skin.Deep,Skin.Canvas,7);top.Padding=M(12,4,8,4);top.BorderThickness=M(0,0,0,1);top.BorderBrush=C(ExpeditionSkin.Alpha(Alloy,"7A"));
        var bottom=Boxed(Pair(status,statusHolder),Skin.Surface,0);bottom.Padding=M(14,5,14,5);
        page.Margin=M(12,9,12,8);
        var body=Area(V(top,FoodBanner(),tabBanner),page,V(bottom,rail));
        backdrop=body;
        body.Background=FieldBackground();
        trace=new TraceLight(Skin);
        var stack=new Grid();stack.Children.Add(body);stack.Children.Add(trace);Content=stack;
        RegisterPackageDrop(this,true);
        InstallNotices(stack,body);
        PreviewKeyDown+=(_,e)=>{if(ExitKey(e)||NoticeKey(e))return;if(e.Key==System.Windows.Input.Key.OemComma&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;OpenDesk();return;}if(ExpeditionKey(e))return;if(e.Key==System.Windows.Input.Key.Escape&&previewHud){if(!e.IsRepeat)BackFromPreview();e.Handled=true;}else if(e.Key==System.Windows.Input.Key.Escape&&floating){Off();e.Handled=true;}else if(e.Key==System.Windows.Input.Key.F5){_=Capture(true);e.Handled=true;}};
        Loaded+=(_,_)=>{if(!testing&&!example){timer.Start();if(target==null)TryAuto();ReadyFood();_ = StartupRelease();_ = CheckFood(automatic:true);}};
        Closed+=(_,_)=>{closed=true;StopExternal();epoch++;_=BlackFrames.Close();lunchSearch.Clear();timer.Stop();PauseKey();Off();capture?.Dispose();if(Skin.Id is "sarkaz" or "sui"||followGame)_=StoryVision.Close();};
        timer.Tick+=(_,_)=>{Tick();ReadyFood();};
        Nav((landing??(!test&&db.Setting("landing","1")=="1"))?HomeIndex:0);Say(example?"独立演示档案    ·    不会连接游戏或改动实战记录。":run.Map==null?"打开官服 PC 客户端，或拖入一张游戏截图。":"已恢复上次探索。可继续这一局或新建探索。");
    }
    void Say(string s){status.Text=s;status.ToolTip=s;}
    void SetWindowLabel(){
        bool shortLabel=tabLink?.Visibility==Visibility.Visible;
        state.MaxWidth=ActualWidth>=1040?(shortLabel?83:146):(shortLabel?58:114);
        state.Text=target==null?"○   等待游戏窗口":(autoScan?"●   已连接":"●   手动读取")+
            (shortLabel?"":"   "+(target.Title.Length>15?target.Title.Substring(0,14)+"…":target.Title));
        if(example)state.Text="●   演示记录";
        state.ToolTip=example||target==null?null:target.Title;
        state.Foreground=C(target==null?Sub:Mint);
    }
    void Bar(){
        SetWindowLabel();
        statusHolder.Child=null;
        if(shortcutNotice.Parent is System.Windows.Controls.Panel oldNotice)oldNotice.Children.Remove(shortcutNotice);
        statusHolder.Child=H(shortcutNotice,T((followGame?"主题联动   ·   ":"")+(offline?"严格离线":"本地存储"),12,Sub),T(example?"   ·   演示模式":("   ·   "+hotkey+"  游戏内呼出"),12,Mint),T("    v"+VersionLabel,11,Muted));
    }
    void DrawRail()=>DrawFieldBar();
    void Nav(int i){
        if(i!=4)arborHistory=0;
        if(i!=0&&currentPage==0&&gardenTab==6)ClearArborPreview();
        if(i!=0)onDesk=null;
        if(i!=2){deskHeld=null;deskMarket=null;}
        if(previewHud){hudHeld=null;hudMarket=null;}
        if(deskWindow!=null){
            if(i==5){FillDesk();return;}
            deskWindow.Close();
        }
        if(i==VariantIndex&&(!Catalog.Sami||deskVariant==null))i=1;
        if(storyTrial!=null&&(previewHud||!storyTrial.Hud&&i!=0))EndTrial();
        if(previewHud){previewHud=false;mode="";hudMap=null;Say("已返回主窗口。");}
        if(i!=0)deskRecall=null;
        if(!floating)hudRecall=null;
        int previous=currentPage;
        if(i==BentoIndex||previous==BentoIndex)InterruptSettlement();
        currentPage=i;Bar();DrawRail();
        bool home=i==HomeIndex;
        bool settling=i==BentoIndex;
        backdrop.Background=home||settling?Skin.Art(Catalog.Sami&&night?"-night":""):FieldBackground();
        page.Margin=home||settling?M():M(12,9,12,8);
        if(!settling)bentoView=null;
        endingLine=null;
        UIElement section=HasTurn(i)?TurnPanel(turns!):home?ExpeditionHome():settling?(bentoView??=BentoPage()):i==LunchIndex?LunchPage(false):i==EndingIndex?EndingPage(false):i==VariantIndex?VariantPage(deskVariant!,false):Catalog.Sui?GardenPage(i):Catalog.Sarkaz?StoryPage(i):i switch{0=>Catalog.Sami?SamiPage(false):MapPage(),1=>StagesPage(),2=>BagPage(),3=>Notes(),4=>RecordsPage(),_=>Settings()};
        page.Child=i==0?WithEnding(section):section;
        var identity=$"{i}.{(i==0?(Catalog.Sami?iceTab:Catalog.Sarkaz?storyTab:Catalog.Sui?gardenTab:0):0)}";
        if(!testing&&lastSection!=""&&identity!=lastSection){
            int way=previous>i?-1:1;
            trace.Page(way);
            if(!home&&page.Child is FrameworkElement entry)Transit.Reveal(entry,true,157);
        }
        lastSection=identity;
    }
    void Change(Action<Run> update,bool refresh=true)=>CommitEdit(update,refresh);
    void CommitEdit(Action<Run> update,bool refresh=true,int appraised=-1){
        int start=run.Steps.Count;
        var prev=JsonSerializer.Serialize(run);
        var possessions=EndingRoute.Possessions(run);
        try{
            LunchCoach.EditWithParts(run,update,appraised);
            if(run.Lunch?.Attendance!=null)LunchCoach.TrimAttendance(run);
            if(EndingRoute.SyncConfirmed(run,possessions)){
                routeOption=0;ResetEndingHit();Say("信物已确认，路线更新为 "+EndingRoute.Chain(run)+"。可在结局页改线或仅提醒。");
            }
            LunchCoach.DropOldOffer(run);
            db.Save();undo.AddFirst(prev);while(undo.Count>35)undo.RemoveLast();
        }catch{db.Restore(prev);throw;}
        // Some confirmations only append replay geometry, with no live-map
        // redraw. Refresh an open follower too, without moving a pinned view.
        bool following=currentPage==0&&deskRecall is {Follow:true,Joined:true,Trace:false}&&
            run.Steps.Skip(start).Any(s=>s.board!=null||s.glimpse!=null);
        if((refresh||following||OnHome||currentPage==LunchIndex)&&!previewHud)Nav(currentPage);else DrawRail(); RefreshHud();
    }
    void Undo(){
        if(undo.Count==0){Say("本次打开后没有可以撤销的操作。");return;}
        if(run.Done)settlement.WaitForDeparture();else settlement.Reset();
        epoch++;db.Restore(undo.First!.Value);undo.RemoveFirst();ResetEndingHit();
        bentoView=null;bentoInitialScore=run.Score?.ToString()??"";
        preview=null;chosen=-1;live=null;autoPrev="";selectedStage=run.Stage??Catalog.Stages[0];sceneKey="";historyMap=null;ResetSami();ResetStory();ResetGarden();Nav(currentPage);RefreshHud();Say("已撤销，保留原有备忘录。");
    }
    void NewRun(){
        ResetEndingHit();
        if(!Ask("新建探索","当前探索将保留在记录中。新一局从空白背包和地图开始，备忘录继续保留。"))return;
        settlement.WaitForDeparture();hideBento=false;
        epoch++;db.NewRun();undo.Clear();preview=null;live=null;reading=null;chosen=-1;autoPrev="";filter="";noteKey="";selectedStage=Catalog.Stages[0];sceneKey="";floorHint=0;bagTab=0;bagRarity="";bagPending="";recStats=false;recFloor=null;ResetSami();ResetStory();ResetGarden();old=null;historyMap=null;lastMap="";hudMessage="等待新一局画面";query=kind=itemQuery=itemType="";Nav(0);RefreshHud();Say("新探索已开始。");
    }
    bool Ask(string title,string text)=>!testing&&MessageBox.Show(this,text,title,MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)==MessageBoxResult.OK;
    void Import(){
        var dlg=new OpenFileDialog{Title="选择游戏截图",Filter="游戏截图|*.png;*.jpg;*.jpeg;*.bmp;*.webp",Multiselect=false};
        if(dlg.ShowDialog(this)==true)_=OpenImage(dlg.FileName);
    }
    void Link(string uri,string desc=""){
        if(offline){Say("已开启严格离线模式，未访问外部链接。");return;}
        if(!Uri.TryCreate(uri,UriKind.Absolute,out var u)||u.Scheme!="https"||!new[]{"tomimi.dev","www.lubiao.wiki","arkrog.com","prts.wiki","map.ark-nights.com","www.prts.wiki"}.Contains(u.IdnHost)&&!System.Text.RegularExpressions.Regex.IsMatch(uri,@"^https://www\.bilibili\.com/video/BV[A-Za-z0-9]{10}/\?(?:p=[0-9]{1,3}&)?t=[0-9]{1,5}$")){Say("该条目暂时没有可用的资料链接。");return;}
        if((desc.Length>0||db.Setting("confirm","1")=="1")&&!Ask("打开 "+u.IdnHost,(desc.Length>0?desc:"在默认浏览器中打开对应资料。")+"\n\n不会发送截图或笔记。"))return;
        try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch{Say("无法启动默认浏览器。");}
    }
    void Tomimi(Stage s){
        if(Catalog.Sui){Link(s.tomimi,s.Label+"\n打开同名界园资料，分支与难度需另核。不会附带本局数据。");return;}
        if(Catalog.Sarkaz){Link(s.tomimi,s.Label+"\n打开萨卡兹关卡页，不携带本局数据。");return;}
        if(Catalog.Sami){Link(s.tomimi,s.Label+"\n打开萨米关卡页。请在站内核对难度和普通／紧急变体，本次不传本局数据。");return;}
        var relics=run.Bag.Where(x=>x.type!="零件"&&!x.used).Select(x=>x.name).ToArray();
        string url=Share.Build(s.tomimi,run.Difficulty,run.Floor==0?-1:run.Floor,relics,out var missing,run.Gold);
        Link(url,$"{s.Label}\n难度 {(run.Difficulty<0?"未设置":run.Difficulty)}   ·   楼层 {(run.Floor>0?run.Floor:"未设置")}   ·   源石锭 {run.Gold?.ToString()??"未设置"}\n网址会带入上述参数和已支持的物品，可能覆盖网站现有选择。"+(missing.Length>0?"\n\n以下未带入，请手动核对\n"+string.Join("、",missing):""));
    }
    void UseStage(Stage s,bool auto=false){
        selectedStage=s;sceneKey="关卡 · "+s.Label;
        if(run.StageId!=s.id)Change(r=>{r.StageId=s.id;r.Log((auto?"识别":"选择")+"关卡 · "+s.Label);},!auto);
        if(!auto){Say("当前关卡已切换到 "+s.Label);RefreshHud();}
    }
    static Border Card(UIElement child,double pad=16)=>Boxed(child,"#EE131D23",0,pad);
    static DockPanel Split(UIElement main,UIElement right,double width=276){
        var b=new Border{Width=width,Margin=M(14),Child=right};return Pair(main,b);
    }
    Board? preview,live;
    int chosen=-1;
    string filter="";
    Board Displayed=>preview??run.Map??Board.Preview(Catalog.Maps[0]);
    void Preview(Layout layout){preview=Board.Preview(layout);chosen=-1;filter="";Nav(0);}
}
