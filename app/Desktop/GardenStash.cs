using BG=Tide.BossGuide;
using GS=Tide.GardenStudy;
namespace Tide;

// Only the ticket kind persists. Temporary choices, prices and random
// promotions must be read from the new screen after presenting a ticket.
public sealed record GardenSlip(Guid Key,string Kind);
public sealed class StoredSlips
{
    public int? Slots{get;set;}
    public int? Grade{get;set;}
    public List<GardenSlip> Hand{get;set;}=new();
}
internal static class GardenStash
{
    internal sealed record Card(string Id,string Name,string Group,string[] Jobs,int[] Stars,int[] Free,string[] Extra,bool Random,bool Direct){
        internal bool Fits(BG.Actor op)=>Stars.Contains(op.stars)&&(Jobs.Contains(op.job)||Extra.Contains(op.name));
        internal string Range=>Random?$"随机 {Stars.Single()} 星"+(Direct?"直升":"")+"临招，按实际结果登记":
            (Jobs.Length==8?"全职业":string.Join("、",Jobs))+(Stars.Length==5?" · 最高五星":"")+
            (Free.Length==1?" · "+Free[0]+" 星临招":Direct?" · 直升":Id.EndsWith("_discount")?" · 部分直升":Id=="all_premium"?" · 精英临招":"");
    }
    internal sealed record CatalogData(int Min,int Max,Card[] Cards);
    static readonly Lazy<CatalogData> table=new(()=>GardenData.Read<CatalogData>("stash"));
    internal static CatalogData Deck=>table.Value;
    internal static Card? Find(string id)=>Deck.Cards.FirstOrDefault(x=>x.Id==id);
    internal static GardenSlip[] Current(Run r)=>r.Stash?.Hand?.ToArray()??Array.Empty<GardenSlip>();
    internal static int? Slots(Run r)=>r.Stash is {Slots: int k} s&&s.Grade==r.Difficulty&&k>=Deck.Min&&k<=Deck.Max?k:null;
    internal static bool Present(Run r,GardenSlip s)=>s.Key!=Guid.Empty&&Find(s.Kind)!=null&&
        Current(r).Count(v=>v.Key==s.Key)==1&&Current(r).Any(x=>x==s);
    internal static bool Capacity(Run r,int? slots){
        if(r.Done||slots<Deck.Min||slots>Deck.Max||slots<Current(r).Length)return false;
        var z=r.Stash??=new();z.Slots=slots;z.Grade=r.Difficulty;
        r.Log("留存上限 · "+(slots?.ToString()??"未核"));return true;
    }
    internal static bool Store(Run r,string kind){
        if(r.Done||Find(kind) is not {} card||Current(r).Length>=(Slots(r)??Deck.Max))return false;
        (r.Stash??=new()).Hand.Add(new(Guid.NewGuid(),kind));
        r.Log("已留存 · "+card.Name);return true;
    }
    internal static bool Remove(Run r,GardenSlip slot,bool after=false){
        if(r.Done||!Present(r,slot))return false;
        r.Stash!.Hand.Remove(slot);
        if(!after)r.Log("移出留存 · "+Find(slot.Kind)!.Name);
        return true;
    }
    internal static string Guard(Run r,GardenSlip s,BG.Actor a,BG.Ticket t,bool rite){
        if(!Present(r,s)||Find(s.Kind) is not {} q)return "这张留存券已变动，请重新出示";
        if(!rite||t.AdvanceOnly)return "留存券需在特殊招募核对";
        if(!q.Fits(a))return "不在这张留存券的职业或星级范围";
        if(q.Random){
            if(!t.Temporary||t.Price!=0)return "随机临招仅按实际结果用 *姓名 登记";
        }else if(q.Direct&&BG.Top(a)>=2&&!BG.Members(r).Contains(a.name)&&!t.Direct)
            return "直升券按 +姓名=实际价 填写";
        return "";
    }
    // A shortlist of known members, never a claim that they are on-screen.
    internal static string[] Candles(Run r,Card q){
        if(q.Random)return Array.Empty<string>();
        return BG.Available(r).Where(n=>BG.Actors.TryGetValue(n,out var a)&&q.Fits(a)&&
               BG.Rank(r,n)==2&&r.Garden?.Guests.Contains(BG.Identity(n))!=true)
            .OrderBy(n=>n,StringComparer.Ordinal).ToArray();
    }
    // This is a role check on the present guest list. No unrevealed
    // candidate, future ticket or price is assumed to be available.
    internal static string Brief(Run r){
        var slots=Current(r);
        if(slots.Length==0)return "未登记留存。可核对明烛台试炼或本局一次的司岁台库存。";
        var cards=slots.Select((slip,i)=>(card:Find(slip.Kind),i)).Where(x=>x.card!=null)
            .Select(x=>(card:x.card!,index:x.i+1)).ToArray();
        if(cards.Length==0)return "请核对留存券种类。";
        var gaps=GS.Missing(r,null,GardenPlan.Active(r,true));
        var choice=cards.SelectMany(x=>Candles(r,x.card).Select(n=>(x.index,n,roles:GS.Roles(BG.Actors[n]))))
            .Select(x=>(x.index,x.n,gap:Array.FindIndex(gaps,x.roles.Contains)))
            .OrderBy(x=>x.gap<0?int.MaxValue:x.gap).ThenBy(x=>x.index).FirstOrDefault();
        if(choice.n!=null)return $"第 {choice.index} 张，先核对 {choice.n} 能否仅秉烛"+(choice.gap>=0?$"，补伺烛客的{gaps[choice.gap]}。":"。");
        if(cards.All(x=>x.card.Random))return "随机临招只记实得结果，先别算进伺烛客。";
        foreach(string gap in gaps){
            string[] jobs=gap switch{
                "阻挡"=>new[]{"重装"},"治疗"=>new[]{"医疗"},"回费"=>new[]{"先锋"},
                "高台输出"=>new[]{"术师","狙击"},_=>Array.Empty<string>()};
            var pick=cards.Where(x=>!x.card.Random&&x.card.Jobs.Any(jobs.Contains))
                .OrderBy(x=>x.card.Jobs.Length).ThenBy(x=>x.index).FirstOrDefault();
            if(pick.card!=null)return $"伺烛客缺{gap}。先看第 {pick.index} 张能否补{string.Join("或",pick.card.Jobs.Intersect(jobs))}，按新券面核价。";
        }
        return $"留存 {slots.Length} 张。出示后重核人选和价格，别沿用旧券面。";
    }
    internal static bool CanOfferAtGate(Run r,int floor)=>floor is >=2 and <=8&&!r.Done&&Current(r).Any(t=>Present(r,t));
    internal static string Gate(Run r,int floor,int guests){
        var team=guests>0?$"可出战伺烛客 {guests} 人。":"未记可出战伺烛客，可暂缓进场留火。";
        if(floor==1)return team+"首层固定入口不能用留存券燃烛。";
        if(GardenEnding.Recall(r,floor))
            team="已记追忆仪。若选录忆，先排除探查中和暂离者。正常入境时，"+team;
        if(!CanOfferAtGate(r,floor))return team+"入境前核对烛火和编队。";
        return team+"若选特殊招募，限一次，入境少得 1 点基础烛火。";
    }
}
