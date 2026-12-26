using static Tide.V2;
namespace Tide;

// Transient overlap tracking only. A normal, stationary two-frame acceptance
// consumes the strip. This never invokes Take, Guess, Observe or an OCR callback.
internal sealed class FloorSweep {
    readonly List<(Board map,double x)> trail=new();
    Run? owner;
    int boundary;
    long last;
    public bool Fast {get;private set;}
    public int Length=>trail.Count;
    public void Reset(){owner=null;trail.Clear();Fast=false;}
    // SameView is a permissive identity check, not proof that scrolling ended.
    // Reject coherent drift even when every icon still falls inside its OCR box.
    internal static bool Settled(Board? a,Board b){
        if(!SamiMemory.SameView(a,b))return false;
        var shifts=b.nodes.Zip(a!.nodes,(p,q)=>p.x-q.x).OrderBy(v=>v).ToArray();
        if(shifts.Length==0)return false;
        int mid=shifts.Length/2;
        return Math.Abs((shifts[mid]+shifts[(shifts.Length-1)/2])*.5)<.0035
            &&shifts.Count(v=>Math.Abs(v)<.009)*4>=shifts.Length*3;
    }
    bool Current(Run r,Board b,long tick)=>ReferenceEquals(r,owner)&&trail.Count>0&&
        last<=tick&&tick-last<5000&&b.floor==trail[^1].map.floor&&
        !r.Steps.Skip(boundary).Any(s=>s.board!=null||s.floor>0&&s.floor!=b.floor||SamiMemory.ChangesNodes(s,b.floor));
    public void Track(Run r,Board? map,long tick,bool stationary){
        if(r.Done||map==null||r.Ignores(map.floor)||!map.Valid()||!RecallMaps.Eligible(map,true)){Reset();return;}
        if(stationary){Fast=false;return;}
        // A cropped interstitial frame is not an anchor. Keep a short-lived
        // window only if the next reliable frame independently matches it.
        if(map.edges.Count==0&&Current(r,map,tick)&&tick-last<750){Fast=true;return;}
        double position=0;
        bool current=Current(r,map,tick);
        double? offset=current?FloorUnion.Align(map,trail[^1].map,true):null;
        if(offset is not double dx){
            Reset();
            // Preserve the last confirmed starting view, even when the first
            // moving frame has already scrolled the starting column off screen.
            if(r.Map is {} start&&RecallMaps.Eligible(start)&&start.Valid()&&
               r.Steps.FindLastIndex(s=>s.board!=null) is int lastBoard&&lastBoard>=0&&r.Steps[lastBoard].board==start&&
               !r.Steps.Skip(lastBoard+1)
                 .Any(s=>s.floor>0&&s.floor!=map.floor||SamiMemory.ChangesNodes(s,map.floor))&&
               FloorUnion.Align(map,start,true) is double shift&&Math.Abs(shift)>.024)
                trail.Add((start,shift));
        }
        else position=trail[^1].x-dx;
        owner=r;last=tick;boundary=r.Steps.Count;
        // Thin redundant translations, preserving two votes, turns and both ends.
        if(trail.Count>=64){
            int duplicate=-1;
            for(int i=1;i<trail.Count-1;i++){
                if(ReferenceEquals(trail[i].map,r.Map))continue;
                var prev=trail[i-1];var next=trail[i+1];
                if(prev.map.Signature()!=trail[i].map.Signature()||prev.map.Signature()!=next.map.Signature())continue;
                if((prev.x-trail[i].x)*(next.x-trail[i].x)>0)continue;
                duplicate=i;break;
            }
            trail.RemoveAt(duplicate<0?0:duplicate);
        }
        trail.Add((map,position));Fast=true;
    }
    public PanStrip? Finish(Run r,Board end,long tick){
        try{
            if(!Current(r,end,tick)||trail.Count<2||!RecallMaps.Eligible(end)||r.Ignores(end.floor)||
                !SamiMemory.SameView(trail[^1].map,end))return null;
            double delta=end.nodes.Zip(trail[^1].map.nodes,(n,p)=>n.x-p.x).Average();
            var result=new FloorUnion(end);
            for(int j=trail.Count-1;j>=0;j--){
                var (m,x)=trail[j];
                double shift=x-trail[^1].x+delta;
                bool anchor=ReferenceEquals(m,r.Map);
                if(!result.Include(m,shift,anchor))break;
                if(anchor)result.Import(m,shift);
            }
            return result.Export();
        }finally{Reset();}
    }
}

public sealed partial class Shell {
    readonly FloorSweep iceSweep=new();
    RecallMaps.View FloorSnapshot(Board b){
        var frames=RecallMaps.Frames(run);
        int i=Array.FindLastIndex(frames,f=>ReferenceEquals(f.Map,b));
        return i<0?new(b):RecallMaps.Project(run,frames,i);
    }
    // Estimate only from unscaled geometry and confirmed observations. Preserve
    // fog and show any suggestions as a separate layer. Never write back.
    void FloorHints(IceBoard view,RecallMaps.View whole,Board selected){
        if(!learnMaps||whole.Geometry is not {} geometry||run.Ignores(selected.floor)||
           IceChange.Cut(run,selected.floor,run.Steps.FindLastIndex(s=>s.board==selected),selected)>=0)return;
        var marks=new List<int>();var notes=new Dictionary<int,string>();
        var memory=MemoryFor(selected);
        for(int i=0;i<geometry.nodes.Count;i++){
            if(!SamiMemory.Hidden(geometry.nodes[i].type))continue;
            var rules=PublicRoutes.Infer(geometry,i);
            if(rules.Note!="")notes[i]=rules.Note;
            if(geometry.nodes[i].type!=KeyNodes.Mystery)continue;
            string label=rules.Unique;
            string tag="推测 ";
            if(label==""&&i<selected.nodes.Count&&memory.Hints.TryGetValue(i,out var h)){
                var pick=KeyNodes.Best(h);
                if(KeyNodes.Important(pick)&&rules.Permits(pick)){
                    label=pick;tag=h.Recall!=""?"曾见 ":"推测 ";
                }
            }
            if(label!=""){
                marks.Add(i);view.Highlights[i]=tag+KeyNodes.Brief(label);
            }
        }
        view.Badges=marks.ToArray();
        view.Caption=i=>notes.GetValueOrDefault(i,IceData.Hint(geometry.nodes[i].type));
    }
}
