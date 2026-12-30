using System;
using System.Collections.Generic;
using System.Linq;

namespace Bento.Strategy;

// Two encounters, no guessed exchange rates. Action points refer to the
// CURRENT area only. An unverified path or hire is not a zero-cost option.
internal static class ChainBudget
{
    internal readonly record struct Cost(int Coins,int Hope,int Actions)
    {
        internal bool Valid=>Coins is >=0 and <=9999&&Hope is >=0 and <=999&&Actions is >=0 and <=99;
        internal bool Covers(Cost need)=>Coins>=need.Coins&&Hope>=need.Hope&&Actions>=need.Actions;
        internal Cost Ceiling(Cost other)=>new(Math.Max(Coins,other.Coins),Math.Max(Hope,other.Hope),Math.Max(Actions,other.Actions));
        public static Cost operator +(Cost a,Cost b)=>new(checked(a.Coins+b.Coins),checked(a.Hope+b.Hope),checked(a.Actions+b.Actions));
        public static Cost operator -(Cost a,Cost b)=>new(a.Coins-b.Coins,a.Hope-b.Hope,a.Actions-b.Actions);
        internal static Cost? Read(int? coins,int? hope,int? actions){
            if(coins==null||hope==null||actions==null)return null;
            Cost x=new(coins.Value,hope.Value,actions.Value);
            return x.Valid?x:null;
        }
    }

    internal readonly record struct Cash(int? Pocket,int? Vault,int? Appraisal,int? Components)
    {
        internal int? Available(int keep)=>Pocket is >=0 and <=9999&&keep is >=0 and <=9999?Math.Max(0,Pocket.Value-keep):null;
        // Only an explicitly checked, exact half-price sale can use a different
        // inventory debit. Never infer the sold item's value from the totals.
        internal bool Sale(Cash after,int? quote,bool paid,int? halfPriceItem=null)=>
            paid&&quote is >0 and <=9999&&Pocket is >=0 and <=9999&&after.Pocket is >=0 and <=9999&&
            Appraisal is >=0 and <=9999&&after.Appraisal is >=0 and <=9999&&Components is >0 and <=999&&after.Components is >=0 and <=999&&
            (after.Components!=0||after.Appraisal==0)&&
            after.Pocket-Pocket==quote&&Components-after.Components==1&&
            (halfPriceItem==null||halfPriceItem==2*quote)&&Appraisal-after.Appraisal==(halfPriceItem??quote);
    }

    internal sealed record Person(string Id,Role Stable);
    internal sealed record Fit(string[] Assigned, Role[] Gaps)
    {
        internal bool Full=>Gaps.Length==0;
    }
    // Allocate distinct seats even for dual-role operators. An augmenting path
    // can move a generalist to the other job when a specialist is available.
    internal static Fit Match(Person[] crew,Role[] duties)
    {
        if(crew.Length>24||duties.Length>24||crew.Any(p=>string.IsNullOrWhiteSpace(p.Id))||
           crew.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()!=crew.Length||
           duties.Any(r=>r==Role.None||!Enum.IsDefined(typeof(Role),r)))
            throw new ArgumentException("请核对重复身份、所需职责和编队人数");
        var used=Enumerable.Repeat(-1,crew.Length).ToArray();
        bool Assign(int duty,bool[] visited){
            for(int i=0;i<crew.Length;i++){
                if(visited[i]||(crew[i].Stable&duties[duty])==0)continue;
                visited[i]=true;
                if(used[i]<0||Assign(used[i],visited)){used[i]=duty;return true;}
            }
            return false;
        }
        var gaps=new List<Role>();
        for(int j=0;j<duties.Length;j++)if(!Assign(j,new bool[crew.Length]))gaps.Add(duties[j]);
        string[] names=Enumerable.Repeat("",duties.Length).ToArray();
        for(int j=0;j<used.Length;j++)if(used[j]>=0)names[used[j]]=crew[j].Id;
        return new(names,gaps.ToArray());
    }

