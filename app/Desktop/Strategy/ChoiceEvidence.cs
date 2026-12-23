// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
namespace Bento.Strategy;

// Feed one confirmed run at a time. Never persist a hover as an inventory event.
// A partial sweep can help the player compare visible options, but is not a
// source of negative training labels for the operators outside the viewport.
public sealed class ChoiceEvidence
{
    public sealed record Card(string Name,int? Cost,bool Promotion=false,bool Temporary=false,bool Direct=false);
    public sealed record Comparison(Card[] Visible,Card[] Affordable,Card[] WithinBudget,bool Complete);
    readonly HashSet<string> owned=new(StringComparer.Ordinal),elite=new(StringComparer.Ordinal);
    readonly HashSet<string> inspected=new(StringComparer.Ordinal),items=new(StringComparer.Ordinal);
    public string[] Members=>owned.OrderBy(s=>s,StringComparer.Ordinal).ToArray();
    public string[] Advancements=>elite.OrderBy(s=>s,StringComparer.Ordinal).ToArray();
    public string[] Items=>items.OrderBy(s=>s,StringComparer.Ordinal).ToArray();
    public void Reset(){owned.Clear();elite.Clear();inspected.Clear();items.Clear();}
    public void LeaveShop()=>inspected.Clear();
    // Time to first usable skill only. A known continuous recharge window is
    // required. Do not count SP lockouts, stacking ambiguity or future offers.
    public sealed record FirstCast(decimal Before,decimal After,bool? MeetsNewDeadline);
    public static FirstCast? NaturalWindow(ActorSpec actor,int? slot,decimal? remaining,
        decimal? rate,decimal? change,decimal? deadline,bool continuous)
    {
        if(!continuous||!(slot>0)||Conditional.Natural(actor,slot)!=true||
            !(remaining>0)||!(rate>0)||!(change>0)||deadline<0)return null;
        decimal before=remaining.Value/rate.Value;
        decimal after=remaining.Value/(rate.Value+change.Value);
        return new FirstCast(before,after,deadline.HasValue?after<=deadline&&before>deadline:null);
    }
    public void Inspect(string id){if(!string.IsNullOrWhiteSpace(id))inspected.Add(id);}
    public bool Receive(string id,bool confirmed,bool fromShop)
    {
        if(!confirmed||string.IsNullOrWhiteSpace(id)||(fromShop&&!inspected.Contains(id)))return false;
        if(!items.Add(id))return false;
        inspected.Remove(id);
        return true;
    }
    public bool Confirm(Card choice,bool receipt)
    {
        if(!receipt||choice==null||string.IsNullOrWhiteSpace(choice.Name)||choice.Cost<0)return false;
        if(choice.Promotion)return owned.Contains(choice.Name)&&elite.Add(choice.Name);
        if(!owned.Add(choice.Name))return false;
        if(choice.Direct)elite.Add(choice.Name);
        return true;
    }
    public Comparison Compare(IEnumerable<Card> visible,int? hope,int reserve,bool bothEnds,bool continuous)
    {
        if(reserve<0||hope<0)throw new ArgumentOutOfRangeException();
        var all=visible.Distinct().ToArray();
        bool complete=bothEnds&&continuous&&hope.HasValue&&all.Length>0;
        var allowed=new List<Card>();
        foreach(var group in all.GroupBy(c=>c.Name,StringComparer.Ordinal))
        {
            var card=group.First();
            if(group.Count()!=1||string.IsNullOrWhiteSpace(card.Name)||!(card.Cost>=0)
                ||owned.Contains(card.Name)!=card.Promotion||elite.Contains(card.Name)){
                complete=false;
                continue;
            }
            if(card.Cost==0||card.Cost<=hope)allowed.Add(card);
        }
        // A free choice does not spend already scarce hope.
        return new Comparison(all,allowed.ToArray(),allowed.Where(c=>c.Cost==0||c.Cost<=hope-reserve).ToArray(),complete);
    }
}
