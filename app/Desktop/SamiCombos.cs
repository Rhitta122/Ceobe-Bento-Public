using BG=Tide.BossGuide;
namespace Tide;

// A situational comparison from the linked run commentary. These are
// transparent preferences, never estimates of damage or win probabilities.
internal static class SamiCombos {
    const string Cat="凯尔希·思衡托",Snow="圣聆初雪",Dream="莫菲丝",Courier="新约能天使",Chen="赤刃明霄陈";
    internal static bool Sentinel(BG.Target target)=>target.Exact?.id=="ro3_b_6_b";
    static bool Chase(BG.Plan plan)=>Sentinel(plan.Target)&&
        new[]{"望","冻河",Cat}.All(n=>plan.Selected.GetValueOrDefault(n)?.slot==3);
    static bool Front(BG.Plan plan)=>plan.Selected.ContainsKey(Courier)&&plan.Selected.ContainsKey(Chen)&&plan.Selected.ContainsKey(Cat);
    internal static int Cap(Run r)=>r.DeploymentLimit is >=1 and <=15?r.DeploymentLimit:0;
    // Used only for ties on total team coverage. The value offsets the
    // built-in preference for a skill which duplicates another member's role.
    internal static int Preference(BG.Target goal,BG.Play p,string[] names){
        if(p.name=="维什戴尔"&&p.slot==2&&Sentinel(goal))return 113;
        if(p.name==Cat&&p.slot==3&&
            (goal.Wood&&names.Contains(Snow)||Sentinel(goal)&&names.Contains("望")&&names.Contains("冻河")))return 83;
        return 0;
    }
    static bool Relief(Run r,BG.Plan plan,BG.Play p)=>p is {name:Dream,slot:3}&&
        r.SentinelPressure&&Chase(plan)&&plan.Selected.GetValueOrDefault(Dream)?.slot!=3;
    internal static string Extra(Run r,BG.Plan plan,BG.Play p){
        if(Relief(r,plan,p))return "追击时左路接防";
        if(p is {name:Snow,slot:2}&&Sentinel(plan.Target)&&Front(plan)&&!plan.Selected.ContainsKey(Snow)
            &&plan.Names("清线").All(x=>x==Cat)&&plan.Cover("反隐")>0)return "右路独立清线";
        if(p is {name:Cat,slot:3}&&!plan.Selected.Values.Any(x=>x.name==Cat&&x.slot==3)&&
            (Sentinel(plan.Target)&&plan.Selected.GetValueOrDefault("望")?.slot==3&&plan.Selected.GetValueOrDefault("冻河")?.slot==3
            ||plan.Target.Wood&&plan.Selected.GetValueOrDefault(Snow)?.slot==3))return "锚点转场";
        return "";
    }
    internal static int TicketFit(Run r,BG.Plan plan,BG.Play p){
        // A dedicated handoff is worth less than filling the smallest absent
        // full role. Normal between-operator ties cost less than one hope.
        int fit=Extra(r,plan,p)!=""?250:0;
        if(p.name==Snow&&plan.Target.Known)fit+=Front(plan)?34:12;
        if(p.name=="伊内丝"&&plan.Selected.ContainsKey("望"))fit+=24;
        if(p.name=="凛御银灰"&&plan.Selected.ContainsKey(Courier))fit+=16;
        if(p.name=="冻河"&&plan.Selected.GetValueOrDefault("望")?.slot==3)fit+=22;
        return fit;
    }
    internal static string[] Hints(BG.Plan plan,Run r,ReplayHints? replay=null){
        var lines=new List<string>();
        var kit=plan.Selected;
        int Slot(string who)=>kit.GetValueOrDefault(who)?.slot??-1;
        if(Cap(r) is >0 and <=6)lines.Add($"同时部署上限 {Cap(r)}。先留接敌与续航，需要转场就预留一格。已招人数不代表都能同时下场。");
        else if(Cap(r)>0&&kit.Count>Cap(r))lines.Add($"同时最多 {Cap(r)} 人。先分开首批和接手位，撤回前确认费用与再部署。");
        if(Chase(plan)){
            lines.Add("望、冻河和凯尔希·思衡托都可用 S3。先确定左路接手人，再让望跟首领转场。核对锚点高台与实际标记。");
            if(r.SentinelPressure){
                lines.Add(Slot(Dream)==3?"先给卡尔顿留落点，莫菲丝 S3 接左路分伤。召唤物耗尽就补地面，影刃还要反隐或阻挡。":
                    "左路受压时先看现有阻挡能否接手。"+(Slot(Dream)>0?"莫菲丝尚未配 S3，先比进阶。":"若能直升或后续进阶，可比较莫菲丝 S3 分伤。")+"缺反隐仍需单补。");
            }
        }else if(Sentinel(plan.Target)&&r.SentinelPressure){
            lines.Add("左侧受压，先保留接敌位。转场组合尚未齐备，先补开局、反隐和输出，别专为追击抢术师券。");
        }
        if(Front(plan)){
            if(plan.Target.Wood){
                lines.Add(Slot(Snow)==3?"圣聆初雪 S3 补木裂停步后的法伤。"+(Slot(Cat)==3?"锚点转场前先检查标记和可走地面。":"当前未配锚点，按原位射程安排。"):
                    "新约能天使与赤刃明霄陈有输出。需要补法伤时可看圣聆初雪，S3 要精二。截冲仍需另备。");
            }else if(Sentinel(plan.Target)){
                lines.Add("正面火力已有新约能天使和赤刃明霄陈。"+(Slot(Snow)==2?"圣聆初雪 S2 提前预热守右。":"若缺右路清线，可比较精一圣聆初雪 S2。")+
                    (plan.Cover("反隐")>0?"让反隐覆盖影刃路线。":"先摆阻挡接影刃。"));
            }
        }
        if(Sentinel(plan.Target)&&Slot("维什戴尔")==2)
            lines.Add("维什戴尔 S2 清右路，先接住影刃。首领另留一轮爆发，增益不够就别指望过载集火。");
        lines.AddRange((replay??ReplayHints.Open(plan,r)).Fight(plan,r));
        return lines.ToArray();
    }
}
