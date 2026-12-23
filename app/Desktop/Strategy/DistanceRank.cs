using System;
namespace Bento.Strategy;

public static partial class RoutePlanner
{
    // A ridge fit on simulated, fully revealed walking routes. Used only for pruning.
    // Never feeds a player's outcomes, cell labels, balances, or terminal reward.
    private static double Learned(Graph g, Node n)
    {
        var e=g.E;var k=n.K;int d=g.Distance[k.At];int spare=Math.Max(0,k.AP-d);
        if(d>=1000 || k.Fog>0)return Estimate(g,n);
        if(d>k.AP)
        {
            int budget=k.AP;
            for(int i=0;i<e.Cells.Length;i++)
                if(!k.Seen.Has(i))budget+=e.Cells[i].Type==Place.Scout?1:e.Cells[i].Source&&e.Civilization?2:0;
            if(d>budget)return n.Value-10000;
        }
        int one=0,sum1=0,two=0,sum2=0,light=0;
        var scanned=k.Seen;
        int Value(int i)=>Math.Max(0,Rewards.Value(e,e.Cells[i].Type,Gear.Walk,true,k.Coins,k.Hope,k.Life,k.Shield,false));
        foreach(var j in g.Roads[k.At]) if(!scanned.Has(j)) {
            scanned=scanned.Add(j);
            int v=Value(j);one=Math.Max(one,v);sum1+=v;
            if(e.Cells[j].Type==Place.Scout)light++;
        }
        foreach(var j in g.Roads[k.At])foreach(var i in g.Roads[j])if(!scanned.Has(i)){
            scanned=scanned.Add(i);int v=Value(i);two=Math.Max(two,v);sum2+=v;
        }
        return n.Value + 1.21266*k.AP + 1.66851*Math.Min(10,d) + 3.63386*spare +
            .19232*one + .24475*sum1 + 2.17009*light + .03488*two + .08143*sum2 -
            2.29448*e.Risk - .09313*spare*e.Risk - .5716;
    }
}
