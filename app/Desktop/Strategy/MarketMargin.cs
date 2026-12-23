// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using MB=Bento.Strategy.MerchantBudget;
namespace Bento.Strategy;

// A quote is ephemeral. A planned price describes a budget, never predicted stock.
// All trials below use the pocket balance before bank, rebate, sale or future rewards.
internal static partial class MarketMargin
{
    internal readonly record struct Window(int Cash,int Keep,int Roll,int Goods,int Tickets)
    {
        internal int Floor=>Keep+Roll+Goods;
        internal int Room=>Cash-Floor;
        internal bool CanRefresh=>Cash>=Keep+Roll;
        internal string Summary=> "按现钱至少留 "+Floor+" 锭（保留 "+Keep+"、刷新 "+
            (Tickets>0?Tickets+" 票":Roll+" 锭")+"、新货预算 "+Goods+" 锭）。"+
            (Room>0?"眼前最多再花 "+Room+" 锭。":Room==0?"刚好够，先别加购。":
            CanRefresh?"能刷新，但新货预算还差 "+(-Room)+" 锭。":"先留钱，合计差 "+(-Room)+" 锭。");
        internal string Compare(int? price)
        {
            if(price is not (>=1 and <=999)||price+Keep>Cash)return "";
            int left=Room-price.Value;
            if(left>=0)return "兼顾刷新和新货预算后，另余 "+left+" 锭。";
            if(Room<0)return "买后资金缺口从 "+(-Room)+" 增至 "+(-left)+" 锭。";
            return (Cash-price.Value>=Keep+Roll?"买后还能刷新，但新货预算少 ":"买后无法按预留刷新，合计少 ")+(-left)+" 锭。";
        }
    }
    internal static Window? Budget(MB.Shop s)
    {
        if(!s.Valid||s.Locked||s.Short||s.Cash is not int pocket||s.NextPrice is not (>=0 and <=999)
            ||s.SecondPrice is <0 or >999)return null;
        var roll=MB.Roll(s);
        // A known ingot price may be out of reach. A ticket shortfall cannot be remedied with ingots.
        if(roll.Currency==MB.Unit.Ticket&&!roll.Meets||roll.Price is not int price||
           roll.Status==MB.Outcome.PaidUp||roll.Status==MB.Outcome.Check&&roll.Need==null)return null;
        bool ticket=roll.Currency==MB.Unit.Ticket;
        return new(pocket,s.Reserve,ticket?0:price,s.NextPrice.Value+(s.SecondPrice??0),ticket?price:0);
    }
    internal readonly record struct Range(int Start,int Held,int Direct,int Stamp)
    {
        internal int Total=>Start+Direct+Stamp;
        internal int Low=>Math.Max(1,Start-Held+1);
        internal int High=>Total-Held;
        internal string Explain => "希望 "+Start+" → "+Total+(Stamp!=0?"（含成交印记 +1）":"")+
            (Held>0?"，留 "+Held:"")+(Low>High?"，未多出可付档。":
            "，同价下新增可付 "+(High==Low?High.ToString():Low+"–"+High)+" 希望。");
    }
    internal static Range? Payment(int? now,int hard,int direct,int stamp=0)
    {
        if(now is not (>=0 and <=999)||hard is <0 or >999||direct is <0 or >999||
            stamp is <0 or >1||direct+stamp==0||now.Value+direct+stamp>999)return null;
        return new(now.Value,hard,direct,stamp);
    }
    internal static bool Known(Benefit b)=>!b.Initial&&!b.Tool&&b.Type!="负面项"&&b.Theme is >=3 and <=6&&
        b.Id.StartsWith("rogue_"+b.Theme+"_relic_",StringComparison.Ordinal);
    // A single all-class promotion. Match the actual variant on the shelf, not just
    // the difficulty, suffix, expected price or the abbreviated OCR label.
    internal static (int Gold,int Hope)? Admin(Benefit b)
    {
        if(!Known(b)||b.Theme is not (3 or 4))return null;
        var root="rogue_"+b.Theme;
        string prefix=root+(b.Theme==3?"_relic_legacy_43":"_relic_legacy_42");
        if(!b.Id.StartsWith(prefix,StringComparison.Ordinal))return null;
        int rank=b.Id[prefix.Length..] switch{""=>0,"_a"=>1,"_b"=>2,"_c"=>3,_=>-1};
        if(rank<0||b.Name!="游戏室管理员权限卡"+(rank==0?"":"-"+"αβγ"[rank-1]))return null;
        int coins=b.Theme==4?rank:rank switch{0=>0,3=>4,_=>2};
        int hope=b.Theme==3&&rank>=2?1:0;
        string text="立即"+(coins>0?"获得源石锭+"+coins+"，并":"")+"进阶一个干员"+
            (hope==1?"（不消耗且获得1希望）":"（不消耗希望）");
        bool Award(string id,int n)=>b.Parts.Count(p=>p.key=="immediate_reward"&&p.blackboard.Length==2&&
            p.S("id")==root+"_"+id&&p.N("count")==n)==1;
        if(b.Text!=text||b.Parts.Length!=1+hope+(coins>0?1:0)||!Award("upgrade_ticket_all",1)||
            coins>0&&!Award("gold",coins)||hope>0&&!Award("population",1))return null;
        return (coins,hope);
    }

