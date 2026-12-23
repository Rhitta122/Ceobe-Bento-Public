// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Tide;
using Meal=Tide.LunchCoach;
namespace Bento.Kitchen;

internal sealed partial class TrayState
{
    readonly HashSet<string> inShop=new(StringComparer.Ordinal);
    readonly ChoiceEvidence purchases=new();
    (int Theme,long Run,DateTime At,int Floor,int Step,string Stage,bool Gone,bool Closed)? visit;
    long revision;
    internal long Revision=>revision;
    internal bool FromShop(string id)=>inShop.Contains(id);
    internal void LeaveShop()
    {
        revision++;
        ClearOffers();
    }
    internal void ClearOffers()
    {
        Selection.Clear();
        inShop.Clear();
        purchases.LeaveShop();
    }
    internal void NewVisit()
    {
        LeaveShop();
        purchases.Reset();
        visit=null;
    }
    internal bool SameVisit(Run r)=>visit==(Meal.Theme,r.Id,r.At,r.Floor,r.Steps.Count,r.StageId,r.MerchantGone,r.Done);
    internal void Bind(Run r)
    {
        var next=(Meal.Theme,r.Id,r.At,r.Floor,r.Steps.Count,r.StageId,r.MerchantGone,r.Done);
        if(visit!=null&&visit!=next)NewVisit();
        visit=next;
        // A purchase in the other pane, consumption or Undo changes the confirmed bag.
        purchases.Reset();
        foreach(var g in r.Bag)
            if(RelicBridge.Match(g) is {} b)purchases.Receive(b.Id,true,false);
        foreach(var id in purchases.Items)RemoveOffer(id);
        foreach(string id in inShop)purchases.Inspect(id);
        revision++;
    }
    internal void RemoveOffer(string id)
    {
        Selection.RemoveAll(x=>x.Candidate.Item.Id==id);
        inShop.Remove(id);
    }
    internal void Inspect(string id,bool fromShop)
    {
        if(fromShop){inShop.Add(id);purchases.Inspect(id);}
        else inShop.Remove(id);
    }
    internal bool Accept(string id,bool confirmed,long expected,bool shop)
    {
        if(expected!=revision||shop!=FromShop(id))return false;
        if(shop&&!Selection.Any(entry=>entry.Candidate.Item.Id==id))return false;
        return purchases.Receive(id,confirmed,shop);
    }
}
