namespace Tide;
// Four reduced board readings from development #38 (BV1vTFQeFEGL P1).
// No keys, screenshots, output labels or personal history are loaded at run time.
internal static class ProbeCollision {
    readonly record struct Point(int X,int Y,int Column,int Row,string Type);
    static Board At(int tick,Point[] pts,params (int From,int To)[] lines)=>new(){
        floor=4,template="sami",ok=true,auto=true,observed=true,source="窗口 · 可见节点",
        time=DateTime.UnixEpoch.AddSeconds((tick-1)*.5),
        nodes=pts.Select(p=>new Spot{x=p.X/1280d,y=p.Y/720d,col=p.Column,row=p.Row,type=p.Type}).ToList(),
        edges=lines.Select(e=>new[]{e.From,e.To}).ToList()
    };
    static IEnumerable<Board> Boards(){
        yield return At(3962,new Point[]{
            new(87,202,0,0,"作战"),
            new(88,324,0,1,"失与得"),
            new(88,444,0,2,"安全的角落"),
            new(539,203,1,0,"凶戾的预感"),
            new(539,323,1,1,"诡秘的预感"),
            new(539,445,1,2,"凶戾的预感"),
            new(990,141,2,0,"诡秘的预感"),
            new(990,263,2,1,"凶戾的预感"),
            new(990,384,2,2,"凶戾的预感"),
            new(990,505,2,3,"凶戾的预感")},
            (0,1),(0,3),(1,4),(2,5),(3,6),(3,7),(4,5),(4,8),(5,9),(6,7),(7,8));
        yield return At(3987,new Point[]{
            new(100,202,0,0,"作战"),
            new(100,323,0,1,"禁区"),
            new(101,445,0,2,"不期而遇"),
            new(550,202,1,0,"作战"),
            new(551,324,1,1,"失与得"),
            new(551,444,1,2,"安全的角落"),
            new(1003,203,2,0,"凶戾的预感"),
            new(1002,323,2,1,"诡秘的预感"),
            new(1002,445,2,2,"凶戾的预感")},
            (0,3),(1,4),(2,5),(3,4),(3,6),(4,7),(5,8),(7,8));
        yield return At(4365,new Point[]{
            new(229,202,0,0,"禁区"),
            new(229,324,0,1,"失与得"),
            new(679,202,1,0,"作战"),
            new(679,323,1,1,"先行一步"),
            new(679,444,1,2,"作战"),
            new(1131,141,2,0,"诡秘的预感"),
            new(1131,263,2,1,"凶戾的预感"),
            new(1131,384,2,2,"凶戾的预感"),
            new(1131,505,2,3,"凶戾的预感")},
            (0,1),(0,2),(1,3),(2,5),(2,6),(3,4),(3,7),(4,8),(5,6),(6,7));
        yield return At(4680,new Point[]{
            new(101,202,0,0,"作战"),
            new(101,324,0,1,"失与得"),
            new(552,202,1,0,"杂音干扰"),
            new(552,323,1,1,"先行一步"),
            new(552,444,1,2,"作战"),
            new(1003,142,2,0,"树篱之途"),
            new(1002,263,2,1,"紧急作战"),
            new(1002,384,2,2,"作战"),
            new(1002,505,2,3,"作战")},
            (0,1),(1,3),(2,6),(2,5),(3,4),(3,7),(4,8),(6,7),(5,6));
    }
    internal static void Check(Action<bool,string> ok){
        static Run Record(Board[] set){
            var r=new Run{Id=1,Difficulty=15};
            foreach(var b in set){FogAudit.Observe(r,b,new());r.Take(b);}
            return r;
        }
        var b=Boards().ToArray();
        ok(b.All(q=>q.Valid())&&SamiMemory.Align(b[0],6,b[2])<0&&
            SamiMemory.Align(b[0],6,b[3])==5&&SamiMemory.Align(b[2],5,b[3])==5,
            "同格核对 · 两次预感不能稳定互认，各自却都对到末帧同一格");
        var regular=Record(Boards().Skip(2).ToArray());
        var one=ProbeReview.Read(regular).SingleOrDefault();
        ok(one!=null&&one.Q.Answer==KeyNodes.Tree&&one.After!=null,
            "同格核对 · 单独的稳定前帧对上树篱");
        var extra=Record(b);
        var report=ProbeReview.Read(extra).ToArray();
        ok(extra.Forecasts.Count(q=>q.Excluded&&q.Search!=null)==2&&
            !extra.Forecasts.Any(q=>q.Answer==KeyNodes.Tree)&&
            report.Length==1&&report[0].Q.Answer==KeyNodes.Scout,
            "同格核对 · 两次预感竞争同一个树篱时都排除，先行一步仍只记一次");
        ok(b[0].nodes[6].type==KeyNodes.Mystery&&b[2].nodes[5].type==KeyNodes.Mystery&&
           b[3].nodes[5].type==KeyNodes.Tree,"同格核对 · 不把后帧答案填回两张旧图");
    }
}
