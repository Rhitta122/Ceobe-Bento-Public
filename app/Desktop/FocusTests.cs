namespace Tide;
internal static class FocusTests {
    public static void Check(Action<bool,string> test){
        const string other="不期而遇",fog=KeyNodes.Mystery;
        FogTrial Result(string answer,string guess,string type=fog)=>new(){Area=4,Step=0,Reveal=1,Answer=answer,Guess=guess,Fog=type};
        var set=new[]{Result(KeyNodes.Tree,KeyNodes.Tree),Result(KeyNodes.Scout,KeyNodes.Lost),
            Result(KeyNodes.Shop,""),Result(other,KeyNodes.Tree),Result(other,other),Result("苔手","苔手","凶戾的预感"),
            new FogTrial{Fog=fog,Guess=KeyNodes.Shop},new FogTrial{Fog=fog,Reveal=1,Guess=KeyNodes.Shop,Answer=KeyNodes.Shop,Excluded=true}};
        test(KeyNodes.Evaluate(set)==new KeyNodes.Score(3,3,1),"四类重点按同格同名计分，未揭晓、已排除、作战和普通事件不虚增成绩");
        test(KeyNodes.Evaluate(set,KeyNodes.Scout)==new KeyNodes.Score(0,1,0)&&
             KeyNodes.Evaluate(set,KeyNodes.Lost)==new KeyNodes.Score(1,0,0)&&
             KeyNodes.Evaluate(set,KeyNodes.Tree)==new KeyNodes.Score(2,1,1)&&
             KeyNodes.Evaluate(set,KeyNodes.Shop)==new KeyNodes.Score(0,1,0),"类型混淆同时产生误报与漏判，未报的重点进入找回率分母");
        Board Map(int f,string mid,string key=fog)=>new(){floor=f,template="sami",observed=true,ok=true,
            auto=true,source="窗口 · 可见节点",nodes=new(){
                new(){x=.14,y=.4,type="作战"},new(){x=.49,y=.32,type=mid,col=1},
                new(){x=.49,y=.49,type=key,col=1,row=1},new(){x=.84,y=.4,type="作战",col=2}
            },edges=new(){new[]{0,2},new[]{1,2},new[]{2,3}}};
        var no=Array.Empty<Board>();
        test(KeyNodes.Watch(Map(2,other),no).Contains(KeyNodes.Tree)&&KeyNodes.Watch(Map(4,KeyNodes.Tree),no).Contains(KeyNodes.Scout)&&
            KeyNodes.Watch(Map(3,KeyNodes.Tree),no).Contains(KeyNodes.Lost)&&KeyNodes.Watch(Map(5,KeyNodes.Tree),no).Contains(KeyNodes.Lost),
            "中段遭遇、树洞提供同层查找方向，二四层先行、三五层失与得");
        var start=Map(2,other);start.nodes.RemoveAt(0);
        test(KeyNodes.Watch(start,no)==""&&KeyNodes.Watch(Map(4,KeyNodes.Scout),no)==""&&KeyNodes.Watch(Map(3,KeyNodes.Lost),no)==""&&
            KeyNodes.Watch(Map(1,other),no).Contains("行商"),"起始列遭遇不触发，不反推树洞，首层只提示末列行商");
        var hidden=Map(4,other);
        var report=SamiMemory.Analyze(new Run{Id=20},hidden,Array.Empty<Run>());
        test(report.Watch.Contains(KeyNodes.Scout)&&report.Hints[2].Lead==""&&report.Hints[2].Total==0,
            "同层经验不能充当确切位置答案或历史票");
        Run Seen(int id,Board b){var run=new Run{Id=id};run.Take(b);return run;}
        foreach(string name in KeyNodes.Names){
            int f=name==KeyNodes.Shop?1:name==KeyNodes.Lost?3:4;
            var map=Map(f,"作战");
            var history=new List<Run>{Seen(1,Map(f,"作战",name)),Seen(2,Map(f,"作战",name))};
            var current=new Run{Id=8};
            FogAudit.Observe(current,map,history);current.Take(map);
            var actual=Map(f,"作战",name);
            FogAudit.Observe(current,actual,history);current.Take(actual);
            test(KeyNodes.Evaluate(current.Forecasts,name)==new KeyNodes.Score(1,1,1),name+" · 隔离局固定预测、后续揭晓、分项入账");
        }
        var key=Map(1,"苔手");key.nodes[0].type="苔手";key.nodes[3].type="苔手";
        Run Similar(int id,string answer){
            var map=Map(1,"死囚之夜",answer);
            map.nodes[0].type="死囚之夜";map.nodes[3].type="死囚之夜";
            return Seen(id,map);
        }
        var samples=Enumerable.Range(1,3).Select(i=>Similar(i,KeyNodes.Shop)).ToArray();
        MemoryHint Guess(IEnumerable<Run> inputs)=>SamiMemory.Analyze(new Run{Id=10},key,inputs).Hints[2];
        test(Guess(samples).Lead==KeyNodes.Shop&&Guess(samples.Take(2)).Lead==""&&
            Guess(samples.Append(Similar(5,other))).Lead=="","作战名称不同但走法一致时，双连线必须有至少三局全票支持");
        var priority=new MemoryHint{Lead=KeyNodes.Scout};var ordinary=new MemoryHint{Lead=other};
        test(KeyNodes.Rank(priority)<KeyNodes.Rank(ordinary),"重点推测优先显示，不修改原始票数");
    }
}
