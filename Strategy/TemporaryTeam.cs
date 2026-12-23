// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Collections.Generic;
using System.Linq;

namespace Bento.Strategy;

public sealed record TemporaryTeam(string[] Picks, int Cost, int? Left, int Gain, int Utility,
    Role[] Improves, Role[] Loses, Plan Assignment);

public sealed partial class Roster
{
    // Single encounter. Never insert these members in the persistent roster.
    // Price, eligibility and remaining slots must be for the same offer screen.
    public TemporaryTeam? Hire(IEnumerable<Bid> offers,int remaining)
    {
        if(remaining<1||remaining>3)return null;
        var pool=offers.ToArray();
        if(pool.Length>8)return null;
        if(pool.Any(b=>b==null||!Valid(b.Member))||pool.DistinctBy(b=>b.Member.Id).Count()!=pool.Length)return null;
        var options=pool.Where(b=>b.Eligible && b.CanField && !b.Promotion
                && b.Cost is >=0 and <=9999 && !members.Any(m=>m.Id==b.Member.Id))
            .OrderBy(b=>b.Member.Id,StringComparer.Ordinal).ToArray();
        if(options.Length==0||Before.Missing.Length+Before.Partial.Length==0)return null;
        int room=Math.Min(remaining,Math.Min(options.Length,cap));
        var layers=new Layer?[room+1];
        layers[0]=Seed(room);
        // At fixed role coverage, occupancy and number of hires only the cheapest
        // assignment can improve a later offer. Scan backwards to prevent repeats.
        for(int i=0;i<options.Length;i++)
        {
            var offer=options[i];
            for(int j=Math.Min(room,i+1);j>0;j--)
                layers[j]=Advance(layers[j-1]!,offer.Member,offer.Cost,layers[j]);
        }
        var winner=layers.Skip(1).SelectMany((layer,i)=>layer!.States.Select(p=>
            (p.Key,p.Value,Hires:i+1,Net:p.Value.Value-Before.Score-p.Value.Spent*5)))
            .Where(x=>x.Net>0).OrderByDescending(x=>x.Net).ThenBy(x=>x.Value.Spent)
            .ThenBy(x=>x.Hires).ThenByDescending(x=>x.Key.Used).ThenBy(x=>x.Key.Work).FirstOrDefault();
        if(winner.Net<=0)return null;
        var result=Recover(winner.Key,winner.Value,Before.Limited||layers.Any(l=>l?.Limited==true));
        var picks=options.Select(x=>x.Member.Id).Where(result.Skills.ContainsKey).ToArray();
        int price=winner.Value.Spent;
        var plus=Needs.Where(n=>result.Strength[n.Role]>Before.Strength[n.Role]).Select(n=>n.Role).ToArray();
        var less=Needs.Where(n=>result.Strength[n.Role]<Before.Strength[n.Role]).Select(n=>n.Role).ToArray();
        return new(picks,price,hope-price,result.Score-Before.Score,winner.Net,plus,less,result);
    }
}
