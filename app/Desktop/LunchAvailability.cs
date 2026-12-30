using Bento.Strategy;
using BG=Tide.BossGuide;
using Ahead=Bento.Strategy.SquadHorizon;
namespace Tide;

// Only explicit player confirmations are serialized, never screen candidates.
// Each run owns its dictionary. The manual target picker is not a battle clock.
public sealed class BattleNote
{
    public long Run {get;set;}
    public int Floor {get;set;}
    public string Stage {get;set;}="";
    public string Position {get;set;}="";
    public string State {get;set;}="";
}

internal static partial class LunchCoach
{
    internal enum Duty { Normal, Checked, Blocked, Last, Gone, Verify, Previous, Waiting }
    static string Station(Run r)=>r.Map is {} b&&b.floor==r.Floor&&b.Here is {} n?Position(n):"";
    internal static Duty Status(Run r,string name)
    {
        if(Read(r).Attendance?.GetValueOrDefault(BG.Identity(BG.Canon(name))) is not {} note||note.Run!=r.Id)
            return Duty.Normal;
        if(note.State=="left")return Duty.Gone;
        bool moved=note.Floor!=r.Floor||!string.IsNullOrEmpty(note.Stage)&&r.StageId!=""&&note.Stage!=r.StageId||
            !string.IsNullOrEmpty(note.Position)&&Station(r) is {Length:>0} spot&&spot!=note.Position;
        return note.State switch{
            "checked"=>moved?Duty.Normal:Duty.Checked,
            "blocked"=>moved?Duty.Previous:Duty.Blocked,
            "once"=>OnTeam(r,name)?(moved?Duty.Verify:Duty.Last):Duty.Waiting,
            "expires"=>moved?Duty.Verify:Duty.Last,
            _=>Duty.Verify
        };
    }
    internal static string DutyLabel(Duty state)=>state switch{
        Duty.Checked=>"本战已核",Duty.Blocked=>"本战禁用",Duty.Last=>"战后离开",
        Duty.Waiting=>"应急待战",Duty.Verify=>"去留待核",Duty.Previous=>"上战受限",Duty.Gone=>"已离队",_=>"未标记"};
    internal static bool OneBattle(Run r,string name)=>Status(r,name) is Duty.Last or Duty.Waiting;
    internal static bool BattleAllowed(Run r,string name)=>Status(r,name) is not (Duty.Blocked or Duty.Gone or Duty.Verify);
    internal static bool OnTeam(Run r,string name)=>r.Team.Any(n=>BG.Identity(BG.Canon(n))==BG.Identity(name));
    internal static void TrimAttendance(Run r)
    {
        if(Read(r).Attendance is not {} notes)return;
        var ids=BG.Members(r).Select(BG.Identity).ToHashSet();
        foreach(string k in notes.Keys.Where(k=>!ids.Contains(k)||notes[k]?.Run!=r.Id).ToArray())notes.Remove(k);
        if(notes.Count==0)Read(r).Attendance=null;
    }
    // A past hire is history until the player verifies a new contract.
    // Screen evidence alone never restores an expired hire.
    internal static bool CanRehire(Run r,string name)=>Black&&!r.Done&&Status(r,name)==Duty.Gone&&
        !OnTeam(r,name)&&BG.Actors.ContainsKey(name)&&BG.Members(r).Contains(name)&&!Read(r).Out.Contains(BG.Identity(name));
    internal static string[] HeldForPlan(Run r)=>BG.Members(r).Where(n=>!CanRehire(r,n)).ToArray();
    internal static bool RecordReturn(Run r,string name,bool once)
    {
        if(!CanRehire(r,name)||!once&&BG.Actors[name].loan||
            Read(r).Attendance?.GetValueOrDefault(BG.Identity(name)) is not {} note)return false;
        // A new contract cannot inherit the old elite phase or its pinned
        // skills. Recheck these separately. No automatic price or team edit.
        if(!AddMember(r,name,-1))return false;
        note.State=once?"once":"checked";
        note.Floor=r.Floor;note.Stage=r.StageId;note.Position=Station(r);
        r.Log((once?"已核实再次应急雇佣 · ":"已核实再次招募 · ")+name);
        return true;
    }
    internal static bool TeamChange(Run r,string name,bool join)
    {
        if(r.Done||!BG.Members(r).Contains(name)||!BG.Actors.ContainsKey(name)||OnTeam(r,name)==join)return false;
        if(join&&(!Ready(r,Target(r)).Contains(name)||r.Team.Count>=13||
            Read(r).Capacity is >0 and <=13&&r.Team.Count>=Read(r).Capacity))return false;
        if(join){
            var pending=Status(r,name)==Duty.Waiting;
            r.Team.Add(name);
            if(pending&&Read(r).Attendance?.GetValueOrDefault(BG.Identity(name)) is {} note){
                note.Floor=r.Floor;note.Stage=r.StageId;note.Position=Station(r);note.State="expires";
            }
        }
        else{
            if(!r.Roster.Any(n=>BG.Identity(BG.Canon(n))==BG.Identity(name)))r.Roster.Add(name);
            r.Team.RemoveAll(n=>BG.Identity(BG.Canon(n))==BG.Identity(name));
        }
        r.Log((join?"确认编入 · ":"移到后备 · ")+name);
        return true;
    }
    internal static bool MarkDuty(Run r,string name,Duty state)
    {
        if(r.Done||!BG.Members(r).Contains(name)||!BG.Actors.ContainsKey(name)||
            state is not (Duty.Checked or Duty.Blocked or Duty.Last or Duty.Waiting or Duty.Normal))return false;
        var old=Status(r,name);
        if(state==old||old is Duty.Gone or Duty.Verify&&state!=Duty.Checked)return false;
        if(state!=Duty.Normal&&!ReadySource(r,Target(r),false).Contains(name))return false;
        if(state==Duty.Last&&!OnTeam(r,name)||state==Duty.Waiting&&(!Black||OnTeam(r,name)))return false;
        if(old==Duty.Waiting&&state!=Duty.Normal)return false;
        string key=BG.Identity(name);
        var settings=Edit(r);
        if(state==Duty.Normal){
            settings.Attendance?.Remove(key);
            TrimAttendance(r);
        }else{
            settings.Attendance??=new(StringComparer.Ordinal);
            settings.Attendance[key]=new(){Run=r.Id,Floor=r.Floor,Stage=r.StageId,Position=Station(r),
                State=state==Duty.Checked?"checked":state==Duty.Last?"expires":state==Duty.Waiting?"once":"blocked"};
        }
        r.Log((state==Duty.Normal?"清除本战标记":DutyLabel(state))+" · "+name);
        return true;
    }
    internal static bool FinishDuty(Run r,IReadOnlyDictionary<string,bool> participation)
    {
        if(r.Done||Read(r).Attendance is not {} data)return false;
        var pending=BG.Members(r).Where(n=>Status(r,n) is Duty.Last or Duty.Verify).ToArray();
        if(pending.Length!=participation.Count||pending.Any(n=>!participation.ContainsKey(n)))return false;
        bool changed=false;
        foreach(string n in BG.Members(r)){
            string key=BG.Identity(n);
            if(!data.TryGetValue(key,out var note)||note==null||note.Run!=r.Id)continue;
            if(note.State is "expires" or "once"){
                if(!participation.TryGetValue(n,out var tookPart))continue;
                if(!tookPart){
                    // Completing a battle in the selected squad counts even without deployment.
                    // Keep the roster and the squad as the user last confirmed.
                    note.Floor=r.Floor;note.Stage=r.StageId;note.Position=Station(r);note.State="once";
                    r.Log("确认本战未随队 · "+n+" 仍待一战");changed=true;continue;
                }
                // The player acknowledged the end of this battle. Retain the
                // recruitment record even for old saves which only had Team.
                if(!r.Roster.Any(x=>BG.Identity(BG.Canon(x))==key))r.Roster.Add(n);
                r.Team.RemoveAll(x=>BG.Identity(BG.Canon(x))==key);
                note.State="left";changed=true;
                r.Log("确认应急离队 · "+n);
            }else if(note.State is "blocked" or "checked"){
                data.Remove(key);changed=true;
            }
        }
        if(changed){
            TrimAttendance(r);
            r.Log("已核对本战结束 · 下战重新核实");
        }
        return changed;
    }
    internal static string StatusHint(Run r,Field field)
    {
        if(Read(r).Attendance is not {Count:>0})return "";
        var members=BG.Members(r);
        var groups=new List<string>();
        foreach(var state in new[]{Duty.Blocked,Duty.Last,Duty.Waiting,Duty.Verify,Duty.Gone,Duty.Previous}){
            var people=members.Where(n=>Status(r,n)==state).ToArray();
            if(people.Length==0)continue;
            groups.Add(DutyLabel(state)+" · "+string.Join("、",people.Take(3))+(people.Length>3?" 等 "+people.Length+" 人":""));
        }
        return string.Join("　",groups);
    }

