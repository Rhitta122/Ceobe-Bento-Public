using Bento.Strategy;

namespace Tide;
internal static partial class LunchCoach
{
    static void IceGate(Stage s,List<Need> needs,List<string> cue)
    {
        void Need(Role role,int weight,int count=1)=>needs.Add(new(role,weight,count));
        void Say(string t)=>cue.Add(t);
        switch(s.id)
        {
            case "ro3_b_1":case "ro3_b_1_b":
                Need(Role.Reach,35);Need(Role.Relief,24);Need(Role.Heal,30);
                Say(s.id=="ro3_b_1"?"利刃沿途在脚下和周围八格铺国度，尽量把核心放在路径外。":
                    "呼吸的游荡者会把国度铺到周围两圈。先确认缺口位置，别按普通利刃的一圈去摆人。");
                Say("国度里攻速下降，挨首领的伤害也更高。等它走进远端交叉火力再集中打，留人替换失去覆盖的位置。");
                break;
            case "ro3_b_2":case "ro3_b_2_b":
                Need(Role.Heal,32);Need(Role.Relief,27);Need(Role.Area,27);
                Say(s.id=="ro3_b_2"?"陷落雪祀的寒冷会在三个目标间跳跃，别给主力和治疗搭桥。":
                    "空洞雪祀的寒冷能远距离跳四人，治疗与主力之间别再塞一名跳板。");
                Say("雪祀还会加快其他敌人的移速与攻速。少量快怪先接住，群攻留给跟上的加速波。");
                break;
            case "ro3_b_3":case "ro3_b_3_b":
                Need(Role.Burst,36);Need(Role.Relief,25);
                Say("藤蔓吃到环境伤害后有短暂脆弱。看它实际受击再集中开技，别用固定时间代替触发确认。");
                Say("连续接招会被晕，给接线位留第二人。");
                break;
            case "ro3_b_4":case "ro3_b_4_b":
                Need(Role.Heal,37);Need(Role.Guard,28);Need(Role.Burst,33);
                Say("冰凌按列落，治疗和主输出错列放。半血前先稳住两列，之后冰凌能再选一列。");
                Say(s.id=="ro3_b_4_b"?"深寒造像用本关独立配置，半血后物法减伤七成。不要沿用巍峨银凇的自然涌动时间。":
                    "巍峨银凇半血后物法减伤六成。自然涌动会晕人并持续造成法伤，留第二处治疗。");
                break;
            case "ro3_b_5":case "ro3_b_5_b":
                Need(Role.Heal,31);Need(Role.Burst,35);Need(Role.Reach,30);
                Say("木裂首次跨过 70%、40%、10% 血线时会冲刺。连过多线会延长，期间不可挡、减伤且不吃束缚和停顿。等减伤消失再交下一轮。");
                Say("酒神二技能让猫诱导木裂回穿火力区。先核通路、杂兵和再部署，诱导不能代替截冲。");
                if(s.id=="ro3_b_5"){
                    Say("萨米之熵要兼顾寒霜和冰爆源石虫。让治疗避开主挡的受冻范围，等木裂经过后再补接线位。");
                }else{
                    Need(Role.Air,35);Need(Role.Arts,29);
                    Say("虚无之偶有帝国炮火中枢先兆者，给空中威胁留长射程火力。地面重装多，留法伤清线。");
                }
                break;
            case "ro3_b_6_b":
                Need(Role.Air,41,2);Need(Role.Burst,29);Need(Role.Reveal,24);
                Say("哨兵先辨御4或护障·P，第二波另看左右分流。漏看开局也可以单独核第二波，别让一个对空位独守两路。");
                Say("克雷松按闪现落点和设施状态选爆发窗口。苗圃会拖慢攻速，持续掉血。路线上的等待秒数不等于剩余可输出时间。");
                break;
            case "ro3_b_7":case "ro3_b_7_b":
                Need(Role.Burst,35);Need(Role.Heal,35);Need(Role.Reach,31);
                Say("双首领先分开压血。大地之鞭会在历法之王周围打物伤，另一边落法伤，两处都能晕人。历法之王还能穿过阻挡。");
                Say("一人离场，另一人会加速、变硬并转向我方施放技能。留好第二轮输出和治疗，尽量缩短两次收尾的间隔。");
                break;
        }
    }
}
