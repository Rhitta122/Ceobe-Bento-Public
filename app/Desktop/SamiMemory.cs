namespace Tide;

// Predictions stay separate from map labels. The audit records decisions, never votes for itself.
internal sealed class MemoryHint {
    public string Recall="";
    public string Trace="";
    public Dictionary<string,int> Votes=new();
    public int Exact,Paired;
    public string Legacy="",Lead="",Basis="",Prior="";
    public string Film="",FilmNote="";
    internal double[]? ScoutScores;
    internal double[]? ScoutCuts{get;set;}
    public AnnualStudy.Example? Reference;
    public string Line=>Trace!=""?"本层早先在相似位置见到"+Trace+"。连线吻合，但邻格名称不足，暂不计入路线奖励。":
        Lead!=""?Basis:FilmNote!=""?FilmNote+"\n"+Prior:Prior;
    public int Total=>Votes.Values.Sum();

    public string Summary=>Recall!=""?"本局曾见 · "+Recall:Trace!=""?"本局待核 · "+Trace:Lead!=""?"推测 · "+Lead:
        Film!=""?"录像参考 · "+Film:Reference!=null?"录像仅供对照":Total==0?(Prior!=""?"路线参考":"尚无匹配"):Total==1?"仅 1 局线索":"暂无定论";
    public string Detail=>(Line==""?"":Line+"\n")+(Total==0? (Recall!=""?"本局较早的画面中，周围节点与此处吻合。":Line!=""?"等待实战揭晓。":"尚无足够的相邻节点可供比对。"):
        $"相似 {Total} 局 · 邻点同名 {Exact} 局\n"+
        string.Join("　",Votes.Take(3).Select(p=>p.Key+" "+p.Value+" 局"))+
        (Votes.Count>3?" 等":"")+"\n每局只计一次，次数不代表概率。");
}
internal sealed class MemoryReport {
    public Dictionary<int,MemoryHint> Hints=new();
    public string Watch="";
    public int Runs,Views;
    public bool Altered;
    public string[] Pool=Array.Empty<string>();
    public string[] Seen=Array.Empty<string>();
}

internal static class SamiMemory {
    static readonly string[] Rewrite={"惊讶","疑惑","爱恋","捕猎","繁衍","迁徙","歇息","空无"};
    internal static bool ChangesNodes(Step s,int f)=>s.floor==f&&s.text==IceChange.Boundary||
        s.board is {rewrite:true,observed:true,source:"窗口 · 可见节点"}&&s.board.floor==f|| (s.floor==f||s.floor==0)&&s.text.StartsWith("密文宣告 · ")&&
        Rewrite.Any(effect=>s.text.Contains("＋ "+effect));
    public static bool Hidden(string s)=>s is "凶戾的预感" or "诡秘的预感";
    public static bool Generic(string s)=>s is "作战" or "紧急作战";
    public static bool Target(string s)=>Hidden(s)||Generic(s);
    static bool NonBattle(string s)=>s is "安全的角落" or "不期而遇" or "兴致盎然" or "迷雾重重" or "得偿所愿" or "失与得" or "先行一步" or "诡意行商" or "树篱之途";
    internal static bool CanReveal(string target,string value,HashSet<string> pool)=>target switch{
        "诡秘的预感"=>NonBattle(value),
        "凶戾的预感"=>Generic(value)||pool.Contains(value),
        "作战" or "紧急作战"=>pool.Contains(value),
        _=>false
    };
    internal static bool SameView(Board? a,Board b)=>a!=null&&a.rewrite==b.rewrite&&a.Signature()==b.Signature()&&
        a.nodes.Zip(b.nodes,(p,q)=>Math.Abs(p.x-q.x)<.024&&Math.Abs(p.y-q.y)<.024).All(v=>v);

