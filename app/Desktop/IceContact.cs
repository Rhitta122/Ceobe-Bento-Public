using BG=Tide.BossGuide;
using I=Tide.IceIntel;
namespace Tide;

// Compare a threat with a confirmed run. The profile can be viewed outside
// the current level. A recommendation must also match this run's target and card.
internal static class IceContact {
    internal sealed record Need(string Key,string Action);
    internal sealed record Choice(string Name,int Slot,int Rank,bool Reserve,int? Capacity=null){
        public string Short=>Name+(Slot>0?" S"+Slot:"")+(Capacity is int n?" · 基础 "+n:"");
        public string Label=>(Reserve?"替补 ":"")+Short;
    }
    internal static int? Base(string name,int phase)=>IceReach.Info?.actors.GetValueOrDefault(name)?.BasicBlock(phase);
    internal static Choice[] Guards(Run r,int minimum){
        if(r.Done||r.Sarkaz!=null||minimum<2)return Array.Empty<Choice>();
        var team=BG.Available(r,true).ToHashSet();
        return BG.Available(r).Select(name=>{
            int rank=BG.Rank(r,name);
            return new Choice(name,0,rank,r.Team.Count>0&&!team.Contains(name),Base(name,rank));
        }).Where(a=>a.Capacity>=minimum)
          .OrderBy(a=>a.Reserve).ThenByDescending(a=>a.Capacity)
          .ThenBy(a=>a.Name,StringComparer.Ordinal).ToArray();
    }
    internal static string Budget(int cost,int? current,int? taken){
        if(cost is not (2 or 3)||current is not (>=0 and <=99)||taken is not (>=0 and <=99))
            return "填实际阻挡上限与已被占用的点数。上限已计技能和减益，不重复扣。";
        if(taken>current)return "已占超过当前上限。先核对技能变化和场上实际接敌。";
        int free=current.Value-taken.Value;
        return free<cost?$"剩 {free} 点，还差 {cost-free} 点。先清占位小怪、补阻挡或另备拦截。":
            $"剩 {free} 点，接住后余 {free-cost} 点。另核可阻挡状态、站位与承伤。";
    }
    internal static bool Hidden(I.Foe p)=>p.Known.Any(v=>v.name=="隐匿")||p.Notes.Any(n=>n.Contains("新增隐匿"));
    internal static Need[] Risks(I.Foe p){
        var needs=new List<Need>();
        void Add(string role,string action){
            if(!needs.Any(s=>s.Key==role))needs.Add(new(role,action));
        }
        if(Hidden(p))Add("反隐","先核可揭示的格子与时机，靠阻挡接敌时另看免控和承伤。");
        if(p.CanFly)Add("对空",p.Air?"先让射程覆盖飞行路线。地面阻挡位留给同路其他敌人。":"可转入飞行。提前核对转态后的对空范围。");
        if(p.Known.Any(x=>x.name is "死亡爆炸" or "冰爆弹" or "寒霜一击" or "破冰" or "冰环")&&
            p.Known.Any(x=>x.detail.Contains("寒冷")||x.detail.Contains("冻结")))
            Add("解冻","挡线和治疗避免一起吃到寒冷。先核爆点与解冻时机。");
        if(p.normal?.damage=="法术")Add("抗法","分开承伤和治疗，提前检查能否抵住这一轮法术攻击。");
        if(p.rank=="BOSS")Add("爆发","先核阶段和能受伤的时机。留出处理同波小怪的技能。");
        if(!p.Air&&p.blockCost is not (0 or >1)&&!p.Immobile&&!p.Blink)
            Add("前排","按实际路线看接敌位。先核可否阻挡，未核实前另留输出。");
        if(p.normal!=null)Add("续航","确认治疗覆盖实际接敌格，分站避开溅射。");
        Add("清线","保留一轮处理同波敌人的技能，另看路线是否交汇。");
        return needs.Take(3).ToArray();
    }
    static bool Known(Run r,BG.Play candidate){
        if(candidate.slot<0||!BG.Available(r).Contains(candidate.name))return false;
        int rank=BG.Rank(r,candidate.name);
        if(rank<candidate.phase||IceReach.Info?.actors.GetValueOrDefault(candidate.name) is not {} unit)return false;
        return candidate.slot==0||unit.Allowed(rank).Any(s=>s.slot==candidate.slot);
    }
    internal static Choice[] Sources(Run r,BG.Plan plan,string role){
        var team=BG.Available(r,true).ToHashSet();
        return plan.Names(role).Select(n=>plan.Selected[n]).Where(p=>Known(r,p))
            .Select(p=>new Choice(p.name,p.slot,BG.Rank(r,p.name),r.Team.Count>0&&!team.Contains(p.name)))
            .OrderBy(p=>p.Reserve).ToArray();
    }
    internal static bool Aligned(Run r,I.StageData z,BG.Plan all){
        var target=BG.Resolve(r);
        return BG.Active(r)&&r.Sarkaz==null&&!all.TeamOnly&&target!=null&&all.Target.Ending==target.Ending&&
            all.Target.Exact?.id==target.Exact?.id&&(r.StageId==z.id||target.Exact?.id==z.id);
    }
    internal static (BG.Pick? choice,string why) Next(Run r,I.StageData z,I.Foe enemy,BG.Plan all,string labels,TacticTrainer? model){
        if(!Aligned(r,z,all)||enemy.extra||enemy.schedule.All(e=>e.Optional))return (null,"");
        var offers=BG.ReadOffers(labels,out var errors);
        if(errors.Length!=0||offers.Length==0||r.CoachTicket==""&&!BG.AdvanceMode(labels))return (null,"");
        var choices=BG.RankTicket(r,all,r.CoachTicket,r.CoachPrice,offers,model);
        var risks=Risks(enemy);
        bool heavy=enemy.blockCost>1&&Guards(r,enemy.blockCost.Value).Length==0;
        bool Usable(BG.Pick x)=>x.Enough&&x.Lost.Length==0&&(x.PriceSet||x.Temporary||x.AdvanceOnly)
            &&(!x.Promote||BG.Rank(r,x.Person.name)==1);
        if(heavy){
            foreach(var q in choices.Where(Usable)){
                int rank=q.Promote||q.Direct?2:Math.Min(1,BG.Top(q.Person));
                if(Base(q.Person.name,rank) is int cap&&cap>=enemy.blockCost)
                    return(q,$"基础阻挡 {cap}，接敌时仍要空出 {enemy.blockCost} 点");
            }
        }
        foreach(var q in choices.Where(Usable)){
            if(q.Score<=0||q.Skill.slot<0||q.NoNewSkill)continue;
            foreach(var need in risks)
                if(q.Skill.roles.Contains(need.Key)&&q.Gains.Any(g=>g.StartsWith("补"+need.Key)||g.StartsWith("加强"+need.Key)))
                    return(q,"兼顾"+all.Target.Name+"的"+need.Key+(BG.Light(q.Skill,need.Key)?"（过渡）":""));
        }
        return(null,"");
    }
}
