using System.Text.Json;
namespace Tide;

// Test-only replay of stored map detections. It exercises the shipping merge, geometry,
// temporal stability check and change boundary. No original frames, journal or online input.
internal static class IceChangeReplay {
    internal record Slice(int t,int f,JsonElement[][] n,JsonElement[][] hit,int[][] edge);
    internal record Batch(int n,string bv,string source,Slice[] frames);
    internal static void Verify(string root,Action<bool,string> test){
        string? file=Environment.GetEnvironmentVariable("TIDE_SHIFT_EVIDENCE");
        if(string.IsNullOrEmpty(file))return;
        var samples=JsonSerializer.Deserialize<Batch[]>(File.ReadAllText(file))!;
        if(samples.Length is <1 or >38||samples.Select(v=>v.bv).Distinct().Count()!=samples.Length)throw new InvalidDataException("稿件重复");
        var result=new List<object>();
        var stages=Enumerable.Range(2,4).ToDictionary(n=>n,SamiMemory.Pool);
        foreach(var v in samples){
            var groups=new List<(int tick,Board b)>();int tick=0;
            foreach(var m in v.frames){
                if(m.t<=tick||m.f is <2 or >5)throw new InvalidDataException("帧时序无效");
                tick=m.t;
                var text=m.n.Select(x=>new Spot{x=x[0].GetDouble(),y=x[1].GetDouble(),type=x[2].GetString()!}).ToList();
                var hit=m.hit.Select(q=>new SamiLattice.Hit(q[0].GetInt32(),q[1].GetInt32(),q[2].GetInt32(),
                    q[3].GetString()!,q[4].GetInt32(),q[5].GetInt32())).ToList();
                SamiLattice.Merge(text,hit,stages[m.f]);
                if(text.Count==0)continue;
                var b=new Board{floor=m.f,observed=true,template="sami",source="窗口 · 可见节点",ok=true,auto=true,
                    time=DateTime.UnixEpoch.AddSeconds((m.t-1)*.5)};
                double last=-1;int col=-1;
                foreach(var u in text.OrderBy(u=>u.x)){if(u.x-last>.103){col++;last=u.x;}u.col=col;}
                foreach(var g in text.GroupBy(u=>u.col)){
                    int i=0;foreach(var p in g.OrderBy(p=>p.y))p.row=i++;
                }
                b.nodes=text.OrderBy(x=>x.col).ThenBy(x=>x.row).ToList();
                var index=hit.Select(h=>b.nodes.FindIndex(x=>Math.Abs(h.x-x.x*1280)<4&&Math.Abs(h.y-x.y*720)<4)).ToArray();
                foreach(var e in m.edge){
                    int u=index[e[0]],w=index[e[1]];
                    if(u>=0&&w>=0&&u!=w)b.edges.Add(new[]{u,w});
                }
                if(SamiMemory.Trusted(b,m.f))groups.Add((m.t,b));
            }
            foreach(int stride in new[]{1,4})for(int phase=0;phase<stride;phase++){
                var tracked=new List<int[]>();var guard=new IceChange.Patrol();
                var marks=new List<int[]>();var trail=new IceChange.Trail();
                Board? prev=null;int prevTick=-1,stable=0,paired=0;
                foreach(var (t,b) in groups){
                    if((t-1)%stride!=phase)continue;
                    if(guard.Observe(b,t*500L))tracked.Add(new[]{b.floor,t});
                    if(prevTick==t-stride&&SamiMemory.SameView(prev,b)){
                        stable++;
                        if(b.nodes.Count>=5&&b.edges.Count>=2)paired++;
                        if(trail.Add(b,t*500L))marks.Add(new[]{b.floor,t});
                    }
                    prevTick=t;prev=b;
                }
                // Development-only sensitivity. Search a second frame after any full
                // two-column view, then return to the nominal two-second cadence.
                var burst=new List<int[]>();int extra=0;
                if(stride==4){
                    var shortGuard=new IceChange.Patrol();int retry=-1;
                    foreach(var (t,b) in groups){
                        bool regular=(t-1)%stride==phase;
                        if(!regular&&t!=retry)continue;
                        if(!regular)extra++;
                        if(shortGuard.Observe(b,t*500L))burst.Add(new[]{b.floor,t});
                        if(regular&&b.nodes.Count>=5&&b.edges.Count>=2)retry=t+1;
                    }
                }
                var adaptive=new List<int[]>();int probes=0,found=0;
                if(stride==4){
                    var watch=new IceChange.Live();var probe=new IceChange.Probe();bool fired=false;
                    foreach(var (t,b) in groups){
                        bool regular=(t-1)%stride==phase;
                        long ms=t*500L;bool hold;
                        if(regular){
                            hold=watch.Observe(v.n,b,ms);
                            probe.Plan(watch,v.n,b,ms,ms+150);
                            if(watch.NeedsCheck)probes++;
                        }else{
                            int requested=probe.Take(v.n,ms);
                            if(requested==0)continue;
                            found++;
                            if(requested!=b.floor)continue;
                            hold=IceChange.Probe.Inspect(watch,v.n,requested,b,ms);
                        }
                        if(hold&&!fired)adaptive.Add(new[]{b.floor,t});
                        fired=hold;
                    }
                }
                result.Add(new{v.n,v.bv,v.source,frames=groups.Count,stride,phase,stable,paired,marks,tracked,burst,extra,adaptive,probes,found});
            }
        }
        File.WriteAllText(Path.Combine(root,"shift-result.json"),JsonSerializer.Serialize(result));
        test(result.Count==5*samples.Length&&samples.All(b=>b.n is >=1 and <=38),"改写 · 两帧稳定与两秒四个起点逐稿重放");
    }
}
