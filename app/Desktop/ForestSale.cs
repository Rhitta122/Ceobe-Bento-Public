// SPDX-License-Identifier: AGPL-3.0-only
using Meal=Tide.LunchCoach;
using Bento.Strategy;
namespace Tide;

// Yellow shop quotes are in ingots. Growth and the warehouse total never are.
internal static partial class ForestExchange
{
    internal sealed record SalePreview(string Text,int? IfSold=null);
    static bool VisitingStorage(Run r){
        if(r.Map is not {} b||!Meal.LocalMap(r,b)||b.Here is not {} here||Meal.Node(here.type)!=Place.Parts||
           b.nodes.Count(n=>n.current)!=1)return false;
        var s=Meal.Read(r);
        return !Meal.Gone(s)&&Meal.Idea(s,b)==5&&s.Affected.Contains(Meal.Position(here));
    }
    internal static string ShelfNote(Run r){
        if(!Meal.Black||r.Done||Meal.VerifyFirst(r)||Meal.ChainLocked(r))return "";
        if(VisitingStorage(r)){
            int discount=Meal.Period(r.Difficulty) switch{1=>10,2=>30,3=>50,_=>0};
            return (discount>0?$"储藏室影响本店，零件卖价下调 {discount}%。":"储藏室影响本店，折价待核。")+
                "按出售页实价算一次，别再打折。清掉理想源后重新看价。";
        }
        return "";
    }

    // An overloaded player can still quote a single sale. Require a verified
    // count, since capacity alone does not prove which items remain in the box.
    static bool CanQuote(Run r,Box box){
        if(box.Free is not int free)return false;
        if(free>=0)return true;
        return box.Seen==box.Recorded&&r.Bag.Where(Part).All(g=>Item(g,g.name));
    }

    // The red relic counts occupied slots including processed parts. A quoted
    // price, a total appraisal and a capacity by itself establish no such count.
    const string CargoId="rogue_6_relic_cargo_2";
    static bool ActiveRed(Goods g)=>!g.used&&(g.id==CargoId||g.name=="悲伤的红");
    static int? CheckedCount(Run r,Box box){
        if(box.Seen!=box.Recorded||r.Bag.Any(x=>Part(x)&&!Item(x,x.name)))return null;
        var reds=r.Bag.Where(ActiveRed).Take(2).ToArray();
        if(reds.Length==0)return box.Recorded;
        if(reds.Length!=1||reds[0] is not {type:"收藏品",name:"悲伤的红",id:CargoId} red||
           red.Layers is int n&&(n<=0||n!=Math.Min(99,box.Recorded))||
           RelicBridge.Match(red) is not {} b||!RelicEconomy.RedCargo(b))return null;
        return box.Recorded;
    }
    internal static int? VerifiedBox(Run r)=>Meal.Black&&!Meal.VerifyFirst(r)?CheckedCount(r,Read(r)):null;
    static string RedChange(Run r,Box box){
        if(!r.Bag.Any(ActiveRed))return "";
        if(CheckedCount(r,box) is not int n||n<1)
            return "先核悲伤的红、当前层数与箱内件数，加工品也占一件。";
        int before=RelicEconomy.RedBonus(n),after=RelicEconomy.RedBonus(n-1);
        string change=before==after?$"仍为 +{after}%":$"+{before}%→+{after}%";
        return $"若只移出这一件，悲伤的红按 {n}→{n-1} 件算，干员攻击力和生命各{change}。";
    }

