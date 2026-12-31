using System;
using System.Collections.Generic;
using System.Linq;

namespace Bento.Strategy;

[Flags]
public enum Role
{
    None=0, Income=1, Block=2, Heal=4, Air=8, Arts=16, Area=32, Burst=64, Control=128,
    Relief=256, Reveal=512, Element=1024, Reach=2048, Guard=4096,
    HoldThree=8192, HoldFour=16384, Flurry=32768
}
public sealed record Need(Role Role, int Weight, int Count=1, Role Alternative=Role.None)
{
    // Alternative approaches solve one demand. Even a card that offers both
    // can contribute only once, using the skill it actually brings.
    public int Coverage(Ability skill)=>skill.Coverage(Role|Alternative);
}
public sealed record Ability(int Slot, Role Primary, Role Conditional=Role.None)
{
    public int Coverage(Role role) => (Primary&role)!=0 ? 2 : (Conditional&role)!=0 ? 1 : 0;
}
public sealed record Member(string Id, Ability[] Options);
public sealed record Plan(Role[] Missing, Role[] Partial, int Score, IReadOnlyDictionary<string,Ability> Skills,
    IReadOnlyDictionary<Role,int> Strength, bool Limited=false);
public enum Actionability { Take, Save, Verify, CannotPay, Invalid, OffTeam }
public sealed record Bid(Member Member, int? Cost, bool Eligible=true, bool CanField=true,
    bool Promotion=false, int Tie=0, int Fit=0);
public sealed record SkillChange(string Id,int? Before,int? After);
public sealed record Review(Bid Bid, Actionability Status, int Gain, int Utility, Role[] Improves,
    Role[] Loses, int? Left, int? Slot)
{
    public SkillChange[] Changes { get; init; }=Array.Empty<SkillChange>();
    public int[] EquivalentSlots { get; init; }=Array.Empty<int>();
    public bool Limited { get; init; }
}

// Use one skill per member. Even several conditional answers do not prove continuous coverage.
public sealed partial class Roster
{
    // Only the legacy generic solver (including one-battle rental) uses its
    // original currency. Normal vouchers call EvaluateVoucher below.
    const int LegacyRate=5;
    internal int Opportunity(int cost){
        if(cost<0||hope==null||reserve<0||cost>hope-reserve)return int.MaxValue;
        if(cost==0||Needs.Length==0)return 0;
        // Reserve one conditional role (two units of the median need) for
        // the whole spendable wallet. Every quote uses the same pre-action state.
        int role=2*Needs[Needs.Length/2].Weight;
        int available=hope.Value-reserve;
        return (role*cost+available-1)/available;
    }
    public readonly Need[] Needs;
    private readonly Member[] members;
    private readonly int cap;
    private readonly int? hope;
    private readonly int reserve;
    private readonly Layer baseline;
    private readonly Lazy<Layer> constrained;
    public int Capacity=>cap==int.MaxValue?0:cap;
    // A retained Field is not proof that its wallet, members or pinned skills are still current.
    internal bool MatchesTicket(int balance,int keep,IEnumerable<Member> active)
    {
        if(hope!=balance||reserve!=keep)return false;
        var current=active.ToArray();
        return current.Length==members.Length&&members.Zip(current).All(p=>
            p.First.Id==p.Second.Id&&p.First.Options.SequenceEqual(p.Second.Options));
    }
    public Plan Before { get; }
    public Roster(IEnumerable<Need> needs,IEnumerable<Member> crew,int? hope,int reserve=0,int capacity=0)
    {
        ArgumentNullException.ThrowIfNull(needs);
        ArgumentNullException.ThrowIfNull(crew);
        var separate=needs.ToArray();
        if(separate.Any(n=>n==null || !Enum.IsDefined(typeof(Role),n.Role) || n.Role==0 || ((int)n.Role&((int)n.Role-1))!=0 ||
            !Enum.IsDefined(typeof(Role),n.Alternative) || n.Alternative==n.Role || n.Weight is <1 or >1000 || n.Count is <1 or >4))
            throw new ArgumentException("A need requires one known role, weight 1..1000, count 1..4.",nameof(needs));
        if(separate.GroupBy(z=>z.Role).Any(q=>q.Select(n=>n.Alternative).Distinct().Count()>1))
            throw new ArgumentException("Repeated needs must agree on the alternative.",nameof(needs));
        Needs=separate.GroupBy(z=>z.Role).Select(v=>new Need(v.Key,v.Max(q=>q.Weight),v.Max(q=>q.Count),v.First().Alternative))
            .OrderByDescending(z=>z.Weight).ThenBy(z=>z.Role).ToArray();
        members=crew.ToArray();
        if(members.Any(m=>!Valid(m)) || members.Select(m=>m.Id).Distinct(StringComparer.Ordinal).Count()!=members.Length)
            throw new ArgumentException("Distinct member identities required",nameof(crew));
        if(hope is <0 or >9999 || reserve is <0 or >9999 || capacity<0)throw new ArgumentOutOfRangeException();
        this.hope=hope;this.reserve=reserve;cap=capacity==0?int.MaxValue:capacity;
        baseline=Build(members,cap<members.Length);
        constrained=new Lazy<Layer>(()=>Build(members,true));
        Before=Finish(baseline);
    }
    private static bool Valid(Member m)=>m!=null && !string.IsNullOrWhiteSpace(m.Id) &&
        m.Options is {Length:>0} && m.Options.All(x=>x!=null && x.Slot>=0 &&
            ((int)(x.Primary|x.Conditional)&~((int)Role.Flurry*2-1))==0) &&
        m.Options.DistinctBy(x=>x.Slot).Count()==m.Options.Length;
    // Each of the 16 roles uses four bits. Full coverage contributes two units.
    // Multiple conditional answers add a single unit in total, not one apiece.
    // Equal vectors at equal occupancy have identical futures, so keep just one
    // skill assignment. We never merge partial coverage into a reliable answer.
    private readonly record struct Vector(ulong Work,int Used);
    private sealed record Choice(string Id,Ability Skill,Choice? Previous);
    private readonly record struct Label(int Value,Choice? Tail,int Spent=0);
    private sealed record Layer(Dictionary<Vector,Label> States,bool Limited,bool Bounded);
    private int Units(ulong work,int i)=>(int)((work>>(4*i))&15UL);
    private static int Points(int units)=>Math.Min(units,2)*2+Math.Max(0,units-2);
    private ulong Pack(Ability skill)
    {
        ulong v=0;
        for(int i=0;i<Needs.Length;i++)v|=(ulong)(uint)Needs[i].Coverage(skill)<<(4*i);
        return v;
    }