    internal sealed record Answer(string Label,Cost? Price,bool Verified=true);
    internal sealed record Branch(string Label,Answer[] Options,bool Known=true);
    internal sealed record Reserve(Cost Need,string[] Answers);
    internal sealed record Road(string Label,Cost? Fare,bool Known=true);
    internal sealed record Opening(string Label,Cost? First,Branch[] Later,bool Fits=true);
    internal sealed record Choice(string Opening,string Route,Cost Current,Cost Hold,Cost Left,string[] Responses);
    internal sealed record Outcome(Choice[] Choices,string[] Checks);

    static bool PriceKnown(Cost? x)=>x is {Valid:true};
    static void Keep(List<Reserve> rows,Reserve value)
    {
        if(rows.Any(x=>value.Need.Covers(x.Need)))return;
        rows.RemoveAll(x=>x.Need.Covers(value.Need));rows.Add(value);
    }
    // Branches are alternatives, not sequential purchases. For every branch
    // at least one fully checked response must remain possible after paying.
    internal static Reserve[] Backwards(Branch[] branches){
        if(branches.Length==0||branches.Any(b=>!b.Known||string.IsNullOrWhiteSpace(b.Label)))return Array.Empty<Reserve>();
        var table=new List<Reserve>{new(default,Array.Empty<string>())};
        foreach(var b in branches){
            var choices=b.Options.Where(x=>x.Verified&&PriceKnown(x.Price)&&!string.IsNullOrWhiteSpace(x.Label)).ToArray();
            if(choices.Length==0)return Array.Empty<Reserve>();
            var result=new List<Reserve>();
            foreach(var entry in table)foreach(var q in choices){
                var hold=entry.Need.Ceiling(q.Price!.Value);
                Keep(result,new(hold,entry.Answers.Append(b.Label+" · "+q.Label).ToArray()));
            }
            table=result;
        }
        return table.OrderBy(x=>x.Need.Coins).ThenBy(x=>x.Need.Hope).ThenBy(x=>x.Need.Actions).ToArray();
    }
    internal static Outcome Solve(Cost? wallet,Cost? manual,Opening[] openings,Road[] roads)
    {
        var rows=new List<Choice>();var hints=new HashSet<string>(StringComparer.Ordinal);
        if(!PriceKnown(wallet)||!PriceKnown(manual))return new(Array.Empty<Choice>(),new[]{"核对本层余额和手动预留。"});
        if(!roads.Any(r=>r.Known&&PriceKnown(r.Fare)))hints.Add("先核对到首战的路径和支出。");
        if(openings.Length==0)hints.Add("本战仍缺编队或报价。");
        foreach(var option in openings){
            if(!option.Fits||!PriceKnown(option.First)){hints.Add(option.Label+" · 核对本战编队与实价。");continue;}
            var frontier=Backwards(option.Later);
            if(frontier.Length==0){hints.Add(option.Label+" · 后战有未核分支或缺少可用补位。");continue;}
            foreach(var road in roads){
                if(!road.Known||!PriceKnown(road.Fare)){hints.Add(road.Label+" · 路径费用待核。");continue;}
                Cost now=option.First!.Value+road.Fare!.Value;
                foreach(var q in frontier){
                    Cost hold=manual!.Value+q.Need;
                    var left=wallet!.Value-now-hold;
                    if(!wallet.Value.Covers(now+hold)){
                        string missing=string.Join("、",new[]{left.Coins<0?(-left.Coins)+" 锭":"",left.Hope<0?(-left.Hope)+" 希望":"",
                            left.Actions<0?(-left.Actions)+" 行动力":""}.Where(x=>x!=""));
                        hints.Add(option.Label+" / "+road.Label+" · 少 "+missing+"。");
                        continue;
                    }
                    rows.Add(new(option.Label,road.Label,now,hold,left,q.Answers));
                }
            }
        }
        // Equivalent plans keep their identity. Incomparable currencies
        // cannot be ranked by a universal price or a guessed probability.
        var keep=rows.Where(a=>!rows.Any(b=>b.Left!=a.Left&&b.Left.Covers(a.Left)))
            .OrderByDescending(x=>x.Left.Coins).ThenByDescending(x=>x.Left.Hope).ThenByDescending(x=>x.Left.Actions);
        return new(keep.ToArray(),hints.ToArray());
    }
}