    // Freeze the same chosen skills for the first future gap. A substitute
    // who has not been fielded is never silently inserted into this plan.
    internal static Ahead.After? AfterBattle(Run r,Field v)
    {
        if(Read(r).Attendance is not {Count:>0})return null;
        var last=v.Active.Where(n=>OneBattle(r,n)&&v.Plan.Skills.ContainsKey(BG.Identity(n))).ToArray();
        if(last.Length==0)return null;
        var keys=last.Select(BG.Identity).ToHashSet();
        var remaining=v.Plan.Skills.Where(x=>!keys.Contains(x.Key)).Select(x=>new Member(x.Key,new[]{x.Value}));
        var future=new Roster(v.Fit.Needs,remaining,Hope(r),Math.Clamp(Read(r).ReserveHope,0,999),v.Fit.Capacity);
        var loss=v.Fit.Needs.Where(n=>future.Before.Strength[n.Role]<v.Plan.Strength[n.Role])
            .Select(n=>n.Role).ToArray();
        string text=string.Join("、",last)+(last.Any(n=>Status(r,n)==Duty.Waiting)?"仅能用一次，若本战编入并打完才离队。":"仅本战可用。")+(loss.Length>0?"战后先核对"+Join(loss)+"替补。":"战后再核对编队。");
        return new(future,text);
    }

