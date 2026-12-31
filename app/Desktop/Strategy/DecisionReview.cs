// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bento.Strategy;

// Internal, synchronous, single-call experiment. No loaders, network, player settings,
// saved scores or data from a future frame. The caller supplies a scorer, never a new action.
internal static class DecisionReview
{
    internal enum Task { Reward, Store, Route }
    internal sealed record Option(string Key,string Action,int Cost,double Prior,int? Left=null,
        int Hope=0,int Core=0,int Coverage=0,int Risk=0,int? Energy=null,string Detail="")
    {
        internal bool TeamEffect {get;init;}
        // Verified immediate, non-cash resources. Not a speculative operator buff.
        internal bool PartyResource {get;init;}
        internal bool DeferredHope {get;init;}
        internal double Charged {get;init;}
    }
    internal static bool Comparable(RelicLadder.Line line)=>
        line.Pick.Priority is TeamRelics.Tier.Core or TeamRelics.Tier.Focus or TeamRelics.Tier.Useful
        &&line.Grade is RelicLadder.Band.T1 or RelicLadder.Band.T2
        &&line.Pick.Coverage>0&&!line.Minor&&!line.Inspect&&!line.GoalReview&&!line.Rescue
        &&!line.Promotion&&!line.ProjectedGrowth&&line.Pick.Entry.Confirmed;
    internal sealed record Frame(int Theme,Task Kind,string Aim,int? Cash,int Keep,
        IReadOnlyList<Option> Options,string Team="",string Held="",int? Hope=null,int? Life=null,
        int? Floor=null,int? Elites=null,bool Last=false,bool Limited=false);
    internal sealed record Outcome(int Theme,Task Kind,string Reason,int Count,string Original,string Selected);
    sealed record Trial(int Theme,Task Kind,Func<Frame,double[]?> Score,List<Outcome> Log);
    [ThreadStatic] static Trial? active;
    internal static T Compare<T>(int theme,Task kind,Func<Frame,double[]?> score,
        List<Outcome> log,Func<T> evaluate){
        if(active!=null||theme is <3 or >6)throw new InvalidOperationException();
        ArgumentNullException.ThrowIfNull(score);
        ArgumentNullException.ThrowIfNull(log);
        active=new(theme,kind,score,log);
        try{return evaluate();}
        finally{active=null;}
    }
    // Registered once at startup. An explicit replay trial always takes precedence.
    static (Func<int,Task,bool> CanUse,Func<Frame,double[]?> Score)? published;
    internal static void Register(Func<int,Task,bool> canUse,Func<Frame,double[]?> score)=>published=(canUse,score);
    internal static bool On(int theme,Task kind)=>active is {} a?a.Theme==theme&&a.Kind==kind:published?.CanUse(theme,kind)==true;
    internal static void Skip(int theme,Task kind,string reason){
        if(active!=null&&On(theme,kind))active.Log.Add(new(theme,kind,reason,0,"",""));
    }
    // Index zero is always the result that would have been returned without this trial.
    internal static int Choose(int theme,Task kind,List<Option> choices,string aim,int? cash=null,int keep=0,
        RelicShelf? shelf=null,int? hope=null,int? life=null,int? floor=null,int? elites=null,bool last=false,bool limited=false,
        Action<int[]>? coFirst=null){
        if(!On(theme,kind))return 0;
        var previous=active;
        var t=previous??new Trial(theme,kind,published!.Value.Score,new());
        int Finish(string why,int i=0){
            t.Log.Add(new(theme,kind,why,choices.Count,choices.FirstOrDefault()?.Key??"",choices.ElementAtOrDefault(i)?.Key??""));
            return i;
        }
        if(choices.Count<2)return Finish("no-alternative");
        if(choices.Any(c=>string.IsNullOrEmpty(c.Key)||!double.IsFinite(c.Prior))||
           choices.Select(c=>c.Key).Distinct(StringComparer.Ordinal).Count()!=choices.Count)return Finish("ambiguous");
        var frame=new Frame(theme,kind,aim,cash,keep,Array.AsReadOnly(choices.ToArray()),
            shelf==null?"":string.Join("|",shelf.Roster.Where(p=>p.Lineup&&!p.Away).Select(p=>p.Name)),
            shelf==null?"":string.Join("|",shelf.Held.Select(x=>x.Item.Id)),hope,life,floor,elites,last,limited);
        double[]? values;
        active=null; // A nested baseline query from a scorer must not score itself.
        try{values=t.Score(frame);}
        catch(Exception){return Finish("scorer-failed");}
        finally{active=previous;}
        if(values==null)return Finish("abstained");
        if(values.Length!=choices.Count||values.Any(x=>!double.IsFinite(x)))return Finish("invalid-scores");
        double high=values.Max();
        var winners=Enumerable.Range(0,values.Length).Where(i=>high-values[i]<=1e-9)
            .OrderBy(i=>choices[i].Key,StringComparer.Ordinal).ToArray();
        if(winners.Length!=1){
            // Equal single buys can share one price projection. Never let the
            // list order break a tie with saving, a bundle or another cost.
            var top=choices[winners[0]];
            if(kind!=Task.Store||coFirst==null||winners.Contains(0)||cash==null||top.Cost<=0||
                top.Left!=cash-top.Cost||top.Left<keep||!choices.Any(o=>o.Action=="leave")||
                !winners.All(i=>choices[i] is {Action:"buy",Risk:0,Hope:0,TeamEffect:true,PartyResource:false} item&&
                    item.Cost==top.Cost&&item.Left==top.Left))return Finish("tie");
            int representative=winners[0];
            coFirst(winners);
            return Finish("co-first",representative);
        }
        int best=Array.IndexOf(values,high);
        return Finish(best==0?"agreed":"changed",best);
    }
    internal static void Lead<T>(IList<T> list,int slot){
        if(slot<=0)return;
        T first=list[slot];
        for(int j=slot;j>0;j--)list[j]=list[j-1];
        list[0]=first;
    }

