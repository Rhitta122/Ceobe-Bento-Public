using System.Windows.Controls.Primitives;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    // This is a preview, scoped to a single run. The live image may change during review.
    sealed record HeldPage(Run Owner,HeldSheet Sheet,DateTime Seen,bool Import){
        internal readonly string Topic=Catalog.Topic;
        internal readonly object Batch=new();
        // Assigned only on the open review's copy. Never retain a view on lastHeld.
        internal Action? RefreshDraft;
        internal object? CurrentView;
        internal bool FileReplaced;
        internal WeakReference<TextBlock>? DesktopLabel,GameLabel;
        internal string[] Devices=Array.Empty<string>();
        internal HashSet<string> Skip=new();
        internal HashSet<string> CheckUse=new(StringComparer.Ordinal);
        internal HashSet<string> StatusChecks=new(StringComparer.Ordinal);
        internal Dictionary<string,int> UsedAtOpen=new(StringComparer.Ordinal);
        // A later edit from the other surface cannot select a formerly owned item.
        internal HashSet<string> RecordedAtOpen=new(StringComparer.Ordinal);
    }
    sealed record HeldStatus(Run Owner,string Topic){
        internal readonly HashSet<string> Window=new(StringComparer.Ordinal);
        internal readonly HashSet<string> File=new(StringComparer.Ordinal);
    }
    // Window snapshots need a separate acknowledgement once the drawer closes.
    // Imported sheets have their own lifetime. A live image cannot replace them.
    static bool GuardHeldSnapshots=>Catalog.Sarkaz||Catalog.Topic=="blackflow";
    HeldPage? lastHeld,deskHeld,hudHeld;
    HeldStatus? heldStatus;
    bool InThisRun(HeldPage? state)=>state!=null&&state.Topic==Catalog.Topic&&!run.Done&&ReferenceEquals(state.Owner,run);
    HeldPage? PendingHeld=>InThisRun(lastHeld)?lastHeld:null;
    readonly SarkazDrawerVisit heldVisit=new();
    // On leaving a live drawer, update just the existing labels and
    // confirmation controls. Preserve the open draft and scroll position.
    void LeaveHeldView(object batch){
        if(reading?.Held!=null||PendingHeld is not {} seen||!ReferenceEquals(seen.Batch,batch))return;
        string label="上次快照 "+seen.Sheet.Items.Length;
        if(seen.DesktopLabel?.TryGetTarget(out var a)==true)a.Text=label;
        if(seen.GameLabel?.TryGetTarget(out var b)==true)b.Text=label;
        deskHeld?.RefreshDraft?.Invoke();
        hudHeld?.RefreshDraft?.Invoke();
    }
    // An imported snapshot stays independent of live readings. A later
    // explicit import, including an unclear one, supersedes its controls.
    void InvalidateImportedHeld(){
        if(lastHeld is {Import:true})lastHeld=null;
        static void Disable(HeldPage? page){
            if(page is not {Import:true})return;
            page.FileReplaced=true;
            page.RefreshDraft?.Invoke();
        }
        Disable(deskHeld);Disable(hudHeld);
    }
    void ClearHeld(){heldVisit.Reset();lastHeld=deskHeld=hudHeld=null;ClearMarket();}
    HashSet<string> HeldStatusChecks(bool fromFile){
        if(heldStatus is not {} seen||!ReferenceEquals(seen.Owner,run)||seen.Topic!=Catalog.Topic)
            heldStatus=new HeldStatus(run,Catalog.Topic);
        return fromFile?heldStatus.File:heldStatus.Window;
    }
    // Keep legacy entries (including pre-ID, unquoted names) consistent with
    // RecordRelic. A batch may add a new acquisition, never alter an old one.
    static bool InBag(Run r,Item i)=>r.Bag.Any(g=>!g.used&&(
        g.type==i.type&&(g.id==i.id||g.name==i.name)||
        (g.id==i.id||string.IsNullOrWhiteSpace(g.id))&&RelicBridge.Match(g)?.Id==i.id));
    // Some effects stay visible on the inventory page after they have fired.
    // A title is not proof that the next voucher can still use it.
    internal static bool UseNeedsCheck(Run r,Item i)=>
        i.id is "rogue_3_relic_legacy_162" or "rogue_4_relic_explore_1" or "rogue_5_relic_legacy_86"
            or "rogue_6_relic_legacy_94" or "rogue_6_relic_artifact_5"||
        RelicBridge.Match(i.id,i.name)?.Grant is >=9 and <=14||
        r.Bag.Any(g=>UsedHeld(g,i));
    static bool UsedHeld(Goods g,Item i)=>g.used&&(g.id==i.id||g.type==i.type&&
        (g.name==i.name||string.IsNullOrWhiteSpace(g.id)&&RelicBridge.Match(g.id,g.name)?.Id==i.id));
    static int MissingHeld(HeldPage state)=>state.Sheet.Items.Count(i=>!InBag(state.Owner,i));
    string HeldCaption(HeldPage state){
        int missing=MissingHeld(state);
        if(state.Sheet.Visit)
            return state.Sheet.Parts>1?$"已见 {state.Sheet.Items.Length} 件 · 回拖补读  ›":
                state.Sheet.Earlier.Length==0?$"读到 {state.Sheet.Items.Length} 件 · 可慢拖  ›":$"已见 {state.Sheet.Items.Length} 件 · 逐件核对  ›";
        return missing>0?$"藏品 {state.Sheet.Items.Length}  ·  核对 {missing} 件  ›":
            state.Sheet.Unread>0?$"藏品  ·  {state.Sheet.Unread} 件待辨  ›":$"藏品 {state.Sheet.Items.Length}  ·  已记录  ›";
    }
    void ReceiveHeld(Reading read,HeldSheet sheet,bool manual,bool fromFile,long observedAt){
        var previous=PendingHeld;
        string currentKey=sheet.Key;
        if(Catalog.Sarkaz&&!manual&&!fromFile&&autoScan&&focused&&!example&&target is {} window&&sheet.Drawer!=null)
            sheet=heldVisit.Push(run,run.Id,epoch,window,observedAt,sheet);
        else heldVisit.Reset();
        if(sheet.OutOfOrder)return;
        // Current-frame candidates may lose a spent item when the visit is
        // reconciled. Never re-offer a retired ID from raw OCR or an earlier
        // strip. The full visit stays confined to the review screen.
        if(sheet.Visit&&read.Goods.Any(t=>!sheet.Items.Any(i=>i.id==t.id)))
            read=read with{Goods=read.Goods.Where(t=>sheet.Items.Any(i=>i.id==t.id)).ToArray()};
        if(sheet.Items.Length==0){
            ClearHeld();hudMessage="未能核对背包，请在同一页停一下再读。";Say(hudMessage);return;
        }
        bool same=previous?.Import==fromFile&&previous.Sheet.Key==sheet.Key&&reading?.Held?.Key==currentKey;
        // F5 starts a single-page review. A first automatic read of exactly
        // that page may start a visit without invalidating the open checks.
        if(!same&&sheet.Visit&&previous is {Import:false,Sheet.Drawer:not null}&&
           previous.Sheet.Key==currentKey&&reading?.Held?.Key==currentKey&&
           sheet.Earlier.Length==0&&sheet.Items.Select(i=>i.id).SequenceEqual(previous.Sheet.Items.Select(i=>i.id)))
            same=true;
        live=null;reading=read;lastFrameIsGame=!fromFile;autoPrev="";lastImage=null;
        // A later frame can show that the title is still present without
        // establishing that an earlier obscured item remains usable.
        HeldStatusChecks(fromFile).UnionWith(sheet.ReviewOnly?sheet.Items.Select(i=>i.id):sheet.CroppedStatus);
        var now=DateTime.Now;
        lastHeld=same?previous! with{Sheet=sheet,Seen=now}:new HeldPage(run,sheet,now,fromFile);
        if(!same){
            deskHeld?.RefreshDraft?.Invoke();
            hudHeld?.RefreshDraft?.Invoke();
        }
        hudMessage=sheet.Visit?(sheet.Parts>1?
            $"背包分段已见 {sheet.Items.Length} 件 · 回拖一两行可补读 · 请逐件核实可用":
            $"背包已见 {sheet.Items.Length} 件 · 读取时 {sheet.Items.Length-sheet.Earlier.Length} 件 · 请逐件核实可用"):read.Message;
        Say(hudMessage);
        if(manual){
            bagPending="";bagTab=0;OpenHeld(false,lastHeld);
        }else if(!same){
            if(currentPage==2&&deskHeld==null&&!previewHud)Nav(2);
            if((floating||previewHud)&&hudHeld==null&&mode is "" or "藏品")RefreshHud();
            else UpdateDockStatus();
        }
    }
    void OpenHeld(bool game,HeldPage state){
        if(!InThisRun(state)||PendingHeld is not {} current||!ReferenceEquals(current.Batch,state.Batch)){
            Say("持有页已变化，请从当前画面重新核对。");return;
        }
        if(game)hudMarket=null;else deskMarket=null;
        var verify=current.Sheet.Items.Where(i=>UseNeedsCheck(run,i)).Select(i=>i.id).ToHashSet(StringComparer.Ordinal);
        var pending=HeldStatusChecks(current.Import);
        var status=current.Sheet.Items.Where(i=>pending.Contains(i.id)).Select(i=>i.id).ToHashSet(StringComparer.Ordinal);
        verify.UnionWith(status);
        var tools=current.Sheet.Items.Where(RelicBridge.Tool).ToArray();
        var before=RelicBridge.Current(run);
        if(tools.Length>1||before.Length>0)
            foreach(var i in tools)if(!InBag(run,i))verify.Add(i.id);
        var snapshot=current with{Devices=before,CheckUse=verify,Skip=new HashSet<string>(verify,StringComparer.Ordinal),
            StatusChecks=status,UsedAtOpen=current.Sheet.Items.ToDictionary(i=>i.id,i=>run.Bag.Count(g=>UsedHeld(g,i)),StringComparer.Ordinal),
            RecordedAtOpen=current.Sheet.Items.Where(i=>InBag(run,i)).Select(i=>i.id).ToHashSet(StringComparer.Ordinal)};
        if(game){
            mode="藏品";hudMap=null;heldFilter="";hudHeld=snapshot;RefreshHud();
        }else{deskHeld=snapshot;Nav(2);}
    }
    FrameworkElement HeldLegend(Border normal){
        if(reading?.Shop!=null&&LiveMarket is {} shop)return MarketLegend(normal,shop);
        if(shopNotice is {} notice&&Catalog.Sarkaz&&!run.Done&&lastFrameIsGame&&
           reading?.Shop?.SellNotice==notice&&hudHeld==null){
            var tag=Boxed(T(CompactNotice(notice),14,Skin.Accent,true),Skin.Header,0,5);
            tag.Width=normal.Width;tag.Height=36;tag.Margin=normal.Margin;
            tag.ToolTip=notice;tag.Focusable=false;tag.ClipToBounds=true;
            return tag;
        }
        if(reading?.Held==null||PendingHeld is not {} state||state.Import)return normal;
        if(hudHeld!=null)state=hudHeld;
        Button? b=null;
        b=Named(B(HeldCaption(state),()=>{if(hudHeld==null&&CurrentBagShortcut(b,true))OpenHeld(true,state);},Skin.Accent,Bg,36,null,6),
            "核对已持有藏品",state.Sheet.Visit?"查看本次滚动中读到的候选，逐件核对后补入。":Catalog.Sarkaz?"核对本页藏品和使用状态。确认前不会写入。":"读取到已持有的战术道具，点此核对。确认前不会写入。");
        b.Focusable=false;b.IsHitTestVisible=hudHeld==null;b.Width=normal.Width;b.Margin=normal.Margin;return b;
    }
    UIElement ReviewHeld(bool game,HeldPage state){
        var sheet=state.Sheet;
        var view=new object();
        state.CurrentView=view;
        bool Valid()=>!closed&&(game||!previewHud)&&ReferenceEquals(state.CurrentView,view)&&InThisRun(state)&&ReferenceEquals(state,game?hudHeld:deskHeld);
        // A newer live inventory can retire an item even if the previous
        // selection came from the regular grid or F5. Imports stay separate.
        bool watchBatch=sheet.Visit||(GuardHeldSnapshots&&!state.Import);
        bool Superseded()=>state.FileReplaced||watchBatch&&!ReferenceEquals(state.Batch,PendingHeld?.Batch);
        void Exit(){
            if(!Valid())return;
            bagTab=0;bagRarity="";bagPending="";
            if(game){hudHeld=null;RefreshHud();}
            else{deskHeld=null;Nav(2);}
        }
        var title=H(T("核对已持有藏品",21,Ink,true),T(" /  "+Skin.Name,13,Skin.Accent,true,M(10)),
            T((state.Import?"截图导入":sheet.Visit?"窗口快照":"窗口读取")+state.Seen.ToString("  HH:mm:ss"),13,Sub,false,M(20)));
        var close=Named(Pill("返回藏品",Exit,false,true,32),"返回藏品");
        string how=state.CheckUse.Count==0?"只补入本页勾选的藏品，保留原有藏品、层数和备注。点卡片可以取消勾选。":
            "一次性藏品用过也可能显示。确认仍可用才单点勾选。已记录的效果请在藏品页核对。";
        if(sheet.Items.Any(i=>RelicBridge.Tool(i)&&state.CheckUse.Contains(i.id)))how=
            (state.Devices.Length>0?"已持有"+string.Join("、",state.Devices)+"。勾选新支援会替换旧件。":"支援道具限选一件。")+"只勾选确定仍在用的物品。";
        var instruction=T(how,13,Sub);
        bool hasToolRisk=sheet.Items.Any(i=>RelicBridge.Tool(i)&&state.CheckUse.Contains(i.id));
        var header=V(Pair(title,close),Gap(4),instruction,Rule(10));
        var tiles=new UniformGrid{Columns=3};
        var tally=T("",14,Ink,true);
        var choices=new List<Action>();
        bool Locked(Item i)=>state.RecordedAtOpen.Contains(i.id)||InBag(run,i);
        Item[] Want()=>sheet.Items.Where(i=>!Locked(i)&&!state.Skip.Contains(i.id)).ToArray();
        // A Visit is a frozen selection, even if the game moves on.
        // A new batch is never eligible; an older snapshot of this batch
        // needs a distinct acknowledgement after the last edit.
        // F5 may open this draft before auto recognition starts a visit.
        // A live read is a snapshot once the drawer has closed, even when
        // the original frozen copy was not yet marked as a visit.
        bool PastVisit()=>watchBatch&&!state.Import&&reading?.Held==null;
        bool checkedSnapshot=false;
        // Another view can add or remove items between review and confirmation.
        // Preserve the displayed selection by identity, not by size or checkbox state.
        string[] displayed=Array.Empty<string>();
        bool MatchesDisplayed(Item[] selection)=>selection.Length==displayed.Length&&
            selection.Select(i=>i.id).SequenceEqual(displayed,StringComparer.Ordinal);
        bool ChangedSinceDisplay(Item[] selection){
            if(!GuardHeldSnapshots||MatchesDisplayed(selection))return false;
            Sync();Say("持有清单已变化，请重新核对当前勾选。");return true;
        }
        void Save(){
            if(!Valid())return;
            if(Superseded()){
                Sync();Say("背包画面已变化，请先返回藏品，再核对最新清单。");return;
            }
            if(PastVisit()&&!checkedSnapshot){
                Sync();Say("正在核对上次快照，确认前不会写入。");return;
            }
            if(storyTrial!=null){Say("请先退出试算，再核对持有藏品。");return;}
            var selected=Want();
            if(ChangedSinceDisplay(selected))return;
            bool checkAgain=false;
            var pending=HeldStatusChecks(state.Import);
            foreach(var item in selected){
                int used=run.Bag.Count(g=>UsedHeld(g,item));
                bool newlyCropped=pending.Contains(item.id)&&state.StatusChecks.Add(item.id);
                if(!newlyCropped&&used<=state.UsedAtOpen[item.id])continue;
                state.UsedAtOpen[item.id]=used;
                state.StatusChecks.Add(item.id);
                state.CheckUse.Add(item.id);
                state.Skip.Add(item.id);
                checkAgain=true;
            }
            if(checkAgain){
                if(game)RefreshHud();else Nav(2);
                Say("有藏品状态变化，请重新核对可用性后再确认补入。");return;
            }
            int n=selected.Count(RelicBridge.Tool);
            if(n>1||n==1&&!state.Devices.SequenceEqual(RelicBridge.Current(run))){
                Say(n>1?"支援道具只能选一件。":"支援道具记录已变化，请重新核对。");return;
            }
            if(selected.Length==0){
                if(game)RefreshHud();else Nav(2);
                Say("已没有可补入的勾选项，请核对当前背包。");return;
            }
            Change(r=>{
                foreach(var item in selected)
                    if(!InBag(r,item)&&RelicBridge.Match(item.id,item.name) is {} benefit)
                        RecordRelic(r,benefit,true,null);
            },false);
            var count=selected.Count(i=>InBag(run,i));
            Exit();
            if(game&&!previewHud&&currentPage==2)Nav(2);
            Say($"本次补入 {count} 件藏品，可在主窗口撤销。");
        }
        // Both handlers refresh both buttons. The first Sync runs after construction.
        Button confirm=null!,acknowledge=null!,allButton=null!,clearButton=null!;
        confirm=Named(Pill("确认补入",Save,true,true,35,18),"确认补入");
        acknowledge=Named(Pill("已核对快照",()=>{
            if(!Valid())return;
            if(!ReferenceEquals(state.Batch,PendingHeld?.Batch)){Sync();Say("背包已更新，请返回藏品核对最新清单。");return;}
            var current=Want();
            if(!PastVisit()||current.Length==0){Sync();return;}
            if(ChangedSinceDisplay(current))return;
            checkedSnapshot=true;Sync();
        },false,true,32),"已核对快照");
        void Sync(){
            if(sheet.Visit)instruction.Text=sheet.Parts>1?
                $"有 {sheet.Parts} 段还没对齐，回拖一两行补读。仅列已见物品，逐件核实后再补入。":
                $"读取时可见 {sheet.Items.Length-sheet.Earlier.Length} 件，之前看到 {sheet.Earlier.Length} 件。快照不会跟随游戏变化，逐件核实后再补入。";
            else if(sheet.ReviewOnly&&sheet.UnresolvedSeries.Length>0)
                instruction.Text=$"「{sheet.UnresolvedSeries}」系列等级待核，未列入候选。先核实其余藏品，逐件勾选后点确认补入。";
            else if(sheet.ReviewOnly)instruction.Text="只列出画面中看清的候选。对照游戏，逐件点选仍可用的藏品，再点确认补入。";
            else if(state.StatusChecks.Count>0)instruction.Text=hasToolRisk?
                "先逐件核实可用。支援道具限一件，勾选新支援会替换旧件。":
                "标有“核实可用”的藏品不会自动勾选，请和游戏背包核对后逐件勾选。";
            var selection=Want();
            if(GuardHeldSnapshots&&!MatchesDisplayed(selection)){
                checkedSnapshot=false;
                displayed=selection.Select(i=>i.id).ToArray();
            }
            int add=selection.Length;
            tally.Text=$"{(sheet.Visit?"已见":"识别")} {sheet.Items.Length} 件    已记录 {sheet.Items.Length-MissingHeld(state)} 件    已选 {add} 件"+
                (sheet.Unread>0?(sheet.Visit?$"    读取时 {sheet.Unread} 格待核对":Catalog.Sarkaz?$"    {sheet.Unread} 格待核对，未选中":$"    {sheet.Unread} 个标题待辨，未选中"):"");
            confirm.Content=T(add==0?"未选新藏品":$"确认补入 {add} 件",14,Bg,true);
            bool conflict=selection.Count(RelicBridge.Tool)>1;
            if(conflict)tally.Text="支援道具只能保留一件，请取消多选。";
            bool superseded=Superseded();
            allButton.IsEnabled=clearButton.IsEnabled=!superseded;
            bool checkPast=PastVisit()&&!checkedSnapshot&&add>0&&!superseded;
            acknowledge.Visibility=checkPast?Visibility.Visible:Visibility.Collapsed;
            if(state.FileReplaced)instruction.Text="已导入另一张图。请点「返回藏品」，重新核对要记录的截图。";
            else if(superseded)instruction.Text="背包已更新。请点「返回藏品」，重新打开最新清单。";
            else if(PastVisit()&&reading?.DrawerPending==true)instruction.Text=checkedSnapshot?
                "本帧未读清，已核对上次快照。只补入勾选项，改选后需重新核对。":
                add==0?"本帧未读清，当前为上次快照。请核对快照时间，只勾选仍可用的藏品。":
                "本帧未读清，当前为上次快照。请核对时间和勾选项，再点「已核对快照」。";
            else if(PastVisit())instruction.Text=checkedSnapshot?
                "已核对上次快照。点「确认补入」只记录勾选项，改选后需要重新核对。":
                "已离开背包。请按快照时间核对，逐件勾选仍可用的藏品，再点「已核对快照」。";
            confirm.IsEnabled=add>0&&!conflict&&Valid()&&!superseded&&!checkPast;
            foreach(var draw in choices)draw();
        }
        static FrameworkElement CardArt(Item item){
            if(Catalog.Sarkaz&&item.id.StartsWith("rogue_4_",StringComparison.Ordinal)&&
                item.id.All(c=>char.IsLetterOrDigit(c)||c=='_')&&
                ImageFor("sarkaz/icons/"+GradeMap.Root(item.id)) is {} source){
                var icon=new Image{Source=source,Stretch=Stretch.Uniform,Width=43,Height=43,ToolTip=item.name};
                RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
                return icon;
            }
            return Picture(item.id,item.name,43);
        }
        foreach(var item in sheet.Items){
            var name=T(item.name,14,Ink,true);var badge=T("",12,Mint,true,M(6));
            string when=sheet.Separate.Contains(item.id)?"其他片段":sheet.Earlier.Contains(item.id)?"之前看到":"读取时";
            var art=MarginOf(CardArt(item),M(0,0,10));
            // Reserve the whole first line for the title and its variant suffix.
            var face=sheet.Visit?StyleKit.Left(art,V(name,Pair(T(when,11,Sub),badge))):
                Pair(StyleKit.Left(art,name),badge);
            var card=Named(B("",()=>{
                if(!Valid()||Superseded()||Locked(item))return;
                checkedSnapshot=false;
                if(!state.Skip.Add(item.id))state.Skip.Remove(item.id);
                Sync();
            },Fog,Ink,59,null,11),"核对 "+item.name,(sheet.Visit?when+" · ":"")+item.name+"\n"+item.desc);
            card.Content=face;card.HorizontalContentAlignment=HorizontalAlignment.Stretch;card.Focusable=false;
            card.Margin=new Thickness(3);
            choices.Add(()=>{
                bool exists=InBag(run,item);
                bool removed=!exists&&state.RecordedAtOpen.Contains(item.id);
                card.IsEnabled=!Superseded();
                card.IsHitTestVisible=card.IsEnabled&&!exists&&!removed;
                bool selected=!exists&&!removed&&!state.Skip.Contains(item.id);
                bool verify=state.CheckUse.Contains(item.id);
                badge.Text=exists?(verify?"已记 · 待核":"已记录"):removed?"已移除":selected?(verify?"✓  未用":"✓  补入"):verify?"核实未用":"略过";
                if(!exists&&!removed&&state.StatusChecks.Contains(item.id))badge.Text=selected?"✓  可用":"核实可用";
                if(selected&&RelicBridge.Tool(item)&&state.Devices.Length!=0)badge.Text="✓  替换";
                badge.Foreground=C(selected?Mint:Sub);
                card.Background=C(selected?"#193946":Fog);
                card.BorderBrush=C(selected?Mint:Line);card.BorderThickness=M(2);
            });
            tiles.Children.Add(card);
        }
        void Select(bool all){
            if(!Valid()||Superseded())return;
            checkedSnapshot=false;
            foreach(var i in sheet.Items){
                if(!all)state.Skip.Add(i.id);
                else if(!state.CheckUse.Contains(i.id))state.Skip.Remove(i.id);
            }
            Sync();
        }
        allButton=Named(Pill("全选新增",()=>Select(true),false,true,32),"全选新增");
        if(sheet.ReviewOnly)allButton.Visibility=Visibility.Collapsed;
        clearButton=Named(Pill("取消全选",()=>Select(false),false,true,32),"取消全选");
        var buttons=H(acknowledge,allButton,clearButton,confirm);
        if((watchBatch||GuardHeldSnapshots&&state.Import)&&!ReferenceEquals(state,lastHeld))state.RefreshDraft=()=>{
            if(Valid()){
                if(state.FileReplaced||watchBatch&&!ReferenceEquals(state.Batch,PendingHeld?.Batch))state.RefreshDraft=null;
                Sync();
            }
        };
        Sync();
        return Boxed(Area(header,Scroll(tiles),V(Rule(9),Pair(tally,buttons))),"#FB101B22",0,game?19:15);
    }
}
