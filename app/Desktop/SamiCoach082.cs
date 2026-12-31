using System.Security.Cryptography;
namespace Tide;

// N15 only. The model never receives a future board, an audited answer or a journal.
internal static class TrainedCoach {
    record Model(double[][] prior,int mode,Dictionary<string,double[]> beta);
    record Hire(string ticket,bool promote,string actor,int count,int total,Dictionary<string,int[]> links);
    record Bundle(int schema,string source,string[] labels,string[] training,Model model,double[] focus,
        double weight,double discount,Hire[] draft);
    const string Expected="FBE9C238A909C1E9ADA793B306E02F952A0E1479EAE308750158DB0533879BFD";
    const string CoachId="data/sami/sami-coach-082.json",UpdateId="data/sami/upgrade11.json";
    static readonly Lazy<Bundle?> selected=new(()=>Load(ModelResources.Active));
    static Bundle? Data=>selected.Value;
    internal static bool Ready=>Data!=null;
    const string UpdateHash="2D2558E07D98E3BCA331C762D279AA10956E2186F4800A780364BABC91543B1C";
    static readonly Lazy<RankPolicy?> updated=new(()=>ReadUpdate(Data,ModelResources.Active));
    internal static RankPolicy? Upgrade=>updated.Value;
    internal static bool Compatible(Pantry.View view)=>ReadUpdate(Load(view),view)!=null;
    static RankPolicy? ReadUpdate(Bundle? Data,Pantry.View? view){
        if(Data==null)return null;
        try{
            var asset=view?.Files.GetValueOrDefault(UpdateId);
            string path=asset?.path??ResourceSource.Original(UpdateId);
            if(!File.Exists(path)||new FileInfo(path).Length is <=0 or >1200000)return null;
            return RankPolicy.Read(File.ReadAllBytes(path),asset?.sha256.ToUpperInvariant()??UpdateHash,view?.Files.GetValueOrDefault(CoachId)?.sha256.ToUpperInvariant()??Expected,Data.labels,Data.focus);
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){return null;}
    }
    internal static double Gate(MemoryHint hint,int item)=>item is >=0 and <4&&Data!=null?
        hint.ScoutCuts is {Length:4} local?local[item]:Data.focus[item]:double.PositiveInfinity;
    static Bundle? Load(Pantry.View? view){
        try{
            if(!AnnualStudy.Ready)return null;
            var asset=view?.Files.GetValueOrDefault(CoachId);
            string file=asset?.path??ResourceSource.Original(CoachId);
            if(!File.Exists(file)||new FileInfo(file).Length>1000000)return null;
            byte[] bytes=File.ReadAllBytes(file);
            if(Convert.ToHexString(SHA256.HashData(bytes))!=(asset?.sha256.ToUpperInvariant()??Expected)||
               asset==null&&File.ReadAllText(Path.ChangeExtension(file,"sha256")).Trim()!=Expected)return null;
            var d=JsonSerializer.Deserialize<Bundle>(bytes);
            var dev=AnnualStudy.Parts.Select(x=>x.bv).Except(AnnualStudy.Data!.holdout).ToHashSet();
            if(d==null||d.schema!=1||d.source!=AnnualStudy.Digest||d.training.Length!=62||!dev.SetEquals(d.training)||
               !d.labels.SequenceEqual(AnnualStudy.Priority.Append("其余"))||d.model.mode!=4||
               d.model.prior.Length!=4||d.model.prior.Any(x=>x.Length!=5||x.Any(v=>v<=0||!double.IsFinite(v)))||
               d.model.beta.Values.Any(x=>x.Length!=5||!x.All(double.IsFinite))||
               d.focus.Length!=4||d.focus.Any(t=>t is <0 or >1)||d.discount is <0 or >1||d.weight is <0 or >1||
               d.draft.Any(a=>a.count<1||a.total<a.count||a.links.Values.Any(v=>v.Length!=2||v[0]<2||v[1]<v[0])))return null;
            return d;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or ArgumentException){return null;}
    }

