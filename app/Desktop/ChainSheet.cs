using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
using Budget=Bento.Strategy.ChainBudget;
using Price=Bento.Strategy.ChainBudget.Cost;

namespace Tide;

// Trial sheet is local to this view. It cannot edit a board, call a service,
// save a purchase or advance any ending. A different game state invalidates it.
internal sealed class ChainSheet
{
    internal sealed record Selection(int Slot,bool Retain);
    internal sealed record Entry(string Name,int Grade,bool Temporary,int? Quoted,bool Owned){
        internal bool Promotion{get;init;}
    }
    internal sealed record Patch(string Name,int Slot,bool Retain,int Branch,string Replace,Price Cost,bool Confirmed){
        internal bool Deferred{get;init;}
    }
    internal sealed record Member(string Name,Ability Skill,bool Keep);
    internal sealed record Report(Member[] Line,Role[] First,Role[] Final,Budget.Fit Now,Budget.Fit Later,
        Budget.Outcome Plans,string[] Blocked){
        internal Budget.Road[] Paths{get;init;}=Array.Empty<Budget.Road>();
        internal Lineup[] Alternatives{get;init;}=Array.Empty<Lineup>();
        internal Price? Balance{get;init;}
        internal Price? Keep{get;init;}
    }
    internal sealed record Lineup(Budget.Opening Course,Member[] Crew,Patch? Change,Entry? Offer,bool Bonus);
    internal readonly DecisionSheet Policy=new();
    internal bool Deferred;
    internal long Generation;
    internal readonly Dictionary<string,Selection> Selected=new(StringComparer.Ordinal);
    internal readonly List<Patch> Patches=new();
    internal readonly Dictionary<string,string> Text=new(StringComparer.Ordinal);
    internal readonly Budget.Road?[] Ways=new Budget.Road?[2];
    internal int Page,Branch;
    internal bool Known,Split,Receipt,AskLock;
    internal double Offset;
    internal string Missing="",Incoming="",Remove="";
    internal int Slot=-1;
    internal bool Retain;
    internal int? ReserveAP;
    internal string Token="",Voucher="";
    internal string Read(string key)=>Text.GetValueOrDefault(key,"");
    internal static int? Number(string text,int max){
        string s=text.Trim();
        return s.Length is >0 and <=4&&s.All(c=>c is >= '0' and <= '9')&&int.TryParse(s,out int n)&&n<=max?n:null;
    }
    internal static string Stamp(Run r,string voucher){
        var x=Meal.Read(r);
        return string.Join("|",Catalog.Topic,r.Id,r.Floor,r.Difficulty,r.Done,r.StageId,x.Target,Meal.Gold(r),Meal.Hope(r),
            Meal.GoldReserve(r),x.ReserveHope,x.Capacity,Meal.Life(r),Meal.Shield(r),Meal.Stat(r,"行动力"),Meal.VerifyFirst(r),
            r.Map is {} b?Meal.Current(b):"",string.Join(",",r.Team),string.Join(",",EndingRoute.Selected(r)),
            string.Join(",",EndingRoute.Possessions(r).OrderBy(v=>v,StringComparer.Ordinal)),Meal.Chain(r),voucher,
            string.Join(",",BG.Members(r).Select(name=>name+"/"+BG.Rank(r,name)+"/"+(int)Meal.Status(r,name)+"/"+x.Out.Contains(BG.Identity(name)))),
            string.Join(",",x.Skills.OrderBy(k=>k.Key).Select(k=>k.Key+"="+k.Value)));
    }
    internal static string[] Team(Run r)=>Meal.Ready(r,Meal.Target(r),true).Where(Meal.People.Value.ContainsKey).ToArray();
    internal static string[] Reserves(Run r)=>Meal.Ready(r,Meal.Target(r),false)
        .Where(n=>!Meal.OnTeam(r,n)&&Meal.People.Value.ContainsKey(n)&&Meal.Status(r,n) is Meal.Duty.Checked or Meal.Duty.Waiting&&BG.Rank(r,n)>=0).ToArray();
    internal static Entry[] Choices(Run r,string actual,Meal.Voucher kind,int seats){
        var entries=Reserves(r).Select(n=>new Entry(n,BG.Rank(r,n),Meal.Status(r,n)==Meal.Duty.Waiting,null,true)).ToList();
        if(!string.IsNullOrWhiteSpace(actual)&&kind is Meal.Voucher.Normal or Meal.Voucher.Retrieved or Meal.Voucher.Emergency){
            var f=Meal.Diagnose(r,Meal.Target(r),false);
            foreach(var q in Meal.Compare(r,f,actual,kind,seats).Options){
                bool upgrade=q.Own&&q.Verb=="进阶"&&Meal.OnTeam(r,q.Name)&&BG.Rank(r,q.Name)==1&&
                    !Meal.OneBattle(r,q.Name)&&q.Grade==2;
                if((!q.Own||upgrade)&&q.Fits&&q.Quoted&&q.Price!=null&&q.Result.Bid.Eligible&&q.Result.Bid.CanField&&
                    q.Result.Status is Actionability.Save or Actionability.Take&&Meal.People.Value.ContainsKey(q.Name))
                    entries.Add(new(q.Name,q.Grade,kind==Meal.Voucher.Emergency,q.Price,false){Promotion=upgrade});
            }
        }
        return entries.ToArray();
    }
    internal static Ability? Confirmed(string n,int grade,int slot){
        if(grade<0||!Meal.People.Value.ContainsKey(n)||!BG.Actors.ContainsKey(n))return null;
        return Meal.Member(n,grade).Options.FirstOrDefault(x=>x.Slot==slot);
    }
    internal static string RoleLine(Ability skill){
        string List(Role flags)=>string.Join("、",Enum.GetValues<Role>().Where(k=>k!=0&&(k&flags)!=0).Select(Meal.Title));
        return (skill.Primary==0?"无稳定职责":List(skill.Primary))+
            (skill.Conditional==0?"":"    条件 · "+List(skill.Conditional));
    }
    internal static string Label(int slot)=>slot==0?"基础":"技能 "+slot;
    internal static string Cash(Price p)=>p.Coins+" 锭  /  "+p.Hope+" 希望  /  "+p.Actions+" 行动";
    internal static Budget.Fit Cover(Member[] line,Role[] want)=>Budget.Match(
        line.Select(c=>new Budget.Person(c.Name,c.Skill.Primary)).ToArray(),want);
    internal static Role[] FirstDuty(int difficulty)=>difficulty>=14?
        new[]{Role.Income,Role.Block,Role.Heal,Role.Heal,Role.Burst}:new[]{Role.Income,Role.Block,Role.Heal,Role.Burst};
    internal static Role[] LaterDuty()=>new[]{Role.Guard,Role.Heal,Role.Heal,Role.Air,Role.Arts};