    // Manual, per-copy comparison only. A discard has no sale receipt. Never
    // pass even the lower bound on a possible payout to the live budget.
    internal sealed record DiscardPreview(string Space,string Return="",string Effects="",string Warning=""){
        internal string Guide {get;init;}="";
    }
    internal static DiscardPreview Discard(Run r,int[] selected)
    {
        if(!Meal.Black||r.Done||r.UnclearLayer||Meal.VerifyFirst(r)||Meal.ChainLocked(r))
            return new("先核对本局、层数和零件箱。");
        var box=Read(r);
        if(box.Limit is not int limit||box.Seen!=box.Recorded)
            return new($"已记 {box.Recorded} 件。请在本局资源里填当前件数/总容量，例如 14/11，并核对箱内清单。");
        if(r.Bag.Where(Part).Any(g=>!Item(g,g.name))||selected.Distinct().Count()!=selected.Length||
           selected.Any(i=>i<0||i>=r.Bag.Count||!Part(r.Bag[i])))
            return new("零件缺失、重复选取或编号不符。请重核后再试。");
        int count=box.Recorded,left=count-selected.Length;
        string space(int n)=>n>limit?$"超出 {n-limit} 件":n==limit?"刚好装满":$"余 {limit-n} 格";
        if(count==0)return new("还没有可选零件。请先核对背包里的零件记录。");
        if(selected.Length==0)return new($"当前 {count}/{limit}，{space(count)}。点选想丢弃的零件。");
        var parts=selected.Select(i=>r.Bag[i]).ToArray();
        var (total,missing)=Valuation(r.Bag);
        var (lost,unpriced)=Valuation(parts);
        string span=$"选了 {selected.Length} 件    {count} → {left}/{limit}（{space(left)}）";
        span+=missing==0?$"    总估值 {total} → {total-lost}":$"    {missing} 件估值待核";
        var effects=new List<string>();
        var warnings=new List<string>();
        int required=Math.Max(0,count-limit);
        string cup="",meal="";
        bool compare=required>0&&selected.Length==required;
        bool Held(string name,string id,string text){
            var copies=r.Bag.Where(g=>!g.used&&(g.name==name||g.id==id)).Take(2).ToArray();
            if(copies.Length==0)return false;
            if(copies.Length==1&&copies[0] is {type:"收藏品"} item&&item.id==id&&item.name==name&&
               item.Layers is not <=0&&Catalog.Items.Any(k=>k.id==id&&k.type==item.type&&k.name==name&&k.desc==text))return true;
            warnings.Add($"请核对{name}的持有记录。");
            return false;
        }
        string payout="未核实丢弃补偿，先不计返锭。";
        if(Held("装饰性佯谬","rogue_6_relic_cargo_15","丢弃零件时，获得等于其价值50%的源石锭")){
            if(unpriced>0)payout="装饰性佯谬需要每件的当前估值。选中项有缺价，返锭待核。";
            else{
                // Rounding for odd values is not assumed. Bound each part
                // separately, since discards happen one at a time.
                long lo=parts.Sum(g=>(long)g.value!.Value/2);
                long hi=lost-lo;
                string Range(long a,long b)=>a==b?a.ToString():$"{a}–{b}";
                payout=$"装饰性佯谬 · 逐件丢弃预计返 {Range(lo,hi)} 锭";
                if(Meal.Gold(r) is int cash&&cash is >=0 and <=99999){
                    payout+=$"    随身 {cash} → {Range(cash+lo,cash+hi)}";
                    if(Held("金酒之杯","rogue_6_relic_legacy_60","每有5源石锭，所有我方单位的攻击速度+7"))
                    {
                        effects.Add($"金酒之杯  攻速 +{cash/5*7} → +{Range((cash+lo)/5*7,(cash+hi)/5*7)}");
                        if(compare){
                            int gap=5-cash%5;
                            if(hi<gap)cup=$"按这次试丢估算，金酒升档还差 {Range(gap-hi,gap-lo)} 锭。";
                            else if(lo<gap)cup=$"所选返锭能否让金酒升档，要看实际到账是否满 {gap} 锭。";
                            else cup=$"按这次试丢估算，金酒至少升 {(cash+lo)/5-cash/5} 档。";
                        }
                    }
                }else payout+="    随身余额待核";
                if(hi!=lo)warnings.Add("奇数估值按每件分别留取整范围，以实际到账为准。");
            }
        }
        if(r.Bag.Any(ActiveRed)){
            if(CheckedCount(r,box)==count)
                effects.Add($"悲伤的红  攻击和生命 +{RelicEconomy.RedBonus(count)}% → +{RelicEconomy.RedBonus(left)}%");
            else warnings.Add("悲伤的红层数或编号待核。");
        }
        if(Held("树海贵宾套餐","rogue_6_relic_cargo_19","零件仓库每有5点估值，干员生命上限+3%（最多+150%）")){
            static long Life(long value)=>Math.Min(value/5,50)*3;
            effects.Add(missing==0?$"树海贵宾套餐  生命上限 +{Life(total)}% → +{Life(total-lost)}%":"树海贵宾套餐  等逐件估值核齐后再算");
            if(compare&&missing==0&&Life(total)>Life(total-lost)){
                // The capped bonus is retained at a total of 250 or higher.
                // Use physical copies. A cheap part may be the only way out.
                long allowance=total-5*(Life(total)/3);
                long minimum=r.Bag.Where(Part).Select(g=>(long)g.value!.Value)
                    .OrderBy(v=>v).Take(required).Sum();
                if(minimum>allowance)
                    meal=$"移出 {required} 件至少损失 {minimum} 点估值，套餐生命加成最多保留 +{Life(total-minimum)}%。先核对路线。";
                else{
                    long[] others=r.Bag.Where(g=>Part(g)&&!Processed(g)).Select(g=>(long)g.value!.Value)
                        .OrderBy(v=>v).Take(required).ToArray();
                    bool needMove=others.Length<required||others.Sum()>allowance;
                    meal=$"要保住套餐 +{Life(total)}% 生命，可换选 {required} 件，总估值不超过 {allowance}。"+
                        (needMove?"得动用加工品，先确认还能走到目标。":"留够赶路用的加工品。");
                }
            }
        }
        if(Held("空床","rogue_6_relic_cargo_3","零件箱中存在4个或更多空栏位时，所有干员部署费用-6"))
            effects.Add("空床  "+(limit-left<4?"空位不足 4 格":limit-count<4?"达到 4 格空位，部署费 −6":"仍有至少 4 格空位，部署费 −6"));
        if(parts.Any(Processed))warnings.Add("选中了移动用的加工品，先检查到目标的路。");
        if(parts.Any(g=>g.name=="生逝"))warnings.Add("每移走一件生逝，下次移动少扣 1 锭，也失去它的后续增长。");
        if(parts.Any(g=>g.name=="多生苔藓"))warnings.Add("丢掉多生苔藓，也会失去它后续的估值增长。");
        string guide=required==0?"":selected.Length>required
            ?$"解除超载只需移出 {required} 件，已多选 {selected.Length-required} 件。"
            :selected.Length<required?$"解除超载还需移出 {required-selected.Length} 件。"
            :cup+meal;
        return new(span,payout,string.Join("\n",effects),string.Join("",warnings)){Guide=guide};
    }