    internal static double[] Predict(FilmStudy.Pattern p,int k,int known){
        if(Data==null||p.Floor is <2 or >5||k<0||k>=p.Shape.Length)return Array.Empty<double>();
        var m=Data.model;
        string s=p.Shape,f="f"+p.Floor;
        double[] z=m.prior[p.Floor-2].Select((v,j)=>Math.Log(v*((known&(1<<j))==0?1:.25))).ToArray();
        void Add(string key){
            if(m.beta.TryGetValue(key,out var w))for(int i=0;i<5;i++)z[i]+=w[i];
        }
        void Detail(string key){Add(key);Add(f+":"+key);}
        Add(f);Add("q"+s.Count(c=>c=='?'));Add("n"+s.Length);Add("b"+s.Count(c=>c=='战'));
        Add(s.Contains('命')?"m1":"m0");Add("c"+s);
        Detail(k==0?"posu":k==s.Length-1?"posd":"posm");Detail("r"+k);
        Detail("up"+(k==0?'-':s[k-1]));Detail("down"+(k+1==s.Length?'-':s[k+1]));
        int count=0;
        for(int i=0;i<4;i++)if((known&(1<<i))!=0){Detail("s"+i);count++;}
        Detail("seen"+count);
        Detail("v"+p.Vertical.Where((ch,i)=>ch=='1'&&(i==k-1||i==k)).Count());
        if("1234".Contains(p.Left[k]))Detail("left"+p.Left[k]);
        if("1234".Contains(p.Right[k]))Detail("right"+p.Right[k]);
        double max=z.Max();var v=z.Select(x=>Math.Exp(x-max)).ToArray();double sum=v.Sum();
        return v.Select(x=>x/sum).ToArray();
    }
    internal static double[]? Node(Board b,int index,Board[] earlier,PublicRoutes.Prior prior,MemoryHint? hint=null){
        if(hint!=null)hint.ScoutCuts=null;
        if(!Ready||prior.Unique.Length>0||b.floor is <2 or >5||b.inferred is not {Count:0}||!SamiMemory.Trusted(b,b.floor))return null;
        var pattern=FilmStudy.Observed(b,index,15,out int row);
        if(pattern==null)return null;
        int mask=0;
        foreach(var prev in earlier.Where(a=>SamiMemory.Trusted(a,b.floor)&&(b.time-a.time).TotalSeconds>=1))
            foreach(var n in prev.nodes){
                int j=Array.IndexOf(AnnualStudy.Priority,n.type);
                if(j>=0)mask|=1<<j;
            }
        var p=Predict(pattern,row,mask);
        if(hint!=null&&b.ScoutSight!=null&&Upgrade is {} policy){
            var view=new NodeKernel.View(b.floor,row+1,pattern.Shape,pattern.Vertical,pattern.Left,pattern.Right,mask,0,0,0,new());
            if(policy.Apply(view,b.ScoutSight,p))hint.ScoutCuts=(double[])policy.thresholds.Clone();
        }
        for(int j=0;j<4;j++)if(!prior.Permits(AnnualStudy.Priority[j]))p[j]=-1;
        return p;
    }

    // A hypothetical search cannot add a target to the real route or spend a point.
    internal static string Scout(Board b,MemoryReport report,int start,int selected,int option,int? cash,
        RouteChanges changes,Func<int,string> position){
        if(Data==null||report.Altered||b.inferred is not {Count:0}||option is <2 or >5||changes.Count+changes.Skipped+changes.Marked!=0||
            start<0||start>=b.nodes.Count||!SamiMemory.Trusted(b,b.floor))return "";
        int goal=option-2;string name=Data.labels[goal];
        // Reserve for the tree separately. Every vertical step spends one
        // point, in either direction. Never pre-credit a possible outcome.
        int budget=cash is >=0 and <=99?cash.Value:0,reserve=goal==2?1:0;
        var graph=SamiRoute.Graph(b);
        double Score(int i)=>b.nodes[i].type==KeyNodes.Mystery&&!b.nodes[i].current&&
            report.Hints.TryGetValue(i,out var hint)&&hint.ScoutScores is {Length:5} p?p[goal]:-1;
        bool Real(int i)=>b.nodes[i].type==name||report.Hints.TryGetValue(i,out var h)&&h.Recall==name;
        if(graph[start].Any(e=>Real(e.To)))return "";
        var near=graph[start].Where(e=>!e.Vertical&&b.nodes[e.To].col==b.nodes[start].col+1&&
            Math.Abs(b.nodes[e.To].x-b.nodes[start].x-PublicRoutes.DX)<.043&&!changes.CheckDiagonal(start,e.To)&&Score(e.To)>=0)
            .Select(e=>e.To).OrderBy(i=>b.nodes[i].y).ToArray();
        bool flagged(int i)=>report.Hints.TryGetValue(i,out var h)&&Score(i)>=Gate(h,goal);
        if(near.Length==0||near.Length==1&&selected!=near[0])return "";
        if(reserve>budget)return "想进迷境要另留 1 点。先核对抗干扰，暂不推荐问号。";
        var plans=new List<(int at,int check,int cost,double value)>();
        var exits=new List<string>();
        var column=b.nodes.Where(n=>n.col==b.nodes[near[0]].col).OrderBy(n=>n.y).ToList();
        if(column.Count is <2 or >4)return "";
        int moves=Math.Min(column.Count-1,budget-reserve);
        int Row(int i)=>column.IndexOf(b.nodes[i])+1;
        foreach(int i in near){
            var path=new Dictionary<int,int>{{i,0}};
            for(int d=1;d<=moves;d++)
                foreach(int j in path.Where(t=>t.Value==d-1).Select(t=>t.Key).ToArray())
                    foreach(var edge in graph[j].Where(e=>e.Vertical)){
                        if(Real(edge.To))return "";
                        if(Score(edge.To)>=0)path.TryAdd(edge.To,d);
                    }
            var links=path.Where(t=>t.Value>0).OrderBy(t=>t.Value).ThenBy(t=>Row(t.Key))
                .Select(t=>$"第{Row(t.Key)}格（{t.Value}点）").ToArray();
            if(links.Length>0)exits.Add($"从上第{Row(i)}格可接"+string.Join("或",links));
            var aim=path.Where(t=>flagged(t.Key)).OrderBy(t=>t.Value).ThenByDescending(t=>Score(t.Key)).ToArray();
            if(aim.Length==0||aim[0].Value>0&&near.Contains(aim[0].Key))continue;
            plans.Add((i,aim[0].Key,aim[0].Value,path.Sum(t=>Score(t.Key)*Math.Pow(Data.discount,t.Value))));
        }
        string options=exits.Count==0?"":"\n实线纵移 · "+string.Join("。",exits)+"。";
        string limit=reserve>0?"\n进迷境另留 1 点。":"";
        if(near.Length==1&&plans.Count==0&&exits.Count==0)return "";
        if(plans.Count==0)return "探路参考 · 暂时看不出哪条路更可能遇到"+name+"，先看明牌。"+options+limit;
        // Density is a column cue. More connected paths must never be
        // presented as evidence that the node is on a particular row.
        if(goal==3&&Upgrade?.methods[goal]=="density"&&plans.Any(p=>
            report.Hints.TryGetValue(p.check,out var h)&&h.ScoutCuts is {Length:4})){
            string scope=column.Count(n=>n.type==KeyNodes.Mystery)>1?"同列问号同分，不能定位到某一格。":"只能提示到列。";
            return $"探路参考 · 前方一列有{name}弱线索。"+scope+"先看明牌，别为猜测花点。"+options;
        }
        var best=plans.OrderByDescending(x=>x.value).ThenBy(x=>x.cost).ThenByDescending(x=>Score(x.at)).First();
        string move=best.cost==0?"向前可核对":$"由{position(best.at)}纵移需 {best.cost} 点";
        if(reserve>0&&best.cost>0)limit+=$"若揭晓为树篱并入洞，共需 {best.cost+1} 点。";
        return $"探路参考 · {position(best.check)}有{name}弱线索。{move}。"+
            (goal==1?"行商误报多。":"")+"别为猜测花点。"+options+limit;
    }