    // Only isolate the unconditional population reward. No multiplier from similar names
    // or implicit compensation from triggered rewards.
    internal static int Direct(Benefit b)
    {
        if(!Known(b)||b.Parts.Any(p=>p.key is "immediate_cost" or "count_a_to_b" or "item_cover_set"))return 0;
        string key="rogue_"+b.Theme+"_population";
        var rewards=b.Parts.Where(p=>p.key=="immediate_reward"&&p.S("id")==key).ToArray();
        if(rewards.Length!=1||rewards[0].blackboard.Length!=2)return 0;
        decimal n=rewards[0].N("count");
        if(n is <1 or >99||n!=Math.Truncate(n))return 0;
        var token="希望+"+(int)n;
        int at=b.Text.IndexOf(token,StringComparison.Ordinal);
        if(at<0||at!=0&&!"，；。".Contains(b.Text[at-1]))return 0;
        int next=at+token.Length;
        return next==b.Text.Length||"，；。".Contains(b.Text[next])?(int)n:0;
    }
    internal static bool HasMark(RelicShelf shelf)=>shelf.Scene.Theme is 3 or 4&&shelf.Held.Any(x=>
        x.Item.Id==(shelf.Scene.Theme==3?"rogue_3_relic_explore_2":"rogue_4_relic_legacy_157")&&
        x.Item.Name=="坎诺特印记"&&x.Item.Parts.Any(p=>p.key=="gift_on_buy"&&p.N("count")==1&&p.S("id")=="rogue_"+x.Item.Theme+"_population"));
    internal static Range? Preview(MB.Shop s,int hard,RelicShelf shelf,Benefit b,int? price)
    {
        if(!s.Valid||s.Theme!=shelf.Scene.Theme||s.Theme!=b.Theme||!Known(b)||shelf.Missing.Length!=0||
           b.Name=="坎诺特印记"||price is not >0||shelf.Has(b)||MB.Buy(s,price).Status!=MB.Outcome.Enough)return null;
        bool mark=HasMark(shelf);
        if(mark&&s.Echo==2)return null;
        if(Admin(b) is {} card){
            if(s.Echo!=0)return null;
            return Payment(s.Hope,hard,card.Hope,mark?1:0);
        }
        int direct=Direct(b);
        if(direct==0&&b.Parts.Any(p=>p.key is "immediate_cost" or "count_a_to_b" or "item_cover_set"||
            p.key=="immediate_reward"&&p.S("id").EndsWith("_population",StringComparison.Ordinal)))return null;
        return Payment(s.Hope,hard,direct*s.HopeRate,mark?1:0);
    }

    // Do not give a low-impact top item an unconditional spending instruction.
    // Zero-cost drops, short/locked panels, held items, reserves and risks are filtered first.
    internal static bool Priority(RelicLadder.Line row)
    {
        if(row.Pick.Priority is TeamRelics.Tier.Risk or TeamRelics.Tier.Blocked||
            row.ProjectedGrowth||row.GoalReview)return false;
        if(row.Grade is RelicLadder.Band.T0 or RelicLadder.Band.T1)return true;
        if(row.Grade!=RelicLadder.Band.T2)return false;
        if(row.Rescue||row.Promotion)return true;
        bool onDuty=row.Pick.People.Any(z=>z.Contributes&&z.Place is "出战" or "主力");
        return row.Pick.Immediate&&onDuty;
    }
}