    internal static SalePreview SellOnly(Run r,int index,int? price,int reserve){
        SalePreview Check(string message)=>new(message);
        if(!Meal.Black||r.Done||Meal.VerifyFirst(r)||Meal.ChainLocked(r))return Check("先核本局、区域和交易状态。");
        var box=Read(r);
        if(index<0||index>=r.Bag.Count||!CanQuote(r,box))return Check("先核对零件箱件数与容量。");
        if(r.Bag.Any(x=>Part(x)&&x.name=="生逝"&&!Item(x,"生逝")))return Check("先核对生逝的名称、编号和持有状态。");
        var g=r.Bag[index];
        if(!Part(g)||!Item(g,g.name))return Check("这件零件已用掉或记录不符，请重选。");
        int floor=ForestMarketHints.TrialFloor(r,reserve);
        int? cash=Meal.Gold(r);
        string sample=g.value is >=0 and <=99999?$"估价 {g.value}":"估价待核";
        // Discarding can free the same slot without producing a sale receipt.
        string freed=box.Free==3?Bed(r) switch{
            BedState.Held=>"若只移出这一件，空栏从 3 格变 4 格。实际腾出后核对空床的 6 点部署费减免。若改为丢弃，不计卖价。",
            BedState.Legacy=>BedCheck,
            _=>""
        }:"";
        freed+=RedChange(r,box);
        if(cash is not (>=0 and <=99999)||floor<0||price is not (>=0 and <=99999)||cash+price>99999)
            return Check($"{g.name} · {sample}。核对随身锭和预留，卖价填出售页实际报价。"+freed);
        int after=cash.Value+price.Value;
        int drains=MoveAfterSale(r,index);
        int room=after-floor-drains;
        string balance=drains>0
            ?$"预留 {floor} 锭，若再带 {drains} 件生逝移动，下步扣 {drains} 锭，"+
                (room<0?$"还差 {-room} 锭，先留钱。":room==0?"没有余钱可花。":$"动身前最多可花 {room} 锭。")
            :after>=floor?$"留 {floor} 后可用 {after-floor}。":$"离预留 {floor} 还差 {floor-after}。";
        var segments=new List<string>{
            $"只卖不买    /    {g.name} · {sample}，报价 {price} 锭",
            $"留着有 {cash} 锭。若卖出有 {after} 锭，"+balance
        };
        if(freed.Length>0)segments.Add(freed);
        // Only a reconciled full box supports a precise before/after count.
        // The removal changes the recorded valuation by g.value, not by price.
        if(box.Free==0&&box.Seen==box.Recorded&&r.Bag.Where(Part).All(x=>Item(x,x.name))){
            segments.Add($"若只卖这件，满箱变 {box.Recorded-1}/{box.Limit}，空出 1 格。");
            var (total,unknown)=Valuation(r.Bag);
            if(unknown==0&&g.value is int value)
                segments.Add($"按已记估价合计 {total} → {total-value}。");
            if(g.name=="生逝"&&drains==0)
                segments.Add("卖掉最后一件生逝后，移动不再为它扣锭。");
        }
        if(box.Free<0){
            int left=box.Recorded-1;
            string warning=left>box.Limit?$"仍超载 {left-box.Limit} 件，动身前还要清箱。":"刚好满箱，出发前核对件数。";
            segments.Add($"若只卖这件，箱内 {left}/{box.Limit}，"+warning);
            // CanQuote requires all identities and the live count on overloaded boxes.
            var (total,missing)=Valuation(r.Bag);
            if(missing==0&&g.value is int value)
                segments.Add($"按已记估价合计 {total} → {total-value}。");
        }
        var (delta,ev,risk)=Growth(g.name);
        if(Natural(g)&&delta>0){
            string eventName=ev[0] is '次' or '场'?ev[1..]:ev;
            string next=g.value is >=0 and <=99999&&g.value+delta<=99999?$"到 {g.value+delta}":"";
            segments.Add($"若留着，下次{eventName}单件估价 +{delta}"+next+"，卖价另核。");
            if(risk.Length>0)segments.Add(risk+"。");
            if(g.name=="恋心草"){
                int n=r.Bag.Count(z=>Natural(z)&&z.name==g.name);
                var riskInfo=GrassRisk(r);
                if(riskInfo.Caution)segments.Add(riskInfo.Note+" 先考虑卖掉。");
                if(n>1)segments.Add($"卖掉这株还剩 {n-1} 株，守线吃紧时先看漏怪代价。");
                else if(!riskInfo.Caution)segments.Add("守线吃紧时优先考虑卖掉，能守住再等涨价。");
            }else if(g.name=="板藤")segments.Add("还要收零件且不急用钱，可先留着。");
        }else if(g.name=="恋家果")segments.Add(FruitStep(g));
        else if(Processed(g)){
            segments.Add(g.name=="一次性喷气背包"?"先查回程，卖掉就少一次免行动力位移。":"先核是否装载及剩余移动次数，别卖掉唯一能抵达目标的加工品。");
        }else if(g.name=="种子")segments.Add("出售后少一颗可用于培育的种子，培育结果未知。");
        if(Has(r,"装饰性佯谬"))segments.Add("卖出不加丢弃补偿。");
        if(Has(r,"白模坎诺特")&&Natural(g))segments.Add(Qualified(g)?"单件估价达标，核对白模坎诺特能否触发。":"白模坎诺特看单件估价，不能拿总价凑 50。");
        if(Has(r,"树海贵宾套餐")){
            var held=r.Bag.Where(x=>!x.used&&x.type=="收藏品"&&x.name=="树海贵宾套餐").ToArray();
            if(held.Length==1&&RelicBridge.Match(held[0]) is {} b){
                var (sum,missing)=Valuation(r.Bag);
                bool complete=box.Seen==box.Recorded&&missing==0&&r.Bag.Where(Part).All(x=>Item(x,x.name));
                string change=RelicEconomy.WarehouseLife(b,complete?sum:null,g.value);
                if(change.Length>0)segments.Add(change);
            }
        }
        if(Has(r,"金酒之杯")&&after/5>cash.Value/5)segments.Add($"若到账，金酒之杯攻速增加 {(after/5-cash.Value/5)*7} 点。");
        return new(segments[0]+"\n"+string.Join("",segments.Skip(1)),after);
    }

