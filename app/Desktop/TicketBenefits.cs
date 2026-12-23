// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // Cross-theme names are not keys. An explicit id must agree with the active chapter and label.
    // A manually entered item without an id can still be matched by its full name.
    static Benefit? TicketItem(Goods a,int topic)
    {
        if(a.used||a.type!="收藏品"||Theme!=topic||string.IsNullOrWhiteSpace(a.name)||
            !string.IsNullOrEmpty(a.id)&&string.IsNullOrWhiteSpace(a.id))return null;
        return RelicBridge.Match(a) is {} v&&v.Theme==topic?v:null;
    }

    // Check just these two effects. Other story flags include event objects, not just relics.
    internal static bool StoryTicketSource(Goods a)
    {
        string? id=a.name switch{
            "人事部密信"=>"rogue_4_relic_legacy_187",
            "奎萨图什塔允诺"=>"rogue_4_relic_curse_2",
            _=>null
        };
        return id==null||a.type=="收藏品"&&(string.IsNullOrEmpty(a.id)||a.id==id);
    }

    internal sealed record SnowOffer(string Caption,int? Cut);
    internal static SnowOffer SnowRate(Run r,int stars)
    {
        if(!Catalog.Sami||stars is <4 or >6)return new("",0);
        string target="tier_"+stars;
        string[] names={"地区行动方案","全局作战文件","人事部密信"};
        string role=names[stars-4];
        Dictionary<string,string>? found=null;
        foreach(var g in r.Bag){
            if(g.used||g.type!="收藏品"||string.IsNullOrWhiteSpace(g.name))continue;
            var n=RelicLabel(g.name.Trim());
            if(!n.StartsWith(role,StringComparison.Ordinal)&&n!="一份演讲稿")continue;
            if(TicketItem(g,3) is not {} b||!b.Parts.Any(p=>p.key=="recruit_cost"&&
                p.N("delta")==-2&&p.S("rarity").Split(',').Contains(target)))continue;
            (found??=new())[b.Id]=b.Name;
        }
        if(found==null)return new("",0);
        // Do not assume distinct grades can coexist or that the global and star reductions stack.
        if(found.Count>1)return new("多项减免待核",null);
        return new(found.Values.Single(),2);
    }
    internal static int? SnowPrice(Run r,int stars,bool advance=false,int plan=0)
    {
        int? standard=DraftGuide.Cost(r.Difficulty,stars,advance,plan);
        if(advance||stars<4||standard==null)return standard;
        return SnowRate(r,stars).Cut is int off?Math.Max(0,standard.Value-off):null;
    }

    internal sealed record NextItem(Benefit Row,bool Unclear);
    internal sealed record VoucherCheck(NextItem[] Next,bool Capacity){
        internal NextItem? Single=>Next.Length==1&&!Next[0].Unclear?Next[0]:null;
        internal string Indicator=>Capacity?"read":Single is {} gift?gift.Row.Grant.ToString():Next.Length>0?"verify":"";
    }
    internal static VoucherCheck OnVoucher(Run r)
    {
        VoucherCheck none=new(Array.Empty<NextItem>(),false);
        if(r.Done||ChainLocked(r)||VerifyFirst(r))return none;
        if(Catalog.Sui){
            bool check=r.Bag.Any(a=>!a.used&&a.name=="临渊符"&&TicketItem(a,5) is {Id:"rogue_5_relic_res_1"} b&&
                b.Parts.Any(p=>p.key=="immediate_reward"&&p.S("id")=="rogue_5_stash_recruit"&&p.N("count")==1));
            return check?none with {Capacity=true}:none;
        }
        if(!Black||r.Bag.Count==0)return none;
        var list=new List<NextItem>();
        var known=new HashSet<string>(StringComparer.Ordinal);
        var members=BG.Members(r);
        foreach(var a in r.Bag){
            if(TicketItem(a,6) is not {Grant:>=9 and <=14} b||
                !b.Parts.Any(p=>p.key=="next_recruit_upgrade_char_buff"&&p.S("char_buff")=="rogue_6_from_relic_"+b.Grant))continue;
            if(a.Recipients is {Length:1} owner&&members.Contains(owner[0])&&a.Layers is null or 1){
                known.Add(b.Id);continue;
            }
            list.Add(new(b,a.Recipients is {Length:>0}||a.Layers is not (null or 1)));
        }
        if(list.Count==0)return none;
        // An assigned copy next to another copy with no owner is not a second promise.
        return new(list.Select(x=>known.Contains(x.Row.Id)?x with{Unclear=true}:x).ToArray(),false);
    }
}
