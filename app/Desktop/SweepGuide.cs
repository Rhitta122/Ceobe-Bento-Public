namespace Tide;

// UI projection only. The capture loop, memory and learner do not consume this state.
internal enum SweepPhase { Hidden, Intro, Quiet, Drawing, Joined, Visible, Gap, Covered, Slow }
internal sealed class SweepGuide {
    internal sealed record Picture(SweepPhase Phase,Board? Map,bool Merged,bool Complete,bool CanAdvise){
        internal bool RoadsPending{get;init;}
    }
    Run? owner;
    int epoch,layer=-1,misses,covered;
    string topic="";
    Board? previous,latest,chart,confirmedFragment;
    long last,drag,expiry,introEnd,feedbackEnd,firstGap;
    bool merged,complete,canAdvise,opened,started,partial,pending,verified,roadsPending,afterIntro;
    int step=-1;
    internal bool Acknowledged;
    internal Board? Selected=>latest;
    internal bool IsCurrent(Run r,int key)=>owner==r&&epoch==key&&topic==Catalog.Topic&&!r.Done;
    void ClearView(){
        previous=latest=chart=confirmedFragment=null;merged=complete=canAdvise=partial=started=pending=verified=roadsPending=afterIntro=false;
        drag=expiry=feedbackEnd=firstGap=last=introEnd=0;
        step=layer=-1;misses=covered=0;
    }
    internal void Stop(){ClearView();owner=null;}
    internal void Dismiss(){Acknowledged=true;introEnd=0;}
    internal void TeachAgain(){Acknowledged=opened=false;Stop();}
    // A click or a single transient match must never be presented as a successful sweep.
    static bool Moved(Board a,Board b){
        if(a.floor!=b.floor||a.template!=b.template||a.Garden?.Mode!=b.Garden?.Mode||
           a.Garden?.DeskFit!=b.Garden?.DeskFit||a.MindMap?.UiMode!=b.MindMap?.UiMode)return false;
        var offsets=new List<double>();
        foreach(var p in a.nodes){
            var candidates=b.nodes.Where(q=>q.row==p.row&&q.type==p.type&&Math.Abs(q.y-p.y)<.031&&
                Math.Abs(q.x-p.x)<.235).Take(2).ToArray();
            if(candidates.Length!=1)continue;
            double dx=candidates[0].x-p.x;
            if(Math.Abs(dx)<.007)continue;
            if(offsets.Any(d=>d*dx>0&&Math.Abs(d-dx)<.014))return true;
            offsets.Add(dx);
        }
        return false;
    }
    internal void Observe(Run r,int key,long now,Reading read,int before,bool beginner,Board? live){
        if(!IsCurrent(r,key)||now<last||now-last>8500){
            ClearView();owner=r;epoch=key;topic=Catalog.Topic;
        }
        bool wasVerified=verified&&now<expiry;
        verified=canAdvise=false;
        if(r.Done||read.Shop!=null||read.Held!=null||read.Event!=""||read.Prompt!=""||
           read.RosterCandidates?.Eligible==true||read.Goods.Length>0||read.BattleBoxes.Length>0){
            ClearView();return;
        }
        var b=read.Map??read.Glimpse;
        if(read.CoveredTitle||read.MovementPanel||read.ScoutPanel!=null){
            previous=null;canAdvise=false;
            if(chart==null||now>=expiry||read.Floor>0&&read.Floor!=layer){ClearView();return;}
            if(covered++==0)feedbackEnd=now+4300;
            last=now;return;
        }
        if(read.Match!=null){ClearView();return;}
        if(covered>0)feedbackEnd=0;
        covered=0;
        if(b==null||read.Ambiguous||!b.ok||b.nodes.Count<2||b.rewrite){
            previous=null;canAdvise=false;
            if(started&&now<expiry&&now-drag<2400){misses++;last=now;return;}
            ClearView();return;
        }
        if(layer!=b.floor||previous!=null&&(previous.template!=b.template||
            previous.Garden?.Mode!=b.Garden?.Mode||previous.Garden?.DeskFit!=b.Garden?.DeskFit||
            previous.MindMap?.UiMode!=b.MindMap?.UiMode))ClearView();
        layer=b.floor;
        bool motion=previous!=null&&now>last&&now-last<=1800&&Moved(previous,b);
        // ConfirmPartial deduplicates a stationary fragment. Keep the same
        // guide only for an unchanged raw reading after an accepted one.
        bool repeated=wasVerified&&!motion&&Catalog.Topic=="blackflow"&&read.Map==null&&read.Glimpse==b&&
            b.source=="局部回看"&&!b.auto&&(read.Floor==0||read.Floor==layer)&&
            confirmedFragment is {} accepted&&accepted.Signature()==b.Signature()&&
            b.nodes.Zip(accepted.nodes,(x,y)=>Math.Abs(x.x-y.x)<.009&&Math.Abs(x.y-y.y)<.009).All(x=>x);
        previous=b;last=now;expiry=now+8200;
        if(motion){started=pending=true;drag=now;introEnd=0;feedbackEnd=0;}
        bool thin=b.edges.Count==0||Catalog.Sami&&SamiFragment.Partial(r.Map,b);
        if(!thin)misses=0;
        if(thin&&chart!=null){
            if(firstGap==0)firstGap=now;
            partial=true;canAdvise=false;return;
        }
        // Reuse the same projection as the two map viewers. Never join imported
        // screens, guess endpoints or use the last overview as a live position.
        int index=r.Steps.FindLastIndex(s=>s.board!=null||s.glimpse!=null);
        if(index<0)return;
        var candidate=r.Steps[index].board??r.Steps[index].glimpse!;
        bool appended=index>=before;
        bool stable=read.Map!=null&&live!=null&&live.floor==layer&&live.Signature()==candidate.Signature();
        bool replay=candidate.source is "局部回看" or GardenSlide.Source;
        canAdvise=false;
        if(candidate.floor!=layer||candidate.rewrite||candidate.source.Contains("导入")||
           candidate.nodes.Any(n=>n.manual)||candidate.inferred.Count>0){ClearView();return;}
        bool sameReplay=repeated&&replay&&index==step&&candidate==latest;
        if((!appended&&!stable&&!sameReplay)||!candidate.observed&&!replay&&!stable){
            if(!started&&latest!=null&&candidate!=latest)ClearView();
            return;
        }
        if(!sameReplay)confirmedFragment=appended&&replay&&read.Glimpse==b?b:null;
        verified=true;
        bool enteringGap=!roadsPending;
        roadsPending=AtlasSweep.MainPending(candidate);
        if(!roadsPending)afterIntro=false;
        canAdvise=!roadsPending&&!replay&&stable&&r.Map==candidate&&candidate.nodes.Count(x=>x.current)==1;
        if(index==step&&candidate==latest&&!partial){
            if(!motion&&stable)pending=false;
            return;
        }
        var frames=RecallMaps.Frames(r);
        if(frames.Length==0||frames[^1].StepIndex!=index){ClearView();return;}
        int n=frames.Length-1;
        var view=RecallMaps.Project(r,frames,n);
        var map=view.Map;
        if(map.inferred.Count!=0||map.edges.Count==0||map.nodes.Count<2){ClearView();return;}
        bool extension=view.Count>1&&(map.nodes.Count>candidate.nodes.Count||
            map.edges.Count>candidate.edges.Count||candidate.MindMap?.Onscreen is {} ids&&ids.Count<map.nodes.Count);
        // An older full frame can supply exactly the road missing on the new
        // one. The recovered overview is useful, but is not a fresh proof.
        complete=Catalog.Topic=="blackflow"&&!extension&&canAdvise&&
            ForestScout.Validate(candidate,true)?.Complete==true&&ForestScout.Validate(map,true)?.Complete==true;
        bool disconnected=started&&latest!=null&&candidate!=latest&&candidate.Signature()!=latest.Signature();
        bool fallback=!complete&&!extension&&view.Count==1&&n>0&&
            (disconnected||RecallMaps.PriorSweep(r,frames,n)>=0);
        bool newJoin=extension&&(!merged||chart==null||chart.nodes.Count!=map.nodes.Count||chart.edges.Count!=map.edges.Count);
        partial=fallback;firstGap=fallback?(firstGap==0?now:firstGap):0;
        latest=candidate;step=index;chart=map;merged=extension;pending=false;
        if(newJoin||complete&&!opened){feedbackEnd=now+5200;introEnd=0;}
        if(!opened&&beginner&&!Acknowledged&&!merged&&!started&&!complete){
            introEnd=now+10500;
            afterIntro=roadsPending;
        }
        else if(roadsPending&&enteringGap&&now>=introEnd)feedbackEnd=now+4600;
        opened=true;
    }
    internal Picture Show(long now){
        Picture P(SweepPhase p){
            bool ready=verified&&!partial&&!pending&&p is SweepPhase.Joined or SweepPhase.Visible or SweepPhase.Quiet;
            return new(p,chart,merged,complete&&ready&&!roadsPending,canAdvise&&ready){
                RoadsPending=roadsPending&&ready
            };
        }
        if(now>=expiry||owner==null||owner.Done)return P(SweepPhase.Hidden);
        if(covered>0)return P(covered>1&&now<feedbackEnd?SweepPhase.Covered:SweepPhase.Hidden);
        if(misses>0)return P(misses>=2&&now-drag<=3500?SweepPhase.Slow:SweepPhase.Hidden);
        if(started&&now-drag<800)return P(SweepPhase.Drawing);
        if(partial)return P(now-firstGap is >=650 and <5800?SweepPhase.Gap:SweepPhase.Hidden);
        if(pending)return P(now-drag<2400?SweepPhase.Drawing:now-drag<4800?SweepPhase.Slow:SweepPhase.Hidden);
        if(chart==null||!verified)return P(SweepPhase.Hidden);
        if(started){
            started=false;feedbackEnd=now+5100;
        }
        // Preserve first-use help, then give this gap its normal feedback
        // window once. Hidden, expired or replaced views never revive it.
        if(afterIntro&&roadsPending&&(Acknowledged||now>=introEnd)){
            afterIntro=false;feedbackEnd=Math.Max(feedbackEnd,now+4600);
        }
        if(now<feedbackEnd)return P(merged||complete?SweepPhase.Joined:SweepPhase.Visible);
        if(now<introEnd&&!Acknowledged)return P(SweepPhase.Intro);
        return P(SweepPhase.Quiet);
    }
}