    internal sealed record ReserveReview(bool WorthConsidering,string Reason);
    // The handoff's artificial threat probabilities do not describe real
    // stages. Only verified, non-worsening coverage may be shown as a gain.
    internal static ReserveReview Reserve(Run r,Field start,string outName,string inName,bool changeAllowed,bool costChecked)
    {
        ReserveReview Stop(string why)=>new(false,why);
        if(r.Done||!start.TeamOnly||!OnTeam(r,outName)||!start.Active.Contains(outName))
            return Stop("先选本战实际在队的干员。");
        if(OnTeam(r,inName)||!Ready(r,start.Target).Contains(inName)||Status(r,inName)!=Duty.Checked)
            return Stop("先核对后备能否上场。");
        if(!changeAllowed)return Stop("先核对是否允许换人，暂留原位。");
        if(!costChecked)return Stop("先核对换人代价，暂留原位。");
        if(start.Target==null)return Stop("先核对目标关和实际威胁，暂留原位。");
        if(start.Unknown.Length>0||start.Unverified>0||BG.Rank(r,inName)<0||!People.Value.ContainsKey(inName)||
            start.Plan.Limited||!start.Plan.Skills.ContainsKey(BG.Identity(outName)))
            return Stop("先核实上场名单、精英和技能，暂留原位。");
        var fixedTeam=start.Plan.Skills.Where(k=>k.Key!=BG.Identity(outName)).Select(k=>new Member(k.Key,new[]{k.Value}));
        var crew=fixedTeam.Append(Equipped(r,start.Target,inName,BG.Rank(r,inName)));
        var after=new Roster(start.Fit.Needs,crew,null,0,start.Fit.Capacity).Before;
        if(after.Limited||!after.Skills.ContainsKey(BG.Identity(inName)))return Stop("席位或技能方案待核，暂留原位。");
        var losses=start.Fit.Needs.Where(n=>after.Strength[n.Role]<start.Plan.Strength[n.Role]).ToArray();
        var lost=losses.Where(n=>after.Strength[n.Role]<2).Select(n=>n.Role).ToArray();
        if(lost.Length>0)return Stop("保留原位。换下后缺少稳定的"+Join(lost)+"，先找能接手的后备。");
        if(losses.Length>0)return Stop("保留原位。换下会削弱"+Join(losses.Select(n=>n.Role))+"。");
        if(Life(r)==null||Life(r)+(Shield(r)??0)<=3||start.Risk>=2)
            return Stop("先保住接线与续航，核对漏怪或致命风险后再换。");
        var plus=start.Fit.Needs.Where(n=>after.Strength[n.Role]>start.Plan.Strength[n.Role]).Select(n=>n.Role).ToArray();
        if(plus.Length==0)return Stop("没有确认的分工提升，先保留原位。");
        return new(true,"可考虑 "+inName+" 补"+GainRoles(plus,after,inName)+"。请再核部署费、站位与技能，编队未改。");
    }
}