    private const int Width=2048;
    private Layer Seed(int extra)=>!baseline.Bounded && cap<members.Length+extra ? constrained.Value : baseline;
    private Layer Build(Member[] group,bool bounded)
    {
        var layer=new Layer(new(){{default,default}},false,bounded);
        foreach(var person in group)layer=Advance(layer,person);
        return layer;
    }
    // The same base states serve all offers on a screen. A paid candidate
    // extends the previous hire count, never their own layer.
    private Layer Advance(Layer layer,Member person,int? price=null,Layer? existing=null)
    {
        bool bounded=layer.Bounded,limited=layer.Limited||existing?.Limited==true;
        var choices=person.Options.OrderBy(x=>x.Slot).Select(a=>(a,mask:Pack(a)))
            .DistinctBy(pair=>pair.mask).ToArray();
        var next=existing?.States??new Dictionary<Vector,Label>();
        foreach(var (state,label) in layer.States)
        {
            if(bounded)
            {
                if(!price.HasValue)next.TryAdd(state,label);
                if(state.Used==cap)continue;
            }
            int spent=label.Spent+price.GetValueOrDefault();
            if(spent>0&&(!hope.HasValue||hope-spent<reserve))continue;
            foreach(var (option,mask) in choices)
            {
                int score=label.Value;
                ulong bits=state.Work;
                for(int i=0;i<Needs.Length;i++)
                {
                    int inc=Units(mask,i);
                    if(inc==0)continue;
                    int prev=Units(bits,i);
                    int after=Math.Min(Needs[i].Count*2,inc==1?prev|1:prev+2);
                    if(prev==after)continue;
                    bits+=(ulong)(uint)(after-prev)<<(4*i);
                    score+=Needs[i].Weight*(Points(after)-Points(prev));
                }
                if(price.HasValue && score==label.Value)continue;
                var id=new Vector(bits,bounded?state.Used+1:0);
                if(!next.TryGetValue(id,out var old)||spent<old.Spent)
                    next[id]=new(score,new(person.Id,option,label.Tail),spent);
            }
        }
        if(next.Count<=Width)return new(next,limited,bounded);
        // Keep representatives for each slot count for one- and two-person stages.
        int share=Width/(Math.Min(Width,cap)+1);
        var ranked=next.OrderByDescending(p=>p.Value.Value-p.Value.Spent*5)
            .ThenBy(p=>p.Value.Spent).ThenBy(p=>p.Key.Used).ThenBy(p=>p.Key.Work).ToArray();
        var small=new Dictionary<Vector,Label>();
        if(bounded)
            foreach(var set in ranked.GroupBy(p=>p.Key.Used))
                foreach(var p in set.Take(share))small.Add(p.Key,p.Value);
        foreach(var p in ranked){if(small.Count==Width)break;small.TryAdd(p.Key,p.Value);}
        return new(small,true,bounded);
    }
    private Plan Finish(Layer layer)
    {
        var result=layer.States.OrderByDescending(q=>q.Value.Value)
            .ThenByDescending(q=>q.Key.Used).ThenBy(q=>q.Key.Work).First();
        return Recover(result.Key,result.Value,layer.Limited);
    }
    private Plan Recover(Vector key,Label label,bool limited)
    {
        var skills=new Dictionary<string,Ability>(StringComparer.Ordinal);
        for(var a=label.Tail;a!=null;a=a.Previous)skills[a.Id]=a.Skill;
        int Level(int i)=>Units(key.Work,i);
        return new(Needs.Where((n,i)=>Level(i)==0).Select(n=>n.Role).ToArray(),
            Needs.Where((n,i)=>Level(i)>0 && Level(i)<2*n.Count).Select(n=>n.Role).ToArray(),label.Value,skills,
            Needs.Select((n,i)=>(n.Role,i)).ToDictionary(p=>p.Role,p=>Level(p.i)),limited);
    }

