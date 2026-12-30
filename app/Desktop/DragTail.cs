namespace Tide;

// Schedules ordinary captures. No inferred map, input injection or confirmation.
internal sealed class DragTail {
    long owner,until;
    int epoch;
    internal void Reset()=>until=0;
    internal bool Sample(long now,long run,int key,bool allowed,bool pressed,Reading? read,
        bool sweeping,bool unavailable,long last){
        if(!allowed||read is {Shop:not null} or {Held:not null} or {MovementPanel:true}
            or {CoveredTitle:true} or {Match:not null} or {ScoutPanel:not null}
            or {RosterCandidates.Eligible:true} or {Goods.Length:>0}
            ||read?.Event is {Length:>0}||read?.Prompt is {Length:>0}){
            Reset();return false;
        }
        if(run!=owner||key!=epoch)Reset();
        bool map=read?.Map!=null||read?.Glimpse!=null;
        if(pressed&&(map||sweeping)){
            owner=run;epoch=key;until=now+1450;
        }
        // Keep a short bounded tail even if the last moving frame was unreadable.
        // A miss cannot arm or renew the tail after release.
        return !unavailable&&now<until&&now-last>=180;
    }
}
