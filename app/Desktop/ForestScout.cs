using Bento.Strategy;
using System.Threading;
using Meal=Tide.LunchCoach;
namespace Tide;

// A scout is scoped to a single displayed board. It never owns a journal or a saved map.
internal static class ForestScout {
    internal const int Mission=1<<25;
    internal sealed record Proof(int Spawn,int Here,List<int>[] Roads,int[] Depth,bool Complete);
    // A first-floor match can annotate a hidden cell, never qualify a board
    // for an action or grant access to the deeper-floor search rules.
    internal static Proof? Validate(Board b,bool knownOnly=false)=>VerifyGeometry(b,knownOnly,false);
    internal static bool FirstShape(Board b)=>b is {floor:1,sweep:null,atlas:null}
        &&VerifyGeometry(b,false,true) is {Complete:true};
    static Proof? VerifyGeometry(Board b,bool knownOnly,bool first){
        if(!b.ok||!b.auto||b.source is not ("识别" or "窗口识别" or "截图导入")||b.rewrite||b.Garden!=null||b.MindMap!=null||
           (first?b.floor!=1:b.floor is <2 or >5)||b.inferred is not {Count:0}||!b.Valid()||
           b.nodes.Any(n=>n.manual||n.row<0||n.col<0)||b.nodes.Count(n=>n.current)!=1)return null;
        var indexes=new Dictionary<(int,int),int>();
        var roads=new List<int>[b.nodes.Count];
        for(int i=0;i<b.nodes.Count;i++){
            var n=b.nodes[i];if(!indexes.TryAdd((n.row,n.col),i))return null;
            roads[i]=new();
        }
        static (int,int) Edge(int i,int j)=>i<j?(i,j):(j,i);
        var seen=new HashSet<(int,int)>();
        foreach(var e in b.edges){
            int i=e[0],j=e[1];if(i==j||!seen.Add(Edge(i,j)))return null;
            roads[i].Add(j);roads[j].Add(i);
        }
        int Id(int[] xy)=>indexes.GetValueOrDefault((xy[0],xy[1]),-1);
        var matches=Catalog.Maps.Where(m=>m.floor==b.floor&&m.edges.Length==seen.Count&&
            m.edges.All(e=>seen.Contains(Edge(Id(e[0]),Id(e[1]))))).ToArray();
        if(matches.Length!=1||matches[0].id!=b.template)return null;
        var layout=matches[0];int here=b.nodes.FindIndex(n=>n.current),spawn=Id(layout.start);
        var ends=layout.terminals.Select(Id).ToHashSet();
        if(spawn<0||ends.Contains(-1)||ends.Contains(here))return null;
        string terminal=b.floor is 3 or 5?"险路恶敌":"险路尽头";
        // A revealed destination may be traced to a visible exit when another
        // terminal is hidden. Such a board is never eligible for inference.
        int confirmed=0;
        for(int i=0;i<b.nodes.Count;i++){
            string kind=b.nodes[i].type;
            if(!ends.Contains(i)){
                if(kind is "终点" or "险路尽头" or "险路恶敌")return null;
            }else if(kind==terminal)confirmed++;
            else if(!knownOnly||kind!="未知的诡秘")return null;
        }
        if(confirmed==0)return null;
        var dist=Distance(roads,spawn);
        return dist.Contains(-1)?null:new(spawn,here,roads,dist,confirmed==ends.Count);
    }
    // Partial exit visibility is only a cue to re-read the map. It cannot
    // grant a routing proof or turn a template into an observed destination.
    internal static string[] ExitChecks(Board b){
        if(Validate(b,true) is not {Complete:false})return Array.Empty<string>();
        var layout=Catalog.Maps.Single(m=>m.id==b.template);
        return layout.terminals.Select(x=>b.nodes.Single(n=>n.row==x[0]&&n.col==x[1]))
            .Where(n=>n.type=="未知的诡秘").OrderBy(n=>n.row).ThenBy(n=>n.col).Select(Meal.Point).ToArray();
    }
    static int[] Distance(List<int>[] roads,int from){
        var q=new Queue<int>();q.Enqueue(from);
        var dist=Enumerable.Repeat(-1,roads.Length).ToArray();dist[from]=0;
        while(q.Count>0){
            int u=q.Dequeue();
            foreach(int v in roads[u])if(dist[v]<0){dist[v]=dist[u]+1;q.Enqueue(v);}
        }
        return dist;
    }
    internal static (int lo,int hi) Band(int floor,int kind)=>(floor,kind) switch{
        (3,1)=>(5,6),(4,1)=>(5,8),(5,1)=>(3,8),
        (3 or 5,2)=>(2,4),(4,2)=>(2,10),_=>(-1,-1)
    };
    internal static bool CanStart(Run r,Board b,Proof p)=>
        r.Difficulty>=4&&b.floor is 2 or 4 or 5&&p.Here==p.Spawn&&
        !r.Steps.Any(st=>st.board is {} old&&old.floor==b.floor&&old!=b&&
            (old.template!=b.template||old.Here==null||old.Here.row!=b.nodes[p.Spawn].row||old.Here.col!=b.nodes[p.Spawn].col))&&
        (!Meal.Same(Meal.Read(r),b)||Meal.Read(r).Visited.Count==0);
    internal static int[] Revealed(Board b,int mode)=>Enumerable.Range(0,b.nodes.Count).Where(i=>
        !b.nodes[i].manual&&Meal.Node(b.nodes[i].type)==(mode==1?Place.Portal:mode==2?Place.Duel:Place.Stronghold)).ToArray();
    internal static bool NoFilter(Board b,Proof p,int kind,int[] hits){
        if(kind==3||hits.Length==0)return false;
        return hits.Length==Enumerable.Range(0,b.nodes.Count).Count(i=>i!=p.Here&&i!=p.Spawn&&b.nodes[i].type=="未知的诡秘");
    }
    internal static int[] Find(Board b,Proof p,int kind,IReadOnlyCollection<int> picks){
        if(!p.Complete)return Array.Empty<int>();
        var (lo,hi)=Band(b.floor,kind);
        if(kind==3&&(b.floor is not (2 or 4 or 5)||p.Here!=p.Spawn||picks.Count is <1 or >3||
            picks.Distinct().Count()!=picks.Count||picks.Any(i=>i<0||i>=b.nodes.Count||i==p.Spawn||b.nodes[i].type!="空节点")))return Array.Empty<int>();
        string wanted=kind==1?"误入奇境":kind==2?"狭路相逢":"“居民”据点";
        var zones=kind==3?picks.Select(i=>Distance(p.Roads,i)).ToArray():Array.Empty<int[]>();
        return Enumerable.Range(0,b.nodes.Count).Where(i=>i!=p.Here&&i!=p.Spawn&&
            (kind==3?b.nodes[i].type=="未知的凶戾"&&zones.All(d=>d[i] is >=1 and <=5):
                b.nodes[i].type=="未知的诡秘"&&p.Depth[i]>=lo&&p.Depth[i]<=hi)&&
            Clues.Candidates(b,i).Contains(wanted)).OrderBy(i=>p.Depth[i]).ThenBy(i=>b.nodes[i].row).ThenBy(i=>b.nodes[i].col).ToArray();
    }
    internal sealed record Result(string Text,int? Mark=null,string Detail="");
    internal static Result Probe(Expedition e,int[] options,CancellationToken cancel,bool known=false){
        if(e.Energy is null or <=0)return new("先核行动力");
        if(e.Risk>=2||e.Reroll||e.Overloaded||e.Mode==Intent.Pursuit)return new("风险偏高或局面会变，保留原路线");
        if(e.Reserve>0&&e.Coins==null||e.SaveHope>0&&e.Hope==null)return new("预留未核清，保留原路线");
        var cells=e.Cells.Select((c,i)=>options.Contains(i)&&!c.Done&&!c.Occupied?c with{Target=c.Target|Mission}:c).ToArray();
        if(!cells.Any(c=>(c.Target&Mission)!=0))return new("已占领或已走过，暂缓探路");
        var baseline=RoutePlanner.Plan(e,null,cancel);
        var attempt=RoutePlanner.Plan(e with{Cells=cells,Priority=e.Priority|Mission},null,cancel);
        var a=baseline.Best;var p=attempt.Best;
        if(!a.ReachesExit||!p.ReachesExit||(p.Targets&Mission)==0)return new("未找到可兼顾出口的试探路线");
        var end=p.Steps[^1];
        if((p.Targets&e.Priority)!=e.Priority||p.End!=a.End||
            e.Reserve>0&&!(end.Coins>=e.Reserve)||e.SaveHope>0&&!(end.Hope>=e.SaveHope)||
            e.NeedCrossing&&p.Steps.Any(m=>m.Slot>=0)&&!p.Steps.Select(m=>(m.To,m.Slot)).SequenceEqual(a.Steps.Select(m=>(m.To,m.Slot)))||
            p.Steps.Any(m=>m.Life is <=0)||end.Life<a.Steps[^1].Life||end.Shield<a.Steps[^1].Shield||
            e.Mode==Intent.Preserve&&p.Fights>a.Fights||e.Mode==Intent.Rush&&p.Steps.Length>a.Steps.Length)
            return new("优先保结局、资源和原方针");
        var goal=p.Steps.FirstOrDefault(m=>(m.Targets&Mission)!=0&&options.Contains(m.To));
        if(goal==null)return new("暂不绕路");
        string Locate(int i)=>(e.Cells[i].Row+1)+"行"+(e.Cells[i].Column+1)+"列";
        string preview=string.Join(" → ",p.Steps.Select(m=>Locate(m.To)+(m.Land!=m.To?" 转 "+Locate(m.Land):"")+(m.Slot>=0?" ["+Meal.PartsNames[(int)m.Via]+"]":"")));
        int margin=p.Score-a.Score;
        string hint=$"出口余行动 {a.EndEnergy}→{p.EndEnergy}，估分差 {margin:+0;-0;0}";
        string detail="原路线与试走路线比较　"+hint+"。未明格按原风险估算，不计目标实收。"+
            (baseline.Limited||attempt.Limited?"搜索有上限。":"")+"\n试走　"+preview;
        if(margin<0||p.Fights>a.Fights&&e.Risk>0)return new("代价偏高，保留原路线 · "+hint,null,detail);
        return new((known?"已明 ":"试探 ")+Locate(goal.To)+" · "+hint,goal.To,detail);
    }
}
