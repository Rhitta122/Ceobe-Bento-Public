using WL=Tide.WindowsList;
namespace Tide;

public sealed partial class Shell
{
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(48)};
    long nextBlackFollowup,nextRosterFollowup,nextSelectionFollowup;
    long nextProbe,nextCapture; int epoch,floorHint;
    bool autoScan,busy,closed,keyDown,focused,floating,disconnected;
    string autoPrev="",hotkey="Tab",lastMap="",mode="",hudMessage="等待画面";
    GameCapture? capture;
    WL.Target? target;
    internal bool RevealOnConnect;
    Reading? reading;
    Window? panel,projection;
    void TryAuto(){
        nextProbe=Environment.TickCount64+4800;
        if(!disconnected&&target==null&&WL.Auto() is WL.Target t)Bind(t);
    }
    void Bind(WL.Target? t){
        bool leaveHeld=currentPage==2&&!previewHud&&(deskHeld!=null||deskMarket!=null);
        ClearHeld();
        Track(t==null?Signal.Detached:WL.Official(t)?Signal.AttachedPC:Signal.AttachedWindow);
        emulator=null;confirmedMemo=null;ForgetFormation();nextBlackFollowup=0;
        InterruptSettlement();
        EndVariantBattle();
        if(Catalog.Sarkaz||Catalog.Sui){storyTrace.Reset();_=StoryVision.Close();}
        followGate.Reset();gardenCadence.Reset();ResetIceWindow();ClearIcePins();PauseKey();ArmHud(false);lastHudResult=lastTabRoute=shortcutNotice.Text="";
        epoch++;atlasSweep.Reset();Off();ResetEndingHit();capture?.Reset();target=t;live=null;reading=null;lastFrameIsGame=false;autoPrev=lastMap="";keyDown=false;focused=false;nextCapture=0;
        SetTabAid(default);SyncTabSession();
        Bar();if(currentPage==5||deskWindow!=null)Nav(5);else if(leaveHeld)Nav(2);Say(t==null?"已断开游戏窗口。":$"已连接 {t.Title}，切回游戏后按 {hotkey}。");
        if(t!=null&&RevealOnConnect){RevealOnConnect=false;ArmHud(true);Say("切回游戏即显示浮栏，无需按键。");}
    }
    void SelectTarget(){
        if(example){Say("演示模式不连接游戏。请在正式窗口选择客户端。");return;}
        var list=V();var picker=new Window{Owner=deskWindow??this,Background=C(Bg),Width=490,Height=455,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Title="选择窗口",WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily};
        foreach(var w in WL.All().OrderByDescending(t=>t.Title=="明日方舟")){
            var btn=B(w.Title,()=>{picker.Close();disconnected=false;Bind(w);},w.Handle==target?.Handle?Slate:Lift,Ink,38);
            btn.HorizontalContentAlignment=HorizontalAlignment.Left;btn.ToolTip=w.Title;list.Children.Add(MarginOf(btn,M(0,0,0,6)));
        }
        var foot=H(B("断开",()=>{picker.Close();disconnected=true;Bind(null);}),MarginOf(B("重新查找官服",()=>{picker.Close();disconnected=false;Bind(null);TryAuto();if(target==null)Say("未找到官服游戏窗口，可在选择窗口中手动指定。");}),M(8)),MarginOf(B("取消",picker.Close),M(8)));
        picker.Content=Boxed(Area(V(T("只读取选中的游戏窗口",17,Ink,true),WrapText("请确认选择的是明日方舟客户端。切走或最小化时自动暂停。",13,Sub,M(0,7,0,13))),Scroll(list),MarginOf(foot,M(0,12))),Bg,0,19);
        picker.ShowDialog();
    }
    async Task OpenImage(string path){
        if(busy){Say("正在处理上一帧，请稍后再导入。");return;}
        InterruptSettlement();
        ExpireMarket();
        ResetIceWindow();lastImage=null;busy=true;int id=++epoch;Say("正在本机分析截图…");live=null;autoPrev="";
        try{
            var read=await Task.Run(()=>SamiScale.ReadAsync(LocalVision.Load(path),floorHint,true));
            if(id==epoch&&!closed)Apply(read,true,true);
        }catch(Exception ex){Track(Signal.ImportFailed,ex);Say("导入失败，请使用完整 PNG 或 JPG 游戏画面。"+ex.Message);}
        finally{busy=false;nextCapture=Environment.TickCount64+3000;}
    }
    long lastDragSample;
    bool MayCheckMap=>Catalog.Sami&&learnMaps&&autoScan&&focused&&!example&&!closed&&!run.Done;
    // The faster combat cadence is for offline evaluation only. Two independent
    // ordinary captures are required for a location hint in the running app.
    void PrepareMapRead(bool checkOnly,bool opening,bool resultOnly){
        // A negative banner poll is unrelated to either map confirmation.
        if(resultOnly)return;
        if(!opening)gardenCadence.Drop();
        if(!checkOnly)iceCadence.Drop();
        iceProbe.Clear();
    }
    async Task Capture(bool manual,int verifyFloor=0,bool opening=false,bool resultOnly=false){
        if(ThemeLoading){if(manual)Say("正在切换主题，完成后再读图。");return;}
        if(busy){if(manual)Say("正在读取，请稍候。");return;}
        var t=target;
        if(t==null||!WL.Alive(t)){if(manual)SelectTarget();return;}
        if(WL.IsIconic(t.Handle)){Say("游戏已最小化，恢复窗口后再读取。");return;}
        if(opening&&(manual||verifyFloor!=0||!CanConfirm||WL.GetForegroundWindow()!=t.Handle))return;
        bool checkOnly=verifyFloor!=0;
        if(checkOnly&&(manual||!MayCheckMap||WL.GetForegroundWindow()!=t.Handle))return;
        PrepareMapRead(checkOnly,opening,resultOnly);
        if(manual)InterruptSettlement();
        long started=Environment.TickCount64,runId=run.Id;Board? newGarden=null;
        bool confirmBlack=false,confirmIcon=false,confirmRoster=false,confirmArrival=false;
        int generation=resultGeneration;
        busy=true;int id=epoch;
        if(manual)Say("正在读取游戏窗口…");
        try{
            var image=await GrabGame(t);
            if(image==null&&id==epoch&&!closed){lastImage=null;ClearLiveMarket();Track(Signal.NoImage);}
            if(image==null||id!=epoch||closed||!WL.Alive(t)||(!manual&&WL.GetForegroundWindow()!=t.Handle)){
                settlement.Reset();return;
            }
            if(!opening&&!checkOnly&&!manual&&(!run.Done||followGame)&&CanReadResult(t)){
                var hit=await Task.Run(()=>SettlementVision.Detect(image));
                if(id!=epoch||generation!=resultGeneration||runId!=run.Id||!CanReadResult(t)){
                    settlement.Reset();return;
                }
                bool banner=ObserveResult(hit,started,runId,t);
                nextResultCheck=Environment.TickCount64+(settlement.Pending?350:680);
                if(banner)return;
            }
            if(!opening&&!checkOnly&&Catalog.Sami&&autoScan&&!run.Done&&runId==run.Id&&!previewHud&&focused){
                var scope=VariantScope();
                if(scope!=null){
                    var outcome=await Task.Run(()=>VariantSight.Read(image,scope));
                    if(id!=epoch||runId!=run.Id||closed||!focused||!WL.Alive(t)||WL.GetForegroundWindow()!=t.Handle)return;
                    if(VariantScope()==scope)ReceiveVariant(outcome,started);
                }
            }
            if(resultOnly)return;
            if(opening){
                var proof=await Task.Run(()=>StoryVision.Detect(image,Array.Empty<Box>(),0,false,"",false));
                if(id==epoch&&runId==run.Id&&!closed&&WL.Alive(t)&&WL.GetForegroundWindow()==t.Handle)ConfirmOpening(proof);
                return;
            }
            bool supplement=followGame&&!manual&&!checkOnly&&!testing&&!example&&autoScan&&focused&&GameInput(t);
            var catalog=LunchCoach.Theme;
            var point=!checkOnly&&catalog is >=3 and <=6?MouseRegion(t):null;
            var (read,hint,proposed)=await Task.Run(async()=>{
                var primary=await SamiScale.ReadAsync(image,floorHint,manual);
                Bento.Kitchen.IconCandidate? icon=null;
                if(point is {} p&&primary.Held==null&&primary.Shop==null&&primary.Map==null&&primary.Glimpse==null&&primary.Match==null&&!primary.Ambiguous&&primary.Event==""){
                    try{icon=CatalogIcons.Read(catalog).Find(image,p);}
                    catch(Exception ex)when(ex is not OutOfMemoryException){/* Name recognition remains available. */}
                }
                return (primary,supplement&&primary.Held==null&&primary.Shop==null?await ExpeditionFollow.Probe(image,primary,Skin.Id):null,icon);
            });
            if(id!=epoch||runId!=run.Id||catalog!=LunchCoach.Theme||closed||!WL.Alive(t)||(!manual&&WL.GetForegroundWindow()!=t.Handle)){
                lastImage=null;return;
            }
            if(checkOnly){
                if(MayCheckMap&&runId==run.Id){
                    bool veto=IceChange.Probe.Inspect(iceMonitor,runId,verifyFloor,read.Map,Environment.TickCount64);
                    iceCadence.Inspected(runId,verifyFloor,read.Map,veto);
                }
                return;
            }
            if(FollowReading(hint,t,manual)){lastImage=null;return;}
            if(proposed!=null&&(catalog!=LunchCoach.Theme||runId!=run.Id||MouseRegion(t) is not {} end||!proposed.Position.Near(end)))proposed=null;
            read=MergeIcon(read,proposed,Environment.TickCount64);
            confirmIcon=lastImage!=null&&read.Hovered==null&&!manual&&focused&&autoScan&&!run.Done;
            // Request a second *new* frame for a provisional map or stage.
            // Never turn two results from the same input into confirmation.
            confirmBlack=Catalog.Topic=="blackflow"&&!manual&&autoScan&&focused&&!run.Done&&
                BlackFrames.Provisional(read,autoPrev);
            Apply(read,manual,false);
            confirmArrival=!manual&&focused&&autoScan&&!run.Done&&reading?.RosterCandidates?.Selected!=null;
            confirmRoster=!manual&&focused&&autoScan&&!run.Done&&reading?.RosterCandidates?.Review?.Recheck==true;
            if(Catalog.Sui)newGarden=read.Map;
            if(!manual&&MayCheckMap&&runId==run.Id){
                long finished=Environment.TickCount64;
                iceProbe.Plan(iceMonitor,runId,read.Map,started,finished);
                iceCadence.Plan(run,id,read.Map,started,finished,QuestionFrame&&reading?.Map==read.Map,iceMonitor.NeedsCheck);
            }
        }catch(Exception e){
            if(id==epoch&&!closed){lastImage=null;Track(Signal.CaptureFailed,e);}
            settlement.Reset();
            if(resultOnly){
                nextResultCheck=Environment.TickCount64+2500;
                if(id==epoch&&!closed)Say("自动结算读取中断。仍可在首页手动结算。");
                return;
            }
            if(opening){autoPrev="";gardenSeen=0;return;}
            if(!checkOnly)followGate.Reset();
            if(!checkOnly&&id==epoch&&!closed){priorMeter=null;iceSweep.Reset();live=null;reading=null;ClearLiveMarket();atlasSweep.Reset();iceMark?.ResetReading();ResetItem();autoPrev="";hudMessage="读取失败 · "+e.Message;Say(hudMessage);RefreshHud();}
        }finally{
            busy=false;
            if(!checkOnly&&!opening&&!resultOnly){
                long now=Environment.TickCount64;
                nextCapture=now+HoverCadence(now,confirmIcon&&id==epoch&&runId==run.Id,
                    Catalog.Sarkaz&&!storyHold&&!manual?storyTrace.Delay:1900);
                if(confirmArrival&&id==epoch&&runId==run.Id&&now>=nextSelectionFollowup){
                    nextCapture=Math.Min(nextCapture,now+560);nextSelectionFollowup=now+2600;
                }
                if(confirmRoster&&id==epoch&&runId==run.Id&&now>=nextRosterFollowup){
                    nextCapture=Math.Min(nextCapture,now+460);nextRosterFollowup=now+4400;
                }
                if(confirmBlack&&id==epoch&&runId==run.Id&&now>=nextBlackFollowup){
                    nextCapture=now+420;nextBlackFollowup=now+4500;
                }
                if(!manual&&id==epoch&&runId==run.Id&&Catalog.Sami&&autoScan&&focused&&reading?.Map!=null&&
                   iceSweep.Fast&&(!iceCadence.Pending||iceSweep.Length>1))nextCapture=Math.Min(nextCapture,now+170);
                if(!manual&&id==epoch&&runId==run.Id&&!Catalog.Sami&&autoScan&&focused&&atlasSweep.Fast)
                    nextCapture=Math.Min(nextCapture,now+190);
                if(Catalog.Sui&&id==epoch&&newGarden!=null)PlanConfirmation(started,now,newGarden,manual);
            }
            if(!focused||!autoScan)capture?.Reset();
        }
    }
    void Apply(Reading read,bool manual,bool fromFile){
        atlasSweep.Observe(run,read.Map??read.Glimpse,fromFile||manual||read.Shop!=null||read.Held!=null||
            Catalog.Sui&&gardenHold||Catalog.Sarkaz&&storyHold);
        ObserveLevel(read,fromFile);
        if(fromFile||manual||read.Map==null||!Catalog.Sami)iceSweep.Reset();
        bool wasMap=reading?.Map!=null;
        var previousCue=MemoOnScreen()?.id;confirmedMemo=null;
        bool exitShop=CurrentMarket!=null;
        if(!run.Done&&read.Shop is {} shop){ReceiveMarket(read,shop,manual,fromFile);return;}
        if(exitShop)ClearMarket();
        if(!run.Done&&read.Held is {} owned){ReceiveHeld(read,owned,manual,fromFile);return;}
        bool exitHeld=reading?.Held!=null;
        read=CheckFormation(read,manual,fromFile);
        ApplyBoard(read,manual,fromFile);
        // An import is for the desk. It cannot prime the first half of a
        // live two-frame confirmation or put a past stage on the game HUD.
        if(fromFile){confirmedMemo=null;autoPrev="";}
        if(manual)Track(Signal.ManualRead);
        if(read.Ambiguous)Track(Signal.Uncertain);
        else if(MemoOnScreen()!=null&&previousCue!=MemoOnScreen()?.id)Track(Signal.StageRead);
        else if(read.Map!=null&&!wasMap)Track(Signal.MapRead);
        if(exitShop)RedrawMarket();
        if(!exitShop&&(exitHeld||previousCue!=MemoOnScreen()?.id)&&floating&&mode=="")RefreshHud();
        if(!run.Done&&ReferenceEquals(reading,read)){
            ObserveLunch(read);
            ObserveEnding(read,fromFile);
        }
    }
    void ApplyBoard(Reading read,bool manual,bool fromFile){
        // A late capture from the next expedition must not enter a confirmed result.
        if(run.Done&&run.Cleared.HasValue){
            if(manual)Say("本局已有探索结果。请先新建一局再读取地图。");
            return;
        }
        if(Catalog.Sui){ApplyGarden(read,manual,fromFile);return;}
        if(Catalog.Sarkaz){ApplyStory(read,manual,fromFile);return;}
        if(Catalog.Sami){
            bool same=!fromFile&&read.Map!=null&&read.Map.Signature()==autoPrev&&SamiMemory.SameView(reading?.Map,read.Map);
            bool changed=signalMeter.Observe(read.Map==null?null:read.Frame,same,!fromFile,Environment.TickCount64);
            ApplyIce(read,manual,fromFile);
            if(changed&&currentPage==0&&iceTab==0&&!previewHud&&!manual)Nav(0);
            if(changed&&floating&&mode=="地图"&&!previewHud)RefreshHud();
            return;
        }
        var prior=live?.Signature();var prevStage=ShownStage()?.id;lastFrameIsGame=!fromFile;reading=read;string msg=read.Message;Board? b=read.Map;live=null;
        // Keep the independent stage confirmation path active while remembering a fragment.
        if(b==null&&!manual&&!fromFile&&!run.Done&&read.Glimpse is {} section){
            if(atlasSweep.ConfirmPartial(run,section) is {} part){
                Change(r=>r.Steps.Add(new Step(DateTime.Now,"局部地图 · 仅供回看",part.floor,r.StageId){glimpse=part}),false);
                if(currentPage==0&&deskRecall==null)Nav(0);
            }
        }
        if(b!=null){
            b.source=fromFile?"截图导入":"窗口识别";
            string mark=b.Signature();
            if(manual||mark==autoPrev){
                if(!fromFile&&target!=null)live=b;
                if(mark!=lastMap||manual){
                    if(run.Map?.Signature()!=mark){
                        Change(r=>{atlasSweep.Finish(r,b);r.Take(b);},false);
                        if(currentPage==0||manual){preview=null;chosen=-1;if(manual)filter="";}
                        if(manual||currentPage==0)Nav(0);
                    }
                    lastMap=mark;
                }
                if(!manual)RetainSweep(b);
                sceneKey="第 "+b.floor+" 层";
                if(manual){preview=null;chosen=-1;filter="";Nav(0);}
            }else msg="地图已定位，等待下一帧复核";
            autoPrev=fromFile?"":mark;
        }else if(read.Match is Stage st){
            if(manual||autoPrev==st.id){
                AcceptStageNote(st,read);
                if(run.StageId!=st.id){UseStage(st,true);if(currentPage==0)Nav(0);}
                if(manual){query=st.name;kind="";selectedStage=st;Nav(1);}
            }else msg="关名待复核 · "+st.Label;
            autoPrev=fromFile?"":st.id;
        }else{
            autoPrev="";
            if(manual&&read.Ambiguous){
                var matched=Catalog.Stages.FirstOrDefault(x=>read.Words.Any(w=>w.text.Contains(x.name)));
                if(matched!=null){query=matched.name;kind="";selectedStage=matched;Nav(1);}
            }else if(manual&&PreviewFamily(read)){msg="核对藏品品级 · 未记入背包";}
            else if(manual&&read.Goods.Length>0){itemType="";itemQuery="";Nav(2);}
        }
        hudMessage=msg;Say(msg);if(floating&&mode==""&&(prior!=live?.Signature()||prevStage!=ShownStage()?.id))RefreshHud();
    }
    void Tick(){
        // Downloads prepare an isolated tree. Only the open settings dialog owns input.
        RefreshTabAid();
        if(SuspendGameInput){
            PauseKey();
            if(!testing&&!example&&tabSession is {} suppressed)suppressed.TakePress();
            return;
        }
        long now=Environment.TickCount64;
        if(target==null){if(now>nextProbe)TryAuto();return;}
        if(iceMark?.Expire(now)==true&&floating&&mode=="")RefreshHud();
        var t=target;
        if(!WL.Alive(t)){Bind(null);Say("窗口已经关闭，等候游戏重新启动。");return;}
        bool assisted=ReadTab(t,out bool tabPress);
        var active=WL.GetForegroundWindow();
        if(endingToast!=null&&(floating||run.Done||now>=closeEndingAt||active!=t.Handle))HideEndingToast();
        if(floating&&panel!=null&&active==new WindowInteropHelper(panel).Handle&&!WL.IsIconic(t.Handle)){
            InterruptSettlement();
            PauseKey();Place();return;
        }
        bool fg=active==t.Handle&&!WL.IsIconic(t.Handle);
        if(!fg){
            PauseKey();
            if(focused){
                InterruptSettlement();
                PauseMarket();followGate.Reset();bool restore=floating;ResetEndingHit();gameVariant?.BreakSequence();
                priorMeter=null;atlasSweep.Reset();iceSweep.Reset();iceProbe.Clear();iceCadence.Reset();gardenCadence.Reset();focused=false;keyDown=false;Off();capture?.Reset();live=null;iceMark?.ResetReading();storyTrace.Reset();autoPrev="";hudMessage="等待重新读取";
                if(restore)ArmHud(true);
            }return;
        }
        if(!focused){ResumeMarket();focused=true;nextCapture=now+220;}
        if(!assisted)WatchGame(t);
        if(tabPress&&WL.GetForegroundWindow()==t.Handle){
            ArmHud(false);
            ToggleFloating("Tab");
        }else ConsumeHud();
        if(floating){Place();if(WL.GetAsyncKeyState(27)<0)Off();}
        if(!busy&&autoScan&&!run.Done&&(reading?.Map!=null||reading?.Glimpse!=null)&&
           !(Catalog.Sui&&gardenHold||Catalog.Sarkaz&&storyHold)&&
           WL.GetAsyncKeyState(1)<0&&now>=lastDragSample+180){lastDragSample=now;nextCapture=now-1;}
        if(!busy&&autoScan&&now>nextCapture){nextCapture=now+3900;_=Capture(false);}
        else if(!busy&&CanConfirm&&gardenCadence.Take(now))_=Capture(false,opening:true);
        else if(!busy&&MayCheckMap&&iceProbe.Take(run.Id,now) is int f&&f>0)_=Capture(false,f);
        else if(!busy&&iceCadence.Pending&&QuestionFrame&&iceCadence.Take(run,epoch,reading?.Map,now,nextCapture) is {} extra)
            _=ConfirmQuestion(extra);
        else if(!busy&&!run.Done&&now>=nextResultCheck&&nextCapture-now>120&&
            (!iceCadence.Pending||!QuestionFrame)&&CanReadResult(t)){
            // A light banner check in the gap between ordinary map reads.
            // Keep the regular deadline intact and skip OCR on this frame.
            nextResultCheck=now+680;_=Capture(false,resultOnly:true);
        }
    }
    void HotkeyEdge(bool down,bool modifier){
        if(down&&!keyDown&&!modifier)ToggleFloating(hotkey);
        keyDown=down;
    }
    [StructLayout(LayoutKind.Sequential)]struct MonitorInfo{public int cb;public WL.R monitor,work;public uint flags;}
    [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
    [DllImport("user32.dll")]static extern bool GetMonitorInfoW(IntPtr monitor,ref MonitorInfo info);
    [DllImport("user32.dll")]static extern bool GetCursorPos(out WL.Pt pt);
    Board? hudMap;
    bool previewHud;
    double topSpace;
    BoardView? projected;
    Canvas? detailLayer;
    int lastPoint=-1;
    long hideAfter;
    string heldFilter="";
    (int x,int y,int w,int h,int add) bounds;
    Window Floating(bool through){
        var w=new Window{ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.Manual,Topmost=true,Width=1,Height=1,Left=-3000,Top=-3000,FontFamily=FontFamily,UseLayoutRounding=true};
        w.SourceInitialized+=(_,_)=>{
            var hwnd=new WindowInteropHelper(w).Handle; long style=WL.GetStyle(hwnd,-20).ToInt64();
            WL.SetStyle(hwnd,-20,new IntPtr(style|0x08000000L|0x80L|(through?0x20L:0)));
        };
        w.PreviewKeyDown+=(_,e)=>{
            if(e.Key==System.Windows.Input.Key.Escape||e.Key==System.Windows.Input.Key.Tab&&hotkey=="Tab"&&Keyboard.Modifiers==ModifierKeys.None){
                e.Handled=true;if(e.IsRepeat)return;keyDown=true;Off();
            }
        };
        if(testing)w.Opacity=0;w.Show();return w;
    }
    void Off(){
        hudHeld=null;hudMarket=null;
        hudRecall=null;onHud=null;
        HideEndingToast();
        if(storyTrial is {Hud:true})EndTrial();
        CloseStrip();
        dockVisible=false;lastLayer="";floating=false;projection?.Close();projection=null;panel?.Close();panel=null;
        lastImage=null;ResetItem();hudMap=null;mode="";projected=null;detailLayer=null;lastPoint=-1;bounds=default;heldFilter="";
    }
    Stage? ShownStage()=>previewHud?run.Stage:reading?.Match is Stage st&&st.id==run.StageId&&autoPrev==st.id?st:null;
    double Extra=>(NoteCue&&MemoOnScreen()!=null)||ShownStage()?.enemies.Length>0?112:53;
    void Place(){
        if(target==null||panel==null)return;
        var hwnd=target.Handle;var pt=new WL.Pt();
        if(!WL.GetClientRect(hwnd,out var r)||!WL.ClientToScreen(hwnd,ref pt)||r.r<320||r.b<180){Off();return;}
        if(emulator is {} trim){
            try{var view=trim.Rect(r.r,r.b);pt.x+=view.X;pt.y+=view.Y;r.r=view.Width;r.b=view.Height;}
            catch(InvalidDataException){Off();return;}
        }
        int dockHeight=(int)Math.Ceiling(Extra*r.b/900.0);
        var m=new MonitorInfo{cb=Marshal.SizeOf<MonitorInfo>()};
        int more=0;
        if(GetMonitorInfoW(MonitorFromWindow(hwnd,2),ref m)&&WL.GetWindowRect(hwnd,out var frame)){
            int edge=Math.Min(frame.y,pt.y);
            if(edge-dockHeight>=m.work.y)more=pt.y-edge+dockHeight;
        }
        double space=more*900d/r.b;
        if(topSpace!=space||panel.Content==null){
            topSpace=space;panel.Content=new Viewbox{Stretch=Stretch.Fill,Child=Hud()};
        }
        var next=(pt.x,pt.y,r.r,r.b,more);
        var pw=new WindowInteropHelper(panel).Handle;
        bool Aligned(IntPtr surface,int above)=>WL.IsWindowVisible(surface)&&WL.GetWindowRect(surface,out var rect)
            &&rect.x==pt.x&&rect.y==pt.y-above&&rect.r-rect.x==r.r&&rect.b==pt.y+r.b;
        if(bounds!=next||!Aligned(pw,more)||projection!=null&&!Aligned(new WindowInteropHelper(projection).Handle,0)){
            if(projection!=null)WL.SetWindowPos(new WindowInteropHelper(projection).Handle,new IntPtr(-1),pt.x,pt.y,r.r,r.b,0x50);
            if(!WL.SetWindowPos(pw,new IntPtr(-1),pt.x,pt.y-more,r.r,r.b+more,0x50)||!Aligned(pw,more)){
                bounds=default;Say("浮栏无法定位，请尝试窗口化或无边框模式。");return;
            }
            bounds=next;
        }
        PositionStrip(pt.x,pt.y,r.r,r.b);
        if(mode==""&&detailLayer!=null&&GetCursorPos(out var mouse)){
            if(detailLayer.IsMouseOver){hideAfter=Environment.TickCount64+250;return;}
            double x=(mouse.x-pt.x)*1600d/r.r,y=(mouse.y-pt.y)*900d/r.b;
            if(Catalog.Sui&&live!=null){HoverGarden(live,x,y,detailLayer);return;}
            if(Catalog.Sarkaz&&live!=null){HoverStory(live,x,y,detailLayer);return;}
            if(Catalog.Sami&&live!=null){HoverIce(live,x,y,detailLayer);return;}
            if(live==null){TrackItem(lastFrameIsGame?reading:null,x,y,Environment.TickCount64,detailLayer);return;}
            var index=live.nodes.FindIndex(n=>Math.Pow(x-1600*n.x,2)+Math.Pow(y-900*n.y,2)<32*32);
            if(index>=0&&index!=lastPoint){
                lastPoint=index;ShowTile(detailLayer,live,index);
            }else if(index<0&&Environment.TickCount64>hideAfter){lastPoint=-1;detailLayer.Children.Clear();}
            if(index>=0)hideAfter=Environment.TickCount64+250;
        }
    }
    void ShowTile(Canvas over,Board map,int idx){
        over.Children.Clear();var n=map.nodes[idx];var card=ClueCard(map,idx,()=>over.Children.Clear(),760);
        FloatAt(over,card,new Point(1600*n.x,900*n.y),1600,855);
    }
    void RefreshHud(){
        if(mode!="藏品"){hudHeld=null;hudMarket=null;}
        if(mode!="地图")hudRecall=null;
        if(storyTrial is {Hud:true}&&mode!="地图")EndTrial();
        if(previewHud&&!floating){page.Child=DemoHud();return;}
        if(!floating||closed||target==null)return;
        if(!Catalog.Sui&&!Catalog.Sami&&!Catalog.Sarkaz&&live!=null&&mode==""){
            projection??=Floating(true);projection.Content=projected=new BoardView(live){Project=true,Filter=heldFilter==""?filter:heldFilter};
        }else{projection?.Close();projection=null;projected=null;}
        panel??=Floating(false);
        var handle=new WindowInteropHelper(panel).Handle;
        long style=WL.GetStyle(handle,-20).ToInt64();
        long flag=0x08000000L;
        // These views accept text on a deliberate click. Opening the HUD
        // itself still uses ShowActivated=false and SWP_NOACTIVATE.
        bool canType=Catalog.Sui&&(mode=="地图"||mode=="藏品")||mode=="备忘录"||Catalog.Sami&&mode=="推演"||Catalog.Sarkaz&&(mode=="地图"||mode=="藏品")||Catalog.Sami&&mode=="地图"&&iceTab==6&&coachView is 1 or 2;
        WL.SetStyle(handle,-20,new IntPtr(canType?style&~flag:style|flag));
        ResetItem();detailLayer=null;lastPoint=-1;bounds=default;panel.Content=null;Place();
    }
    void OpenPage(int idx){
        Off();if(idx==3)noteKey=Scene();Nav(idx);
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        if(!testing){Show();Activate();}
    }
}
