using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
using Budget=Bento.Strategy.ChainBudget;
using Price=Bento.Strategy.ChainBudget.Cost;
using Kind=Tide.ReservePlan.Act;
using Proof=Bento.Strategy.OfferProof;
namespace Tide;

// Ephemeral. There are no default prices and no look-ahead from unopened tickets.
internal sealed class DecisionSheet
{
    internal string Target="",Shop="";
    internal bool GoalFirst;
    internal Role First,Later;
    internal ReservePlan.Wish? Locked;
    internal int? ShopPrice;
    internal int View,Index;
    internal string Job="";
    internal void ResetPrice(string field){
        if(field.StartsWith("目标",StringComparison.Ordinal)||Locked?.Path is {} p&&field.StartsWith(p.Label,StringComparison.Ordinal))
            Locked=null;
        if(field=="商店锭")ShopPrice=null;
    }
    internal ReservePlan.Results Calculate(Run run,ChainSheet.Report report){
        var notes=new HashSet<string>(StringComparer.Ordinal);
        var dossier=new LinkDossier(run);
        var pool=new List<ReservePlan.Option>();
        var observed=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
        var kinds=report.Alternatives.Where(x=>x.Offer is {Owned:false,Promotion:false}&&!x.Bonus).ToArray();
        foreach(var z in kinds){
            var a=z.Offer!;
            var proof=dossier.Effects(a.Name,a.Grade,z.Change!.Slot,z.Change.Deferred||z.Crew.Any(i=>i.Name==a.Name),true);
            if(!observed.TryGetValue(a.Name,out var set))observed.Add(a.Name,set=new(StringComparer.Ordinal));
            set.UnionWith(proof.Where(p=>p.Comparable).Select(p=>p.Id));
        }
        HashSet<string> shared=new(StringComparer.Ordinal);
        if(observed.Count>1){
            shared.UnionWith(observed.Values.First());
            foreach(var cell in observed.Values.Skip(1))shared.IntersectWith(cell);
        }
        foreach(var z in report.Alternatives){
            bool first=ReservePlan.Extra(z.Crew,report.First,First);
            int extra=(first?1:0)+(z.Bonus?1:0);
            var coverage=new List<string>();
            if(first)coverage.Add("首战另补"+Meal.Title(First));
            if(z.Bonus)coverage.Add("后战各分支另补"+Meal.Title(Later));
            string duty=coverage.Count>0?string.Join("，",coverage)+"。":"";
            if(z.Offer is {} item&&z.Change is {} change){
                var kind=item.Owned?Kind.Reserve:item.Promotion?Kind.Advance:item.Temporary?Kind.Hire:Kind.Recruit;
                var effects=dossier.Effects(item.Name,item.Grade,change.Slot,true,true);
                string info=LinkDossier.Line(effects,shared);
                // Mention individual effects without treating them as a new
                // utility scale or rewarding a pre-existing passive twice.
                var description=duty+(item.Promotion?"仅调整原位的技能，已持被动不重算。":"")+
                    (info.Length==0?"":item.Name+" · "+info+"。");
                pool.Add(new(z.Course,kind,item.Name,kind==Kind.Recruit,extra,false,description));
                continue;
            }
            pool.Add(new(z.Course,Kind.Wait,Additional:extra,Detail:duty));
            if(ShopPrice is not int amount||amount is <0 or >9999||Shop=="")continue;
            var offer=z.Course with{First=new Price(amount,0,0)};
            if(Shop=="ticket"){
                pool.Add(new(offer with{Label="购券 · 未开"},Kind.Ticket,Additional:extra,Detail:duty));
                continue;
            }
            if(!LinkDossier.Enabled||!Proof.ById.TryGetValue(Shop,out var rule))continue;
            if(LinkDossier.Has(run,Shop)){notes.Add(rule.Name+"已持有，不重复计算。");continue;}
            var recipients=new List<string>();var more=new HashSet<string>(StringComparer.Ordinal);
            foreach(var member in z.Crew){
                var answer=dossier.Effects(member.Name,BG.Rank(run,member.Name),member.Skill.Slot,true,true,rule,true)
                    .SingleOrDefault(x=>x.At==Proof.Form.Buying);
                if(answer==null)continue;
                if(answer.Comparable)recipients.Add(member.Name);
                else more.Add(answer.Reason);
            }
            if(recipients.Count==0){
                notes.Add(rule.Name+" · "+(more.Count>0?string.Join("、",more):"本战无已核受益人")+"。先不计入。");
                continue;
            }
            string detail=duty+"按本战已选技能，"+string.Join("、",recipients)+" 可受益。"+
                RelicBridge.Here.Single(t=>t.Id==Shop).Text+"。";
            // An item may be compared but does not earn a fictional combat
            // slot. A price, a confirmed recipient and a valid branch are required.
            pool.Add(new(offer with{Label="试买 · "+rule.Name},Kind.Shop,rule.Name,false,extra,true,detail));
        }
        var goal=Target==""?null:Locked?.Name==Target?Locked:new ReservePlan.Wish(Target);
        var all=ReservePlan.Compare(report.Balance,report.Keep,pool.ToArray(),report.Paths,goal,Meal.HeldForPlan(run),GoalFirst);
        return all with{Notes=report.Blocked.Concat(notes).Concat(all.Notes).Distinct().ToArray()};
    }
}
