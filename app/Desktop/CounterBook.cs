// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // In order of attention, not a minimum deployment count or a fixed meta team.
    internal sealed record Matchup(string Task,string Tactic,params Role[] Posts);
    internal static Matchup? CounterBook(string key,int difficulty)=>key switch
    {
        "ro6_b_4" or "ro6_b_4_b"=>new("分摊与清犬","让承伤位留在痛吼范围，分摊前别撤空。群攻留给跟进的猎犬。",Role.Guard,Role.Heal,Role.Area),
        "ro6_b_5" when difficulty>=14=>new("截住洛伦茨","封格前留可用格和另一人。源阶方启动后错开两轮治疗，爆发尽量避开左右侧减伤。",Role.Heal,Role.Heal,Role.Relief,Role.Burst),
        "ro6_b_5_b" when difficulty>=14=>new("分路与空值体","先辨真身，只有上路确认为空值体才可放行。留人对空，全场掉血时错开两轮治疗。",Role.Air,Role.Heal,Role.Heal,Role.Relief),
        "ro6_b_5"=>new("截住洛伦茨","封格后先看落点，空位多也未必能下人。先铺治疗再击倒她，等源阶方可选中再打。",Role.Relief,Role.Heal,Role.Burst),
        "ro6_b_5_b"=>new("分路与空值体","三路先辨真身，给飞行威胁留人。截住洛伦茨后再看源阶方的输出窗口。",Role.Air,Role.Relief,Role.Heal),
        "ro6_b_6"=>new("保人过转阶段","灾厄之口前分散，别撤走锁定目标。先铺好两处治疗，留一路对空打第三形态。",Role.Air,Role.Heal,Role.Heal,Role.Guard),
        "ro6_b_7"=>new("分开处理两条信仰","留长射程覆盖后半段，分批清召唤。法术与物理分开看对应信仰条，不能靠挡住本体。",Role.Reach,Role.Area,Role.Heal),
        "ro5_b_4"=>new("两侧清梁","晦明变色后重看易在打谁。承伤与治疗分工，清完梁再看屏障。",Role.Guard,Role.Area,Role.Heal),
        "ro5_b_4_b"=>new("破隐后接第一击","先让反隐覆盖山海众秘使，再由承伤位接敌。别让清梁的人独自扛伤。",Role.Reveal,Role.Guard,Role.Area,Role.Heal),
        "ro5_b_5" or "ro5_b_5_b"=>new("撤退后重新铺场","回费与补位分开留。岁落爪前分散，把接替者留在密集区外。",Role.Income,Role.Relief,Role.Heal),
        "ro5_b_6"=>new("伺烛客清瑕","只看能进场的伺烛客。留一组清瑕防失气，再用远程覆盖另一侧。",Role.Area,Role.Reach,Role.Heal),
        "ro5_b_7"=>new("先核入卷名单","先用卷内人手接住矩兽，另留群攻截断奔向后兽的杂兵。半血前复核阻挡数。",Role.Guard,Role.Heal,Role.Area),
        "ro5_b_8"=>new("录忆过渡","先保住这一战的承伤和治疗，下一段以实见分支为准。",Role.Guard,Role.Heal,Role.Burst),
        "ro5_b_9_a"=>new("止变 · 易","变色后重新核对承伤目标，留一轮集中伤害。",Role.Guard,Role.Heal,Role.Burst),
        "ro5_b_9_b"=>new("止变 · 岁","给被撤退的主力留机动接替，先把治疗放在另一侧。",Role.Relief,Role.Guard,Role.Heal),
        "ro5_b_9_c"=>new("止变 · 望","留独立清瑕位，别让负责接线的人同时去救另一侧。",Role.Area,Role.Guard,Role.Heal),
        "ro5_b_9_d"=>new("止变 · 秘使","先核实反隐范围和第一击由谁接，再开主输出。",Role.Reveal,Role.Guard,Role.Burst,Role.Heal),
        "ro5_b_9_e"=>new("止变 · 多段换位","身形反伤先铺治疗。朔壳倒下会出九名秘使，留反隐接第一击。",Role.Relief,Role.Area,Role.Guard,Role.Heal),
        "ro5_b_10" or "ro5_b_10_b"=>new("贴身处理朔壳","先清身形。朔壳能闪避非阻挡者的物法伤害，先接住再输出，另留费用处理宿傲。",Role.Guard,Role.Area,Role.Heal,Role.Income),
        "ro4_b_4" or "ro4_b_4_b" or "ro4_b_4_c" or "ro4_b_4_d"=>new("留人开黑棺","弗莱蒙特蓄能时留技，转阶段会打乱站位和朝向。保留一手开黑棺和接线，混乱入场再留一轮爆发。",Role.Relief,Role.Burst,Role.Heal),
        "ro4_b_5_b" or "ro4_b_5_d"=>new("换阶段再拉开","换阶段后两人会靠近，给特蕾西娅右边留接替。重新分开，避开成列剑气。",Role.Guard,Role.Heal,Role.Area),
        "ro4_b_5" or "ro4_b_5_c"=>new("分开接双王","尽量拉开特雷西斯和特蕾西娅。剑气方向别排成一列，留清杂接后续。",Role.Guard,Role.Heal,Role.Area),
        "ro4_b_6"=>new("近身接圣卫","远处打本体会吃减伤。承伤点要有独立治疗，扫射前先抬血，另一手清杂。",Role.Guard,Role.Heal,Role.Area),
        "ro4_b_7"=>new("清尼卢火与换场","先清火，莲座转场先送能回费、接线和治疗的人。新场只算真正送达的干员。",Role.Income,Role.Area,Role.Heal,Role.Block),
        "ro4_b_8"=>new("三场地连续补位","留低费开局和机动接替。先处理道标释放的单位，转场前别把希望全押在终段。",Role.Income,Role.Relief,Role.Heal,Role.Area),
        "ro3_b_4" or "ro3_b_4_b"=>new("错列续航","冰凌加列后别让主输出与治疗一起失去作用。两处续航分开放，半血前留技能。",Role.Heal,Role.Heal,Role.Guard),
        "ro3_b_5"=>new("接冲刺后的输出窗","远程先盖住木裂后半程。跨血线冲刺时不可挡，等减伤结束再开下一轮。",Role.Reach,Role.Burst,Role.Heal),
        "ro3_b_5_b"=>new("先处理炮火中枢","对空留给空中威胁，法伤清地面重甲。等木裂冲刺结束再集火。",Role.Air,Role.Arts,Role.Heal,Role.Burst),
        "ro3_b_6_b"=>new("两路对空","先看御4或护障·P，第二波再核左右。部署位紧也要给影刃留阻挡或反隐。设施解无敌 2.5 秒，蓄满后延至 5 秒并清范围内苗圃。对齐落点和爆发。",Role.Air,Role.Air,Role.Heal,Role.Burst),
        "ro3_b_6"=>new("分开守线","先稳一侧的接线和治疗，再分出一人处理另一侧。等克雷松进射程，普通解除无敌 5 秒，蓄满后 10 秒并清范围内苗圃。",Role.Block,Role.Heal,Role.Burst),
        "ro3_b_7" or "ro3_b_7_b"=>new("双线收尾","分开压血，尽量同时收尾。一方倒下或退场，另一方加速、双防提高，蓄力改点我方。错开主力，给第二边留治疗和爆发。",Role.Burst,Role.Heal,Role.Reach),
        _=>null
    };
}
