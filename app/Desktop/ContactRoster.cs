// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal static WatchBoard ContactRoster(Run r,Field f,Slate ticket,HopeBudget.Aim aim,Voucher type)
        =>ContactRoster(r,f,ticket,aim,type,false);
    internal static WatchBoard ContactRoster(Run r,Field f,Slate ticket,HopeBudget.Aim aim,Voucher type,bool waves)
    {
        WatchBoard No(string msg)=>new(Array.Empty<CheckIn>(),Array.Empty<string>(),msg,false,0,Array.Empty<string>(),(_,_)=>msg);
        if(r.Done||ChainLocked(r)||VerifyFirst(r)||f.TeamOnly||ticket.Hire!=null||
           type is Voucher.Emergency or Voucher.Candle||!aim.Valid||
           aim.Mode==HopeBudget.Horizon.BeforeReset&&ResetAt(r)!=Window.Considering)
            return No("先核实本战限制、余额和券种。应急与秉烛请看专项试算。");
        if(Catalog.Sarkaz&&f.Target is {} stage&&StoryCoach.DuelSlots(stage)>0)
            return No("本关是限定出场，请用萨卡兹双人推演。");
        var names=BG.Members(r);
        var listed=r.Team.Select(BG.Canon).ToArray();
        bool actual=listed.Length!=0;
        var fixedCrew=actual?Diagnose(r,f.Target,true):f;
        var limit=f.Fit.Capacity;
        if(actual&&(listed.DistinctBy(BG.Identity).Count()!=listed.Length||limit>0&&listed.Length>limit))
            return No("编队有重复身份或超过上限，请先核实。");
        int used=actual?listed.Length:fixedCrew.Plan.Skills.Count;
        int room=used>=13?0:limit==0?-1:Math.Max(0,Math.Min(13,limit)-used);
        var team=fixedCrew.Active;
        var notes=new List<string>();
        var cards=new List<CheckIn>();
        var prices=EntryCosts.For(r);
        var absent=names.Except(f.Active).ToArray();
        if(absent.Length>0)notes.Add("未计入本战："+string.Join("、",absent.Take(4))+"。");
        if(!actual)notes.Add("未录编队，只试排已招人手，不代表本战可上。");
        if(fixedCrew.Plan.Limited||fixedCrew.Unknown.Length>0)notes.Add("分工或姓名待核，只看已确认人选。");
        if(f.Target!=null&&f.Prep is {Certain:false})notes.Add("首领分支待核，先看通用分工。");
        if(prices.StartNote() is {Length:>0} alert)notes.Add(alert);
        if(f.Prep is {Certain:true} prep&&prep.Stage==f.Target?.id){
            var caution=ClockCaveat(prep.Stage,prices);
            if(caution.Length>0)notes.Add(caution);
        }
        bool Excluded(string n,bool candidate)=>LockRisk(r,n,candidate)||!BattleAllowed(r,n)||
            f.Prep?.Excluded.Contains(BG.Identity(n))==true||fixedCrew.Prep?.Excluded.Contains(BG.Identity(n))==true;
        void Load(string n,int grade,Ability ability,Supply pool,int rank=0,int pay=0,int? left=null,int changeFrom=0){
            if(!People.Value.TryGetValue(n,out var person)||grade<0||BG.Actors[n].stars<=1||
                prices.Card(n,grade) is not {} cost||person.branch=="merchant")return;
            int slot=ability.Slot;
            if(slot<0||slot>person.skills.Length||slot==0&&person.skills.Length>0)return;
            MoveInfo? sk=slot>0?person.skills[slot-1]:null;
            if(sk!=null&&sk.phase>grade)return;
            int floor=OpeningCard(n,grade,slot) is {} anchor?Math.Max(0,anchor.Block+cost.ExtraBlock):0;
            // Do not assign a deploy skill which immediately retreats, a toggled
            // form or an undispatched token to continuous front-line duty.
            if(sk?.key is "skchr_ines_3" or "skchr_yato2_3" or "skchr_yato2_2"||
                person.branch is "stalker" or "bearer")floor=0;
            if(sk?.key=="skchr_ines_3"||n=="卡夫卡")return;
            int? gap=null;
            if(sk?.l7 is {type:"INCREASE_WITH_TIME",total:>0} charge&&TriggerFor(sk.key)==Activation.Manual)
                gap=Math.Max(0,charge.total-charge.init);
            string caveat=OneBattle(r,n)?"本战用后再核离队。":"";
            if(grade>=1&&n is ("新约能天使" or "阿" or "空构")&&person.branch=="geek"){
                // Basic attacks before a skill. Retain the self-drain warning.
                ability=ability with{Primary=ability.Primary|Role.Air,Conditional=ability.Conditional&~Role.Air};
                caveat+="只算开技前对空，持续失血须留治疗。";
            }
            if(floor==0&&person.branch=="librator")caveat+="开技前不挡。";
            if(sk!=null&&ability.Coverage(Role.Burst)==2)
                caveat+=ClockText(n,slot)+"。";
            int stable=floor>0&&grade<person.block.Length
                ?Math.Max(0,person.block[grade]+Math.Min(0,BlockDelta(sk?.key??""))+cost.ExtraBlock):0;
            cards.Add(new(n,BG.Identity(n),pool,pay,left,cost.First,cost.Text,ability,floor,gap,caveat,rank)
                {Grade=grade,Stable=stable,ChangeFrom=changeFrom});
        }
        foreach(string name in f.Active.DistinctBy(BG.Identity)){
            bool present=!actual||team.Contains(name);
            if(Excluded(name,false)||actual&&!present&&listed.Contains(name))continue;
            if(BG.Rank(r,name)<0){notes.Add(name+"的精英阶段待核。");continue;}
            if(!present&&(OneBattle(r,name)||BG.Away(r,name)))continue;
            var id=BG.Identity(name);
            var field=present?fixedCrew:f;
            if(!field.Plan.Skills.TryGetValue(id,out var skill)){
                if(present)continue;
                var opts=Equipped(r,f.Target,name,BG.Rank(r,name));
                if(opts.Options.Length==0)continue;
                skill=opts.Options[0];
            }
            Load(name,BG.Rank(r,name),skill,present?Supply.Team:Supply.Bench);
            if(waves&&Pinned(r,f.Target,name)==0){
                var opts=Equipped(r,f.Target,name,BG.Rank(r,name));
                foreach(var alt in opts.Options){
                    if(alt.Slot==skill.Slot||(skill.Primary&~alt.Primary)!=0)continue;
                    Load(name,BG.Rank(r,name),alt,present?Supply.Team:Supply.Bench,changeFrom:skill.Slot);
                }
            }
        }
        bool editing=ticket.Skipped.Length>0||ticket.Options.GroupBy(q=>BG.Identity(q.Name)).Any(g=>g.Count()>1);
        if(editing)notes.Add("券面有漏读或身份重复，先核对，暂不列新人。");
        bool Verify(Quote q){
            if(q.Own||q.Returning||q.Ticket.AdvanceOnly||q.Ticket.Temporary||q.Verb is "应急" or "临招"||
               !q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||q.Result.Status is not (Actionability.Take or Actionability.Save)||
               q.Impact?.Change<0||q.Impact?.Effect?.LostSurvival==true||q.Result.Limited||q.Result.Bid.Promotion||
               Excluded(q.Name,true)||BG.Away(r,q.Name)||OneBattle(r,q.Name)||names.Any(n=>BG.Identity(n)==BG.Identity(q.Name)))
                return false;
            if(!q.Quoted||q.Price is not int price){notes.Add(q.Name+"先填券面实价。");return false;}
            var wish=aim;
            if(aim.Here is {} pick){
                if(!Targets(r,f,ticket,aim).Any(x=>x.Tag==pick&&ReferenceEquals(x.Offer,q)))return false;
                wish=HopeBudget.Remaining(aim,pick);
            }
            if(HopeBudget.Account(Hope(r),Math.Clamp(Read(r).ReserveHope,0,999),price,wish) is not {} charge||
                !charge.Allowed||charge.ExtraShort>0||q.Result.Left!=charge.Left){
                notes.Add(q.Name+"先核希望和后续预留。");return false;
            }
            return true;
        }
        if(!editing)foreach(var q in ticket.Options){
            if(!Verify(q))continue;
            // Offer exactly one skill per card. The two jobs cannot both borrow that card.
            var opts=q.Result.Bid.Member.Options;
            int index=Array.IndexOf(ticket.Options,q);
            foreach(var ability in opts.OrderBy(x=>x.Slot==q.Result.Slot?0:1))
                Load(q.Name,q.Grade,ability,Supply.Voucher,index,q.Price!.Value,q.Result.Left);
        }
        if(ticket.Options.Any(q=>q.Own||q.Ticket.Temporary||q.Returning))
            notes.Add("进阶、重招及临招不作新增常驻人手。");
        if(ticket.Options.Any(q=>!q.Quoted))notes.Add("只用已标实价的券面来比新人。");
        string Swap(CheckIn add,string name){
            string id=BG.Identity(name);
            if(!actual||listed.Length!=team.Length||fixedCrew.Plan.Limited||
               fixedCrew.Unknown.Length>0||fixedCrew.Unverified>0||!fixedCrew.Plan.Skills.TryGetValue(id,out var old))
                return "编队、精英或去留还待核实，暂不换人。";
            if(fixedCrew.Prep is {GuardRoad:true} or {Certain:false}||
                r.Cabinet?.Main?.Any(n=>BG.Identity(BG.Canon(n))==id)==true||
                Pinned(r,f.Target,name)>0||OneBattle(r,name)||LockRisk(r,name,false)||
                r.Bag.Any(g=>!g.used&&g.Layers is not <=0&&g.Recipients?.Any(a=>!string.IsNullOrWhiteSpace(a)&&BG.Identity(BG.Canon(a))==id)==true))
                return name+"的原位、归属或目标关有待核实，先保留。";
            var before=fixedCrew.Plan.Skills;
            var after=before.Where(pair=>pair.Key!=id).ToDictionary(p=>p.Key,p=>p.Value);
            if(!after.TryAdd(add.Id,add.Move))return "同一身份不能再次入队。";
            var lost=fixedCrew.Fit.Needs.Where(n=>DutyUnits(n,after.Values)<DutyUnits(n,before.Values)).Select(n=>n.Role)
                .Concat(CoverRoad.Where(z=>old.Coverage(z)==2&&!after.Values.Any(a=>a.Coverage(z)==2))).Distinct().ToArray();
            if(lost.Length>0)return "换下"+name+"会削弱"+Join(lost)+"，先保留。";
            if(fixedCrew.Prep is {} p){
                if(!p.Comparing||p.Stage!=f.Target?.id||!CounterLine.Assign(p.Match.Posts,after).Keeps(p.Line)||
                    Wood(p.Stage)&&(id=="酒神"&&old.Slot==2||id=="圣聆初雪"&&old.Slot==3)||
                    AtCore(p)&&id=="酒神"&&old.Slot==1)
                    return "先保留"+name+"的首领分工。";
            }
            if(Next(r).SelectMany(n=>n.Options).Select(o=>CounterBook(o.id,r.Difficulty)?.Posts).OfType<Role[]>()
                .Any(posts=>!CounterLine.Assign(posts,after).Keeps(CounterLine.Assign(posts,before))))
                return "替换会影响后续首领战，请先找替补。";
            return "";
        }
        return new(cards.ToArray(),notes.Distinct().ToArray(),"",actual,room,team,Swap);
    }
}
