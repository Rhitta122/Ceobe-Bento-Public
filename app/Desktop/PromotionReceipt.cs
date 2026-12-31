using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;

namespace Tide;

// Short-lived proof for a manual confirmation only. A previous grade is
// neither inferred nor persisted. Keep the original run instance for undo.
internal sealed class PromotionReceipt
{
    readonly Run run;
    readonly string stamp;
    readonly string name;
    readonly long serial,time;
    PromotionReceipt(Run owner,string person,SquadGrid.Stamp frame){
        run=owner;name=person;serial=frame.Serial;time=frame.Time;stamp=Snapshot(owner);
    }
    static string Snapshot(Run r)=>string.Join("|",Catalog.Topic,r.Id,r.Floor,r.StageId,r.Steps.Count,
        string.Join(",",r.Roster),string.Join(",",r.Team),
        string.Join(",",BG.Members(r).Select(n=>n+"."+BG.Rank(r,n)+"."+Meal.Status(r,n))),
        string.Join(",",Meal.Ready(r,Meal.Target(r))));
    static bool Eligible(Run r,string n)=>!r.Done&&!r.Elite.ContainsKey(n)&&
        BG.Identity(n)!="阿米娅"&&!TicketEvidence.Ambiguous(n)&&
        BG.Actors.TryGetValue(n,out var actor)&&BG.Top(actor)==2&&!actor.loan&&
        r.Roster.Count(v=>v==n)==1&&r.Team.Count(v=>v==n)<=1&&
        !r.Team.Concat(r.Roster).Any(v=>!string.IsNullOrEmpty(v)&&v!=n&&BG.Identity(BG.Canon(v))==BG.Identity(n))&&
        Meal.Status(r,n) is Meal.Duty.Normal or Meal.Duty.Checked&&Meal.Ready(r,Meal.Target(r)).Contains(n);
    internal static PromotionReceipt? Begin(Run? r,string n,SquadGrid.Stamp frame)=>
        r!=null&&Eligible(r,n)?new(r,n,frame):null;
    internal bool Current(Run r,string person)=>ReferenceEquals(r,run)&&name==person&&
        Eligible(r,name)&&stamp==Snapshot(r);
    internal bool Matches(Run? r,string person,SquadGrid.Stamp frame)=>r!=null&&
        frame.Serial==serial+1&&frame.Time-time is >0 and <=2300&&Current(r,person);
}