    internal static bool Fits(Entry item,Patch proposal){
        if(!proposal.Confirmed||!proposal.Cost.Valid||proposal.Branch is <0 or >2||proposal.Name!=item.Name||
             proposal.Retain&&item.Temporary||proposal.Branch>0&&!item.Owned)return false;
        if(proposal.Deferred&&(!item.Temporary||proposal.Branch!=0||proposal.Retain))return false;
        if(item.Promotion&&(item.Owned||item.Temporary||proposal.Branch!=0||proposal.Replace!=""))return false;
        if(item.Owned)return true;
        return item.Quoted!=null&&(item.Temporary?proposal.Cost.Coins==item.Quoted&&proposal.Cost.Hope==0:
            proposal.Cost.Hope==item.Quoted&&proposal.Cost.Coins==0);
    }
    internal Report Forecast(Run r,Entry[] entries)
    {
        var f=Meal.Chain(r);
        var warnings=new HashSet<string>(StringComparer.Ordinal);
        var first=FirstDuty(r.Difficulty);
        var last=LaterDuty();
        var team=Team(r);
        var line=new List<Member>();
        int cap=Meal.Read(r).Capacity;
        if(!f.Pair||r.Floor is not (4 or 5)||r.Done||!Meal.Black)warnings.Add("先核对四、五层的二三连打目标。");
        if(f.Locked)warnings.Add("已锁入战斗，打完后再核对。");
        if(!f.Beacon||f.Discs==0)warnings.Add("先核对沙盘和信标，未到账的希望不计。");
        if(r.Floor==4)warnings.Add("先看缺口。到五层重读路线、行动力和余额。");
        if(cap is <1 or >24)warnings.Add("在本局设置里确认编队上限。");
        if(r.Difficulty<0)warnings.Add("请确认难度，核对所需治疗位。");
        if(r.Team.Count==0||team.Length!=r.Team.Count||team.Length>cap||
           team.Select(BG.Identity).Distinct().Count()!=team.Length)warnings.Add("核对编队、暂离和本战限制，不能借用缺席干员。");
        foreach(var n in team){
            if(!Selected.TryGetValue(n,out var selection)||Confirmed(n,BG.Rank(r,n),selection.Slot) is not {} held)continue;
            line.Add(new(n,held,selection.Retain&&Meal.Status(r,n)!=Meal.Duty.Last));
        }
        if(line.Count!=team.Length)warnings.Add("尚有本战成员的技能或去留未核。");
        if(!Known)warnings.Add("确认后战可能分支，未知分支不按无损通过。");
        if(Split&&!line.Any(n=>n.Keep&&n.Name==Missing))warnings.Add("为备选分支指定一位不能继续上场的成员。");
        bool risk=Meal.Life(r)==null||Meal.Life(r)+(Meal.Shield(r)??0)<=3;
        var wallet=Price.Read(Meal.Gold(r),Meal.Hope(r),Meal.VerifyFirst(r)?null:Meal.Stat(r,"行动力",false,99));
        var hand=Price.Read(Math.Clamp(Meal.Read(r).ReserveGold,0,999),Math.Clamp(Meal.Read(r).ReserveHope,0,999),ReserveAP);
        if(wallet==null||hand==null)warnings.Add("核对随身锭、希望、行动和预留。未填行动预留时不猜零。");
        var baseTeam=line.ToArray();
        var stable=baseTeam.Where(t=>t.Keep).ToArray();
        var now=Cover(baseTeam,first);var later=Cover(stable,last);
        var open=new List<Budget.Opening>();
        var issues=new HashSet<string>(StringComparer.Ordinal);
        Member[]? With(Member[] source,Patch patch,Role[] needs){
            var item=entries.FirstOrDefault(x=>x.Name==patch.Name);
            if(item==null||!Fits(item,patch)||Confirmed(item.Name,item.Grade,patch.Slot) is not {} ability)return null;
            if(item.Promotion){
                if(BG.Rank(r,item.Name)!=1||item.Grade!=2||!Meal.OnTeam(r,item.Name)||Meal.OneBattle(r,item.Name))return null;
                var held=source.SingleOrDefault(n=>n.Name==item.Name);
                if(held==null||held.Keep!=patch.Retain)return null;
                var changed=source.Select(n=>n.Name==item.Name?n with{Skill=ability}:n).ToArray();
                if(!Cover(changed,needs).Full){issues.Add(item.Name+" · 进阶后仍有必需岗位空缺。");return null;}
                return changed;
            }
            if(source.Any(n=>BG.Identity(n.Name)==BG.Identity(patch.Name))||
                !item.Owned&&Meal.HeldForPlan(r).Any(n=>BG.Identity(n)==BG.Identity(patch.Name)))return null;
            if(item.Owned&&!Reserves(r).Contains(item.Name))return null;
            var crew=source.Where(n=>n.Name!=patch.Replace).ToList();
            if(crew.Count>=cap){issues.Add(patch.Name+" · 没有确认的空位。");return null;}
            if(patch.Replace!=""){
                if(crew.Count==source.Length||risk){
                    issues.Add(patch.Name+" · 换人对象或生存风险待核。");return null;
                }
                var only=source.First(n=>n.Name==patch.Replace).Skill.Primary;
                var total=crew.Aggregate(ability.Primary,(x,y)=>x|y.Skill.Primary);
                if((only&~total)!=0){
                    issues.Add(patch.Name+" · 保留 "+patch.Replace+" 的唯一职责。");return null;
                }
            }
            crew.Add(new(item.Name,ability,!item.Temporary&&patch.Retain));
            var result=crew.ToArray();
            if(!Cover(result,needs).Full){issues.Add(patch.Name+" · 补位后仍缺 "+Meal.Join(Cover(result,needs).Gaps)+"。");return null;}
            return result;
        }
        var alternatives=new List<Lineup>();
        void Add(string label,Member[] selected,Price cost,Patch? change=null,Entry? offer=null){
            if(!Cover(selected,first).Full)return;
            var branches=new List<Budget.Branch>();
            var plus=new List<Budget.Branch>();
            for(int i=1;i<=(Split?2:1);i++){
                var remain=selected.Where(n=>n.Keep&&(i==1||n.Name!=Missing)).ToArray();
                var replies=new List<Budget.Answer>();var extra=new List<Budget.Answer>();
                void Reply(Member[] unit,Budget.Answer answer){
                    if(!Cover(unit,last).Full)return;
                    replies.Add(answer);
                    if(ReservePlan.Extra(unit,last,Policy.Later))extra.Add(answer);
                }
                if(change is {Deferred:true}&&offer!=null){
                    // The original quote is paid once, before the first fight.
                    // No participation there. The checked deployment belongs to
                    // the second encounter, subject to its own capacity check.
                    if(With(remain,change,last) is {} fresh)
                        Reply(fresh,new(change.Name+" · 应急首战未用",default(Price)));
                }else{
                    Reply(remain,new("原队",default(Price)));
                    foreach(var patch in Patches.Where(p=>p.Branch==i)){
                        if(With(remain,patch,last) is {} patched)Reply(patched,new(patch.Name+" "+Label(patch.Slot),patch.Cost));
                    }
                }
                var branch=new Budget.Branch(i==1?"原定留队":Missing+" 缺席",replies.ToArray(),Known);
                branches.Add(branch);plus.Add(branch with{Options=extra.ToArray()});
            }
            var course=new Budget.Opening(label,cost,branches.ToArray());
            open.Add(course);
            alternatives.Add(new(course,selected,change,offer,false));
            if(plus.Count>0&&plus.All(b=>b.Options.Length>0))
                alternatives.Add(new(course with{Later=plus.ToArray()},selected,change,offer,true));
        }
        if(warnings.Count==0){
            Add("当前编队",baseTeam,default);
            foreach(var x in Patches.Where(x=>x.Branch==0)){
                var offer=entries.FirstOrDefault(e=>e.Name==x.Name);
                if(offer==null||!Fits(offer,x))continue;
                var candidate=x.Deferred?baseTeam:With(baseTeam,x,first);
                string kind=offer.Promotion?"进阶 · ":offer.Temporary?"应急 · ":offer.Owned?"后备 · ":"招募 · ";
                string when=x.Deferred?" · 留至后战":x.Retain?" · 留队":" · 仅本战";
                if(candidate!=null)Add(kind+x.Name+" "+Label(x.Slot)+when,candidate,x.Cost,x,offer);
            }
        }
        var paths=Ways.OfType<Budget.Road>().Select(a=>a.Fare is {Valid:true} fare?
            a with{Fare=fare+new Price(f.Fee,0,0)}:a with{Known=false}).ToArray();
        var report=warnings.Count>0?new Budget.Outcome(Array.Empty<Budget.Choice>(),Array.Empty<string>()):
            Budget.Solve(wallet,hand,open.ToArray(),paths);
        return new(baseTeam,first,last,now,later,report,warnings.Concat(issues).ToArray()){
            Paths=paths,Balance=wallet,Keep=hand,Alternatives=alternatives.ToArray()};
    }
}
