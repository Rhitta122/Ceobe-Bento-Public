namespace Tide;

// A short, run-local buffer of unprojected observations. Keep rolling evidence
// across confirmed viewport changes. This class can only add a review overlay.
internal sealed class StoryRibbon {
    readonly List<Board> raw=new();
    public void Reset()=>raw.Clear();

    static bool Usable(Board b){
        if(b.template!="sarkaz"||b.floor is <1 or >5||b.MindMap is not
           {Captured:true,Changed:false,ManualMeter:false,Meter.Complete:true,
            Prompt:"",CheckedPrices.Count:0,ConfirmedBattles.Count:0} m||
           b.nodes.Where((n,i)=>!m.Unclear.Contains(i)&&n.type is not ("" or "未明" or "未知" or "待确认"))
                  .Select(n=>n.type).Distinct().Take(2).Count()<2)return false;
        var cols=b.nodes.GroupBy(n=>n.col).OrderBy(g=>g.Key).ToArray();
        if(cols.Length<2||cols[^1].Key-cols[0].Key+1!=cols.Length)return false;
        foreach(var c in cols){
            int n=c.Count();
            if(n>4||!c.Select(p=>p.row).OrderBy(i=>i).SequenceEqual(Enumerable.Range(0,n).Select(i=>4-n+2*i)))return false;
        }
        return true;
    }
    public void Observe(Board b){
        if(!Catalog.Sarkaz)return;
        if(b.MindMap is not {Captured:true,Onscreen:null,Meter.Complete:true} m||b.floor>5){
            Reset();return;
        }
        if(raw.Count!=0){
            var p=raw[^1];var dt=(b.time-p.time).TotalMilliseconds;
            if(!AtlasUnion.Compatible(p,b)||p.MindMap!.Meter!=m.Meter||dt<0||dt>2500)Reset();
            else if(dt==0)return;
        }
        if(!Usable(b))return;
        raw.RemoveAll(p=>(b.time-p.time).TotalSeconds>21);
        bool Same(Board p)=>SarkazMemory.Steady(p,b);
        if(raw.Count>=2&&Same(raw[^1])&&Same(raw[^2]))raw[^1]=b;
        else raw.Add(b);
        if(raw.Count>72)raw.RemoveAt(0);
    }
    // A vertical toll can blink out for one stationary view. If that
    // newer window is already aligned, the immediately preceding view
    // can corroborate its exact subset. Never restore the disputed edge.
    static bool Plain(Board b)=>b is {source:"窗口识别",auto:true,observed:false,rewrite:false,
        storyBreak:false,atlas:null,gold:null,savedGold:null,resources.Count:0,meters:null,
        MindMap:{UiMode:>0,Selected:<0,Onscreen:null,Unclear.Count:0,Prices.Count:0,Caption:"",
                 Refreshes.Count:0,Visited.Count:0,Truths.Count:0,FirstKnown:false,FirstUsed:false}}&&
        b.Here==null&&b.nodes.Count>=6&&b.nodes.All(n=>!n.manual&&SarkazData.Key(n.type)>0);
    static Board? CommonStrip(Board prior,Board before,Board after){
        if(before.edges.Count!=after.edges.Count+1||before.nodes.Count!=after.nodes.Count||
           (after.time-before.time).TotalMilliseconds is <50 or >1050||
           (before.time-prior.time).TotalMilliseconds is <50 or >1050||
           !AtlasUnion.Compatible(prior,before)||prior.Signature()!=before.Signature()||
           !AtlasUnion.Compatible(before,after)||before.MindMap!.Meter!=after.MindMap!.Meter)return null;
        if(!Plain(prior)||!Plain(before)||!Plain(after))return null;
        double pan=prior.nodes[0].x-before.nodes[0].x;
        if(Math.Abs(pan)>.2||prior.nodes.Zip(before.nodes).Any(t=>
            Math.Abs(t.First.x-t.Second.x-pan)>.012||Math.Abs(t.First.y-t.Second.y)>.012))return null;
        var columns=after.nodes.GroupBy(p=>p.col).ToArray();
        if(columns.Length!=2||columns.Any(g=>g.Select(p=>p.type).Distinct().Count()<2)||
           AtlasUnion.RepeatedStory(after,columns[0].Key)||
           after.edges.Where(e=>after.nodes[e[0]].col!=after.nodes[e[1]].col)
                      .SelectMany(e=>e).Distinct().Count()!=after.nodes.Count)return null;
        var common=after.edges.Select(e=>(e[0],e[1])).ToHashSet();
        var extra=before.edges.Where(e=>!common.Contains((e[0],e[1]))).ToArray();
        if(extra.Length!=1)return null;
        var a=before.nodes[extra[0][0]];var b=before.nodes[extra[0][1]];
        if(a.col!=b.col||Math.Abs(a.row-b.row)!=2)return null;
        var trim=SarkazMemory.Copy(before);
        trim.edges.RemoveAll(e=>!common.Contains((e[0],e[1])));
        return SarkazMemory.Steady(trim,after)?trim:null;
    }
    public void Finish(Board head){
        if(raw.Count<3||!Usable(head)||head.time!=raw[^1].time||
           head.MindMap!.Meter!=raw[^1].MindMap!.Meter||!AtlasUnion.Compatible(head,raw[^1]))return;
        // Revisit a skipped overlap only after a later frame has supplied the
        // missing context. Each raw frame scores once, never the stitched copy.
        var u=new AtlasUnion(head);
        bool[] seen=new bool[raw.Count];
        bool? clear=null;
        bool SafeTail()=>!head.storyBreak&&head.MindMap!.Onscreen==null&&head.Here==null&&
            raw.All(Plain)&&raw.Zip(raw.Skip(1)).All(t=>
                (t.Second.time-t.First.time).TotalMilliseconds is >=50 and <=1050);
        int total=0;
        (int col,int row)? marker=head.Here is {} h?(h.col,h.row):null;
        for(int pass=0;pass<8;pass++){
            int was=total;
            for(int j=raw.Count-1;j>=0;j--){
                if(seen[j])continue;
                if(!u.IncludeStory(raw[j],out int dx)&&
                   (j==0||j+1>=raw.Count||!seen[j+1]||raw[j].edges.Count!=raw[j+1].edges.Count+1||
                    !(clear??=SafeTail())||CommonStrip(raw[j-1],raw[j],raw[j+1]) is not {} trim||
                    !u.IncludeStory(trim,out dx)))continue;
                if(raw[j].Here is {} p){
                    var at=(p.col+dx,p.row);
                    if(marker!=null&&marker.Value!=at)return;
                    marker=at;
                }
                seen[j]=true;total++;
            }
            if(was==total||total==raw.Count)break;
        }
        if(!seen[^1]||total<3||u.Export() is not {} t)return;

        // Never bridge a confirmed contradictory pair or a gap without
        // corroborated roads. Do not shrink an existing rolling observation.
        for(int j=1;j<seen.Length;j++)
            if(!seen[j]&&!seen[j-1]&&SarkazMemory.Steady(raw[j-1],raw[j]))return;
        if(!Extends(t,head))return;
        head.atlas=t;
    }
    // Compare the original, stable windows, never earlier stitched copies.
    // Only the selected journal projection is affected. Markers, prompts and
    // resources are never inferred across a repeated column.
    internal static RecallMaps.View? Reconcile(List<Board> views){
        if(views.Count is <2 or >12)return null;
        var spans=new List<(Board board,AtlasCell[][] columns)>();
        foreach(var z in views){
            if(!Usable(z)||z.storyBreak||z.rewrite||!z.observed||!z.auto||
               z.MindMap is not {Selected:<0,Unclear.Count:0,Prices.Count:0}||
               z.Here!=null||z.nodes.Any(n=>n.manual||n.type is "" or "待确认" or "未知" or "未明"))return null;
            var b=AtlasUnion.Single(z);
            if(b.atlas!=null){b=SarkazMemory.Copy(b);b.atlas=null;}
            if(b.MindMap!.Onscreen!=null||!b.Valid())return null;
            var cols=b.nodes.GroupBy(n=>n.col).OrderBy(c=>c.Key).Select(g=>
                g.OrderBy(n=>n.row).Select(n=>new AtlasCell(0,n.row,n.type)).ToArray()).ToArray();
            if(cols.Length is <2 or >3||b.nodes.Min(p=>p.col)!=0||
               cols.Any(c=>c.Select(p=>p.Type).Distinct().Count()<2))return null;
            spans.Add((b,cols));
        }
        var head=spans[0].board;
        RecallMaps.View Local()=>new(head);
        // Put the newest physical viewport at zero. A valid offset must
        // agree with *every* already placed column and every internal edge.
        bool Fits(int u,int v,int shift){
            var (a,c)=spans[u];var (b,d)=spans[v];
            int left=Math.Max(0,shift),right=Math.Min(c.Length,shift+d.Length);
            if(left>=right)return true;
            for(int p=left;p<right;p++)if(!c[p].SequenceEqual(d[p-shift]))return false;
            HashSet<(int,int)> Roads(Board z,int offset){
                var set=new HashSet<(int,int)>();
                int Index(int index){
                    var p=z.nodes[index];var x=p.col+offset;
                    return x>=left&&x<right?x*8+p.row:-1;
                }
                foreach(var e in z.edges){
                    int m=Index(e[0]),n=Index(e[1]);
                    if(m>=0&&n>=0)set.Add(m<n?(m,n):(n,m));
                }
                return set;
            }
            return Roads(a,0).SetEquals(Roads(b,shift));
        }
        // Two consecutive equal columns can hide a gap. A single shared
        // copy of either one gives no evidence of how many copies there are.
        static bool Repeats(AtlasCell[][] a,AtlasCell[][] b,int dx,bool witnessed){
            int l=Math.Max(0,dx),h=Math.Min(a.Length,dx+b.Length);
            if(h-l!=1)return false;
            static bool Twin(AtlasCell[][] g,int k)=>k>0&&g[k-1].SequenceEqual(g[k])||
                k+1<g.Length&&g[k+1].SequenceEqual(g[k]);
            if(!Twin(a,l)&&!Twin(b,l-dx))return false;
            // A strip built entirely from identical columns cannot
            // distinguish staying put from passing one of the copies.
            static bool Distinct(AtlasCell[][] g)=>g.Any(c=>!g[0].SequenceEqual(c));
            return !witnessed||!Distinct(a)||!Distinct(b);
        }
        // Multiple possible offsets for an older view are harmless only
        // when every complete placement yields exactly the same drawing,
        // relative to the latest window, with exactly the same roads.
        var offsets=new int[spans.Count];int steps=0;
        // Only intervene on an overlap ambiguity. Ordinary panning has
        // additional intermediate frames that a stable journal does not.
        bool Ambiguous(){
            for(int i=0;i<spans.Count;i++){
                var a=spans[i].columns;
                for(int j=0;j<a.Length;j++)for(int k=0;k<j;k++)
                    if(a[j].SequenceEqual(a[k]))return true;
                if(i==0)continue;
                // A mark which vanished and then reappeared might be
                // another copy. Adjacent windows can each look unique.
                foreach(var c in a){
                    if(spans[i-1].columns.Any(x=>x.SequenceEqual(c)))continue;
                    for(int j=0;j<i-1;j++)
                        if(spans[j].columns.Any(x=>x.SequenceEqual(c)))return true;
                }
                int solutions=0;
                for(int d=1-a.Length;d<spans[i-1].columns.Length;d++)
                    if(Fits(i-1,i,d)&&++solutions>1)return true;
            }
            return false;
        }
        if(!Ambiguous())return null;
        AtlasUnion? unique=null;
        HashSet<AtlasCell>? cells=null;
        HashSet<(AtlasCell,AtlasCell)>? roads=null;
        bool Candidate(List<(Board board,AtlasCell[][] columns)> ordered,int[] layout){
            var grid=new AtlasUnion(head);
            for(int i=1;i<ordered.Count;i++)
            {
                bool close=ordered.Count>=3&&(ordered[i-1].board.time-ordered[i].board.time).TotalMilliseconds<=520;
                if(Repeats(ordered[i-1].columns,ordered[i].columns,layout[i]-layout[i-1],close)||
                   !grid.ReplayStory(ordered[i].board,layout[i]))return false;
            }
            if(grid.Export() is not {} result||!Extends(result,head))return false;
            var c=result.Cells;var r=result.Edges.Select(e=>Road(result,e));
            if(unique!=null)return cells!.SetEquals(c)&&roads!.SetEquals(r);
            unique=grid;cells=c.ToHashSet();roads=r.ToHashSet();return true;
        }
        bool Place(int j){
            if(j==spans.Count)return Candidate(spans,offsets);
            for(int dx=1-spans[j].columns.Length;dx<spans[j-1].columns.Length;dx++){
                if(++steps>256)return false;
                offsets[j]=offsets[j-1]+dx;
                int i=j-1;
                while(i>=0&&Fits(i,j,offsets[j]-offsets[i]))i--;
                if(i<0&&!Place(j+1))return false;
            }
            return true;
        }
        if(!Place(1))return Local();
        return unique?.Draw();
    }
    static (AtlasCell,AtlasCell) Road(AtlasTrail g,int[] e){
        var a=g.Cells[e[0]];var d=g.Cells[e[1]];
        return (a.Col,a.Row).CompareTo((d.Col,d.Row))<0?(a,d):(d,a);
    }
    static bool Extends(AtlasTrail t,Board b){
        var roads=t.Edges.Select(e=>Road(t,e)).ToHashSet();
        if(b.atlas is {} old){
            if(t.Cells.Length<=old.Cells.Length&&t.Edges.Length<=old.Edges.Length)return false;
            if(old.Cells.Except(t.Cells).Any()||old.Edges.Any(e=>!roads.Contains(Road(old,e))))return false;
        }
        int min=t.Cells.Min(p=>p.Col),max=t.Cells.Max(p=>p.Col);
        for(int x=min;x<max;x++)
            if(!roads.Any(k=>k.Item1.Col==x&&k.Item2.Col==x+1))return false;
        var linked=t.Edges.SelectMany(e=>e).ToHashSet();
        for(int i=b.nodes.Count;i<t.Cells.Length;i++)if(!linked.Contains(i))return false;
        return true;
    }
}