    internal static string ReceiptForecast(Run r,RelicShelf s,TeamRelics.Offer o){
        var b=o.Candidate.Item;
        if(!Meal.Black||r.Done||Meal.VerifyFirst(r)||Meal.ChainLocked(r)||s.Scene.Theme!=6||
            !o.Confirmed||s.Item(b.Id)!=b||s.Has(b)||s.Missing.Length!=0||s.Reserve is <0 or >999||
            s.Scene.Coins is not (>=0 and <=999)||o.Price is not (>0 and <=999)||s.Scene.Coins<o.Price)return "";
        int gain=RelicEconomy.RevealGold(b);
        if(gain==0)return "";
        int paid=s.Scene.Coins.Value-o.Price.Value,net=paid+gain;
        if(net>999)return "先核对实际到账和余额。";
        string note=(paid<s.Reserve?"付款会动用预留，先留钱。":"")+$"若确认到账 {gain} 锭，预计有 {net} 锭。";
        var box=Read(r);
        if(box.Seen!=box.Recorded||!r.Bag.Where(Part).All(x=>Item(x,x.name)))
            return note+"核对箱内生逝，再算移动扣款。";
        int drains=r.Bag.Count(x=>Part(x)&&Item(x,"生逝"));
        if(drains==0)return note;
        int next=net-drains;
        if(next<0)return note+"不够支付生逝的移动扣款，先核对。";
        return note+$"若继续带 {drains} 件生逝移动一步，单计扣款后余 {next} 锭"+
            (next<s.Reserve?$"，离预留还差 {s.Reserve-next} 锭。":next==s.Reserve?"，刚够预留。":"。");
    }

