using Bento.Strategy;

namespace Tide;
internal static partial class LunchCoach
{
    static void StoryGate(Run r,Stage s,List<Need> needs,List<string> cue,bool crossing)
    {
        void Need(Role role,int weight,int count=1)=>needs.Add(new(role,weight,count));
        void Say(string t)=>cue.Add(t);
        bool alert=r.Map?.MindMap?.Meter is {Complete:true,Status:"混乱" or "阻滞"};
        string confusion=alert?"当前负荷偏高。若混乱入场，":"若混乱入场，";
        switch(s.id)
        {
            case "ro4_b_1":case "ro4_b_1_b":case "ro4_b_1_c":
                Need(Role.Element,29);Need(Role.Burst,30);Need(Role.Heal,32);
                Say(s.id=="ro4_b_1"?"菈玛莲攻击附带凋亡，留意主挡的损伤条。":"术师会同时打两人，治疗要能覆盖两处，注意凋亡累积。");
                Say("击倒后先看原地的饮泣之刺，留人收掉它拿构想。等实际入账再算下一次纵移。");
                break;
            case "ro4_b_2":case "ro4_b_2_b":case "ro4_b_2_c":
                Need(Role.Guard,39);Need(Role.Heal,34);
                Say("接蓄力重击前先抬血、开防御。目标被击倒或撤退时，首领会重新攒满技力，别让下一位裸接。");
                if(s.id!="ro4_b_2"){Need(Role.Element,26);Say("遗忘创伤的战士攻击还带凋亡，主挡身后留元素治疗。");}
                break;
            case "ro4_b_3":case "ro4_b_3_b":case "ro4_b_3_c":
                Need(Role.Relief,29);Need(Role.Heal,33);Need(Role.Guard,26);
                Say((s.id=="ro4_b_3"?"凯尔希与 Mon2tr":"贤人与迭代的怪物")+"会在前者半血附近换位。两端都要有接敌准备，别让同一片晕眩同时断掉输出和治疗。");
                Say("怪物倒下还有一次范围伤害和晕眩。先把后续杂兵截住，再压血收尾。");
                break;
            case "ro4_b_4":case "ro4_b_4_b":case "ro4_b_4_c":case "ro4_b_4_d":
                Need(Role.Relief,29);Need(Role.Element,27);Need(Role.Burst,35);
                Say("弗莱蒙特攒能量会减伤。让能扛的人先吃这一轮，再开爆发。干员撤退或倒下可能被封在黑棺里，先留火力开棺。");
                Say("二形态会打乱原有站位和朝向，留人接出口。"+confusion+"二形态首次击倒还会重生，剩余封印黑棺越多回得越多。");
                break;
            case "ro4_b_5":case "ro4_b_5_b":case "ro4_b_5_c":case "ro4_b_5_d":
                Need(Role.Heal,33);Need(Role.Guard,31);Need(Role.Area,29);
                Say("特雷西斯靠近特蕾西娅时更难打。尽量分开两人，剑气方向别排一整列。拦卫护的人要能承受法伤。");
                Say(confusion+"击倒尊主还会出精英。别看计数就撤，给左路和出口留一轮群攻。");
                break;
            case "ro4_b_6":
                Need(Role.Guard,32);Need(Role.Heal,36);Need(Role.Area,30);
                Say("博卓卡斯替会减免远处来源的物理和法术伤害。让主力靠近后再打，先确认治疗盖得住，主动撤退再下会更慢。");
                Say("二阶段有高台扫射和溅射，转阶段前先抬血。"+confusion+"第三形态还要接精英增援。");
                break;
            case "ro4_b_7":
                Need(Role.Heal,37);Need(Role.Burst,32);Need(Role.Area,26);
                if(crossing){
                    Need(Role.Income,35);Need(Role.Block,34);
                    Say("无忧觉只看托生莲座送达的人。转场会清空剩余再部署时间，费用看新牌面。先稳下路，留一轮爆发。");
                }else{
                    Say("奎隆入定时先清尼卢火。火越多本体越硬，周围还会吃法伤。转入自在后分段压血，莲座出现时暂停交主爆发。");
                    Say("每座最多带三人。分批送先锋、接线、治疗和主输出，先留人守旧图。进保护目标才算送达，用右侧名单核对。");
                }
                break;
            case "ro4_b_8":
                Need(Role.Income,35);Need(Role.Area,28);Need(Role.Heal,32);Need(Role.Relief,31);
                Say("仅剩的创意碰到昔日道标会放出里面的单位。看弹回方向安排接敌，尽量在封场前处理道标和残敌，免得扣耐久。");
                Say(confusion+"封场来得更早。换场留低费接线，终段避开炉芯终曲附近的群体真伤。");
                break;
            case "ro4_t_7":
                Need(Role.Heal,34);Need(Role.Relief,31);Need(Role.Guard,30);
                Say("霜星转阶段注意中间的冰晶和无敌期，等恢复可选中再打。别让治疗与主力同时被冻结。");
                Say("爱国者重生时拉开。毁灭姿态会盯远处高台，给最远位留能接伤害的替补。");
                break;
            case "ro4_ev_1":case "ro4_ev_2":
                Need(Role.Area,31);Need(Role.Reach,27);Need(Role.Burst,33);
                Say("压古德因纳夫先生的血前，留一轮清迷珍巧械。低血量时他会加速、减伤，尽量在靠近出口前集中处理。");
                Say("他进目标还会带走源石锭。沿途商店和招募预算等结算后重新核对。");
                if(WishHeld(r))Say("美愿在手，结算后去路线页试算得偿所愿。先查分支之手和磁盘，再看随身锭是否够 80 或 150。");
                break;
        }
        if(s.kind=="莲座"){
            Need(Role.Air,34);
            Say("这场有额外莲座。避开主力的部署格，留对空处理，避免它带着干员进门导致本战无法再部署。");
        }
    }
}
