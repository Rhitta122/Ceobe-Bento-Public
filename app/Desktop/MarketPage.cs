using Bento.Strategy;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    // Edited values belong only to this shelf. Compare new captures to the unedited Panel.
    // Display evidence only. Never change Slot, cash confirmation, the
    // transaction key, the comparison basket or the stored run.
    sealed class RedCheck : System.ComponentModel.INotifyPropertyChanged {
        readonly string name;
        int? amount;
        internal RedCheck(string name)=>this.name=name;
        public string Price=>amount is int n?$"{n} 锭待核":"价待核";
        public string Caption=>name+"，"+Price+"，红标仅核价";
        public string PlainPrice=>amount is int n?$"约 {n} 锭 · 待核价":"标价待核";
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        internal void Set(int? next){
            if(amount==next)return;
            amount=next;
            PropertyChanged?.Invoke(this,new(nameof(Price)));
            PropertyChanged?.Invoke(this,new(nameof(Caption)));
            PropertyChanged?.Invoke(this,new(nameof(PlainPrice)));
        }
    }
    sealed record MarketFrame(Run Owner,string Topic,Stall Panel,bool File){
        internal bool PartsStable,PartsAuto,RollStable;
        // Keep the raw amount for matching. A changed balance can be an
        // animation between two real values, even if every digit is clear.
        internal bool ShelfAuto,CheckingCash,SlowConfirmed;
        internal long CashSample;
        internal long? LatestAfterRefresh;
        internal readonly RedCheck?[] RedChecks=Panel.RedLabels
            .Select(row=>row.Price==null&&!row.Sold?new RedCheck(row.Item.name):null).ToArray();
        // Separate from Quote and Panel. Re-read even when the shelf key did
        // not change. A missing, moved or ambiguous hint clears the old label.
        internal readonly RedCheck?[] OrdinaryChecks=Catalog.Sarkaz?Panel.Rows
            .Select(row=>row.Price==null&&!row.Sold?new RedCheck(row.Item.name):null).ToArray():Array.Empty<RedCheck?>();
        // Panel describes the initial observation. A later automatic read
        // can change the reason for a price veto without changing its Key.
        internal bool LatestAwaiting=Panel.AwaitingPrices;
        internal void ReadChecks(Reading input,Stall shelf){
            LatestAwaiting=shelf.AwaitingPrices;
            var ordinary=ReferenceEquals(input.Shop,shelf)?input.OrdinaryChecks:Array.Empty<SarkazRedReview.Hint>();
            for(int i=0;i<OrdinaryChecks.Length;i++){
                if(OrdinaryChecks[i] is not {} target)continue;
                var row=Panel.Rows[i];
                var expected=i<shelf.Rows.Length?shelf.Rows[i]:null;
                var found=ordinary.Where(x=>x.Index==i).Take(2).ToArray();
                target.Set(expected!=null&&expected.Item.id==row.Item.id&&expected.Price==null&&!expected.Sold&&
                    found.Length==1&&found[0].Title==row.Item.name&&found[0].Amount is >0 and <100?found[0].Amount:null);
            }
            var extra=ReferenceEquals(input.Shop,shelf)?input.RedChecks:Array.Empty<SarkazRedReview.Hint>();
            for(int i=0;i<RedChecks.Length;i++){
                if(RedChecks[i] is not {} target)continue;
                var row=Panel.RedLabels[i];
                var expected=i<shelf.RedLabels.Length?shelf.RedLabels[i]:null;
                var hit=extra.FirstOrDefault(x=>x.Index==i&&x.Title==row.Item.name);
                target.Set(expected!=null&&expected.Item.id==row.Item.id&&expected.Price==null&&!expected.Sold&&
                    hit is {Amount:>0 and <100}?hit.Amount:null);
            }
        }
        internal Stall Quote=Panel;
        internal Stall? BeforeClear;
        internal bool Loot=>BeforeClear!=null;
        internal MerchantBudget.Shop? Estimate;
        internal bool ManualMoney,Paused,LastShop,CanInvest;
        internal DateTime Seen=DateTime.Now;
        internal readonly HashSet<string> Corrected=new(StringComparer.Ordinal);
    }
    MarketFrame? market,deskMarket,hudMarket;
    MarketFrame? CurrentMarket=>market is {} a&&MarketValid(a)?a:null;
    MarketFrame? LiveMarket=>CurrentMarket is {Paused:false} a?a:null;
    MarketFrame? MarketFor(bool game)=>game?(LiveMarket is {File:false} a?a:null):CurrentMarket;
    bool MarketValid(MarketFrame a)=>!run.Done&&a.Topic==Catalog.Topic&&ReferenceEquals(a.Owner,run);
    // The transient notice is deliberately separate from a buyable shelf.
    string? shopNotice;
    static string CompactNotice(string notice){
        if(notice.StartsWith("行商 · 价格待核",StringComparison.Ordinal))return "价格待核 · 请露出全价";
        if(notice.StartsWith("行商 · 商品待核",StringComparison.Ordinal))return "商品待核 · 请核对名称";
        string sign=notice.Contains("出售报价")?"卖价":"买价";
        var parts=notice.Split(" · ",StringSplitOptions.None);
        if(parts.Length<3)return notice switch{
            RefreshHold=>"行商 · 等待货架稳定",
            SarkazVendor.RefreshNotice=>"行商 · 刷新确认中",
            SarkazVendor.RefreshFade=>"行商 · 等待切换",
            _=>"行商 · 暂停报价"
        };
        string title=parts[2].Replace(" 源石锭"," 锭");
        if(notice.Contains("源石锭不足"))return sign+" "+string.Join(" ",title.Split(' ',StringSplitOptions.RemoveEmptyEntries).TakeLast(2))+" · 不足";
        return sign+" · "+title;
    }
    // A confirmation fades before the merchant repaints the offers.
    // Remember identities only, never a price to restore or a purchase.
    sealed record RefreshWait(WeakReference<Run> Owner,int Epoch,IntPtr? Handle,uint? Pid,
                              long Since,long Last,string[] Prior,string? Key=null,long MatchAt=0,bool Interrupted=false,int SlowReads=0){
        // The UI may receive the same Reading again after a redraw. Keep
        // object identity, never the captured image or a copy of the basket.
        internal readonly System.Runtime.CompilerServices.ConditionalWeakTable<Reading,object> Seen=new();
    }
    RefreshWait? pendingRefresh,refreshStamp;
    bool SameRefreshSource(RefreshWait wait)=>Catalog.Sarkaz&&!run.Done&&wait.Epoch==epoch&&
        wait.Handle==target?.Handle&&wait.Pid==target?.Pid&&wait.Owner.TryGetTarget(out var owner)&&ReferenceEquals(owner,run);
    // A single unreadable frame, loss of focus or file preview interrupts
    // corroboration. None of these proves that a repaint has finished.
    RefreshWait? InterruptedRefresh()=>pendingRefresh is {} w&&SameRefreshSource(w)?
        w with{Key=null,MatchAt=0,Interrupted=true,SlowReads=0}:null;
    const string RefreshHold="行商 · 等待货架稳定，请稍后再读";
    const string RefreshPreview="仅核对本帧标价，可能仍是刷新前的商品。余额待核，暂不推荐。";
    const int SlowGapLimit=6000;
    // The slow path never uses the relaxed match for a masked neighbour.
    static bool ClearRefreshQuote(Stall s)=>!s.Detail&&!s.Short&&!s.ButtonUnknown&&!s.Trading&&
        !s.TabObscured&&!s.Framed&&s.Mechanic==null&&s.Confirmation==null&&s.SellNotice==null&&
        s.Rows.Any(r=>!r.Sold&&r.Price is >0);
    static bool SlowRefreshCandidate(Stall s)=>ClearRefreshQuote(s)&&s.Money is >=0&&!s.RaisedShelf&&
        !s.CheckLabels&&s.PendingLabels.Length==0&&s.Rows.All(r=>r.Sold||r.Price is >0)&&
        s.Rows.Select(r=>r.Item.id).Distinct().Count()==s.Rows.Length;
    static string RefreshKey(Stall panel){
        // A masked neighbour can be detected intermittently. It carries
        // no offer. Keep every actionable row, amount, sale and warning.
        if(panel.MaskedOffers.Length>0&&!panel.Detail&&!panel.OnlyForCheck&&
           panel.Rows.Any(row=>!row.Sold&&row.Price is >0))
            panel=panel with{MaskedOffers=Array.Empty<Slot>(),BottomMasked=0};
        return panel.Key+"/"+panel.Confirmation;
    }
    RefreshWait? AfterRefresh(Stall shelf,long sample,bool manual,bool file,out bool hold,out bool verifiedCash,out bool slowConfirmed){
        hold=verifiedCash=slowConfirmed=false;
        if(file)return InterruptedRefresh();
        if(!Catalog.Sarkaz||run.Done)return null;
        static string[] Names(Stall panel)=>panel.Rows.Concat(panel.RedLabels).Concat(panel.PendingLabels)
            .Concat(panel.MaskedOffers).Select(s=>s.Item.id).Distinct(StringComparer.Ordinal).ToArray();
        var wait=pendingRefresh;
        if(wait!=null&&!SameRefreshSource(wait))wait=null;
        if(shelf.SellNotice is SarkazVendor.RefreshNotice or SarkazVendor.RefreshFade){
            if(wait!=null)
                return wait with{Since=sample,Last=sample,Key=null,MatchAt=0,Interrupted=false,SlowReads=0};
            var prior=LiveMarket is {File:false} active?Names(active.Panel):Array.Empty<string>();
            var armed=new RefreshWait(new(run),epoch,target?.Handle,target?.Pid,sample,sample,prior);
            if(reading!=null)armed.Seen.GetValue(reading,static _=>new object());
            return armed;
        }
        // Keep a confirmed slow stream usable on its next identical sample.
        // A changed quote or excessive gap starts fresh evidence, even on F5.
        if(wait==null&&LiveMarket is {File:false,SlowConfirmed:true,LatestAfterRefresh:long last} priorSlow&&
           refreshStamp is {} stamp&&SameRefreshSource(stamp)){
            if(sample-last is >0 and <=SlowGapLimit&&
               (DateTime.Now-priorSlow.Seen).TotalMilliseconds is >=0 and <=SlowGapLimit&&
               SlowRefreshCandidate(shelf)&&priorSlow.Panel.Key==shelf.Key){
                verifiedCash=slowConfirmed=true;
                return null;
            }
            wait=stamp;
        }
        if(wait==null)return null;
        // A pause or import clears evidence. Time alone cannot confirm a shelf.
        if(shelf.SellNotice!=null)return wait with{Last=sample,Key=null,MatchAt=0,Interrupted=true,SlowReads=0};
        long elapsed=sample-wait.Since;
        var names=Names(shelf);
        bool distinct=elapsed>=400&&wait.Prior.Length>=2&&names.Length>=2&&
            !names.Intersect(wait.Prior,StringComparer.Ordinal).Any();
        bool review=shelf.OnlyForCheck&&shelf.Money==null&&shelf.Rows.All(row=>row.Sold);
        string key=RefreshKey(shelf);
        long gap=sample-wait.Last;
        bool matches=!wait.Interrupted&&wait.Key==key;
        bool same=matches&&gap is >0 and <=2600;
        bool pair=same&&sample-wait.MatchAt>=400;
        bool fast=distinct&&elapsed>=1000&&!shelf.Detail&&!shelf.ButtonUnknown&&!shelf.TabObscured&&
            shelf.Rows.Where(r=>!r.Sold&&r.Price is >0).Select(r=>r.Item.id).Distinct().Take(2).Count()==2;
        // The confirmation can disappear before the merchant repaints. If a sparse
        // read missed its last frames, time since the prompt can be misleading.
        // Require the matching quotes themselves to span the stale-shelf interval.
        // A disjoint replacement or a strictly read-only label keeps the old gate.
        // A single-item question is not the actionable shelf. Keeping its
        // original timing avoids losing the quote in a short-lived dialog.
        bool question=shelf.Detail&&shelf.Confirmation!=null;
        bool stableQuote=distinct||shelf.OnlyForCheck||question||sample-wait.MatchAt>=750;
        bool settled=pair&&(fast||elapsed>=1100&&stableQuote);
        // A success toast may cover the tab just after a clean quote. Preserve
        // only a read-only price check when this frame independently shows the
        // same entire list. Do not release the refresh or reuse its cash.
        bool repeatLabels=review&&elapsed>=1100&&!wait.Interrupted&&gap is >0 and <=2600&&
            shelf is {TabObscured:true,Rows.Length:0,PendingLabels.Length:>=2 and <=12,Detail:false,
                Framed:false,Trading:false,Short:false,ButtonUnknown:false,RaisedShelf:false,CheckLabels:false,Confirmation:null,Mechanic:null}&&
            LiveMarket is {File:false,Paused:false,CheckingCash:true,ManualMoney:false,LatestAfterRefresh:long at} priorCheck&&
            at==wait.Last&&(DateTime.Now-priorCheck.Seen).TotalMilliseconds is >=0 and <=2600&&
            ClearRefreshQuote(priorCheck.Panel)&&!priorCheck.Panel.CheckLabels&&!priorCheck.Panel.RaisedShelf&&
            priorCheck.Panel.PendingLabels.Length==0&&priorCheck.Panel.Rows.Length==shelf.PendingLabels.Length&&
            priorCheck.Panel.Rows.All(r=>!r.Sold&&r.Price is >0 and <=99)&&
            names.Length==shelf.PendingLabels.Length&&
            priorCheck.Panel.Rows.SequenceEqual(shelf.PendingLabels);
        if(review&&(distinct||settled||repeatLabels))
            return wait with{Last=sample,Key=key,MatchAt=same?wait.MatchAt:sample,Interrupted=false,SlowReads=0};
        // A first disjoint read could be the other half of the old shelf.
        // Automatic capture may start the normal cash check, but keep
        // this gate until a second capture also confirms the quote.
        bool autoCash=!manual&&shelf.Money.HasValue;
        long span=autoCash&&same&&LiveMarket is {File:false,ShelfAuto:true,CheckingCash:true} previous&&
            RefreshKey(previous.Panel)==key&&(DateTime.Now-previous.Seen).TotalMilliseconds is >=0 and <=2600
            ?sample-previous.CashSample:-1;
        bool matchingAuto=span is >=0 and <=2600;
        verifiedCash=settled&&matchingAuto&&span>=400;
        if(settled&&(!autoCash||verifiedCash))return null;
        bool preview=autoCash&&(fast||settled||matchingAuto)||elapsed>=1100&&ClearRefreshQuote(shelf);
        // Slow OCR needs three separate clear observations. Never count the
        // prompt, an interrupted read, an old quote or a timed-out pair.
        int slow=0;
        if(preview&&SlowRefreshCandidate(shelf)){
            slow=matches&&gap is >2600 and <=SlowGapLimit&&wait.SlowReads>0&&
                LiveMarket is {File:false} seen&&(DateTime.Now-seen.Seen).TotalMilliseconds is >=0 and <=SlowGapLimit
                ?wait.SlowReads+1:1;
            if(slow>=3){
                verifiedCash=slowConfirmed=true;
                return null;
            }
        }
        hold=!preview;
        return wait with{Last=sample,Key=key,MatchAt=same&&(!autoCash||!preview||matchingAuto)?wait.MatchAt:sample,
            Interrupted=false,SlowReads=slow,
            Prior=elapsed<400&&names.Length>0?wait.Prior.Union(names,StringComparer.Ordinal).ToArray():wait.Prior};
    }
    void DropNotice(){
        pendingRefresh=InterruptedRefresh();
        if(shopNotice is not {} old)return;
        shopNotice=null;
        if(hudMessage==old)hudMessage="报价已收起，等待新画面";
        if(status.Text==old)Say("报价已收起，等待新画面");
    }
    void ClearMarket(){DropNotice();market=hudMarket=deskMarket=null;}
    void ExpireMarket(){
        if(market==null&&shopNotice==null)return;
        ClearMarket();RedrawMarket();
    }
    void ClearLiveMarket(){if(shopNotice!=null||market is {File:false})ExpireMarket();}
    // A switch to the desktop pauses capture. Only the desk can review the
    // last dated quote. Returning to the game always requires a fresh read.
    const string PausedSarkazShelf="行商已暂停 · 上次货架仅供核对";
    static bool MatchesMarketSummary(string? text,string summary)=>
        text==PausedSarkazShelf||text==summary||text==summary+" · 等待确认余额";
    void PauseMarket(){
        bool hadNotice=shopNotice!=null;
        DropNotice();
        if(LiveMarket is not {File:false} seen){
            if(hadNotice)UpdateDockStatus();
            return;
        }
        bool previewingShop=previewHud&&hudMarket!=null;
        market=seen with{Paused=true,PartsStable=false,PartsAuto=false,RollStable=false};
        hudMarket=null;
        if(Catalog.Sarkaz&&reading?.Shop!=null&&!string.IsNullOrWhiteSpace(reading.Message)){
            var previous=reading.Message;
            if(MatchesMarketSummary(status.Text,previous))Say(PausedSarkazShelf);
            if(MatchesMarketSummary(hudMessage,previous))hudMessage=PausedSarkazShelf;
        }
        if(ReferenceEquals(deskMarket,seen))deskMarket=market;
        UpdateDockStatus();
        if(previewingShop)RefreshHud();
        else if(currentPage==2&&deskHeld==null&&!previewHud)Nav(2);
    }
    void ResumeMarket(){
        if(market is not {Paused:true})return;
        var previous=Catalog.Sarkaz&&reading?.Shop!=null?reading.Message:null;
        ExpireMarket();
        if(!string.IsNullOrWhiteSpace(previous)){
            if(MatchesMarketSummary(status.Text,previous))Say("已收起上次货架，等待读取新画面");
            if(MatchesMarketSummary(hudMessage,previous))hudMessage="等待读取新画面";
        }
    }
    UIElement? PanelForBag(bool game){
        if((game?hudHeld:deskHeld) is {} held&&InThisRun(held))return ReviewHeld(game,held);
        if((game?hudMarket:deskMarket) is {} frame&&ReferenceEquals(frame,MarketFor(game)))return ReviewShop(game,frame);
        return null;
    }
    bool WaitingForCash(MarketFrame frame)=>!frame.File&&!frame.Paused&&frame.CheckingCash&&
        frame.LatestAfterRefresh!=null&&pendingRefresh!=null;
    bool PendingPriceCheck(MarketFrame frame)=>Catalog.Sarkaz&&!frame.File&&!frame.Paused&&
        frame.Panel.OnlyForCheck&&frame.Panel.TabObscured&&frame.LatestAfterRefresh!=null&&
        pendingRefresh is {} wait&&SameRefreshSource(wait)&&ReferenceEquals(frame,LiveMarket);
    // A queued click can outlive its button even if the same shelf and
    // run are still active. Check the displayed tree as well as the data.
    bool CurrentBagShortcut(Button? source,bool game){
        if(closed||source is not {IsEnabled:true,Visibility:Visibility.Visible})return false;
        if(!game)return !previewHud&&currentPage==2&&source.IsDescendantOf(page);
        if(previewHud&&!floating)return source.IsDescendantOf(page);
        return floating&&panel?.Content is FrameworkElement root&&source.IsDescendantOf(root);
    }
    Button? BagShortcut(bool game){
        if(MarketFor(game) is {} active){
            Button? shortcut=null;
            void Open(){if(CurrentBagShortcut(shortcut,game))OpenMarket(game,active);}
            if(!active.Paused&&active.Panel.Mechanic?.Mode==MechanicMode.ConfirmRefresh)
                return shortcut=Named(Pill("黄商店 · 核刷新",Open,true,true,30),
                    "核对黄商店零件","看这次刷新费用、余额和机会。仅试算，不更新本局余额。");
            if(active.Panel.Mechanic!=null)
                return shortcut=Named(Pill(active.Paused?"上次黄商店":"黄商店 · 核价",Open,true,true,30),
                    "核对黄商店零件","查看这页可读的在售零件，试算不会增加持有。");
            if(PendingPriceCheck(active))
                return shortcut=Named(Pill("刷新待核 "+active.Panel.ShownCount,Open,true,true,30),
                    "核对商店藏品","还没确认换货，只核对本帧标价。请露出页签和价格。");
            if(WaitingForCash(active))
                return shortcut=Named(Pill("货架待核 "+active.Panel.ShownCount,Open,true,true,30),
                    "核对商店藏品",RefreshPreview);
            var key=shortcut=Named(Pill((active.Paused?"上次货架 ":active.Panel.Framed?"内嵌核价 ":active.Panel.TabObscured?"页签待核 ":active.Panel.CheckLabels?"核对货架 ":"购买建议 ")+active.Panel.ShownCount,
                Open,true,true,30),"核对商店藏品");
            key.ToolTip=active.Paused&&Catalog.Sarkaz?
                "仅查看 "+active.Seen.ToString("HH:mm:ss")+" 的货架记录。回到游戏重新读取后可试算。":
                (active.Paused?"已暂停，来自上次窗口读取":active.File?active.Panel.OnlyForCheck?"截图核价":"截图试算":"窗口读取")+
                "  "+active.Seen.ToString("HH:mm:ss")+(Catalog.Sarkaz&&active.Panel.Detail?"  ·  单件试算，未判定成交":active.Panel.Framed?"  ·  内嵌画面，仅核价":active.Panel.TabObscured?"  ·  页签待核，仅核价":active.Panel.MaskedOffers.Length>0?"  ·  被挡商品不参与比较":active.Panel.RedLabels.Length>0?"  ·  红标仅核价，不参与比较":"  ·  单件与整店比较");
            return key;
        }
        if(PendingHeld is not {} seen)return null;
        bool tracksWindow=!seen.Import&&(seen.Sheet.Visit||GuardHeldSnapshots);
        Button? check=null;
        check=Named(Pill((tracksWindow?(reading?.Held==null?"上次快照 ":Catalog.Sarkaz?"核对已见 ":"核对持有 "):"核对持有 ")+seen.Sheet.Items.Length,()=>{if(CurrentBagShortcut(check,game))OpenHeld(game,seen);},true,true,30),"核对本页藏品");
        if(tracksWindow&&check.Content is TextBlock label){
            if(game)seen.GameLabel=new(label);else seen.DesktopLabel=new(label);
        }
        check.ToolTip=(seen.Sheet.Visit?"上次滚动的已见候选  ":"上次识别的持有页  ")+seen.Seen.ToString("HH:mm:ss")+"  ·  确认后补入";
        return check;
    }
    FrameworkElement MarketLegend(Border normal,MarketFrame frame){
        if(frame.File||hudHeld!=null)return normal;
        Button? legend=null;
        void Open(){if(CurrentBagShortcut(legend,true))OpenMarket(true,frame);}
        if(frame.Panel.Mechanic is {} page){
            string hint=page.Mode==MechanicMode.Buy&&page.Offers.Length>0?
                (frame.PartsStable?"黄商店  "+page.Offers.Length+" 件  ·  比价  ›":"黄商店  ·  核价中  ›"):
                page.Mode==MechanicMode.Buy?"黄商店  ·  核刷新费  ›":
                page.Mode==MechanicMode.ConfirmRefresh?"黄商店  ·  看刷新  ›":
                "黄商店  ·  "+(page.Mode==MechanicMode.Sell?"出售页":"暂缓报价")+"  ›";
            var open=legend=Named(B(hint,Open,Skin.Accent,Bg,36,null,6),
                "核对黄商店零件","按当前购买页逐件比价。卖出和确认页不报买价。");
            open.Focusable=false;open.Width=normal.Width;open.Margin=normal.Margin;return open;
        }
        var caption=frame.Quote.ButtonUnknown?"核对购买按钮  ›":"行商  "+frame.Panel.Rows.Length+" 件  ·  买什么  ›";
        if(frame.Panel.Framed)caption="行商  "+frame.Panel.ShownCount+" 件  ·  内嵌核价  ›";
        else if(frame.Panel.TabObscured)caption="行商  "+frame.Panel.ShownCount+" 件  ·  页签待核  ›";
            else if(frame.Panel.MaskedOffers.Length>0)caption="行商  "+frame.Panel.ShownCount+" 件  ·  价格被挡 "+frame.Panel.MaskedOffers.Length+" 件  ›";
        else if(frame.Panel.OnlyForCheck)caption="行商  "+frame.Panel.ShownCount+" 件  ·  红标核价  ›";
        else if(frame.Panel.RedLabels.Length>0)caption="行商  "+frame.Panel.ShownCount+" 件  ·  红标 "+frame.Panel.RedLabels.Length+" 件  ›";
        bool preview=WaitingForCash(frame);
        if(PendingPriceCheck(frame))caption="行商  ·  刷新待核  ›";
        else if(preview)caption="行商  ·  货架待核  ›";
        else if(hudMarket==null&&!frame.Panel.OnlyForCheck){
            var board=QuoteShop(frame.Quote);
            var pick=MarketFirst(frame,board,out var decision);
            if(frame.Loot&&!board.Locked)caption=pick==null?"战后 0 锭  ·  核对  ›":"战后先看  "+pick.Pick.Entry.Candidate.Item.Name+"  ›";
            else if(GateOnShelf(frame,board) is {Saves:true} gate&&
                (decision==null||ShopGate(board,gate,decision).Prefer))caption="重构减负  ·  比价  ›";
            else if(decision?.Shared==true)caption="同价任选一件  ›";
            else if(pick!=null){
                var name=pick.Pick.Entry.Candidate.Item.Name;
                if(name.Length<=10)caption="优先看  "+name+"  ›";
            }
        }
        if(Catalog.Sarkaz&&frame.Panel.Confirmation is {} tip&&!frame.Paused&&!frame.ManualMoney&&
           frame.Quote.Rows.Length==1&&frame.Panel.Rows.SequenceEqual(frame.Quote.Rows))
            caption=CompactNotice(tip)+"  ›";
        var btn=legend=Named(B(caption,Open,Skin.Accent,Bg,36,null,6),
            preview||frame.Panel.OnlyForCheck?"查看货架标价":"查看购买建议",
            preview?RefreshPreview:frame.Panel.Framed?"仅核对内嵌画面的标价，不使用余额。":frame.Panel.TabObscured?"请露出买卖页签和标价，停稳后再读。":frame.Panel.MaskedOffers.Length>0?"稍微滚动货架，露出价格后再读。":frame.Panel.OnlyForCheck?"红标仅核价，不参与推荐。":"根据已记录队伍、已持有藏品和本局预算比较。只试算。");
        btn.Focusable=false;btn.Width=normal.Width;btn.Margin=normal.Margin;return btn;
    }
    void OpenMarket(bool game,MarketFrame frame){
        if(!ReferenceEquals(frame,MarketFor(game))||game&&hudHeld!=null||!game&&deskHeld!=null&&!frame.File)return;
        if(game){mode="藏品";hudHeld=null;hudMap=null;hudMarket=frame;RefreshHud();}
        else{deskHeld=null;deskMarket=frame;Nav(2);}
    }
    void RedrawMarket(){
        if(currentPage==2&&deskHeld==null&&!previewHud)Nav(2);
        if((floating||previewHud)&&hudHeld==null&&mode is "" or "藏品")RefreshHud();
        else UpdateDockStatus();
    }
    void ReceiveMarket(Reading input,Stall shelf,bool manual,bool file,long? captured=null){
        long sample=captured??Environment.TickCount64;
        // Delivery of one Reading twice is not a new observation, even if
        // the previous quote has been invalidated by a window interruption.
        if(!manual&&!file&&ReferenceEquals(input,reading)){
            if(LiveMarket is {File:false} stale&&
                (DateTime.Now-stale.Seen).TotalMilliseconds is <0 or >2600)ExpireMarket();
            return;
        }
        // A late callback cannot replace an already accepted new shelf.
        bool followRefresh=!file&&Catalog.Sarkaz&&(pendingRefresh is {} gate&&SameRefreshSource(gate)||
            LiveMarket is {File:false,LatestAfterRefresh:not null});
        if(followRefresh&&LiveMarket is {File:false,LatestAfterRefresh:long settled}&&sample<=settled)return;
        // The view can disappear between captures (leave, focus or file).
        // Keep the last refresh timestamp separately from the visible page.
        // OpenImage advances the epoch on the pending guard. Its watermark
        // and previously seen Reading objects still belong to this window.
        if(!file){
            if(refreshStamp!=null&&!SameRefreshSource(refreshStamp))refreshStamp=null;
            var witness=pendingRefresh is {} active&&SameRefreshSource(active)?active:refreshStamp;
            if(witness!=null&&(sample<=witness.Last||witness.Seen.TryGetValue(input,out _)))return;
        }
        var nextRefresh=AfterRefresh(shelf,sample,manual,file,out bool hold,out bool verifiedCash,out bool slowConfirmed);
        if(!file&&(nextRefresh??(followRefresh?refreshStamp:null)) is {} observed){
            observed.Seen.GetValue(input,static _=>new object());
            refreshStamp=observed with{Last=sample,Prior=Array.Empty<string>(),Key=null,MatchAt=0,SlowReads=0};
        }
        if(hold){
            shelf=new Stall(Array.Empty<Slot>(),null){SellNotice=RefreshHold};
            input=input with{Shop=shelf,Message=shelf.Summary};
        }
        // CheckShelf retires the map amount before LiveWallet.Push runs.
        // Remember that change so an early return also refreshes the controls.
        bool hadMapGold=!file&&run.Wallet?.Seen(run,"源石锭")!=null;
        bool heldForCheck=(!file&&run.Wallet?.CheckShelf(shelf)==true)||hadMapGold;
        if(shelf.SellNotice!=null){
            string? tag=!file&&Catalog.Sarkaz&&shelf.SellNotice.StartsWith("行商 · ",StringComparison.Ordinal)?shelf.SellNotice:null;
            bool update=market!=null||lastHeld!=null||hudHeld!=null||deskHeld!=null||
                shopNotice!=tag||reading?.Shop?.SellNotice!=shelf.SellNotice;
            if(shopNotice==tag)shopNotice=null; // do not announce a withdrawal on an identical refresh
            ClearHeld();
            live=null;lastFrameIsGame=!file;reading=input;lastImage=null;autoPrev="";
            pendingRefresh=nextRefresh;
            shopNotice=tag;
            hudMessage=input.Message;Say(input.Message);
            if(heldForCheck)UpdateCounters();
            if(update||manual)RedrawMarket();
            return;
        }
        DropNotice();
        pendingRefresh=nextRefresh;
        bool preview=!file&&nextRefresh!=null&&!shelf.OnlyForCheck;
        bool same=!manual&&!file&&LiveMarket is {File:false} old&&old.Panel.Key==shelf.Key&&
            old.Panel.Confirmation==shelf.Confirmation&&(!preview||old.CheckingCash&&!old.ManualMoney);
        // Require consecutive automatic reads of one shelf, with the same
        // balance. A file, an explicit request or a pause cannot confirm it.
        bool promote=false,dropEntry=false;
        // Only a synchronous redraw for the same automatically corroborated
        // balance may carry digits. No keypad, delegate or trial value is saved.
        ShelfDraft? deskDraft=null,hudDraft=null;
        bool automatic=!manual&&!file&&shelf.Mechanic==null;
        if(same&&automatic){
            var previous=market!;
            double age=(DateTime.Now-previous.Seen).TotalMilliseconds;
            // After a long gap even a previously confirmed amount must be
            // checked again. An explicit trial balance is local to this key.
            same=previous.ShelfAuto&&(previous.ManualMoney||age>=0&&age<=2600);
            // A refresh can paint the same intermediate amount on several
            // video frames. Measure capture times, not time spent in OCR.
            long span=sample-previous.CashSample;
            if(same&&!previous.ManualMoney&&(span<0||span>2600))same=false;
            if(same&&Catalog.Sarkaz&&previous.LatestAwaiting!=shelf.AwaitingPrices)
                dropEntry=CaptureDraft(deskShelfView,previous)!=null||CaptureDraft(hudShelfView,previous)!=null;
            if(same&&!preview&&previous.CheckingCash&&(previous.ManualMoney||span>=400)){
                previous.CheckingCash=false;
                if(!previous.ManualMoney){
                    if(Catalog.Sarkaz&&!previous.Loot&&!previous.Panel.Detail&&
                       previous.LatestAwaiting==shelf.AwaitingPrices){
                        deskDraft=CaptureDraft(deskShelfView,previous);
                        hudDraft=CaptureDraft(hudShelfView,previous);
                    }
                    Stall Restore(Stall quote)=>ReferenceEquals(quote.Rows,previous.Panel.Rows)
                        ?previous.Panel:quote with{Money=shelf.Money};
                    previous.Quote=Restore(previous.Quote);
                    if(previous.BeforeClear!=null)previous.BeforeClear=Restore(previous.BeforeClear);
                    promote=true;
                }
            }
            // During the wait, keep the first timestamp. After confirmation
            // the gap limit is relative to the latest corroborating capture.
            if(same&&!previous.CheckingCash)previous.CashSample=sample;
        }
        if(same&&shelf.Mechanic!=null){
            double age=(DateTime.Now-market!.Seen).TotalMilliseconds;
            same=market.PartsAuto&&age>=0&&age<=2600;
            if(same&&!market.RollStable&&shelf.Mechanic.Mode==MechanicMode.ConfirmRefresh&&shelf.Mechanic.Roll!=null){
                market.RollStable=true;promote=true;
            }
            if(same&&!market.PartsStable&&shelf.Mechanic.Mode==MechanicMode.Buy&&
               shelf.Mechanic.Offers.Length>0){
                market.PartsStable=true;promote=true;
            }
        }
        live=null;lastFrameIsGame=!file;reading=input;lastImage=null;autoPrev="";
        if(!same){
            market=new MarketFrame(run,Catalog.Topic,shelf,file){
                PartsAuto=!manual&&!file&&shelf.Mechanic!=null,ShelfAuto=automatic,
                CheckingCash=preview||automatic&&shelf.Money.HasValue&&!verifiedCash,CashSample=sample};
            if(market.CheckingCash)market.Quote=shelf with{Money=null};
            if(hudMarket!=null)hudMarket=file?null:market;
            if(deskMarket!=null)deskMarket=market;
        }
        else market!.Seen=DateTime.Now;
        market!.ReadChecks(input,shelf);
        if(followRefresh){
            market!.LatestAfterRefresh=sample;
            market.SlowConfirmed=slowConfirmed;
        }
        hudMessage=market!.CheckingCash&&!market.ManualMoney?input.Message+" · 等待确认余额":input.Message;
        Say(hudMessage);
        if(manual){deskHeld=null;OpenMarket(false,market!);}
        if((!same||promote||heldForCheck||dropEntry)&&!manual){
            RedrawMarket();
            RestoreDraft(deskShelfView,deskDraft);
            RestoreDraft(hudShelfView,hudDraft);
        }
        if(heldForCheck)UpdateCounters();
        if(manual&&(floating||previewHud))RefreshHud();
    }
    sealed record QuoteBoard(RelicShelf Data,RelicLadder.Line[] Lines,RelicLadder.Line? Top){
        internal int HoldHope {get;init;}
        internal int? Hope {get;init;}
        internal bool Locked {get;init;}
    }
    QuoteBoard QuoteShop(Stall shop)=>QuoteShopFor(run,shop);
    static QuoteBoard QuoteShopFor(Run run,Stall shop){
        var view=LunchCoach.Diagnose(run,LunchCoach.Target(run));
        var data=RelicBridge.View(run,view);
        // A screenshot balance is valid just for this quote. Never write back to the run.
        int? money=shop.Money;
        if(data.Scene.Coins!=money)
            data=new RelicShelf(data.Catalog,data.All,data.Cache,data.Roster,data.Scene with{Coins=money},data.Reserve,
                data.Target,data.Need,data.Full,data.Held.Select(x=>new StoredItem{Id=x.Item.Id,Stacks=x.Stacks,Owners=x.Owners}),data.Missing);
        var offers=shop.Rows.GroupBy(a=>a.Item.id).Where(g=>g.Any(a=>!a.Sold))
            .Select(g=>g.Skip(1).Any()?g.First() with{Price=null,Sold=false}:g.First())
            .Where(a=>data.Item(a.Item.id)!=null)
            .Select(a=>new TeamRelics.Offer(new Owned(data.Item(a.Item.id)!),a.Price)).ToArray();
        var lines=RelicLadder.Rank(data,offers,null,RelicBridge.People,RouteRead.For(run,LunchCoach.Theme));
        var top=shop.Short||shop.ButtonUnknown||!money.HasValue||LunchCoach.ChainLocked(run)?null:lines.FirstOrDefault(l=>MarketMargin.Priority(l)&&
            !data.Has(l.Pick.Entry.Candidate.Item)&&l.Pick.Entry.Price is int price&&price>0&&data.Scene.Coins-price>=data.Reserve&&
            l.Pick.Priority is not (TeamRelics.Tier.Risk or TeamRelics.Tier.Blocked));
        var facts=RelicBridge.Purchasing(run,data);
        return new(data,lines,top){HoldHope=facts.Hard,Hope=facts.Hope,Locked=LunchCoach.ChainLocked(run)};
    }
    static LunchCoach.GateOffer? GateOnShelf(MarketFrame frame,QuoteBoard q){
        if(frame.Loot||frame.Quote.ButtonUnknown||!Catalog.Sami||q.Locked||q.Data.Missing.Length>0)return null;
        int reserve=q.Data.Reserve;
        if(frame.Estimate is {} raw){
            var s=raw with{Cash=frame.Quote.Money,Reserve=reserve};
            if(!s.Valid||s.Short||s.Locked)return null;
            if(MarketMargin.Budget(s) is {} budget)reserve=budget.Floor;
            else if((s.NextPrice.HasValue||s.SecondPrice.HasValue)&&s.RollsLeft!=0)return null;
        }
        return LunchCoach.LoveOnShelf(frame.Owner,frame.Quote,reserve);
    }
    // A missing price is never a zero. Only the user's confirmation about this
    // exact screen, following a shop victory, can enable the comparison.
    static bool CanClaim(Stall s,int theme)=>theme is 3 or 4&&!s.Trading&&!s.ButtonUnknown&&!s.Short&&!s.Detail&&
        s.Rows.Length is >0 and <=64&&s.Rows.Any(a=>!a.Sold)&&
        s.Rows.All(a=>a.Sold||a.Price is null or 0)&&
        s.Rows.Select(a=>a.Item.id).Distinct().Count()==s.Rows.Length;
    static bool SetClaim(MarketFrame frame,Stall current,bool on){
        if(!ReferenceEquals(current,frame.Quote)||frame.Loot==on)return false;
        if(!on){
            frame.Quote=frame.BeforeClear!;frame.BeforeClear=null;
        }else{
            if(!CanClaim(current,LunchCoach.Theme)||frame.Owner.Done||frame.Topic!=Catalog.Topic||
                LunchCoach.ChainLocked(frame.Owner))return false;
            frame.BeforeClear=current;
            frame.Quote=current with{Rows=current.Rows.Select(a=>a.Sold?a:a with{Price=0}).ToArray()};
        }
        return true;
    }
    // Display the opportunity cost of two distinct, unconditional effects. Do not
    // infer deployment limits from roster size or treat a larger limit as a purchase.
    static ShopChoice.Decision SeatNote(MarketFrame frame, QuoteBoard board, ShopChoice.Decision plan)
    {
        var shop=frame.Quote;
        var data=board.Data;
        if(!LunchCoach.Black || data.Scene.Theme!=6 || frame.Topic!=Catalog.Topic || data.Missing.Length!=0 ||
           frame.Paused || frame.Loot || frame.CheckingCash || frame.Estimate!=null || frame.Owner.Done ||
           frame.Owner.Stage!=null || !string.IsNullOrEmpty(LunchCoach.Read(frame.Owner).Target) || LunchCoach.Read(frame.Owner).Stale || board.Locked ||
           shop.Short || shop.ButtonUnknown || shop.Trading || shop.Framed || shop.Detail ||
           shop.TabObscured || shop.CheckLabels || shop.PendingLabels.Length!=0 || shop.BottomMasked!=0 ||
           shop.SellNotice!=null || shop.Confirmation!=null || shop.Mechanic!=null || shop.AwaitingPrices ||
           shop.Money is not int cash || cash!=data.Scene.Coins || board.Hope is not int hope || hope<board.HoldHope ||
           plan.First is not {} first || plan.Second!=null || plan.VoucherReview || plan.Gain!=0 ||
           plan.Remaining!=cash-plan.Price || plan.Remaining<plan.Keep || plan.Keep!=data.Reserve ||
           shop.Rows.Length!=board.Lines.Length || board.Lines.Length is <2 or >12 ||
           shop.Rows.Any(z=>z.Sold||z.Price is not (>0 and <=999)) ||
           shop.Rows.Select(z=>z.Item.id).Distinct().Count()!=shop.Rows.Length ||
           board.Lines.Any(x=>!x.Pick.Entry.Confirmed||x.Pick.Entry.RequiredForGoal||
               !shop.Rows.Any(z=>z.Item.id==x.Pick.Entry.Candidate.Item.Id&&z.Price==x.Pick.Entry.Price)))return plan;
        bool Ordinary(RelicLadder.Line line)=>
            line.Grade==RelicLadder.Band.T2 && line.Pick.Priority==TeamRelics.Tier.Useful && MarketMargin.Priority(line) &&
            !line.GoalReview && !line.ProjectedGrowth && !line.Minor && !line.Promotion && !line.Synergy &&
            !line.Inspect && !line.Rescue && line.Pick.Entry.Candidate is { Stacks:null } c &&
            c.Owners?.Length is not >0 && !data.Has(c.Item) && c.Item.Theme==6 && MarketMargin.Known(c.Item) &&
            line.Pick.Entry.Price is int p && cash-p>=plan.Keep &&
            !ShopChoice.LifeRisk(data,c.Item) && ShopChoice.Loss(data,cash,cash-p)=="";
        // Require the exact reward and the positive global modifiers, without a
        // validator, profession, duration or any other conditional mechanism.
        static bool Stat(Benefit x,string name,decimal v)=>
            x.Parts.Count(p=>p.key=="char_attribute_mul"&&p.blackboard.Length==1&&p.N(name)==v)==1;
        static bool Carry(Benefit x)=>x.Parts.Length==4 &&
            x.Parts.Any(p=>p.key=="immediate_reward"&&p.blackboard.Length==2&&
                p.S("id")=="rogue_6_squad_capacity"&&p.N("count")==3) &&
            Stat(x,"def",.07m)&&Stat(x,"atk",.07m)&&Stat(x,"max_hp",.07m);
        static string Deploy(Benefit x)=>x.Parts.Length==2 &&
            x.Parts.Any(p=>p.key=="level_char_limit_add"&&p.blackboard.Length==1&&p.N("value")==2)
            ? Stat(x,"def",.1m)?"防御":Stat(x,"max_hp",.1m)?"生命上限":"":"";
        if(!Ordinary(first)||first.Pick.Entry.Price!=plan.Price||!Carry(first.Pick.Entry.Candidate.Item))return plan;
        var peers=board.Lines.Where(x=>x!=first && Ordinary(x) && x.Pick.Entry.Price<plan.Price)
            .Select(x=>(item:x.Pick.Entry.Candidate.Item,p:x.Pick.Entry.Price!.Value))
            .Where(x=>Deploy(x.item)!="").OrderBy(x=>x.p).ThenBy(x=>x.item.Id,StringComparer.Ordinal).ToArray();
        if(peers.Length is <1 or >2)return plan;
        string compare=string.Join("、",peers.Select(x=>x.item.Name+"（"+Deploy(x.item)+"+10%，"+x.p+" 锭）"));
        return plan with{Switch="首选加 3 个携带位，不增加同时部署人数。若缺场上位置，可对照"+compare+
            "，各加 2 个部署位。按单件比较，先核对编队上限和关卡限制。"};
    }
    static ShopChoice.Decision MarketDecision(MarketFrame frame,QuoteBoard q){
        if(frame.Loot&&CanClaim(frame.Quote,q.Data.Scene.Theme)&&!q.Locked)
            return ShopChoice.AfterClear(q.Data,q.Lines,q.Hope,q.HoldHope,frame.Owner.Difficulty);
        var raw=frame.Estimate??new MerchantBudget.Shop(q.Data.Scene.Theme,frame.Quote.Money,q.Data.Reserve,Hope:q.Hope);
        var s=raw with{Cash=frame.Quote.Money,Reserve=q.Data.Reserve,Short=frame.Quote.Short||raw.Short,Locked=frame.Quote.ButtonUnknown||q.Locked||raw.Locked};
        return SeatNote(frame,q,ShopChoice.Decide(s,q.HoldHope,frame.LastShop,frame.CanInvest,q.Data,q.Lines));
    }
    static RelicLadder.Line? MarketChoice(MarketFrame frame,QuoteBoard q)=>MarketFirst(frame,q,out _);
    static RelicLadder.Line? MarketFirst(MarketFrame frame,QuoteBoard q,out ShopChoice.Decision? decision){
        decision=frame.Quote.ButtonUnknown||frame.Quote.Detail?null:MarketDecision(frame,q);
        return decision?.First??(frame.Quote.Detail&&!frame.Quote.ButtonUnknown&&!q.Locked&&!frame.Quote.Short?q.Top:null);
    }
    // A partial read can omit other cards, even when every recognised item is sold.
    static string? ShelfReadNotice(Stall shelf,int compared)=>compared!=0?null:
        shelf.Rows.Length>0&&shelf.Rows.All(r=>r.Sold)?"已读藏品均售罄，请核对其余格":"未读到可比较的藏品，请核对货架";
    // A redraw or reopening can reuse the very same frame and quote. A
    // detached control must not regain ownership when this happens.
    sealed record ShelfDraft(MarketFrame Frame,int Index,string? ItemId,string Digits);
    sealed class ShelfHost:Border {
        internal Action? Redraw;
        internal Func<ShelfDraft?>? CaptureEntry;
        internal Action<ShelfDraft>? ResumeEntry;
    }
    static ShelfDraft? CaptureDraft(WeakReference<ShelfHost>? view,MarketFrame frame){
        if(view!=null&&view.TryGetTarget(out var host)&&host.CaptureEntry?.Invoke() is {} saved&&
           ReferenceEquals(frame,saved.Frame))return saved;
        return null;
    }
    static void RestoreDraft(WeakReference<ShelfHost>? view,ShelfDraft? saved){
        if(saved!=null&&view!=null&&view.TryGetTarget(out var host))host.ResumeEntry?.Invoke(saved);
    }
    WeakReference<ShelfHost>? deskShelfView,hudShelfView;
    void ShelfEdited(Border source){
        // Invalidate the peer's older calculations and unfinished editor,
        // even for changes that only affect the funding simulation.
        if(source is not ShelfHost)return;
        if(deskShelfView!=null&&deskShelfView.TryGetTarget(out var desk)&&!ReferenceEquals(source,desk))desk.Redraw?.Invoke();
        if(hudShelfView!=null&&hudShelfView.TryGetTarget(out var hud)&&!ReferenceEquals(source,hud))hud.Redraw?.Invoke();
    }
    UIElement ReviewShop(bool game,MarketFrame active){
        var host=new ShelfHost();
        var owner=new WeakReference<ShelfHost>(host);
        if(game)hudShelfView=owner;else deskShelfView=owner;
        bool Valid()=>(game||!previewHud)&&ReferenceEquals(game?hudShelfView:deskShelfView,owner)&&
            ReferenceEquals(MarketFor(game),active)&&ReferenceEquals(game?hudMarket:deskMarket,active);
        void Exit(){
            if(!Valid())return;
            if(game){hudMarket=null;RefreshHud();}else{deskMarket=null;Nav(2);}
        }
        if(active.Panel.Mechanic is {} parts)return ReviewMechanic(active,parts,Valid,Exit);
        UIElement CheckPrices(Stall shelf){
            var labels=shelf.PendingLabels.Concat(shelf.RedLabels).Concat(shelf.MaskedOffers).ToArray();
            var prices=new System.Windows.Controls.Primitives.UniformGrid{Columns=1};
            prices.SizeChanged+=(_,e)=>{
                int cols=Math.Clamp((int)(e.NewSize.Width/318),1,Math.Clamp(labels.Length,1,3));
                if(prices.Columns!=cols)prices.Columns=cols;
            };
            foreach(var row in labels){
                bool red=shelf.RedLabels.Contains(row);
                var item=row.Item;
                FrameworkElement art;
                if(item.id.StartsWith("rogue_4_",StringComparison.Ordinal)&&item.id.All(c=>char.IsLetterOrDigit(c)||c=='_')&&
                   ImageFor("sarkaz/icons/"+GradeMap.Root(item.id)) is {} icon){
                    var image=new Image{Source=icon,Stretch=Stretch.Uniform,Width=40,Height=40};
                    RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                    art=image;
                }else art=Picture(item.id,item.name,40);
                var label=WrapText(item.name,15,Ink);
                label.VerticalAlignment=VerticalAlignment.Center;
                bool masked=shelf.MaskedOffers.Contains(row);
                string shown=masked?"价格被挡":row.Price is >0?row.Price+" 锭":"价待核";
                var priceText=T(shown,16,red?Red:Amber,true,M(10,0,4));
                var price=V(priceText,
                    T(masked?"滚动后再读":red?"红标 · 仅核价":"仅核价",12,Sub,false,M(10,1,4)));
                var cell=StyleKit.Left(MarginOf(art,M(0,0,9)),Pair(label,price));
                System.Windows.Automation.AutomationProperties.SetName(cell,item.name+"，"+shown+
                    (masked?"，滚动后再读":red?"，红标仅核价":shelf.Framed?"，内嵌画面，仅核价":"，页签待核，仅核价"));
                if(red&&!masked&&row.Price==null&&ReferenceEquals(shelf.RedLabels,active.Panel.RedLabels)){
                    int i=Array.IndexOf(shelf.RedLabels,row);
                    if(i>=0&&active.RedChecks[i] is {} view){
                        priceText.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(RedCheck.Price)){
                            Source=view,Mode=System.Windows.Data.BindingMode.OneWay});
                        cell.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty,
                            new System.Windows.Data.Binding(nameof(RedCheck.Caption)){
                                Source=view,Mode=System.Windows.Data.BindingMode.OneWay});
                    }
                }
                prices.Children.Add(Boxed(cell,Fog,0,8,M(0,0,6,4)));
            }
            if(shelf.OnlyForCheck)
                foreach(var slot in shelf.Rows.Where(a=>a.Sold))
                    prices.Children.Add(Boxed(WrapText("已售罄    "+slot.Item.name,15,Sub),Fog,0,8,M(0,0,6,4)));
            string hint=shelf.Framed?"检测到画面边框。只核对读到的价格和售罄标记，不使用余额或记录成交。要看购买建议，请直接读取游戏窗口。":shelf.TabObscured?"还没看清买卖页签或完整货架。请在游戏里露出页签和标价，停稳后再读。这里只核对标价和售罄标记，不推荐购买，也不记录成交。":
                shelf.RedLabels.Length>0?"红标仅供核价，不参与推荐或整店比较。余额或货架变化后请重新读取。":"";
            if(PendingPriceCheck(active)&&ReferenceEquals(active.Panel,shelf))
                hint="还没确认换货，可能仍是刷新前的商品。这里只核对本帧标价，不推荐购买，也不记录成交。请露出买卖页签和价格，画面停稳一秒后再按 F5。";
            if(shelf.MaskedOffers.Length>0){
                string part=shelf.BottomMasked==0?"「离开」":shelf.BottomMasked<shelf.MaskedOffers.Length?"「离开」和底栏":"底栏";
                hint+=part+"挡住了标价。请在游戏里稍微滚动货架，露出标价后再读。";
            }
            return V(WrapText(hint,14,Amber),Gap(6),prices);
        }
        void CheckPlain(TextBlock caption,int index,string id,string prefix){
            if(!Catalog.Sarkaz||active.Paused||active.Loot||index<0||index>=active.OrdinaryChecks.Length||
               active.Corrected.Contains(id)||active.Panel.Rows[index].Item.id!=id||active.OrdinaryChecks[index] is not {} cue)return;
            caption.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(RedCheck.PlainPrice)){
                Source=cue,Mode=System.Windows.Data.BindingMode.OneWay,
                StringFormat=prefix.Replace("{","{{").Replace("}","}}")+"{0}"});
            caption.ToolTip="待核价仅供对照，不参与比较。请先核对游戏标价，再用「改价」试算。";
        }
        if(WaitingForCash(active)){
            var head=Pair(T("货架待核",18,Ink,true),Named(Pill("返回藏品",Exit,false,true,32),"关闭货架核价"));
            var list=V(WrapText(RefreshPreview+"请露出标价和余额，画面停稳一秒后再按 F5。慢读需连续三次一致，每次相隔不超过 6 秒。仍在等待时，可用「导入截图」单独试算。",14,Sub),Gap(8));
            for(int i=0;i<active.Panel.Rows.Length;i++){
                var slot=active.Panel.Rows[i];
                var prefix=slot.Item.name+"    ";
                var caption=WrapText(prefix+(slot.Sold?"已售罄":slot.Price is int p?p+" 锭":"标价待核"),14,Ink,M(0,6,0,0));
                if(!slot.Sold&&slot.Price==null)CheckPlain(caption,i,slot.Item.id,prefix);
                list.Children.Add(caption);
            }
            if(active.Panel.CheckLabels)list.Children.Add(CheckPrices(active.Panel));
            return Boxed(Area(V(head,Rule(8)),Scroll(list)),"#FC101B22",0,18);
        }
        if(active.Panel.OnlyForCheck){
            string when=active.Paused?"已暂停 · 上次货架":PendingPriceCheck(active)?"刷新待核 · 仅核价":active.Panel.Framed?"内嵌画面 · 仅核价":active.Panel.TabObscured?(active.File?"截图 · 页签待核":"当前货架 · 页签待核"):
                active.Panel.MaskedOffers.Length>0?(active.File?"截图 · 价格被挡":"当前货架 · 价格被挡"):
                active.Panel.Rows.Length>0?(active.File?"截图 · 红标与售罄":"当前货架 · 红标与售罄"):
                active.File?"截图 · 红标":"当前货架 · 只读到红标";
            var head=Pair(T(Skin.Name+"   /   "+when+"  "+active.Seen.ToString("HH:mm:ss"),18,Ink,true),
                Named(Pill("返回藏品",Exit,false,true,32),"关闭货架核价"));
            return Boxed(Area(V(head,Rule(8)),Scroll(V(CheckPrices(active.Panel)))),"#FC101B22",0,18);
        }
        // A desktop pause keeps the last observed panel. Never combine it with fresh inventory,
        // the user's trial edits, or a reward that may since have been received.
        if(active.Paused&&(LunchCoach.Black||Catalog.Sarkaz)){
            var seen=active.CheckingCash?active.Panel with{Money=null}:active.Panel;
            var head=Pair(T(Skin.Name+"   /   已暂停 · 上次货架  "+active.Seen.ToString("HH:mm:ss"),18,Ink,true),
                Named(Pill("返回藏品",Exit,false,true,32),"关闭购物建议"));
            var history=V(WrapText(Catalog.Sarkaz?"这里只保留上次读到的标价和余额。回到游戏重新读取货架后，再查看购买建议。":"仅显示上次窗口读数。未采用试算改价、手填余额或预计收入。恢复读取后以新画面为准。",14,Sub),
                Gap(8),T("上次余额  "+(seen.Money is int visible?visible+" 锭":Catalog.Sarkaz?"待核":"待核 锭"),15,Ink,true));
            if(seen.ButtonUnknown||seen.Short||seen.Detail)
                history.Children.Add(WrapText(seen.ButtonUnknown?"当时未读清购买按钮。":seen.Short?"当时提示余额不足。":"当时处于购买确认页，未判定成交。",13,Amber));
            if(seen.CheckLabels)history.Children.Add(CheckPrices(seen));
            foreach(var row in seen.Rows)
                history.Children.Add(WrapText(row.Item.name+"    "+(row.Sold?"已售罄":row.Price is int price?price+" 锭":"标价待核"),14,Sub,M(0,6,0,0)));
            return Boxed(Area(V(head,Rule(8)),Scroll(history)),"#FC101B22",0,18);
        }
        host.Redraw=Draw;
        void Draw(){
            if(!Valid())return;
            var liveQuote=active.Quote;
            UIElement? pageView=null;
            bool Fresh()=>Valid()&&ReferenceEquals(active.Quote,liveQuote);
            bool Visible()=>Fresh()&&pageView!=null&&ReferenceEquals(host.Child,pageView);
            void Changed(){ShelfEdited(host);Draw();}
            var q=QuoteShop(liveQuote);
            int? cash=q.Data.Scene.Coins;
            int hold=q.Data.Reserve;
            var actual=RelicBridge.Purchasing(run,q.Data);
            var title=H(T(Skin.Name+"   /   "+(liveQuote.Detail?"购买确认":"行商货架"),19,Ink,true),
                T(active.Paused?"已暂停  ·  上次货架  "+active.Seen.ToString("HH:mm:ss"):active.File?"截图试算":"窗口读取",13,active.Paused?Amber:Sub,false,M(15)));
            bool locked=LunchCoach.ChainLocked(run);
            var pickNow=MarketFirst(active,q,out var decision);
            bool verify=liveQuote.ButtonUnknown;
            bool checking=active.CheckingCash&&!active.ManualMoney;
            bool pause=verify||liveQuote.Short||locked;
            bool loot=active.Loot&&!pause;
            bool singleQuote=Catalog.Sarkaz&&liveQuote.Detail;
            var ticket=!pause&&!liveQuote.Detail&&!loot&&decision is {VoucherReview:true} check?check:null;
            var banner=verify?"购买按钮没读清，请先确认能否买入":
                locked?"本战已经锁定，战后再核对":loot?decision!.Reason:decision?.Shared==true?decision.Reason:pickNow!=null?"优先看  "+pickNow.Pick.Entry.Candidate.Item.Name:
                checking?"等待下一帧确认随身锭":ticket!=null?ticket.Reason:q.Top!=null&&decision!=null?decision.Reason:
                liveQuote.Short?"画面提示余额不足，先留钱":ShelfReadNotice(liveQuote,q.Lines.Length) is {} coverage?coverage:
                liveQuote.Trading&&liveQuote.Rows.All(r=>r.Sold||r.Price==null)?"标价尚未读清，请露出完整价签后再读":
                cash==null?"先核对余额":q.Lines.All(l=>l.Pick.Entry.Price==null)?(Catalog.Sui?"先核对标价和币种":"先核对标价"):
                q.Lines.All(l=>q.Data.Has(l.Pick.Entry.Candidate.Item))?"本页藏品已持有":
                q.Lines.All(l=>l.Pick.Entry.Price>cash-hold)?(hold>0?"先留钱，保住预留":"本页商品超出余额"):
                "本页先留钱，核对下一战缺口";
            var gate=locked?null:GateOnShelf(active,q);
            var comparisonGate=gate!=null&&decision!=null?ShopGate(q,gate,decision):null;
            if(comparisonGate is {Prefer:true})banner=comparisonGate.Lead;
            else if(gate is {Saves:true}&&liveQuote.Detail)banner="重构可少一项负面，先比安玛的爱";
            var bar=Pair(WrapText(banner,19,Skin.Accent),T("余额 "+(cash?.ToString()??"待核")+
                "   ·   预留 "+hold+"   ·   可用 "+(cash.HasValue?Math.Max(0,cash.Value-hold).ToString():"待核"),15,Ink,true));
            var head=V(Pair(title,Named(Pill("返回藏品",()=>{if(Visible())Exit();},false,true,32),"关闭购物建议")),Gap(8),bar,Gap(8),
                T(loot?"仅本页按你确认的 0 锭试算。招募另花希望，先核对负面、替换和实战人选。":verify?"只展示商品和标价。请在游戏内核对按钮，再让小刻重读。":singleQuote?"只试算这件商品，尚未判定成交。"+(active.ManualMoney?"使用手填余额。":checking?"正在核对余额。":active.Panel.Money.HasValue?"余额取自画面。":"请先核对余额。"):"按本局队伍和已持有藏品逐件比较。"+(active.ManualMoney?"余额取自手动试算。":checking?"余额确认中，也可手动核对。":active.Panel.Money.HasValue?"余额取自画面。":"余额未读清，点右下角核对。")+"先核对价格，再看整店比较。",13,Sub),Rule(9));
            var list=V();
            if(liveQuote.CheckLabels){list.Children.Add(CheckPrices(liveQuote));list.Children.Add(Rule(9));}
            if(!pause&&(loot||CanClaim(liveQuote,LunchCoach.Theme))){
                void Confirm(){
                    if(!Visible()||LunchCoach.ChainLocked(run))return;
                    if(loot){if(SetClaim(active,liveQuote,false))Changed();return;}
                    UIElement? dialog=null;
                    bool Current()=>Fresh()&&ReferenceEquals(host.Child,dialog)&&!LunchCoach.ChainLocked(run);
                    var actions=H(Named(Pill("返回",()=>{if(Current())Draw();},false,true,32),"降价 · 取消"),
                        Gap(10),Named(Pill("本页已核 0 锭",()=>{if(Current()&&SetClaim(active,liveQuote,true))Changed();},true,true,32),"降价 · 确认"));
                    host.Child=dialog=Boxed(V(T("打完行商战，本页确实全部免费？",18,Ink,true),Gap(12),
                        WrapText("请先确认坎诺特已离开，本页剩余商品全部标价 0。价格没读清或还没打赢，请返回核对。",14,Sub),
                        Gap(8),WrapText("仅比较已读到的藏品。招募券不免希望。不会改余额、背包或后续路线。换页后重新核对。",14,Sub),
                        Gap(15),actions),"#FC101B22",0,20);
                }
                var key=Named(Pill(loot?"恢复标价":"战后 0 锭",Confirm,loot,true,32),"商店 · 降价");
                list.Children.Add(Pair(WrapText(loot?"确认坎诺特离开后，规划路线时把后续行商当作空店。":"已打赢行商且商品全免，才按战后价格比较。",13,Skin.Second),key));
                list.Children.Add(Gap(6));
            }
            if(ticket!=null){
                var route=WrapText(ticket.Detail+" "+ticket.Switch,14,Skin.Second,M(0,0,0,8));
                route.Uid="商店 · 同店券";list.Children.Add(route);
            }
            if(loot&&decision is {First:not null} order){
                var guide=WrapText(order.Detail+" "+order.Switch,14,Skin.Second,M(0,0,0,8));
                guide.Uid="降价 · 领用顺序";list.Children.Add(guide);
            }
            if(gate!=null){
                var note=WrapText("四结局    /    "+gate.Advice+"  不含其他购物与途中支出。",14,comparisonGate?.Prefer==true?Skin.Accent:Skin.Second,M(0,0,0,6));
                note.Uid="重构 · 单买";list.Children.Add(note);
                if(comparisonGate is {Detail.Length:>0}){
                    var both=WrapText(comparisonGate.Detail+" 只按现钱，不预支收入。",14,Skin.Second,M(0,0,0,6));
                    both.Uid="重构 · 合付";list.Children.Add(both);
                }
            }
            host.CaptureEntry=null;
            host.ResumeEntry=draft=>{
                if(!Visible()||!ReferenceEquals(active,draft.Frame)||active.File||active.Paused||active.Loot)return;
                int i=draft.Index;
                if(i>=0&&(i>=liveQuote.Rows.Length||liveQuote.Rows[i].Sold||liveQuote.Rows[i].Item.id!=draft.ItemId))return;
                Edit(i,draft.Digits);
            };
            void Edit(int index,string initial=""){
                if(!Visible()||active.Loot)return;
                UIElement? editor=null;
                bool Editing()=>Fresh()&&editor!=null&&ReferenceEquals(host.Child,editor);
                bool wallet=index<0;
                var slot=wallet?null:liveQuote.Rows[index];
                string digits=initial;
                host.CaptureEntry=()=>Editing()?new ShelfDraft(active,index,slot?.Item.id,digits):null;
                var label=T(digits==""?"请点数字":digits+" 锭",24,Ink,true);
                var keypad=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Width=342};
                foreach(var n in new[]{"1","2","3","4","5","6","7","8","9","退格","0","完成"}){
                    var key=Named(Pill(n,()=>{
                        if(!Editing())return;
                        if(n=="完成"){
                            if(!int.TryParse(digits,out var val)||!wallet&&val==0){label.Text="请核对数字";return;}
                            // A manual estimate cannot overrule an explicit insufficient-funds dialog.
                            if(wallet){active.ManualMoney=true;active.Quote=active.Quote with{Money=val};}
                            else{
                                active.Corrected.Add(slot!.Item.id);
                                active.Quote=active.Quote with{Rows=active.Quote.Rows.Select((r,i)=>i==index?r with{Price=val}:r).ToArray()};
                            }
                            Changed();return;
                        }
                        if(n=="退格"){if(digits!="")digits=digits[..^1];}
                        else if(digits.Length<(wallet?4:3))digits=digits=="0"?n:digits+n;
                        label.Text=digits==""?"请点数字":digits+" 锭";
                    },n=="完成",true,42),"试算 "+n);key.Margin=M(3);keypad.Children.Add(key);
                }
                host.Child=editor=Boxed(V(Pair(T(wallet?"核对本次余额":slot!.Item.name+" · 核对标价",20,Ink,true),Pill("取消",()=>{if(Editing())Draw();},false,true,30)),
                    Gap(15),label,Gap(12),keypad,Gap(12),T("仅本次试算。货架变化后按新画面重新比较。",13,Sub)),"#FC101B22",0,20);
            }
            foreach(var line in q.Lines.OrderByDescending(l=>loot&&l==pickNow)){
                var pick=line.Pick;var offer=pick.Entry;var item=offer.Candidate.Item;
                int index=Array.FindIndex(liveQuote.Rows,x=>x.Item.id==item.Id);
                bool focus=line==pickNow||decision?.Includes(line)==true;
                string sign=verify?"待核":focus&&loot?"领用顺序":focus?(comparisonGate?.Prefer==true?"常规比较 · ":decision?.Shared==true?"任选一件 · ":"优先 · ")+line.Label:pause?"暂缓":line.Label;
                var color=focus?Skin.Accent:pause||line.Grade is RelicLadder.Band.Blocked or RelicLadder.Band.Risk?Amber:Ink;
                var names=pick.People.Where(z=>z.Contributes).Select(z=>z.Name).Distinct().Take(5).ToArray();
                var notes=names.Where(n=>!line.Reason.Contains(" · "+n+" ")).ToArray();
                var why=verify?"未确认能否购买，改价和试算余额都不会解除提示。":liveQuote.Short?"画面提示余额不足，等刷新后再核对":locked?"本战已锁定，战后再看":line.Reason;
                if(!pause&&!loot&&!active.Paused&&ForestExchange.ReceiptForecast(run,q.Data,offer) is {Length:>0} rewardNote)
                    why+=" "+rewardNote;
                if(!pause&&notes.Length>0)why+=(notes.Length<names.Length?"  ·  还可受益  ":"  ·  受益  ")+string.Join("、",notes);
                string after=!pause&&!loot&&cash.HasValue&&offer.Price is {} cost&&cash>=cost&&!q.Data.Has(item)?"    付款后余 "+(cash-cost)+" 锭":"";
                var text=V(WrapText(sign+"     "+item.Name+"     "+(loot?"已核 ":active.Corrected.Contains(item.Id)?"手填 ":"")+(offer.Price is {} p?p+" 锭":"标价待核")+after,16,color),
                    WrapText(why,13,Sub));
                if(!pause&&!loot&&offer.Price==null&&text.Children[0] is TextBlock caption)
                    CheckPlain(caption,index,item.Id,sign+"     "+item.Name+"     ");
                if(!pause&&!verify&&names.Length>0&&!q.Data.Has(item)){
                    var whyLine=text.Children[1];text.Children.RemoveAt(1);
                    text.Children.Add(PickArt.People(names,whyLine));
                }
                if(!pause&&!q.Data.Has(item)&&LunchCoach.WishPurchase(run,cash,offer.Price,item.Id) is {Length:>0} change){
                    var wish=WrapText(change,13,Skin.Second,M(0,3,0,0));wish.Uid="美愿 · 购后 "+item.Id;
                    text.Children.Add(wish);
                }
                if(!pause&&LunchCoach.LookAhead(q.Data,offer) is {Length:>0} preview){
                    var explain=WrapText(preview,13,Skin.Second,M(0,3,0,0));
                    explain.Uid="商店 · 首放 "+item.Id;text.Children.Add(explain);
                }
                string facts=pause?"":MarketMargin.Card(q.Data,offer,actual,active.Estimate?.Echo??0);
                if(facts!=""){
                    var note=WrapText(facts,13,Skin.Second,M(0,3,0,0));note.Uid="商店 · 条件 "+item.Id;
                    text.Children.Add(note);
                }
                var card=Pair(StyleKit.Left(MarginOf(PickArt.Relic(item,52),M(0,0,12)),text),
                    H(active.Loot?(FrameworkElement)new Border():Named(Pill("改价",()=>Edit(index),false,true,30),"试算标价 "+item.Name),
                    Named(Pill("详情",()=>{if(Visible())OpenRelic(game,item);},false,true,30),"商品详情 "+item.Name)));
                list.Children.Add(Boxed(card,focus?"#193946":Fog,0,10));list.Children.Add(Gap(5));
            }
            foreach(var a in liveQuote.Rows.Where(x=>x.Sold))list.Children.Add(T("已售罄    "+a.Item.name,15,Sub,true));
            var plan=Named(Pill("刷新与取锭",()=>{if(Visible())PlanShelf(host,active,QuoteShop(liveQuote),Valid,Draw);},false,true,32),"商店 · 筹款");
            plan.ToolTip="确认本店还有几次刷新和取款。未到账存款不算作随身余额。";
            var buttons=H(plan,new Border{Width=6},Named(Pill("核对余额",()=>Edit(-1),false,true,32),"核对试算余额"));
            if(active.Loot)buttons.Children.Clear();
            if(!pause&&!liveQuote.Detail){
                var basket=Named(Pill("整店比较",()=>{
                    if(Visible()&&!LunchCoach.ChainLocked(run))
                        CompareShelf(host,active,Valid,Draw);
                },true,true,32),"商店 · 整店比较");
                basket.Margin=M(0,0,6,0);buttons.Children.Insert(0,basket);
            }
            var foot=Pair(WrapText(loot?"拿一件后重读。后续行商不预支。":verify?"等按钮可辨后再比价。":singleQuote?"想比较整店，先回到游戏货架再读一次。":"逐件看实价，整店比取舍。只试算。",13,Sub),buttons);
            host.Child=pageView=Boxed(Area(head,Scroll(list),V(Rule(8),foot)),"#FC101B22",0,18);
        }
        Draw();return host;
    }
}
