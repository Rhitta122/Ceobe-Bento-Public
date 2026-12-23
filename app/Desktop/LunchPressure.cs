using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // Base block is per promotion. Text changes for summons, allies and modules
    // must not be applied to the card itself. A timed gain is never permanent.
    static void FrontLine(Person p,int rank,MoveInfo? move,ref Role stable,ref Role possible)
    {
        string key=move?.key??"";
        bool idle=p.branch=="librator";
        bool disabled=move?.flags.Contains("CannotBlock")==true;
        int basic=p.ground&&!disabled&&p.branch is not ("bearer" or "skywalker")?p.block[rank]:0;
        int gain=BlockDelta(key);
        int floor=idle?0:Math.Min(basic,basic+gain);
        int top=idle&&move==null?0:basic+gain;
        if(key=="skchr_monstr_3")top=3;  // Requires the construct and a successful swap.
        if(floor>=3)stable|=Role.HoldThree;
        else if(top>=3)possible|=Role.HoldThree;
        if(floor>=4)stable|=Role.HoldFour;
        else if(top>=4)possible|=Role.HoldFour;
        if(floor<2&&gain<0){stable&=~Role.Block;possible|=Role.Block;}
        if(key is "skchr_angel_1" or "skchr_angel_2" or "skchr_angel_3" or "skchr_angel2_2" or
            "skchr_angel2_3" or "skchr_ash_1" or "skchr_ash_2" or "skchr_kroos_1" or "skchr_kroos2_1" or
            "skchr_kroos2_2" or "skchr_yato2_1" or "skchr_amiya_2" or "skchr_bpipe_3" or "skchr_cerber_2")
            possible|=Role.Flurry;
    }
    static int BlockDelta(string key)=>key switch{
            "skchr_hpsts_2"=>-1,
            "skchr_gvial2_3" or "skchr_yu_2" or "skchr_thumpy_3" or "skchr_aurora_1" or
            "skchr_zumama_3" or "skchr_mortis_1"=>2,
            "skchr_flamtl_3" or "skchr_robrta_2" or "skchr_ulpia_2" or "skchr_excu2_2" or
            "skchr_hodrer_2" or "skchr_sophia_2" or "skchr_humus_2" or "skchr_nian_2" or
            "skchr_shu_2" or "skchr_hpsts_1" or "skchr_snakek_2"=>1,
            _=>0
        };

    internal static bool Leader(Stage s,Intel sheet)=>s.kind.StartsWith("首领",StringComparison.Ordinal)
        || s.kind=="莲座" || sheet.enemies.Any(x=>x.min>0&&x.marks.Contains("boss"));
    internal static string PressureHint(Field field)
    {
        string[] Hold(Role role,int atLeast)=>field.Active.Where(n=>field.Plan.Skills.TryGetValue(
            BossGuide.Identity(n),out var skill)&&skill.Coverage(role)>=atLeast)
            .Select(n=>atLeast>=2?n:n+" "+field.Plan.Skills[BossGuide.Identity(n)].Slot+"技").Take(3).ToArray();
        int Weight(Role z)=>field.Fit.Needs.Where(x=>z==x.Role).Select(x=>x.Weight).FirstOrDefault();
        bool either=Weight(Role.Flurry)>0&&Weight(Role.HoldFour)==0;
        var need=either||Weight(Role.HoldFour)>0?Role.HoldFour:Weight(Role.HoldThree)>0?Role.HoldThree:Role.None;
        if(need==Role.None)return "";
        string name=Title(need);
        var full=Hold(need,2);
        var limited=Hold(need,1);
        bool may=Weight(either?Role.Flurry:need)<=12;
        string note=may?"遇到该分支再核对。":"";
        if(either){
            var fast=Hold(Role.Flurry,1);
            if(fast.Length>0){
                string reserve=limited.Length==0?"":" 另可用 "+string.Join("、",limited)+" 在技能期间接住。";
                return note+"先让 "+string.Join("、",fast)+" 持续打同一名撼地遗众。每十次有效掉血会叠流血，打不出伤害的次数不算。"+reserve;
            }
        }
        string fallback=either?"优先从远处连续造成伤害。":"尽早集火，别等到蓝门前才补人。";
        string text=full.Length>0?string.Join("、",full)+" 基础阻挡足够，接敌前先清掉占位杂兵。":
            limited.Length>0?string.Join("、",limited)+" 只作条件方案。核对技力与剩余时长，接敌前开好。":
            "目前没有可确认的人选。"+fallback;
        return note+name+"   "+text+" 模组、外援加挡和现场减挡需另核。";
    }
}
