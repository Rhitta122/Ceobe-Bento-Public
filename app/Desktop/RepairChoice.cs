// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using P=Bento.Strategy.Reconstruction;
namespace Tide;

internal static partial class LunchCoach
{
    // Compare two legal allocations with exactly the same other commitments.
    // Spending 16 from 55 is not equivalent to finding a free wildcard.
    internal sealed record GateOffer(int? Before,int? After,string Advice){
        internal bool Saves=>After<Before;
        internal P.Stock? Stock {get;init;}
        internal int Price {get;init;}
        internal P.Bounds Limits {get;init;}
    }
    internal sealed record GateComparison(bool Prefer,string Lead,string Detail);
    // Compare the same opening wallet three ways. No unclaimed rebate, hope,
    // ticket or future drop can finance a payment or cover a repair here.
    internal static GateComparison CompareGate(GateOffer offer,int regular,bool urgent,bool voucher,
        bool alreadyIncluded,string loss){
        const string name="安玛的爱";
        if(alreadyIncluded)return new(false,"","常规方案已含安玛的爱，不再加价。");
        if(offer.Stock is not {Coins:int cash} stock||offer.After is not int after||
            regular<0||regular>cash||offer.Price<=0)return new(false,"","");
        if(voucher)return new(false,"","先核同店券与招募开销。单买试算不含券价及招募消耗，不连算。");
        bool prefer=offer.Saves&&!urgent&&loss==""&&offer.Limits.Check()=="";
        string lead=prefer?"四结局    /    战力够，先比安玛的爱":"";
        if(regular==0)return new(prefer,lead,loss.Trim());
        int left=cash-regular-offer.Price;
        var alone=P.Ranked(stock with{Coins=cash-regular},offer.Limits)[0];
        string note=$"只付常规 {regular} 锭，重构预计 {alone.Losses} 项负面。";
        if(left<stock.HoldCoins){
            note+=$"加上{name} {offer.Price} 锭，保留 {stock.HoldCoins} 锭后还差 {stock.HoldCoins-left} 锭，两案择一。";
        }else{
            var all=P.Ranked(stock with{Coins=left,Love=true},offer.Limits)[0];
            note+=$"两案合付 {regular+offer.Price} 锭，余 {left} 锭，预计 {all.Losses} 项负面。";
            if(all.Losses>after)
                note+="合付会失去单买的减负效果，别把两案叠加。";
            else if(all.Losses>=alone.Losses)
                note+="再买安玛的爱不能少一项，先留钱。";
            else note+="每笔后重读余额和库存，再核下一笔。";
        }
        if(urgent)note+="眼前需救急，先核常规首件。";
        else if(prefer)note+="若须立刻补战力，改看常规方案。";
        return new(prefer,lead,note+loss);
    }
    static string LoveFor(P.Allocation p)=>p.A==P.Pay.Love?"清污染":p.B==P.Pay.Love?"修设施":"供能";
    static int Lost(P.Allocation p)=>(p.A==P.Pay.Loss?1:0)|(p.B==P.Pay.Loss?2:0)|(p.C==P.Pay.Loss?4:0);
    internal static string RepairAlternative(P.Stock s,P.Bounds limits,P.Allocation[] plans){
        string check=limits.Check();
        if(check!="")return check;
        if(s.Missing||plans.Length==0)return "";
        var a=plans[0];
        if(a.Losses==0)return "";
        string Describe(P.Allocation p){
            string risk=limits.Risk(p);
            return (p.Count(P.Pay.Love)>0?"把爱用在"+LoveFor(p)+"，":"")+limits.Label(p)+(risk==""?"":"，"+risk);
        }
        var alt=plans.Where(z=>z.Losses==a.Losses&&Lost(a)!=Lost(z)).OrderBy(limits.Broken).FirstOrDefault();
        if(alt==null)return limits.Risk(a)==""?"":"按当前余额会"+limits.Risk(a)+"，换资源或改名单后再算。";
        return "同为 "+a.Losses+" 项。当前方案"+Describe(a)+"。也可"+Describe(alt)+"。";
    }
    internal static GateOffer? GatePrice(P.Stock s,int? price)=>GateCost(s,price,default);
    internal static GateOffer? GateCost(P.Stock s,int? price,P.Bounds limits){
        if(!s.Valid||s.Love||s.First!=1)return null;
        if(price is not (>0 and <=999)||s.Coins is not int cash)return new(null,null,"先核现价与随身锭，不把安玛的爱当成免费掉落。");
        int left=cash-price.Value;
        if(left<0)return new(null,null,"安玛的爱还差 "+(-left)+" 锭，未到账的锭不能抵价。");
        if(left<s.HoldCoins)return new(null,null,"买后余 "+left+" 锭，会动用预留。先保已定用途。");
        if(s.Missing)return new(null,null,"买后余 "+left+" 锭。先核抗干扰与希望，再比安玛的爱能省哪笔。");
        var a=P.Ranked(s,limits)[0];var paid=P.Ranked(s with{Coins=left,Love=true},limits);var b=paid[0];
        var tokens=new List<string>();
        if(s.Helm)tokens.Add("树痕之盔顶 50 锭");
        if(s.Gift)tokens.Add("无垠赠礼顶 20 希望");
        if(s.HoldCoins>0)tokens.Add("另留 "+s.HoldCoins+" 锭");
        if(s.HoldHope>0)tokens.Add("另留 "+s.HoldHope+" 希望");
        string brief="单买后余 "+left+" 锭，预计负面 "+a.Losses+" → "+b.Losses+"。"+
            (tokens.Count==0?"":string.Join("，",tokens)+"。");
        string choice;
        if(b.Losses<a.Losses){
            choice="若眼前战力够，可优先安玛的爱。留给"+LoveFor(b)+"，只能交一次。";
            if(b.Losses>0)choice+="仍有"+limits.Label(b)+"。";
            if(limits.Risk(b) is {Length:>0} risk)choice+=risk.TrimEnd('。')+"。";
        }else if(!s.Helm&&cash>=50+s.HoldCoins&&left<50+s.HoldCoins){
            var swap=paid.FirstOrDefault(p=>p.Losses==a.Losses&&p.B==P.Pay.Loss&&p.Count(P.Pay.Love)==1);
            if(swap==null)choice="买后不够另付 50 锭，爱只能顶修设施。只为减负就留钱。";
            else{
                string warning=limits.Risk(swap);
                string verdict=limits.Check() is {Length:>0} check?check:warning!=""?"这样会"+warning+"。":limits.Broken(a)>0?"能保住所填底线，先核对战力。":
                    swap==b&&b.Exposure(s.Protect)<a.Exposure(s.Protect)?"符合所选偏好，先核对能否少带人。":"保得住必带岗位、又怕原损失，才考虑换。";
                choice="买后不够另付 50 锭。不买则"+limits.Label(a)+"。买后若用爱替代"+LoveFor(swap)+"，改为"+limits.Label(swap)+"。"+verdict;
            }
        }else choice="没减少负面件数。若只为修门，先留钱或补当前缺口。";
        return new(a.Losses,b.Losses,brief+choice){Stock=s,Price=price.Value,Limits=limits};
    }
    internal static GateOffer? LoveOnShelf(Run r,Stall shelf,int reserved=0){
        if(!Catalog.Sami||r.Done||shelf.Short||shelf.ButtonUnknown||!EndingRoute.Selected(r).Contains(4)||r.Floor is <1 or >8||
           EndingRoute.Progress(r,EndingBook.All[3])>=4||Carry(r,"安玛的爱")||
           Carry(r,"坍缩之种")||Carry(r,"空间碎片")||Carry(r,"深度灼痕"))return null;
        var rows=shelf.Rows.Where(z=>z.Item.name=="安玛的爱").ToArray();
        if(rows.Length!=1||rows[0].Sold)return null;
        var h=ForkInput.From(r);h.Coins=shelf.Money;
        var x=Fork(r,h);
        if(x.Repairs is not {} stock||x.AskRepairs)return null;
        return GateCost(stock with{HoldCoins=Math.Max(stock.HoldCoins,reserved)},rows[0].Price,h.Bounds);
    }
    internal static string GateSwap(P.Stock stock,P.Allocation best){
        if(stock.Missing)return "余额未齐，先核对再决定用哪一件。";
        var rows=new List<string>();
        if(stock.First==1&&!stock.Love&&best.Losses>0){
            var alternative=P.Plans(stock with{Love=true})[0];
            if(alternative.Losses<best.Losses)rows.Add("若免费拿到安玛的爱可少一项，店内还要扣价");
        }
        if(best.B==P.Pay.Loss||best.B==P.Pay.Love&&!stock.Helm)rows.Add("修设施可交树痕之盔");
        if(best.C==P.Pay.Loss||best.C==P.Pay.Love&&!stock.Gift)rows.Add("供能可交无垠赠礼");
        if(stock.Love&&best.Count(P.Pay.Love)==1){
            int i=best.A==P.Pay.Love?1:best.B==P.Pay.Love?2:3;
            string where=i==1?"清污染":i==2?"修设施":"补供能";
            int extra=P.Plans(stock with{Love=false})[0].Losses-best.Losses;
            rows.Add("本案安玛的爱留给"+where+(extra>0?"，提前换走会多一项负面":"，也可比较其他方案"));
        }
        return rows.Count==0?"":string.Join("。",rows)+"。";
    }
}
