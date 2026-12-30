namespace Tide;

// Evidence from one confirmed BlackFlow map. Nothing in here is an action or expenditure.
public sealed record MapMeters(int? ap=null,int? life=null,int? hope=null,int? gold=null)
{
    internal int? At(string label)=>label switch {
        "行动力" when ap is >=0 and <=99=>ap,
        "目标生命值" when life is >=0 and <=999=>life,
        "希望" when hope is >=0 and <=999=>hope,
        "源石锭" when gold is >=0 and <=9999=>gold,_=>null
    };
    internal int? VerifiedGold(int? ocr)=>ocr!=null&&At("源石锭")==ocr?ocr:null;
    internal string Key=>"m"+ap+"/"+life+"/"+hope+"/"+gold+"|";
    internal static MapMeters? For(Board? b)=>b is {auto:true,ok:true,meters:not null,Garden:null,MindMap:null,rewrite:false} &&
        b.floor is >=1 and <=5 && b.template.StartsWith("floor-",StringComparison.Ordinal) &&
        b.source is "识别" or "截图导入" or "窗口识别" && !b.nodes.Any(n=>n.manual)?b.meters:null;
}

internal static partial class LunchCoach
{
    internal static bool VerifyFirst(Run r){
        if(!Black||!Read(r).Stale&&!NeedsFloorRead(r))return false;
        // Do not clear manual safety holds or part charges. A new automatic
        // budget is enough only when no hand-entered balance can be mixed in.
        return ChainLocked(r)||r.Bag.Any(g=>g.type=="零件"&&!g.used)||r.GoldOverride!=null||
            new[]{"目标生命值","希望","行动力","源石锭"}.Any(k=>r.Auto(k)==null||r.HudStats.ContainsKey(k))||
            r.HudStats.ContainsKey("护盾");
    }
    internal static bool MeterChanged(Run r,Board? last,Board b){
        if(MapMeters.For(b) is not {} latest)return false;
        var prev=MapMeters.For(last);
        foreach(var label in new[]{"行动力","目标生命值","希望","源石锭"}){
            int? old=label=="源石锭"?r.GoldOverride:Stat(r,label);
            if(old!=null&&latest.At(label) is int n && n!=old && n!=prev?.At(label))return true;
        }
        return false;
    }
    internal static string BalanceText(Run r,string label,int? value,MapMeters? observed,bool prefer=false){
        var before=value?.ToString()??"";
        if(label is "希望" or "目标生命值" && value!=null && Stat(r,label)==value)
            before=(r.Balance(label)??before);
        if(!Black || observed?.At(label) is not int v || v==value || value!=null&&!prefer)return before;
        // Only the current value was read. Never attach a prior, possibly invalid cap.
        return v.ToString();
    }
}
