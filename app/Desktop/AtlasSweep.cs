namespace Tide;
public sealed partial class Shell {
    readonly AtlasSweep atlasSweep=new();
    void RetainSweep(Board confirmed){
        // A round trip can end on the last committed view. Keep any new,
        // double-observed geometry in a replay step without repeating Take().
        if(atlasSweep.RoundTrip(run,confirmed) is {} copy)
            Change(r=>r.Steps.Add(new Step(DateTime.Now,"补全地图 · 仅供回看",copy.floor,r.StageId){glimpse=copy}),false);
    }
}
// The window pipeline still owns all confirmation and journal writes. A rolling
// frame can add geometry only after a second observation. Never store screenshots.
internal sealed class AtlasSweep {
    readonly List<Board> views=new();
    Run? owner;
    long seen,fastUntil;
    public bool Fast=>Environment.TickCount64<fastUntil;
    public void Reset(){views.Clear();owner=null;seen=fastUntil=0;}
    public void Observe(Run run,Board? input,bool blocked){
        if(Catalog.Sami||blocked||run.Done||input==null||!input.auto&&input.source!="局部回看"||input.atlas!=null){
            Reset();return;
        }
        var b=SarkazMemory.Copy(input);
        if(b.auto)b.source="窗口识别";
        if(!AtlasUnion.Accept(b)){Reset();return;}
        long now=Environment.TickCount64;
        if(owner!=run||now-seen>5000||views.Count>0&&!AtlasUnion.Compatible(b,views[^1]))Reset();
        owner=run;seen=now;
        bool Still(Board prior)=>prior.Signature()==b.Signature()&&Math.Abs(prior.nodes[0].x-b.nodes[0].x)<.009&&Math.Abs(prior.nodes[0].y-b.nodes[0].y)<.009;
        if(views.Count==0||!Still(views[^1]))fastUntil=now+930;
        else if(views.Count>1&&Still(views[^2])){views[^1]=b;return;}
        views.Add(b);
        if(views.Count>48)views.RemoveAt(0);
    }
    public Board? ConfirmPartial(Run run,Board b){
        if(owner!=run||views.Count<2||!AtlasUnion.Fragment(b))return null;
        var prev=views[^2];
        if(!AtlasUnion.Fragment(prev)||!AtlasUnion.Compatible(prev,b))return null;
        // Reduce a pair to common locations and actually observed roads. A
        // transient OCR dropout is neither an erased junction nor a new map.
        var pos=prev.nodes.Select((node,i)=>(node,i)).ToDictionary(p=>(p.node.col,p.node.row),p=>p.i);
        var roads=prev.edges.Select(e=>(e.Min(),e.Max())).ToHashSet();
        var pair=SarkazMemory.Copy(b);
        pair.edges.Clear();pair.nodes.Clear();
        var match=new Dictionary<int,int>();var output=new Dictionary<int,int>();
        bool Visible(string s)=>s!="未知";
        for(int i=0;i<b.nodes.Count;i++){
            var q=b.nodes[i];
            if(!pos.TryGetValue((q.col,q.row),out int j))continue;
            var p=prev.nodes[j];
            if(Math.Abs(q.x-p.x)+Math.Abs(q.y-p.y)>.026||p.current!=q.current||
                Visible(q.type)&&Visible(p.type)&&p.type!=q.type)return null;
            match[i]=j;
        }
        foreach(var e in b.edges){
            if(!match.TryGetValue(e[0],out int j)||!match.TryGetValue(e[1],out int k)||
               !roads.Contains((Math.Min(j,k),Math.Max(j,k))))continue;
            foreach(int i in e)if(!output.ContainsKey(i)){
                var q=b.nodes[i];var p=prev.nodes[match[i]];
                output[i]=pair.nodes.Count;
                pair.nodes.Add(new Spot{x=q.x,y=q.y,row=q.row,col=q.col,type=p.type==q.type?q.type:"未知",current=q.current});
            }
            pair.edges.Add(new[]{output[e[0]],output[e[1]]});
        }
        if(!AtlasUnion.Accept(pair)||pair.nodes.Count(q=>Visible(q.type)&&q.type!="空节点")<2)return null;
        Finish(run,pair);
        var step=run.Steps.LastOrDefault(s=>s.glimpse!=null||s.board!=null);
        if(step?.glimpse is {} last&&last.template==pair.template&&last.floor==pair.floor&&
           last.nodes.Count==pair.nodes.Count&&last.edges.Count==pair.edges.Count&&
           last.edges.Zip(pair.edges,(l,r)=>l.SequenceEqual(r)).All(x=>x)&&
           last.nodes.Zip(pair.nodes,(l,r)=>l.col==r.col&&l.row==r.row&&l.current==r.current&&
            (!Visible(l.type)||!Visible(r.type)||l.type==r.type)).All(x=>x)&&!Grew(last,pair))return null;
        return pair;
    }
    static bool Grew(Board old,Board now){
        if(now.atlas is not {} newer)return false;
        var union=new AtlasUnion(now);
        if(old.atlas!=null)union.Import(old);
        var prior=union.Export();union.Import(now);
        if(union.Export() is not {} merged)return false;
        if(prior!=null&&merged.Cells.Length<=prior.Cells.Length&&merged.Edges.Length<=prior.Edges.Length)return false;
        now.atlas=merged;
        return true;
    }
    public Board? RoundTrip(Run run,Board current){
        if(owner!=run||views.Count<4||run.Map is not {} active||!AtlasUnion.Accept(current)||
            !AtlasUnion.Accept(active)||current.Signature()!=active.Signature())return null;
        var candidate=SarkazMemory.Copy(current);
        Finish(run,candidate);
        if(candidate.atlas==null)return null;
        var step=run.Steps.LastOrDefault(s=>s.glimpse!=null||s.board!=null);
        var last=step?.glimpse??step?.board;
        if(last==null||!AtlasUnion.Compatible(current,last)||current.Signature()!=last.Signature())return null;
        return Grew(last,candidate)?candidate:null;
    }
    public void Finish(Run run,Board b){
        if(owner!=run||views.Count<2||!AtlasUnion.Accept(b))return;
        var u=new AtlasUnion(b);
        for(int j=views.Count-1;j>=0;--j){
            var v=views[j];
            if(!u.Include(v,false))break;
        }
        b.atlas=u.Export();
        views.Clear();
    }
}
