// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using Bento.Strategy;

internal static partial class SelfTest
{
    private static void RosterChecks()
    {
        static Member Person(string id,params Role[] skills)=>
            new(id,skills.Select((role,i)=>new Ability(i+1,role)).ToArray());
        var needs=new[]{new Need(Role.Heal,32),new Need(Role.Air,18),new Need(Role.Block,16)};
        var a=Person("A",Role.Air,Role.Heal);
        var b=Person("B",Role.Heal);
        var c=Person("C",Role.Block);
        var d=Person("D",Role.Heal|Role.Block);
        var team=new Roster(needs,new[]{a},6,2);
        Require(team.Before.Missing.Contains(Role.Air),"exclusive choices");
        var deal=team.Evaluate(new(b,2));
        Require(deal.Status==Actionability.Take && deal.Improves.SequenceEqual(new[]{Role.Air}),"can reassign a different unit");
        Require(deal.Changes.SequenceEqual(new[]{new SkillChange("A",2,1)}),"explain switching an existing skill");
        Require(team.EquivalentSlots(team.Before,a).SequenceEqual(new[]{2}),"cannot lose a role");
        var extraChoice=Person("extra",Role.Block,Role.Block|Role.Income,Role.Air);
        Require(team.Evaluate(new(extraChoice,1)).EquivalentSlots.SequenceEqual(new[]{3}),"do not lose air coverage for block");
        var protect=new Roster(needs,new[]{Person("wings",Role.Heal|Role.Air)},6);
        Require(protect.Evaluate(new(extraChoice,1)).EquivalentSlots.SequenceEqual(new[]{1,2}),"ignore optional roles outside this encounter");
        var duplicate=new Roster(needs,new[]{a,b,c},6);
        Require(duplicate.Evaluate(new(extraChoice,0)).EquivalentSlots.SequenceEqual(new[]{1,2,3}),"teammates cover saturated roles");
        Require(team.EquivalentSlots(team.Before,b).Length==0,"no alternatives for an undeployed member");
        Require(team.Evaluate(new(b,7)).Status==Actionability.CannotPay,"price");
        Require(team.Evaluate(new(b,5)).Status==Actionability.Save,"reserve");
        Require(team.Evaluate(new(b,0,true,false)).Status==Actionability.OffTeam,"eligibility");
        Require(team.Evaluate(new(b,0,false,false)).Status==Actionability.Invalid,"invalid wins");
        Require(team.Evaluate(new(b,null)).Status==Actionability.Verify,"unknown price");
        Require(team.Evaluate(new(a,0)).Status==Actionability.Invalid,"no duplicate");
        Require(team.Evaluate(new(b,0,Promotion:true)).Status==Actionability.Invalid,"no promotion outside roster");
        Require(team.Evaluate(new(b,int.MinValue)).Left==null,"invalid price never reported as spendable");
        Require(team.Rank(new[]{new Bid(null!,1)})[0].Status==Actionability.Invalid,"incomplete candidate");
        Require(team.Evaluate(new(new Member("Z",new[]{new Ability(1,Role.Income),new Ability(1,Role.Heal)}),0)).Status==Actionability.Invalid,"same slot cannot have two definitions");
        Require(team.Evaluate(new(Person("Z",(Role)65536),0)).Status==Actionability.Invalid,"unknown role");
        var all=Enum.GetValues<Role>().Where(r=>r!=Role.None).ToArray();
        Require(all.Length==16,"check packing before extending the role set");
        var allRoles=all.Aggregate(Role.None,(m,r)=>m|r);
        var packed=new Roster(all.Select(r=>new Need(r,10,4)),Enumerable.Range(0,4).Select(n=>Person("P"+n,allRoles)),6);
        Require(packed.Before.Strength.Count==16&&packed.Before.Strength.Values.All(x=>x==8)&&
            packed.Before.Missing.Length==0,"last slot reaches four at full width");
        var wall=new Roster(new[]{new Need(Role.HoldFour,30)},new[]{a,b,c,d},1);
        Require(wall.Before.Strength[Role.HoldFour]==0,"two ordinary blockers cannot stop one oversized enemy");
        var backup=new Member("E",new[]{new Ability(1,Role.Block),new Ability(2,Role.Block,Role.HoldFour)});
        Require(wall.Evaluate(new(backup,1)) is {Slot:2, Gain:>0}&&
            wall.Evaluate(new(backup,2)).Status==Actionability.CannotPay,"temporary help is conditional on price and skill");
        var or=new[]{new Need(Role.Flurry,23,1,Role.HoldFour)};
        var sustained=Person("X",Role.Flurry,Role.HoldFour,Role.HoldFour|Role.Flurry,Role.Area);
        var burst=new Roster(or,new[]{sustained},5);
        Require(burst.Before.Strength[Role.Flurry]==2&&burst.EquivalentSlots(burst.Before,sustained).SequenceEqual(new[]{1,2,3}),
            "one complete solution with three interchangeable choices");
        Require(burst.Evaluate(new(Person("Y",Role.HoldFour),1)).Gain==0,"do not buy a second solution twice");
        var oneWindow=new Roster(or,new[]{backup},5);
        Require(oneWindow.Before.Partial.SequenceEqual(new[]{Role.Flurry})&&oneWindow.Before.Score*2==burst.Before.Score,
            "limited alternative stays conditional");
        foreach(var bad in new[]{Role.Flurry,Role.Air|Role.Arts,(Role)65536}){
            bool broken=false;
            try{_ = new Roster(new[]{new Need(Role.Flurry,10,1,bad)},new[]{a},5);}
            catch(ArgumentException){broken=true;}
            Require(broken,"invalid alternative");
        }
        bool mix=false;
        try{_ = new Roster(or.Append(new Need(Role.Flurry,5)),new[]{a},5);}
        catch(ArgumentException){mix=true;}
        Require(mix,"contradictory alternatives");
        bool rejected=false;
        try{_ = new Roster(new[]{new Need(Role.Heal,-1),new Need(Role.Heal,2)},new[]{a},3);}
        catch(ArgumentException){rejected=true;}
        Require(rejected,"bad need not merged away");
        Require(team.Evaluate(new(a,1,true,true,true)).Status==Actionability.Save,"promoting without changes");
        var duo=new Roster(needs,new[]{c,a,b},4,0,2);
        Require(duo.Before.Skills.Count==2 && duo.Before.Missing.Contains(Role.Block),"capacity");
        Require(duo.Evaluate(new(d,1)).Improves.Contains(Role.Block),"reassign only two slots");
        Require(duo.Evaluate(new(d,1)).Changes.Contains(new SkillChange("B",1,null)),"explain opening a slot");
        var soft=new Roster(needs,new[]{new Member("X",new[]{new Ability(1,Role.None,Role.Heal)}),
            new Member("Y",new[]{new Ability(2,Role.None,Role.Heal)})},null);
        Require(soft.Before.Strength[Role.Heal]==1,"partial answers do not stack");
        Require(soft.Evaluate(new(b,0)).Status==Actionability.Take,"free");
        Require(soft.Evaluate(new(b,1)).Status==Actionability.Verify,"unknown budget");
        var bundle=team.Hire(new[]{new Bid(b,2),new Bid(c,2),new Bid(d,5)},3);
        Require(bundle is {Cost:4,Left:2}&&bundle.Picks.SequenceEqual(new[]{"B","C"}),"two short contracts");
        Require(team.Hire(new[]{new Bid(b,2),new Bid(c,2),new Bid(d,3)},1) is {Cost:3,Left:3},"multi-role");
        Require(soft.Hire(new[]{new Bid(b,2)},3)==null && soft.Hire(new[]{new Bid(c,0)},1)!=null,"cash");
        Require(team.Hire(new[]{new Bid(b,0,false),new Bid(c,0,true,false)},3)==null,"invalid selection");
        Require(team.Hire(Enumerable.Repeat(new Bid(b,1),9),2)==null,"same shop only");
        Require(team.Hire(new[]{new Bid(b,1),new Bid(b,2)},2)==null,"ambiguous duplicate quotes");
        Require(team.Before.Skills.Count==1&&team.Before.Skills.ContainsKey("A"),"non-mutating");
        // Independent exhaustive enumeration includes the option to bench any unit.
        const int trials=460;
        var rnd=new Random(111207);
        for(int trial=0;trial<trials;trial++)
        {
            int count=rnd.Next(2,7),max=rnd.Next(1,count+1);
            int width=rnd.Next(2,6);
            var asks=Enumerable.Range(0,width).Select(i=>new Need((Role)(1<<i),rnd.Next(3,72),rnd.Next(1,4))).ToArray();
            Member Generate(int j)=>new(j.ToString(),Enumerable.Range(1,rnd.Next(2,4)).Select(s=>
                new Ability(s,(Role)rnd.Next(1<<width),(Role)rnd.Next(1<<width))).ToArray());
            var crew=Enumerable.Range(0,count).Select(Generate).ToArray();
            var extra=Generate(count);
            var equip=new Roster(asks,crew,8,0,max);
            var selected=new List<Ability>();
            int Score(IEnumerable<Ability> active)
            {
                int total=0;
                foreach(var q in asks)
                {
                    int permanent=0;bool partial=false;
                    foreach(var skill in active)
                    {
                        if((skill.Primary&q.Role)!=0)permanent++;
                        else if((skill.Conditional&q.Role)!=0)partial=true;
                    }
                    var gain=permanent==0?0:4+2*(Math.Min(permanent,q.Count)-1);
                    if(partial&&permanent<q.Count)gain+=permanent==0?2:1;
                    total+=q.Weight*gain;
                }
                return total;
            }
            int Oracle(int start,Member[] group)
            {
                if(selected.Count==max||start==group.Length)return Score(selected);
                var best=Oracle(start+1,group);
                foreach(var skill in group[start].Options){
                    selected.Add(skill);
                    best=Math.Max(best,Oracle(start+1,group));
                    selected.RemoveAt(selected.Count-1);
                }
                return best;
            }
            var plan=equip.Before;
            int old=Oracle(0,crew);
            Require(!plan.Limited && old==plan.Score,"orbit "+trial);
            Require(plan.Skills.Count<=max&&Score(plan.Skills.Values)==old &&
                plan.Skills.All(p=>crew[int.Parse(p.Key)].Options.Contains(p.Value)),"reconstruct "+trial);
            var improved=equip.Evaluate(new(extra,0));
            int after=Oracle(0,crew.Append(extra).ToArray());
            Require(improved.Gain>=0&&improved.Gain==after-old,"marginal "+trial);
            Require(improved.Status==(after>old?Actionability.Take:Actionability.Save),"decision "+trial);
        }
        HireChecks();
    }