    public SkillChange[] Changes(Plan after)=>members.Select(m=>new SkillChange(m.Id,
        Before.Skills.GetValueOrDefault(m.Id)?.Slot,after.Skills.GetValueOrDefault(m.Id)?.Slot))
        .Where(s=>s.Before!=s.After).ToArray();

    // Compare one person's choices while the other assigned skills stay fixed.
    // Equal coverage of the requested duties does not imply equal combat strength.
    public int[] EquivalentSlots(Plan plan,Member member)
    {
        if(!Valid(member)||!plan.Skills.TryGetValue(member.Id,out var selected)||
            !member.Options.Contains(selected))return Array.Empty<int>();
        var others=plan.Skills.Where(p=>p.Key!=member.Id).Select(p=>p.Value).ToArray();
        bool Same(Ability move)
        {
            foreach(var n in Needs){
                int contribution=n.Coverage(move);
                if(contribution==n.Coverage(selected))continue;
                int full=contribution/2,partial=contribution&1;
                foreach(var ability in others){
                    int add=n.Coverage(ability);
                    full+=add/2;partial|=add&1;
                }
                if(Math.Min(n.Count*2,full*2+partial)!=plan.Strength[n.Role])return false;
            }
            return true;
        }
        return member.Options.Where(Same).Select(a=>a.Slot).OrderBy(i=>i).ToArray();
    }

    public Review Evaluate(Bid bid)=>Evaluate(bid,out _);
    internal Review Evaluate(Bid bid,out Plan? proposed)=>EvaluateCore(bid,out proposed,false);
    internal Review EvaluateVoucher(Bid bid,out Plan? proposed)=>EvaluateCore(bid,out proposed,true);
    Review EvaluateCore(Bid bid,out Plan? proposed,bool voucher)
    {
        proposed=null;
        ArgumentNullException.ThrowIfNull(bid);
        var next=bid.Member;
        var owned=members.Any(m=>m.Id==next?.Id);
        int? left=bid.Cost is >=0 and <=9999?hope-bid.Cost:null;
        Review Hold(Actionability why)=>new(bid,why,0,0,Array.Empty<Role>(),Array.Empty<Role>(),left,null);
        if(!bid.Eligible || !Valid(next!) || bid.Cost is <0 or >9999)return Hold(Actionability.Invalid);
        if(!bid.CanField)return Hold(Actionability.OffTeam);
        if(owned!=bid.Promotion)return Hold(Actionability.Invalid);
        var after=Finish(owned?Build(members.Select(m=>m.Id==next!.Id?next!:m).ToArray(),baseline.Bounded):
            Advance(Seed(1),next!));
        // A bounded search can always elect to keep the existing formation.
        if(!owned&&after.Score<Before.Score)after=Before with{Limited=true};
        proposed=after;
        int? slot=after.Skills.TryGetValue(next!.Id,out var skill)?skill.Slot:null;
        int gain=after.Score-Before.Score;
        var up=Needs.Where(n=>after.Strength[n.Role]>Before.Strength[n.Role]).Select(n=>n.Role).ToArray();
        var down=Needs.Where(n=>after.Strength[n.Role]<Before.Strength[n.Role]).Select(n=>n.Role).ToArray();
        int benefit=slot==null?0:gain+Math.Clamp(bid.Fit,0,60);
        int price=bid.Cost??0;
        int charge=voucher&&price>0&&hope.HasValue&&price<=hope.Value-reserve
            ?Opportunity(price):price*LegacyRate;
        int net=benefit-charge;
        bool protectedHope=bid.Cost>0 && reserve>0 && left<reserve;
        var status=bid.Cost==null || bid.Cost>0 && hope==null?Actionability.Verify:
            left<0?Actionability.CannotPay:protectedHope || net<=0 || slot==null ? Actionability.Save:Actionability.Take;
        return new(bid,status,gain,net,up,down,left,slot){
            Changes=Changes(after),Limited=Before.Limited||after.Limited,EquivalentSlots=EquivalentSlots(after,next!)};
    }
    public Review[] Rank(IEnumerable<Bid> pool)=>pool.Select(Evaluate).OrderBy(v=>v.Status)
        .ThenByDescending(v=>v.Utility).ThenByDescending(v=>v.Gain).ThenBy(v=>v.Bid.Cost??int.MaxValue)
        .ThenByDescending(v=>v.Bid.Tie).ThenBy(v=>v.Bid.Member?.Id,StringComparer.Ordinal).ToArray();
}
