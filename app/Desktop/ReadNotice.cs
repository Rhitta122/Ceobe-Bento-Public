namespace Tide;

// No window handles, player identifiers or OCR text are added to the
// diagnostic log. These short explanations are for the local status bar.
internal static class ReadNotice {
    internal enum Phase { Capture, Layout, Inspect, Display }
    internal const string Pending="正在读取游戏窗口…";
    internal const string Select="未连接游戏，请在「选择窗口」里点明日方舟。";
    internal static bool InFlight(int? pending,int active,bool busy)=>busy&&pending==active;
    internal static string? Stopped(bool manual,bool current,bool alive,bool gotPixels,bool duplicate=false){
        if(!manual||!current)return null;
        if(!alive)return "游戏窗口已关闭或变化，请重新选择窗口。";
        if(duplicate)return "这张画面已读过，画面变化后再按 F5。";
        if(!gotPixels)return "这次没有取到新画面。请确认游戏可见，稍后按 F5 重试。";
        return null;
    }
    internal static string Failure(Phase at,Exception error){
        string action=at switch{
            Phase.Layout=>"已取图，画面处理失败。请检查窗口尺寸或模拟器裁边。",
            Phase.Inspect=>"已取图，识别中断。请让画面停稳后按 F5 重试。",
            Phase.Display=>"识别后处理出错，请核对当前结果。",
            _=>"未能取到游戏画面。请检查窗口或重新选择。"
        };
        // Preserve the actionable acquisition errors reported by WGC. A
        // decoder or rendering exception can contain a path. Do not echo it.
        return at==Phase.Capture&&error is InvalidOperationException&&
               error.Message.Length is >0 and <90&&!error.Message.Contains('\\')&&!error.Message.Contains('/')
               ?"取图失败 · "+error.Message:action;
    }
    internal static string? Completed(Reading read,string current){
        if(current!=Pending&&current!=read.Message)return null;
        if(read.Map!=null||read.Match!=null||read.Shop!=null||read.Held!=null||read.CoveredTitle||
           read.RosterCandidates?.Eligible==true||read.Event!=""||read.Prompt!=""||
           read.Goods.Length!=0||read.Ambiguous||read.MovementPanel||read.Tempo!=IceTempo.None)return null;
        if(read.Glimpse!=null)return "已取到画面 · 仅识别到局部，回拖到相邻两列再读。";
        return string.IsNullOrWhiteSpace(read.Message)?"已取到画面 · 请确认主题和当前页面，再按 F5。":
            "已取到画面 · "+read.Message;
    }
}