    // Match the target by relative offsets. The map scrolls horizontally, so row/column
    // indices are view-local. Two independent anchors must survive a one-to-one translation.
    static int Fit(Board current,Spot target,Board past,Spot origin,HashSet<string> pool,bool sameRun){
        int same=0,compatible=0,visible=0,sharedLinks=0;
        double dx=origin.x-target.x;
        var from=current.nodes.IndexOf(target);var to=past.nodes.IndexOf(origin);
        var newLinks=current.edges.Where(e=>e.Contains(from)).ToList();
        var oldLinks=past.edges.Where(e=>e.Contains(to)).ToList();
        var used=new HashSet<Spot>{origin};
        foreach(var n in current.nodes){
            if(n==target||n.manual||n.type=="未知")continue;
            var neighbor=past.nodes.FirstOrDefault(p=>!p.manual&&!used.Contains(p)&&
                Math.Abs(p.y-n.y)<.026&&Math.Abs(p.x-n.x-dx)<.03);
            if(neighbor==null)continue;
            used.Add(neighbor);
            // Missing OCR endpoints are not negative evidence. Compare only detected links.
            if(newLinks.Any(e=>e.Contains(current.nodes.IndexOf(n)))&&oldLinks.Any(e=>e.Contains(past.nodes.IndexOf(neighbor))))sharedLinks++;
            string a=n.type,b=neighbor.type;
            if(a==b){
                if(!Hidden(a)){same++;visible++;}else compatible++;
            }else if(CanReveal(a,b,pool)||CanReveal(b,a,pool)){
                compatible++;
                if(!Hidden(a)&&!Hidden(b))visible++;
            }else if(!sameRun&&(pool.Contains(a)&&pool.Contains(b)||NonBattle(a)&&NonBattle(b))){
                compatible++;visible++;
            }else return 0;
        }
        if(newLinks.Count>0&&oldLinks.Count>0&&sharedLinks==0)return 0;
        if(same+compatible<2||visible==0||same==0&&(sameRun||visible<2))return 0;
        // Geometric agreement alone is weaker than named anchors.
        return 10000*sharedLinks+100*same+compatible;
    }

    static (string answer,bool exact) Vote(Board current,Spot target,IEnumerable<Board> maps,HashSet<string> pool,bool sameRun){
        int best=0;var names=new HashSet<string>();
        foreach(var map in maps){
            foreach(var old in map.nodes){
                if(old.manual||Math.Abs(target.y-old.y)>=.026||!CanReveal(target.type,old.type,pool))continue;
                int score=Fit(current,target,map,old,pool,sameRun);
                if(score==0||score<best&&!sameRun)continue;
                if(score>best&&!sameRun)names.Clear();
                best=Math.Max(best,score);
                names.Add(old.type);
            }
        }
        // A generic caption and its revealed name can refer to the same stage.
        if(names.Any(pool.Contains)&&names.Count(Generic)<=1)names.RemoveWhere(Generic);
        return names.Count==1?(names.Single(),best%10000>=200&&best%100==0):("",false);
    }
    internal static bool Trusted(Board? b,int f,bool video=false)=>b!=null&&b.floor==f&&b.template=="sami"&&b.observed&&
        b.auto&&!b.rewrite&&b.source==(video?"录像 · 已复核":"窗口 · 可见节点")&&b.Valid()&&!b.nodes.Any(n=>n.manual);
    static string Winner(IEnumerable<string> input){
        var counts=input.GroupBy(s=>s).OrderByDescending(g=>g.Count()).ToList();
        return counts.Count>0&&counts[0].Count()>=2&&(counts.Count==1||counts[1].Count()<counts[0].Count())?counts[0].Key:"";
    }
    internal static bool InRegion(Stage s,int f)=>s.floors.Contains(f)||f==7&&s.floors.Contains(6)&&s.kind is "普通" or "紧急";
    internal static HashSet<string> Pool(int floor)=>Catalog.Stages.Where(s=>(s.kind is "普通" or "紧急")&&InRegion(s,floor))
        .Select(s=>s.name).ToHashSet();

