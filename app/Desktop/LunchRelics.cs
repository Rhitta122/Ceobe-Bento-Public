using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // The numbers printed to the player below are in-game effects. Need
    // priorities are planning heuristics in the same scale as LunchBrief.
    // Do not turn a suggested ending, a recognition cue or a used object into a buff.
    internal sealed record Pressure(string Item,string Advice,Need[] Wants);
    internal static string RelicLabel(string name)
    {
        if(name.Length>=2&&name[0]=='“'&&name[^1]=='”')name=name[1..^1];
        return name=="小磨叽"?"小磨唧":name;
    }
    internal static bool Carry(Run run,string name)=>run.Bag.Any(g=>g.type=="收藏品"&&!g.used&&RelicLabel(g.name)==name);
    internal static Pressure[] RelicStudy(Run r,Stage? stage)
    {
        if(r.Bag.Count==0)return Array.Empty<Pressure>();
        var items=r.Bag.Where(x=>x.type=="收藏品"&&!x.used).Select(x=>RelicLabel(x.name)).ToHashSet(StringComparer.Ordinal);
        bool Has(string id)=>items.Contains(id);
        var result=new List<Pressure>();
        void Why(string id,string detail,params Need[] want)=>result.Add(new(id,detail,want));
        if(Black)
        {
            int tax=(Has("沙盘α")?2:0)+(Has("沙盘β")?3:0);
            if(tax!=0)Why(tax==5?"沙盘α＋β":tax==2?"沙盘α":"沙盘β",
                $"部署费用 +{tax}。先看第一波前能下几个先锋和接线位。",new Need(Role.Income,30+tax));
            if(Has("怦然信标"))Why("怦然信标","我方生命 −40%，敌方生命 +20%。先看谁能扛住第一击，再补治疗和轮换。",new(Role.Guard,33),new(Role.Relief,26),new(Role.Heal,36),new(Role.Burst,25));
            if(Has("生命蓝图"))Why("生命蓝图","敌人攻击和移速 +30%，生命 +50%。精英和领袖登场后的前 30 秒物法减伤 50%。先接线拖住，核对登场时机再交爆发。",new(Role.Block,33),new(Role.Guard,32),new(Role.Heal,31),new(Role.Control,27),new(Role.Burst,32));
            if(Has("祭日之契"))Why("祭日之契","再部署时间 +50%。尽量用常驻接线和第二人接替。用加工品移动会损毁该加工品。",new(Role.Block,27),new(Role.Relief,26));
            if(stage?.id=="ro6_b_6"){
                if(Has("击坠“神明”"))Why("击坠“神明”","在特殊节点确认生效后，仅首次灾厄之口不摧毁危朽。后续轮次仍须准备备用站位。");
                if(Has("湮没“光明”"))Why("湮没“光明”","在特殊节点确认生效后，灾厄之口伤害降低。仍要照顾锁定目标。");
                if(Has("焚毁“文明”"))Why("焚毁“文明”","在特殊节点确认生效后，灾厄之口无法封锁待部署区。先看现场能否补人。");
            }
        }
        else if(Catalog.Sui)
        {
            if(Has("小磨唧"))Why("小磨唧","自然回费减半。首波先补主动回费或低费接线，别按平时的落地顺序。",new(Role.Income,39),new(Role.Block,25));
            if(Has("云与漆"))Why("云与漆","部署后 60 秒内每秒流失 2% 最大生命。先铺治疗再下主力，换位后重算。",new Need(Role.Heal,40));
            if(Has("忘生珍珑"))Why("忘生珍珑","部署后损失 50% 技力。面板技力差不能直接当作首轮等待时间，核对落地读数。");
            if(Has("无封长盒"))Why("无封长盒","精英和领袖防御 +30%、攻速 +20。提前补法伤和承伤，收尾先清场上雕伥，减少目标生命损失。",new(Role.Arts,25),new(Role.Guard,27),new(Role.Area,23));
            if(Has("隐蝶墨")&&!Has("墨化残碑"))Why("隐蝶墨","岁躯出现时分散落位，留远程火力打落爪后的窗口。",new Need(Role.Reach,21));
            if(Has("不赦"))Why("不赦","敌人生命和防御 +50%。先看法伤或真伤，再确认是否有持续召唤需要清杂。",new(Role.Arts,32),new(Role.Area,26),new(Role.Burst,24));
            if(Has("不息")){
                bool inside=stage!=null?GardenStudy.Candle(stage)&&stage.name!="谋岁者":r.Floor>8;
                Why("不息",inside?"敌人攻击 +30%。残识内不套用外层的逐层削弱。":
                    "敌人攻击 +30%。残识外伺烛客及召唤物会逐层削弱，来去处还要额外削弱。优先核对常驻替补。",new(Role.Guard,29),new(Role.Heal,31));
            }
            if(Has("追忆仪"))Why("追忆仪","战后经验与锭减半。取得时清空锭和希望，请按当前读数核对，不再重复扣款。");
        }
        else if(Catalog.Sarkaz)
        {
            if(Has("巴别塔誓言"))Why("巴别塔誓言","部署费用 +3，起手先保回费。",new Need(Role.Income,31));
            if(Has("片瓣"))Why("片瓣","战斗经验和锭减半。先看有无狭路相逢，不按常规战斗预支收入。");
            if(Has("阿纳萨羯磨"))Why("阿纳萨羯磨","精英和领袖生命 +50%。按两轮输出准备治疗与技能轮换。",new(Role.Burst,31),new(Role.Heal,28));
            var keys=new[]{"终结的骨架","终结的躯体","终结的实相"}.Where(Has).ToArray();
            if(keys.Length>1)Why("铸钥记录冲突","核对仅有的一件「终结的」收藏品，再比较费用和敌方强化。");
            else if(keys.Length==1){
                bool strong=keys[0]!="终结的骨架",extra=keys[0]=="终结的实相";
                var needs=new List<Need>{new(Role.Income,32),new(Role.Burst,28)};
                if(strong){needs.Add(new(Role.Guard,29));needs.Add(new(Role.Heal,31));}
                if(extra&&stage?.id=="ro4_b_8")needs.Add(new(Role.Area,29));
                Why(keys[0],"部署费用 +2，敌人受到的物理和法术伤害降低 20%。"+(strong?"敌人攻击 +20%。":"")+
                    (extra?"最终战另有增援。":"")+"先保起手回费，预留第二轮输出。",needs.ToArray());
            }
            if(Has("预言显像")&&!Has("无终之钥")&&stage?.kind is "普通" or "紧急")
                Why("预言显像","终曲合声无法阻挡，攻击范围大。留远程输出，跨战斗继承剩余生命，击破后核对绝望。",new(Role.Reach,29),new(Role.Heal,30),new(Role.Burst,25));
        }
        else if(Catalog.Sami){
            if(Has("路网")&&r.Floor!=6&&(stage==null||stage.kind is "普通" or "紧急"))
                Why("路网","普通和紧急作战有额外敌人。留清杂与接线，再核下一层底路。",new(Role.Area,25),new(Role.Block,26));
            if(Has("坍缩之种"))Why("坍缩之种","攻击、生命 −15%。复核承伤与输出窗口，优先补能接替的位置。",new(Role.Guard,26),new(Role.Heal,28),new(Role.Burst,26));
            if(Has("空间碎片"))Why("空间碎片","携带人数 −4。核对实际编队上限，优先兼任，别再扣一次。");
            if(Has("深度灼痕"))Why("深度灼痕","目标生命上限 −12。按当前读数核对容错，护盾不抵上限。");
        }
        return result.ToArray();
    }
    internal static string RelicHint(Field view)
    {
        var gaps=view.Conditions.SelectMany(x=>x.Wants.Select(n=>(x.Item,n)))
            .Where(pair=>view.Plan.Strength.GetValueOrDefault(pair.n.Role)<2*pair.n.Count)
            .OrderByDescending(pair=>pair.n.Weight).DistinctBy(pair=>pair.n.Role).Take(2)
            .Select(pair=>pair.Item+" · "+Title(pair.n.Role)).ToArray();
        return gaps.Length>0?"信物影响　"+string.Join("，",gaps):"";
    }
}
