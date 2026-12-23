// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // One quote for the FIRST ordinary operator card. Never modify the printed
    // price, include DP already received, or transfer a discount to a token.
    internal sealed record EntryPrice(int Base,int Delta,int ExtraBlock,string Adjustments,string Check)
    {
        internal bool Changed=>Adjustments!=""||Check!="";
        internal int? First=>Check==""?Base+Delta:null;
        internal string Text=>Check!=""?Check+"，按亮牌核价":
            Changed?Base+" → 约 "+First+" 费（"+Adjustments+"）":"基础 "+Base+" 费";
    }

    internal sealed class EntryCosts
    {
        readonly Benefit[] items;
        internal static readonly EntryCosts Empty=new(Array.Empty<Benefit>());
        readonly bool mixedEnd;
        static bool Final(Benefit b)=>b.Id is "rogue_4_relic_final_8" or "rogue_4_relic_final_9" or "rogue_4_relic_final_10";
        static readonly Lazy<Dictionary<string,ActorSpec>> roster=new(()=>
            RelicBridge.People.ToDictionary(x=>x.Name,x=>x.Actor,StringComparer.Ordinal));
        internal static bool Known(Benefit b)=>b.Theme==Theme&&b.Type=="收藏品"&&
            b.Id.StartsWith("rogue_"+Theme+"_relic_",StringComparison.Ordinal)&&
            RelicBridge.Here.Any(t=>t.Id==b.Id&&ReferenceEquals(t,b));
        // The previous two stages of the Sarkaz terminal path are replacements,
        // not stackable. A stale journal containing both forms needs correction.
        internal EntryCosts(IEnumerable<Benefit> owned)
        {
            items=owned.Where(Known).DistinctBy(t=>t.Id).ToArray();
            mixedEnd=items.Count(Final)>1;
        }
        internal static EntryCosts For(Run r)=>r.Done||r.Bag.Count==0?Empty:
            new(r.Bag.Where(g=>!g.used&&g.type=="收藏品"&&g.Layers is not <=0)
                .Select(g=>RelicBridge.Match(g)).OfType<Benefit>());
        internal static string Signed(int n)=>n>0?"+"+n:n.ToString();
        internal bool Sand=>items.Any(i=>i.Id is "rogue_6_relic_final_1" or "rogue_6_relic_final_2");
        internal int Discs=>items.Count(i=>i.Id is "rogue_6_relic_final_1" or "rogue_6_relic_final_2");
        internal bool Has(string key)=>items.Any(i=>i.Id==key);
        internal int FlatStart=>items.Where(b=>b.Id!="rogue_4_relic_encounter_4")
            .SelectMany(b=>b.Parts).Where(p=>p.key=="level_init_cost_add"&&p.blackboard.Length==1&&p.Has("value")).Sum(p=>(int)p.N("value"));
        internal string StartNote(){
            var cues=new List<string>();
            if(FlatStart!=0)cues.Add("开场费用 "+Signed(FlatStart));
            if(Has("rogue_5_relic_richg_2"))cues.Add("圆木轮按编队先锋每人再加 10");
            if(Has("rogue_5_relic_richg_1"))cues.Add("凭证按当时每 3 锭加 1");
            if(Has("rogue_3_relic_hand_2"))cues.Add("应机之手击杀后按新牌价再排");
            if(Has("rogue_5_relic_final_8"))cues.Add("小磨唧使自然回费减半");
            return cues.Count>0?string.Join("，",cues)+"。填当前费用，已到账的不再加。":"";
        }
        internal static ActorSpec? Agent(string name)=>roster.Value.GetValueOrDefault(name);
        internal static bool Fixed(BuffPart p)=>p.key=="char_attribute_add"&&p.Has("cost")&&
            !p.IsEquipment&&p.N("cost") is >=-20 and <=20&&decimal.Truncate(p.N("cost"))==p.N("cost")&&
            p.blackboard.All(k=>k.key is "cost" or "block_cnt" or "selector.profession" or "selector.sub_profession" or "selector.buildable");
        internal static string Pending(Benefit b,ActorSpec who)=>b.Id switch{
            "rogue_6_relic_fight_11"=>"他缚减半且落地失血",
            "rogue_6_relic_book_3" when who.Job=="tank"=>"铁卫首放折扣",
            "rogue_5_relic_legacy_98" when who.Job=="pioneer"=>"先锋半价",
            "rogue_5_relic_legacy_87" or "rogue_6_relic_legacy_141"=>"钱伥换价",
            "rogue_5_relic_final_4"=>"墨化残碑随机免单",
            "rogue_4_relic_fight_10"=>"原始痕迹要核对是否使用灵感",
            "rogue_3_relic_fight_9"=>"远见者之示随机改价",
            "rogue_3_relic_fight_8"=>"凝冰砥石随机翻倍",
            "rogue_6_relic_cargo_3"=>"空床需核对四个空栏",
            _=>""
        };

        internal EntryPrice At(string name,int basic,bool relative=false)
        {
            if(items.Length==0)return new(basic,0,0,"","");
            if(Agent(name) is not {} who)return new(basic,0,0,"","职业待核");
            int delta=0,block=0;
            var parts=new List<string>();var pending=new List<string>();
            if(mixedEnd)pending.Add("终结形态冲突");
            foreach(var b in items){
                string issue=Pending(b,who);
                if(issue!=""){pending.Add(issue);continue;}
                if(mixedEnd&&Final(b))continue;
                foreach(var p in b.Parts.Where(Fixed)){
                    if(who.Qualifies(p)!=true)continue;
                    int step=(int)p.N("cost");
                    delta+=step;block+=(int)p.N("block_cnt");
                    parts.Add(b.Name+" "+Signed(step));
                }
            }
            if(!relative&&basic+delta<=0&&parts.Count!=0)pending.Add("触及费用下限");
            return new(basic,delta,block,string.Join("、",parts),string.Join("、",pending));
        }
        internal EntryPrice? Card(string name,int grade)
            =>People.Value.TryGetValue(name,out var who)&&grade>=0&&grade<who.cost.Length?At(name,who.cost[grade]):null;
        internal string Advice(string name,int grade,int? slot)
        {
            var quote=Card(name,grade);
            if(quote is not {Changed:true})return "";
            string cue=quote.ExtraBlock>0?" · 阻挡数 +1":"";
            if(name=="酒神"&&slot==2&&grade>=1)
                cue+=Sand?"。猫另核亮牌，别套本人的减费":"。猫基础 5 费，另看召唤物折扣";
            return "首放  "+quote.Text+cue;
        }
    }
}
