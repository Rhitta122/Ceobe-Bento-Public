using System.Security.Cryptography;

namespace Tide;

// Replay data has no path, filename, OCR transcript, image, inventory or live run id.
// Persist the approved pairs only. Revalidate them on load before promoting to observations.
internal static partial class ReplayImport {
    internal const string Key="sami.replay.v1", Source="录像 · 已复核";
    internal record View(int Tick,int Floor,List<Spot> Nodes,List<int[]> Edges){
        public Board ToBoard()=>new(){time=DateTime.UnixEpoch.AddSeconds(Tick),ok=true,auto=true,observed=true,
            template="sami",source=Source,floor=Floor,nodes=Nodes,edges=Edges};
        public static View From(int tick,Board b)=>new(tick,b.floor,b.nodes.Select(s=>new Spot{
            row=s.row,col=s.col,x=s.x,y=s.y,type=s.type}).ToList(),b.edges);
        // Deliberately omit timestamps, gold and pixel jitter. Renaming or re-encoding
        // a recording must not turn it into an independent vote.
        public string Shape()=>Floor+"|"+string.Join("/",Nodes.Select(n=>$"{n.col},{n.row},{n.type}"));
    }
    internal record Pairing(View Before,View After){
        public string Shape()=>Before.Shape()+">"+After.Shape();
        public string[] Labels()=>Reveals(Before.ToBoard(),After.ToBoard()).ToArray();
    }
    internal record Clip(string Key,DateTime Added,List<Pairing> Pairs){
        // Property initializers keep v0.6 single-frame-per-second rows readable.
        public int Fps{get;init;}=1;
        public string SourceHash{get;init;}="";
        public int Segment{get;init;}
    }
    internal static bool Digest(string? s)=>s is {Length:64}&&s.All(Uri.IsHexDigit);
    internal static bool Usable(Board? b)=>b!=null&&b.ok&&b.auto&&!b.rewrite&&b.template=="sami"&&b.floor is >=1 and <8&&
        b.nodes is {Count:>=3 and <=60}&&b.edges is {Count:<=180}&&b.Valid()&&b.nodes.All(n=>!n.manual&&
            n.row is >=0 and <60&&n.col is >=0 and <60&&n.type!="未知"&&(Catalog.IceNodes.Contains(n.type)||
            Catalog.Stages.Any(s=>s.name==n.type&&SamiMemory.InRegion(s,b.floor))));
    internal record Reveal(int BeforeIndex,int AfterIndex,string Hidden,string Answer,bool Priority);
    internal static IEnumerable<Reveal> Matches(Board first,Board next){
        if(first.floor!=next.floor)yield break;
        var pool=SamiMemory.Pool(first.floor);
        for(int i=0;i<first.nodes.Count;i++){
            var n=first.nodes[i];
            if(!SamiMemory.Hidden(n.type))continue;
            int j=SamiMemory.Align(first,i,next);
            if(j<0)continue;
            string label=next.nodes[j].type;
            // Keep the hidden candidate alive until the actual stage name appears.
            if(!SamiMemory.Generic(label)&&SamiMemory.CanReveal(n.type,label,pool))
                yield return new(i,j,n.type,label,n.type==KeyNodes.Mystery&&KeyNodes.Important(label));
        }
    }
    static IEnumerable<string> Reveals(Board first,Board next){
        foreach(var item in Matches(first,next)){
            var n=first.nodes[item.BeforeIndex];
            yield return $"第 {n.col+1} 列 {n.row+1} 行　{item.Hidden} → {item.Answer}";
        }
    }
    internal static string Fingerprint(IEnumerable<Pairing> pairs){
        var text=string.Join("\n",pairs.Select(p=>p.Shape()).Distinct().OrderBy(x=>x,StringComparer.Ordinal));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
    // A fresh collector per clip prevents matching across files. A missing map
    // breaks frame stability but not the search for a later reveal after a battle.
    internal sealed class Collector {
        Board? prev;
        readonly List<View> pending=new();
        readonly HashSet<string> found=new();
        readonly IceChange.Trail trail=new();
        readonly IceChange.Patrol patrol=new();
        int suspect;
        readonly int maximumGap,rate;
        public Collector(int fps=1){rate=Math.Max(1,fps);maximumGap=900*rate;}
        public readonly List<Pairing> Pairs=new();
        public void Barrier(){prev=null;pending.Clear();trail.Clear();patrol.Clear();suspect=0;}
        public void Add(int tick,Board? b){
            // A suspect banner blocks the whole visible context on both sides of
            // it. It cannot blacklist all later clean views of the same floor.
            if(b!=null&&(b.rewrite||pending.Any(p=>p.Floor!=b.floor)))Barrier();
            if(b==null||b.source!="可见节点"||!Usable(b)){
                prev=null;return;
            }
            var old=prev;prev=b;
            if(suspect!=b.floor)suspect=0;
            if(patrol.Observe(b,1000L*tick/rate)){
                pending.Clear();suspect=b.floor;return;
            }
            if(!SamiMemory.SameView(old,b))return;
            if(suspect!=0)return;
            if(trail.Add(b,1000L*tick/rate)){
                pending.Clear();suspect=b.floor;return;
            }
            var current=View.From(tick,b);
            pending.RemoveAll(p=>p.Floor!=b.floor||tick-p.Tick>maximumGap);
            for(int i=pending.Count-1;i>=0;i--){
                var p=pending[i];
                var pair=new Pairing(p,current);
                if(!pair.Labels().Any())continue;
                if(found.Add(pair.Shape()))Pairs.Add(pair);
                pending.RemoveAt(i);
                // Keep one nearest matching hidden view for this reveal, even if
                // the map was shifted multiple times while the node was hidden.
                pending.RemoveAll(x=>Reveals(x.ToBoard(),b).Any());
                break;
            }
            if(!b.nodes.Any(s=>SamiMemory.Hidden(s.type)))return;
            pending.RemoveAll(p=>p.Shape()==current.Shape());
            pending.Add(current);
            if(pending.Count>24)pending.RemoveAt(0);
        }
    }
    internal static List<Clip> Read(string json){
        if(string.IsNullOrWhiteSpace(json))return new();
        var clips=JsonSerializer.Deserialize<List<Clip>>(json)??throw new InvalidDataException();
        var ids=new HashSet<string>();
        var sources=new HashSet<(string,int)>();
        foreach(var c in clips){
            if(c==null||!Digest(c.Key)||!ids.Add(c.Key)||c.Fps is <1 or >8||
               (c.SourceHash==""?c.Segment!=0||c.Fps!=1:
                    !Digest(c.SourceHash)||c.Segment<1||!sources.Add((c.SourceHash.ToUpperInvariant(),c.Segment)))||
               c.Pairs==null||c.Pairs.Count==0)throw new InvalidDataException();
            foreach(var p in c.Pairs)
                if(p?.Before==null||p.After==null||p.Before.Tick<1||p.After.Tick<=p.Before.Tick||
                   p.After.Tick-p.Before.Tick>900*c.Fps||!Usable(p.Before.ToBoard())||!Usable(p.After.ToBoard())||
                   p.Labels().Length==0)throw new InvalidDataException();
        }
        return clips;
    }
    internal static List<Run> History(List<Clip> clips)=>clips.Select(c=>{
        var r=new Run{Id=-1-Convert.ToInt64(c.Key[..15],16),At=c.Added,Done=true};
        foreach(var v in c.Pairs.SelectMany(p=>new[]{p.Before,p.After}).OrderBy(v=>v.Tick).DistinctBy(v=>v.Tick)){
            var b=v.ToBoard();
            b.time=DateTime.UnixEpoch.AddTicks((v.Tick-1)*TimeSpan.TicksPerSecond/c.Fps);
            r.Floor=b.floor;r.Steps.Add(new Step(b.time,Source,b.floor,"",b));
        }
        return r;
    }).ToList();

    // No journal, user files, or active client needed. Run with Catalog.Set(true).
    internal static void Check(){
        Board Map(string name,double dx=0)=>new(){template="sami",auto=true,ok=true,source="可见节点",
            gold=41,floor=1,nodes=new(){
                new(){x=.15+dx,y=.41,type="诡意行商"},
                new(){x=.40+dx,y=.33,col=1,type="作战"},
                new(){x=.40+dx,y=.50,col=1,row=1,type=name},
                new(){x=.65+dx,y=.58,col=2,type="紧急作战"}
            },edges=new(){new[]{0,1},new[]{1,2},new[]{2,3}}};
        static Collector Feed(params Board?[] list){
            var c=new Collector();int i=0;foreach(var b in list)c.Add(++i,b);return c;
        }
        var a=Map("诡秘的预感");var b=Map("不期而遇",.08);
        var pairs=Feed(a,a,null,b,b,b).Pairs;
        if(pairs.Count!=1||Feed(a,null,a,b,b).Pairs.Any()||Feed(a,a,b).Pairs.Any()||Feed(b,b,a,a).Pairs.Any())
            throw new InvalidDataException("录像连帧与揭晓次序检查失败");
        var id=Fingerprint(pairs);
        var stored=JsonSerializer.Serialize(new[]{new Clip(id,DateTime.Now,pairs)});
        var r=History(Read(stored)).Single();
        if(r.Id>=0||r.Steps.Count!=2||r.Map?.gold!=null||r.Map?.edges.Count!=3||r.Map?.source!=Source||
           r.Map?.observed!=true||id!=Fingerprint(Feed(a,a,a,b,b).Pairs))
            throw new InvalidDataException("录像来源隔离、持久化或去重检查失败");
        var other=Map("作战");other.floor=2;
        if(Feed(a,a,other,other).Pairs.Any()||Feed(a,a,Map("作战"),Map("作战")).Pairs.Any())
            throw new InvalidDataException("录像跨区或类别检查失败");
        var fog=Map("凶戾的预感");var generic=Map("作战");var actual=Map("苔手");
        if(Feed(fog,fog,generic,generic).Pairs.Any()||
            !Feed(fog,fog,generic,generic,actual,actual).Pairs.Single().Labels().Single().Contains("苔手"))
            throw new InvalidDataException("作战类别不能视为具体关名");
        b.rewrite=true;
        if(Feed(a,a,b,b).Pairs.Any())throw new InvalidDataException("密文检查失败");
        var dirty=Map("失与得");dirty.rewrite=true;b.rewrite=false;
        if(Feed(a,a,dirty,b,b).Pairs.Any()||Feed(a,a,dirty,a,a,b,b).Pairs.Count!=1||
            Feed(a,a,other,b,b).Pairs.Any())throw new InvalidDataException("录像跨密文或区域边界复用");
        a.source="路线示例";
        if(Feed(a,a,b,b).Pairs.Any())throw new InvalidDataException("示例隔离检查失败");
    }
}
