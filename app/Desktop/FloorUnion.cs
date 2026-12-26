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
