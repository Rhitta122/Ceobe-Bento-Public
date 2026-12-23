using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // Plans are conditional on the selected record. Regular/alternate bosses,
    // an interlude and the final fight can share a display name or enemy ID.
    static void SuiGate(Stage s,List<Need> needs,List<string> cue)
    {
        void Need(Role role,int weight,int count=1)=>needs.Add(new(role,weight,count));
        void Say(string t)=>cue.Add(t);
        switch(s.id)
        {
            case "ro5_b_1":case "ro5_b_1_b":
                Need(Role.Air,41);Need(Role.Area,28);Need(Role.Heal,29);
                Say(s.id=="ro5_b_1"?
                    "夕娥会吸符回血并重新悬浮。先让高台能同时打到她和符，悬浮时有双闪，留一轮落地集火。":
                    "双月共主吸符后会加攻速，悬浮时攻击范围更大。先处理几处化境上的符，治疗要能照顾两名受击者。");
                Say("清掉她身边的符再接近，别把落地当成永久停飞。");
                break;
            case "ro5_b_2":case "ro5_b_2_b":
                Need(Role.Guard,33);Need(Role.Reach,30);Need(Role.Burst,32);
                string[] group=s.id=="ro5_b_2"?new[]{"炭长矛","枣大刀","玉双剑"}:new[]{"桓君","文衡君","昭烈君"};
                Say(group[0]+"被挡时双方都更容易受伤，给主挡配治疗，趁机集中输出。"+group[1]+"受阻会加速穿线，提前把火力往后铺。");
                Say(group[2]+"会救低血目标，另外两人在时还有减伤。集中处理一人，再转火，别把一轮爆发摊开。");
                break;
            case "ro5_b_3":case "ro5_b_3_b":
                Need(Role.Relief,26);Need(Role.Area,29);Need(Role.Reach,24);
                Say(s.id=="ro5_b_3"?"师祖会在化境垂钓。":"太公同时盯多块化境，普攻也会打两人。");
                Say("给可能被拉走的主挡留替补。被钓起的敌人可能改道，火力要能清首领身边的符。拖到首领自行离场会扣 5 点目标生命。");
                break;
            case "ro5_b_4":case "ro5_b_4_b":
                Need(Role.Guard,29);Need(Role.Heal,30);Need(Role.Area,30);Need(Role.Burst,33);
                Say("易会优先打晦明属性相反的两人。把能吃伤害的人放进治疗范围，每次变色后重新看谁在挨打。");
                Say("两侧各留清梁火力。二阶段换色还会开屏障，先看剩余屏障再交主爆发。");
                if(s.id.EndsWith("_b",StringComparison.Ordinal)){Need(Role.Reveal,24);Say("天数将易还要留意山海众秘使。核对反隐覆盖和破隐后第一击。");}
                break;
            case "ro5_b_5":case "ro5_b_5_b":
                Need(Role.Relief,39);Need(Role.Income,32);Need(Role.Heal,36);Need(Role.Guard,28);Need(Role.Burst,36);
                Say("岁会盯人堆。不寐能把目标和周围八格一起撤走，别把主输出和唯一治疗摆在同一片。等它现身再交爆发。");
                Say("落爪后要扛三次全场物伤。压到下一次全场撤退前，先存够回费和重新部署的费用，留人补线。");
                if(s.id=="ro5_b_5_b")Say("往昔难忆有山海众秘使，预留能反隐或接住破隐第一击的干员。");
                break;
            case "ro5_b_6":
                Need(Role.Area,38);Need(Role.Reach,34);Need(Role.Heal,33);
                Say("每次下人都会给望创造落瑕机会。先清身边和棋盘边缘的瑕，别让自己的格子上下左右全被封住。");
                Say("望附近的瑕会减伤。转阶段留一轮群攻清新瑕，及时处理被围的空地，防止持续出敌。");
                break;
            case "ro5_b_7":
                Need(Role.Guard,38);Need(Role.Heal,39);Need(Role.Block,29);Need(Role.Area,35);
                Say("后兽一开始不可打，先让矩兽停下再集火。半血后矩兽占挡更多，别反复换人接触它，退场前先抬血。");
                Say("后兽转阶段时清掉奔向它的杂兵。小怪碰到它会扣目标生命，触发全场法伤并强化它。留群攻截断汇合路线。");
                break;
            case "ro5_b_8":case "ro5_b_9_a":case "ro5_b_9_b":case "ro5_b_9_c":case "ro5_b_9_d":
            case "ro5_b_9_e":case "ro5_b_10":case "ro5_b_10_b":
                Need(Role.Guard,30);Need(Role.Burst,35);Need(Role.Heal,32);
                Say("朔壳更容易闪掉非阻挡者的物理和法术伤害。核对谁在挡，出现身形先清身形，确认本体能被选中再开技。");
                Say("待部署区积压的宿傲会抬高朔壳攻击，敛傲也会变多。给处理这些牌留费用和空位。");
                if(s.id is "ro5_b_9_b" or "ro5_b_9_e" or "ro5_b_10_b"){
                    Need(Role.Area,32);Need(Role.Income,25);
                    Say("此分支还要应对妄躯。场上身形会让它减伤，压血后还会再出。分轮清掉，留意待部署区的宿怒。");
                }
                if(s.id is "ro5_b_9_a" or "ro5_b_9_b" or "ro5_b_9_c" or "ro5_b_9_d")
                    Say("身形会反弹所受伤害的 10% 真伤。先铺治疗，别让主输出连打到倒下。");
                switch(s.id){
                    case "ro5_b_9_a":Say("止变 A 的配置还有易。变色时重新检查承伤位置。");break;
                    case "ro5_b_9_b":Need(Role.Relief,28);Say("止变 B 的配置还有岁。核心别扎堆，留一组能重新铺场的干员。");break;
                    case "ro5_b_9_c":Need(Role.Area,31);Say("止变 C 的配置还有望。留一轮清瑕，防止失气。");break;
                    case "ro5_b_9_d":Need(Role.Reveal,25);Say("止变 D 有大量山海众秘使。让反隐覆盖接敌线，注意破隐后的第一击。");break;
                    case "ro5_b_9_e":
                        Need(Role.Relief,30);Need(Role.Reveal,25);
                        Say("役群兽的身形反弹 20% 真伤，先铺治疗再压血。朔壳倒下后有九名山海众秘使，反隐和承伤要留到那时。");
                        Say("易、岁和望依实际阶段换位。变色看承伤，落爪前分散，围地时先清瑕。");
                        break;
                }
                break;
        }
    }
}