    // Paired labels must register in both directions. Ambiguous repeated motifs,
    // divergent incident links and weak anchors cannot create ground truth.
    internal static int Align(Board a,int i,Board b){
        if(a.floor!=b.floor||a.floor==8||i<0||i>=a.nodes.Count||a.rewrite||b.rewrite)return -1;
        var pool=Pool(a.floor);
        int Unique(Board left,int at,Board right){
            var x=left.nodes[at];int hit=-1;
            for(int j=0;j<right.nodes.Count;j++){
                var y=right.nodes[j];
                if(x.manual||y.manual||Math.Abs(x.y-y.y)>=.026)continue;
                if(x.type!=y.type&&!CanReveal(x.type,y.type,pool)&&!CanReveal(y.type,x.type,pool))continue;
                int score=Fit(left,x,right,y,pool,true);
                if(score%10000/100<2||LinkConflict(left,at,right,j))continue;
                if(hit>=0)return -1;
                hit=j;
            }
            return hit;
        }
        int into=Unique(a,i,b);
        return into>=0&&Unique(b,into,a)==i?into:-1;
    }
    static bool LinkConflict(Board a,int i,Board b,int j){
        // Missing edges alone are not a contradiction. If both maps show paths on
        // the same side of the target they must agree on destination offsets.
        HashSet<(int,int)> Directions(Board m,int p)=>m.edges.Where(e=>e.Contains(p)).Select(e=>{
            var n=m.nodes[e[0]==p?e[1]:e[0]];var o=m.nodes[p];
            return ((int)Math.Round((n.x-o.x)/PublicRoutes.DX),(int)Math.Round((n.y-o.y)/PublicRoutes.DY*2));
        }).ToHashSet();
        var aa=Directions(a,i);var bb=Directions(b,j);
        return aa.Any(p=>bb.Any(q=>p.Item1==q.Item1&&(p.Item1!=0||Math.Sign(p.Item2)==Math.Sign(q.Item2)))&&!bb.Contains(p))||
            bb.Any(p=>aa.Any(q=>p.Item1==q.Item1&&(p.Item1!=0||Math.Sign(p.Item2)==Math.Sign(q.Item2)))&&!aa.Contains(p));
    }
    static string Recall(Board b,int i,Board[] local,HashSet<string> pool){
        var seen=new HashSet<string>();
        foreach(var map in local){
            int j=Align(b,i,map);
            if(j>=0&&CanReveal(b.nodes[i].type,map.nodes[j].type,pool))seen.Add(map.nodes[j].type);
        }
        if(seen.Any(pool.Contains)&&seen.Count(Generic)<=1)seen.RemoveWhere(Generic);
        return seen.Count==1?seen.Single():"";
    }
    // A paid move can hide both the next column and an OCR caption. Only
    // offer a separate local clue when the entire connected view agrees.
    // This never participates in Align, the journal, predictions or pricing.
    static string Faded(Board b,int at,Board[] local,HashSet<string> pool){
        var v=b.nodes[at];
        if(v.type!=KeyNodes.Mystery||!Trusted(b,b.floor)||b.nodes.Count<4||b.nodes.Any(s=>s.type=="未知")||
            b.edges.Count<3||b.edges.Count(e=>e.Contains(at))<2||b.inferred is not {Count:0})return "";
        var connected=new HashSet<int>{at};
        var fringe=new Queue<int>();fringe.Enqueue(at);
        while(fringe.TryDequeue(out int p)){
            foreach(var edge in b.edges.Where(e=>e.Contains(p)))foreach(int a in edge)
                if(connected.Add(a))fringe.Enqueue(a);
        }
        if(connected.Count!=b.nodes.Count)return "";
        var seen=new HashSet<string>();
        foreach(var old in local){
            if(old.nodes.Count!=b.nodes.Count||old.edges.Count!=b.edges.Count||old.inferred is not {Count:0})continue;
            for(int j=0;j<old.nodes.Count;j++){
                var n=old.nodes[j];
                if(Math.Abs(v.y-n.y)>=.015||!NonBattle(n.type))continue;
                double dx=n.x-v.x;
                var ids=b.nodes.Select(a=>old.nodes.FindIndex(z=>Math.Abs(a.y-z.y)<.015&&Math.Abs(a.x+dx-z.x)<.015)).ToArray();
                if(ids.Any(i=>i<0)||ids.Distinct().Count()!=ids.Length||
                    b.edges.Any(e=>!old.edges.Any(u=>u.Contains(ids[e[0]])&&u.Contains(ids[e[1]]))))continue;
                int score=Fit(b,v,old,n,pool,true);
                if(score/10000<2||score%10000/100<1||!b.edges.Any(e=>e.Contains(at)&&
                    e.Any(k=>Generic(b.nodes[k].type)&&pool.Contains(old.nodes[ids[k]].type))))continue;
                seen.Add(n.type);
            }
        }
        return seen.Count==1?seen.Single():"";
    }
    static (string,int) RankedVote(Board b,int i,Board[] maps,HashSet<string> pool){
        var target=b.nodes[i];
        var votes=new Dictionary<string,int>();
        for(int k=0;k<maps.Length;k++){
            var map=maps[k];
            for(int j=0;j<map.nodes.Count;j++){
                var old=map.nodes[j];
                if(Math.Abs(target.y-old.y)>=.026||Generic(old.type)||!CanReveal(target.type,old.type,pool))continue;
                int score=Fit(b,target,map,old,pool,false);
                int names=score%10000/100;
                bool structure=target.type==KeyNodes.Mystery&&score>=20000&&names<2;
                if(names<2&&!structure||LinkConflict(b,i,map,j))continue;
                if(structure){
                    // A pair of identical routes can still be useful when only the
                    // combat titles differ. Require two *visible* neighbors on the links.
                    double dx=old.x-target.x;
                    int anchors=b.edges.Where(e=>e.Contains(i)).Select(e=>b.nodes[e[0]==i?e[1]:e[0]]).Distinct()
                        .Count(a=>!Hidden(a.type)&&a.type!="未知"&&map.edges.Where(e=>e.Contains(j))
                        .Select(e=>map.nodes[e[0]==j?e[1]:e[0]]).Any(z=>!Hidden(z.type)&&z.type!="未知"&&
                            Math.Abs(z.x-a.x-dx)<.03&&Math.Abs(z.y-a.y)<.026&&
                            (z.type==a.type||pool.Contains(z.type)&&pool.Contains(a.type))));
                    if(anchors<2)continue;
                }
                bool paired=false;
                for(int l=k-1;l>=0;l--){
                    if(!maps[l].nodes.Any(v=>v.type==target.type))continue;
                    int before=Align(map,j,maps[l]);
                    if(before>=0&&maps[l].nodes[before].type==target.type){paired=true;break;}
                }
                int grade=structure?0:(paired?16:0)+(score>=10000?8:0)+Math.Min(3,names)*2;
                votes[old.type]=Math.Max(grade,votes.GetValueOrDefault(old.type));
            }
        }
        if(votes.Count!=1)return ("",0);
        return (votes.First().Key,votes.First().Value);
    }
    public static MemoryReport Analyze(Run current,Board board,IEnumerable<Run> history,bool focus=false){
        var r=new MemoryReport();int f=board.floor;
        if(!Catalog.Sami||board.template!="sami"||!board.Valid())return r;
        if(current.Ignores(f)){r.Altered=true;return r;}
        var pool=Pool(f);
        r.Pool=pool.ToArray();
        int index=current.Steps.FindLastIndex(s=>ReferenceEquals(s.board,board));
        if(index<0)index=current.Steps.Count;
        int cut=IceChange.Cut(current,f,index,board);
        r.Altered=cut>=0||board.rewrite;
        var local=current.Steps.Take(index).Skip(cut+1).Select(s=>s.board)
            .Where(b=>Trusted(b,f)).Cast<Board>().ToArray();
        if(!r.Altered){
            r.Watch=KeyNodes.Watch(board,local);
            var watch=FilmStudy.Watch(board,local,current.Difficulty);
            if(watch!="")r.Watch=watch;
            string evidence=SameFloor.Watch(board,local,current.Difficulty);
            if(evidence!="")r.Watch=evidence;
        }
        r.Views=local.Length+(Trusted(board,f)&&index>cut?1:0);
        IEnumerable<Step> BeforeChange(Run prior){
            if(prior.Id<0)return prior.Steps.TakeWhile(s=>!ChangesNodes(s,f));
            int end=IceChange.Cut(prior,f,prior.Steps.Count,first:true);
            return end<0?prior.Steps:prior.Steps.Take(end);
        }
        var runs=history.Where(h=>h.Id!=0&&h.Id<current.Id&&!h.Ignores(f)&&
            (h.Difficulty<0||current.Difficulty<0||current.Difficulty==h.Difficulty)).DistinctBy(h=>h.Id)
            .Select(h=>(game:h,maps:BeforeChange(h).Select(s=>s.board)
                .Where(b=>Trusted(b,f,h.Id<0)).Cast<Board>().ToArray()))
            .Where(t=>t.maps.Length>0).ToArray();
        r.Runs=runs.Length;
        r.Seen=runs.SelectMany(t=>t.maps.SelectMany(m=>m.nodes.Select(n=>n.type)).Where(pool.Contains).Distinct())
            .GroupBy(n=>n).OrderByDescending(g=>g.Count()).Take(4).Select(g=>g.Key+" "+g.Count()+" 局").ToArray();
        for(int i=0;i<board.nodes.Count;i++){
            var n=board.nodes[i];if(!Target(n.type)||n.manual||focus&&n.type!=KeyNodes.Mystery)continue;
            var hint=r.Hints[i]=new MemoryHint();
            // The optional labyrinth may recur multiple times with unrelated layouts.
            if(f==8){if(!r.Altered)hint.Prior=PublicRoutes.Infer(board,i).Note;continue;}
            if(index<=cut)continue;
            if(board.rewrite)continue;
            if(!board.source.StartsWith("导入")){
                hint.Recall=Recall(board,i,local,pool);
                if(hint.Recall=="")hint.Trace=Faded(board,i,local,pool);
            }
            if(r.Altered||hint.Trace!="")continue;
            var prior=PublicRoutes.Infer(board,i);
            hint.Prior=prior.Note;
            bool conflict=false;
            var oldVotes=new List<string>();
            var evidence=new List<(string name,int grade)>();
            foreach(var (game,maps) in runs){
                if(game.Id>0){
                    var old=Vote(board,n,maps,pool,false).answer;
                    if(old!="")oldVotes.Add(old);
                }
                var (answer,grade)=RankedVote(board,i,maps,pool);
                if(answer==""||game.Id<0&&grade<16)continue;
                if(!prior.Permits(answer)){if(prior.Unique!="")conflict=true;continue;}
                if(current.Difficulty>=0&&game.Difficulty==current.Difficulty)grade++;
                evidence.Add((answer,grade));
                hint.Votes[answer]=hint.Votes.GetValueOrDefault(answer)+1;
                if(grade>=4)hint.Exact++;
                if(grade>=16)hint.Paired++;
            }
            hint.Legacy=Winner(oldVotes);
            // Prefer a stratum supported by multiple independent runs. Do not break ties
            // using weaker observations and do not train on any prediction or summary.
            // Weak matches never overturn a stronger match. Without named support,
            // require unanimous evidence from at least three independent games.
            if(evidence.Any(e=>e.grade>=4))evidence.RemoveAll(e=>e.grade<4);
            int tier=evidence.Select(e=>e.grade).OrderByDescending(g=>g).Skip(1).FirstOrDefault();
            var strongest=evidence.Where(e=>e.grade>=tier).Select(e=>e.name).ToArray();
            string lead=tier<4&&(strongest.Length<3||strongest.Distinct().Count()!=1)?"":Winner(strongest);
            if(lead!=""&&evidence.Where(e=>e.grade>tier).All(e=>e.name==lead)){
                hint.Lead=lead;
                hint.Basis=(tier>=16?"揭晓配对":tier>=8?"连线与邻点":tier>=4?"同名邻点":"同路双连线")+" · "+strongest.Count(s=>s==lead)+"/"+strongest.Length+" 局支持";
            }
            if(prior.Unique!=""){
                if(!conflict&&evidence.All(e=>e.name==prior.Unique)){
                    hint.Lead=prior.Unique;hint.Basis=prior.Note;
                }else{hint.Lead="";hint.Prior="路线与历史样本冲突，等待揭晓。";}
            }
            if(hint.Recall==""&&hint.Lead==""&&!conflict&&n.type==KeyNodes.Mystery){
                if(current.Difficulty==15&&hint.Total==0)hint.ScoutScores=TrainedCoach.Node(board,i,local,prior,hint);
                var sample=FilmStudy.Infer(board,i,current.Difficulty,prior);
                if(sample.Candidate!=""&&hint.Votes.Keys.All(sample.Candidate.Split('、').Contains)){
                    hint.Film=sample.Candidate;hint.FilmNote=sample.Note;hint.Reference=sample.Evidence;
                }else if(sample.Candidate==""&&sample.Evidence!=null&&hint.Total==0){
                    hint.FilmNote=sample.Note;hint.Reference=sample.Evidence;
                }
            }
            hint.Votes=hint.Votes.OrderByDescending(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal)
                .ToDictionary(x=>x.Key,x=>x.Value);
        }
        return r;
    }
}
