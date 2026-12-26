namespace Tide;

// Read-only projection of the current journal. The combined drawing is never saved,
// posted as a new observation, or supplied to the hidden-node learner.
internal static class RecallMaps {
    internal sealed record Frame(Board Map,int StepIndex);
    static bool Readable(Board? b) {
        if(b==null||b.source=="构型预览"||b.nodes is not {Count:>0}||b.edges==null||
           b.nodes.Any(n=>n==null)||b.edges.Any(e=>e==null))return false;
        if(Catalog.Sami?b.template!="sami"||b.MindMap!=null:Catalog.Sui?b.Garden==null:
           Catalog.Sarkaz?b.MindMap==null:b.template is "sami" or "sarkaz" or "sui"||b.Garden!=null||b.MindMap!=null)return false;
        return b.source=="局部回看"?AtlasUnion.Fragment(b):b.Valid();
    }
    internal static bool Available(Run owner)=>owner.Steps.FindLastIndex(s=>Readable(s.board??s.glimpse))>=0;
    internal static Frame[] Frames(Run owner) {
        var result=new List<Frame>();
        for(int i=0;i<owner.Steps.Count;i++){
            var b=owner.Steps[i].board??owner.Steps[i].glimpse;
            if(b!=null&&Readable(b))result.Add(new(b,i));
        }
        return result.ToArray();
    }
    internal static int Latest(Frame[] frames,int floor)=>Array.FindLastIndex(frames,f=>f.Map.floor==floor);
    internal sealed record View(Board Map,int Count=1,double Span=1,double Focus=.5,Board? Geometry=null);
    internal static bool Eligible(Board b,bool rolling=false){
        if(b.template!="sami"||!b.auto||b.rewrite||(b.source!="窗口 · 可见节点"&&!(rolling&&b.source=="可见节点"))||
           b.inferred is not {Count:0}||b.nodes.Count is <2 or >60||b.nodes.Any(n=>n.manual)||
           b.nodes.Count(n=>n.current)>1)return false;
        // The same line in both directions is still only one observation.
        var seen=new HashSet<(int,int)>();
        foreach(var e in b.edges){
            if(e[0]==e[1]||!seen.Add((Math.Min(e[0],e[1]),Math.Max(e[0],e[1]))))return false;
        }
        return true;
    }
    static bool Continuous(Run owner,Frame a,Frame b){
        // Skipped preview/invalid maps are a boundary. Ordinary text and battle updates are not.
        if(a.StepIndex>=b.StepIndex)return false;
        for(int i=a.StepIndex+1;i<b.StepIndex;i++){
            var step=owner.Steps[i];
            if(step.board!=null||step.glimpse!=null||step.floor>0&&step.floor!=b.Map.floor)return false;
        }
        return true;
    }
    // A lone last column cannot establish a translation. Offer an explicit
    // jump back to an earlier sweep without ever assigning its position to the new frame.
    internal static int PriorSweep(Run r,Frame[] frames,int index){
        if(index<1)return -1;
        if(!Catalog.Sami){
            var now=frames[index].Map;
            if(!AtlasUnion.Accept(now))return -1;
            for(int j=index-1;j>=Math.Max(0,index-16);--j){
                var prior=frames[j].Map;
                if(!Continuous(r,frames[j],frames[j+1])||!AtlasUnion.Accept(prior)||!AtlasUnion.Compatible(now,prior))break;
                if(Project(r,frames,j).Count>1)return j;
            }
            return -1;
        }
        var head=frames[index];var b=head.Map;
        if(!Eligible(b)||r.Ignores(b.floor))return -1;
        int cut=IceChange.Cut(r,b.floor,head.StepIndex,b);
        for(int j=index-1;j>=Math.Max(0,index-24);j--){
            var old=frames[j];
            if(old.StepIndex<=cut||!Eligible(old.Map)||!Continuous(r,old,frames[j+1])||
                !FloorUnion.NearInTime(b,old.Map))break;
            if(Project(r,frames,j).Count>1)return j;
        }
        return -1;
    }
    // A cropped stop between two rich observations can strand a previously
    // read edge. Restore only a witnessed link to an isolated, off-screen
    // point. This never introduces a new node, joins components through a
    // guessed link or changes the journal. Check even the intervening crop.
    static View RestoreRoads(View view,Board old,Board? crop,Board head){
        if(view.Geometry is not {} g||old.nodes.Count<6||old.edges.Count<5||
            old.floor!=head.floor||!Eligible(old)||!old.Valid()||
            head.time<old.time||head.time-old.time>TimeSpan.FromSeconds(20))return view;
        var names=old.nodes.Where(q=>!SamiMemory.Target(q.type)&&q.type is not ("" or "未知" or "未明")).ToList();
        if(names.Select(q=>q.type).Distinct().Count()<2||names.Max(q=>q.x)-names.Min(q=>q.x)<.18)return view;
        var linked=g.edges.SelectMany(e=>e).ToHashSet();
        if(linked.Count==g.nodes.Count)return view;
        static (int a,int b) Key(int a,int b)=>a<b?(a,b):(b,a);
        // Every spot must line up with one distinct point under one unique
        // translation. Identically patterned repeated columns abstain.
        int[]? Match(Board part){
            int[]? found=null;var first=part.nodes[0];
            foreach(var at in g.nodes.Where(n=>n.type==first.type&&Math.Abs(n.y-first.y)<.015)){
                double dx=at.x-first.x;
                var ids=new List<int>();
                foreach(var n in part.nodes){
                    bool Fits(Spot p)=>n.type==p.type&&Math.Abs(p.y-n.y)<.015&&Math.Abs(p.x-n.x-dx)<.016;
                    int id=g.nodes.FindIndex(Fits);
                    if(id<0||ids.Contains(id)||g.nodes.FindLastIndex(Fits)!=id)break;
                    ids.Add(id);
                }
                if(ids.Count!=part.nodes.Count)continue;
                if(found!=null)return null;
                found=ids.ToArray();
            }
            return found;
        }
        if(Match(old) is not {} ids||ids.Select(i=>g.nodes[i].col).Distinct().Count()<3)return view;
        var known=g.edges.Select(e=>Key(e[0],e[1])).ToHashSet();
        var subset=ids.ToHashSet();
        var witnessed=old.edges.Select(e=>Key(ids[e[0]],ids[e[1]])).ToHashSet();
        if(known.Any(k=>subset.Contains(k.a)&&subset.Contains(k.b)&&!witnessed.Contains(k))||
           witnessed.Count(known.Contains)<4)return view;
        var missing=witnessed.Where(k=>!known.Contains(k)).ToArray();
        if(missing.Length==0||missing.Any(k=>linked.Contains(k.a)==linked.Contains(k.b)||
           !linked.Contains(k.a)&&k.a<head.nodes.Count||!linked.Contains(k.b)&&k.b<head.nodes.Count))return view;
        if(crop!=null){
            if(crop.floor!=head.floor||!Eligible(crop)||!crop.Valid()||crop.time<old.time||crop.time>head.time||
               crop.nodes.Count>=ids.Length||Match(crop) is not {} ix||!ix.All(subset.Contains)||
               crop.edges.Any(e=>!witnessed.Contains(Key(ix[e[0]],ix[e[1]]))))return view;
        }
        foreach(var k in missing){
            g.edges.Add(new[]{k.a,k.b});
            if(!ReferenceEquals(g.edges,view.Map.edges))view.Map.edges.Add(new[]{k.a,k.b});
        }
        return view;
    }
    internal static View Project(Run r,Frame[] frames,int index){
        var head=frames[index];var b=head.Map;
        if(!Catalog.Sami){
            if(!AtlasUnion.Accept(b))return new(b);
            var grid=new AtlasUnion(b);grid.Import(b);
            for(int j=index-1;j>=Math.Max(0,index-48);--j){
                var earlier=frames[j].Map;
                if(!Continuous(r,frames[j],frames[j+1])||!AtlasUnion.Accept(earlier)||!grid.Include(earlier))break;
            }
            return grid.Draw();
        }
        if(!Eligible(b)||r.Ignores(b.floor))return new(b);
        int cut=IceChange.Cut(r,b.floor,head.StepIndex,b);
        var union=new FloorUnion(b);
        if(cut>=head.StepIndex)return new(b);
        union.Import(b,0);
        double shift=0;
        for(int j=index-1;j>=0;j--){
            var older=frames[j].Map;
            var newer=frames[j+1].Map;
            if(frames[j].StepIndex<=cut||older.floor!=b.floor||!Continuous(r,frames[j],frames[j+1])||
               !Eligible(older)||!FloorUnion.NearInTime(newer,older))break;
            double? dx=FloorUnion.Align(newer,older);
            if(dx==null&&(newer.sweep!=null||j<index-1))dx=union.Locate(older,shift);
            if(dx==null){
                var view=union.Draw();
                if(view.Geometry==null)return view;
                if(older.nodes.Count>=6)return RestoreRoads(view,older,null,b);
                if(j<1||frames[j-1].StepIndex<=cut||!Continuous(r,frames[j-1],frames[j]))return view;
                return RestoreRoads(view,frames[j-1].Map,older,b);
            }
            shift+=dx.Value;
            if(!union.Include(older,shift,true))break;
            union.Import(older,shift);
        }
        return union.Draw();
    }
}
