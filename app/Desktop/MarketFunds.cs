// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using static Tide.V2;
using MB=Bento.Strategy.MerchantBudget;
namespace Tide;
public sealed partial class Shell
{
    static string BillText(MB.Trial trial)
    {
        string unit=trial.Currency==MB.Unit.Ticket?" 票":" 锭";
        if(!trial.Meets)return (trial.Need>0?"缺 "+trial.Need+unit+"，":"")+trial.Reason;
        if(trial.Extra)return "额外免票，本次不扣普通刷新次数";
        if(trial.UsesBank)return (trial.Received>trial.Count?"取 "+trial.Count+" 次，实收 "+trial.Received:"需取 "+trial.Received)+" 锭，扣存款 "+trial.Debited+"，存款余 "+trial.Balance+
            "，本店剩余额度 "+trial.Left+" 次。付后余 "+trial.Final+" 锭";
        if(trial.Price==0)return "本次免费";
        return "花 "+trial.Price+unit+"，付后余 "+trial.Final+unit;
    }
    static string RollRule(int theme)=>theme switch{
        3=>"表达规则解锁后，本店可免费刷新 1 次。",
        4=>"固化 §1 解锁后，本店可免费刷新 1 次。§3 将取款上限提至 20 次，§5 每次最多扣 7。",
        5=>"《绸缎篇》解锁后普通刷新 3 次。难度 0–11 依次花 1、2、3 票，12–18 花 2、3、4 票。取锭不能补票。",
        _=>"脊髓解锁后，本店最多刷 4 次。通常首刷 4 锭，之后每刷贵 4。保密等级 16 起再加 4，以本次标价为准。"
    };
    static string JointText(MB.Shop shop,MB.Trial first,MB.Trial? next)
    {
        if(!first.Meets||next is not {} b||shop.RollsLeft is not >0)return "";
        if(!b.Meets)return "再刷  ·  "+BillText(b);
        if(b.Currency==MB.Unit.Ticket||b.Price==0)return "再刷  ·  "+BillText(b);
        int coins=first.Received+b.Received;
        int debit=(first.Debited??0)+(b.Debited??0);
        return "买后再刷"+(coins>0?"合计需取 "+coins+" 锭，扣存款 "+debit:"")+"，身上余 "+b.Final+" 锭";
    }
    // Keep the original Pair and the shop decision independent of the unconfirmed reward.
    // If the receipt were confirmed, the refresh could require a different withdrawal.
    static string RevealReceiptText(MB.Shop s,MB.Trial buy,int amount,bool cup){
        if(s.Theme!=6||!s.Valid||s.Locked||s.Short||!buy.Meets||buy.Price is not (>0)||
           buy.Final is not int paid||amount is <1 or >999)return "";
        int net=paid+amount;
        string note=(buy.UsesBank?$"若已确认取出 {buy.Received} 锭，":"")+$"先付足标价，付款后余 {paid} 锭。";
        if(net>999)return note+"到账后余额待核，暂不推算刷新。";
        note+=$"若确认到账 {amount} 锭，预计有 {net} 锭。";
        if(cup)note+=$"到账后金酒单件攻速 +{MB.Cup(net)}。";
        var credited=s with{Cash=net,Bank=s.Bank-(buy.Debited??0),Used=s.Used+buy.Count,Series=s.Series+buy.Count};
        var next=MB.Roll(credited);
        if(next is {Meets:true,Currency:MB.Unit.Coin,Price:>0,Final:int left}){
            note+=$"若到账后仍可按 {next.Price} 锭刷新，"+
                (next.UsesBank?BillText(next):$"刷后余 {left} 锭")+"。";
            if(cup)note+=$"此时金酒单件攻速 +{MB.Cup(left)}。";
        }
        return note+"实收后重读，本次预算不预支。";
    }
    void PlanShelf(Border host,MarketFrame active,QuoteBoard q,Func<bool> valid,Action close)
    {
        if(!valid()||active.Paused&&LunchCoach.Black)return;
        var topic=LunchCoach.Theme;
        var quoted=active.Quote;
        int hard=LunchCoach.Read(run).ReserveHope;
        string panel=Skin.Canvas;
        ScrollViewer? lhs=null,rhs=null;
        double left=0,right=0;
        void Remember(){
            if(lhs!=null)left=lhs.VerticalOffset;
            if(rhs!=null)right=rhs.VerticalOffset;
            lhs=rhs=null;
        }
        bool Alive()=>valid()&&ReferenceEquals(active.Quote,quoted)&&topic==LunchCoach.Theme;
        bool knownCup=q.Data.Held.Any(x=>x.Item.Name=="金酒之杯");
        bool mark=MarketMargin.HasMark(q.Data);
        var actual=RelicBridge.Purchasing(run,q.Data);
        var current=active.Estimate??new MB.Shop(topic,quoted.Money,q.Data.Reserve,
            Short:quoted.Short,Locked:LunchCoach.ChainLocked(run),Hope:actual.Hope,GardenTier:topic==5?MB.GardenPriceBand(run.Difficulty):null);
        current=current with{Cash=quoted.Money,Reserve=q.Data.Reserve,Short=quoted.Short,Locked=LunchCoach.ChainLocked(run)};
        bool Locked()=>!Alive()||LunchCoach.ChainLocked(run)||quoted is not {Short:false,Detail:false,ButtonUnknown:false};
        void Show(){
            if(!Alive()||quoted==null)return;
            UIElement? sheet=null;
            bool Here()=>Alive()&&sheet!=null&&ReferenceEquals(host.Child,sheet);
            bool Blocked()=>Locked()||!Here();
            void Set(MB.Shop next){
                if(Blocked())return;
                Remember();
                active.Estimate=current=next;
                ShelfEdited(host);
                Show();
            }
            void Enter(string name,int? start,Action<int> apply){
                if(Blocked())return;
                Remember();
                UIElement? editor=null;
                bool InEditor()=>Alive()&&editor!=null&&ReferenceEquals(host.Child,editor);
                string num="";
                var top=T(start.HasValue?"现值 "+start.Value:"点数字填写",20,Ink,true);
                var pad=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Width=321};
                foreach(var digit in new[]{"1","2","3","4","5","6","7","8","9","退格","0","确认"}){
                    var key=Named(Pill(digit,()=>{
                        if(!InEditor()||Locked())return;
                        if(digit=="确认"){
                            if(int.TryParse(num,out var z)){
                                // This confirmed editor is now the owner of the update.
                                sheet=editor;
                                apply(z);
                            }
                            else top.Text="先填新值。取消可保留原值。";
                            return;
                        }
                        if(digit=="退格")num=num.Length==0?"":num[..^1];else if(num.Length<4)num+=digit;
                        top.Text=num.Length==0?"点数字填写":num;
                    },digit=="确认",true,34),"筹款 · "+digit);
                    key.Margin=M(3);pad.Children.Add(key);
                }
                host.Child=editor=Boxed(Area(Pair(T(name+"   /   仅本次试算",17,Ink,true),
                    Named(Pill("取消",()=>{if(InEditor())Show();},false,true,30),"筹款 · 取消")),Scroll(V(top,Gap(10),pad))),panel,0,16);
            }
            var s=current;
            var page=V();
            string text=active.Paused?"已暂停 · 上次货架":active.File?"截图试算":"货架试算";
            var back=Named(Pill("回到商品",()=>{if(Here())close();},true,true,32),"筹款 · 返回");
            var title=Pair(T(Skin.Name+"   /   刷新与取锭",18,Ink,true),back);
            void Note(string info,string tone=Sub,string tag=""){
                var label=WrapText(info,13,tone,M(0,2,0,6));if(tag!="")label.Uid="筹款 · "+tag;page.Children.Add(label);
            }
            Note(text+"   ·   "+active.Seen.ToString("HH:mm:ss")+"   /   随身 "+(s.Cash?.ToString()??"待核")+" 锭   /   保留 "+s.Reserve+" 锭",Skin.Accent);
            if(Locked()){
                Note("先回到仍可操作的行商货架。购买确认、余额不足或战前锁定时不估可买项。",Amber,"暂缓");
                host.Child=sheet=Boxed(Area(title,Scroll(page)),panel,0,16);return;
            }
            void Add(Button btn,WrapPanel dock,string name){btn.Margin=M(0,0,6,4);dock.Children.Add(Named(btn,"筹款 · "+name));}
            void Num(string label,int? amount,WrapPanel dock,Action<int> set){
                Add(Pill(label+" "+(amount?.ToString()??"待核"),()=>Enter(label,amount,set),false,true,32),dock,label);
            }
            void Drop(string label,int? val,int limit,WrapPanel dock,Action<int?> set){
                if(testing&&example)fundSelect[label]=set;
                var choices=new[]{label+" 待核"}.Concat(Enumerable.Range(0,limit+1).Select(z=>label+" "+z)).ToArray();
                var button=Pick(choices[val+1??0],choices,i=>set(i==0?null:i-1),118);
                Add(button,dock,label);
            }
            page.Children.Add(T("01    /    先核对取款条件",14,Ink,true,M(0,3,0,6)));
            var bank=new WrapPanel();
            Num("存款",s.Bank,bank,x=>Set(s with{Bank=x}));
            Num("保底存款",s.Saved,bank,x=>Set(s with{Saved=x}));
            if(topic==4){
                int?[] levels={null,0,3,5};
                string[] labels={"固化待核","基础额度","已开 §3","已开 §5"};
                if(testing&&example)fundSelect["固化"]=Solid;
                void Solid(int? level)=>Set(s with{Fixed=level,Used=null,Series=null,On=false});
                Add(Pick(labels[Array.IndexOf(levels,s.Fixed)],labels,i=>Solid(levels[i]),122),bank,"固化");
            }
            Drop("已取",s.Used,s.Max,bank,x=>Set(s with{Used=x,On=x.HasValue,Series=null,DoubleDraw=s.DoubleDraw&&x.HasValue}));
            if(topic==3){
                string[] labels={"普通节点","已核憧憬","已核憧憬协语"};
                if(testing&&example)fundSelect["憧憬"]=x=>SetEcho(x??0);
                void SetEcho(int i)=>Set(s with{Echo=i,DoubleDraw=false});
                Add(Pick(labels[s.Echo],labels,SetEcho,141),bank,"憧憬");
                if(s.Echo>0&&s.On){
                    var doubled=Pill(s.DoubleDraw?"实收 2 锭 ✓":"本店实收 2 锭",()=>Set(s with{DoubleDraw=!s.DoubleDraw}),s.DoubleDraw,true,32);
                    doubled.ToolTip="确认本节点有「憧憬」且提取一笔实际到手两锭才开启。消耗存款仍按取款次数算。";
                    Add(doubled,bank,"实收");
                }
            }
            if(topic==6&&s.Used>0){
                var x=Pill(s.Series.HasValue?"回店重计价 ✓":"回店首笔为 1",()=>Set(s with{Series=s.Series.HasValue?null:0}),s.Series.HasValue,true,32);
                x.ToolTip="只限真正离开再回到原节点，并确认首笔只扣存款 1。同店重开面板不算回店。回店已取另填，总次数不重置。";
                Add(x,bank,"回店");
                if(s.Series.HasValue)Drop("回店已取",s.Series,s.Used.Value,bank,v=>Set(s with{Series=v}));
            }
            page.Children.Add(bank);
            int? can=MB.FreeLimit(s);
            string memo="有取款入口才填「已取」，含本节点前面取过的。";
            if(can.HasValue)memo="保留存款后最多再取 "+can+(s.DoubleDraw?" 次，按实收共 "+(2*can)+" 锭。":" 锭。")+
                (can>0?(s.DoubleDraw?"下一次扣 ":"下一锭扣 ")+MB.Charge(s,1)+"，取满这 "+can+(s.DoubleDraw?" 次共扣 ":" 锭共扣 ")+MB.Charge(s,can.Value)+"。":"");
            memo+="同一节点共 "+s.Max+" 次，单次最多扣 "+s.FeeMax+"。";
            if(topic==3&&s.Echo>0)memo+=s.Echo==2?"已核协语，仅试算即时锭和希望翻倍。":"仅即时锭翻倍，希望照常。";
            if(topic==6&&s.Used>0)memo+=s.Series.HasValue?"按这次回店已取数计费，节点总次数不重置。":"同店重开面板、买卖零件都接着算。离店后返回，先核实下笔费用。";
            if(topic==4&&s.Fixed==null)memo+="固化未核，先按基础规则试算。";
            Note(memo,Sub,"额度");
            page.Children.Add(T("02    /    现在刷新",14,Ink,true,M(0,4,0,5)));
            var roll=new WrapPanel();
            if(topic==5){
                void Band(int n)=>Set(s with{GardenTier=s.GardenTier==n?null:n,Charge=null,Extra=false});
                Add(Pill("难度 0–11",()=>Band(0),s.GardenTier==0,true,32),roll,"常规票");
                Add(Pill("难度 12–18",()=>Band(1),s.GardenTier==1,true,32),roll,"加价票");
            }
            Drop("可刷",s.RollsLeft,s.NumRolls,roll,x=>Set(s with{RollsLeft=x,Charge=null}));
            if(topic>=5){
                Num(topic==5?"本次票价":"本次锭价",s.Charge,roll,x=>Set(s with{Charge=x}));
                if(topic==5){
                    Num("手里票券",s.Tickets,roll,x=>Set(s with{Tickets=x}));
                    Num("预留票券",s.TicketReserve,roll,x=>Set(s with{TicketReserve=x}));
                }
            }
            bool empty=quoted.Rows.Length>0&&quoted.Rows.All(row=>row.Sold);
            if(topic==5){
                if(empty){
                    Add(Pill(s.Shuttle?"已有午商梭 ✓":"持有午商梭",()=>Set(s with{Shuttle=!s.Shuttle,Extra=false}),s.Shuttle,true,32),roll,"午商梭");
                    Add(Pill(s.SoldOut?"本架已买空 ✓":"亲自买空本架",()=>Set(s with{SoldOut=!s.SoldOut,Extra=false}),s.SoldOut,true,32),roll,"买空");
                    if(s.Shuttle&&s.SoldOut)
                        Add(Pill(s.Extra?"额外免票 ✓":"确认免票提示",()=>Set(s with{Extra=!s.Extra}),s.Extra,true,32),roll,"免票");
                }
                else if(q.Data.Held.Any(x=>x.Item.Name=="午商梭"))
                    Note("午商梭要买空整架，才核免票。未识别的商品也要看，不为刷新专门清货。",Amber);
            }
            page.Children.Add(roll);
            Note(RollRule(topic));
            if(topic==5&&empty)Note("可刷只填普通次数。若免票弹窗显示 4 次，先核对额外免票，普通次数最多仍为 3。",Sub);
            var redraw=MB.Roll(s);
            var pickNow=MarketFirst(active,q,out var planNow);
            string focus=planNow?.Shared==true?"先核对并列商品，任选一件，":pickNow is {} pick?"先核对「"+pick.Pick.Entry.Candidate.Item.Name+"」再刷，":"";
            Note(BillText(redraw)+"。"+(!empty&&s.RollsLeft!=0?focus+"刷新可能换走当前商品。新货和招募券内人选未知。":""),redraw.Meets?Skin.Accent:Amber,"刷新");
            var budget=MarketMargin.Budget(s);
            page.Children.Add(T("03    /    刷完想留几锭买新货",14,Ink,true,M(0,4,0,5)));
            var envelope=new WrapPanel();
            Num("第一件",s.NextPrice,envelope,x=>Set(s with{NextPrice=x}));
            Num("第二件",s.SecondPrice,envelope,x=>Set(s with{SecondPrice=x}));
            if(s.NextPrice!=null||s.SecondPrice!=null)
                Add(Pill("移除预算",()=>Set(s with{NextPrice=null,SecondPrice=null}),false,true,32),envelope,"移除预算");
            page.Children.Add(envelope);
            Note(budget?.Summary??(s.NextPrice is >999||s.SecondPrice is >999?"每件预算请填 0–999 锭。":
                s.NextPrice==null?"自定预期标价，第二件可留空。新货未知，不预支取款。":
                "先核对余额、可刷次数和实价。缺票不能用锭补。"),budget?.Room<0?Amber:Sub,"新货余量");
            page.Children.Add(T("04    /    下张券想留多少希望",14,Ink,true,M(0,4,0,5)));
            var wish=new WrapPanel();
            Num("现有希望",s.Hope,wish,x=>Set(s with{Hope=x}));
            Num("要留合计",s.Want,wish,x=>Set(s with{Want=x}));
            if(topic is 3 or 4&&!empty){
                Num("本架券价",s.VoucherPrice,wish,x=>Set(s with{VoucherPrice=x}));
                if(s.VoucherPrice!=null)
                    Add(Pill("取消券价",()=>Set(s with{VoucherPrice=null}),false,true,32),wish,"取消券价");
            }
            page.Children.Add(wish);
            var gap=MB.Balance(s,hard,0);
            string target=gap is {} g?"计划留 "+g.Want+"，"+(g.Gap>0?"还差 "+g.Gap+"。":"希望已够，别只为补希望买。"):
                "可填招募和进阶合计，含手动预留 "+hard+"。本页只试算，没到手的奖励不先花。";
            Note(target,Sub,"后手");
            if(topic is 3 or 4&&!empty)Note("只填架上确认未售的券价，单位为锭。按同店先补希望再买券，和刷新预算分开核对。");
            var controls=Scroll(page);
            controls.Margin=M(0,0,12,0);
            page=V();
            page.Children.Add(T("05    /    "+(ShelfReadNotice(quoted,q.Lines.Length)??"买一件，或先买再刷"),16,Skin.Accent,true,M(0,2,0,5)));
            if(empty){
                string why=redraw.Extra?"已按额外免票试算。刷新后要重新确认整架，旧架免票不能沿用。":
                    topic==5?"确认自己买完整架并看到免票提示后，分别核对午商梭、售罄和实价。普通刷新次数另算。":"没有可比较的藏品。核对剩余次数和费用后再决定是否刷新。";
                page.Children.Add(Boxed(V(T("下次货架  /  内容未定",16,Skin.Light,true),WrapText(why,14,Skin.Dim,M(0,6)),
                    WrapText("只读到藏品，招募券、道具等请另看。换货不重置取款额度。",13,Skin.Second)),Skin.Tile,0,14));
                foreach(var row in quoted.Rows)page.Children.Add(StyleKit.Left(
                    MarginOf(Picture(row.Item.id,row.Item.name,31),M(8,4,12,4)),T(row.Item.name+"    /    已售罄",14,Sub)));
            }
            else if(q.Lines.Length==0)Note("先核对其余格的名称、标价和售罄标记，再重读货架。");
            else Note("各行独立算，取款只补差额。下列余额只扣实价，奖励到手后再读。不会提款、刷新、下单或改存档。");
            bool Covers(RelicLadder.Line x)=>gap is {Gap:>0} h&&x.Pick.Entry is {} offer&&
                offer.Candidate.Item is {} a&&MarketMargin.Direct(a)>0&&!ShopChoice.LifeRisk(q.Data,a)&&
                MarketMargin.Preview(s,hard,q.Data,a,offer.Price) is {} gain&&gain.Total-gain.Start>=h.Gap&&
                (x.Grade is RelicLadder.Band.T0 or RelicLadder.Band.T1 or RelicLadder.Band.T2||ShopChoice.HopeOnly(x))&&
                x.Pick.Priority is not (TeamRelics.Tier.Risk or TeamRelics.Tier.Blocked)&&
                MB.Buy(s,offer.Price,held:q.Data.Has(a)).Status==MB.Outcome.Enough;
            if(!empty&&planNow is {VoucherReview:true} route)
                Note(route.Reason+"。"+route.Detail+route.Switch,Skin.Second,"同店券");
            var key=s.VoucherPrice==null?q.Lines.Where(Covers).OrderBy(x=>x.Pick.Entry.Price).FirstOrDefault():null;
            if(key!=null&&(budget==null||key.Pick.Entry.Price<=budget.Value.Room||key.Grade==RelicLadder.Band.T0)){
                string message="可补足希望    /    "+key.Pick.Entry.Candidate.Item.Name+"  "+key.Pick.Entry.Price+" 锭";
                if(planNow?.Shared!=true&&pickNow!=null&&key!=pickNow&&pickNow.Pick.Entry.Price is int cost&&key.Pick.Entry.Price is int value&&s.Cash is int coins){
                    int floor=budget?.Floor??s.Reserve;
                    int missing=cost+value+floor-coins;
                    message+=missing>0?"。和「"+pickNow.Pick.Entry.Candidate.Item.Name+"」都买并保留预算还差 "+missing+" 锭，先核下战。":
                        ShopChoice.LifeRisk(q.Data,pickNow.Pick.Entry.Candidate.Item,key.Pick.Entry.Candidate.Item)?
                            "。先核对两件合购后的生命条件。":
                            "。与「"+pickNow.Pick.Entry.Candidate.Item.Name+"」一起买，现钱付后剩 "+(coins-cost-value)+" 锭。"+
                            ShopChoice.Loss(q.Data,coins,coins-cost-value);
                }
                var callout=WrapText(message,14,Skin.Second,M(0,0,0,6));
                callout.Uid="筹款 · 缺口选项";page.Children.Add(callout);
            }
            if(budget is {} plan){
                var label=WrapText(plan.Summary,13,plan.Room<0?Amber:Skin.Second,M(0,3,0,7));
                label.Uid="筹款 · 现钱上限";page.Children.Add(label);
            }
            foreach(var line in q.Lines){
                var f=line.Pick.Entry;var a=f.Candidate.Item;var pair=MB.Pair(s,f.Price,held:q.Data.Has(a));
                string name=a.Name;var buy=pair.First;
                bool priority=line==pickNow||planNow?.Includes(line)==true;
                var tone=priority?Skin.Accent:Ink;
                var head=StyleKit.Left(MarginOf(Picture(a.Id,name,34),M(0,0,9)),
                    Pair(WrapText((priority?(planNow?.Shared==true?"任选一件   ":"先看   "):"")+name,16,tone),T(f.Price.HasValue?f.Price+" 锭":"待核",15,tone,true)));
                var content=V(head);
                var hint=WrapText(BillText(buy),13,buy.Meets?Skin.Light:Amber,M(0,4,0,1));
                hint.Uid="筹款 · 买 "+name;content.Children.Add(hint);
                string joint=JointText(s,buy,pair.Then);
                if(joint!="")content.Children.Add(WrapText(joint,13,Sub,M(0,2,0,1)));
                if(budget is {} fund&&!q.Data.Has(a)&&fund.Compare(f.Price) is {Length:>0} trail){
                    var delta=WrapText(trail,13,f.Price>fund.Room?Amber:Skin.Second,M(0,3,0,2));
                    delta.Uid="筹款 · 新货 "+name;content.Children.Add(delta);
                }
                if(buy.Meets){
                    var after=line;
                    if(buy.UsesBank){
                        var check=QuoteShop(quoted with{Money=s.Cash+buy.Received,Rows=quoted.Rows.Where(y=>y.Item.id==a.Id).ToArray()});
                        after=check.Lines.FirstOrDefault()??line;
                    }
                    string people=string.Join("、",after.Pick.People.Where(x=>x.Contributes).Select(x=>x.Name).Distinct().Take(4));
                    string why=(buy.UsesBank?"若确认取出":"当前")+" · "+after.Label+"  "+after.Reason;
                    if(people!="")why+="  /  受益  "+people;
                    var reason=WrapText(why,13,Sub,M(0,3,0,2));
                    reason.Uid="筹款 · 作用 "+name;content.Children.Add(reason);
                    string note=(knownCup||name=="金酒之杯")&&MB.Cup(buy.Final)is {} end?
                        "金酒单件攻速 +"+(knownCup?MB.Cup(s.Cash):0)+" → +"+end+"，未算其他加成。":"";
                    if(pair.Then is {Meets:true,Currency:MB.Unit.Coin,Price:>0} combined&&(knownCup||name=="金酒之杯")&&MB.Cup(combined.Final)is {} last)
                        note+="再刷后金酒单件攻速 +"+last+"。";
                    int direct=MarketMargin.Direct(a);
                    var window=MarketMargin.Preview(s with{Cash=s.Cash+buy.Received},hard,q.Data,a,f.Price);
                    if(direct>0||window!=null){
                        int slots=RelicEconomy.Read(a)?.Slots??0;
                        string maybe=direct==0?"":"希望 +"+direct*s.HopeRate+(slots>0?"，携带位 +"+slots:"")+"。";
                        if(s.HopeRate==2&&direct>0)maybe+="已按憧憬协语翻倍。";
                        if(window is {} range){
                            maybe+=range.Explain;
                            if(gap is {} z){
                                int remain=Math.Max(0,z.Want-range.Total);
                                maybe+=z.Gap==0?"原预算已够。":remain==0?"到账后能补足原缺口 "+z.Gap+"。":"到账后缺口 "+z.Gap+" → "+remain+"。";
                            }
                        }
                        maybe+="实际取得后重读，别预支。";
                        var t=WrapText(maybe,13,Skin.Second,M(0,3,0,1));t.Uid="筹款 · 希望 "+name;content.Children.Add(t);
                    }
                    if(RelicEconomy.Read(a) is {Gold:>0} income)
                        note+="先付足标价，确认到账再加 "+(income.Gold*s.GoldRate)+" 锭"+(s.GoldRate==2?"（憧憬）":"")+
                            (buy.Final is int paidLeft&&paidLeft+income.Gold*s.GoldRate<=999?"，到账后余 "+(paidLeft+income.Gold*s.GoldRate)+" 锭。":"。");
                    if(buy.Price>0&&buy.Final!=null&&RelicEconomy.RevealGold(a) is >0 and var reveal){
                        if(note.Length>0)note="未计奖励，"+note;
                        note+=RevealReceiptText(s,buy,reveal,knownCup);
                    }
                    if(mark&&window==null)note+=s.Echo==2?"印记和协语的叠加以实收为准。":"已带印记，成交后另核希望 +1。";
                    note+=MarketMargin.ClassNote(q.Data,a,actual);
                    if(name=="古旧铸物")note+="先核对能进阶的主力。";
                    if(after.Grade is RelicLadder.Band.Blocked or RelicLadder.Band.Risk)note+="核对适配和风险后再买。";
                    if(note!=""){
                        var parts=WrapText(note,12,Skin.Second,M(0,4,0,1));
                        parts.Uid="筹款 · 核实 "+name;
                        content.Children.Add(parts);
                    }
                }
                page.Children.Add(Boxed(content,Skin.Tile,0,11,null,priority?Skin.Accent:null));page.Children.Add(Gap(4));
            }
            var erase=Named(Pill("清空试算",()=>{
                if(Blocked())return;
                active.LastShop=active.CanInvest=false;
                Set(new(topic,s.Cash,s.Reserve,Short:s.Short,Locked:s.Locked));
            },false,true,31),"筹款 · 清空");
            var browse=Named(Pill("整店比较",()=>{if(!Blocked())CompareShelf(host,active,valid,close);},true,true,31),"筹款 · 整店比较");
            var bar=Pair(WrapText("换货后重新核对存款、已取次数和刷新次数。",12,Sub),H(browse,new Border{Width=6},erase));
            var quotes=Scroll(page);
            var body=new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(45,GridUnitType.Star)});
            body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(55,GridUnitType.Star)});
            body.Children.Add(controls);
            Grid.SetColumn(quotes,1);body.Children.Add(quotes);
            host.Child=sheet=Boxed(Area(V(title,Rule(8)),body,V(Rule(8),bar)),panel,0,14);
            lhs=controls;rhs=quotes;
            controls.ScrollToVerticalOffset(left);
            quotes.ScrollToVerticalOffset(right);
        }
        Show();
    }
}
