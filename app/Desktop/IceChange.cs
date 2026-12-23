namespace Tide;

// Observational only. A square turning into a visible type is a reveal. A *visible* event
// replaced on two otherwise matching columns is a reason to stop learning. Never attach
// the replacement to the original fog and never infer which cipher or condition caused it.
internal static class IceChange {
    internal const int Seconds=150;
    const string Window="窗口 · 可见节点";
    internal readonly record struct Mark(string Shape,string Name,int Cell,HashSet<int> Edges);
    static bool Event(string label)=>label is "诡意行商" or "失与得" or "不期而遇" or "树篱之途" or
        "得偿所愿" or "先行一步" or "兴致盎然" or "安全的角落";
    static bool Known(string label)=>Event(label)||SamiMemory.Generic(label)||label=="命运所指";
    static bool Group(int[] rows)=>rows.SequenceEqual(new[]{2,4})||rows.SequenceEqual(new[]{1,3,5})||
        rows.SequenceEqual(new[]{0,2,4,6});
    static IEnumerable<Mark> Read(Board b){
        if(b.floor is <2 or >5||b.template!="sami"||b.rewrite||!b.auto||b.inferred is not {Count:0}||
            !b.Valid()||b.nodes.Count is <5 or >60||b.nodes.Any(v=>v.manual)||!b.nodes.Any(v=>Event(v.type)))yield break;
        // A visible battle title may stand next to a cipher. Keep its exact title as a
        // landmark, but never consider title refinement itself a non-combat change.
        bool Anchor(string s)=>Known(s)||Catalog.Sami&&Catalog.Stages.Any(x=>x.name==s&&SamiMemory.InRegion(x,b.floor));
        var groups=new List<List<int>>();
        foreach(var i in Enumerable.Range(0,b.nodes.Count).OrderBy(i=>b.nodes[i].x)){
            if(groups.Count==0||b.nodes[i].x-b.nodes[groups[^1][0]].x>10d/1280)groups.Add(new());
            groups[^1].Add(i);
        }
        for(int i=1;i<groups.Count;i++){
            var left=groups[i-1];var right=groups[i];
            if(Math.Abs(b.nodes[right[0]].x-b.nodes[left[0]].x-PublicRoutes.DX)>.014)continue;
            var pos=new Dictionary<int,int>();bool good=true;
            for(int side=0;side<=1;side++){
                var indices=side==0?left:right;
                foreach(int k in indices){
                    var spot=b.nodes[k];
                    int row=(int)Math.Round((spot.y*720-143)/60.6);
                    if(Math.Abs(spot.y*720-143-row*60.6)>13||row is <0 or >6||
                        !Anchor(spot.type)&&!SamiMemory.Hidden(spot.type)){good=false;break;}
                    pos[k]=side*8+row;
                }
                if(!good||!Group(indices.Select(k=>pos[k]%8).OrderBy(v=>v).ToArray())){good=false;break;}
            }
            if(!good||pos.Count<5)continue;
            var points=pos.OrderBy(q=>q.Value).ToArray();
            var e=new HashSet<int>();
            foreach(var z in b.edges){
                if(!pos.TryGetValue(z[0],out int x)||!pos.TryGetValue(z[1],out int y)||x==y)continue;
                e.Add(16*Math.Min(x,y)+Math.Max(x,y));
            }
            if(e.Count<2)continue;
            foreach(var (index,at) in points){
                string name=b.nodes[index].type;
                if(!Known(name)||!e.Any(z=>z/16==at||z%16==at))continue;
                var others=points.Where(p=>p.Key!=index).Select(p=>b.nodes[p.Key].type);
                if(others.Distinct().Take(2).Count()<2||!others.Any(Anchor))continue;
                string pattern=string.Join("|",points.Select(p=>p.Value+":"+(p.Key==index?"*":b.nodes[p.Key].type)));
                yield return new(pattern,name,at,e);
            }
        }
    }
    static bool Replaced(Mark now,Mark past){
        if(now.Shape!=past.Shape||now.Name==past.Name||!Event(now.Name)&&!Event(past.Name))return false;
        var other=past.Edges;int at=now.Cell;
        var both=now.Edges.Where(other.Contains).ToArray();
        return both.Length>=2&&both.Any(z=>z/16==at||z%16==at)&&both.Any(z=>z/16<8&&z%16>=8);
    }
    internal const string Boundary="地图核对 · 同格可见节点改变，本层暂停学习";
    // One optional, foreground-only check between normal reads. It cannot create a
    // sighting, record a scout value or alter the UI. A later stable read decides
    // whether an observed replacement warrants a boundary in the journal.
    internal sealed class Probe {
        long owner,due,expires;int area;
        internal void Clear(){owner=due=expires=0;area=0;}
        internal void Plan(Live watch,long run,Board? b,long started,long finished){
            Clear();
            if(!watch.NeedsCheck||b==null||b.rewrite||b.floor is <2 or >5||finished<started||finished-started>600)return;
            owner=run;area=b.floor;
            due=Math.Max(started+500,finished+120);expires=started+900;
        }
        internal int Take(long run,long now){
            if(area==0||now<due)return 0;
            int check=run==owner&&now<=expires?area:0;Clear();return check;
        }
        internal static bool Inspect(Live watch,long run,int floor,Board? board,long ms)=>
            board!=null&&floor is >=2 and <=5&&board.floor==floor&&!board.rewrite&&watch.Observe(run,board,ms);
    }
    internal sealed class Live {
        readonly Patrol patrol=new();
        long id;int floor;bool held;
        internal bool NeedsCheck {get;private set;}
        internal bool Held=>held;
        internal void Clear(){id=0;floor=0;held=NeedsCheck=false;patrol.Clear();}
        internal bool Observe(long run,Board? b,long milliseconds){
            NeedsCheck=false;
            if(id!=run){Clear();id=run;}
            if(b==null||b.template!="sami"||!b.auto||!b.Valid()||b.nodes.Any(n=>n.manual))return false;
            if(floor!=b.floor){patrol.Clear();floor=b.floor;held=false;}
            // The banner has its own existing handling. A preview can only stop
            // learning. It must never create a stable observation by itself.
            if(patrol.Observe(b,milliseconds))held=true;
            NeedsCheck=!held&&patrol.NewView;
            return held;
        }
        internal static bool Pending(Run r,Board b)=>SamiMemory.Trusted(b,b.floor)&&
            IceChange.Cut(r,b.floor,r.Steps.Count)<0;
        internal static void Mark(Run r,Board b){
            if(Pending(r,b))r.Steps.Add(new(b.time,Boundary,b.floor,""));
        }
    }
    // Previewed views may move horizontally as the player drags the map. Only the
    // same relative stencil seen twice on EACH side can veto training. These
    // temporary observations never become labels, replay entries, or map votes.
    internal sealed class Patrol {
        int floor;long last;
        readonly Dictionary<string,(long t,Mark item)> recent=new();
        readonly Trail pairs=new();
        internal bool NewView {get;private set;}
        internal void Clear(){floor=0;last=0;NewView=false;recent.Clear();pairs.Clear();}
        internal bool Observe(Board b,long ms) {
            NewView=false;
            if(floor!=b.floor||ms<last||ms-last>Seconds*1000)Clear();
            if(last==ms&&floor==b.floor)return false;
            last=ms;floor=b.floor;
            if(b.rewrite||floor is <2 or >5){Clear();return false;}
            foreach(string k in recent.Where(v=>ms-v.Value.t>5500).Select(v=>v.Key).ToArray())recent.Remove(k);
            var confirmed=new List<Mark>();
            foreach(var m in Unique(b)){
                if(recent.TryGetValue(m.Shape,out var old)&&old.item.Name==m.Name&&ms>old.t){
                    var shared=m.Edges.Intersect(old.item.Edges).ToHashSet();
                    if(shared.Count>=2&&shared.Any(e=>e/16==m.Cell||e%16==m.Cell)&&shared.Any(e=>e/16<8&&e%16>=8))
                        confirmed.Add(m with{Edges=shared});
                }
                else if(Event(m.Name))NewView=true;
                recent[m.Shape]=(ms,m);
            }
            return pairs.Accept(b.floor,ms,confirmed);
        }
    }
    static Mark[] Unique(Board b)=>Read(b).GroupBy(t=>t.Shape).Where(g=>g.Count()==1).Select(g=>g.First()).ToArray();
    // Scoped to one run (or one recording). Call only for two-frame stable observations.
    internal sealed class Trail {
        int floor;
        readonly Dictionary<string,(long stamp,Mark item)> seen=new();
        internal void Clear(){seen.Clear();floor=0;}
        internal bool Add(Board b,long milliseconds)=>Accept(b.floor,milliseconds,Unique(b));
        internal bool Accept(int area,long milliseconds,IEnumerable<Mark> next){
            if(floor!=area){Clear();floor=area;}
            if(floor is <2 or >5)return false;
            bool changed=false;
            foreach(var m in next){
                if(seen.TryGetValue(m.Shape,out var h)&&milliseconds>h.stamp&&
                    milliseconds-h.stamp<=Seconds*1000&&Replaced(m,h.item))changed=true;
                seen[m.Shape]=(milliseconds,m);
            }
            if(seen.Count>256){
                foreach(string k in seen.Where(x=>milliseconds-x.Value.stamp>Seconds*1000).Select(x=>x.Key).ToArray())seen.Remove(k);
            }
            return changed;
        }
    }
    // Index is the boundary itself. When the current board has not been written to the
    // journal yet, a boundary at Steps.Count prevents it from supplying a reveal.
    internal static int Cut(Run r,int floor,int index,Board? current=null,bool first=false){
        var trail=new Trail();int cut=-1;
        for(int k=0;k<=Math.Min(index,r.Steps.Count);k++){
            Step? row=k==r.Steps.Count?null:r.Steps[k];
            var b=row?.board??(k==index?current:null);
            bool explicitChange=row!=null&&SamiMemory.ChangesNodes(row,floor);
            if(!explicitChange&&(floor is <2 or >5||b?.source!=Window||!SamiMemory.Trusted(b,floor)||
                !trail.Add(b,b.time.Ticks/TimeSpan.TicksPerMillisecond)))continue;
            if(first)return k;
            cut=k;trail.Clear();
        }
        return cut;
    }
}
