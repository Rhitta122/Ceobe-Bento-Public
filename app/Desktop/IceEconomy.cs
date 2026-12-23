namespace Tide;

// Compare a planned activation with the next card. Current DP is never
// increased in the run or the placement budget by a prospective gain.
internal sealed record IceEconomy(string mode,int[] amount,int[]? ammo){
    public sealed class Hand{
        public int? Money,Price,Free;
        public string Compare(IceReach.Study study){
            var spec=study.Action?.economy;
            if(spec==null||!spec.Valid(study.Level)||study.Hand!=null)return "";
            if(Money is not (>=0 and <=999)||Price is not (>=0 and <=999)||Free is not (>=0 and <=99))
                return "填当前费用、下一张手牌标价和空位。只比较本次完整技能，未计自然回费。";
            int need=Price.Value-Money.Value;
            string vacant=Free==0?"当前没有部署位，先腾位或确认免位。":"另核冷却、费用上限与落点。";
            if(need<=0)return $"当前费用已够，放下后余 {-need}。"+vacant;
            string skill=study.ToReady==0?"":"先核实技能就绪。";
            int value=spec.amount[study.Level-1];
            string conditional;
            if(spec.mode=="attack"){
                int times=(need+value-1)/value;
                if(spec.ammo?[study.Level-1] is int stock&&times>stock)
                    conditional=$"满弹 {stock} 次全触发也还差 {need-stock*value} 费。";
                else conditional=$"需要 {times} 次有效回费。要有来敌，不能按射程格数预支费用。";
            }else if(need>value)conditional=$"即使完整回费还差 {need-value} 费。";
            else conditional=spec.mode=="instant"?"开技回费到账后费用可够。":"须等实际到账。开技时不能把整段费用算进去。";
            return $"现在差 {need} 费。"+skill+conditional+vacant;
        }
    }
    public bool Valid(int level)=>level>=1&&amount!=null&&amount.Length>=level&&amount[level-1]>0&&
        (ammo==null||ammo.Length==amount.Length&&ammo[level-1]>0)&&mode is "attack" or "over" or "instant";
    public string Hint(int level,double? duration){
        if(!Valid(level))return "";
        var v=amount[level-1];
        if(mode=="instant")return $"开技立即回 {v} 费，确认到账再下人。";
        if(mode=="over")return (duration is double t?$"{t:0.##} 秒内":"持续期间")+$"逐渐回 {v} 费。";
        string total=ammo?[level-1] is int n?$"共 {n} 发，可提前停。":"";
        return $"每次攻击回 {v} 费。"+total+"先看能否在前排清掉敌人前出手。";
    }
}
