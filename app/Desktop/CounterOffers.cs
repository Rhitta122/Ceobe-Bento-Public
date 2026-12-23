// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;
internal static partial class LunchCoach
{
    // Look-up examples, not a prediction of who will appear. A real proposal
    // always goes through Compare with the current offer and phase.
    internal static string ExamplesFor(Run r,Field f,Pursuit p)
    {
        var suggestions=Leads(r,f,p);
        return suggestions.Length==0?"":"分工示例    "+string.Join("  /  ",suggestions)+"。以本券和解锁阶段为准。";
    }

    internal static string CompareCounter(Run r,Field f,Slate slate,HopeBudget.Aim aim)
    {
        if(f.Prep is not {CanGuide:true} p||slate.Skipped.Length>0||slate.Options.Length==0||
           aim.Here!=null||!aim.Valid||VerifyFirst(r)||slate.Hire!=null)return "";
        var front=slate.Options[0];
        int protect=aim.Floor(Math.Clamp(Read(r).ReserveHope,0,999));
        if(front.Mechanism==EchoMove){
            if(front.Price>0&&front.Result.Left<protect)return p.Label+" · 先留目标希望，不为束缚动预留。";
            return p.Label+" · 可用酒神一技能的束缚争取输出时间。"+(front.Price==0?"不花希望，仍会用掉这张券。":"别为束缚挤掉对空和治疗。");
        }
        if(front.Mechanism!=""){
            if(front.Price>0&&front.Result.Left<protect)return p.Label+" · 酒神能改道，但会挤占后续目标，先留希望。";
            return p.Label+" · 首看酒神二技能。精一就能用猫改变木裂路线，不必等精二。";
        }
        if(p.Gap==Role.None)return "";
        if(SwapFirst(r,f,p) is {Length:>0} free)return free;
        bool Good(Quote q)=>q.Counter is {Clean:true}&&q.Result.Left>=protect;
        var other=slate.Options.Where(Good).OrderByDescending(q=>q.Counter!.Cover.Score)
            .ThenBy(q=>q.Price).FirstOrDefault();
        if(other==null){
            if(slate.Options.Any(o=>o.Counter is {Clean:true}&&o.Result.Left<protect))
                return p.Label+" · 补位会挤占目标希望，先比较过渡。";
            return "";
        }
        var change=other.Counter!.Change;
        string payment="花 "+other.Price+" 余 "+other.Result.Left+" 希望";
        if(ReferenceEquals(front,other))
            return p.Label+" · "+change+"，"+payment+"。";
        if(!front.Spend||!front.Quoted||front.Result.Left<protect||front.Impact?.Effect?.LostSurvival==true||
            front.Proposed is not {} given||other.Proposed is not {} later||
            !CounterLine.Protects(given,later))return "";
        if(front.Counter is {} use&&other.Counter.Cover.Score<=use.Cover.Score)return "";
        var loss=f.Fit.Needs.Where(n=>later.Strength.GetValueOrDefault(n.Role)<given.Strength.GetValueOrDefault(n.Role))
            .Select(n=>n.Role).Take(2).ToArray();
        string trade=loss.Length==0?"，另核输出和换技。":"，会少"+Join(loss)+"。";
        string difference=(other.Price-front.Price) switch{
            >0=>"，多花 "+(other.Price-front.Price),
            <0=>"，省 "+(front.Price-other.Price),_=>"，同价"};
        return "沿途先看"+front.Name+"。若为"+p.Label+"换选，"+change+"，"+payment+difference+trade;
    }

    // For a different ending, never transfer a stage's skill lock, who was
    // sent through a lotus, or availability in the scroll. This is a reminder.
    internal static string Following(Run r,Pursuit current)
    {
        if(r.Done||current.Stage==""||!current.Comparing)return "";
        var chain=Next(r);
        int i=Array.FindIndex(chain,j=>j.Options.Any(a=>a.id==current.Stage));
        if(i<0||i+1>=chain.Length)return "";
        var next=chain[i+1];
        if(Catalog.Sami&&next.Id==3)return "后续三结局先留续航与爆发，确认哨兵再补第二路对空。";
        var branches=next.Options.Select(a=>CounterBook(a.id,r.Difficulty)).ToArray();
        if(next.Preview==null||branches.Length==0||branches.Any(a=>a==null))return "";
        var needs=branches[0]!.Posts.Distinct().Where(a=>branches.All(z=>z!.Posts.Contains(a))).ToArray();
        if(needs.Length==0)return "";
        var carry=needs.Where(a=>current.Match.Posts.Contains(a)).ToArray();
        string hint=carry.Length==0?"另看"+Join(needs,2):"可兼顾"+Join(carry,2);
        return "后续 "+next.Preview.name+" · "+hint+"，到场再核名单，临时人手不预借。";
    }
}
