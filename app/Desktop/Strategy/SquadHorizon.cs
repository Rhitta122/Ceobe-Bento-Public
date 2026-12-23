using System;
using System.Linq;
using System.Collections.Generic;

namespace Bento.Strategy;

// Roles are taken from ONE proposed loadout. A flexible character cannot
// fill both slots of an archetype. No name, job or relic alone grants a role.
internal static class SquadHorizon
{
    internal sealed record Pair(string Style,Role Left,Role Right);
    internal sealed record Core(string Name,string First,string Second,int Backups);
    internal sealed record Link(string Name,string Anchor,Role Missing);
    internal sealed record Gap(Need Need,int Units,int Score);
    internal sealed record Squad(Core[] Systems,Gap[] Gaps,string[] KeyMembers,bool Pressure,Link[] Near);
    internal static readonly Pair[] Styles={
        new("接线续航",Role.Block,Role.Heal),new("对空清杂",Role.Air,Role.Area),
        new("法伤控场",Role.Arts,Role.Control),new("回费爆发",Role.Income,Role.Burst),
        new("机动控场",Role.Relief,Role.Control),new("承伤爆发",Role.Guard,Role.Burst)
    };
    // Trained on paired missing vs conditional decisions. This coefficient
    // applies only to one conditional answer to a single job. It is not a probability.
    internal static int Discount(bool pressure)=>pressure?75:50;
    internal static Squad Inspect(Roster roster,bool pressure,bool danger)
    {
        var plan=roster.Before;
        var ids=plan.Skills.Keys.OrderBy(k=>k,StringComparer.Ordinal).ToArray();
        bool Full(string id,Role role)=>plan.Skills[id].Coverage(role)==2;
        var systems=new List<Core>();
        var near=new List<Link>();
        foreach(var p in Styles){
            var left=ids.Where(x=>Full(x,p.Left)).ToArray();
            var right=ids.Where(x=>Full(x,p.Right)).ToArray();
            var links=(from a in left from b in right where a!=b select (a,b)).ToArray();
            if(links.Length==0){
                if(left.Length>0&&right.Length==0)near.Add(new(p.Style,left[0],p.Right));
                if(right.Length>0&&left.Length==0)near.Add(new(p.Style,right[0],p.Left));
                continue;
            }
            var (x,y)=links[0];
            // Only call a pair replaceable if either member can leave.
            int spare=(links.Any(z=>z.a!=x&&z.b!=x)?1:0)+(links.Any(z=>z.a!=y&&z.b!=y)?1:0);
            systems.Add(new(p.Style,x,y,spare));
        }
        int Cost(Need n,int u)=>n.Count==1&&u==1?n.Weight*Discount(pressure):
            n.Weight*(2*n.Count-u)*100/(2*n.Count);
        var gaps=roster.Needs.Select(n=>new Gap(n,plan.Strength[n.Role],Cost(n,plan.Strength[n.Role])))
            .Where(x=>x.Units<x.Need.Count*2)
            .OrderByDescending(x=>danger && x.Need.Role is Role.Heal or Role.Block)
            .ThenByDescending(x=>x.Score).ThenBy(x=>x.Units).ThenBy(x=>x.Need.Role).ToArray();
        // Protect a credited contributor if removing them leaves no other
        // continuous answer (or violates an explicit multi-person demand).
        var keys=roster.Needs.SelectMany(n=>{
            var a=ids.Where(id=>n.Coverage(plan.Skills[id])==2).ToArray();
            if(a.Length>n.Count)return Array.Empty<string>();
            var partial=ids.Where(id=>n.Coverage(plan.Skills[id])==1).ToArray();
            return a.Length<n.Count&&partial.Length==1?a.Concat(partial).ToArray():a;
        }).Distinct().ToArray();
        // A link is only worth pursuing if it addresses an actual unmet need.
        var relevant=(from g in gaps from l in near where g.Need.Role==l.Missing select l).ToArray();
        return new(systems.OrderByDescending(s=>s.Backups).ToArray(),gaps,keys,pressure,relevant);
    }

