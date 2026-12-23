// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using Risk=Tide.LunchCoach.ForkRisk;
namespace Tide;

internal static partial class LunchCoach
{
    static void StoryFork(Junction x)
    {
        var r=x.Run;var h=x.H;int f=x.Floor;
        FirstPage(x);
        bool inner=f==9;
        bool passed=f is >=6 and <=8;
        if(x.Live(2)&&x.Step(2)<3&&passed)
            x.Add("crowns-past","二线 · 已过尾页","以实际第五层战斗为准，不再追交誓言。","选择过路线不等于打过双王记。","复核手里的六层和终场信物。",Risk.Check,20);
        if(x.Live(2)&&x.Step(2)<3&&!passed){
            if(SceneNow(x,2))
                x.Add("royal-stage","先核当前关卡","若已在"+r.Stage!.name+"，按本战排先锋与接敌。",CombinedCost(x),
                    x.Got("十戒")?"十戒只让残影生命减半，首领本体不变。":"没见十戒，按残影满血备战。",Risk.Check,6);
            else if(x.Got("巴别塔誓言"))
                x.Add("oath","尾页 · 双王记",f==5?"还在尾页就报出名讳。已见朝谒或魂灵朝谒就排开场。":"五层尾页仍须报出魔王名讳。",
                    CombinedCost(x),
                    "首波缺费先补先锋。十戒可选，不当作已经削弱。",Risk.Window,f==5?6:21);
            else if(x.Got("纯白花瓣")&&x.Got("无字地契"))
                x.Add("deed","去伪存真","将花瓣与地契一起解读。","要拿到巴别塔誓言，再在尾页报出名讳。",
                    "开局费用紧张就先安排低费接线，别把誓言算作已提交。",Risk.Window,9);
            else if(MayTakeCrown(x))x.Add("crowns","二层 · 戴冠式","互戴冠冕前先看两件遗愿的负荷。",AtCrown(x),
                "按收取前的读数估算，移动与其他变化另计。解读两件后卸下其负荷，得到誓言会使部署费 +3。",Risk.Window,8);
            else if(x.Step(2)>0||x.Got("纯白花瓣")||x.Got("无字地契"))x.Add("crowns-record","核实已有进度",
                "先核背包里的花瓣、地契或誓言。","本次不再把戴冠负荷加一遍。","若仅缺记录，补记之后再选下一步。",Risk.Check,8);
            else x.Add("crowns","二层 · 戴冠式",f<=2?"互戴冠冕，分别核对花瓣、地契。":"先核是否漏记两件遗愿或誓言。",
                inner?"断章编号不代表已经过二层。":"只在二层有这次机会。","若已确认错过，只保留其它仍可走的线。",
                f>2?Risk.Check:Risk.Window,8);
        }
        bool boat=!passed&&x.Live(4)&&!x.Got("阿纳萨羯磨")&&x.Got("片瓣");
        bool truth=!passed&&x.Live(3)&&x.Step(3)<2&&!x.Got("时与光")&&x.Got("先知长角");
        if(x.Live(4)&&x.Step(4)<3){
            if(SceneNow(x,4))x.Add("lotus-stage","授法 · 先留治疗","若已进授法，让治疗覆盖尼卢火。","奶满消火再集中打奎隆。","换场前核对莲座送达者，别把全队都算进去。",Risk.Check,8);
            else if(passed)x.Add("late4","已到后层","先核对是否进入逍遥兰若。","不为已过的五层回找莲瓣或狭路。","若后接五线，核实铸钥和终战人手。",Risk.Check,10);
            else if(x.Got("阿纳萨羯磨"))x.Add("duel-done","已取羯磨","五层首领也会加难。","精英与领袖最大生命 +50%。",
                "保两轮输出和治疗，不再重复交构想。",Risk.Caution,18);
            else if(!boat)x.Add("petal","失与得 · 一片莲瓣","先补给再决定清空锭。","选过方盒不能再选莲瓣。拿片瓣后战斗收入减半。",
                "还没核对两名对空或没有后续狭路时，不靠临时补人赌这次转线。",Risk.Caution,13);
            else{
                var duel=Catalog.Stages.FirstOrDefault(t=>t.id=="ro4_duel_b");
                var air=BranchSeats(r,duel,Routable(r,duel),Role.Air,Role.Air);
                x.Team=new(BranchSeats(r,null,Routable(r,null,true),CoreSeats),air,null,"轻舟共渡",Array.Empty<string>(),"",Array.Empty<Role>(),Array.Empty<Role>());
                bool ready=air.Gaps.Length==0;
                x.Add(ready?"duel":"no-air","双莲座 · 两个独立席位",ready?"有两名对空候选，仍需核攻击范围和起手费。":"稳定对空没凑到两人，先别交构想。",
                    "仅飞行单位。打赢最难的双莲座，选取阿纳萨羯磨才算拿到信物。",
                    "失败后可再找狭路。先补缺口，下一处没有确认前不保证能重试。",ready?Risk.Window:Risk.Stop,ready?12:3);
            }
        }
        if(x.Live(3)&&x.Step(3)<4){
            if(SceneNow(x,3))x.Add("city-stage","圣城 · 复核开场","若已在圣城，按手牌实价排首批部署。","本关不用再为真相交构想。","先保近门接敌，再留后段爆发。",Risk.Check,9);
            else if(passed)x.Add("late3","已到后层","先核对是否进入辉光天顶。","不再为进入六层刷新真相。","有无终之钥时，另核终战准备。",Risk.Check,10);
            else if(x.Got("时与光"))
                x.Add("light","已取时与光",inner?"时光凯旋还有首领要打。":"准备辉光天顶，另核是否持有无终之钥。",
                    "思绪负荷会增加，换区重新核对。","先保当前战，进过断章也不能直接算已通关。",Risk.Caution,13);
            else if(inner)x.Add("interlude","断章 · 核地图","长角在断章内不生效，别在这里为它刷格。",
                "只有对应断章里的扣响异音能取时与光。","若是别的断章，出来再核原图。补好紧急战和时光凯旋需要的人。",Risk.Check,4);
            else if(x.Step(3)>=2)x.Add("chapter","已记补足缺陷","确认是否进入对应断章，另核扣响异音和时与光。","不重复安排已记的 2 缕构想。","若误记，可在结局步骤撤回。",Risk.Check,4);
            else if(!truth)x.Add("box-horn","先知长角","先在失与得核对一个方盒。","与一片莲瓣互斥，先看后续还有没有刷新机会。",
                "常规刷新另加 2 缕入章。看不到可刷的格子就保构想。",Risk.Window,13);
        }
        if(!inner&&(truth||boat))StoryPrice(x,truth);
        if(!x.Live(5)||x.Step(5)>=4)return;
        if(x.LastCheck&&h.LastOnly){
            string boss=f==7?"授法":"圣城";
            x.Add("last-only","余路 · "+boss,"若只剩首领，按本战排人。",
                "未核到无终之钥，也没有能触发孤注一掷的路。持有遗愿不等于已经铸钥。",
                "地图没看全就取消试算。若钥匙已在手，先补记背包再核转场。",Risk.Stop,1);
            return;
        }
        if(f==8){
            x.Add("last","不容拒绝","当前已到终战，按现有人手排三场地。","先核对能否按时再部署，别把同一人排在两个地方。",
                "不再回找遗愿或重排铸钥。",Risk.Window,2);
            return;
        }
        if(x.Got("无终之钥")||x.Got("终结的骨架")||x.Got("终结的躯体")||x.Got("终结的实相")){
            x.Add("key","铸钥已核","按实际终结藏品检查费用与生存。","无需为五线再耗构想解读。末层过后还要打不容拒绝。",
                "先补回费和轮换。三场地转移要能接替。",Risk.Caution,14);
        }else if(new[]{"绝望","拯救","停止"}.FirstOrDefault(x.Got) is {} wish){
            string change=wish=="绝望"?"绝望就能铸钥，不必先花构想。":wish=="拯救"?"拯救可用，无须再升停止。":"停止还会增加终战敌人。";
            x.Add("bequest","孤注一掷 · "+wish,change,"若有多种，先比难度。铸钥会加 2 部署费，敌人所受物法伤害降低 20%。"+
                (wish=="绝望"?"再解读会加难。":"这档起敌人攻击 +20%。"),
                "先核信物和当前队。只有确认换出无终之钥才排终战。",Risk.Window,13);
        }else x.Add("chorus","还没核到遗愿",x.Got("预言显像")?"先把终曲合声打掉，再看绝望。":"看空无前兆或已有继承机会。",
            "终曲合声能跨战留血。漏过去时拿到其它收藏品也不等于绝望。",
            "可用战斗或后续不期而遇不明确时，先保眼前战斗。",Risk.Window,24);
    }

