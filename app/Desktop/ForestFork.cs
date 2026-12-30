// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using Risk=Tide.LunchCoach.ForkRisk;
namespace Tide;

internal static partial class LunchCoach
{
    static void ForestFork(Junction x)
    {
        var r=x.Run;int f=x.Floor;var h=x.H;var chain=Chain(r);
        bool beacon=x.Got("怦然信标"),contract=x.Got("祭日之契");
        bool alpha=x.Got("沙盘α"),beta=x.Got("沙盘β");
        if(ChainLocked(r)){
            x.Add("locked","已保护证据","直接准备本战，不再安排派遣、购物或换线。",
                "此选择后不能离开。定位费不再预留。","核对实际部署费、接线和治疗。战后换层重读余额。",Risk.Stop,0);
            return;
        }
        if(PursuitHere(r,r.Map)){
            x.Add("pursuit","本层行动已用完",PursuitNotice,
                "先处理当前格。免行动的加工品也不能据此多走一步。",
                "转区后按新读数重算，不重复扣行动力。",Risk.Stop,0);
            if(h.Out!=null||h.Back!=null||h.Price!=null){
                var bill=new TripCost.Stop(h.Steps,h.Out,h.Back,h.Coins,x.Hold,h.Price);
                x.Trip=bill;
                x.Add("avoid","补给往返","先停下，别照当前方案绕店。",
                    bill.Left is not int left?"单价或随身锭待核。":left<0?"按标价还差 "+(-left)+" 锭。":
                        $"仅看标价会余 {left} 锭，须留 {x.Hold} 锭。",
                    "先核对当前事件和行动力。往返填 0 不代表有下一步。",Risk.Stop,2);
            }
            return;
        }
        if(VerifyFirst(r))
            x.Add("stale","行动或余额已变","重读本层行动力、希望和随身锭。","换层、付款前的余额不能沿用。",
                "需要临时比较时，只填这次看到的数值。",Risk.Check,3);
        if(x.Live(1)&&f<=5&&x.Step(1)==0){
            string path=alpha||beta?"持盘仍能打原首领，别为找箱另付定位费。":"不为第一结局绕路买盘。";
            x.Add("regular","五层 · 走原首领",f==5?"按原险路恶敌收尾，不点保护证据。":"留好原首领的接敌人手。",
                path+(beacon||contract?"已带后续信物，过关后仍要换层。":"能否续打要看信标或祭日之契。"),
                "先保证这一战，别提前把下一层的补给算进来。",Risk.Window,f==5?6:24);
        }
        if(x.Live(2)&&f<=5&&x.Step(2)<2){
            if(SceneNow(x,2)){
                x.Add("module-stage","核对是否已进"+r.Stage!.name,"若已进战，就不用再找盘或付定位费。",ModuleAdvice(x),
                    "仅查关不会解除预留，确认已定位后在连打页更新。",Risk.Check,6);
            }else if(!alpha&&!beta){
                x.Add("disc","未核到沙盘",f==5?"先核是否带盘，不按三个命运猜入口。":
                    f<=3?"商店看 β，二至四层留意「线人」的 α。":"四层最后核对「线人」的 α。",
                    "α 使部署费 +2，β 使部署费 +3。勾过进度也要核对是否仍持有。",
                    "若已错过，先保原首领。还有信标或祭日之契时，另核下一战。",f==5?Risk.Check:Risk.Window,10);
            }else if(f<5){
                x.Add("prepare","沙盘已核","起手按部署费用 +"+((alpha?2:0)+(beta?3:0))+" 重排。",
                    alpha&&beta?"双盘在五层会自动标记。":"再拿一盘可换定位，但首波部署更贵。",
                    "低费接线不足时，先保本战，不为凑双盘放弃过渡。",Risk.Plain,19);
            }else{
                bool marked=alpha&&beta||chain.Marked;
                string where=marked?"按标记核对，不再预留定位费。":chain.Fee==50?
                    "你已选择另留 50 锭。支付后重读余额，再核标记。":
                    "单盘不分外观。只在「好奇心与死」实际报 50 锭时比较是否付费。";
                if(chain.Fee>0&&h.Coins is int coins&&coins<x.Hold)
                    x.Add("short-mark","定位 · 随身不足","先别按能定位规划。",
                        "付费加手动预留还差 "+(x.Hold-coins)+" 锭。零件估价不能抵扣。",
                        "先核查能否自己探路。确实放弃付费可在「连打」取消定位预留。",Risk.Check,5);
                x.Add(marked?"marked":"search","五层 · 窥视箱中",where,
                    "准备好再保护证据，选完不能离开。"+(contract?"持契还可选更难的失恒常量。":""),
                    "人没齐可在确认前先暂离，算清回程再补给。打原首领会错过二线。",
                    marked?Risk.Window:Risk.Caution,11);
            }
        }
        if(x.Live(3)){
            if(SceneNow(x,3))x.Add("ritual-stage","核对是否已进畸症","若已进战斗，按实际调谐结果开场。",
                "已交的材料和源私钥不能重复用。先核治疗与承伤。","若只在查关，回到当前关，再试交调谐材料。",Risk.Check,4);
            else if(!beacon){
                bool sent=chain.Sent||x.Step(3)>0;
                x.Add(sent?"sent":"tree","树源 · 信标",sent?"归队时另核信标和 2 希望。":
                    f<2?"二至四层留意先行一步。":f<=4?"派人前先看留下的接线和治疗。":"已过常规派出窗口，先核对信标。",
                    "树源派遣不进阶。没有实物记录，不把希望和下一战算进去。",
                    "沿途只剩一位治疗时先找替补。拿不到信标就保当前首领。",f>4?Risk.Check:Risk.Window,10);
            }else{
                bool fragile=BranchSeats(r,null,Routable(r,null),Role.Guard,Role.Heal).Gaps.Length>0;
                var plan=x.Ritual=Tune(x,fragile);
                bool skip=plan==null||plan.First>=3;
                string ready=plan==null||plan.Owned.Length==0?"没核到余下材料":"尚可核对"+string.Join("、",plan.Owned.Select(i=>RitualParts[i]));
                x.Add(skip?"skip":"tune","畸症 · 我方生命 −40%",skip?"不再安排调谐支出。":f==6?"只用手里还在的材料核对调谐仪式。":"调谐是可选准备，别掏空保命钱。",
                    "敌人生命 +20%。"+(skip?"先核承伤和治疗。":ready+"。"+(plan!.MustCheck?"源私钥还在才算。":plan.Use>=0?"源私钥只补一项。":"")),
                    skip?"按当前战况留治疗轮换。":f==6?"先核当前步骤。保部署栏看文明，减伤看光明，保首次危朽看神明。":
                    "泪之聚落会拿走全部锭。与定位或救急冲突时，宁可少一次削弱。",Risk.Caution,16);
            }
            if(f<=5)NextWatch(x,"下层复核",Routable(r,null,true),Routable(r,null),null,null,CoreSeats);
        }
        if(x.Live(4)&&f==6){
            x.Add(contract?"pact":"check-exit","已在六层",contract?"准备熄日，先补能轮换的第二人。":"先确认已进哪片区域，不回头补救援。",
                contract?"干员再部署时间 +50%。本层移动核对手里的加工品。":"层号相同不能证明进入熄日线。",
                contract?"换场后有费用、有空位，也要看谁已转好。留一名远程清杂接手，缺人就别选额外加难。":
                    "若已到熄日，先查再部署。空位和费用够，倒计时未完也不能接班。若有信标，核对实际去向。",contract?Risk.Caution:Risk.Check,9);
        }
        if(x.Live(4)&&f<=5){
            bool met=x.Got("谒日之祈");
            if(!contract&&!met){
                bool late=f>2||x.Step(4)>0;
                x.Add(late?"rescue-check":"rescue","先核救援",late?"核对谒日之祈，别把点过的出口当作救援完成。":
                    "一、二层从险路尽头救人，留 10 锭。",
                    "险路小径不提供该选择。救人会影响树源路线。",
                    late?"若已错过，保留其它可达目标。":"钱不足先保当前战，不能拿未卖零件的估价抵账。",late?Risk.Check:Risk.Window,8);
            }else if(!contract){
                x.Add("cross","尚未取得祭日之契",f>=3?"到熄日余径要靠加工品，不能徒步跨区。":"先备可跨区的加工品。",
                    "谒日之祈只证明救过人。大红按钮进灰坑。护到 240 技力，探险者自动开技。战后再核对契。",
                    x.Got("破碎噩兆")?"已有破碎噩兆，按救援已用再看站位。":"首次倒下可找手术祭坛，救援会失去一半生命上限。",Risk.Window,9);
            }else x.Add("pact","六层 · 熄日","每件加工品移动后即损毁，别排往返复用。",
                "干员再部署时间 +50%，先补第二人。","缺乏常驻接线就避开非必要的生命蓝图加难。",Risk.Caution,12);
        }
        var trip=x.Trip=new(h.Steps,h.Out,h.Back,h.Coins,x.Hold,h.Price);
        if(h.Out!=null||h.Back!=null||h.Price!=null){
            string bill=trip.Left is not int left?"未核单价与随身锭。":
                left<0?"买入还差 "+(-left)+" 锭。":$"买后余 {left} 锭，须留 {x.Hold} 锭。";
            string distance=trip.Spare is not int ap?"按图分别核对去程和回程。":ap<0?
                "到出口还差 "+(-ap)+" 点行动，耗尽后可能触发追猎。":
                ap==0?"抵达出口正好用完。别再绕路。":"按已填路径回到出口还余 "+ap+" 点行动。";
            bool avoid=trip.Escape==false||trip.Enough==false;
            x.Add(avoid?"avoid":"detour","补给往返",avoid?"先停下，别照当前方案绕店。":
                trip.Escape==true&&trip.Enough==true?"往返和标价都够，仍要看货。":"先核对花费，暂不押注下家。",
                distance+bill,trip.Escape==false?"先看直达出口或可靠代步。非救命货先跳过，追猎会改变下一战。":
                "只算随身锭。零件估价、投资余额和未知掉落不能直接付账。",avoid?Risk.Stop:Risk.Check,avoid?2:13);
        }
    }
}
