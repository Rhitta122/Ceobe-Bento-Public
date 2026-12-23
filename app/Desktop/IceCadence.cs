namespace Tide;

// One independent confirmation for an unconfirmed N15 question. The change
// detector's own inspection is a veto only. Neither can advance the other.
internal sealed class IceCadence {
    internal sealed record Window(long Run,int Epoch,Board First,long Started,bool Check);
    Window? pending;
    long cool;
    internal void Drop()=>pending=null;
    internal void Reset(){Drop();cool=0;}
    internal bool Pending=>pending!=null;
    internal static bool Useful(Board? b){
        if(b is not {floor:>=2 and <=5,template:"sami",auto:true,observed:false,rewrite:false,inferred:{Count:0}}
            ||b.source!="可见节点"||!b.Valid()||b.nodes.Count is <4 or >60||b.edges.Count<2||
            !b.nodes.Any(n=>n.type==KeyNodes.Mystery)||b.nodes.Any(n=>n.manual||n.current&&SamiMemory.Hidden(n.type))||
            b.nodes.Count(n=>!SamiMemory.Hidden(n.type)&&n.type!="未知")<2)return false;
        for(int i=0;i<b.nodes.Count;i++)
            if(b.nodes[i].type==KeyNodes.Mystery&&FilmStudy.Observed(b,i,15,out _)!=null)return true;
        return false;
    }
    static bool Permit(Run r,Board b)=>r.Id>=0&&r.Difficulty==15&&!r.Done&&!r.Ignores(b.floor)&&
        !SamiMemory.SameView(r.Map,b)&&IceChange.Cut(r,b.floor,r.Steps.Count)<0;
    internal bool Plan(Run r,int epoch,Board? b,long began,long now,bool allow,bool wait){
        Drop();
        if(!allow||began<cool||now<began||now-began>420||b==null||!Useful(b)||!Permit(r,b))return false;
        pending=new(r.Id,epoch,b,began,wait);cool=began+4600;return true;
    }
    // A missing, late or contradictory inspection cannot count as a success.
    internal void Inspected(long run,int floor,Board? guard,bool veto){
        if(pending is not {Check:true} p)return;
        if(run!=p.Run||p.First.floor!=floor||veto||guard==null||guard.rewrite||!SamiMemory.SameView(p.First,guard))Drop();
        else pending=p with{Check=false};
    }
    internal Window? Take(Run r,int epoch,Board? current,long now,long regular){
        if(pending is not {} p||now-p.Started<990)return null;
        Drop();
        return !p.Check&&p.Run==r.Id&&epoch==p.Epoch&&p.First==current&&
            now-p.Started<=1230&&regular-now>=675&&Permit(r,p.First)?p:null;
    }
    internal static bool Accept(Window p,Run r,int epoch,Board? current,Board? next,long began,long now,long regular){
        if(p.Check||p.Run!=r.Id||epoch!=p.Epoch||current!=p.First||next==null||next==current||!Useful(p.First)||
            began-p.Started is <990 or >1230||now<began||now-began>500||regular-now<150||!Permit(r,p.First)||
            !Useful(next)||!SamiMemory.SameView(p.First,next)||!p.First.nodes.Zip(next.nodes)
                .All(x=>Math.Abs(x.First.x-x.Second.x)<.012&&Math.Abs(x.First.y-x.Second.y)<.012))return false;
        // A second stable frame can itself expose an earlier substitution.
        // Never silently turn that discovery into an original-map label.
        next.observed=true;next.source="窗口 · 可见节点";
        try{return IceChange.Cut(r,next.floor,r.Steps.Count,next)<0;}
        finally{next.observed=false;next.source="可见节点";}
    }
}
