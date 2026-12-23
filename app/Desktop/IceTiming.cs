namespace Tide;

// All inputs use game seconds. No preview speed, scheduled wait, or wall time
// is available to this calculator. Duration starts on cast, not while charging.
internal static class IceTiming {
    public const double MaxRate=99;
    public sealed record Slice(double Wait,double First,double Limit,double? Span){
        public double Margin=>Limit-First;
        public bool Within=>Margin>1e-8;
        public double? Overlap=>Span is double d?Math.Max(0,Math.Min(Limit,Wait+d)-First):null;
    }
    static bool Bounded(double? x,double max)=>x is double n&&double.IsFinite(n)&&n>=0&&n<=max;
    public static Slice? Estimate(double? gap,double? rate,double? lead,double? remaining,double? device,double? duration){
        if(!Bounded(gap,999)||!Bounded(lead,120)||!Bounded(remaining,600)||
            device!=null&&!Bounded(device,600)||duration!=null&&(!Bounded(duration,9999)||duration==0))return null;
        if(gap>0&&(!Bounded(rate,MaxRate)||rate<=0))return null;
        double wait=gap>0?gap.Value/rate!.Value:0;
        if(!double.IsFinite(wait))return null;
        return new(wait,wait+lead!.Value,Math.Min(remaining!.Value,device??remaining.Value),duration);
    }
    public static string CheckTrigger(IceReach.Study state){
        var id=state.Action?.id;
        if(id is "skchr_oblvns_1" or "skchr_orchd2_1"&&state.Current==state.MaxSp)
            return "已到自动释放阈值，先核对是否已经触发，再读技力。";
        if(id=="skchr_orchd2_3"&&state.Lead is null or <3)
            return "先核对首击延时，计入开技后 3 秒蓄力和弹道时间。";
        return "";
    }
    public static string Show(IceReach.Study state){
        var gap=state.ToReady;
        var act=state.Action;
        if(act?.type!="MANUAL")return "先核对技能触发条件。";
        if(state.OverCap)return $"当前读数超过本级配置上限 {state.MaxSp}，请核对技能、等级和本局效果。";
        if(CheckTrigger(state) is {Length:>0} guard)return guard;
        if(gap==null)return act.Natural?"输入当前技力才能判断就绪。":"攻击或受击等回复按实际次数核对，无法按秒推算。";
        string prefix="";
        if(gap>0){
            prefix=$"还差 {gap:0.###} 技力。";
            if(state.Rate==0)return prefix+"按当前零回复速度，暂时无法就绪。";
            if(!Bounded(state.Rate,MaxRate))return prefix+"回复速度待核，不换算秒数。";
        }
        if(!Bounded(state.Lead,120))return (gap==0?"技力已够。":prefix)+"首击延时待核。计入起手、装填和弹道。";
        if(!Bounded(state.Remaining,600))return prefix+"请填从现在起、目标在范围内且可受伤的剩余秒数。";
        var hit=Estimate(gap,state.Rate,state.Lead,state.Remaining,state.Window,SkillReserve.Span(act,state.Level,state.Current));
        if(hit==null)return "当前数据不足，先核对读数。";
        string charge=hit.Wait>0?$"攒技约 {hit.Wait:0.###} 秒，":"";
        bool capped=state.Window!=null&&state.Remaining>state.Window;
        string assumption=capped?$"按刚开设施的上限 {hit.Limit:0.###} 秒试算。":"按手填值，";
        if(SkillReserve.Boost(act.id))assumption=(state.Current==state.MaxSp?"蓄力档。":"按普通档就绪即开。")+assumption;
        if(hit.Wait>hit.Limit+1e-8)return assumption+"攒技就会错过本次机会。请留技。";
        string first=assumption+$"{charge}首击约在 {hit.First:0.###} 秒后。";
        if(!hit.Within)return first+"首击可能赶不上。考虑预开或留到下一次机会。";
        if(hit.Overlap is <=1e-8)return first+"按开技计时，首击已到技能末尾。另核脱手效果或弹道。";
        var overlap=hit.Overlap is double span&&hit.Margin-span>.0005?$"按开技计时，首击后重合约 {span:0.###} 秒。":"";
        string room=hit.Margin<.001?"不足 0.001":hit.Margin.ToString("0.###");
        return first+(capped?"命中后最多有 ":"若命中约有 ")+room+" 秒余量。"+overlap+
            (capped?"设施已开一段时间，应按实际余量重填。":"另核索敌与状态。");
    }
}
