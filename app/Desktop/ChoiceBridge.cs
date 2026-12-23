// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

// Rebuild from the confirmed run, including after an Undo. No inferred history is saved.
internal static class ChoiceBridge
{
    internal static ChoiceEvidence Recruits(Run run,ISet<string>? fresh=null)
    {
        var ledger=new ChoiceEvidence();
        foreach(var name in BG.Members(run)){
            if(fresh?.Contains(name)==true&&Meal.CanRehire(run,name))continue;
            ledger.Confirm(new(name,null,Direct:BG.Rank(run,name)==2),true);
        }
        return ledger;
    }
    internal static bool Admit(Run run,string name,int? cost,bool promote,bool direct)
        =>Recruits(run).Confirm(new(name,cost,Promotion:promote,Direct:direct),true);

    internal static ChoiceEvidence.Comparison Ticket(Run r,IEnumerable<Meal.Quote> offers,int? balance,int reserve)
    {
        // An entered name or a single OCR frame proves neither end of a scrolled list.
        // Never use estimated prices or unavailable options as known payable bids.
        var rows=offers.ToArray();
        var fresh=rows.Where(q=>q.Returning).Select(q=>q.Name).ToHashSet(StringComparer.Ordinal);
        var cards=rows.Select(q=>new ChoiceEvidence.Card(q.Name,
            q.Quoted&&q.Fits&&q.Result.Bid.Eligible&&q.Result.Bid.CanField?q.Price:null,
            q.Own,q.Ticket.Temporary,q.Ticket.Direct));
        return Recruits(r,fresh).Compare(cards,balance,reserve,bothEnds:false,continuous:false);
    }
    internal static string Payment(ChoiceEvidence.Comparison check,int? balance,int reserve)
    {
        int free=check.WithinBudget.Count(q=>q.Cost==0);
        string label=balance==null?"余额待核 · 确认可免费 "+free+" 人":
            "付得起 "+check.Affordable.Length+" 人    留 "+reserve+" 希望后可付 "+check.WithinBudget.Length+" 人";
        int pending=check.Visible.Count(x=>x.Cost==null);
        return "本次列出 "+check.Visible.Length+" 人    "+label+
            (pending==0?"":"    另有 "+pending+" 人待核价或资格受限");
    }
}
