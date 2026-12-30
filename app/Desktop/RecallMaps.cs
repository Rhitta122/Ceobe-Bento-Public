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
        if(a.StepIndex>=b.StepIndex||Catalog.Sarkaz&&b.Map.storyBreak)return false;
        for(int i=a.StepIndex+1;i<b.StepIndex;i++){
            var step=owner.Steps[i];
            if(step.board!=null||step.glimpse!=null||step.floor>0&&step.floor!=b.Map.floor)return false;
        }
        return true;
    }
    // A detail panel can leave a single strong column but no usable links.
    // Never use it as an alignment bridge. Show a labelled earlier drawing
    // only if every intervening crop identifies the same unique column.
    static bool StoryColumn(Board b)=>Catalog.Sarkaz&&b.MindMap!=null&&
        b.nodes.Count>0&&b.nodes.All(n=>n.col==b.nodes[0].col);
    // A drawer can leave the current tile and one complete adjacent
    // column. A *previously drawn* overview can then be shown as history,
    // never as a live merge. Reject repeated shapes even if one of the
    // candidate paths happens to agree. All visible edges must agree.
    static bool StoryDetail(Board old,Board crop){
        if(!AtlasUnion.Accept(crop)||crop.source!="窗口识别"||!crop.observed||crop.storyBreak||
           crop.atlas!=null||crop.time<=old.time||crop.time-old.time>TimeSpan.FromMilliseconds(5500)||
           old.storyBreak||!AtlasUnion.Compatible(old,crop)||old.nodes.Count<2*crop.nodes.Count||
           old.MindMap is not {Meter.Complete:true,Unclear.Count:0,Prices.Count:0,Refreshes.Count:0,Selected:<0} past||
           crop.MindMap is not {Selected:>=0,Onscreen:null,Unclear.Count:0,Prices.Count:0,Refreshes.Count:0} now||
           past.Meter!=now.Meter||crop.Here is not {} hero||crop.nodes.Count<3||
           crop.nodes.Any(n=>SarkazData.Key(n.type)==0)||crop.nodes.All(n=>n.type==hero.type))return false;
        var target=crop.nodes[now.Selected];
        if(target.col!=hero.col+1||!crop.edges.Any(e=>e.Contains(now.Selected)&&e.Contains(crop.nodes.IndexOf(hero))))return false;
        var cols=crop.nodes.GroupBy(n=>n.col).ToArray();
        if(cols.Length!=2||cols.Any(g=>g.Count()>4||!g.Select(n=>n.row).OrderBy(v=>v)
            .SequenceEqual(Enumerable.Range(0,g.Count()).Select(j=>4-g.Count()+2*j))))return false;
        var roads=crop.edges.Where(e=>crop.nodes[e[0]].col!=crop.nodes[e[1]].col).ToArray();
        if(roads.SelectMany(e=>e).Distinct().Count()!=crop.nodes.Count)return false;
        int[]? match=null;
        foreach(var spot in old.nodes.Where(n=>n.row==hero.row&&n.type==hero.type)){
            int dx=spot.col-hero.col;
            if(cols.Any(g=>old.nodes.Count(p=>p.col==g.Key+dx)!=g.Count()))continue;
            var ids=crop.nodes.Select(n=>old.nodes.FindIndex(p=>p.col==n.col+dx&&p.row==n.row&&p.type==n.type)).ToArray();
            if(ids.Any(i=>i<0))continue;
            if(match!=null)return false;
            match=ids;
        }
        if(match==null||old.Here!=null&&old.nodes[match[crop.nodes.IndexOf(hero)]]!=old.Here)return false;
        static (int,int) Edge(int a,int b)=>a<b?(a,b):(b,a);
        var expected=crop.edges.Select(e=>Edge(match[e[0]],match[e[1]])).ToHashSet();
        return expected.SetEquals(old.edges.Where(e=>match.Contains(e[0])&&match.Contains(e[1])).Select(e=>Edge(e[0],e[1])));
    }
    // A selected drawer may hide every road beyond a uniform first
    // column. Keep only the last drawing, not an offset or live marker.
    // Require the same complete column in the physical window AND its
    // already confirmed trail. Two equal labels remain insufficient.
    static bool FirstDrawer(Board anchor,Board map,Board crop){
        static bool Clear(Board b)=>b.Here==null&&b.source=="窗口识别"&&
            b.MindMap is {Captured:true,Meter.Complete:true,Onscreen:null,Visited.Count:0,
                Prices.Count:0,Truths.Count:0,Refreshes.Count:0,Unclear.Count:0};
        if(crop.storyBreak||!Clear(anchor)||!Clear(crop)||anchor.MindMap!.Selected>=0||
           crop.MindMap!.Selected<0||crop.MindMap.Selected>=crop.nodes.Count||
           anchor.MindMap.Meter!=crop.MindMap.Meter||crop.nodes.Count is <3 or >4||crop.edges.Count!=0||
           crop.time<=anchor.time||crop.time-anchor.time>TimeSpan.FromSeconds(3)||
           anchor.atlas is not {Cells.Length:>0} trail||trail.Cells.Length!=map.nodes.Count||
           map.nodes.Count<=anchor.nodes.Count||map.MindMap!.Unclear.Count!=0||
           map.nodes.Any(n=>SarkazData.Key(n.type)==0)||map.nodes.Any(n=>n.col<0))return false;
        var left=anchor.nodes.Where(n=>n.col==0).OrderBy(n=>n.row).ToArray();
        var seen=crop.nodes.OrderBy(n=>n.row).ToArray();
        if(left.Length!=seen.Length||anchor.nodes.All(n=>n.col<2)||
           !map.nodes.Select(n=>new AtlasCell(n.col,n.row,n.type)).SequenceEqual(trail.Cells))return false;
        for(int i=0;i<left.Length;i++){
            var p=left[i];var q=seen[i];
            if(q.col!=0||q.row!=4-left.Length+2*i||p.row!=q.row||p.type!=q.type||
               !(q.x>.18&&q.x<.45&&Math.Abs(q.x-seen[0].x)<.012&&Math.Abs(p.x-left[0].x)<.012&&
                 Math.Abs(p.x-q.x)<.28&&Math.Abs(p.y-q.y)<.012))return false;
            int at=anchor.nodes.IndexOf(p);
            if(!anchor.edges.Any(e=>e.Contains(at)&&e.Any(j=>anchor.nodes[j].col==1)))return false;
        }
        // Every extra node must be connected back to this viewport. A
        // disconnected tail may have strong labels but provides no route.
        var linked=Enumerable.Range(0,anchor.nodes.Count).ToHashSet();
        int prior;
        do{
            prior=linked.Count;
            foreach(var e in map.edges)
                if(linked.Contains(e[0])||linked.Contains(e[1])){linked.Add(e[0]);linked.Add(e[1]);}
        }while(linked.Count>prior);
        return linked.Count==map.nodes.Count&&!map.edges.Any(e=>e.All(j=>map.nodes[j].col==0));
    }
    static View? StoryOverview(Run r,Frame[] frames,int index,int prior){
        if(prior<0||prior>=index||index>=frames.Length||index-prior>4)return null;
        var anchor=frames[prior].Map;
        if(anchor.floor is <1 or >5||!anchor.observed||!AtlasUnion.Accept(anchor)||StoryColumn(anchor))return null;
        var old=Project(r,frames,prior);
        var map=old.Map;
        if(old.Count<2||map.MindMap is not {} layer||!map.Valid()||map.edges.Count<2)return null;
        int? match=null;
        for(int i=prior+1;i<=index;i++){
            var b=frames[i].Map;
            if(!Continuous(r,frames[i-1],frames[i]))return null;
            if(!StoryColumn(b)){
                if(index==prior+1&&StoryDetail(map,b))break;
                return null;
            }
            if(b.time<frames[i-1].Map.time||
               b.time-anchor.time>TimeSpan.FromSeconds(15)||!b.Valid()||
               !AtlasUnion.Compatible(anchor,b)||!b.auto||!b.observed||b.rewrite||
               b.source!="窗口识别"||b.inferred.Count!=0||b.atlas!=null||b.nodes.Count<2||
               b.MindMap is not {Changed:false,ManualMeter:false,Onscreen:null,CheckedPrices.Count:0,
                   ConfirmedBattles.Count:0,Unclear.Count:0,Prompt:"",Refreshes.Count:0}||
               b.nodes.Any(n=>n.manual||SarkazData.Key(n.type)==0))return null;
            bool uniform=b.nodes.All(n=>n.type==b.nodes[0].type);
            if(uniform&&(index!=prior+1||frames[index].StepIndex!=frames[prior].StepIndex+1||
               !FirstDrawer(anchor,map,b)))return null;
            // A cut is before its board. Only a separately observed full
            // trail formed after it may re-arm follow. A contradictory
            // tail behind the same visible columns remains manual.
            if(uniform&&anchor.storyBreak&&(prior==0||
               frames[prior-1].Map.Signature()==anchor.Signature()&&
               AtlasSweep.StoryConflict(frames[prior-1].Map,anchor)))return null;
            var ids=new List<int>();
            foreach(int c in map.nodes.Select(n=>n.col).Distinct()){
                if(map.nodes.Count(n=>n.col==c)!=b.nodes.Count)continue;
                var positions=b.nodes.Select(n=>map.nodes.FindIndex(p=>p.col==c&&p.row==n.row&&p.type==n.type)).ToArray();
                if(positions.Any(k=>k<0||layer.Unclear.Contains(k)))continue;
                if(!b.edges.All(e=>map.edges.Any(t=>t.Contains(positions[e[0]])&&t.Contains(positions[e[1]]))))continue;
                ids.Add(c);
            }
            if(ids.Count!=1||uniform&&ids[0]!=0||match.HasValue&&match.Value!=ids[0])return null;
            match=ids[0];
        }
        // Geometry and readable labels only. No historical player, price,
        // meter, refresh state, visited marker or live planning eligibility.
        var copy=new Board{ok=true,template=map.template,floor=map.floor,time=anchor.time,source="上次合图",
            MindMap=new SarkazMap{UiMode=layer.UiMode,Unclear=layer.Unclear.ToList()},
            nodes=map.nodes.Select(n=>new Spot{col=n.col,row=n.row,x=n.x,y=n.y,type=n.type}).ToList(),
            edges=map.edges.Select(e=>e.ToArray()).ToList()};
        return old with{Map=copy,Geometry=null};
    }
    // Presentation only. Do not pass this view to FloorSnapshot, guidance or the journal.
    internal static View? EarlierOverview(Run r,Frame[] frames,int index,int prior){
        if(Catalog.Sarkaz)return StoryOverview(r,frames,index,prior);
        if(!Catalog.Sami||prior<0||prior>=index||index>=frames.Length)return null;
        var latest=frames[index].Map;
        if(latest.floor is <1 or >6||latest.nodes.Count>3||latest.floor!=frames[prior].Map.floor)return null;
        var old=Project(r,frames,prior);
        if(old.Count<=1||old.Map.nodes.Count<2*latest.nodes.Count||old.Map.nodes.Count>36||
           old.Map.edges.Count is <1 or >90||!old.Map.Valid())return null;
        var copy=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(old.Map))!;
        foreach(var spot in copy.nodes)spot.current=false;
        return old with{Map=copy,Geometry=null};
    }
    // A lone last column cannot establish a translation. Keep the old position separate.
    internal static int PriorSweep(Run r,Frame[] frames,int index){
        if(index<1)return -1;
        if(!Catalog.Sami){
            var now=frames[index].Map;
            if(StoryColumn(now)){
                int p=index-1;
                while(p>=0&&index-p<=4&&StoryColumn(frames[p].Map))p--;
                return StoryOverview(r,frames,index,p)!=null?p:-1;
            }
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
        var view=ProjectAdjacent(r,frames,index);
        if(!Catalog.Sami||index==0)return view;
        var head=frames[index];var b=head.Map;
        if(!Eligible(b)||r.Ignores(b.floor)||b.floor==8||b.edges.Count<2)return view;
        // Adjacent photos need not overlap: the previous sweep can contain both.
        // Work only from original, earlier observations. Never recursively project
        // a projection or carry a previous marker, audit, meter or prediction.
        int cut=IceChange.Cut(r,b.floor,head.StepIndex,b);
        int probes=0;
        for(int j=index-1;j>=Math.Max(0,index-24);j--){
            var f=frames[j];var p=f.Map;
            if(f.StepIndex<=cut||p.floor!=b.floor||!Continuous(r,f,frames[j+1])||
               !Eligible(p)||p.time>frames[j+1].Map.time)break;
            if(p.sweep==null&&p.nodes.Count<=view.Map.nodes.Count&&j!=index-1)continue;
            if(++probes>6)break;
            var before=ProjectAdjacent(r,frames,j);
            if(before.Geometry is not {} prior||prior.nodes.Count<=view.Map.nodes.Count)continue;
            // A break or a contradictory intervening crop is a boundary. Require
            // every single intervening viewport to have a unique placement too.
            var part=view.Geometry??b;
            // A selected combat may reveal its proper name while the leftmost
            // column is clipped. Only the immediately preceding witnessed strip
            // can supply that context. Never carry a reveal over a skipped frame.
            if(j==index-1&&p.sweep!=null&&view.Geometry==null&&
               b.time-p.time<=TimeSpan.FromMinutes(5)&&FloorUnion.AfterReveal(prior,b) is {} restored)
                return restored;
            if(FloorUnion.PlaceInside(prior,part) is not double dx)return view;
            for(int k=j+1;k<index;k++){
                var crop=frames[k].Map;
                if(crop.sweep!=null||FloorUnion.PlaceInside(prior,crop)==null)return view;
            }
            var combined=new FloorUnion(b);
            if(!combined.Include(prior,dx,true))return view;
            return combined.Draw();
        }
        return view;
    }
    static View ProjectAdjacent(Run r,Frame[] frames,int index){
        var head=frames[index];var b=head.Map;
        if(!Catalog.Sami){
            if(!AtlasUnion.Accept(b))return new(b);
            if(Catalog.Sarkaz&&index>0&&b.floor<=5&&b.MindMap is {Meter.Complete:true} m){
                var observed=new List<Board>{b};
                for(int j=index-1;j>=0&&observed.Count<13;--j){
                    var p=frames[j].Map;
                    if(!Continuous(r,frames[j],frames[j+1])||!AtlasUnion.Accept(p)||
                       !AtlasUnion.Compatible(p,b)||p.MindMap?.Meter!=m.Meter||
                       (observed[^1].time-p.time).TotalMilliseconds is <=0 or >1450)break;
                    observed.Add(p);
                }
                if(StoryRibbon.Reconcile(observed) is {} checkedView)return checkedView;
            }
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
