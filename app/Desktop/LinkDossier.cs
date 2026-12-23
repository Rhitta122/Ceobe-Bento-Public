using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
using ReviewItem=Bento.Strategy.OfferProof.Finding;
using SourceKind=Bento.Strategy.OfferProof.Form;
namespace Tide;

// One in-memory view for the current voucher and the two-battle calculator.
// Only the actual bag enters the held list. A simulated purchase has an
// independent source flag and must include its full quoted price.
internal sealed class LinkDossier
{
    static readonly Lazy<Dictionary<string,Growth>> names=new(()=>RelicBridge.People.ToDictionary(x=>x.Name,StringComparer.Ordinal));
    static readonly Lazy<bool> exact=new(()=>OfferProof.Matches(RelicBridge.All));
    readonly OfferProof.Rule[] bag;
    internal bool Any=>bag.Length>0;
    internal static bool Enabled=>Meal.Black&&exact.Value;
    internal LinkDossier(Run r){
        bag=!Enabled?Array.Empty<OfferProof.Rule>():r.Bag.Where(g=>!g.used&&g.type=="收藏品"&&
            !string.IsNullOrWhiteSpace(g.id)).Select(g=>RelicBridge.Match(g)).
            OfType<Benefit>().Select(b=>OfferProof.ById.GetValueOrDefault(b.Id)).OfType<OfferProof.Rule>().ToArray();
    }
    internal static bool Has(Run r,string id)=>r.Bag.Any(g=>!g.used&&g.type=="收藏品"&&RelicBridge.Match(g)?.Id==id);
    internal ReviewItem[] Effects(string name,int level,int? skill,bool active,bool pinned,
        OfferProof.Rule? purchase=null,bool paid=false){
        if(!Enabled||!names.Value.TryGetValue(name,out var a))return Array.Empty<ReviewItem>();
        ReviewItem Proof(OfferProof.Rule rule,SourceKind kind)=>OfferProof.Check(rule,a,level,skill,kind,active,pinned,paid);
        var list=bag.Where(rule=>OfferProof.Fits(rule,a)).Select(x=>Proof(x,SourceKind.Held)).ToList();
        if(purchase!=null&&OfferProof.Fits(purchase,a))list.Add(Proof(purchase,paid?SourceKind.Buying:SourceKind.Preview));
        return OfferProof.Separate(list);
    }
    internal static string Line(ReviewItem[] items,ISet<string> common){
        if(items.Length==0)return "";
        return string.Join("　",items.Select(z=>z.Rule.Name+" · "+(z.Comparable&&common.Contains(z.Id)?"共同受益":z.Reason))
            .Distinct().Take(3));
    }
    internal static Dictionary<string,ReviewItem[]> Audit(Run r,Meal.Quote[] rows,out HashSet<string> common){
        var sheet=new LinkDossier(r);
        var result=new Dictionary<string,ReviewItem[]>(StringComparer.Ordinal);
        common=new(StringComparer.Ordinal);
        if(!sheet.Any)return result;
        foreach(var row in rows){
            var q=row.Result;
            bool available=row.Fits&&q.Bid.CanField&&q.Bid.Eligible&&q.Status is Actionability.Take or Actionability.Save;
            result[row.Name]=sheet.Effects(row.Name,row.Grade,q.Slot,available,
                q.Slot is >0&&q.EquivalentSlots.Length<=1);
        }
        var real=rows.Where(x=>x.Spend&&!x.Own).ToArray();
        if(real.Length>=2){
            common.UnionWith(result[real[0].Name].Where(z=>z.Comparable).Select(z=>z.Id));
            foreach(var q in real.Skip(1))common.IntersectWith(result[q.Name].Where(z=>z.Comparable).Select(z=>z.Id));
        }
        return result;
    }

    // Filter positive heuristics *before* the original sort. Keep protection
    // for an adverse simulation and all of the underlying inventory detail.
    internal static RelicDraft.Estimate? Constrain(RelicDraft.Estimate? delta,ReviewItem[]? proof,ISet<string> common)
    {
        if(delta==null||!Meal.Black||delta.LostSurvival)return delta;
        proof??=Array.Empty<ReviewItem>();
        var allow=proof.Where(p=>p.Comparable&&!common.Contains(p.Id)).Select(p=>p.Id).ToHashSet();
        bool stop=delta.Items.Any(x=>x.Effective&&OfferProof.ById.ContainsKey(x.Id)&&!allow.Contains(x.Id));
        if(!stop)return delta;
        var items=delta.Items.Select(x=>x.Effective&&OfferProof.ById.ContainsKey(x.Id)&&!allow.Contains(x.Id)?
            x with{Effective=false}:x).ToArray();
        return delta with{Items=items,SingleHitPct=null,
            Changes=items.All(x=>common.Contains(x.Id))?delta.Changes:
                delta.Changes.Append("条件待核的项目不单独抬高抓位。").ToArray()};
    }
}