    internal enum Kind{ Other, Fight, Hard, Shop, Camp, Send, Goal, Check, Choice, Recruit }
    internal sealed record Stop(string At,string Name,Kind Type,string Cost="",string Task="",bool End=false,int? CoinLimit=null,bool CheckBalance=false,bool Exposed=false)
    {
        internal int TravelAward {get;init;}
        internal bool NoOutlook {get;init;}
    }
    internal sealed record Step(Stop Node,string Advice,int? Ceiling);
    internal sealed record After(Roster Fit,string Note);
    internal sealed record Look(Squad Team,Step[] Steps)
    {
        internal string Recheck {get;init;}="";
        internal Squad? NextBattle {get;init;}
    }
    internal sealed record State(int? Coins,int? Hope,bool Danger,bool Ready,string ThemeHint,int Reserved=0,string? ShopHope=null);
    internal static IEnumerable<Stop> Prefix(IEnumerable<Stop> route)
    {
        foreach(var node in route.Take(3)){
            yield return node;
            if(node.Type is Kind.Check or Kind.Goal||node.End)yield break;
        }
    }
    internal static Look PlanAhead(Roster fit,IEnumerable<Stop> route,State s,Func<Role,string> title,After? transition=null)
    {
        var road=Prefix(route).ToArray();
        bool danger=s.Danger||road.Any(n=>n.Exposed);
        var team=Inspect(fit,road.Any(n=>n.Type==Kind.Hard),danger);
        var start=team;
        Squad? later=transition==null?null:Inspect(transition.Fit,team.Pressure,danger);
        bool ready=s.Ready&&fit.Before.Skills.Count>0;
        string Focus()=>!ready?"先核对上场名单":team.Gaps.Length==0?"核对主力技能与替补":
            (team.Gaps[0].Units==0?"补":"稳住")+title(team.Gaps[0].Need.Role);
        int? coins=road.Any(n=>n.CheckBalance)?null:s.Coins;
        // A future mandatory debit caps the FIRST optional purchase, even if
        // the rest of the visible path would later return coins.
        foreach(var n in road)if(n.CoinLimit is int limit&&coins!=null)coins=Math.Min(coins.Value,Math.Max(0,limit));
        var result=new List<Step>();
        bool quote=false,firstFight=true,canPatch=false;
        string Response()=>!ready?"先查实际出战名单。":team.Gaps.FirstOrDefault()?.Need.Role switch{
            Role.Heal=>"若仍缺治疗，尽量分批接敌，留一人替换前排。",
            Role.Block=>"若仍缺阻挡，先算首波部署费和第二接敌位。",
            Role.Air=>"若对空仍不稳，核对航线和技能空窗。",
            Role.Income=>"若还缺回费，先排低费开局，别等高费主力。",
            Role.Area=>"若仍缺清杂，留一轮技能处理积怪。",
            Role.Control=>"若缺控场，检查敌人免疫，预留第二道阻挡。",
            Role.Burst=>"若爆发不足，先核关键波次能否转好技能。",
            _=>"核对技能空窗和部署费用。"};
        for(int i=0;i<road.Length;i++){
            var n=road[i];
            string focus=Focus(),response=Response();
            var next=road.Skip(i+1).ToArray();
            bool fight=next.Any(z=>z.Type is Kind.Fight or Kind.Hard);
            bool hard=next.Any(z=>z.Type==Kind.Hard);
            bool shop=next.Any(z=>z.Type==Kind.Shop);
            var choice=road.Take(i).LastOrDefault(z=>z.Type==Kind.Choice&&z.Name!="经过");
            bool task=next.Any(z=>z.Type==Kind.Goal);
            int? cap=null;
            string text;
            switch(n.Type){
                case Kind.Check:text="先确认"+n.Task+"。核实前不计收益，后续暂缓。";break;
                case Kind.Goal:text="可能推进"+n.Task+"。核对选项和交付物，确认后重排。";break;
                case Kind.Shop:
                    if(quote)text="先扣前店实付，再核余额。未确认前不安排第二笔。";
                    else if(task)text="后面有结局条件，核对交付代价前先留锭。";
                    else if(next.Any(z=>z.Type==Kind.Check))text="后续费用待核，先看实际商品，留足移动资源。";
                    else if(choice!=null)text="过「"+choice.Name+"」后重读余额、希望和预留，再比较商品。";
                    else if(!ready||coins==null)text="先核对名单、余额和预留，再比较商品。";
                    else if(coins<=0)text="没有可自由支配的锭，先留资源。";
                    else{
                        cap=coins;quote=true;
                        string leave=s.Reserved>0?"（预留 "+s.Reserved+" 锭）":"";
                        text="购物上限 "+coins+" 锭"+leave+"。"+(s.ShopHope??(s.Hope!=null?"按当前余额，招募可用 "+s.Hope+" 希望。":"招募希望待核。"))+
                            (team.Gaps.Length==0?"分工已齐，无明确提升先留锭。":(hard||danger?"战前急需":"优先")+focus+"，否则留锭。");
                        canPatch=team.Gaps.Length>0;
                    }
                    break;
                case Kind.Recruit:
                    // Blackflow emergency hires use ingots and last one battle.
                    if(quote||task||choice!=null||!ready||coins==null||next.Any(z=>z.Type==Kind.Check))
                        text="先核雇价、实付余额与预留，雇员只打一战。";
                    else if(!fight||coins<=0)text="先留锭，确认下一场和实际雇价。雇员只打一战。";
                    else{
                        quote=true;cap=coins;canPatch=team.Gaps.Length>0;
                        text="临雇合计至多 "+coins+" 锭，"+(team.Gaps.Length==0?"分工已齐可跳过":"只为下一战"+focus)+"。上场一战后重新核人。";
                    }
                    break;
                case Kind.Camp:
                    text=danger?"有恢复选项就先保命，再核生命与护盾。":
                        hard?"下场有高压战，优先保住主力和续航。":"先看恢复选项，奖励到账再算。";break;
                case Kind.Send:
                    text=!ready?"未核编队，先别派人。":danger||hard?"先留全队，检查不派遣选项。":
                        team.KeyMembers.Length>0?"先留"+string.Join("、",team.KeyMembers.Take(2))+(team.KeyMembers.Length>2?"等人":"")+"，派遣前核对替补。":"派遣前用剩余阵容重算。";break;
                case Kind.Hard:case Kind.Fight:
                    text=(firstFight?"":"先看上战结算。")+(danger?"先核能否避战。":"")+
                        (canPatch?"按实购重排。":ready?"战前"+focus+"。":"");
                    if((n.Type==Kind.Hard||!ready||canPatch)&&(!ready||team.Gaps.Length!=0))text+=response;
                    else if(hard)text+="后面有高压战，优先保生命。";
                    else if(shop)text+="战后读到余额再看商店。";
                    if(firstFight&&later!=null&&transition!=null){
                        text+=transition.Note;
                        team=later;
                        ready=s.Ready&&transition.Fit.Before.Skills.Count>0;
                    }
                    firstFight=false;canPatch=false;break;
                case Kind.Choice:text=n.Task;break;
                default:
                    text=task?"保留结局交付物，别先交换。":hard?"高压战前，"+focus+"，慎换即时战力。":
                        shop?"留锭到商店，先看无代价选项。":fight?focus+"，不预支奖励。":s.ThemeHint;
                    break;
            }
            result.Add(new(n,text,cap));
        }
        return new(start,result.ToArray()){NextBattle=later,Recheck=transition?.Note??""};
    }
}
