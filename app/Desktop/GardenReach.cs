namespace Tide;

// Only use what is visible in the current viewport. One currently-priced
// vertical step may precede forward edges. Another requires a fresh reading.
internal static class GardenReach
{
    internal sealed record Way(int[] Nodes,int Fee,int Rank){
        internal int First=>Nodes[1];
        internal string Codes(Board b)=>string.Join("  ›  ",Nodes.Select(i=>GardenData.Pos(b.nodes[i])));
        internal bool Includes(int a,int b)=>Nodes.Zip(Nodes.Skip(1)).Any(t=>t==(a,b)||t==(b,a));
        internal string Cost(Run r){
            if(Fee==0)return "全程向前，不用纵移票。";
            int? left=GardenData.Ticket(r)-Fee;
            int reserve=Math.Max(0,r.Garden?.Reserve??0);
            return $"首步纵移 −{Fee}，余 {left} 票。"+(reserve>0?$"留 {reserve} 后可用 {left-reserve}。":"");
        }
    }
    internal sealed record Result(Way[] Routes,string Why){
        internal GardenTransfer? Estimate{get;init;}
        internal Way? At(int k)=>Routes.Length==0?null:Routes[k<0||k>=Routes.Length?0:k];
    }
    internal static Result Find(Run r,Board b,int target){
        Result Stop(string why)=>new(Array.Empty<Way>(),why);
        if(r.Done||!b.Valid()||b.floor>8||b.rewrite||b.Garden!.Notice||target<0||target>=b.nodes.Count)
            return Stop("暂不标路线。");
        if(b.Here==null||b.floor!=r.Floor||r.Map?.Signature()!=b.Signature())return Stop("先重新定位当前格。");
        var dest=b.nodes[target];int start=b.nodes.IndexOf(b.Here);
        if(target==start)return Stop("这是当前格。");
        if(dest.col<b.Here.col)return Stop("目标在后方，不能回走。");
        if(dest.type=="未知")return Stop("还没看清目标，不规划路线。");
        var result=new List<Way>();
        string denied="";bool hidden=false;
        var rated=new Dictionary<(int,int),int>();
        int Value(int i,int fee){
            if(!rated.TryGetValue((i,fee),out int v))
                rated[(i,fee)]=v=GardenPlan.Explain(r,b,i,fee).Value;
            return v;
        }
        void Walk(int at,List<int> path,int fee,int score,string reason){
            if(b.nodes[at].col>dest.col)return;
            if(at==target){
                if(reason.Length==0)result.Add(new(path.ToArray(),fee,score));
                else if(reason=="未知")hidden=true;
                else if(denied==""||reason.Contains("不足")||reason.Contains("预留"))denied=reason;
                return;
            }
            foreach(var edge in b.edges){
                bool vertical=GardenPlan.Side(b,edge[0],edge[1]);
                if(vertical?at!=start||!edge.Contains(at):at!=edge[0])continue;
                int next=edge[0]+edge[1]-at;
                string guard=reason;int cost=vertical?3:fee;
                if(vertical&&(!GardenMap.Has(b.Garden.Paid,at,next)||!GardenPlan.Affordable(r,b)))
                    guard=GardenPlan.Cost(r,b,at,next);
                if(b.nodes[next].type=="未知"||b.Garden.Weak.Contains(next))guard="未知";
                int value=guard.Length>0?0:Value(next,cost);
                if(value<=0&&guard=="" )continue;
                path.Add(next);
                Walk(next,path,cost,score+(next==target?0:value*(path.Count==2?3:1)),guard);
                path.RemoveAt(path.Count-1);
            }
        }
        Walk(start,new(){start},0,0,"");
        if(result.Count==0){
            if(GardenTransfer.Quote(r,b,target) is {} later)
                return Stop("后段待核  ·  "+later.Caption) with{Estimate=later};
            return Stop(denied!=""?denied+"，暂不标线。":hidden?"途中有未确认格，先看清再走。":"图上未见完整通路。需要再次纵移时，先核对新价签。");
        }
        return new(result.OrderBy(v=>v.Fee).ThenByDescending(v=>v.Rank).ThenBy(v=>v.Codes(b),StringComparer.Ordinal).ToArray(),"");
    }
}
public sealed partial class Shell
{
    Board? tracedBoard;int tracedGoal=-1;int[]? tracedWay;
    int RouteIndex(Board b,int goal,GardenReach.Result paths){
        if(b!=tracedBoard||goal!=tracedGoal||tracedWay==null)return 0;
        return Math.Max(0,Array.FindIndex(paths.Routes,q=>q.Nodes.SequenceEqual(tracedWay)));
    }
    void SelectGardenNode(int index,bool game){
        ResetLight();tracedBoard=null;tracedGoal=-1;tracedWay=null;gardenNode=index;GardenDraw(game);
    }
    FrameworkElement GardenEstimate(Board b,GardenTransfer quote){
        var tag=WrapText("后段待核    /    "+quote.Caption,13,Amber);
        var path=WrapText(quote.Codes(b),14,Skin.Light,M(0,4));path.Name="FutureRoute";
        var cost=WrapText(quote.Budget(),13,quote.Funded?Skin.Second:Amber,M(0,4));cost.Name="FutureBudget";
        var need=WrapText(quote.Caution(b),12,Sub,M(0,4));need.Name="FutureCheck";
        return MarginOf(GardenFrame(V(tag,path,cost,need),10,Skin.Tile),M(0,7));
    }
    void GardenTraceCard(StackPanel side,Board b,int goal,bool game){
        var menu=GardenReach.Find(run,b,goal);
        int k=RouteIndex(b,goal,menu);
        if(menu.At(k) is not {} q){
            if(menu.Estimate is {} preview){
                side.Children.Add(GardenEstimate(b,preview));
            }else side.Children.Add(WrapText(menu.Why,13,Amber,M(0,5)));
            return;
        }
        var codes=T(q.Codes(b),15,Skin.Accent,true);codes.Name="ReachPath";
        if(menu.Routes.Length>1){
            int next=(k+1)%menu.Routes.Length;
            var cycle=V2.Pill($"换线  {k+1}/{menu.Routes.Length}",()=>{
                if(gardenNode!=goal||run.Done||run.Floor!=b.floor||run.Map?.Signature()!=b.Signature())return;
                tracedBoard=b;tracedGoal=goal;tracedWay=menu.Routes[next].Nodes;GardenDraw(game);
            },false,true,29,6);
            cycle.Name="CyclePath";
            side.Children.Add(MarginOf(Pair(codes,cycle),M(0,6)));
        }else side.Children.Add(MarginOf(codes,M(0,7)));
        side.Children.Add(WrapText(q.Cost(run),13,Skin.Second,M(0,5)));
        if(q.Nodes.Length>2){
            var via=q.Nodes.Skip(1).Take(q.Nodes.Length-2);
            side.Children.Add(WrapText("先经 "+string.Join("、",via.Select(i=>GardenData.At(b,i)))+"。每步走完再核地图。",12,Sub,M(0,4)));
        }
    }
}