    static int MoveAfterSale(Run r,int index)=>
        r.Bag.Where((x,i)=>i!=index&&Part(x)&&Item(x,"生逝")).Count();

    // A second, explicitly conditional branch. No proceeds enter the actual wallet or a purchase comparison.
    internal static string RefreshIfSold(Run r,int index,int? quoted,int reserve,int? refresh){
        if(refresh is not (>=0 and <=99999))return "";
        var offer=SellOnly(r,index,quoted,reserve);
        if(offer.IfSold is not int after)return "";
        var summary=RefreshBudget(r,refresh,reserve,after,MoveAfterSale(r,index),afterSale:true);
        return $"若只卖这件，且已到账 {quoted} 锭，手中有 {after} 锭。"+summary+" 实际卖出后请重新读数。";
    }

    internal static string VineCost(Run r,string? product,int? price,int reserve)=>
        OnPurchase(r,product,price,reserve,Meal.Gold(r));

    // A purchase increases the valuation of parts ALREADY held. Count the
    // three side products of moss, never the resale value of a new item.
    internal static string OnPurchase(Run r,string? product,int? price,int reserve,int? cash){
        if(product==null||ForestMarketHints.NotSold(product)||!Meal.Black||r.Done||Meal.VerifyFirst(r)||Meal.ChainLocked(r)||
           price is not (>=0 and <=99999)||cash is not (>=0 and <=99999)||cash<price||
           !Catalog.Items.Any(x=>x.type=="零件"&&x.name==product))return "";
        var box=Read(r);
        int keep=ForestMarketHints.TrialFloor(r,reserve);
        if(keep<0||cash-price<keep||!CanQuote(r,box))return "";
        var bag=r.Bag.Where(Part).ToArray();
        var vines=bag.Where(g=>g.name=="板藤").ToArray();
        int moss=bag.Count(g=>g.name=="多生苔藓");
        if(vines.Length+moss==0||bag.Any(g=>!Item(g,g.name)))return "";
        int next=bag.Count(g=>g.name=="生逝")+(product=="生逝"?1:0);
        if(cash-price-next<keep)return "";
        int count=product=="多生苔藓"?4:1;
        int total=count*(4*vines.Length+moss);
        string text;
        if(vines.Length==1&&moss==0&&count==1){
            int? v=vines[0].value;
            string gain=v is >=0 and <=99995?$"从 {v} 到 {v+4}":"增加 4";
            text=$"若买到一件，板藤估价{gain}";
        }else{
            var factors=new List<string>();
            if(vines.Length!=0)factors.Add($"板藤 {vines.Length} 株各 +{count*4}");
            if(moss!=0)factors.Add($"多生苔藓 {moss} 株各 +{count}");
            text=(count==4?"若本体和三个球都入箱，":"若买到一件，")+"原有"+string.Join("，",factors)+$"，仅原件估价合计 +{total}";
        }
        int overflow=count-box.Free!.Value;
        return text+$"，随身仍要付 {price} 锭。"+(overflow>0?$"按当前箱位会超载 {overflow} 件，动身前须先整理。":"不要为涨估价硬买。");
    }
}
