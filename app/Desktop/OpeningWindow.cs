// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // skchr_closur_2, blackboard.cost, then (only on activation) rogue_6_relic_book_1.
    // This counterfactual never credits the subsequent 2s ticks or any post-payment refund.
    internal sealed record OpeningWindow(int Level,int InitialGap,int Book,int Skill,int Before,int After,bool ClearSlot){
        internal int Floor{get;init;}
        internal string LevelName=>Level<=7?Level+" 级":"专 "+(Level-7);
        internal string Caption(string next){
            string gain=Book==0?$"开技 +{Skill}":$"开技 +{Skill}，钝爪-先机 +{Book}";
            string amount=Before>=0?$"未开技也够付，余 {Before} 费":
                $"开技前差 {-Before} 费，"+(After>=0?$"开启后够付，余 {After} 费":$"开启后仍差 {-After} 费");
            if(Floor<0){
                string Paid(int n)=>n<0?$"付后 {n} 费":$"余 {n} 费";
                amount=$"按下限 {Floor}，"+(Before>=Floor?$"未开技也够付，{Paid(Before)}":
                    $"开技前差 {Floor-Before} 费，"+(After>=Floor?$"开启后够付，{Paid(After)}":$"开启后仍差 {Floor-After} 费"));
            }
            if(!ClearSlot)amount="缺部署位，先腾位。回费不能解决";
            return $"{LevelName}试算   /   按基础初始技力还差 {InitialGap} 点。{gain}。只算开启瞬间，下一手{next}，{amount}。";
        }
    }
    internal const string ClosurCheck="可露希尔二技能须手动开启。30 秒内另回 15 费，不能提前用。技能期间在战术点范围内部署，先付全价再返 40%，下一手重看余额。";
    internal static bool CanTrial(Run r,Field v,Landing[] steps){
        if(steps.Length<2||steps[0] is not {Name:"可露希尔",Complete:true}||steps[1].Left==null||steps[1].Free==null)return false;
        const string name="可露希尔";
        int rank=BG.Rank(r,name);
        return rank is 1 or 2&&v.Plan.Skills.TryGetValue(BG.Identity(name),out var use)&&
            use.Slot==2&&People.Value.TryGetValue(name,out var p)&&p.skills.Length>=2&&p.skills[1].key=="skchr_closur_2";
    }
    internal static OpeningWindow? PreviewOpening(Run r,Field v,Landing[] steps,int level){
        if(level is <1 or >10||!CanTrial(r,v,steps)||level>7&&BG.Rank(r,"可露希尔")<2)return null;
        int floor=steps[0].Floor;
        if(floor!=steps[1].Floor||floor!=0&&(floor is not (-3 or -4)||!CanSchedule(r,v)))return null;
        int[] grant={5,5,5,6,6,6,7,8,9,10};
        int[] gap={25,23,21,19,17,15,13,11,9,6};
        int book=Black&&OpenerRelic(r)=="钝爪-先机"?3:0;
        int paid=steps[1].Left!.Value;
        return new(level,gap[level-1],book,grant[level-1],paid,paid+book+grant[level-1],steps[1].Free>=0){Floor=floor};
    }

    static string ClawTip(Run r,Quote q,int? budget,int reserve){
        if(q.Name!="可露希尔"||!Black||q.Grade<1||!q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||
           q.Returning||q.Ticket.Temporary||q.Verb is not ("首招" or "进阶" or "直升")||
           !q.Quoted||q.Price is not int price||price>0&&(budget==null||budget-price<reserve)||
           q.Result.Status is not (Actionability.Take or Actionability.Save)||OpenerRelic(r)!="钝爪-先机")return "";
        return (q.Own?"进阶不会重复领取藏品。":"")+"若带二技能，7 级开技回 7 费，钝爪-先机再回 3 费。快攻先看开技来不来得及，别把 10 费算进起手。";
    }
}
