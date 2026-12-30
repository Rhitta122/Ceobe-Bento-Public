namespace Tide;

// Coordinates are in viewport widths, relative to the stationary end of a sweep.
// No bitmaps or inferred labels are stored. This is intentionally not a Board.
public sealed record PanStrip(Spot[] Nodes,int[][] Lines,int Frames);

internal sealed class FloorUnion {
    readonly Board original;
    readonly Board world;
    readonly List<int> seen=new();
    readonly Dictionary<(int,int),int> lines=new();
    int contributions=1;
    static (int,int) Pair(int a,int b)=>a<b?(a,b):(b,a);
    static Spot Move(Spot n,double dx,bool keep=false)=>new(){
        type=n.type,x=n.x+dx,y=n.y,current=keep&&n.current,row=n.row,col=n.col
    };
    internal FloorUnion(Board b){
        original=b;
        world=new(){template="sami",floor=b.floor,ok=true,time=b.time,source="本层回看"};
        world.nodes.AddRange(b.nodes.Select(n=>Move(n,0,true)));
        seen.AddRange(Enumerable.Repeat(2,b.nodes.Count));
        foreach(var e in b.edges)lines[Pair(e[0],e[1])]=2;
    }
    internal static bool NearInTime(Board a,Board b)=>a.floor==b.floor&&
        (a.floor!=8||Math.Abs((a.time-b.time).TotalSeconds)<=45);
    static bool Known(string t)=>t is not ("" or "未知" or "未明")&&!SamiMemory.Hidden(t);
    static bool Same(Spot n,Spot p,double dx)=>Math.Abs(n.x-p.x-dx)<.022&&Math.Abs(n.y-p.y)<.020;
    // Names are one source of evidence. Repeated fog captions also require a
    // distinctive junction, vertical connector or non-parallel routes across columns.
    internal static double? Align(Board now,Board old,bool rolling=false){
        if(!NearInTime(now,old))return null;
        var candidates=new List<double>();
        foreach(var n in now.nodes)
        foreach(var p in old.nodes){
            if(n.type!=p.type||Math.Abs(n.y-p.y)>=.020)continue;
            double dx=n.x-p.x;
            if(Math.Abs(dx)>(rolling?.62:.86)||candidates.Any(v=>Math.Abs(v-dx)<.008))continue;
            candidates.Add(dx);
        }
        var edges=now.edges.Select(e=>Pair(e[0],e[1])).ToHashSet();
        double? result=null;
        foreach(var dx in candidates){
            var ids=new Dictionary<int,int>();
            bool reject=false;
            for(int j=0;j<old.nodes.Count;j++){
                var p=old.nodes[j];int m=now.nodes.FindIndex(n=>Same(n,p,dx));
                if(m<0)continue;
                if(p.type!=now.nodes[m].type||ids.ContainsValue(m)||
                   now.nodes.FindLastIndex(n=>Same(n,p,dx))!=m){reject=true;break;}
                ids.Add(j,m);
            }
            if(reject||ids.Count<2)continue;
            var matched=ids.Values.Select(i=>now.nodes[i]).ToArray();
            bool column=matched.Max(n=>n.x)-matched.Min(n=>n.x)<.095;
            if(column){
                // A shared *complete* border must have a unique vertical
                // fingerprint on both sides. Never align a lone trailing icon.
                if(ids.Count<2||matched.Select(n=>n.type).Distinct().Count()<2)continue;
                var a=matched[0];var b=old.nodes[ids.Keys.First()];
                bool Complete(Board m,Spot p)=>m.nodes.Count(q=>Math.Abs(q.x-p.x)<.07)==ids.Count;
                if(!Complete(now,a)||!Complete(old,b))continue;
                if(!(rolling&&Math.Abs(dx)<.145)){
                    bool Edge(Board m,Spot p,bool first)=>m.nodes.All(q=>first?q.x>=p.x-.07:q.x<=p.x+.07);
                    if(!(Edge(now,a,true)&&Edge(old,b,false)||Edge(now,a,false)&&Edge(old,b,true)))continue;
                    if(ids.Count<3||!matched.Any(n=>Known(n.type)))continue;
                }
            }
            var common=old.edges.Where(e=>e.All(ids.ContainsKey)).Select(e=>Pair(ids[e[0]],ids[e[1]])).ToArray();
            if(common.Length==0||common.Any(e=>!edges.Contains(e))||
               common.Length!=edges.Count(e=>ids.ContainsValue(e.Item1)&&ids.ContainsValue(e.Item2)))continue;
            var known=matched.Where(n=>Known(n.type)).ToArray();
            bool names=known.Select(n=>n.type).Distinct().Count()>=2&&known.Max(n=>n.x)-known.Min(n=>n.x)>.09;
            // During a slow pan two adjacent parallel lanes can have identical
            // fog. Only accept small, one-to-one motion with the same internal roads.
            bool track=rolling&&Math.Abs(dx)<.145&&ids.Count>=4&&common.Length>=2&&
                ids.Count==Math.Min(now.nodes.Count,old.nodes.Count)&&
                common.SelectMany(q=>new[]{q.Item1,q.Item2}).Distinct().Count()>=4;
            if(column&&common.Length>0||track)names=true;
            if(ids.Count==2&&!column){
                if(!names||matched.Any(n=>now.nodes.Count(u=>u.type==n.type)!=1||
                    old.nodes.Count(u=>u.type==n.type)!=1))continue;
            }else if(!column&&common.Length<2)continue;
            if(!names){
                bool branch=common.GroupBy(e=>e.Item1).Any(g=>g.Count()>1)||common.GroupBy(e=>e.Item2).Any(g=>g.Count()>1);
                bool vertical=common.Any(e=>Math.Abs(now.nodes[e.Item1].x-now.nodes[e.Item2].x)<.07);
                bool slope=common.Any(e=>Math.Abs(now.nodes[e.Item1].y-now.nodes[e.Item2].y)>.055);
                bool across=common.Any(e=>Math.Abs(now.nodes[e.Item1].x-now.nodes[e.Item2].x)>.095);
                if(!across||(!branch&&!vertical&&!(slope&&common.Length>=3)))continue;
            }
            double mean=ids.Average(t=>now.nodes[t.Value].x-old.nodes[t.Key].x);
            if(ids.Any(t=>Math.Abs(now.nodes[t.Value].x-old.nodes[t.Key].x-mean)>.016))continue;
            if(result.HasValue&&Math.Abs(result.Value-mean)>.024)return null;
            result=mean;
        }
        return result;
    }
    // An exact interior match may identify one newly named combat. Preserve
    // this observation without rewriting the generic label in the saved strip.
    internal static RecallMaps.View? AfterReveal(Board prior,Board crop){
        if(prior.floor!=crop.floor||crop.floor is <=0 or >=8||crop.nodes.Count<7||crop.edges.Count<6||
           crop.nodes.Count>=prior.nodes.Count||crop.nodes.Min(n=>n.x)>.12)return null;
        var left=crop.nodes.Min(n=>n.x);
        var core=Enumerable.Range(0,crop.nodes.Count).Where(i=>crop.nodes[i].x>left+.10).ToHashSet();
        if(core.Count<6||core.Select(i=>crop.nodes[i].col).Distinct().Count()<2||
           crop.nodes.Where(n=>n.x<=left+.1).Any(n=>n.x>.12))return null;
        var inside=crop.edges.Where(e=>e.All(core.Contains)).ToArray();
        if(inside.Length<5||inside.SelectMany(e=>e).Distinct().Count()!=core.Count||
           inside.Count(e=>Math.Abs(crop.nodes[e[0]].x-crop.nodes[e[1]].x)>.095)<3||
           !inside.Any(e=>Math.Abs(crop.nodes[e[0]].x-crop.nodes[e[1]].x)<.07)||
           !crop.edges.Any(e=>core.Contains(e[0])!=core.Contains(e[1])))return null;
        var stages=Catalog.Stages.Where(s=>s.kind=="普通"&&SamiMemory.InRegion(s,crop.floor))
            .Select(s=>s.name).ToHashSet();
        var names=core.Where(i=>stages.Contains(crop.nodes[i].type)).ToArray();
        if(names.Length!=1||core.Select(i=>crop.nodes[i].type).Where(t=>Known(t)&&t!="作战"&&!stages.Contains(t)).Distinct().Count()<2)
            return null;
        int named=names[0];
        var roads=prior.edges.Select(e=>Pair(e[0],e[1])).ToHashSet();
        RecallMaps.View? result=null;
        foreach(var anchor in prior.nodes.Where(n=>n.type=="作战"&&Math.Abs(n.y-crop.nodes[named].y)<.016)){
            double dx=crop.nodes[named].x-anchor.x;
            var ids=new List<int>();
            for(int i=0;i<crop.nodes.Count;i++){
                var a=crop.nodes[i];
                bool Hit(Spot b)=>Math.Abs(a.x-b.x-dx)<.014&&Math.Abs(a.y-b.y)<.016;
                int k=prior.nodes.FindIndex(Hit);
                if(k<0||k!=prior.nodes.FindLastIndex(Hit)||ids.Contains(k)||
                   prior.nodes[k].type!=(i==named?"作战":a.type))break;
                ids.Add(k);
            }
            if(ids.Count!=crop.nodes.Count||crop.edges.Any(e=>!roads.Contains(Pair(ids[e[0]],ids[e[1]]))))continue;
            var central=core.Select(i=>ids[i]).ToHashSet();
            if(roads.Count(e=>central.Contains(e.Item1)&&central.Contains(e.Item2))!=inside.Length||
               prior.nodes.Where((n,i)=>!central.Contains(i)).Any(n=>n.x+dx>.15&&n.x+dx<.88))continue;
            if(result!=null)return null;
            var points=prior.nodes.Select(p=>Move(p,0)).ToList();
            points[ids[named]].type=crop.nodes[named].type;
            var union=new FloorUnion(crop);
            if(!union.Add(points,prior.edges,dx,2,1))return null;
            result=union.Draw();
        }
        return result;
    }
    // Recenter an already observed panorama on a complete, distinctive crop.
    // Unlike Align, this cannot add even a single previously unseen road.
    internal static double? PlaceInside(Board panorama,Board crop){
        if(panorama.floor!=crop.floor||crop.nodes.Count<4||crop.edges.Count<3||
           crop.nodes.Count>panorama.nodes.Count||crop.nodes.Count>108||
           crop.nodes.Max(n=>n.x)-crop.nodes.Min(n=>n.x)<.18||
           crop.edges.SelectMany(e=>e).Distinct().Count()!=crop.nodes.Count)return null;
        bool Across(int[] e)=>Math.Abs(crop.nodes[e[0]].x-crop.nodes[e[1]].x)>.095;
        if(crop.edges.Count(Across)<2||!crop.edges.Any(e=>!Across(e))&&
           !crop.edges.Where(Across).SelectMany(e=>e).GroupBy(i=>i).Any(g=>g.Count()>1))return null;
        var first=crop.nodes[0];
        var roads=panorama.edges.Select(e=>Pair(e[0],e[1])).ToHashSet();
        double? shift=null;
        foreach(var anchor in panorama.nodes){
            if(first.type!=anchor.type||Math.Abs(first.y-anchor.y)>.012)continue;
            double dx=first.x-anchor.x;
            var ids=new List<int>();
            foreach(var n in crop.nodes){
                bool Hit(Spot p)=>Math.Abs(n.x-p.x-dx)<.014&&Math.Abs(n.y-p.y)<.013;
                int i=panorama.nodes.FindIndex(Hit);
                if(i<0||panorama.nodes[i].type!=n.type||panorama.nodes.FindLastIndex(Hit)!=i||ids.Contains(i))break;
                ids.Add(i);
            }
            if(ids.Count!=crop.nodes.Count)continue;
            var cells=ids.ToHashSet();
            if(roads.Count(e=>cells.Contains(e.Item1)&&cells.Contains(e.Item2))!=crop.edges.Count||
               crop.edges.Any(e=>!roads.Contains(Pair(ids[e[0]],ids[e[1]]))))continue;
            // Do not slide a partial column over a different, richer fork.
            if(panorama.nodes.Where((_,i)=>!cells.Contains(i))
                .Any(n=>crop.nodes.Any(p=>Math.Abs(n.x+dx-p.x)<.07)))continue;
            if(shift!=null)return null;
            shift=crop.nodes.Select((n,i)=>n.x-panorama.nodes[ids[i]].x).Average();
        }
        return shift;
    }
    internal double? Locate(Board other,double from){
        var local=Export();
        if(local==null)return null;
        // Match the saved end of a long traverse, including turns outside the latest viewport.
        var expanded=new Board{floor=world.floor,time=world.time,nodes=local.Nodes.ToList(),edges=local.Lines.ToList()};
        double? found=null;
        foreach(double baseX in expanded.nodes.Select(n=>Math.Floor(n.x)).Distinct()){
            var view=new Board{floor=world.floor,time=world.time,
                nodes=expanded.nodes.Select(n=>Move(n,-baseX)).ToList(),edges=expanded.edges};
            if(Align(view,other) is not double dx)continue;
            double pos=baseX+dx-from;
            if(found.HasValue&&Math.Abs(pos-found.Value)>.024)return null;
            found=pos;
        }
        return found;
    }
    internal bool Include(Board b,double shift,bool confirmed)=>Add(b.nodes,b.edges,shift,confirmed?2:1,1);
    internal void Import(Board b,double shift){
        if(b.sweep is not {Nodes:{Length:>=2 and <=108},Lines:{Length:>0 and <=300},Frames:>=2 and <=80} v||
            v.Nodes.Any(n=>n==null||n.manual||n.current||string.IsNullOrWhiteSpace(n.type)||n.type.Length>65||
                !double.IsFinite(n.x)||!double.IsFinite(n.y)||Math.Abs(n.x)>10||n.y<0||n.y>1)||
            v.Lines.Any(e=>e is not {Length:2}||e[0]==e[1]||e.Any(i=>i<0||i>=v.Nodes.Length))||
            b.nodes.Any(n=>!v.Nodes.Any(p=>Same(p,n,0)&&p.type==n.type)))return;
        Add(v.Nodes,v.Lines,shift,2,v.Frames-1);
    }
    bool Add(IList<Spot> points,IList<int[]> links,double shift,int weight,int extra){
        var ids=new int[points.Count];var fresh=new List<Spot>();var used=new HashSet<int>();
        for(int j=0;j<points.Count;j++){
            var n=points[j];
            int k=world.nodes.FindIndex(p=>Same(p,n,shift));
            if(k<0){
                if(Math.Abs(n.x+shift)>10||fresh.Any(p=>Same(p,n,shift))||
                   world.nodes.Any(p=>Math.Abs(p.x-n.x-shift)<.084&&Math.Abs(p.y-n.y)<.065))return false;
                k=world.nodes.Count+fresh.Count;fresh.Add(Move(n,shift));
            }else if(world.nodes[k].type!=n.type)return false;
            if(!used.Add(k))return false;
            ids[j]=k;
        }
        if(world.nodes.Count+fresh.Count>108)return false;
        world.nodes.AddRange(fresh);seen.AddRange(Enumerable.Repeat(0,fresh.Count));
        foreach(int i in ids)seen[i]+=weight;
        bool growth=fresh.Count>0;
        foreach(var edge in links){
            var key=Pair(ids[edge[0]],ids[edge[1]]);
            growth|=!lines.ContainsKey(key);lines[key]=lines.GetValueOrDefault(key)+weight;
        }
        if(growth)contributions+=extra;
        return true;
    }
    internal PanStrip? Export(){
        var nodes=new List<Spot>();var ids=new int[seen.Count];
        for(int j=0;j<seen.Count;j++)if(seen[j]>=2){
            ids[j]=nodes.Count;nodes.Add(Move(world.nodes[j],0));
        }
        var links=lines.Where(t=>t.Value>=2&&seen[t.Key.Item1]>=2&&seen[t.Key.Item2]>=2)
            .Select(t=>new[]{ids[t.Key.Item1],ids[t.Key.Item2]}).ToArray();
        if(nodes.Count==original.nodes.Count&&links.Length==original.edges.Count)return null;
        int col=-1;double start=double.NegativeInfinity;
        foreach(var n in nodes.OrderBy(n=>n.x)){
            if(n.x-start>.10){col++;start=n.x;}n.col=col;
        }
        foreach(var colGroup in nodes.GroupBy(n=>n.col)){
            int row=0;foreach(var n in colGroup.OrderBy(n=>n.y))n.row=row++;
        }
        return new(nodes.ToArray(),links,Math.Clamp(contributions,2,80));
    }
    internal RecallMaps.View Draw(){
        if(Export() is not {} v)return new(original);
        var raw=new Board{template="sami",floor=world.floor,source=world.source,time=world.time,
            ok=true,nodes=v.Nodes.ToList(),edges=v.Lines.ToList()};
        var chart=new Board{template="sami",floor=raw.floor,source=raw.source,time=raw.time,
            ok=true,edges=raw.edges,nodes=raw.nodes.Select(n=>Move(n,0)).ToList()};
        double left=chart.nodes.Min(n=>n.x)-.145;
        double right=chart.nodes.Max(n=>n.x)+.145;
        double span=Math.Max(1,right-left);
        left=(left+right-span)*.5;
        for(int j=0;j<chart.nodes.Count;j++){
            chart.nodes[j].x=(chart.nodes[j].x-left)/span;
            chart.nodes[j].current=j<original.nodes.Count&&original.nodes[j].current;
        }
        return new(chart,v.Frames,span,.5,raw);
    }
}
