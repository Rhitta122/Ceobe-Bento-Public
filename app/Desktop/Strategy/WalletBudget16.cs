// SPDX-License-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using D=Bento.Strategy.DecisionReview;

namespace Bento.Strategy;

// A relative ranking model has no learned intercept for passing. Value remaining
// purchasing power in the same units as the existing bill, never as a model logit.
internal static class WalletBudget16
{
    internal readonly record struct Balance(int Start,int Keep,int Paid)
    {
        internal int Free=>Math.Max(0,Start-Keep);
        internal int Left=>Free-Paid;
        internal bool Valid=>Start is >=0 and <=9999 && Keep is >=0 and <=999 && Paid>=0 && Left>=0;
    }

    // Pairwise ranking only. Invariance to a common intercept, permutation and
    // positive scale. A single comparable item or a tie gets no learned advantage.
    // No invented level, unpriced pair, or fall-through between different themes.
    static double[]? Relative(double?[] values)
    {
        if(values.Any(x=>!x.HasValue||!double.IsFinite(x.Value)))return null;
        var order=values.Select((v,i)=>(v,i)).OrderBy(x=>x.v).ToArray();
        var result=new double[order.Length];
        if(order.Length<2)return result;
        for(int i=0,j;i<order.Length;i=j){
            for(j=i+1;j<order.Length&&order[j].v==order[i].v;j++){}
            double delta=(i+j-order.Length)/(double)(order.Length-1);
            for(int k=i;k<j;k++)result[order[k].i]=delta;
        }
        return result;
    }

    // Spend eligibility is independent of the ranker's intercept. One clear
    // direct resource counts as one verified use, never as several operators.
    // Other currencies, redemption plans and bundles stay with their own solver.
    internal static double[]? Shelf(D.Frame f,Func<D.Option,double?>? rank=null)
    {
        if(f.Theme is <3 or >6||f.Limited||f.Options.Count<2||
           f.Kind is not (D.Task.Store or D.Task.Reward))return null;
        bool store=f.Kind==D.Task.Store;
        if(store&&(f.Cash==null||f.Options.Count(x=>x.Action=="leave")!=1))return null;
        var items=f.Options.Where(x=>x.Action!="leave").ToArray();
        if(items.Length==0||items.Any(x=>x.Action!=(store?"buy":"take")||x.Risk>0||
           !double.IsFinite(x.Prior)||!double.IsFinite(x.Charged)||x.Charged<0||
           !(store&&x.PartyResource&&x.Hope>=0||x.TeamEffect&&x.Coverage>=1&&x.Hope==0)))return null;
        var rel=Relative(items.Select(x=>rank==null?0d:rank(x)).ToArray());
        if(rel==null)return null;
        var scores=new List<double>();

        foreach(var x in f.Options){
            bool skip=x.Action=="leave";
            if(skip&&(!store||x.Cost!=0)||!store&&x.Cost!=0)return null;
            double carry=0,refund=0;
            if(store){
                var wallet=new Balance(f.Cash!.Value,f.Keep,x.Cost);
                if(!wallet.Valid||wallet.Start-x.Cost!=x.Left||!skip&&x.Cost<=0)return null;
                // Undo only the price component already present in the confirmed
                // team-effect tie. Budget for planned refreshes as well as reserves.
                refund=x.Charged;
                carry=-(double)Bento.Strategy.RelicLadder.Tie(0,0,wallet.Left,wallet.Free);
            }
            double benefit=skip||x.DeferredHope?0:x.PartyResource?1:x.Prior+refund;
            scores.Add(carry+benefit);
        }
        // A relative model may pick among individually justified purchases.
        // It has no evidence about buying vs saving. An action-value policy
        // may instead score the full frame, including leave, via DecisionReview.
        if(rank!=null&&rel.Any(x=>x!=0)){
            int pass=store?f.Options.ToList().FindIndex(x=>x.Action=="leave"):-1;
            var safe=Enumerable.Range(0,scores.Count)
                .Where(i=>i!=pass&&(!store||scores[i]>scores[pass]+1e-9)).ToArray();
            if(safe.Length>1){
                var original=scores.ToArray();
                var order=safe;
                // Preserve truly indistinguishable winners as ties.
                for(int i=0;i<order.Length;i++){
                    int k=order[i];int bucket=0;
                    for(int j=0;j<order.Length;j++){
                        int other=order[j];
                        int cmp=rel[k>pass&&pass>=0?k-1:k].CompareTo(rel[other>pass&&pass>=0?other-1:other]);
                        if(cmp>0||cmp==0&&original[k]>original[other]+1e-9)bucket++;
                    }
                    scores[k]=(store?original[pass]:0)+1+bucket;
                }
            }
        }
        return scores.ToArray();
    }
}
