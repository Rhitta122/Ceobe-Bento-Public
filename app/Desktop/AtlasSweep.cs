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
    readonly StoryRibbon ribbon=new();
    readonly StorySlide slide=new();
    internal void ForgetStorySlide()=>slide.Reset();
    Run? owner;
    long seen,fastUntil;
    public bool Fast=>Environment.TickCount64<fastUntil;
    public void Reset(){ribbon.Reset();slide.Reset();views.Clear();owner=null;seen=fastUntil=0;}
    internal Board? StoryReview(Run run,Board input)=>
        Catalog.Sarkaz&&owner==run&&views.Count>0&&Environment.TickCount64-seen is >=0 and <=1100&&
        !run.Done&&run.Sarkaz!=null&&!run.PoolHold&&
        !run.UnclearLayer&&run.StageId==""?slide.Review(input):null;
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
        if(Catalog.Sarkaz&&!run.PoolHold&&!run.UnclearLayer&&run.StageId==""&&run.Sarkaz!=null)
            slide.Observe(input,b);
        else slide.Reset();
        ribbon.Observe(b);
        bool Still(Board prior)=>prior.Signature()==b.Signature()&&Math.Abs(prior.nodes[0].x-b.nodes[0].x)<.009&&Math.Abs(prior.nodes[0].y-b.nodes[0].y)<.009;
        if(views.Count==0||!Still(views[^1]))fastUntil=now+930;
        else if(views.Count>1&&Still(views[^2])){views[^1]=b;return;}
        views.Add(b);
        if(views.Count>48)views.RemoveAt(0);
    }
    // Replay can retain matching geometry while individual captions flicker.
    // This is not an alternative route, wallet, prediction or training proof.
    internal const string PendingNames="路线已存入地图回看 · 节点名称待核";
    static bool Ordinary(Reading r)=>r is {Map:{auto:true,ok:true,observed:false,rewrite:false,
        Garden:null,MindMap:null,sweep:null,atlas:null,source:"窗口识别"},MovementPanel:false,
        Match:null,Glimpse:null,Ambiguous:false,Event:"",Prompt:"",CoveredTitle:false,Shop:null,
        Held:null,RosterCandidates:null,Goods.Length:0,Width:>0,Height:>0}&&r.Floor==r.Map.floor;
    static bool SameRoads(Board a,Board b)=>
        a.nodes!=null&&a.edges!=null&&a.nodes.All(p=>p!=null)&&a.edges.All(e=>e!=null)&&
        a.floor==b.floor&&a.template==b.template&&a.nodes.Count==b.nodes.Count&&a.edges.Count==b.edges.Count&&
        a.edges.Zip(b.edges,(l,r)=>l.SequenceEqual(r)).All(x=>x)&&
        a.nodes.Zip(b.nodes,(p,q)=>p.row==q.row&&p.col==q.col&&p.current==q.current).All(x=>x);
    // Compress a superseded provisional tab, not a journal step. A reader
    // who pinned the earlier frame must still see the picture they selected.
    internal static bool Resolved(RecallMaps.Frame previous,RecallMaps.Frame next){
        var a=previous.Map;var b=next.Map;
        return a.source=="局部回看"&&a.message==PendingNames&&next.StepIndex==previous.StepIndex+1&&
            b.source=="窗口识别"&&b.auto&&!b.rewrite&&b.inferred is {Count:0}&&!b.nodes.Any(n=>n.manual)&&
            (b.time-a.time).TotalSeconds is >=0 and <=20&&SameRoads(a,b)&&
            a.nodes.Zip(b.nodes,(x,y)=>x.type=="未知"||x.type==y.type).All(s=>s);
    }
    // Display guard only. A template name does not certify the roads.
    // Never substitute the total edge count: an island can supply extras.
    internal static bool MainPending(Board? b){
        if(Catalog.Topic!="blackflow"||b is not {ok:true,auto:true,rewrite:false,Garden:null,MindMap:null}||
           b.floor is <1 or >5||b.source=="构型预览"||b.inferred is not {Count:0}||
           !Catalog.Maps.Any(m=>m.id==b.template&&m.floor==b.floor))return false;
        if(b.nodes is not {Count:>0}||b.edges==null||
           b.nodes.Any(n=>n==null||n.manual||n.row is <0 or >=16||n.col is <0 or >=32)||
           b.edges.Any(e=>e is not {Length:2}||e[0]<0||e[1]<0||e[0]>=b.nodes.Count||e[1]>=b.nodes.Count))return false;
        return !LayoutCovered(b);
    }
    // UI only. Return two indices into this exact view, never alter its roads.
    // A separate right-hand area may have its own edges. One crossing into
    // the main rectangle, a second gap or a bad anchor rules out a target.
    internal static int[] RecheckPoints(Board? b){
        if(b==null||!MainPending(b)||b.source!="窗口识别"||b.atlas!=null||!AtlasUnion.Accept(b))
            return Array.Empty<int>();
        var m=Catalog.Maps.First(t=>t.id==b.template&&t.floor==b.floor);
        static int Key(int[] cell)=>cell[0]*32+cell[1];
        static (int,int) Sort(int a,int z)=>a<z?(a,z):(z,a);
        int At(int i)=>b.nodes[i].row*32+b.nodes[i].col;
        var expected=m.edges.Select(l=>Sort(Key(l[0]),Key(l[1]))).ToHashSet();
        var cells=expected.SelectMany(v=>new[]{v.Item1,v.Item2}).ToHashSet();
        var index=Enumerable.Range(0,b.nodes.Count).ToDictionary(At);
        if(!cells.All(index.ContainsKey)||b.nodes.Any(n=>n.col<m.columns&&!cells.Contains(n.row*32+n.col)))
            return Array.Empty<int>();
        var recorded=new HashSet<(int,int)>();
        foreach(var l in b.edges){
            var pair=Sort(At(l[0]),At(l[1]));
            if(!recorded.Add(pair))return Array.Empty<int>();
            if(b.nodes[l[0]].col>=m.columns&&b.nodes[l[1]].col>=m.columns)continue;
            if(!expected.Remove(pair))return Array.Empty<int>();
        }
        if(expected.Count!=1)return Array.Empty<int>();
        var (first,second)=expected.Single();
        return new[]{index[first],index[second]};
    }
    internal static bool LayoutCovered(Board b){
        // A visible extension is allowed. Never synthesize a missing edge from the template.
        var layout=Catalog.Maps.FirstOrDefault(m=>m.floor==b.floor&&m.id==b.template);
        if(layout==null||b.edges.Count<layout.edges.Length)return false;
        static int Cell(int row,int col)=>row*32+col;
        static (int,int) Pair(int i,int j)=>i<j?(i,j):(j,i);
        int Id(int i)=>Cell(b.nodes[i].row,b.nodes[i].col);
        var roads=b.edges.Select(e=>Pair(Id(e[0]),Id(e[1]))).ToHashSet();
        return roads.Count==b.edges.Count&&layout.edges.All(e=>roads.Contains(
            Pair(Cell(e[0][0],e[0][1]),Cell(e[1][0],e[1][1]))));
    }
    // A pending-names view has no new anchor. If the adjacent read-only
    // projection already shows its exact roads and marker, do not save
    // the same picture again just because one caption blinked.
    internal static bool AlreadyShown(Board seen,Board candidate,int dx=0,int dy=0){
        if(seen.floor!=candidate.floor||seen.template!=candidate.template||
           seen.nodes.Count<candidate.nodes.Count||seen.edges.Count<candidate.edges.Count||
           seen.nodes.Count(n=>n.current)!=1||candidate.nodes.Count(n=>n.current)!=1)return false;
        var index=new Dictionary<(int,int),int>();
        for(int i=0;i<seen.nodes.Count;i++){
            var p=seen.nodes[i];
            if(!index.TryAdd((p.col,p.row),i))return false;
        }
        var map=new int[candidate.nodes.Count];
        for(int j=0;j<map.Length;j++){
            var n=candidate.nodes[j];
            if(!index.TryGetValue((n.col-dx,n.row-dy),out map[j]))return false;
            var p=seen.nodes[map[j]];
            if(p.current!=n.current||n.type!="未知"&&p.type!=n.type)return false;
        }
        static (int,int) Key(int i,int j)=>i<j?(i,j):(j,i);
        var edges=seen.edges.Select(e=>Key(e[0],e[1])).ToHashSet();
        return candidate.edges.All(e=>edges.Contains(Key(map[e[0]],map[e[1]])));
    }
    internal Board? CommonRoads(Run run,Reading? first,Reading second,string prior,long gap){
        if(Catalog.Topic!="blackflow"||run.Done||run.PoolHold||run.UnclearLayer||owner!=run||
            views.Count<2||gap is <=0 or >3000||prior.Length==0||first==null||!Ordinary(first)||!Ordinary(second)||
            first.Width!=second.Width||first.Height!=second.Height)return null;
        var a=first.Map!;var b=second.Map!;
        if(ReferenceEquals(a,b)||a.gold!=b.gold||a.meters!=b.meters||a.Signature()!=prior||views[^2].Signature()!=prior||
            views[^1].Signature()!=b.Signature()||!AcceptPair())return null;
        bool AcceptPair()=>AtlasUnion.Accept(a)&&AtlasUnion.Accept(b)&&SameRoads(a,b)&&LayoutCovered(b);
        // Only the literal unreadable label may drop out. A named fog symbol,
        // an empty node and a known encounter are distinct observations.
        int stable=0,missing=0;
        for(int i=0;i<b.nodes.Count;i++){
            var p=a.nodes[i];var q=b.nodes[i];
            if(Math.Abs(p.x-q.x)>=.009||Math.Abs(p.y-q.y)>=.009||p.type==""||q.type=="")return null;
            if(p.type==q.type){
                if(p.type is not ("未知" or "空节点"))stable++;
            }else if(p.type=="未知"||q.type=="未知")missing++;
            else return null;
        }
        if(missing==0||stable<4||missing*3>b.nodes.Count)return null;
        var last=run.Steps.LastOrDefault(s=>s.glimpse!=null||s.board!=null);
        if((last?.glimpse??last?.board) is {} old&&SameRoads(old,b))
            return old.message==PendingNames&&last?.glimpse==old?old:null;
        var common=new Board{ok=true,floor=b.floor,template=b.template,source="局部回看",message=PendingNames,time=b.time,
            nodes=b.nodes.Select((q,i)=>new Spot{row=q.row,col=q.col,x=q.x,y=q.y,current=q.current,
                type=a.nodes[i].type==q.type?q.type:"未知"}).ToList(),
            edges=b.edges.Select(e=>e.ToArray()).ToList()};
        if(!AtlasUnion.Fragment(common))return null;
        if(last?.glimpse is {} previous&&previous.floor==b.floor&&previous.template==b.template&&
           previous.message!=PendingNames&&(b.time-previous.time).TotalSeconds is >=0 and <=15&&
           run.Steps[^1]==last){
            var saved=RecallMaps.Frames(run);
            if(saved.Length>0&&saved[^1].Map==previous&&
               AlreadyShown(RecallMaps.Project(run,saved,saved.Length-1).Map,common))return null;
        }
        return common;
    }
    // Node details hide the right half. A cropped pair has no anchor for
    // joining it to the previous board. Leave a recent, richer frame in
    // place until the panel closes. Never project its roads onto the crop.
    static bool DetailCrop(Run run,Board b){
        if(Catalog.Topic!="blackflow"||b.template!="zoom-grid"||
           !(b.message.StartsWith("控件未确认，仅取左侧",StringComparison.Ordinal)||
             b.message.StartsWith("详情遮挡",StringComparison.Ordinal)))return false;
        var step=run.Steps.LastOrDefault(s=>s.glimpse!=null||s.board!=null);
        var full=step?.glimpse??step?.board;
        return full is {ok:true,floor:>0,source:"窗口识别" or "窗口拼接" or "局部回看"}&&
            full.template is not ("" or "zoom-grid")&&(b.floor==0||b.floor==full.floor)&&
            (b.time-full.time).TotalSeconds is >=0 and <=15&&
            full.nodes.Count>b.nodes.Count&&full.edges.Count>=b.edges.Count;
    }
    public Board? ConfirmPartial(Run run,Board b){
        if(owner!=run||views.Count<2||!AtlasUnion.Fragment(b))return null;
        var prev=views[^2];
        if(!AtlasUnion.Fragment(prev)||!AtlasUnion.Compatible(prev,b))return null;
        // Reduce a pair to common locations and actually observed roads. A
        // transient OCR dropout is neither an erased junction nor a new map.
        var delta=b.template=="zoom-grid" ? new AtlasUnion(b).ZoomMotion(prev) : null;
        var (dx,dy,px,py)=delta.GetValueOrDefault();
        var pos=prev.nodes.Select((node,i)=>(node,i)).ToDictionary(p=>(p.node.col+dx,p.node.row+dy),p=>p.i);
        var roads=prev.edges.Select(e=>(e.Min(),e.Max())).ToHashSet();
        var pair=SarkazMemory.Copy(b);
        pair.edges.Clear();pair.nodes.Clear();
        var match=new Dictionary<int,int>();var output=new Dictionary<int,int>();
        bool Visible(string s)=>s!="未知";
        for(int i=0;i<b.nodes.Count;i++){
            var q=b.nodes[i];
            if(!pos.TryGetValue((q.col,q.row),out int j))continue;
            var p=prev.nodes[j];
            if(Math.Abs(q.x-p.x-px)+Math.Abs(q.y-p.y-py)>.026||p.current!=q.current||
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
        if(DetailCrop(run,pair))return null;
        if(delta!=null){
            // A moving pair certifies only its common roads. Keep the last
            // observation available for the next independent comparison.
            if(pair.nodes.Count<8||pair.nodes.Where(q=>Visible(q.type)&&q.type!="空节点")
               .Select(q=>q.type).Distinct().Count()<3)return null;
        }else Finish(run,pair);
        var step=run.Steps.LastOrDefault(s=>s.glimpse!=null||s.board!=null);
        // A shifted grid renumbers rows and columns. Suppress only the
        // identical common view. Keep both raw readings in the sweep, so
        // the next sighting can still confirm a previously offscreen road.
        if(delta!=null&&step?.glimpse is {} prior&&prior.atlas==null&&prior.template==pair.template&&
           prior.floor==pair.floor&&prior.nodes.Count==pair.nodes.Count&&prior.edges.Count==pair.edges.Count&&
           new AtlasUnion(pair).ZoomMotion(prior) is {} shift&&
           AlreadyShown(prior,pair,shift.dx,shift.dy))return null;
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
    internal static bool StoryConflict(Board older,Board newer){
        if(older.atlas is not {} a||newer.atlas is not {} b||
           newer.Here!=null||newer.MindMap is not {Captured:true,Selected:<0,Onscreen:null})return false;
        var left=newer.nodes.Where(n=>n.col==0).ToArray();
        if(left.Length is <3 or >4||left.Any(n=>n.type!=left[0].type))return false;
        if(a.Cells is not {Length:>=2 and <=40}||b.Cells is not {Length:>=2 and <=40}||
           a.Edges is not {Length:>0 and <=300}||b.Edges is not {Length:>0 and <=300}||
           a.Cells.Any(p=>p==null)||b.Cells.Any(p=>p==null))return true;
        var ids=new int[a.Cells.Length];
        for(int i=0;i<ids.Length;i++){
            var p=a.Cells[i];
            int j=ids[i]=Array.FindIndex(b.Cells,q=>q.Col==p.Col&&q.Row==p.Row);
            if(j>=0&&SarkazData.Key(p.Type)>0&&SarkazData.Key(b.Cells[j].Type)>0&&p.Type!=b.Cells[j].Type)return true;
        }
        // Compare endpoints, not reader order. A new partial sweep need
        // not contain columns outside its own footprint.
        foreach(var edge in a.Edges){
            if(edge is not {Length:2}||edge.Any(i=>i<0||i>=ids.Length))return true;
            int u=ids[edge[0]],v=ids[edge[1]];
            if(u>=0&&v>=0&&!b.Edges.Any(e=>e is {Length:2}&&e.Contains(u)&&e.Contains(v)))return true;
        }
        return false;
    }
    public Board? RoundTrip(Run run,Board current){
        // The visible columns can be identical after an offscreen refresh.
        // Retain the boundary as a review-only step without replaying Take().
        if(Catalog.Sarkaz&&current.storyBreak&&current.MindMap!=null&&
           run.Map is {} previous&&previous.Signature()==current.Signature()){
            var prior=run.Steps.LastOrDefault(s=>s.glimpse!=null||s.board!=null);
            var cut=SarkazMemory.Copy(current);
            Finish(run,cut);
            // Never suppress a new boundary while the prior replay still
            // carries a drawing. Its hidden columns may now contradict us.
            if(prior?.glimpse is {storyBreak:true,atlas:null} same&&cut.atlas==null&&
                same.Signature()==current.Signature())return null;
            return cut;
        }
        if(owner!=run||views.Count<4||run.Map is not {} active||!AtlasUnion.Accept(current)||
            !AtlasUnion.Accept(active)||current.Signature()!=active.Signature())return null;
        var candidate=SarkazMemory.Copy(current);
        Finish(run,candidate);
        if(candidate.atlas==null)return null;
        var step=run.Steps.LastOrDefault(s=>s.glimpse!=null||s.board!=null);
        var last=step?.glimpse??step?.board;
        if(last==null||!AtlasUnion.Compatible(current,last)||current.Signature()!=last.Signature())return null;
        // A matching viewport can conceal a different off-screen tail.
        // Never import the older votes across that conflict.
        if(Catalog.Sarkaz&&(StoryConflict(last,candidate)||AtlasUnion.CrossedStoryRoads(last,candidate))){
            candidate.storyBreak=true;
            return candidate;
        }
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
        if(Catalog.Sarkaz)ribbon.Finish(b);
        views.Clear();
    }
}
