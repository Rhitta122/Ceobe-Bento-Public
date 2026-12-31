// SPDX-License-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Balance=Bento.Strategy.WalletBudget16.Balance;
using P=Tide.PickDecision13;

namespace Tide;

// A relative ranking model has no learned intercept for passing. Value remaining
// purchasing power in the same units as the existing bill, never as a model logit.
internal static class ActionBudget16
{
    internal static (double low,double high)[]? Bounds(P.Context c,IReadOnlyList<P.Option> decision,
        Func<P.Context,P.Option,double?>? rank,bool boundMissingLevels)
    {
        // A missing level need not veto the other rows if the caller can
        // evaluate every level on a pure, fixed model. Never persist a trial level.
        var span=new (double low,double high)[decision.Count];
        for(int i=0;i<decision.Count;i++){
            var x=decision[i];
            bool sweep=boundMissingLevels&&rank!=null&&x.Level==null;
            double min=double.PositiveInfinity,max=double.NegativeInfinity;
            for(int level=1;level<=(sweep?90:1);level++){
                var v=rank==null?0d:rank(c,sweep?x with{Level=level}:x);
                if(v is not double d||!double.IsFinite(d))return null;
                min=Math.Min(min,d);max=Math.Max(max,d);
            }
            span[i]=(min,max);
        }
        return span;
    }

    internal static P.Value[]? Recruit(P.Context c,IReadOnlyList<P.Option> rows,
        Func<P.Context,P.Option,double?>? rank,bool boundMissingLevels=false,Action<string>? clearWinner=null)
    {
        if(rows.Count<2||!rows[^1].Save||rows.Count(q=>q.Save)!=1)return null;
        var decision=rows.Take(rows.Count-1).ToArray();
        var span=Bounds(c,decision,rank,boundMissingLevels);
        if(span==null)return null;
        // A relative rank is not a score for passing. Compare the quote to
        // saving first. Among positive, verified choices let the scorer decide,
        // using the local utility only to resolve identical ranks.
        var values=new P.Value[rows.Count];
        for(int i=0;i<rows.Count;i++){
            var opt=rows[i];
            if(opt.Cost is not int cost||opt.Left!=c.Hope-cost)return null;
            var cash=new Balance(c.Hope,c.Reserve,cost);
            if(!cash.Valid||opt.Save&&cost!=0)return null;
            if(opt.Save||opt.Net<=0||opt.Benefit<=0){
                decimal n=opt.Save?0:Math.Min(0,opt.Net);
                values[i]=new(n,n,opt.Save?"保留可用希望 "+cash.Left:"当前补位不足以抵消占用");
                continue;
            }
            int ahead=0,possible=0;
            for(int j=0;j<decision.Length;j++){
                if(i==j||decision[j].Net<=0||decision[j].Benefit<=0)continue;
                bool Beats(double x,double y)=>x>y||x==y&&opt.Net>decision[j].Net;
                if(Beats(span[i].low,span[j].high))ahead++;
                if(Beats(span[i].high,span[j].low))possible++;
            }
            values[i]=new(1+ahead,1+possible,$"扣除预留后剩 {cash.Left}，本次净收益 {opt.Net}");
        }
        // A budget-only ordering or equal weights cannot override a cheaper
        // equivalent. Require strict separation for all allowed levels.
        if(rank!=null&&clearWinner!=null&&decision.Length>1)
            for(int i=0;i<decision.Length;i++)
                if(values[i].Lower>0&&decision[i].Name is string name&&
                   span.Where((_,j)=>i!=j).All(x=>x.high<span[i].low)){
                    clearWinner(name);break;
                }
        return values;
    }
}