    static void StoryPrice(Junction x,bool truth)
    {
        var h=x.H;var r=x.Run;
        var env=new SarkazEffects(r,x.Floor);
        int keep=Math.Clamp(env.Settings.Reserve,0,999);
        string label=truth?"待诉说的真相":"轻舟共渡";
        if(h.InPlace){
            int? left=h.Ideas-2;
            x.Add("event",label+" · 已在选项前",left==null?"核对到达后的构想。":
                left>=keep?"只算本次付 2 缕，余 "+left+"。":"计入预留还差 "+(keep-left)+" 缕。",
                "已抵达就不重扣刷新和纵移。按实际到账数，不提前算奖励。",
                "尚未确认选项就退回赶路试算。",left>=keep?Risk.Window:Risk.Check,4);
            return;
        }
        bool roll=truth&&!h.TruthOnMap;
        string order=roll?"刷新 → 移动 → 事件 2 缕":truth?"移动 → 事件 2 缕":"移动 → 双莲座 2 缕";
        if(roll&&env.Squad==2&&h.Refresh==0){
            x.Add("roll-conflict",label+" · 首刷冲突","点刺首刷与长角都在，先看刷新结果。",
                "不能把免费首刷预定为真相。","确已刷出真相再选「真相已露」，重读构想与负荷。",Risk.Check,3);
            return;
        }
        if(!h.VerticalKnown||roll&&h.Refresh is not (0 or 1)){
            x.Add("verify-fee",label+" · 赶路前","核对"+(truth?"实价和":"")+"走法，再安排 2 缕。",
                order+"。"+(roll?"已刷出请选择「真相已露」。确认免费才填 0。":""),
                "点刺与长角冲突、路径未亮或触发不明，都不要当作必达。",Risk.Check,8);
            return;
        }
        var start=new Mind(h.Ideas,h.Load,h.Limit);
        var give=truth?SarkazAction.Truth:SarkazAction.Boats;
        var fee=roll?new RollOffer(h.Refresh,13,"按已确认的刷新目标与价格试算"):null;
        var result=x.Payment=SarkazTravel.Check(env,start,h.Life,truth?13:8,h.Side,give,fee,truth&&!roll);
        x.Add(result.Blocked?"blocked":"cost",label+" · 路费",result.Blocked?"先别按这条路花。":"账面够用，再核目标格。",
            result.Detail,order+"。"+(result.Blocked?"用事件扣费不能解除进格前的阻滞。":"只算已明示的入口，刷新后重新认图。"),
            result.Blocked?Risk.Check:Risk.Window,7);
    }
}
