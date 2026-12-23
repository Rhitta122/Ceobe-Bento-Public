using BG=Tide.BossGuide;
using KB=Tide.TacticLibrary;
using System.Security.Cryptography;
namespace Tide;

// Two different targets. Public clips measure recurrence in the annotated material.
// Personal outcomes measure the user's own usefulness ratings, never victory.
internal sealed class TacticTrainer {
    internal record Observation(string Bv,string Stage,string Actor);
    internal record Fit(string Stage,int Videos,int Samples,double PooledLoss,double StageLoss){
        internal bool Pass=>Videos>=5&&StageLoss<PooledLoss;
    }
    internal record Coef(string Stage,string Actor,int Support,double Pooled,double Conditional,double Prior);
    internal record Corpus(Observation[] Rows,Fit[] Folds,Coef[] Weights,string Version,int Vocabulary);
    internal record Feedback(long Run,string Stage,string Actor,int Value);
    internal record Audit(int Count,double Original,double Personal){
        internal bool Hold=>Count==8&&Personal>Original+.02;
        internal string Text=>Count<8?$"跨局复核 {Count} / 8":$"最近 8 次复核 · 原始误差 {Original:F3}，个人误差 {Personal:F3}"+(Hold?"。个人调分已暂停，继续收集反馈。":"。");
    }
    internal record Weight(string Stage,string Actor,int Support,double Prior,int Good,int Bad,int Points,Audit Check){
        internal string Signed=>Points.ToString("+0;-0;0");
        internal string Reason=>string.Join(" · ",new[]{
            Support>0?$"同关部署 {Support} 稿":"",
            Good+Bad>0?$"实测 {Good} 次有帮助、{Bad} 次没帮上":"",
            Check.Hold?"已退回公开权重":""
        }.Where(s=>s.Length>0));
    }
    internal record Trace(int Original,Weight Learned);
    // Each fold removes the entire BV including all parts and all other stages.
    // Floating point accumulation and ordering are deterministic across reloads.
    static readonly string[] Vocabulary=BG.Plays.Select(p=>p.name).Distinct().OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    static readonly string[] Stages=KB.Stages.Skip(1).ToArray();
    internal static readonly Corpus Public=Train(KB.All,AnnualStudy.Data?.holdout);
    internal static Corpus Train(IEnumerable<KB.Entry> entries,string[]? holdout){
        var blocked=holdout?.ToHashSet();
        var rows=entries.Where(e=>blocked!=null&&!blocked.Contains(e.bv)&&e.tag=="slot"&&Stages.Contains(e.stage)
                &&Vocabulary.Contains(e.actor)&&e.cost1>e.cost2&&e.cost2>=0&&e.free1==e.free2+1)
            .Select(e=>new Observation(e.bv,e.stage,e.actor)).Distinct().OrderBy(e=>e.Bv,StringComparer.Ordinal)
            .ThenBy(e=>e.Stage,StringComparer.Ordinal).ThenBy(e=>e.Actor,StringComparer.Ordinal).ToArray();
        int k=Vocabulary.Length;
        // Dirichlet smoothing with a shared prior of ten pseudo-observations per stage.
        (int count,double g,double q) Predict(Observation[] sample,string stage,string actor){
            int n=0,c=0,total=0;
            foreach(var r in sample){
                if(r.Actor==actor)n++;
                if(r.Stage==stage){total++;if(r.Actor==actor)c++;}
            }
            double g=(n+1.0)/(sample.Length+k);
            return(c,g,(c+10*g)/(total+10));
        }
        var fits=new List<Fit>();var weights=new List<Coef>();
        foreach(var stage in Stages){
            var cases=rows.Where(r=>r.Stage==stage).ToArray();
            if(cases.Length==0)continue;
            double gLoss=0,sLoss=0;
            var groups=cases.GroupBy(r=>r.Bv).ToArray();
            foreach(var group in groups){
                var train=rows.Where(r=>r.Bv!=group.Key).ToArray();
                var losses=group.Select(o=>Predict(train,stage,o.Actor)).ToArray();
                // Equal weight per post, even if many clips were reviewed in it.
                gLoss-=losses.Average(x=>Math.Log(x.g));
                sLoss-=losses.Average(x=>Math.Log(x.q));
            }
            var fit=new Fit(stage,groups.Length,cases.Length,gLoss/groups.Length,sLoss/groups.Length);
            fits.Add(fit);
            foreach(string actor in cases.Select(o=>o.Actor).Distinct().OrderBy(a=>a,StringComparer.Ordinal)){
                var (n,g,q)=Predict(rows,stage,actor);
                // A single sighting has zero impact. A modest, bounded prior, not a win estimate.
                double prior=!fit.Pass||n<2?0:12*Math.Max(0,(q-g)/(q+g))*Math.Min(1,(n-1)/3.0);
                weights.Add(new(stage,actor,n,g,q,prior));
            }
        }
        var version=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{schema=1,rows,fits,weights,Vocabulary})))[..12];
        return new(rows,fits.ToArray(),weights.ToArray(),version,k);
    }

    internal const string Key="sami-tactic.training.v1";
    const int Limit=5000;
    record FileState(int schema,Feedback[] labels,string hash);
    static string Digest(Feedback[] labels)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(labels)));
    internal readonly Feedback[] Labels;
    internal readonly bool Broken,Paused;
    internal bool Enabled=>!Broken&&!Paused&&Public.Rows.Length>0;
    TacticTrainer(Feedback[] labels,bool paused,bool damaged=false){Labels=labels;Paused=paused;Broken=damaged;}
    internal static TacticTrainer Load(Journal db){
        var state=db.Setting(Key);
        bool paused=db.Setting(Key+".paused","0")!="0";
        if(state=="")return new(Array.Empty<Feedback>(),paused);
        try{
            if(state.Length<=2000000&&JsonSerializer.Deserialize<FileState>(state) is {schema:1,labels:{Length:<=Limit} a} f
                &&Digest(a)==f.hash&&a.All(x=>x!=null&&x.Run>=1&&x.Run<=db.Current.Id&&Stages.Contains(x.Stage)
                    &&Vocabulary.Contains(x.Actor)&&x.Value is 1 or -1)
                &&a.DistinctBy(x=>(x.Run,x.Stage,x.Actor)).Count()==a.Length)return new(a,paused);
        }catch(JsonException){}
        // An unreadable journal must never be replaced by a new empty label set.
        return new(Array.Empty<Feedback>(),paused,true);
    }
    internal static void Pause(Journal db,bool paused)=>db.Set(Key+".paused",paused?"1":"0");
    static void Save(Journal db,Feedback[] a)=>db.Set(Key,JsonSerializer.Serialize(new FileState(1,a,Digest(a))));
    static bool Reviewable(Run r,BG.Plan plan)=>r.Difficulty==15&&Catalog.Sami&&plan.Target.Exact!=null
        &&BG.Resolve(r)?.Exact==plan.Target.Exact&&Stages.Contains(plan.Target.Name);
    internal static bool SameTarget(Run r,BG.Plan plan)=>BG.Active(r)&&Reviewable(r,plan);
    internal static string[] Eligible(Run r,BG.Plan? plan){
        if(r.Id<=0||plan==null||!Reviewable(r,plan))return Array.Empty<string>();
        var roster=BG.Available(r,r.Team.Count>0);
        return plan.Selected.Values.Where(p=>p.slot>=0&&Vocabulary.Contains(p.name)&&roster.Contains(p.name)&&
            BG.Rank(r,p.name)>=p.phase).Select(p=>p.name).Distinct().ToArray();
    }
    internal static bool Rate(Journal db,Run r,BG.Plan? plan,string actor,int value){
        var model=Load(db);
        if(!model.Enabled||!ReferenceEquals(r,db.Current)||value is not (1 or -1)||plan==null||
            !Eligible(r,plan).Contains(actor))return false;
        var label=new Feedback(r.Id,plan.Target.Name,actor,value);
        var rest=model.Labels.Where(x=>x.Run!=r.Id||x.Stage!=label.Stage||x.Actor!=actor).ToArray();
        if(rest.Length>=Limit||model.Labels.Contains(label))return false;
        Save(db,rest.Append(label).ToArray());return true;
    }
    internal static bool Remove(Journal db,Feedback label){
        var model=Load(db);
        if(model.Broken||!model.Labels.Contains(label))return false;
        Save(db,model.Labels.Where(x=>x!=label).ToArray());return true;
    }
    // Beta posterior on signed usefulness. Four prior units prevent a single vote
    // from dominating. Refit from the reversible event log, excluding this run.
    internal Weight Get(string stage,string actor,long before=long.MaxValue){
        var p=Public.Weights.FirstOrDefault(w=>w.Stage==stage&&w.Actor==actor);
        double prior=p?.Prior??0;
        int good=0,bad=0;
        // Exponential forgetting is in *rated encounters for this pair*, never
        // elapsed time or unrelated runs. A change in play style can recover.
        double votes=0,mass=0,decay=Math.Pow(.5,1.0/8);
        double Estimate()=>(4*prior+16*votes)/(4+mass);
        // Rolling, prequential Brier loss. Both predictions are made before reading
        // that run's answer. Keep evaluating the shadow model during fallback.
        var recent=new Queue<(double original,double personal)>();
        foreach(var x in Labels.Where(x=>x.Run<before&&x.Stage==stage&&x.Actor==actor).OrderBy(x=>x.Run)){
            if(good+bad>0){
                double Error(double m)=>Math.Pow((m-16*x.Value)/32,2);
                recent.Enqueue((Error(prior),Error(Estimate())));
                if(recent.Count>8)recent.Dequeue();
            }
            votes=decay*votes+x.Value;mass=decay*mass+1;
            if(x.Value==1)good++;else bad++;
        }
        var audit=recent.Count==0?new Audit(0,0,0):new Audit(recent.Count,recent.Average(t=>t.original),recent.Average(t=>t.personal));
        double mean=audit.Hold?prior:Estimate();
        return new(stage,actor,p?.Support??0,prior,good,bad,(int)Math.Round(mean,MidpointRounding.AwayFromZero),audit);
    }
    static bool CanScore(Run r,BG.Pick p)=>p.Enough&&!p.Check&&p.Cost>=0&&p.Budget==DraftGuide.Hope(r)
        &&p.Budget.HasValue&&!p.Direct&&!p.Temporary&&!p.Person.loan&&p.Score>0&&p.Lost.Length==0&&p.Gains.Length>0
        &&p.Skill.slot>=0&&p.Skill.name==p.Person.name&&p.Skill.phase<=(p.Promote?2:Math.Min(1,BG.Top(p.Person)))
        &&(!p.Promote||BG.Rank(r,p.Person.name) is 0 or 1)
        &&(r.CoachTicket==""||r.CoachTicket==p.Person.job)&&p.Learning==null;

    internal BG.Pick[] Adjust(Run r,BG.Plan plan,BG.Pick[] ranked){
        if(!Enabled||plan.TeamOnly||!SameTarget(r,plan)||ranked.Length==0||ranked.Any(p=>p.Learning!=null)||
            ranked.Select(p=>p.Person.job).Distinct().Count()!=1)return ranked;
        var after=ranked.ToArray();
        // Preserve price and action boundaries. A locked, unpriced, temporary,
        // unsupported or otherwise ineligible row is a barrier to reordering.
        for(int i=0;i<after.Length;){
            if(!CanScore(r,ranked[i])){i++;continue;}
            int start=i;
            do{
                var pick=ranked[i];var w=Get(plan.Target.Name,pick.Person.name,r.Id);
                if(w.Points!=0){
                    int points=Math.Max(1-pick.Score,w.Points);
                    if(points!=0)after[i]=pick with{Score=pick.Score+points,Learning=new(pick.Score,w with{Points=points})};
                }
                i++;
            }while(i<after.Length&&ranked[i].Promote==ranked[start].Promote&&ranked[i].Cost==ranked[start].Cost&&CanScore(r,ranked[i]));
            var sorted=after[start..i].OrderByDescending(x=>x.Score).ToArray();
            sorted.CopyTo(after,start);
        }
        return after;
    }
}