    static Hire? Find(Run r,BossGuide.Pick p){
        if(Data==null||r.Difficulty!=15||!BossGuide.Active(r)||!p.Enough||p.Temporary||p.Direct||
            p.Lost.Length!=0||p.Gains.Length==0||p.Score<=0||p.Promote&&BossGuide.Rank(r,p.Person.name)<0)return null;
        return Data.draft.FirstOrDefault(d=>d.ticket==p.Person.job&&d.promote==p.Promote&&d.actor==p.Person.name);
    }
    static double Value(Hire h,string[] roster){
        double p=(double)h.count/h.total;
        var a=h.links.Where(t=>t.Value[1]>=3&&roster.Contains(t.Key))
            .Select(t=>(t.Value[0]+4*p)/(t.Value[1]+4)).ToArray();
        return a.Length==0?p:p+Data!.weight*(a.Average()-p);
    }
    // Only break an exact tie within a single ticket and action. Preserve the
    // previous ordering for unrecorded, temporary or unaffordable options.
    internal static BossGuide.Pick[] TieBreak(Run run,BossGuide.Pick[] ordered){
        if(run.Difficulty!=15||Data==null||ordered.Length<2||ordered.Select(p=>p.Person.job).Distinct().Count()!=1)return ordered;
        var roster=BossGuide.Available(run);
        var result=ordered.ToArray();
        foreach(var g in ordered.Select((p,i)=>(p,i,h:Find(run,p))).Where(x=>x.h!=null)
            .GroupBy(x=>(x.p.Promote,x.p.Score,x.p.Cost))){
            if(g.Count()<2)continue;
            var sorted=g.OrderByDescending(x=>Value(x.h!,roster)).ToArray();
            int j=0;
            foreach(var old in g)result[old.i]=sorted[j++].p;
        }
        return result;
    }
    internal static string Pairing(Run run,BossGuide.Pick pick){
        if(Find(run,pick) is not {} item)return "";
        var roster=BossGuide.Available(run);
        var pair=item.links.Where(t=>t.Value[1]>=3&&roster.Contains(t.Key))
            .OrderByDescending(t=>t.Value[1]).ThenBy(t=>t.Key,StringComparer.Ordinal).FirstOrDefault();
        if(pair.Key==null)return "";
        return $"同券参考 · 已有{pair.Key}时，{pair.Value[1]} 稿中有 {pair.Value[0]} 稿随后{pick.Action}{item.actor}。";
    }
}