    private static void HireChecks()
    {
        // Small brute-force oracle. Enumerates every legal subset and each active
        // member's skill without calling Roster, sharing DP state or using bit packing.
        var rng=new Random(260216);
        const int tests=540;
        for(int n=0;n<tests;n++){
            int size=rng.Next(0,5),slots=rng.Next(1,6),vacant=rng.Next(1,4),reserve=rng.Next(4);
            int? coins=n%9==0?null:rng.Next(10);
            var needs=Enumerable.Range(0,5).Select(i=>new Need((Role)(1<<i),rng.Next(1,32),rng.Next(1,3))).ToArray();
            Member Person(int id)=>new("p"+id,Enumerable.Range(1,rng.Next(1,3))
                .Select(i=>new Ability(i,(Role)rng.Next(32),(Role)rng.Next(32))).ToArray());
            var crew=Enumerable.Range(0,size).Select(Person).ToArray();
            var pool=Enumerable.Range(size,4).Select(i=>new Bid(Person(i),rng.Next(10)==0?null:rng.Next(5),
                rng.Next(6)>0,rng.Next(7)>0,rng.Next(9)==0)).ToArray();
            var active=new List<Ability>();
            int Value(IEnumerable<Ability> set){
                int result=0;
                foreach(var need in needs){
                    int full=set.Count(s=>s.Primary.HasFlag(need.Role));
                    int soft=set.Any(s=>!s.Primary.HasFlag(need.Role)&&s.Conditional.HasFlag(need.Role))?1:0;
                    int ticks=Math.Min(need.Count*2,full*2+soft);
                    result+=need.Weight*(ticks+Math.Min(ticks,2));
                }
                return result;
            }
            int Best(Member[] all,int i=0){
                if(i==all.Length||active.Count==slots)return Value(active);
                int max=Best(all,i+1);
                foreach(var option in all[i].Options){
                    active.Add(option);max=Math.Max(max,Best(all,i+1));active.RemoveAt(active.Count-1);
                }
                return max;
            }
            var team=new Roster(needs,crew,coins,reserve,slots);
            int before=Best(crew);
            int expected=0,cost=0,people=0;
            for(int mask=1;mask<16;mask++){
                var picked=pool.Where((x,i)=>(mask&(1<<i))!=0).ToArray();
                if(picked.Length>vacant || picked.Any(p=>!p.Eligible||!p.CanField||p.Cost==null||p.Promotion))continue;
                int price=picked.Sum(p=>p.Cost!.Value);
                if(price>0&&(!coins.HasValue||coins-price<reserve))continue;
                int value=Best(crew.Concat(picked.Select(p=>p.Member)).ToArray())-before-price*5;
                if(value>expected||value==expected&&(price<cost||price==cost&&picked.Length<people))
                    (expected,cost,people)=(value,price,picked.Length);
            }
            var actual=team.Hire(pool,vacant);
            Require(before==team.Before.Score && (actual?.Utility??0)==expected,"contract max "+n);
            Require((actual?.Cost??0)==cost&&(actual?.Picks.Length??0)==people,"contract tie "+n);
            Require(actual==null || !actual.Assignment.Limited&&actual.Assignment.Skills.Count<=slots&&
                actual.Assignment.Score==Value(actual.Assignment.Skills.Values)&&
                Value(actual.Assignment.Skills.Values)==before+expected+cost*5&&actual.Left==coins-cost&&
                actual.Picks.All(actual.Assignment.Skills.ContainsKey)&&
                pool.Where(p=>actual.Picks.Contains(p.Member.Id)).Sum(p=>p.Cost)==cost,"contract recovery "+n);
            var reverse=team.Hire(pool.Reverse(),vacant);
            Require((actual?.Picks??Array.Empty<string>()).SequenceEqual(reverse?.Picks??Array.Empty<string>()),"order "+n);
            Require(team.Before.Score==before&&team.Before.Skills.Keys.All(id=>crew.Any(p=>p.Id==id)),"no live changes "+n);
        }
    }
}
