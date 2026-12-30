using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

// Bind only confirmed entries from this run. The invitation, map scan and
// shop overlay never write to the inventory without a separate confirmation.
internal static class RelicBridge
{
    static readonly Lazy<Benefit[]> table=new(()=>Catalog.Read<TopicInput>("data/meal/effects.json").Build());
    static readonly Lazy<Growth[]> trained=new(()=>Catalog.Read<Growth[]>("data/meal/people.json"));
    internal static ActorSpec WithMoves(Growth row)
    {
        var who=row.Actor;
        var source=IceReach.Info;
        if(source==null||!source.actors.TryGetValue(row.Name,out var a)||a==null||
            a.id!=row.Id||a.name!=row.Name||a.branch!=who.Branch||
            !string.Equals(a.tile,who.Tile,StringComparison.OrdinalIgnoreCase)||
            !string.Equals(a.profession,who.Job,StringComparison.OrdinalIgnoreCase)||
            a.skills==null||a.skills.Length!=row.Skills.Length||a.skills.Length>3)return who;
        var moves=new SkillUse[a.skills.Length];
        for(int i=0;i<moves.Length;i++){
            var m=a.skills[i];
            if(m==null||m.slot!=i+1||m.rank!=row.Skills[i].Phase||m.name!=row.Skills[i].Name||
                m.type is not ("AUTO" or "MANUAL" or "PASSIVE")||m.levels is not {Length:>0})return who;
            bool timed=m.levels.All(z=>z.ValueKind==System.Text.Json.JsonValueKind.Array&&z.GetArrayLength()>2&&
                z[2].ValueKind==System.Text.Json.JsonValueKind.Number&&z[2].TryGetDouble(out double duration)&&duration>0);
            moves[i]=new(m.name,m.rank,m.type=="MANUAL",m.type=="PASSIVE",m.ammo,timed);
        }
        return who with{Uses=new SkillSet(row.Name,row.Job,row.Branch,row.Tile,moves)};
    }
    static readonly Lazy<ActorSpec[]> actors=new(()=>People.Select(WithMoves).ToArray());
    static readonly Lazy<Dictionary<int,Benefit[]>> chapters=new(()=>All.GroupBy(r=>r.Theme).ToDictionary(g=>g.Key,g=>g.ToArray()));
    internal static Benefit[] All=>table.Value;
    internal static Growth[] People=>trained.Value;
    internal static Benefit[] Here=>chapters.Value[LunchCoach.Theme];
    internal static Item[] Names(IEnumerable<string> words,bool story=false)
    {
        var literal=words.Where(w=>w.Length is >=2 and <=70).Select(w=>w.Trim()).ToHashSet(StringComparer.Ordinal);
        var matches=RelicNames.Index(Here,LunchCoach.Theme);
        var ids=literal.SelectMany(w=>RelicNames.Read(matches,w)).ToHashSet(StringComparer.Ordinal);
        return Catalog.Items.Where(i=>ids.Contains(i.id)||i.name.Length>=2&&literal.Contains(i.name)
            &&(!story||i.type is "收藏品" or "灵感" or "遗愿" or "支援道具" or "通宝" or "品相"))
            .DistinctBy(i=>string.IsNullOrEmpty(i.id)?i.type+"/"+i.name:i.id).ToArray();
    }
    internal static bool Candidate(Goods g)=>g.type is "收藏品" or "支援道具"||g.id?.Contains("_active_tool_",StringComparison.Ordinal)==true;
    internal static Benefit? Match(string? key,string? name)
    {
        if(string.IsNullOrWhiteSpace(name))return null;
        string tag=LunchCoach.RelicLabel(name.Trim());
        if(!string.IsNullOrWhiteSpace(key))
            return Here.FirstOrDefault(z=>z.Id==key&&LunchCoach.RelicLabel(z.Name)==tag);
        return Here.FirstOrDefault(z=>LunchCoach.RelicLabel(z.Name)==tag);
    }
    internal static Benefit? Match(Goods g)=>Candidate(g)&&!g.used?Match(g.id,g.name):null;
    internal static bool Tool(Item i)=>i.id?.Contains("_active_tool_",StringComparison.Ordinal)==true
        &&Match(i.id,i.name) is {} b&&TeamRelics.Tool(b);
    internal static bool IsSupport(Goods g)=>!g.used&&(g.name?.StartsWith("支援",StringComparison.Ordinal)==true)
        &&(Candidate(g)||g.type=="道具")&&Match(g.id,g.name) is {} b&&TeamRelics.Tool(b);
    internal static string[] Current(Run r)=>r.Bag.Where(IsSupport).Select(g=>g.name).ToArray();
    internal static void Swap(Run r,Item next){
        if(r.Done||!Tool(next))return;
        for(int i=0;i<r.Bag.Count;i++)if(IsSupport(r.Bag[i])){
            var old=r.Bag[i];
            r.Bag[i]=old with{used=true};
            r.Log("支援换出 · "+old.name+" → "+next.name);
        }
    }
    static int GradeForBook(Run r,string name,string job)
    {
        if(!BG.Actors.TryGetValue(name,out var actor)||actor.loan||BG.Top(actor)<2||
            LunchCoach.OneBattle(r,name)||ActorSpec.Code(actor.job)!=job)return -2;
        return BG.Rank(r,name);
    }
    internal static MarketMargin.Facts Purchasing(Run r,RelicShelf data)
    {
        var grades=new Dictionary<string,int>(StringComparer.Ordinal);
        foreach(var slot in data.Roster.Where(z=>!z.Away)){
            string name=slot.Name;
            grades[name]=GradeForBook(r,name,data.Find(name).Job);
        }
        return new(LunchCoach.Hope(r),Math.Clamp(LunchCoach.Read(r).ReserveHope,0,999),grades,LunchCoach.GiftPreview(r),LunchCoach.WishTrade(r));
    }
    internal static RelicShelf View(Run r,LunchCoach.Field? plan=null)
    {
        var stock=new List<StoredItem>();var missing=new List<string>();
        foreach(var x in r.Bag.Where(x=>!x.used&&Candidate(x)))
        {
            if(Match(x) is {} row)stock.Add(new(){Id=row.Id,Stacks=x.Layers is >=0 and <=999?x.Layers:null,Owners=x.Recipients??Array.Empty<string>()});
            else missing.Add(x.name);
        }
        var target=plan?.Target??r.Stage;
        var active=LunchCoach.Ready(r,target);
        var lineup=LunchCoach.Ready(r,target,true);
        var roster=BG.Members(r).Select(name=>{
            Ability? skill=null;
            if(plan!=null)plan.Plan.Skills.TryGetValue(BG.Identity(name),out skill);
            int slot=LunchCoach.Pinned(r,target,name);
            string job=BG.Actors.TryGetValue(name,out var actor)?ActorSpec.Code(actor.job):"";
            return new NameTag(name,r.Team.Select(BG.Canon).Contains(name)&&lineup.Contains(name),
                !active.Contains(name),slot>0?slot:null,skill?.Primary??Role.None)
                {UpgradeJob=job,UpgradeRank=GradeForBook(r,name,job)};
        }).ToArray();
        var env=new Situation(LunchCoach.Theme,LunchCoach.Gold(r)){
            Hearts=LunchCoach.Life(r),Ceiling=LunchCoach.VerifyFirst(r)?null:LunchCoach.Stat(r,"目标生命值",true),
            RecordedSignal=LunchCoach.Theme==3&&!LunchCoach.VerifyFirst(r)?SamiRoute.Budget(r):null,
            Box=ForestExchange.VerifiedBox(r)
        };
        var needs=plan==null?Role.None:plan.Plan.Missing.Concat(plan.Plan.Partial).Aggregate(Role.None,(z,k)=>z|k);
        if(plan!=null&&needs==Role.None&&plan.Fit.Needs.Length>0){
            var strongest=plan.Fit.Needs.Max(n=>n.Weight);
            needs=plan.Fit.Needs.Where(n=>n.Weight==strongest).Aggregate(Role.None,(bits,n)=>bits|n.Role);
        }
        return new RelicShelf(Here,actors.Value,r.Cabinet,roster,env,LunchCoach.Purse(r).Reserve,
            target?.name??"未选目标关",needs,true,stock,missing);
    }
    internal static LunchCoach.Quote[] Reorder(Run r,LunchCoach.Field plan,LunchCoach.Quote[] original,bool hire,Roster model)
    {
        if(original.Length==0||!r.Bag.Any(g=>!g.used&&Candidate(g)))return original;
        var context=View(r,plan);
        var links=LinkDossier.Audit(r,original,out var common);
        LunchCoach.Quote Q(Review b)=>original.First(q=>ReferenceEquals(q.Result,b));
        var ranked=TeamRelics.Draft(model,original.Select(q=>q.Result).ToArray(),b=>{
            var offer=Q(b);
            var delta=context.Evaluate(offer.Name,b.Slot,offer.Grade,hire);
            delta=LinkDossier.Constrain(delta,links.GetValueOrDefault(offer.Name),common);
            return delta!=null&&(offer.Own||hire||!offer.Fits)?delta with{Incomplete=true}:delta;
        });
        return ranked.Select(a=>{
            var q=Q(a.Base);
            string summary=links.TryGetValue(q.Name,out var proof)?LinkDossier.Line(proof,common):"";
            string direct=FieldLinks.ForBid(context,q.Name,q.Own);
            string opening=q.Fits?FieldLinks.FrontBid(context,People,q.Name,q.Result.Slot,q.Grade,q.Own):"";
            string path=q.Fits&&q.Spend&&!hire?FieldTriggers.ForBid(context,q.Name,q.Result.Slot,q.Grade,q.Own,q.Quoted):"";
            if(path!="")direct=direct==""?path:direct+"　"+path;
            if(opening!="")direct=direct==""?opening:opening+"　"+direct;
            if(direct!="")summary=summary==""?direct:summary+"　"+direct;
            bool shared=q.Spend&&!q.Own&&a.Change==0&&a.Effect is {LostSurvival:false,Items.Length:>0} hit&&hit.Items.All(z=>common.Contains(z.Id));
            var impact=shared?a with{Why="共同受益，保留原抓位"}:a;
            return q with{Impact=impact,Eligibility=summary};
        }).ToArray();
    }
}
