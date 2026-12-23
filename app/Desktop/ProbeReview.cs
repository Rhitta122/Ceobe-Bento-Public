namespace Tide;

// Only which scores could be evaluated and which met their thresholds,
// in AnnualStudy.Priority order. Stored at the first trusted observation.
// It is not a record that a player saw an alert. It is not a vote.
public sealed record ProbeMark(int Model,int Mask,int Flags)
{
    [System.Text.Json.Serialization.JsonIgnore]
    internal bool Valid=>Model is 82 or 110&&Mask is >0 and <=15&&Flags>=0&&(Flags&~Mask)==0;
}

internal static class ProbeReview {
    internal static ProbeMark? Record(Run r,Board b,int i,MemoryHint h){
        if(!Catalog.Sami||r.Id<0||r.Done||r.Difficulty!=15||b.floor is <2 or >5||r.Ignores(b.floor)||
            !SamiMemory.Trusted(b,b.floor)||b.inferred is not {Count:0}||i<0||i>=b.nodes.Count||
            b.nodes[i].type!=KeyNodes.Mystery||b.nodes[i].current||h.Recall!=""||h.Lead!=""||h.Trace!=""||h.Total!=0||
            h.ScoutScores is not {Length:5} scores||!TrainedCoach.Ready)return null;
        int mask=0,flags=0;
        for(int j=0;j<4;j++){
            double p=scores[j],cut=TrainedCoach.Gate(h,j);
            if(p==-1||r.MerchantGone&&AnnualStudy.Priority[j]==KeyNodes.Shop)continue;
            if(!(p is >=0 and <=1)||!(cut is >0 and <=1))return null;
            mask|=1<<j;
            if(p>=cut)flags|=1<<j;
        }
        return mask==0?null:new(h.ScoutCuts==null?82:110,mask,flags);
    }
    internal sealed record Entry(Run Owner,FogTrial Q,Board Before,Board? After,ProbeMark Mark){
        internal bool Applies(int n)=>n is >=0 and <4&&(Mark.Mask&(1<<n))!=0;
        internal bool Called(int n)=>Applies(n)&&(Mark.Flags&(1<<n))!=0;
        internal string Result(int n)=>!Applies(n)?"未计":After==null?"待揭晓":
            Called(n)?Q.Answer==AnnualStudy.Priority[n]?"相符":"误报":
                Q.Answer==AnnualStudy.Priority[n]?"漏报":"其余";
        internal string Position{
            get{var v=Before.nodes[Q.Node];return (v.col+1)+" 列 "+(v.row+1)+" 行";}
        }
    }
    internal sealed record Summary(int Total,int Rated,int Match,int Extra,int Missed,int Pending,int Waiting){
        internal int Alerts=>Match+Extra+Pending;
    }
    internal static Summary Count(IEnumerable<Entry> all,int n){
        var rows=all.Where(x=>x.Applies(n)).ToArray();
        int Hit(string s)=>rows.Count(x=>x.Result(n)==s);
        return new(rows.Length,rows.Count(x=>x.After!=null),Hit("相符"),Hit("误报"),Hit("漏报"),
            rows.Count(x=>x.After==null&&x.Called(n)),Hit("待揭晓"));
    }
    internal static IEnumerable<Entry> Read(Run r){
        if(!Catalog.Sami||r.Difficulty!=15||r.Id<0)yield break;
        var source=r.ActiveForecasts.Where(q=>q!=null&&!q.Excluded&&q.Area is >=2 and <=5&&q.Fog==KeyNodes.Mystery).ToArray();
        var before=source.GroupBy(q=>(q.Step,q.Node)).ToDictionary(k=>k.Key,k=>k.Count());
        var after=source.Where(q=>q.Known).GroupBy(q=>(q.Reveal,q.RevealedNode)).ToDictionary(k=>k.Key,k=>k.Count());
        foreach(var q in source.Reverse()){
            if(q.Search is not {Valid:true} mark||q.Votes!=0||q.Guess!=""||q.Step<0||q.Step>=r.Steps.Count||
                before[(q.Step,q.Node)]!=1||r.Steps[q.Step].board is not {} a||!SamiMemory.Trusted(a,q.Area)||
                a.inferred is not {Count:0}||q.Node<0||q.Node>=a.nodes.Count||a.nodes[q.Node].type!=KeyNodes.Mystery||
                a.nodes[q.Node].current)continue;
            if(!q.Known){
                if(q.Reveal==-1&&q.RevealedNode==-1&&q.Answer=="")yield return new(r,q,a,null,mark);
                continue;
            }
            if(q.Reveal>=r.Steps.Count||after[(q.Reveal,q.RevealedNode)]!=1||
                r.Steps[q.Reveal].board is not {} b||!SamiMemory.Trusted(b,q.Area)||
                q.RevealedNode<0||q.RevealedNode>=b.nodes.Count||b.nodes[q.RevealedNode].type!=q.Answer||
                !SamiMemory.CanReveal(q.Fog,q.Answer,SamiMemory.Pool(q.Area))||SamiMemory.Align(a,q.Node,b)!=q.RevealedNode)continue;
            yield return new(r,q,a,b,mark);
        }
    }
}
