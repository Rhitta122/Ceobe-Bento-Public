// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Bento.Strategy;

// Deterministic operating policy. No fitted coefficients, player history, sampling
// or search budget changes. A legal route must already exist in the host planner.
internal static class RouteEconomy
{
    internal readonly record struct Evaluation(int First,double Base,int Adjustment,
        int Battles,int Hard,int Opening,string Why)
    {
        public double Total=>Base+Adjustment;
        internal bool SafeAgainst(Evaluation original)=>Battles<=original.Battles &&
            Hard<=original.Hard && Opening<=original.Opening;
    }
    internal sealed record Audit(int Theme,string Status,int Offered,Evaluation[] Eligible,int Selected);
    [ThreadStatic] static List<Audit>? audit;
    [ThreadStatic] static bool disabled;
    internal static T Compare<T>(bool enabled,List<Audit> log,Func<T> solve){
        if(audit!=null)throw new InvalidOperationException("Nested route comparison");
        audit=log;disabled=!enabled;
        try{return solve();}finally{disabled=false;audit=null;}
    }

    // A chance to prepare BEFORE contact is valuable. Do not assume any healing,
    // purchase, recruited unit, drop or dispatch result. Repeated opportunities
    // do not stack. Assess risk from the whole visible itinerary.
    internal struct Sequence
    {
        int battles,hard,opening,count,consecutive;
        bool previousFight,canPrepare,prepared,dispatch,shortHanded;
        internal void Visit(bool fight,bool severe,bool support,bool send=false){
            if(count++==0)opening=severe?2:fight?1:0;
            if(fight){
                if(battles++==0)prepared=canPrepare;
                if(previousFight)consecutive++;
                if(severe)hard++;
                if(dispatch)shortHanded=true;
            }
            previousFight=fight;
            canPrepare|=support;
            dispatch|=send;
        }
        internal Evaluation Finish(int first,double prior,int unit,bool fragile,bool thin,string currency){
            int delta=0;
            string why="";
            if(prepared){delta+=fragile?3:1;why+="首战前有补给机会。";}
            if(shortHanded){delta-=2;why+="派遣后还有战斗，留意人手。";}
            if(consecutive>0){delta-=Math.Min(2,consecutive)*(fragile?2:1);why+="途中连续作战。";}
            if(thin){delta-=2;why+=currency+"余量紧。";}
            return new(first,prior,Math.Clamp(delta,-4,3)*unit,battles,hard,opening,why);
        }
    }

    // Do not substitute a different suffix of the same first step. Preserve the
    // original order on equal value. Reject unsafe originals rather than silently
    // treating an unverified option as the zero point for comparison.
    internal static string Rank<T>(int theme,IList<T> routes,bool protect,Func<T,Evaluation?> assess){
        List<Evaluation>? rows=audit==null?null:new();
        string Complete(string status,int best=0){
            audit?.Add(new(theme,status,routes.Count,rows!.ToArray(),best));
            return "";
        }
        if(disabled)return Complete("off");
        if(audit==null&&routes.Count<2)return "";
        if(protect||routes.Count==0||assess(routes[0]) is not Evaluation baseline)return Complete("protected");
        rows?.Add(baseline);
        int lead=0,eligible=1,selected=0;
        var winner=baseline;
        for(int i=1;i<routes.Count;i++){
            if(assess(routes[i]) is not Evaluation candidate||candidate.First==baseline.First||
                !candidate.SafeAgainst(baseline))continue;
            rows?.Add(candidate);
            if(candidate.Total>winner.Total+1e-9){
                lead=i;winner=candidate;selected=eligible;
            }
            eligible++;
        }
        Complete(eligible==1?"no-alternative":lead==0?"agreed":"changed",selected);
        if(lead==0)return "";
        DecisionReview.Lead(routes,lead);
        return winner.Why.Length>0?"整路比较，"+winner.Why:"另一条路要留意，"+baseline.Why;
    }
}
