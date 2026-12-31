using WL=Tide.WindowsList;
namespace Tide;

public sealed partial class Shell
{
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(48)};
    long nextBlackFollowup,nextRosterFollowup,nextSelectionFollowup,nextCashFollowup;
    readonly NarrowTicketPace narrowPace=new();
    long nextProbe,nextCapture; int epoch,floorHint;
    bool autoScan,busy,closed,keyDown,focused,floating,disconnected;
    string autoPrev="",hotkey="Tab",lastMap="",mode="",currentHudMessage="等待画面";
    string hudMessage {
        get=>currentHudMessage;
        set{
            if(value==currentHudMessage)return;
            currentHudMessage=value;
            if(deskStoryMessage?.TryGetTarget(out var desk)==true)desk.Text=value;
            if(gameStoryMessage?.TryGetTarget(out var game)==true)game.Text=value;
        }
    }
    GameCapture? capture;
    string? sizeNotice;
    static readonly string PauseNotice="取图失败 · "+new GameCapture.FrameSizeException(true).Message;
    bool ShowingStoryStart=>Catalog.Sarkaz&&currentPage==0&&storyTab==0&&!previewHud&&run.Map?.Valid()!=true;
    void WindowProblem(string message){
        ClearStorySlide();
        if(Catalog.Sarkaz)storyTrace.InterruptCapture(atlasSweep);
        run.Wallet?.Break();
        ClearLiveMarket();
        sizeNotice=hudMessage=message;
        if(status.Text!=message){
            Say(message);
            if(ShowingStoryStart)Nav(0);
            if(floating)RefreshHud();
        }
    }
    void WindowAvailable(){
        if(sizeNotice is not {} previous)return;
        sizeNotice=null;
        const string next="已重新取得游戏窗口画面。";
        if(status.Text==previous)Say(next);
        if(hudMessage==previous){
            hudMessage=next;
            if(ShowingStoryStart)Nav(0);
            if(floating)RefreshHud();
        }
    }
    void VerifyWindow(WL.Target t){
        if(capture==null||target!=t)throw new InvalidOperationException("游戏窗口已变化，请重新读取。");
        capture.RequireCurrentFrame(t.Handle,t.Pid);
    }
    WL.Target? target;
    internal bool RevealOnConnect;
    Reading? reading;
    Window? panel,projection;
    void TryAuto(){
        nextProbe=Environment.TickCount64+4800;
        if(!disconnected&&target==null&&WL.Auto() is WL.Target t)Bind(t);
    }
    void Bind(WL.Target? t){
        pendingRefresh=null;
        ClearStorySlide();
        bool redrawArbor=DetachArborWindow();
        bool resetWindowNotice=sizeNotice is {} previous&&hudMessage==previous;
        if(resetWindowNotice)hudMessage=t==null?"等待游戏窗口":"等待新窗口画面";
        sizeNotice=null;guideMuteUntil=0;
        bool previewingShop=previewHud&&(hudMarket!=null||hudHeld!=null||CurrentMarket!=null||PendingHeld!=null||shopNotice!=null);
        bool leaveHeld=currentPage==2&&!previewHud&&
            (deskHeld!=null||deskMarket!=null||CurrentMarket!=null||PendingHeld!=null);
        heldStatus=null;
        ClearHeld();
        Track(t==null?Signal.Detached:WL.Official(t)?Signal.AttachedPC:Signal.AttachedWindow);
        emulator=null;confirmedMemo=null;ForgetFormation();nextBlackFollowup=nextCashFollowup=nextMotionRetry=0;
        InterruptSettlement();
        EndVariantBattle();
        if(Catalog.Sarkaz||Catalog.Sui){storyTrace.Reset();_=StoryVision.Close();}
        followGate.Reset();gardenCadence.Reset();ResetIceWindow();ClearIcePins();PauseKey();ArmHud(false);lastHudResult=lastTabRoute=shortcutNotice.Text="";
        epoch++;atlasSweep.Reset();Off();ResetEndingHit();capture?.Reset();target=t;live=null;reading=null;lastFrameIsGame=false;autoPrev=lastMap="";keyDown=false;focused=false;nextCapture=0;
        SetTabAid(default);SyncTabSession();SyncStoryCandidates();
        Bar();if(currentPage==5||deskWindow!=null)Nav(5);else if(leaveHeld)Nav(2);else if(previewingShop)RefreshHud();else if(redrawArbor||resetWindowNotice&&ShowingStoryStart)Nav(0);
        Say(t==null?"已断开游戏窗口。":$"已连接 {t.Title}，切回游戏后按 {hotkey}。");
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
        ClearStorySlide();
        if(busy){Say("正在处理上一帧，请稍后再导入。");return;}
        InterruptSettlement();
        ExpireMarket();
        // Imports cancel the in-flight scan, but are not new evidence
        // about this window. Keep its wait through success and failure.
        var guard=InterruptedRefresh();
        ResetIceWindow();lastImage=null;busy=true;int id=++epoch;
        pendingRefresh=guard==null?null:guard with{Epoch=id};
        Say("正在本机分析截图…");live=null;autoPrev="";
        try{
            var read=await Task.Run(()=>SamiScale.ReadAsync(LocalVision.Load(path),floorHint,true));
            if(id==epoch&&!closed)Apply(read,true,true);
        }catch(Exception ex){Track(Signal.ImportFailed,ex);Say("导入失败，请使用完整 PNG 或 JPG 游戏画面。"+ex.Message);}
        finally{busy=false;nextCapture=Environment.TickCount64+3000;}
    }
    long lastDragSample;
    long nextRecovery;
    readonly DragTail dragTail=new();
    readonly TicketAssist ticketAssist=new();
    int? manualEpoch;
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
    // Only a failed frame read can request an early replacement. A bad OCR
    // result or an exception while recording a map must not trigger it.
    static bool RetryFrame(bool grabbing,Exception error)=>grabbing&&error is InvalidOperationException;
    // Revisit a known, incomplete map after a movement notification. Only
    // adjust the next normal capture. Do not confirm from an old image or
    // consume the next stage, roster or cash follow-up.
    long motionRetryRun,nextMotionRetry;
    void PlanMotionRetry(Reading frame,bool manual,int key,long visit,long now){
        if(!frame.MovementObscured||frame.Prompt!=global::Tide.Reading.MovementWait||frame.Map!=null||
           Catalog.Topic!="blackflow"||manual||!autoScan||!focused||!lastFrameIsGame||
           key!=epoch||visit!=run.Id||run.Done||!ReferenceEquals(reading,frame)||
           (visit==motionRetryRun&&now<nextMotionRetry)||nextCapture<=now+420)return;
        nextCapture=now+420;
        motionRetryRun=visit;nextMotionRetry=now+4500;
    }
    async Task Capture(bool manual,int verifyFloor=0,bool opening=false,bool resultOnly=false){
        if(manual)ClearStorySlide();
        if(ThemeLoading){if(manual)Say("正在切换主题，完成后再读图。");return;}
        if(busy){if(manual)Say("上一帧仍在处理，这次未排队。请稍后按 F5。");return;}
        var t=target;
        if(t==null||!WL.Alive(t)){if(manual){Say(ReadNotice.Select);SelectTarget();}return;}
        if(WL.IsIconic(t.Handle)){Say("游戏已最小化，恢复窗口后再读取。");return;}
        if(opening&&(manual||verifyFloor!=0||!CanConfirm||WL.GetForegroundWindow()!=t.Handle))return;
        bool checkOnly=verifyFloor!=0;
        if(checkOnly&&(manual||!MayCheckMap||WL.GetForegroundWindow()!=t.Handle))return;
        PrepareMapRead(checkOnly,opening,resultOnly);
        if(manual)InterruptSettlement();
        long started=Environment.TickCount64,runId=run.Id;Board? newGarden=null;
        var deadline=new LiveFrameDeadline(started);
        var owner=run;string topic=Catalog.Topic;
        bool expired=false;
        bool confirmBlack=false,confirmIcon=false,confirmRoster=false,confirmArrival=false;
        Reading? movement=null;
        bool interrupted=false,grabbing=false;
        TicketAssist.Scope? burst=null;bool narrow=false;
        int generation=resultGeneration;
        busy=true;int id=epoch;
        var phase=ReadNotice.Phase.Capture;
        if(manual){manualEpoch=id;Say(ReadNotice.Pending);}
        bool Current()=>id==epoch&&!closed&&runId==run.Id&&t==target;
        bool SameInput()=>Current()&&owner==run&&topic==Catalog.Topic;
        void StopManual(bool pixels,bool duplicate=false){
            if(!manual||!Current())return;
            if(ReadNotice.Stopped(true,true,WL.Alive(t),pixels,duplicate) is not {} reason)return;
            hudMessage=reason;Say(reason);
        }
        try{
            if(!manual&&autoScan&&!closed&&!testing&&!example&&!previewHud&&!checkOnly&&!resultOnly&&!opening&&
               (Catalog.Sarkaz||Catalog.Sui))
                StoryVision.PrimeLive(topic);
            grabbing=true;
            var image=await GrabGame(t,()=>phase=ReadNotice.Phase.Layout,manual:manual);
            long observedAt=Environment.TickCount64;
            phase=ReadNotice.Phase.Inspect;
            grabbing=false;
            if(image==null&&Current()){
                if(!checkOnly&&!opening&&!resultOnly){
                    heldVisit.Reset();
                    // A missed normal sample breaks consecutive observations.
                    // Never clear the adopted map, notes or history.
                    RetireTicket();live=null;reading=null;lastFrameIsGame=false;autoPrev="";
                    confirmedMemo=null;priorMeter=null;iceMark?.ResetReading();
                    if(Catalog.Sarkaz)storyTrace.InterruptCapture(atlasSweep);
                    run.Wallet?.Break();ClearLiveMarket();
                }
                lastImage=null;Track(Signal.NoImage);
            }
            if(image==null||!Current()||!WL.Alive(t)||(!manual&&WL.GetForegroundWindow()!=t.Handle)){
                if(Current())ClearStorySlide();
                if(image!=null&&Current()&&Catalog.Sarkaz&&!opening&&!resultOnly&&!checkOnly)
                    storyTrace.InterruptCapture(atlasSweep);
                StopManual(image!=null);
                if(Current())settlement.Reset();return;
            }
            deadline.Check();
            VerifyWindow(t);
            WindowAvailable();
            if(!opening&&!checkOnly&&!resultOnly&&SameInput()&&(Catalog.Sarkaz||Catalog.Sui))
                StoryVision.CapturedLive(topic);
            if(!opening&&!checkOnly&&!manual&&(!run.Done||followGame)&&CanReadResult(t)){
                var hit=await Task.Run(()=>SettlementVision.Detect(image));
                if(id!=epoch||generation!=resultGeneration||runId!=run.Id||!CanReadResult(t)){
                    if(Current())settlement.Reset();return;
                }
                VerifyWindow(t);
                deadline.Check();
                bool banner=ObserveResult(hit,started,runId,t);
                nextResultCheck=Environment.TickCount64+(settlement.Pending?350:680);
                if(banner){ClearStorySlide();RetireTicket();StopGuide();return;}
            }
            // Keep the optional variant with its source frame until the last live check.
            Action? commitVariant=null;
            if(!manual&&!opening&&!checkOnly&&Catalog.Sami&&autoScan&&!run.Done&&runId==run.Id&&!previewHud&&focused){
                var scope=VariantScope();
                if(scope!=null){
                    var outcome=await Task.Run(()=>VariantSight.Read(image,scope));
                    if(id!=epoch||runId!=run.Id||closed||!focused||!WL.Alive(t)||WL.GetForegroundWindow()!=t.Handle)return;
                    VerifyWindow(t);
                    deadline.Check();
                    commitVariant=()=>{
                        if(focused&&autoScan&&!run.Done&&!previewHud){
                            if(VariantScope()==scope)ReceiveVariant(outcome,started);
                        }
                    };
                }
            }
            if(resultOnly){commitVariant?.Invoke();return;}
            if(opening){
                var proof=await deadline.Run(()=>StoryVision.Detect(image,Array.Empty<Box>(),0,false,"",false));
                if(id==epoch&&runId==run.Id&&!closed&&WL.Alive(t)&&WL.GetForegroundWindow()==t.Handle){
                    VerifyWindow(t);deadline.Check();ConfirmOpening(proof);
                }
                return;
            }
            bool trustedLive=!manual&&!checkOnly&&!testing&&!example&&autoScan&&focused&&(followGame||!run.Done)&&GameInput(t);
            bool supplement=followGame&&trustedLive;
            TicketAssist.Scope? voucher=trustedLive&&!run.Done
                ?new(Catalog.Topic,id,runId,t.Handle.ToInt64()):null;
            var catalog=LunchCoach.Theme;
            var point=!checkOnly&&catalog is >=3 and <=6?MouseRegion(t):null;
            var (read,hint,proposed,counters)=await deadline.Run(async()=>{
                var primary=await SamiScale.ReadAsync(image,floorHint,manual);
                deadline.Check();
                if(!primary.DrawerReview)primary=await ticketAssist.Read(primary,image,voucher,started);
                deadline.Check();
                Bento.Kitchen.IconCandidate? icon=null;
                if(point is {} p&&!primary.BlockItemHover&&!primary.PartsAlert&&!primary.MovementObscured&&!primary.MovementPanel&&primary.Held==null&&primary.Shop==null&&primary.Map==null&&primary.Glimpse==null&&primary.Match==null&&!primary.Ambiguous&&primary.Event==""){
                    try{icon=CatalogIcons.Read(catalog).Find(image,p);}
                    catch(Exception ex)when(ex is not OutOfMemoryException){/* Name recognition remains available. */}
                }
                deadline.Check();
                return (primary,supplement&&!primary.DrawerReview&&!primary.SalePending&&primary.Held==null&&primary.Shop==null?await ExpeditionFollow.Probe(image,primary,Skin.Id):null,icon,checkOnly||primary.DrawerReview&&!primary.PartsOpening?null:LiveHeader.Read(primary,image));
            });
            if(id!=epoch||runId!=run.Id||catalog!=LunchCoach.Theme||closed||!WL.Alive(t)||(!manual&&WL.GetForegroundWindow()!=t.Handle)){
                if(Current()&&catalog==LunchCoach.Theme){
                    ClearStorySlide();
                    if(Catalog.Sarkaz&&!checkOnly)storyTrace.InterruptCapture(atlasSweep);
                    StopManual(true);lastImage=null;
                }
                return;
            }
            VerifyWindow(t);
            // The dispatcher can resume much later than the background continuation.
            deadline.Check();
            phase=ReadNotice.Phase.Display;
            if(checkOnly){
                if(MayCheckMap&&runId==run.Id){
                    bool veto=IceChange.Probe.Inspect(iceMonitor,runId,verifyFloor,read.Map,Environment.TickCount64);
                    iceCadence.Inspected(runId,verifyFloor,read.Map,veto);
                }
                return;
            }
            commitVariant?.Invoke();
            if(FollowReading(hint,t,manual)){ClearStorySlide();RetireTicket();lastImage=null;return;}
            if(proposed!=null&&(catalog!=LunchCoach.Theme||runId!=run.Id||MouseRegion(t) is not {} end||!proposed.Position.Near(end)))proposed=null;
            read=MergeIcon(read,proposed,Environment.TickCount64);
            confirmIcon=lastImage!=null&&read.Hovered==null&&!manual&&focused&&autoScan&&!run.Done;
            // Request a second *new* frame for a provisional map or stage.
            // Never turn two results from the same input into confirmation.
            confirmBlack=Catalog.Topic=="blackflow"&&!manual&&autoScan&&focused&&!run.Done&&
                BlackFrames.Provisional(read,autoPrev);
            if(Catalog.Sami&&!AcceptSamiFrame(image,read,counters)){StopManual(true,true);return;}
            int beforeSweep=run.Steps.Count;
            ApplyObserved(read,manual,false,observedAt);
            if(manual&&Current()&&ReadNotice.Completed(read,status.Text) is {} receipt){
                hudMessage=receipt;Say(receipt);
            }
            if(manual)StopGuide();else ObserveSweep(read,beforeSweep);
            if(counters!=null&&!(Catalog.Sui&&gardenHold||Catalog.Sarkaz&&storyHold||storyTrial!=null||storyEditing)){
                if(Catalog.Sami&&read.Map!=null&&samiNativeConflict)counters.Remove("抗干扰指数");
                if(LiveWallet.PushCaptured(run,read,counters,observedAt,Environment.TickCount64))UpdateCounters();
            }else run.Wallet=null;
            confirmArrival=!manual&&focused&&autoScan&&!run.Done&&reading?.RosterCandidates?.Selected!=null;
            confirmRoster=!manual&&focused&&autoScan&&!run.Done&&reading?.RosterCandidates?.Review?.Recheck==true;
            if(voucher is {Topic:"blackflow"}&&Current()&&runId==run.Id&&!run.Done){
                burst=voucher;
                narrow=NarrowTicketPace.Matches(read,LiveCard);
            }
            if(read.MovementObscured)movement=read;
            if(Catalog.Sui)newGarden=read.Map;
            if(!manual&&MayCheckMap&&runId==run.Id){
                long finished=Environment.TickCount64;
                iceProbe.Plan(iceMonitor,runId,read.Map,started,finished);
                iceCadence.Plan(run,id,read.Map,started,finished,QuestionFrame&&reading?.Map==read.Map,iceMonitor.NeedsCheck);
            }
        }catch(LiveFrameDeadline.Expired){
            expired=true;
            if(!SameInput())return;
            // A stale sample breaks continuity. Never adopt an empty replacement,
            // record a capture failure, or reset a different window's state.
            if(opening){gardenSeen=0;return;}
            if(checkOnly){iceProbe.Clear();iceCadence.Drop();return;}
            if(generation==resultGeneration)settlement.Reset();
            if(resultOnly)return;
            heldVisit.Reset();
            ClearStorySlide();lastImage=null;live=null;reading=null;lastFrameIsGame=false;
            autoPrev="";confirmedMemo=null;priorMeter=null;iceMark?.ResetReading();
            followGate.Reset();receipts.Interrupt();formationEvidence.BreakSlots();RetireTicket();
            if(Catalog.Sarkaz)storyTrace.InterruptCapture(atlasSweep);else atlasSweep.Reset();
            run.Wallet?.Break();ClearLiveMarket();StopGuide();ResetItem();
            hudMessage=manual||!autoScan?"本帧识别耗时过长，已丢弃。请按 F5 重新读取。":
                "本帧识别耗时过长，已丢弃。回到游戏后将自动读取新画面。";
            Say(hudMessage);if(floating)RefreshHud();
        }catch(Exception e){
            if(!Current())return;
            formationEvidence.BreakSlots();
            ClearStorySlide();lastImage=null;Track(Signal.CaptureFailed,e);
            bool sizeFault=e is GameCapture.FrameSizeException;
            if(sizeFault)WindowProblem("取图失败 · "+e.Message);
            interrupted=!sizeFault&&RetryFrame(grabbing,e);
            settlement.Reset();
            if(resultOnly){
                nextResultCheck=Environment.TickCount64+2500;
                if(!sizeFault)Say("自动结算读取中断。仍可在首页手动结算。");
                return;
            }
            if(opening){autoPrev="";gardenSeen=0;return;}
            if(checkOnly)return;
            heldVisit.Reset();
            if(!sizeFault){
                run.Wallet?.Break();
                if(Catalog.Sarkaz)storyTrace.InterruptCapture(atlasSweep);
            }
            followGate.Reset();
            RetireTicket();StopGuide();priorMeter=null;iceSweep.Reset();live=null;reading=null;
            ClearLiveMarket();atlasSweep.Reset();iceMark?.ResetReading();ResetItem();autoPrev="";
            if(!sizeFault){
                hudMessage=ReadNotice.Failure(phase,e);
                if(manual||status.Text!=hudMessage){Say(hudMessage);RefreshHud();}
            }
        }finally{
            if(manual){
                if(!expired&&Current()&&status.Text==ReadNotice.Pending)Say("本次读取已结束，未更新当前页面。");
                manualEpoch=null;
            }
            busy=false;
            if(Current()&&reading==null){SyncDockStage();SyncStoryCandidates();}
            if(Current()&&(!expired||SameInput())&&!checkOnly&&!opening&&!resultOnly){
                long now=Environment.TickCount64;
                nextCapture=now+HoverCadence(now,confirmIcon&&id==epoch&&runId==run.Id,
                    Catalog.Sarkaz&&!storyHold&&!manual?storyTrace.Delay:1900);
                // During movement request at most one fresh sample. Leave
                // the regular cadence intact after the drawer stops moving.
                if(!manual&&autoScan&&focused&&Catalog.Sarkaz&&Current()&&heldVisit.Moving(now))
                    nextCapture=Math.Min(nextCapture,Math.Max(now+80,started+250));
                // Request one fresh frame after a dark transition. Never confirm the failed frame.
                if(interrupted&&!manual&&Catalog.Sami&&id==epoch&&runId==run.Id&&
                    !closed&&!run.Done&&focused&&autoScan&&now>=nextRecovery&&WL.GetForegroundWindow()==t.Handle){
                    nextCapture=Math.Min(nextCapture,now+360);nextRecovery=now+3400;
                }
                if(confirmArrival&&id==epoch&&runId==run.Id&&now>=nextSelectionFollowup){
                    nextCapture=Math.Min(nextCapture,now+560);nextSelectionFollowup=now+2600;
                }
                if(confirmRoster&&id==epoch&&runId==run.Id&&now>=nextRosterFollowup){
                    nextCapture=Math.Min(nextCapture,now+460);nextRosterFollowup=now+4400;
                }
                if(!manual&&autoScan&&focused&&id==epoch&&runId==run.Id&&now>=nextCashFollowup&&
                    LiveMarket is {CheckingCash:true,ManualMoney:false}){
                    nextCapture=Math.Min(nextCapture,now+420);nextCashFollowup=now+2400;
                }
                if(confirmBlack&&id==epoch&&runId==run.Id&&now>=nextBlackFollowup){
                    nextCapture=now+420;nextBlackFollowup=now+4500;
                }
                if(!manual&&id==epoch&&runId==run.Id&&Catalog.Sami&&autoScan&&focused&&reading?.Map!=null&&
                   iceSweep.Fast&&(!iceCadence.Pending||iceSweep.Length>1))nextCapture=Math.Min(nextCapture,now+170);
                if(!manual&&id==epoch&&runId==run.Id&&!Catalog.Sami&&autoScan&&focused&&atlasSweep.Fast)
                    nextCapture=Math.Min(nextCapture,now+190);
                nextCapture=narrowPace.Next(focused&&autoScan&&runId==run.Id&&!run.Done?burst:null,
                    narrow,started,now,nextCapture);
                if(movement!=null)PlanMotionRetry(movement,manual,id,runId,now);
                if(Catalog.Sui&&id==epoch&&newGarden!=null)PlanConfirmation(started,now,newGarden,manual);
            }
            if(Current()&&(!expired||SameInput())&&(!focused||!autoScan))capture?.Reset();
        }
    }
    void Apply(Reading read,bool manual,bool fromFile)=>
        ApplyObserved(read,manual,fromFile,Environment.TickCount64);
    void ApplyObserved(Reading read,bool manual,bool fromFile,long observedAt){
        // Leaving an unreadable drawer (or returning to one) changes the
        // snapshot caption even when neither frame has a fresh held sheet.
        bool pendingChanged=Catalog.Sarkaz&&(reading?.DrawerPending??false)!=read.DrawerPending;
        var batch=(reading?.Held!=null||pendingChanged)&&PendingHeld is {Import:false} drawer&&
            (drawer.Sheet.Visit||GuardHeldSnapshots)?drawer.Batch:null;
        try{
            ApplyObservedCore(read,manual,fromFile,observedAt);
            if(batch!=null)LeaveHeldView(batch);
        }
        finally{SyncDockStage();SyncStoryCandidates();}
    }
    void ApplyObservedCore(Reading read,bool manual,bool fromFile,long observedAt){
        if(GuardHeldSnapshots&&fromFile)InvalidateImportedHeld();
        bool poolStart=false;
        if(!run.Done&&LiveWallet.PoolTitle(read)){
            if(!fromFile)poolStart=LiveWallet.EnterPool(run);
            read=read with{Map=null,Glimpse=null,Floor=0,Message=fromFile?"截图 · 黑潭不套用原层地图":LiveWallet.PoolHint};
        }
        // Keep other evidence, including counters, when a partial overlay obscures every horizontal road.
        if(Catalog.Sami&&!manual&&!fromFile&&!example&&SamiFragment.Partial(run.Map,read.Map))
            read=read with{Map=null,Frame=null,Message="横向路线暂不可见 · 保留上次地图，等待下一帧"};
        if(Catalog.Sarkaz||slideBasis!=null)BeginStorySlide(read,manual,fromFile,observedAt);
        atlasSweep.Observe(run,read.Map??read.Glimpse,fromFile||manual||read.DrawerPending||read.SalePending||read.Shop!=null||read.Held!=null||
            Catalog.Sui&&gardenHold||Catalog.Sarkaz&&storyHold);
        if(!read.DrawerReview)ObserveLevel(read,fromFile);
        if(fromFile||manual||read.Map==null||!Catalog.Sami)iceSweep.Reset();
        bool wasMap=reading?.Map!=null;
        var previousCue=MemoOnScreen()?.id;confirmedMemo=null;
        bool exitShop=CurrentMarket!=null||shopNotice!=null;
        // These pages return before CheckFormation. Neither is a second view of a
        // squad, a recruitment list, or evidence for an operator's arrival.
        if(!run.Done&&(read.DrawerPending||read.SalePending||read.Shop!=null||read.Held!=null)){
            if(fromFile)ForgetFormation();
            else{
                receipts.Interrupt();formationEvidence.BreakSlots();
                formationNote=formationShown="";
                ClearSquadCard();
                RetireTicket();
            }
        }
        if(manual||fromFile||run.Done||!Catalog.Sarkaz||read.SalePending||read.Shop!=null||
            !autoScan||!focused||example||target==null||!read.DrawerPending&&read.Held?.Drawer==null)
            heldVisit.Reset();
        else if(read.DrawerPending)heldVisit.Cover(observedAt);
        if(!run.Done&&read.SalePending){
            // Use the existing interruption path to retire the previous
            // quote and reset refresh pairing, without opening a new shelf.
            ReceiveMarket(read,new Stall(Array.Empty<Slot>(),null){SellNotice=read.Message},manual,fromFile,observedAt);
            return;
        }
        if(!run.Done&&read.Shop is {} shop){ReceiveMarket(read,shop,manual,fromFile,observedAt);return;}
        if(exitShop)ClearMarket();
        if(!run.Done&&read.DrawerPending){
            bool leaveShelf=reading?.Held!=null;
            live=null;reading=read;lastFrameIsGame=!fromFile;autoPrev="";lastImage=null;
            hudMessage=read.Message;Say(read.Message);
            if(exitShop)RedrawMarket();
            else if(leaveShelf)UpdateDockStatus();
            return;
        }
        if(!run.Done&&read.Held is {} owned){ReceiveHeld(read,owned,manual,fromFile,observedAt);return;}
        bool exitHeld=reading?.Held!=null;
        read=CheckFormation(read,manual,fromFile);
        ApplyBoard(read,manual,fromFile,observedAt);
        if(poolStart)UpdateCounters();
        // An import is for the desk. It cannot prime the first half of a
        // live two-frame confirmation or put a past stage on the game HUD.
        if(fromFile){confirmedMemo=null;autoPrev="";}
        if(manual)Track(Signal.ManualRead);
        if(read.Ambiguous)Track(Signal.Uncertain);
        else if(MemoOnScreen()!=null&&previousCue!=MemoOnScreen()?.id)Track(Signal.StageRead);
        else if(read.Map!=null&&!wasMap)Track(Signal.MapRead);
        if(exitShop)RedrawMarket();
        if(!exitShop&&(exitHeld||previousCue!=MemoOnScreen()?.id)&&floating&&mode=="")RefreshHud();
        else if(!exitShop&&exitHeld)UpdateDockStatus();
        if(!run.Done&&ReferenceEquals(reading,read)){
            ObserveLunch(read);
            ObserveEnding(read,fromFile);
        }
    }
    long lastBlackBoard;int roadEpoch;
    void ApplyBoard(Reading read,bool manual,bool fromFile,long observedAt){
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
            if(!fromFile&&read.Frame is {} frame&&samiNativeFrame?.TryGetTarget(out var exact)==true&&
                ReferenceEquals(exact,frame)&&samiNativeDigit is int raw&&signalMeter.Get(frame).Value is int small&&raw!=small){
                samiNativeConflict=true;
                changed|=signalMeter.Observe(null,false,false,Environment.TickCount64);
            }
            ApplyIce(read,manual,fromFile);
            if(changed&&currentPage==0&&iceTab==0&&!previewHud&&!manual)Nav(0);
            if(changed&&floating&&(mode==""||mode=="地图")&&!previewHud)RefreshHud();
            return;
        }
        string previousNotice=LiveFieldNotice;
        var former=lastFrameIsGame?reading:null;
        long gap=roadEpoch==epoch?observedAt-lastBlackBoard:0;roadEpoch=epoch;
        lastBlackBoard=!manual&&!fromFile&&read.Map!=null?observedAt:0;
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
                if(mark!=lastMap||manual||run.PoolHold){
                    if(run.Map?.Signature()!=mark){
                        Change(r=>{atlasSweep.Finish(r,b);r.Take(b);},false);
                        if(currentPage==0||manual){preview=null;chosen=-1;if(manual)filter="";}
                        if(manual||currentPage==0)Nav(0);
                    }
                    lastMap=mark;
                }
                if(!fromFile&&target!=null&&Catalog.Topic=="blackflow")
                    LunchCoach.ConfirmWindowPosition(run,b);
                if(!manual)RetainSweep(b);
                sceneKey="第 "+b.floor+" 层";
                if(manual){preview=null;chosen=-1;filter="";Nav(0);}
            }else if(!fromFile&&atlasSweep.CommonRoads(run,former,read,autoPrev,gap) is {} common){
                if(!run.Steps.Any(s=>s.glimpse==common)){
                    Change(r=>r.Steps.Add(new Step(DateTime.Now,AtlasSweep.PendingNames,common.floor,r.StageId){glimpse=common}),false);
                    if(currentPage==0&&deskRecall==null)Nav(0);
                }
                msg=AtlasSweep.PendingNames;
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
        // Keep every original warning and confirmation state; amend only
        // a positive shape label on the exact frame being displayed.
        if(b!=null&&msg==read.Message&&AtlasSweep.MainPending(b))
            msg=msg.Replace("构型已核对","主区连线待核，回到缺口稍停")
                .Replace("已按画面比例核对","主区连线待核，回到缺口稍停");
        hudMessage=msg;Say(msg);if(floating&&mode==""&&(previousNotice!=LiveFieldNotice||prior!=live?.Signature()||prevStage!=ShownStage()?.id))RefreshHud();
    }
    void Tick(){
        ExpireStorySlide(Environment.TickCount64);
        if(busy&&target is {} watch)capture?.ObservePublishedFrame(watch.Handle,watch.Pid);
        // Downloads prepare an isolated tree. Only the open settings dialog owns input.
        RefreshTabAid();
        if(SuspendGameInput){
            StopGuide();
            PauseKey();
            if(!testing&&!example&&tabSession is {} suppressed)suppressed.TakePress();
            return;
        }
        long now=Environment.TickCount64;
        bool meterExpired=Catalog.Sami&&signalMeter.Expire(now);
        if(run.Wallet?.Expire(now)==true||meterExpired)UpdateCounters();
        if(target==null){if(now>nextProbe)TryAuto();return;}
        if(iceMark?.Expire(now)==true&&floating&&mode=="")RefreshHud();
        var t=target;
        if(!WL.Alive(t)){Bind(null);Say("窗口已经关闭，等候游戏重新启动。");return;}
        bool assisted=ReadTab(t,out bool tabPress);
        var active=WL.GetForegroundWindow();
        if(endingToast!=null&&(floating||run.Done||now>=closeEndingAt||active!=t.Handle))HideEndingToast();
        if(floating&&panel!=null&&active==new WindowInteropHelper(panel).Handle&&!WL.IsIconic(t.Handle)){
            InterruptSettlement();
            HideSweep();PauseKey();Place();return;
        }
        bool fg=active==t.Handle&&!WL.IsIconic(t.Handle);
        if(!fg){
            ClearStorySlide();
            StopGuide();dragTail.Reset();
            PauseKey();
            if(focused){
                InterruptSettlement();
                run.Wallet?.Break();PauseMarket();followGate.Reset();bool restore=floating;ResetEndingHit();gameVariant?.BreakSequence();
                priorMeter=null;atlasSweep.Reset();iceSweep.Reset();iceProbe.Clear();iceCadence.Reset();gardenCadence.Reset();heldVisit.Reset();focused=false;keyDown=false;Off();
                // Clicking F5 or the read button can itself move focus. The
                // manual frame is still scoped to this window/epoch. Its
                // finally resets the capture once the request has ended.
                if(!ReadNotice.InFlight(manualEpoch,epoch,busy))capture?.Reset();
                live=null;iceMark?.ResetReading();storyTrace.Reset();autoPrev="";hudMessage="等待重新读取";
                if(restore)ArmHud(true);
            }return;
        }
        if(!focused){
            ResumeMarket();focused=true;nextCapture=now+220;
            if(autoScan&&!closed&&!busy&&!testing&&!example&&!previewHud&&!ThemeLoading&&!run.Done&&
               (Catalog.Sarkaz||Catalog.Sui)&&
               capture?.PausedForSize(t.Handle,t.Pid)!=true)
                StoryVision.PrimeLive(Catalog.Topic);
        }
        if(!assisted)WatchGame(t);
        if(tabPress&&WL.GetForegroundWindow()==t.Handle){
            ArmHud(false);
            ToggleFloating("Tab");
        }else ConsumeHud();
        if(floating){Place();if(WL.GetAsyncKeyState(27)<0){guideMuteUntil=now+5200;Off();}}
        PlaceSweep(now);
        // Remember a press even while OCR is busy. Continue sampling through
        // inertia and the first stationary pair. Never trigger a game action.
        bool dragAllowed=autoScan&&focused&&!run.Done&&!(Catalog.Sui&&gardenHold||Catalog.Sarkaz&&storyHold);
        if(dragTail.Sample(now,run.Id,epoch,dragAllowed,WL.GetAsyncKeyState(1)<0,reading,
            run.Wallet?.Sweeping(now)==true,busy||Catalog.Sami&&iceCadence.Pending,lastDragSample)){
            lastDragSample=now;nextCapture=now-1;
        }
        if(!busy&&capture?.PausedForSize(t.Handle,t.Pid)==true){
            // A lightweight geometry check only. Do not keep reopening WGC.
            if(sizeNotice!=PauseNotice){
                WindowProblem(PauseNotice);
            }
            return;
        }
        // If a route scan was deferred, take one fresh sample as soon as
        // its own worker is ready. Never retry an image from the old window.
        bool ready=!busy&&autoScan&&!testing&&!example&&!previewHud&&!ThemeLoading&&!closed&&!run.Done&&
            (Catalog.Sarkaz&&!storyHold||Catalog.Sui&&!gardenHold)&&StoryVision.TakeLiveRefresh(Catalog.Topic);
        if(!busy&&autoScan&&(now>nextCapture||ready)){nextCapture=now+3900;_=Capture(false);}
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
        StopGuide();
        hudHeld=null;hudMarket=null;
        hudRecall=null;onHud=null;
        HideEndingToast();
        if(storyTrial is {Hud:true})EndTrial();
        CloseStrip();
        dockVisible=false;lastLayer="";floating=false;projection?.Close();projection=null;panel?.Close();panel=null;
        lastImage=null;ResetItem();hudMap=null;mode="";projected=null;detailLayer=null;lastPoint=-1;bounds=default;heldFilter="";
    }
    // Returning to an earlier operation can reuse run.StageId.
    // Wait for the new confirmation before showing the live enemy list.
    Stage? ShownStage()=>previewHud?run.Stage:reading?.Match is Stage st&&st.id==run.StageId&&
        autoPrev==st.id&&confirmedMemo?.id==st.id?st:null;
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