    internal static void Drop(RelicShelf shelf,RelicOutlook plan,RelicLadder.Line[] rows,bool verified){
        var theme=shelf.Scene.Theme;
        if(!On(theme,Task.Reward))return;
        if(!verified||shelf.Missing.Length!=0||rows.Any(x=>x.Pick.Entry.Price!=0)){
            Skip(theme,Task.Reward,"incomplete-or-not-drop");return;
        }
        bool Eligible(RelicLadder.Line row){
            var item=row.Pick.Entry.Candidate.Item;
            return row.Grade is RelicLadder.Band.T1 or RelicLadder.Band.T2&&
                !row.Rescue&&!row.GoalReview&&!row.ProjectedGrowth&&!row.Promotion&&!row.Inspect&&
                row.Pick.Priority is not (TeamRelics.Tier.Risk or TeamRelics.Tier.Blocked)&&
                MarketMargin.Priority(row)&&MarketMargin.Known(item)&&shelf.Item(item.Id)==item&&!shelf.Has(item)&&
                row.Pick.Entry.Candidate.Stacks==null&&row.Pick.Entry.Candidate.Owners?.Length is not >0&&
                !ShopChoice.LifeRisk(shelf,item);
        }
        if(rows.Length==0||!Eligible(rows[0])||plan.LifeNeeded>0||plan.Keep>0){
            Skip(theme,Task.Reward,"protected-or-unverified");return;
        }
        var indices=Enumerable.Range(0,rows.Length).Where(i=>Eligible(rows[i])).ToArray();
        var opts=indices.Select(i=>{
            var a=rows[i];var item=a.Pick.Entry.Candidate.Item;
            var gain=RelicEconomy.Read(item);
            return new Option(item.Id,"take",0,(double)a.Order,shelf.Scene.Coins,gain?.Hope??0,
                a.Pick.CoreCount,a.Pick.Coverage,Detail:$"{a.Grade}|{item.Name}|携带+{gain?.Slots}|部署+{gain?.Deployment}"){TeamEffect=Comparable(a)};
        }).ToList();
        int lead=Choose(theme,Task.Reward,opts,string.Join("|",plan.Needs.Select(x=>x.Name)),
            shelf.Scene.Coins,shelf.Reserve,shelf,life:shelf.Scene.Hearts,floor:plan.Floor,elites:plan.Elites);
        Lead(rows,indices[lead]);
    }
    internal static void Path<T>(int theme,IList<T> candidates,Func<T,bool> safe,
        Func<T,Option> project,string goal,int? floor=null,bool limited=false){
        if(candidates.Count==0||!safe(candidates[0])){
            Skip(theme,Task.Route,"no-safe-baseline");return;
        }
        var indices=Enumerable.Range(0,candidates.Count).Where(i=>safe(candidates[i])).ToArray();
        var input=indices.Select(i=>project(candidates[i])).ToList();
        int index=Choose(theme,Task.Route,input,goal,floor:floor,limited:limited);
        Lead(candidates,indices[index]);
    }
}
