#if TIDE_STUDY_PREVIEW
namespace Tide;

// This interface accepts only the visible structure. Keep later reveals and
// the measured difficulty out of the executable being evaluated.
internal static class RouteReplay {
    internal static int Recall(){
        Catalog.Set(true);
        using var input=Console.OpenStandardInput();
        var views=JsonSerializer.Deserialize<Board[]>(input)??throw new InvalidDataException();
        var run=new Run{Id=1,Floor=views[0].floor,Difficulty=15};
        var result=new List<object>();
        foreach(var b in views){
            if(!b.Valid()||b.floor!=run.Floor)throw new InvalidDataException();
            if(b.rewrite)run.Log("密文宣告 · 融入 ＋ 惊讶");
            var m=SamiMemory.Analyze(run,b,Array.Empty<Run>(),true);
            FogAudit.Observe(run,b,new());run.Take(b);
            result.Add(new{m.Altered,recall=m.Hints.ToDictionary(x=>x.Key,x=>x.Value.Recall),
                tracked=run.Forecasts.Select(q=>new{q.Node,q.Answer,q.Known,q.Excluded}).ToArray()});
        }
        int known=run.ActiveForecasts.Count(q=>q.Known);
        run.SetIgnored(run.Floor,true);
        var ignored=SamiMemory.Analyze(run,views[0],Array.Empty<Run>(),true);
        var later=new Run{Id=2,Difficulty=run.Difficulty};
        var history=SamiMemory.Analyze(later,views[0],new[]{run},true);
        if(!ignored.Altered||ignored.Hints.Count!=0||history.Runs!=0||
           run.ActiveForecasts.Any()||FogAudit.Evidence(run)!="")throw new InvalidDataException("area mask");
        run.SetIgnored(run.Floor,false);
        if(run.ActiveForecasts.Count(q=>q.Known)!=known)throw new InvalidDataException("area restore");
        using var output=Console.OpenStandardOutput();
        JsonSerializer.Serialize(output,new{views=result,maskRestored=true});return 0;
    }
    internal record Fork(int area,int start,string shape,int[] targets,int[] vertical);
    static object Probe(Fork x){
        if(x.area is <2 or >5||x.shape.Length is <2 or >6||x.shape.Any(c=>!"战?命".Contains(c))||
            x.targets.Length<2||x.targets.Distinct().Count()!=x.targets.Length||x.targets.Any(k=>k<0||k>=x.shape.Length)||
            x.vertical.Length!=x.shape.Length-1||x.vertical.Any(k=>k is <0 or >1))throw new InvalidDataException();
        var b=new Board{floor=x.area,template="sami",ok=true};
        b.nodes.Add(new(){x=.23,y=.5,col=1,row=x.start,type="作战"});
        for(int i=0;i<x.shape.Length;i++){
            string key=x.shape[i] switch{'?'=>KeyNodes.Mystery,'命'=>"命运所指",_=>"凶戾的预感"};
            b.nodes.Add(new(){x=.52,y=(i+1.0)/(x.shape.Length+1),col=2,row=i,type=key});
            if(x.targets.Contains(i))b.edges.Add(new[]{0,i+1});
            if(i>0&&x.vertical[i-1]==1)b.edges.Add(new[]{i,i+1});
        }
        var r=new Run{Floor=x.area,Difficulty=15};
        var choices=new List<object>();
        for(int goal=2;goal<=5;goal++)for(int amount=0;amount<=2;amount++){
            var result=SamiRoute.Solve(b,r,new MemoryReport(),0,goal,amount,false);
            if(result.Main==null||result.Alternate==null)throw new InvalidDataException("empty path");
            var main=result.Main;
            choices.Add(new{goal=result.Goal.Label,budget=amount,first=main.First-1,second=result.Alternate.First-1,
                tie=result.Tied,depends=result.Depends,walk=main.Steps.Select(s=>s.To-1).ToArray(),cost=main.Cost,
                locked=main.Targets});
        }
        return choices;
    }
    internal static int Run(){
        try{
            Catalog.Set(true);
            using var input=Console.OpenStandardInput();
            var values=JsonSerializer.Deserialize<Fork[]>(input)??throw new InvalidDataException();
            using var output=Console.OpenStandardOutput();
            JsonSerializer.Serialize(output,values.Select(Probe).ToArray());
            return 0;
        }catch(Exception e){Console.OpenStandardError().Write(Encoding.UTF8.GetBytes(e.Message));return 2;}
    }
}
#endif
