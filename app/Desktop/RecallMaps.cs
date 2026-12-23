namespace Tide;

// Read-only projection of the current journal. The combined drawing is never saved,
// used for route scoring, or supplied to the hidden-node learner.
internal static class RecallMaps {
    internal sealed record Frame(Board Map,int StepIndex);
    static bool Readable(Board? b) {
        if(b==null||b.source=="构型预览"||b.nodes is not {Count:>0}||b.edges==null||
           b.nodes.Any(n=>n==null)||b.edges.Any(e=>e==null))return false;
        if(Catalog.Sami?b.template!="sami"||b.MindMap!=null:Catalog.Sui?b.Garden==null:
           Catalog.Sarkaz?b.MindMap==null:b.template is "sami" or "sarkaz" or "sui"||b.Garden!=null||b.MindMap!=null)return false;
        return b.Valid();
    }
    internal static bool Available(Run owner)=>owner.Steps.FindLastIndex(s=>Readable(s.board))>=0;
    internal static Frame[] Frames(Run owner) {
        var result=new List<Frame>();
        for(int i=0;i<owner.Steps.Count;i++){
            var b=owner.Steps[i].board;
            if(b!=null&&Readable(b))result.Add(new(b,i));
        }
        return result.ToArray();
    }
    internal static int Latest(Frame[] frames,int floor)=>Array.FindLastIndex(frames,f=>f.Map.floor==floor);
    internal sealed record View(Board Map,int Count=1,double Span=1,double Focus=.5);
    static bool Eligible(Board b){
        if(b.template!="sami"||!b.auto||b.rewrite||b.source!="窗口 · 可见节点"||
           b.inferred is not {Count:0}||b.nodes.Count is <3 or >48||b.nodes.Any(n=>n.manual)||
           b.nodes.Count(n=>n.current)>1)return false;
        // The same line in both directions is still only one observation.
        var seen=new HashSet<(int,int)>();
        foreach(var e in b.edges){
            if(e[0]==e[1]||!seen.Add((Math.Min(e[0],e[1]),Math.Max(e[0],e[1]))))return false;
        }
        return true;
    }
    static bool Continuous(Run owner,Frame a,Frame b){
        // Skipped preview/invalid maps are a boundary. Ordinary text and battle updates are not.
        if(a.StepIndex>=b.StepIndex)return false;
        for(int i=a.StepIndex+1;i<b.StepIndex;i++){
            var step=owner.Steps[i];
            if(step.board!=null||step.floor>0&&step.floor!=b.Map.floor)return false;
        }
        return true;
    }
    static Spot Copy(Spot n,double shift)=>new(){type=n.type,x=n.x+shift,y=n.y,current=n.current,row=n.row,col=n.col};
    // Accept a unique horizontal displacement only. Matching repeated unknown icons
    // is insufficient. Competing offsets or an edited edge keep the frames apart.
    static double? Offset(Board now,Board prior){
        var choices=new List<double>();
        static bool Named(Spot n)=>n.type is not ("" or "未知" or "未明")&&!SamiMemory.Hidden(n.type);
        foreach(var n in now.nodes.Where(Named))
        foreach(var p in prior.nodes.Where(s=>s.type==n.type&&Math.Abs(n.y-s.y)<.018)){
            double offset=n.x-p.x;
            if(Math.Abs(offset)>.82||choices.Any(x=>Math.Abs(x-offset)<.006))continue;
            var pairs=new Dictionary<int,int>();
            bool conflict=false;
            for(int j=0;j<prior.nodes.Count;j++){
                var q=prior.nodes[j];
                int k=now.nodes.FindIndex(v=>Math.Abs(v.x-q.x-offset)<.019&&Math.Abs(v.y-q.y)<.019);
                if(k<0)continue;
                if(q.type!=now.nodes[k].type||pairs.ContainsValue(k)){conflict=true;break;}
                pairs.Add(j,k);
            }
            if(conflict||pairs.Count<3)continue;
            var known=pairs.Values.Select(i=>now.nodes[i]).Where(Named).ToList();
            if(known.Select(q=>q.type).Distinct().Count()<2||known.Max(q=>q.x)-known.Min(q=>q.x)<.09)continue;
            var common=prior.edges.Where(e=>e.All(pairs.ContainsKey)).ToArray();
            if(common.Length<2||common.Length!=now.edges.Count(e=>e.All(pairs.ContainsValue))||
                common.Any(e=>!now.edges.Any(l=>l.Contains(pairs[e[0]])&&l.Contains(pairs[e[1]]))))continue;
            double dx=pairs.Average(t=>now.nodes[t.Value].x-prior.nodes[t.Key].x);
            if(choices.Any(x=>Math.Abs(x-dx)>.026))return null;
            choices.Add(dx);
        }
        return choices.Count==0?null:choices[0];
    }
    internal static View Project(Run r,Frame[] frames,int index){
        var head=frames[index];var b=head.Map;
        var single=new View(b);
        if(!Catalog.Sami||!Eligible(b)||index==0||r.Ignores(b.floor))return single;
        int cut=IceChange.Cut(r,b.floor,head.StepIndex,b);
        var combined=new Board{ok=true,template="sami",floor=b.floor,source="回看",time=b.time,
            nodes=b.nodes.Select(n=>Copy(n,0)).ToList(),edges=b.edges.Select(e=>e.ToArray()).ToList()};
        int count=1;double shift=0;
        for(int j=index-1;j>=0&&j>=index-24;j--){
            var older=frames[j].Map;
            var newer=frames[j+1].Map;
            if(frames[j].StepIndex<=cut||older.floor!=b.floor||!Continuous(r,frames[j],frames[j+1])||!Eligible(older)||
                Offset(newer,older) is not double dx)break;
            shift+=dx;
            var newNodes=new List<Spot>();
            var positions=new List<int>();
            foreach(var node in older.nodes){
                var copy=Copy(node,shift);copy.current=false;
                int match=combined.nodes.FindIndex(t=>Math.Abs(copy.x-t.x)<.025&&Math.Abs(copy.y-t.y)<.023);
                if(match>=0){
                    if(combined.nodes[match].type!=copy.type||positions.Contains(match))break;
                    positions.Add(match);
                }else{
                    // Never fill an OCR hole inside a more recent section of the map.
                    if(copy.x>=combined.nodes.Min(t=>t.x)-.055&&copy.x<=combined.nodes.Max(t=>t.x)+.055)break;
                    positions.Add(combined.nodes.Count+newNodes.Count);newNodes.Add(copy);
                }
            }
            if(positions.Count!=older.nodes.Count||combined.nodes.Count+newNodes.Count>96)break;
            if(newNodes.Count==0)continue;
            int before=combined.nodes.Count;
            combined.nodes.AddRange(newNodes);
            foreach(var edge in older.edges){
                var line=new[]{positions[edge[0]],positions[edge[1]]};
                if(line.Any(k=>k>=before))combined.edges.Add(line);
            }
            count++;
        }
        if(count==1)return single;
        double left=Math.Min(0,combined.nodes.Min(n=>n.x)-.085);
        double span=Math.Max(1,combined.nodes.Max(n=>n.x)+.085)-left;
        foreach(var n in combined.nodes)n.x=(n.x-left)/span;
        return new(combined,count,span,(.5-left)/span);
    }
}
