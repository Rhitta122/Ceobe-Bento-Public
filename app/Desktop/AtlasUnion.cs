namespace Tide;

// Grid coordinates are relative to the selected window. Never use this extra
// evidence for routing, tolls, resource changes or training.
public sealed record AtlasCell(int Col,int Row,string Type);
public sealed record AtlasTrail(AtlasCell[] Cells,int[][] Edges);

internal sealed class AtlasUnion {
    readonly Board head;
    readonly bool story,garden,sky,sea;
    readonly List<AtlasCell> cells=new();
    readonly Dictionary<(int x,int y),int> at=new();
    readonly List<int> votes=new();
    // Only accepted, earlier observations may clarify a literal unreadable cell.
    // Deliberately separate from alignment, atlas export and route decisions.
    readonly Dictionary<(int,int),string> observed=new();
    readonly Dictionary<(int a,int b),int> lines=new();
    int parts=1;
    static (int,int) Pair(int i,int j)=>i<j?(i,j):(j,i);
    static bool Named(string s)=>s is not ("" or "未明" or "未知" or "待确认");
    internal static bool Fragment(Board b)=>Catalog.Topic=="blackflow"&&b.source=="局部回看"&&!b.auto&&b.ok&&
        b.Garden==null&&b.MindMap==null&&b.template is {Length:>0}&&b.floor is >=0 and <=5&&
        (b.floor!=0||b.template=="zoom-grid")&&b.edges is {Count:>=7 and <300}&&b.nodes is {Count:>=6 and <140}&&
        b.nodes.All(n=>n!=null&&n.x is >=0 and <=1&&n.y is >=0 and <=1&&n.type!=null&&n.col is >=0 and <32&&n.row is >=0 and <16)&&
        b.edges.All(e=>e is {Length:2}&&e.All(k=>k>=0&&k<b.nodes.Count)&&
            Math.Abs(b.nodes[e[0]].col-b.nodes[e[1]].col)+Math.Abs(b.nodes[e[0]].row-b.nodes[e[1]].row)==1)&&
        b.edges.Select(e=>Pair(e[0],e[1])).Distinct().Count()==b.edges.Count;
    internal static bool Accept(Board b){
        bool partial=Fragment(b);
        if(!partial&&(!b.auto||b.source is not ("窗口识别" or "窗口拼接")||b.floor<1||!b.Valid())||b.rewrite||b.inferred is not {Count:0}||
           b.nodes.Any(t=>t.manual||t.type.Length>64)||b.nodes.Count(k=>k.current)>1||
           b.edges.Count==0||b.nodes.Select(n=>(n.col,n.row)).Distinct().Count()!=b.nodes.Count)return false;
        if(Catalog.Sarkaz)return b.MindMap is {Changed:false,ManualMeter:false,CheckedPrices.Count:0,ConfirmedBattles.Count:0,Prompt:""};
        if(Catalog.Sui)return b.Garden is {Notice:false,DeskFit:false};
        return !Catalog.Sami&&b.template!=""&&(b.Here!=null||partial&&b.template=="zoom-grid")&&b.nodes.All(n=>n.row is >=0 and <16&&n.col is >=0 and <32)&&
            b.edges.All(e=>Math.Abs(b.nodes[e[0]].col-b.nodes[e[1]].col)+Math.Abs(b.nodes[e[0]].row-b.nodes[e[1]].row)==1);
    }
    internal static bool Compatible(Board a,Board b){
        if(a.floor!=b.floor||a.template!=b.template)return false;
        if(a.template=="zoom-grid")return Math.Abs((a.time-b.time).TotalSeconds)<=15;
        if(a.MindMap is {} m&&b.MindMap is {} m2)return m.UiMode==m2.UiMode&&
            (a.floor<=5||Math.Abs((a.time-b.time).TotalSeconds)<45);
        if(a.Garden is {} g&&b.Garden is {} g2){
            if(g.Mode!=g2.Mode)return false;
            if(a.floor>8)return a.nodes[g.Origin].col==b.nodes[g2.Origin].col&&Math.Abs((a.time-b.time).TotalSeconds)<=45;
        }
        return true;
    }
    static string Type(Board b,int i){
        if(b.Garden?.Weak.Contains(i)==true)return "未明";
        if(b.MindMap?.Unclear.Contains(i)==true)return "未知";
        return b.nodes[i].type;
    }
    static AtlasCell[] From(Board b)=>b.nodes.Select((n,i)=>new AtlasCell(n.col,n.row,Type(b,i))).ToArray();
    internal AtlasUnion(Board map){
        head=map;story=map.MindMap!=null;garden=map.Garden!=null;sky=garden&&map.floor>8;sea=!story&&!garden;
        Append(From(map),map.edges,0,0,2);
        if(map.MindMap?.Onscreen is {} visible&&visible.Count<map.nodes.Count)parts++;
    }
    // A shared text alone is never a position. Require an unambiguous common
    // subgraph, or a complete distinctive border column in the two lane themes.
    (int dx,int dy)? Offset(Board b){
        if(!Compatible(head,b))return null;
        var src=From(b);
        var shifts=new HashSet<(int,int)>();
        if(sky)shifts.Add((0,0));
        else foreach(var p in cells)foreach(var q in src)
            if((sea||p.Row==q.Row)&&p.Type==q.Type&&Named(p.Type))shifts.Add((p.Col-q.Col,p.Row-q.Row));
        (int,int)? choice=null;
        foreach(var (dx,dy) in shifts){
            int matched=0,known=0,common=0;bool conflict=false;
            var kinds=new HashSet<string>();var ids=new Dictionary<int,int>();var cols=new HashSet<int>();
            for(int k=0;k<src.Length;k++){
                var q=src[k];
                if(!at.TryGetValue((q.Col+dx,q.Row+dy),out int i))continue;
                var p=cells[i];matched++;ids[k]=i;cols.Add(q.Col);
                if(!Named(q.Type)||!Named(p.Type))continue;
                if(p.Type!=q.Type){conflict=true;break;}
                known++;kinds.Add(q.Type);
            }
            if(conflict||matched<2)continue;
            var overlapping=new HashSet<(int,int)>();
            foreach(var e in b.edges){
                if(!ids.TryGetValue(e[0],out int x)||!ids.TryGetValue(e[1],out int y))continue;
                var key=Pair(x,y);overlapping.Add(key);
                if(lines.ContainsKey(key))common++;
            }
            if(sky){if(matched<5||common<3)continue;}
            else if(sea){
                // Blackflow can be panned on both axes. Its disconnected islands
                // may change the local grid origin. Never supply a missing road.
                if(matched<6||known<2||common<5||cols.Count<2)continue;
                if(head.template=="zoom-grid"&&(common<7||ids.Count(kv=>Named(src[kv.Key].Type)&&src[kv.Key].Type!="空节点"&&src[kv.Key].Type==cells[kv.Value].Type)<2))continue;
                if(!overlapping.All(lines.ContainsKey)&&lines.Keys.Any(e=>ids.ContainsValue(e.a)&&ids.ContainsValue(e.b)&&!overlapping.Contains(e)))continue;
                if(kinds.Count<2&&known<4)continue;
            }else{
                if(known<2||overlapping.Count!=common||lines.Keys.Any(e=>ids.ContainsValue(e.a)&&ids.ContainsValue(e.b)&&!overlapping.Contains(e)))continue;
                if(cols.Count==1){
                    int c=cols.Single(),u=c+dx;
                    if(kinds.Count<2||src.Count(q=>q.Col==c)!=matched||cells.Count(p=>p.Col==u)!=matched||
                       !(src.Min(p=>p.Col)==c&&cells.Max(p=>p.Col)==u||src.Max(p=>p.Col)==c&&cells.Min(p=>p.Col)==u))continue;
                }else if(common==0||kinds.Count<2&&(matched<4||common<3||!overlapping.GroupBy(e=>e.Item1).Any(g=>g.Count()>1)&&
                    !overlapping.GroupBy(e=>e.Item2).Any(g=>g.Count()>1)&&!overlapping.Any(e=>cells[e.Item1].Col==cells[e.Item2].Col)))continue;
            }
            if(choice!=null)return null;
            choice=(dx,dy);
        }
        return choice;
    }
    // On a matched Blackflow layout the side area sits beyond an empty
    // column. A later partial view or old imported trail cannot fill the gap.
    bool CrossesGap(AtlasCell[] src,int dx){
        if(!sea||head.floor<3||head.template=="zoom-grid")return false;
        var layout=Catalog.Maps.FirstOrDefault(m=>m.id==head.template&&m.floor==head.floor);
        if(layout==null)return false;
        var a=cells.Select(k=>k.Col).ToHashSet();
        var b=src.Select(k=>k.Col+dx).ToHashSet();
        bool Cross(HashSet<int> visible,HashSet<int> other){
            if(visible.Count==0)return false;
            int left=visible.Min();
            foreach(int width in new[]{layout.columns,layout.columns-1}){
                int gap=left+width;
                if(visible.Contains(gap-1)&&!visible.Contains(gap)&&visible.Contains(gap+1)&&other.Contains(gap))return true;
            }
            return false;
        }
        return Cross(a,b)||Cross(b,a);
    }
    bool Append(AtlasCell[] src,IList<int[]> edges,int dx,int dy,int weight){
        if(cells.Count>0&&CrossesGap(src,dx))return false;
        var ids=new int[src.Length];var added=new List<AtlasCell>();var used=new HashSet<(int,int)>();
        for(int i=0;i<src.Length;i++){
            var q=src[i];int x=q.Col+dx,y=q.Row+dy;
            if(!used.Add((x,y))||x is <-32 or >64||y is <-16 or >32)return false;
            if(at.TryGetValue((x,y),out int j)){
                if(Named(q.Type)&&Named(cells[j].Type)&&cells[j].Type!=q.Type)return false;
                ids[i]=j;
            }else{ids[i]=cells.Count+added.Count;added.Add(new(x,y,q.Type));}
        }
        if(cells.Count+added.Count>(sky?35:sea?139:story?40:70))return false;
        if(added.Count>0){
            int[] cols=cells.Concat(added).Select(t=>t.Col).ToArray();
            if(cols.Max()-cols.Min()>(sky?6:sea?30:story?32:15))return false;
        }
        int before=lines.Count;
        foreach(var item in added){at[(item.Col,item.Row)]=cells.Count;cells.Add(item);votes.Add(0);}
        foreach(int i in ids)votes[i]+=weight;
        foreach(var e in edges){
            var key=Pair(ids[e[0]],ids[e[1]]);
            lines[key]=lines.GetValueOrDefault(key)+weight;
        }
        if(before>0&&(added.Count!=0||lines.Count!=before))parts++;
        return true;
    }
    internal bool Include(Board b,bool steady=true){
        if(Offset(b) is not {} d||!Append(From(b),b.edges,d.dx,d.dy,steady?2:1))return false;
        if(steady&&sea&&b.time<=head.time&&(head.time-b.time).TotalSeconds<=15&&Accept(b)){
            foreach(var n in b.nodes){
                var key=(n.col+d.dx,n.row+d.dy);
                if(!Named(n.type)||cells[at[key]].Type!="未知")continue;
                observed[key]=observed.TryGetValue(key,out var prior)&&prior!=n.type?"":n.type;
            }
        }
        if(steady)Import(b,d.dx,d.dy);
        return true;
    }
    internal void Import(Board b,int dx=0,int dy=0){
        if(b.atlas is not {Cells:{Length:>=2 and <140},Edges:{Length:>0 and <=300}} saved)return;
        var p=saved.Cells;
        if(p.Any(v=>v==null||v.Type==null||v.Type.Length is 0 or >64||v.Col is <-32 or >64||v.Row is <-16 or >32||
            !sea&&(v.Row<0||v.Row>(sky?4:6))||sky&&(v.Col is <0 or >6))||
           p.Length<b.nodes.Count||!From(b).SequenceEqual(p.Take(b.nodes.Count))||
           saved.Edges.Any(e=>e is not {Length:2}||e[0]==e[1]||e.Any(i=>i<0||i>=p.Length)))return;
        foreach(var e in saved.Edges){
            var x=p[e[0]];var y=p[e[1]];int w=Math.Abs(x.Col-y.Col),h=Math.Abs(x.Row-y.Row);
            if(sea||sky?w+h!=1:w==0?h!=2:w!=1)return;
        }
        Append(p,saved.Edges,dx,dy,2);
    }
    internal AtlasTrail? Export(){
        var result=new List<AtlasCell>();var indices=new int[cells.Count];
        for(int j=0;j<cells.Count;j++)if(votes[j]>=2){indices[j]=result.Count;result.Add(cells[j]);}
        var roads=lines.Where(p=>p.Value>=2&&votes[p.Key.a]>=2&&votes[p.Key.b]>=2)
            .Select(p=>new[]{indices[p.Key.a],indices[p.Key.b]}).ToArray();
        if(result.Count==head.nodes.Count&&roads.Length==head.edges.Count)return null;
        return new(result.ToArray(),roads);
    }
    internal static Board Single(Board b){
        if(b.MindMap?.Onscreen is not {Count:>0} ids||ids.Count>=b.nodes.Count||
           !ids.SequenceEqual(Enumerable.Range(0,ids.Count))||!Accept(b))return b;
        var single=SarkazMemory.Copy(b);var m=single.MindMap!;int limit=ids.Count;
        single.nodes=single.nodes.Take(limit).ToList();
        int x0=single.nodes.Min(p=>p.col);
        foreach(var p in single.nodes)p.col-=x0;
        single.edges.RemoveAll(e=>e.Any(i=>i>=limit));
        foreach(var list in new[]{m.Truths,m.Visited,m.Prices,m.Unclear})list.RemoveAll(i=>i>=limit);
        m.Refreshes=m.Refreshes.Where(x=>x.Key<limit).ToDictionary(x=>x.Key,x=>x.Value);
        if(m.Selected>=limit)m.Selected=-1;
        m.Onscreen=null;single.atlas=null;
        return single;
    }
    internal RecallMaps.View Draw(){
        var extra=Export();
        if(extra==null&&(parts<2||head.MindMap?.Onscreen==null)&&!observed.Values.Any(Named))return new(head);
        var map=SarkazMemory.Copy(head);
        map.atlas=null;
        if(extra!=null){
            for(int i=map.nodes.Count;i<extra.Cells.Length;i++){
                var p=extra.Cells[i];
                map.nodes.Add(new Spot{row=p.Row,col=p.Col,type=p.Type});
            }
            map.edges=extra.Edges.ToList();
        }
        if(sea&&observed.Count!=0)
            foreach(var n in map.nodes)
                if(n.type=="未知"&&observed.TryGetValue((n.col,n.row),out string? name)&&Named(name))n.type=name;
        if(extra!=null){
            int x0=sky?0:map.nodes.Min(p=>p.col),y0=sea?map.nodes.Min(p=>p.row):0;
            int nx=map.nodes.Max(p=>p.col)-x0+1,ny=map.nodes.Max(p=>p.row)-y0+1;
            foreach(var n in map.nodes){
                n.col-=x0;n.row-=y0;
                n.x=(n.col+.5)/nx;n.y=(n.row+.5)/ny;
            }
            if(garden&&!sky)foreach(var e in map.edges)if(map.nodes[e[0]].col>map.nodes[e[1]].col)(e[0],e[1])=(e[1],e[0]);
        }
        // Old snapshots contribute geometry and visible symbols only. No inherited money, inferred tags or additional positions.
        if(map.Garden!=null)map.Garden.Forecast=Array.Empty<GardenGuess>();
        int columns=map.nodes.Max(p=>p.col)+1;
        double span=sky?1:garden?1+Math.Max(0,columns-3)*.31:story?Math.Max(1,columns/4.5):Math.Max(1,columns/10d);
        return new(map,Math.Max(2,parts),span);
    }
}
