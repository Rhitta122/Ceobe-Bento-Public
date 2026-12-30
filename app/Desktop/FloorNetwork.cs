using static Tide.V2;
namespace Tide;
// A time-scoped projection of the observed roads. No neighbours invented
// from proximity or a layout. Fog is a vertex, never an awarded effect.
internal sealed class FloorNetwork {
    readonly Board map;
    readonly List<int>[] links;
    internal readonly int[][] Columns;
    internal readonly int Components;
    internal readonly int ObservedEdges;
    readonly int[] region;
    internal bool SameRegion(int a,int b)=>region[a]==region[b];
    internal FloorNetwork(Board board){
        map=board;
        links=map.nodes.Select(_=>new List<int>()).ToArray();
        Columns=Enumerable.Range(0,links.Length).GroupBy(i=>map.nodes[i].col)
            .OrderBy(g=>g.Key).Select(g=>g.OrderBy(i=>map.nodes[i].y).ToArray()).ToArray();
        var groups=Enumerable.Range(0,links.Length).ToArray();
        int Find(int k){while(groups[k]!=k)k=groups[k];return k;}
        var skip=map.inferred.Select(e=>(e.Min(),e.Max())).ToHashSet();
        var observed=new HashSet<(int,int)>();
        foreach(var edge in map.edges){
            int i=edge[0],j=edge[1];
            if(i==j||skip.Contains((Math.Min(i,j),Math.Max(i,j))))continue;
            observed.Add((Math.Min(i,j),Math.Max(i,j)));
            if(map.nodes[i].col>map.nodes[j].col)(i,j)=(j,i);
            links[i].Add(j);
            bool both=map.nodes[i].col==map.nodes[j].col||
                map.Garden!=null&&map.floor>8||map.Garden==null&&map.MindMap==null&&map.template!="sami";
            if(both)links[j].Add(i);
            groups[Find(i)]=Find(j);
        }
        ObservedEdges=observed.Count;
        region=Enumerable.Range(0,links.Length).Select(Find).ToArray();
        Components=region.Distinct().Count();
    }
    internal int[] Trace(int start,int end){
        if(start<0||end<0||start>=links.Length||end>=links.Length)return Array.Empty<int>();
        var pred=Enumerable.Repeat(-1,links.Length).ToArray();pred[start]=start;
        var q=new Queue<int>();q.Enqueue(start);
        while(q.Count>0){
            int i=q.Dequeue();
            if(i==end){
                var path=new List<int>{i};
                while(i!=start){i=pred[i];path.Add(i);}
                path.Reverse();return path.ToArray();
            }
            foreach(int j in links[i])if(pred[j]<0){pred[j]=i;q.Enqueue(j);}
        }
        return Array.Empty<int>();
    }
}
public sealed partial class Shell {
    // Selection belongs to this one projection only. Never seed a real
    // position, trial balance or training flag from a historical cell.
    UIElement TraceFloor(bool game,RecallCursor cursor,Board map){
        var graph=new FloorNetwork(map);
        var columns=graph.Columns;
        var caption=T("",14,Ink,true);var desc=WrapText("",13,Sub);
        int from=-1,to=-1;
        var cells=new Button[map.nodes.Count];
        var body=H();
        string Name(int i)=>map.nodes[i].type is "" or "未明"?"未知":map.nodes[i].type;
        void Render(){
            var path=graph.Trace(from,to);
            for(int i=0;i<cells.Length;i++){
                int rank=Array.IndexOf(path,i);
                bool hit=rank>=0||from==i||to==i;
                cells[i].Background=C(hit?from==i?Mint:to==i?Amber:Skin.Active:Skin.Tile);
                cells[i].Foreground=C(from==i||to==i?Skin.InkOnAccent:Skin.Light);
                cells[i].Content=(from==i?"起 · ":to==i?"终 · ":rank>=0?(rank+1)+" · ":"")+Name(i);
            }
            caption.Text=from<0?"请点选起点":to<0?"已选 "+Name(from)+"，再点选终点":
                path.Length>0?$"经过 {path.Length} 格  ·  {path.Length-1} 条连线":
                graph.Trace(to,from).Length>0?"已扫路线只能反向连通，试试对调起点和终点":
                graph.SameRegion(from,to)?"按已读方向走不到，请核对起终点和分支":"未找到这两格间的路线，请核对方向和缺口";
            desc.Text=path.Length>0?string.Join("   →   ",path.Select(Name)):
                "只追踪已经看见的道路。连线数不等于行动力消耗，实际通行还需核对资源、机制和节点状态。";
        }
        for(int c=0;c<columns.Length;c++){
            var col=V(T("第 "+(c+1)+" 列",13,Sub,true),Gap(9));col.Margin=M(5,5,5,5);
            foreach(int i in columns[c]){
                var key=RecallPill(Name(i),()=>{
                    if(from<0||to>=0){from=i;to=-1;}else if(i==from)from=-1;else to=i;Render();
                },false,true,39,5);
                key.Width=150;key.Margin=M(0,0,0,6);key.ToolTip=Name(i);
                cells[i]=key;col.Children.Add(key);
            }
            body.Children.Add(col);
        }
        var back=RecallPill("返回合图",()=>{cursor.Trace=false;SetRecall(game,cursor);},true,true,31);
        var clear=RecallPill("重选起点",()=>{from=to=-1;Render();});
        var head=Pair(T($"整层路线   /   已扫 {columns.Length} 列 · {map.nodes.Count} 格 · {graph.ObservedEdges} 线",17,Ink,true),H(clear,back));
        var scroll=new ScrollViewer{Content=body,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Render();
        var state=graph.Components>1?$"分为 {graph.Components} 片，未跨区补线":"仅查已扫区域";
        return Boxed(Area(V(head,Rule(10),Pair(caption,T(state,13,Mint,true)),Gap(12)),scroll,V(Rule(10),desc)),"#FA0D1822",16,16);
    }
}
