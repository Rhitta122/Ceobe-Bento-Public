// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // Keep a change of path separate from the 16 packed role flags. It does
    // not count as a second attacker, airborne hit, stun or forced interrupt.
    internal static bool Wood(string? id)=>Catalog.Sami&&id is "ro3_b_5" or "ro3_b_5_b";
    static bool CanCall(string n,int slot,int rank,string id)=>
        People.Value.TryGetValue(n,out var actor)&&slot>0&&slot<=actor.skills.Length&&
        actor.skills[slot-1] is {} s&&s.key==id&&s.phase<=rank;

    internal const string ExusiaiFacing="先看射程内仇恨最高的友方，别抽走单奶或主力的攻速。";
    internal const string ExusiaiOrder="克雷松落点进射界后，先开二技能，等起手动作将结束再点设施。";
    // Stage & skill dependent. No inference of stage, facing or live charge.
    internal static string SentinelFire(Run r,Field f,Pursuit p){
        const string name="新约能天使";
        if(!Catalog.Sami||p.Stage!="ro3_b_6_b"||!p.Comparing||!p.Certain||p.GuardRoad||
           f.Target?.id!=p.Stage||r.Done||f.Plan.Limited||p.Excluded.Contains(name)||
           !f.Active.Contains(name)||!BattleAllowed(r,name)||BG.Away(r,name)||BG.Rank(r,name)<1||
           !CanCall(name,2,1,"skchr_angel2_2")||f.Plan.Skills.GetValueOrDefault(name)?.Slot!=2||
           Pinned(r,f.Target,name) is >0 and not 2)return "";
        var scope=r.Team.Contains(name)?"编队中":"若本战带上";
        return scope+"新约能天使 S2，"+ExusiaiFacing+ExusiaiOrder+
            "若她还要打无人机，先找人接班。";
    }

    // For the two audited maps, count the operator's normal aerial attack
    // when bringing skill two. The cat grants neither an AA shot nor a body.
    // Keep the role model on unaudited stages unchanged.
    static Ability CatOwner(Ability s)=>s with{Primary=s.Primary|Role.Air,Conditional=s.Conditional&~Role.Air};
    internal static Member WoodEquip(Stage? t,Member m)
    {
        if(!Wood(t?.id)||m.Id!="酒神"||!CanCall(m.Id,2,1,"skchr_phatm2_2"))return m;
        var call=m.Options.FirstOrDefault(s=>s.Slot==2);
        // Only prefer this skill when it dominates the other unpinned choices
        // on the standard duties. Explicit pins always win in Equipped.
        if(call==null||m.Options.Any(a=>(a.Primary&~call.Primary)!=0||
            (a.Conditional&~(call.Primary|call.Conditional))!=0))return m;
        return m with{Options=new[]{CatOwner(call)}};
    }
    internal sealed record LurePlan(bool Search,string Advice,string Where);
    internal static LurePlan? Lure(Run r,Field f,Pursuit p)
    {
        if(!Wood(p.Stage)||r.Done||!CanCall("酒神",2,1,"skchr_phatm2_2"))return null;
        bool Here(string name)=>f.Active.Contains(name)&&!p.Excluded.Contains(name)&&
             !BG.Away(r,name)&&BattleAllowed(r,name)&&!OneBattle(r,name);
        bool Has(string name,int k)=>f.Plan.Skills.TryGetValue(name,out var s)&&s.Slot==k;
        bool air=p.Stage=="ro3_b_5_b"||p.Variants.Contains("ro3_b_5_b");
        bool missAir=air&&!f.Plan.Skills.Values.Any(s=>s.Coverage(Role.Air)==2);
        string where=p.Certain?(air?"左上":"右上"):"实际";
        string card="酒神（精一 · 二技能）";
        if(!p.Comparing||f.Target?.id!=p.Stage)
            return new(false,"后续木裂可用"+card+"诱导。先按眼前关比较。",where);
        if(Here("酒神")){
            int rank=BG.Rank(r,"酒神");
            int pin=Pinned(r,f.Target,"酒神");
            string text=rank<1?"先核酒神精英阶段，精一才有猫。":
                pin is >0 and not 2?"酒神已锁 "+pin+" 技，换成二技能再看诱导。":
                !Has("酒神",2)?"酒神已招，先核编队位和二技能，别重复花希望。":
                "酒神二技能已能诱导。先留猫和费用，这招精一就能用。";
            return new(false,text,where);
        }
        if(Here("圣聆初雪")&&CanCall("圣聆初雪",3,BG.Rank(r,"圣聆初雪"),"skchr_sbell2_3")){
            string note=Has("圣聆初雪",3)?"圣聆初雪三技能可诱导，先核她周围的通路。":
                Pinned(r,f.Target,"圣聆初雪")>0?"圣聆初雪锁了别的技能。先比较解锁换三技能的代价。":
                "先核圣聆初雪能否进编队带三技能，别同时算两招。";
            return new(false,note+"若要远处反复落猫再看酒神。",where);
        }
        if(BG.Members(r).Contains("酒神"))return new(false,"酒神暂不在可用名单。先核归队，给木裂留后手。",where);
        if(!p.CanGuide||Life(r) is not >3)return new(false,"先核队伍和生存，再看辅助券的"+card+"。",where);
        if(missAir)return new(false,"先补能打空中的人，再抓酒神。猫不能代打炮火中枢。",where);
        if(f.Fit.Capacity>0&&f.Plan.Skills.Count>=f.Fit.Capacity)
            return new(false,"先找可替换的编队位，再看酒神二技能。",where);
        if(Hope(r)==null)return new(false,"辅助券留意"+card+"，核实希望后再算。",where);
        string other=Here("圣聆初雪")?"。也可比较圣聆初雪进阶开三技能":"";
        return new(true,"辅助券先看"+card+"，争取第二轮输出"+other+"。",where);
    }

    // Plain first recruitment only. A discount or a temporary offer belongs
    // to the voucher where the player actually saw it, not to the next one.
    internal static int? CatPrice(Run r,Field f,Slate? slate=null)
    {
        if(f.Prep is not {CanGuide:true} p||Lure(r,f,p) is not {Search:true}||
           slate!=null&&(slate.Skipped.Length!=0||slate.Options.Length==0||
              slate.Options.Any(q=>q.Name=="酒神"||!q.Quoted||q.Result.Status==Actionability.Invalid)))return null;
        return SnowPrice(r,6);
    }

    internal static string CatPlay(LurePlan q)=>"先部署酒神预热。猫基础 5 费，落地起再部署 25 秒。选远离"+q.Where+
        "蓝门的可达格，拉木裂回火力区。最多引 4 个，最久 10 秒，杂兵先到会提前收猫。";

    static Quote[] TacticOrder(Run r,Field f,Quote[] order,Voucher type,bool incomplete)
    {
        if(type!=Voucher.Normal||incomplete||f.Prep is not {CanGuide:true} p||
           Lure(r,f,p) is not {Search:true}||order.Length==0||
           order.Any(q=>!q.Quoted&&q.Result.Status is Actionability.Take or Actionability.Save or Actionability.Verify))
            return order;
        var wine=order.FirstOrDefault(o=>o.Name=="酒神");
        if(wine==null||wine.Own||wine.Returning||!wine.Fits||!wine.Quoted||wine.Grade<1||
           !wine.Result.Bid.Eligible||!wine.Result.Bid.CanField||wine.Result.Status is not (Actionability.Take or Actionability.Save)||
           wine.Price is not int price||wine.Result.Left==null||price>FreeHope(r)||wine.Result.Limited||
           wine.Result.Bid.Member.Options.FirstOrDefault(x=>x.Slot==2) is not {} cat)return order;
        // One stage-specific job, capped at the same value as a single
        // conditional weight-30 duty. No probability, no annual co-pick / win-rate term.
        var bid=wine.Result.Bid with{Fit=60,Member=wine.Result.Bid.Member with{Options=new[]{CatOwner(cat)}}};
        var score=f.Fit.Evaluate(bid,out var after);
        if(score.Status!=Actionability.Take||score.Slot!=2||score.Limited||score.Loses.Length!=0||
           after is not {Limited:false}||!CounterLine.Protects(f.Plan,after))return order;
        var cover=CounterLine.Assign(p.Match.Posts,after.Skills,p.Excluded);
        if(!cover.Keeps(p.Line))return order;
        var old=order[0];
        // Never drop an independent assigned post for the lure. Conditional
        // burst on a slower is not a substitute for steering a running boss.
        if(old.Spend&&old!=wine&&old.Proposed is {} given){
            if(!CounterLine.Protects(given,after)||!cover.Keeps(CounterLine.Assign(p.Match.Posts,given.Skills,p.Excluded)))return order;
            if(old.Price<price&&score.Utility<=old.Result.Utility)return order;
            if(old.Result.Utility>score.Utility){
                // Prefer the verified path change over a conditional burst tag
                // only within the same price and job. Never trade a full role.
                if(old.Price!=price||BG.Actors[old.Name].job!="辅助"||f.Fit.Needs.Any(n=>
                    given.Strength[n.Role]>after.Strength[n.Role]&&
                    (n.Role!=Role.Burst||given.Strength[n.Role]!=1)))return order;
            }
        }
        var candidate=wine with{Result=score,Proposed=after,Mechanism="酒神二技能 · 用猫诱导木裂回穿火力区，另留爆发。"};
        var tested=order.Select(o=>o==wine?candidate:o).ToArray();
        var ranks=RelicBridge.Reorder(r,f,tested,false,f.Fit);
        candidate=ranks.Single(z=>z.Name=="酒神");
        if(candidate.Impact?.Effect?.LostSurvival==true||candidate.Impact?.Change<0||
           old.Spend&&old!=wine&&old.Impact?.Change>0&&old.Result.Utility+old.Impact.Change>score.Utility)return order;
        // Preserve the existing rival order and the recorded voucher. Only
        // the successful specialised comparison crosses ordinary utility ties.
        return new[]{candidate}.Concat(order.Where(x=>x!=wine)).ToArray();
    }
}
