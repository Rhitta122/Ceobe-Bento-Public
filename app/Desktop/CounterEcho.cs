// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // In 畸症 the first skill uses attack recovery and repeat binds.
    // It cannot stand in for treatment, a dedicated AA lane, or phase two.
    internal const string EchoMove="酒神一技能 · 持续打到本体时争取束缚窗口，转阶段交给治疗。";
    static bool AtCore(Pursuit p)=>Black&&p.Stage=="ro6_b_6"&&p.Certain&&p.Comparing;
    static bool EchoMatches()=>CanCall("酒神",1,1,"skchr_phatm2_1")&&
        People.Value["酒神"].skills[0] is {l7:{type:"INCREASE_WHEN_ATTACK",init:0,total:3},m3:{init:2,total:2}};
    static bool LockRisk(Run r,string name,bool pending)
    {
        // Assignment of the next recruit is not inferred from seeing a relic.
        if(!Black)return false;
        foreach(var g in r.Bag.Where(g=>!g.used&&(g.id=="rogue_6_relic_assign_10"||g.name=="指中狼"))){
            if(g.Recipients==null||g.Recipients.Length!=1||!BG.Members(r).Contains(g.Recipients[0]))return pending||BG.Members(r).Contains(name);
            if(g.Recipients.Contains(name))return true;
        }
        return false;
    }

    internal static string CoreAdvice(Run r,Field f,Pursuit p)
    {
        if(!AtCore(p)||!p.CanGuide||f.Target?.id!=p.Stage||!EchoMatches()||r.Done||VerifyFirst(r))return "";
        if(LockRisk(r,"酒神",true))return "先核「指中狼」归属。若锁住酒神的技能，不要按一技能能束缚来排。";
        if(BG.Members(r).Contains("酒神")){
            if(!f.Active.Contains("酒神")||p.Excluded.Contains("酒神")||BG.Away(r,"酒神")||
               OneBattle(r,"酒神")||!BattleAllowed(r,"酒神"))return "酒神当前不可借用，先核出战名单。";
            if(BG.Rank(r,"酒神")<0)return "先核酒神精英阶段，再看一技能的攻击回技。";
            if(Pinned(r,f.Target,"酒神")>1)return "酒神锁了别的技能。想延长本体停留可比较一技能，换技后再看原分工。";
            if(f.Plan.Skills.GetValueOrDefault("酒神")?.Slot!=1)
                return "酒神已招。先核一技能能否入队，别为已有的束缚再买进阶。";
            return "酒神一技能朝本体来路，队友清开杂兵。7 级起手差 3 技力，专三初始已满。两档都束缚 3 秒，攻回断档或转火会漏控。";
        }
        if(p.Gap!=Role.None||Life(r) is not >3)return "先备分散治疗、承伤和对空，再考虑酒神一技能留住本体。";
        if(f.Fit.Capacity>0&&f.Plan.Skills.Count>=f.Fit.Capacity)return "想用酒神一技能前先找空位，别抽走治疗、承伤和对空。";
        return "辅助券可看酒神一技能。精一可用，靠攻击回技，不能替代两路治疗。";
    }

    // A free entry or a strictly like-for-like ticket can break a tie.
    // No extrapolated percent benefit, no off-branch boost for a familiar name.
    internal static Quote[] CoreOrder(Run r,Field f,Quote[] order,Voucher type,bool incomplete)
    {
        if(!Black||f.Prep is not {CanGuide:true} p||!AtCore(p)||f.Target?.id!=p.Stage||
           type is not (Voucher.Normal or Voucher.Retrieved)||incomplete||order.Length==0||
           Life(r) is not >3||p.Gap!=Role.None||!EchoMatches()||LockRisk(r,"酒神",true)||
           BG.Members(r).Contains("酒神")||VerifyFirst(r)||ChainLocked(r)||r.Done||
           order.Any(q=>q.Fits&&q.Result.Bid.Eligible&&(!q.Quoted||q.Result.Status==Actionability.Verify)))return order;
        var wine=order.FirstOrDefault(q=>q.Name=="酒神");
        if(wine==null||wine.Own||wine.Returning||!wine.Fits||!wine.Quoted||wine.Grade<1||
           !wine.Result.Bid.Eligible||!wine.Result.Bid.CanField||wine.Result.Status is not (Actionability.Take or Actionability.Save)||
           wine.Result.Left==null||wine.Price is not int fee||FreeHope(r) is not int spare||fee>spare||wine.Result.Limited||
           wine.Result.Bid.Member.Options.FirstOrDefault(a=>a.Slot==1) is not {} echo)return order;
        var rival=order[0];
        if(fee>0&&(!rival.Spend||rival.Price!=fee||!wine.Spend||rival.Result.Utility!=wine.Result.Utility||
            BG.Actors[rival.Name].job!="辅助"))return order;
        if(rival.Spend&&(rival.Proposed is not {Limited:false}||rival.Impact?.Change>0||rival.Result.Loses.Length!=0))return order;
        if(f.Fit.Capacity>0&&f.Plan.Skills.Count>=f.Fit.Capacity)return order;
        // One point breaks a zero-cost tie only when the stand-in is genuinely in the after plan.
        var bid=wine.Result.Bid with{Fit=fee==0?Math.Max(1,wine.Result.Bid.Fit):wine.Result.Bid.Fit, Member=wine.Result.Bid.Member with{Options=new[]{echo}} };
        var review=f.Fit.Evaluate(bid,out var plan);
        if(plan is not {Limited:false}||review.Slot!=1||review.Limited||review.Loses.Length!=0||
           review.Status!=Actionability.Take||review.Gain<0||
           fee>0&&review.Utility<rival.Result.Utility)return order;
        bool Protect(Plan baseline)=>CounterLine.Protects(baseline,plan)&&
            !f.Fit.Needs.Any(n=>baseline.Strength[n.Role]>plan.Strength[n.Role])&&
            CounterLine.Assign(p.Match.Posts,plan.Skills,p.Excluded).Keeps(CounterLine.Assign(p.Match.Posts,baseline.Skills,p.Excluded));
        if(!Protect(f.Plan)||rival.Spend&&!Protect(rival.Proposed!))return order;
        var use=wine with{Result=review,Proposed=plan,Mechanism=EchoMove};
        var rerun=RelicBridge.Reorder(r,f,order.Select(q=>q==wine?use:q).ToArray(),false,f.Fit);
        use=rerun.Single(q=>q.Name=="酒神");
        if(use.Impact?.Effect?.LostSurvival==true||use.Impact?.Change<0||
           rival.Spend&&rival!=wine&&(rival.Result.Utility>review.Utility||rival.Price==0&&rival.Result.Gain>review.Gain))return order;
        return new[]{use}.Concat(order.Where(q=>q!=wine)).ToArray();
    }
}
