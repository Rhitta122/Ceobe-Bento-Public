using Bento.Strategy;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    // Edited values belong only to this shelf. Compare new captures to the unedited Panel.
    sealed record MarketFrame(Run Owner,string Topic,Stall Panel,bool File){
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
    void ClearMarket(){market=hudMarket=deskMarket=null;}
    void ExpireMarket(){
        if(market==null)return;
        ClearMarket();RedrawMarket();
    }
    void ClearLiveMarket(){if(market is {File:false})ExpireMarket();}
    // A switch to the desktop pauses capture. Only the desk can review the
    // last dated quote. Returning to the game always requires a fresh read.
    void PauseMarket(){
        if(LiveMarket is not {File:false} seen)return;
        market=seen with{Paused=true};
        hudMarket=null;
        if(ReferenceEquals(deskMarket,seen))deskMarket=market;
        if(currentPage==2&&deskHeld==null&&!previewHud)Nav(2);
    }
    void ResumeMarket(){
        if(market is {Paused:true})ExpireMarket();
    }
    UIElement? PanelForBag(bool game){
        if((game?hudHeld:deskHeld) is {} held&&InThisRun(held))return ReviewHeld(game,held);
        if((game?hudMarket:deskMarket) is {} frame&&ReferenceEquals(frame,MarketFor(game)))return ReviewShop(game,frame);
        return null;
    }
    Button? BagShortcut(bool game){
        if(MarketFor(game) is {} active){
            var key=Named(Pill((active.Paused?"上次货架 ":"购买建议 ")+active.Panel.Rows.Length,
                ()=>OpenMarket(game,active),true,true,30),"核对商店藏品");
            key.ToolTip=(active.Paused?"已暂停，来自上次窗口读取":active.File?"截图试算":"窗口读取")+
                "  "+active.Seen.ToString("HH:mm:ss")+"  ·  单件与整店比较";
            return key;
        }
        if(PendingHeld is not {} seen)return null;
        var check=Named(Pill("核对持有 "+seen.Sheet.Items.Length,()=>OpenHeld(game,seen),true,true,30),"核对本页藏品");
        check.ToolTip="上次识别的持有页  "+seen.Seen.ToString("HH:mm:ss")+"  ·  确认后补入";
        return check;
    }
    FrameworkElement MarketLegend(Border normal,MarketFrame frame){
        if(frame.File||hudHeld!=null)return normal;
        var caption=frame.Quote.ButtonUnknown?"核对购买按钮  ›":"行商  "+frame.Panel.Rows.Length+" 件  ·  买什么  ›";
        if(hudMarket==null){
            var board=QuoteShop(frame.Quote);
            var pick=MarketChoice(frame,board);
            if(frame.Loot&&!board.Locked)caption=pick==null?"战后 0 锭  ·  核对  ›":"战后先看  "+pick.Pick.Entry.Candidate.Item.Name+"  ›";
            else if(GateOnShelf(frame,board) is {Saves:true})caption="重构减负  ·  比价  ›";
            else if(pick!=null){
                var name=pick.Pick.Entry.Candidate.Item.Name;
                if(name.Length<=10)caption="优先看  "+name+"  ›";
            }
        }
        var btn=Named(B(caption,()=>OpenMarket(true,frame),Skin.Accent,Bg,36,null,6),
            "查看购买建议","根据已记录队伍、已持有藏品和本局预算比较。只试算。");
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
    }
    void ReceiveMarket(Reading input,Stall shelf,bool manual,bool file){
        bool same=!manual&&!file&&LiveMarket is {File:false} old&&old.Panel.Key==shelf.Key;
        live=null;lastFrameIsGame=!file;reading=input;lastImage=null;autoPrev="";
        if(!same){
            market=new MarketFrame(run,Catalog.Topic,shelf,file);
            if(hudMarket!=null)hudMarket=file?null:market;
            if(deskMarket!=null)deskMarket=market;
        }
        else market!.Seen=DateTime.Now;
        hudMessage=input.Message;Say(input.Message);
        if(manual){deskHeld=null;OpenMarket(false,market!);}
        if(!same&&!manual)RedrawMarket();
        if(manual&&(floating||previewHud))RefreshHud();
    }
    sealed record QuoteBoard(RelicShelf Data,RelicLadder.Line[] Lines,RelicLadder.Line? Top){
        internal int HoldHope {get;init;}
        internal int? Hope {get;init;}
        internal bool Locked {get;init;}
    }
    QuoteBoard QuoteShop(Stall shop){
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
    static bool CanClaim(Stall s,int theme)=>theme is 3 or 4&&!s.ButtonUnknown&&!s.Short&&!s.Detail&&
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
    static ShopChoice.Decision MarketDecision(MarketFrame frame,QuoteBoard q){
        if(frame.Loot&&CanClaim(frame.Quote,q.Data.Scene.Theme)&&!q.Locked)
            return ShopChoice.AfterClear(q.Data,q.Lines,q.Hope,q.HoldHope,frame.Owner.Difficulty);
        var raw=frame.Estimate??new MerchantBudget.Shop(q.Data.Scene.Theme,frame.Quote.Money,q.Data.Reserve,Hope:q.Hope);
        var s=raw with{Cash=frame.Quote.Money,Reserve=q.Data.Reserve,Short=frame.Quote.Short||raw.Short,Locked=frame.Quote.ButtonUnknown||q.Locked||raw.Locked};
        return ShopChoice.Decide(s,q.HoldHope,frame.LastShop,frame.CanInvest,q.Data,q.Lines);
    }
    static RelicLadder.Line? MarketChoice(MarketFrame frame,QuoteBoard q)=>
        frame.Quote.ButtonUnknown?null:frame.Quote.Detail?(q.Locked||frame.Quote.Short?null:q.Top):MarketDecision(frame,q).First;
    UIElement ReviewShop(bool game,MarketFrame active){
        bool Valid()=>ReferenceEquals(MarketFor(game),active)&&ReferenceEquals(game?hudMarket:deskMarket,active);
        void Exit(){
            if(!Valid())return;
            if(game){hudMarket=null;RefreshHud();}else{deskMarket=null;Nav(2);}
        }
        Border host=new();
        void Draw(){
            var liveQuote=active.Quote;
            var q=QuoteShop(liveQuote);
            int? cash=q.Data.Scene.Coins;
            int hold=q.Data.Reserve;
            var actual=RelicBridge.Purchasing(run,q.Data);
            var title=H(T(Skin.Name+"   /   "+(liveQuote.Detail?"购买确认":"行商货架"),19,Ink,true),
                T(active.Paused?"已暂停  ·  上次货架  "+active.Seen.ToString("HH:mm:ss"):active.File?"截图试算":"窗口读取",13,active.Paused?Amber:Sub,false,M(15)));
            bool locked=LunchCoach.ChainLocked(run);
            var pickNow=MarketChoice(active,q);
            bool verify=liveQuote.ButtonUnknown;
            bool pause=verify||liveQuote.Short||locked;
            bool loot=active.Loot&&!pause;
            var ticket=!pause&&!liveQuote.Detail&&!loot&&MarketDecision(active,q) is {VoucherReview:true} check?check:null;
            var banner=verify?"购买按钮没读清，请先确认能否买入":
                locked?"本战已经锁定，战后再核对":loot?MarketDecision(active,q).Reason:pickNow!=null?"优先看  "+pickNow.Pick.Entry.Candidate.Item.Name:
                ticket!=null?ticket.Reason:q.Top!=null&&!liveQuote.Detail?MarketDecision(active,q).Reason:
                liveQuote.Short?"画面提示余额不足，先留钱":q.Lines.Length==0?"本页商品已售罄":
                cash==null?"先核对余额":q.Lines.All(l=>l.Pick.Entry.Price==null)?(Catalog.Sui?"先核对标价和币种":"先核对标价"):
                q.Lines.All(l=>q.Data.Has(l.Pick.Entry.Candidate.Item))?"本页藏品已持有":
                q.Lines.All(l=>l.Pick.Entry.Price>cash-hold)?(hold>0?"先留钱，保住预留":"本页商品超出余额"):
                "本页先留钱，核对下一战缺口";
            var gate=locked?null:GateOnShelf(active,q);
            if(gate is {Saves:true})banner="重构可少一项负面，先比安玛的爱";
            var bar=Pair(WrapText(banner,19,Skin.Accent),T("余额 "+(cash?.ToString()??"待核")+
                "   ·   预留 "+hold+"   ·   可用 "+(cash.HasValue?Math.Max(0,cash.Value-hold).ToString():"待核"),15,Ink,true));
            var head=V(Pair(title,Named(Pill("返回藏品",Exit,false,true,32),"关闭购物建议")),Gap(8),bar,Gap(8),
                T(loot?"仅本页按你确认的 0 锭试算。招募另花希望，先核对负面、替换和实战人选。":verify?"只展示商品和标价。请在游戏内核对按钮，再让小刻重读。":"按本局队伍和已持有藏品逐件比较。"+(active.ManualMoney?"余额取自手动试算。":active.Panel.Money.HasValue?"余额取自画面。":"余额未读清，点右下角核对。")+"先核对价格，再看整店比较。",13,Sub),Rule(9));
            var list=V();
            if(!pause&&(loot||CanClaim(liveQuote,LunchCoach.Theme))){
                bool Current()=>Valid()&&ReferenceEquals(liveQuote,active.Quote)&&!LunchCoach.ChainLocked(run);
                void Change(bool on){if(Current()&&SetClaim(active,liveQuote,on))Draw();}
                void Confirm(){
                    if(!Current())return;
                    if(loot){Change(false);return;}
                    var actions=H(Named(Pill("返回",()=>{if(Current())Draw();},false,true,32),"降价 · 取消"),
                        Gap(10),Named(Pill("本页已核 0 锭",()=>Change(true),true,true,32),"降价 · 确认"));
                    host.Child=Boxed(V(T("打完行商战，本页确实全部免费？",18,Ink,true),Gap(12),
                        WrapText("请先确认坎诺特已离开，本页剩余商品全部标价 0。价格没读清或还没打赢，请返回核对。",14,Sub),
                        Gap(8),WrapText("仅比较已读到的藏品。招募券不免希望。不会改余额、背包或后续路线。换页后重新核对。",14,Sub),
                        Gap(15),actions),"#FC101B22",0,20);
                }
                var key=Named(Pill(loot?"恢复标价":"战后 0 锭",Confirm,loot,true,32),"商店 · 降价");
                list.Children.Add(Pair(WrapText(loot?"确认坎诺特离开后，规划路线时把后续行商当作空店。":"已打赢行商且商品全免，才按战后价格比较。",13,Skin.Second),key));
                list.Children.Add(Gap(6));
            }
            if(ticket!=null&&gate is not {Saves:true}){
                var route=WrapText(ticket.Detail+" "+ticket.Switch,14,Skin.Second,M(0,0,0,8));
                route.Uid="商店 · 同店券";list.Children.Add(route);
            }
            if(loot&&MarketDecision(active,q) is {First:not null} order){
                var guide=WrapText(order.Detail+" "+order.Switch,14,Skin.Second,M(0,0,0,8));
                guide.Uid="降价 · 领用顺序";list.Children.Add(guide);
            }
            if(gate!=null){
                var note=WrapText("四结局    /    "+gate.Advice+"  不含其他购物与途中支出。",14,gate.Saves?Skin.Accent:Skin.Second,M(0,0,0,6));
                note.Uid="重构 · 单买";list.Children.Add(note);
            }
            void Edit(int index){
                if(!Valid()||active.Loot)return;
                bool wallet=index<0;
                var slot=wallet?null:liveQuote.Rows[index];
                string digits="";
                var label=T("请点数字",24,Ink,true);
                var keypad=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Width=342};
                foreach(var n in new[]{"1","2","3","4","5","6","7","8","9","退格","0","完成"}){
                    var key=Named(Pill(n,()=>{
                        if(!Valid())return;
                        if(n=="完成"){
                            if(!int.TryParse(digits,out var val)||!wallet&&val==0){label.Text="请核对数字";return;}
                            // A manual estimate cannot overrule an explicit insufficient-funds dialog.
                            if(wallet){active.ManualMoney=true;active.Quote=active.Quote with{Money=val};}
                            else{
                                active.Corrected.Add(slot!.Item.id);
                                active.Quote=active.Quote with{Rows=active.Quote.Rows.Select((r,i)=>i==index?r with{Price=val}:r).ToArray()};
                            }
                            Draw();return;
                        }
                        if(n=="退格"){if(digits!="")digits=digits[..^1];}
                        else if(digits.Length<(wallet?4:3))digits=digits=="0"?n:digits+n;
                        label.Text=digits==""?"请点数字":digits+" 锭";
                    },n=="完成",true,42),"试算 "+n);key.Margin=M(3);keypad.Children.Add(key);
                }
                host.Child=Boxed(V(Pair(T(wallet?"核对本次余额":slot!.Item.name+" · 核对标价",20,Ink,true),Pill("取消",Draw,false,true,30)),
                    Gap(15),label,Gap(12),keypad,Gap(12),T("仅本次试算。货架变化后按新画面重新比较。",13,Sub)),"#FC101B22",0,20);
            }
            foreach(var line in q.Lines.OrderByDescending(l=>loot&&l==pickNow)){
                var pick=line.Pick;var offer=pick.Entry;var item=offer.Candidate.Item;
                int index=Array.FindIndex(liveQuote.Rows,x=>x.Item.id==item.Id);
                bool focus=line==pickNow;
                string sign=verify?"待核":focus&&loot?"领用顺序":focus?(gate is {Saves:true}?"常规比较 · ":"优先 · ")+line.Label:pause?"暂缓":line.Label;
                var color=focus?Skin.Accent:pause||line.Grade is RelicLadder.Band.Blocked or RelicLadder.Band.Risk?Amber:Ink;
                var names=pick.People.Where(z=>z.Contributes).Select(z=>z.Name).Distinct().Take(5).ToArray();
                var notes=names.Where(n=>!line.Reason.Contains(" · "+n+" ")).ToArray();
                var why=verify?"未确认能否购买，改价和试算余额都不会解除提示。":liveQuote.Short?"画面提示余额不足，等刷新后再核对":locked?"本战已锁定，战后再看":line.Reason;
                if(!pause&&notes.Length>0)why+=(notes.Length<names.Length?"  ·  还可受益  ":"  ·  受益  ")+string.Join("、",notes);
                string after=!pause&&!loot&&cash.HasValue&&offer.Price is {} cost&&cash>=cost&&!q.Data.Has(item)?"    付款后余 "+(cash-cost)+" 锭":"";
                var text=V(WrapText(sign+"     "+item.Name+"     "+(loot?"已核 ":active.Corrected.Contains(item.Id)?"手填 ":"")+(offer.Price is {} p?p+" 锭":"标价待核")+after,16,color),
                    WrapText(why,13,Sub));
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
                    Named(Pill("详情",()=>{if(Valid())OpenRelic(game,item);},false,true,30),"商品详情 "+item.Name)));
                list.Children.Add(Boxed(card,focus?"#193946":Fog,0,10));list.Children.Add(Gap(5));
            }
            foreach(var a in liveQuote.Rows.Where(x=>x.Sold))list.Children.Add(T("已售罄    "+a.Item.name,15,Sub,true));
            var plan=Named(Pill("刷新与取锭",()=>{if(Valid())PlanShelf(host,active,q,Valid,Draw);},false,true,32),"商店 · 筹款");
            plan.ToolTip="确认本店还有几次刷新和取款。未到账存款不算作随身余额。";
            var buttons=H(plan,new Border{Width=6},Named(Pill("核对余额",()=>Edit(-1),false,true,32),"核对试算余额"));
            if(active.Loot)buttons.Children.Clear();
            if(!pause&&!liveQuote.Detail){
                var basket=Named(Pill("整店比较",()=>{
                    if(Valid()&&ReferenceEquals(active.Quote,liveQuote)&&!LunchCoach.ChainLocked(run))
                        CompareShelf(host,active,Valid,Draw);
                },true,true,32),"商店 · 整店比较");
                basket.Margin=M(0,0,6,0);buttons.Children.Insert(0,basket);
            }
            var foot=Pair(WrapText(loot?"拿一件后重读。后续行商不预支。":verify?"等按钮可辨后再比价。":"逐件看实价，整店比取舍。只试算。",13,Sub),buttons);
            host.Child=Boxed(Area(head,Scroll(list),V(Rule(8),foot)),"#FC101B22",0,18);
        }
        Draw();return host;
    }
}
