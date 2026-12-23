namespace Tide;

// Chinese skill_table 9aeb1e8b. The semantic marker <$ba.charged> denotes
// a single enhanced cast. A two-use cap, a wind-up, and the word 蓄力 in a
// cast animation alone do not. Checked by work/sui11/power11.py.
internal static class SkillReserve
{
    internal static bool Boost(string id)=>id is
        "skchr_lumen_2" or "skchr_billro_1" or "skchr_billro_2" or "skchr_billro_3" or
        "skchr_warmy_2" or "skchr_chen2_2" or "skchr_gnosis_2" or "skchr_vvana_1" or
        "skchr_takila_2" or "skchr_judge_1";

    internal static string Effect(string id)=>id switch{
        "skchr_lumen_2"=>"蓄满后可额外解除目标的异常状态。",
        "skchr_billro_1"=>"蓄满后，技能期间保留特性的防御与法抗加成。",
        "skchr_billro_2"=>"蓄满后提高攻击力，停顿改为束缚。先查目标免疫。",
        "skchr_billro_3"=>"蓄满后连续攻击能叠加自身对目标的增伤。",
        "skchr_warmy_2"=>"蓄满后可同时攻击 3 名敌人，持续 30 秒。",
        "skchr_chen2_2"=>"普通 8 发，蓄满 20 发。弹药数不能换算为固定秒数。",
        "skchr_gnosis_2"=>"蓄满后额外施加一层寒冷。",
        "skchr_vvana_1"=>"蓄满后攻击距离增加两格，改为三连击。",
        "skchr_takila_2"=>"蓄满后可同时攻击 3 名敌人，持续 30 秒。可提前关闭。",
        "skchr_judge_1"=>"蓄满后附带晕眩，先核对免疫。",
        _=>""
    };
    internal static string Exception(string id)=>id switch{
        "skchr_orchd2_1" or "skchr_oblvns_1"=>"充到上限会自动释放一次，注意留技时机。",
        "skchr_orchd2_2"=>"部署后立即释放一次。先看落地目标，再按实际余额计算。",
        "skchr_orchd2_3"=>"开技后蓄力 3 秒才出手。技力按次数存，另核弹道时间。",
        "skchr_chyue_1"=>"满层开技会一次用掉所有充能，按层数造成伤害。",
        "skchr_oxi_2"=>"需受到攻击才触发。先核接敌与索敌。",
        _=>""
    };

    internal static string Note(IceReach.Skill s){
        if(Boost(s.id))
            return (s.type=="AUTO"?"自动触发，不能手动留技。":"")+Effect(s.id)+"开启时消耗全部技力。";
        return Exception(s.id);
    }
    internal static string Progress(IceReach.Skill s,int level,double sp){
        int count=s.Stocks(level),need=s.At(level).need;
        if(count<=1||need<=0||!double.IsFinite(sp)||sp<0||sp>need*count)return "";
        if(Boost(s.id))
            return sp>=need*2?"已蓄满":$"蓄满还差 {need*2-sp:0.###} 技力";
        int stored=(int)Math.Floor(sp/need);
        string text=$"折合 {stored}/{count} 次";
        if(stored<count&&stored>0)text+=$"，再存一次差 {(stored+1)*need-sp:0.###} 技力";
        return text;
    }
    internal static string Battle(IceReach.Skill s,int level,double? sp){
        int count=s.Stocks(level);var d=s.At(level);
        string special=Note(s);
        if(count<=1)return special;
        if(sp is double value&&(!double.IsFinite(value)||value<0||value>count*d.need))
            return "先核对当前技力与所选档位。"+special;
        if(sp is not double actual)return special;
        var status=Progress(s,level,actual);
        if(status.Length==0)return special;
        if(Boost(s.id))status=(actual>=2*d.need?"":actual>=d.need?"已够普通档。":$"普通还差 {d.need-actual:0.###} 技力。")+status;
        return status+"。"+special;
    }
    internal static double? Span(IceReach.Skill s,int level,double? sp){
        if(s.ammo)return null;
        var d=s.At(level);
        if(s.id is "skchr_takila_2" or "skchr_warmy_2"&&s.Stocks(level)==2&&d.need>0&&sp==d.need*2)return 30;
        return d.duration;
    }
}
