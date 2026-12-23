// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using Risk=Tide.LunchCoach.ForkRisk;
namespace Tide;

internal static partial class LunchCoach
{
    static void IceFork(Junction x)
    {
        var h=x.H;var r=x.Run;int f=x.Floor;
        bool fluid=x.Got("维度流质"),gift=x.Got("无垠赠礼"),helm=x.Got("树痕之盔"),
            invite=x.Got("视界邀约"),love=x.Got("安玛的爱");
        if(x.Live(2)&&x.Step(2)<5){
            int step=x.Step(2);
            if(SceneNow(x,2))x.Add("wood-stage","核对五层首领","若已到"+r.Stage!.name+"，跳过找盔的提示。",
                "冲刺后再接敌，减伤过后再交爆发。","酒神二技能要看首开。仅查关时仍要核实戴盔进度。",Risk.Check,8);
            else if(f is 6 or 7)x.Add("past","已到后续层","核对实际五层首领，别再回找头盔。","不通过层数判断是否打过木裂。","按本层可用阵容准备。",Risk.Check,30);
            else if(step>=4)x.Add("wood","已记戴盔","按实际战斗选择木裂或虚无之偶。","没有确认变体不认定具体机制。",
                "关键牌没来就看这张券能补谁。手里有酒神二技能也要核落点和首开。",Risk.Window,10);
            else if(helm)x.Add("wear","戴盔未核",f==5?"在走过萨米的臂膀选戴盔。已见萨米之熵或虚无之偶就直接备战。":"持有头盔还要在走过萨米的臂膀戴上。",
                "选前进会错过二线。",f==5?"节点被底路命运覆盖就别押注补回。若已到首领，先核承伤轮换和当场可用人手。":
                "若底路命运已经覆盖这一格，不押注能补回木裂。",Risk.Caution,9);
            else if(step>=2)x.Add("camp","宣告之后","查右侧的木裂前兆，搜寻营地再核树痕之盔。",
                "宣告或步骤记录不等于背包里还有头盔。","先查变道价格。到不了就看其余可达线。",Risk.Check,10);
            else x.Add("tablet","失与得 · 空无与伤痕",step==0?"先留坍缩 +4 的余量。":"在五层倒数第三格前完成组合宣告。",
                "只预选密文板不算改图。右侧需有能改写且可达的节点。","错过窗口就保本战，不为已关的分支绕路。",Risk.Window,14);
        }
        if(x.Live(3)&&x.Step(3)<3){
            int floor=SamiRoute.NetworkFloor(r);
            bool early=f<=5;
            bool missed=early&&floor is >=2 and <=4&&f>floor+1;
            if(early&&fluid)x.Add("bypass","五层已有流质","先查是否还能去远见之构。",
                "带着流质过五层会转去永恒之尘。","若流质属实，改按四线准备，不把园丁或哨兵算作必打。",Risk.Stop,0);
            else if(!gift&&f==5&&x.Step(3)==0&&floor<2)x.Add("no-net","五层 · 未核到路网","已过常规路网获取层，先核背包和取得层。",
                "若四层已拿，先看五层底路能否捧花。","确实没拿就不要为三线绕底路，优先保住可达结局。",Risk.Check,2);
            else if(!gift&&early&&x.Step(3)==0&&floor<2)x.Add("network","路网","先行一步取路网，记下所在层。",
                "会有额外敌人，备清杂。","四层取路网有覆盖戴盔事件的风险，先看二线优先级。",Risk.Window,12);
            else if(!gift&&x.Step(3)<2&&early){
                bool seen=floor is >=2 and <=4;
                x.Add(missed?"miss":"bottom","悲观者囚笼",missed?"已过下一层，先核实是否漏记赠礼。":
                    !seen?"先补路网取得层。":f<=floor?"等第 "+(floor+1)+" 层看底路。":"现在找最下路，紧急和命运都没有纵线。",
                    "先看红标与纵移成本，捧花坍缩 +3，再核无垠赠礼。"+(floor==4&&x.Is(2)?"五层底路可能覆盖戴盔事件。":""),
                    "确实错过就不能补花。优先保留仍可达的线。",missed||!seen?Risk.Check:Risk.Window,7);
            }else if(early)x.Add("flower","持有赠礼","要先打三线，过五层时不能拿流质。","底路已确认，另核是否戴盔。","转去远见之构后再看四线入口。",Risk.Window,14);
        }
        if(!x.Live(4)||x.Step(4)>=4)return;
        if(x.Paid){
            x.Add("paid","已过重构","按现有余额准备首领战。",
                "三步不再预留。核对已拿的负面、携带人数和生命上限。",
                "别把护盾当上限。若还在重构，切回未完成并核对余下选项。",Risk.Window,1);
            return;
        }
        if(x.AskRepairs){
            if(x.PaidStep>0)x.Add("when","已见重构代价","已过的步骤不能再交一次。","核对剩下的步骤与现有余额。","只算未完成的部分，若已结束就直接备战。",Risk.Check,1);
            else x.Add("when","重构进度待核","先核对三步是否已经结束。",
                "选中时光之沙或迈入永恒，只能说明正在看这场战斗。",
                "已过就按当前状态备战。还要交付，先核实背包和剩下几步。",Risk.Check,1);
            return;
        }
        int progress=x.Step(4);
        if(!fluid){
            bool wait=x.Live(3)&&(f<=5||f==8)&&x.Step(3)<3&&!x.Lines.Any(p=>p.Key is "no-net" or "miss");
            if(f==7)x.Add("recheck","永恒之尘 · 对照持有","已到七层，不再回找变化。","核实当前层与维度流质，不因层号自动补记。","以实际出现的重构步骤和资源为准。",Risk.Check,1);
            else if(progress>=3)x.Add("bag","流质待核","先对照实际持有状态。","步骤标记不能代替当前背包。","不要提前安排重构付款。",Risk.Check,8);
            else if(progress==2)x.Add("sand","黄沙幻境后",wait?"三线优先就先别取流质。":"打完再核实是否选择了维度流质。",
                "出示邀约还不能证明拿到了流质。","若留三而错过领取，不能保证还有下一次机会。",Risk.Caution,5);
            else x.Add(wait?"wait":"invite","变化 · 出示时机",wait?"三接四先缓出示，等远见之构。":
                f==8?"深埋迷境外再看不期而遇。":invite?"找变化，先备黄沙幻境。":"先核对视界邀约，未入包不算可出示。",
                "邀约可提前买。五层前持有流质就会改变去向。",
                "后面不保证能遇到变化。若更看重四线，先比较放弃三线的代价。",Risk.Caution,6);
        }else x.Add("fluid","永恒之尘","进重构前重读三项余额。",
            "远见之构中取得流质时，仍要先打完该层。","商店先比较实价与替代物。不要为了凑 50 锭放弃救命补位。",Risk.Window,12);
        var stock=x.Repairs=new(h.Steps-h.Out,h.Coins,h.Hope,x.Hold,x.HoldHope,love&&(h.First==1||h.KeepLove),helm,gift,h.First,h.Priority);
        x.Plans=Reconstruction.Ranked(stock,h.Bounds);
        if(x.Plans.Length==0)x.Add("bad-budget","重构暂不能算","先核对抗干扰和途中支出。","余额不足以完成所填移动，或数值超出范围。",
            "不预借下一层补给。",Risk.Check,3);
        else{
            var best=x.Plans[0];
            string loss=best.Losses==0?"三步内没有新增代价藏品。":"现有读数下仍有 "+best.Losses+" 处代价。";
            x.Add("repair","重构 · 余下步骤",best.Losses>0&&stock.Missing?"补齐余额后再定取舍。":loss,
                "先少拿负面，再按偏好保一项。"+(love?"安玛的爱只能用一次。":"")+"竖移与树篱入场另算。",
                "只作预算。若要先救场，按新余额重算，核对实际携带上限和目标生命上限。",best.Losses>0?Risk.Caution:Risk.Plain,f==7?5:23);
        }
    }
}
