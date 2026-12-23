// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using HB=Bento.Strategy.HopeBudget;
using Meal=Tide.LunchCoach;
namespace Tide;

internal static partial class LunchCoach
{
    // This is a calculation on the current ticket. The name is designated by the player;
    // no future person or cost is inferred from past samples, gifts or the name of a class ticket.
    internal sealed record TargetQuote(Quote Offer,HB.Pick Tag)
    {
        internal string Label=>(Tag.Leg switch{
            HB.Portion.Advance=>"进阶 ",HB.Portion.Both=>"直升抵两项 ",_=>"招募 "
        })+Tag.Name+" · "+Tag.Price;
    }
    internal static IEnumerable<TargetQuote> PricedTargets(Quote q,HB.Aim plan)
    {
        if(!plan.Valid||plan.Goal==0||!q.Quoted||q.Price is not (>=0 and <=9999)||q.Price!=q.Result.Bid.Cost||
            !q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||q.Ticket.Temporary||q.Returning||
            q.Result.Status is Actionability.Invalid or Actionability.Verify or Actionability.OffTeam)
            yield break;
        TargetQuote Tag(HB.Portion leg)=>new(q,new(q.Name,q.Verb,q.Price!.Value,leg));
        if(q.Own&&q.Verb=="进阶"&&q.Grade==2&&plan.Promote>0){
            yield return Tag(HB.Portion.Advance);
            yield break;
        }
        if(q.Own||q.Verb is not ("招募" or "首招" or "直升" or "直升招募")||plan.Later==0)yield break;
        yield return Tag(HB.Portion.Recruit);
        if(plan.Promote>0&&q.Ticket.Direct&&q.Grade==2)yield return Tag(HB.Portion.Both);
    }
    internal static HB.Aim GoalAfter(Quote q,HB.Aim aim)
    {
        if(aim.Here is {} pick&&PricedTargets(q,aim).Any(x=>x.Tag==pick))return HB.Remaining(aim,pick);
        return aim with{ Here=null };
    }
    internal static TargetQuote[] Targets(Run r,Field f,Slate slate,HB.Aim aim)
    {
        if(aim.Goal==0||r.Done||ChainLocked(r)||VerifyFirst(r)||f.TeamOnly||f.Active.Length==0||
            f.Unknown.Length!=0||f.Unverified!=0||slate.Skipped.Length!=0||slate.Hire!=null||
            Hope(r)is not (>=0 and <=9999)||slate.Options.Select(c=>c.Name).Distinct().Count()!=slate.Options.Length)
            return Array.Empty<TargetQuote>();
        return slate.Options.SelectMany(q=>PricedTargets(q,aim)).ToArray();
    }
    internal static (string Title,string Body,string Comparison) ExplainTarget(Run r,Field field,TargetQuote candidate,
        HB.Aim plan,HB.Reading baseNote)
    {
        var tag=candidate.Tag;
        var offer=candidate.Offer;
        var amount=HB.Redeem(Hope(r),Read(r).ReserveHope,plan,tag);
        if(amount is not {} x||!PricedTargets(offer,plan).Any(y=>y.Tag==tag)||x.Cash.Left!=offer.Result.Left)
            return ("重新核价","券面或目标改变，请重新选择。","");
        var b=x.Cash;
        string act=tag.Leg switch{HB.Portion.Advance=>"进阶",HB.Portion.Both=>"同人直升",_=>"招募"};
        string forecast=x.Additional==0?"":x.Additional>0?"，比计划贵 "+x.Additional:"，比计划少花 "+(-x.Additional);
        string cost=(b.Price==0?"不花希望":"实价 "+b.Price)+forecast;
        string name=tag.Name;
        if(b.Left<0||offer.Result.Status==Actionability.CannotPay)return ("希望不足  ·  "+name,act+cost+"，现缺 "+Math.Max(0,-b.Left)+"。未到账的希望先不算。","");
        if(!b.Allowed)return ("保住手动预留",name+act+cost+"，付后余 "+b.Left+"。手动预留 "+b.Hard+" 不自动解除。","");
        string what=x.Remaining.Goal==0?b.Hard>0?"仍留手动预留 "+b.Hard:"不用再为这次留希望":
            x.Remaining.Later>0?"还想留 "+x.Remaining.Later+" 给招募":"还想留 "+x.Remaining.Promote+" 给进阶";
        int gapBefore=Math.Max(0,plan.Floor(b.Hard)-b.Hope),worse=b.Short-gapBefore;
        string left=x.Remaining.Goal!=0&&b.Floor!=x.Remaining.Goal?"，合计保留 "+b.Floor:"";
        string body=act+cost+"，付后余 "+b.Left+"。"+what+left+
            (b.Short==0?"。":"，仍差 "+b.Short+"。");
        bool cautious=true;
        string reason;
        if(offer.Impact?.Effect?.LostSurvival==true)reason="可能跨过生存线，先查承伤。";
        else if(offer.Result.Limited||offer.Proposed is not {Limited:false}||field.Fit.Before.Limited)reason="编队比较不完整，先核对岗位。";
        else if(offer.Result.Loses.Length!=0)reason="还要补回"+Join(offer.Result.Loses)+"。";
        else if(offer.Result.Slot==null)reason="当前方案没排进队，先核实空位和后两战用途。";
        else if(offer.Result.Improves.Length==0||offer.Result.Status!=Actionability.Take)reason=
            "当前补位收益有限，核对技能和后两战再决定。";
        else if(baseNote.Pick is {} urgent&&urgent.Name!=name&&baseNote.For!=Role.None&&
          !offer.Result.Improves.Contains(baseNote.For))reason="另需"+Title(baseNote.For)+"，先看"+urgent.Name+"能否保住这战。";
        else if(worse>0)reason="当前能过就先等，防止挤占后手。";
        else if(b.Short>0)reason="能补"+Title(offer.Result.Improves[0])+"，核对下一步能否补上。";
        else{reason="可补"+Join(offer.Result.Improves)+"。";cautious=false;}
        string comparison=tag.Leg==HB.Portion.Both?"仅按已确认同人直升抵两项。":"";
        if(b.Price==0)comparison+="零费仍占这次机会。";
        if(b.Short>0&&worse==0)comparison+="原计划就差 "+gapBefore+"，这次没让缺口变大。";
        if(b.Short>0&&worse>0)comparison+="比原计划多缺 "+worse+"，别预支升级奖励。";
        if(worse<0)comparison+="缺口从 "+gapBefore+" 缩到 "+b.Short+"。";
        if(x.Remaining.Promote>0&&(offer.Grade==2||BossGuide.Top(BossGuide.Actors[offer.Name])<2))
            comparison+="进阶预算只适合留给别人。";
        return ((cautious?(b.Short>0?"先看缺口  ·  ":"先核用途  ·  "):"目标到券  ·  ")+name,body+reason,comparison);
    }
}
public sealed partial class Shell
{
    Button SelectOnTicket(Meal.TargetQuote[] choices,HB.Aim plan,Action<HB.Aim> change)
    {
        string later="目标在后面";
        string[] labels=new[]{later}.Concat(choices.Select(q=>q.Label)).ToArray();
        var pick=choices.FirstOrDefault(q=>q.Tag==plan.Here);
        void Select(int i){
            if(i>=0&&i<labels.Length)change(plan with{Here=i==0?null:choices[i-1].Tag});
        }
        if(example&&testing){
            testSetFocus=Select;testChoices=choices.Select(q=>q.Tag).ToArray();
        }
        var which=Named(Pick(pick?.Label??later,labels,Select,pick==null?123:196),"留希望 · 本券目标");
        which.ToolTip="目标已在这张券上时选本人，收回相应的假设预算。直升抵两项只用于同一人的招募和进阶。返回第一项可撤销。手动预留不变。";
        which.Margin=M(0,0,5,4);
        return which;
    }
}
