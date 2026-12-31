// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

// One explicit development comparison. No global policy, UI state, journal or model file.
// A score is an absolute value interval on the same scale as skipping this voucher.
// Unknown facts stay null. A policy unable to bound their effect must abstain.
internal sealed class PickDecision13
{
    internal sealed record Context(string Topic,string? Stage,int? Floor,int Difficulty,int Hope,int Reserve,
        int Capacity,IReadOnlyList<string> Active,IReadOnlyList<string> Team,IReadOnlyList<Need> Needs,
        IReadOnlyList<Role> Missing,IReadOnlyList<Role> Partial,bool Complete);
    internal sealed record Option(string? Name,string Verb,int? Cost,int? Left,int? Grade,int? Level,int? Slot,
        bool Temporary,bool Direct,bool Promotion,Actionability? Original,int Gain,int Net,int Tie,
        IReadOnlyList<Role> Improves,IReadOnlyList<SkillChange> Changes,int RelicChange)
    {
        internal bool Save=>Name==null;
        internal int Benefit {get;init;}
    }
    internal sealed record Value(decimal Lower,decimal Upper,string Basis);
    internal sealed record Row(Option Action,string Blocked,Value? Score=null);
    internal sealed record Report(string Topic,string? Original,string? Selected,string Reason,
        IReadOnlyList<Row> Rows,Context? Input=null);
    internal Report? Last {get;private set;}
    // A validated action policy can be scoped to one synchronous comparison.
    // The normal UI and the offline player use exactly the same quote path.
    [ThreadStatic] static PickDecision13? current;
    internal static PickDecision13? Current=>current;
    internal T Apply<T>(Func<T> compare){
        if(current!=null)throw new InvalidOperationException("nested ticket policy");
        current=this;
        try{return compare();}finally{current=null;}
    }
    readonly string topic;
    readonly Func<Context,Option,Value?>? score;
    internal PickDecision13(string topic,Func<Context,Option,Value?>? score=null)
    {this.topic=topic;this.score=score;}

    // Whole-set scoring is required for a relative ranker. Never treat the
    // intercept of a trained ranking function as the value of passing.
    bool budgeted, boundLevels;
    Func<Context,Option,double?>? ranking;
    internal static PickDecision13 Budgeted(string topic,Func<Context,Option,double?>? rank=null,bool boundMissingLevels=false)
        =>new(topic){budgeted=true,ranking=rank,boundLevels=boundMissingLevels};

    static IReadOnlyList<T> Snapshot<T>(IEnumerable<T> source)=>Array.AsReadOnly(source.ToArray());
    static Option Describe(Meal.Quote q)
    {
        var b=q.Result;
        return new Option(q.Name,q.Verb,q.Price,b.Left,q.Grade,q.Ticket.Level,b.Slot,q.Ticket.Temporary,
            q.Ticket.Direct,q.Own,b.Status,b.Gain,b.Utility,b.Bid.Tie,Snapshot(b.Improves),
            Snapshot(b.Changes),q.Impact?.Change??0){Benefit=b.Slot==null?0:b.Gain+Math.Clamp(b.Bid.Fit,0,60)};
    }
    static string Check(Run run,Meal.Field field,Meal.Quote q,int? hope,int reserve)
    {
        var b=q.Result;
        if(!b.Bid.Eligible||b.Status==Actionability.Invalid)return "资格或身份冲突";
        if(!q.Fits||!b.Bid.CanField||b.Status==Actionability.OffTeam||!Meal.BattleAllowed(run,q.Name)||
            BG.Away(run,q.Name)||run.Sarkaz?.Away.Any(n=>BG.Identity(BG.Canon(n))==BG.Identity(q.Name))==true)
            return "不可上场";
        if(q.Returning||q.Own!=b.Bid.Promotion||q.Own!=field.Active.Contains(q.Name)||
            b.Bid.Member.Id!=BG.Identity(q.Name)||q.Own&&BG.Rank(run,q.Name)!=1)return "身份待核";
        if(!q.Quoted||q.Price==null||q.Price!=q.Ticket.Price||q.Price!=b.Bid.Cost)return "券价待核";
        if(HopeBudget.Account(hope,reserve,q.Price,new()) is not {} bill||bill.Left!=b.Left)return "余额待核";
        if(bill.Left<0||b.Status==Actionability.CannotPay)return "超支";
        if(!bill.Allowed)return "预留";
        if(b.Status is not (Actionability.Save or Actionability.Take))return "状态待核";
        if(b.Limited||q.Proposed is not {Limited:false} after)return "受限搜索";
        if(b.Slot is not >0||!after.Skills.TryGetValue(b.Bid.Member.Id,out var skill)||
            b.Slot!=skill.Slot||!b.Bid.Member.Options.Contains(skill)||after.Skills.Count>field.Fit.Capacity)
            return "无可核上场位";
        if(b.Loses.Length!=0||!CounterLine.Protects(field.Plan,after)||
            field.Fit.Needs.Any(n=>Math.Min(n.Count,after.Skills.Values.Count(s=>n.Coverage(s)==2))<
                                  Math.Min(n.Count,field.Plan.Skills.Values.Count(s=>n.Coverage(s)==2))))
            return "损失现有职责";
        if(field.Prep is {Comparing:true} p&&!CounterLine.Assign(p.Match.Posts,after.Skills,p.Excluded).Keeps(p.Line))
            return "损失应对人手";
        if(q.Impact?.Effect is {LostSurvival:true} or {Incomplete:true}||q.Impact?.Change<0)
            return "藏品条件或生存待核";
        if(q.Note!=""||q.Mechanism!=""||q.TieNote!=""||q.Counter!=null||q.Eligibility!="")
            return "保留专项判定";
        return "";
    }

    // An incomplete roster can support a question, never a new spending decision.
    // A sweep must produce the same unambiguous leader before it can change that question.
    internal static string? CheckFirst(Run run,Meal.Field field,Meal.Slate slate,PickDecision13? trial)
    {
        if(Meal.Hope(run) is not int hope||slate.Options.Length==0||
            Meal.OnVoucher(run).Indicator!=""||Meal.Black&&ForestExchange.Bed(run)!=ForestExchange.BedState.Absent||
            run.Bag.Any(g=>!g.used&&RelicBridge.Candidate(g)&&RelicBridge.Match(g)==null)||
            slate.Options.DistinctBy(q=>BG.Identity(q.Name)).Count()!=slate.Options.Length)return null;
        var setup=Meal.Read(run);
        if(setup.Capacity is <1 or >13||setup.Capacity!=field.Fit.Capacity||
            run.Team.Count>setup.Capacity||run.Team.Count==0||setup.ReserveHope is <0 or >999)return null;
        var rows=slate.Options.Where(q=>q.PendingNet>=0&&(q.Price==0||q.PendingNet>0)
                &&Check(run,field,q,hope,setup.ReserveHope)=="")
            .OrderByDescending(q=>q.PendingNet).ThenBy(q=>q.Price).ThenBy(q=>q.Name,StringComparer.Ordinal).ToArray();
        if(rows.Length==0)return null;
        string prior=rows[0].Name;
        if(rows.Length==1||trial?.ranking==null||trial.topic!=Catalog.Topic)return prior;
        var input=new Context(Catalog.Topic,field.Target?.id,run.Floor>0?run.Floor:null,run.Difficulty,hope,
            setup.ReserveHope,setup.Capacity,Snapshot(field.Active),Snapshot(run.Team.Select(BG.Canon)),
            Snapshot(field.Fit.Needs),Snapshot(field.Plan.Missing),Snapshot(field.Plan.Partial),false);
        var parent=current;current=null;
        try{
            var bounds=ActionBudget16.Bounds(input,rows.Select(Describe).ToArray(),trial.ranking,trial.boundLevels);
            if(bounds==null)return prior;
            int winner=Enumerable.Range(0,rows.Length).MaxBy(i=>bounds[i].low);
            return bounds.Where((x,i)=>i!=winner).All(x=>x.high<bounds[winner].low)?rows[winner].Name:prior;
        }catch(Exception){return prior;}
        finally{current=parent;}
    }

    internal Meal.Slate Decide(Run run,Meal.Field field,Meal.Voucher type,Meal.Slate original)
    {
        var options=original.Options;
        string? before=options.FirstOrDefault(q=>q.Spend)?.Name;
        var rows=new List<Row>();
        Context? input=null;
        Meal.Slate Finish(string why,Meal.Slate? changed=null)
        {
            var result=changed??original;
            Last=new(Catalog.Topic,before,result.Options.FirstOrDefault(q=>q.Spend)?.Name,why,Snapshot(rows),input);
            return result;
        }
        if(options.Length==0)return Finish("无候选");
        if(type!=Meal.Voucher.Normal||original.Hire!=null)return Finish("特殊券");
        if(topic!=Catalog.Topic||topic is not ("sami" or "sarkaz" or "sui" or "blackflow"))return Finish("主题不符");
        var setup=Meal.Read(run);
        int? hope=Meal.Hope(run);
        foreach(var q in options)rows.Add(new(Describe(q),Check(run,field,q,hope,setup.ReserveHope)));
        if(original.Skipped.Length!=0)return Finish("券面有遗漏或冲突");
        if(run.Done||Meal.ChainLocked(run)||hope is not int balance||setup.Stale||run.UnclearLayer||setup.ReserveHope is <0 or >999)return Finish("余额待核");
        var team=run.Team.Select(BG.Canon).ToArray();
        if(field.TeamOnly||field.Unknown.Length+field.Unverified!=0||field.Plan.Limited||
            field.Active.Length==0||setup.Capacity is <1 or >13||field.Fit.Capacity!=setup.Capacity||
            team.Length==0||team.Length>setup.Capacity||team.DistinctBy(BG.Identity).Count()!=team.Length||
            team.Except(field.Active).Any()||!Meal.Ready(run,field.Target).SequenceEqual(field.Active)||
            !field.Fit.MatchesTicket(balance,setup.ReserveHope,
                field.Active.Select(n=>Meal.Equipped(run,field.Target,n,BG.Rank(run,n)))))
            return Finish("编队或容量待核");
        if(options.DistinctBy(q=>BG.Identity(q.Name)).Count()!=options.Length||
            run.Team.Concat(run.Roster).Select(BG.Canon).Distinct().GroupBy(BG.Identity).Any(g=>g.Count()>1))
            return Finish("同一身份多形态");
        if(Meal.OnVoucher(run).Indicator!=""||Meal.Black&&ForestExchange.Bed(run)!=ForestExchange.BedState.Absent||
            run.Bag.Any(g=>!g.used&&RelicBridge.Candidate(g)&&RelicBridge.Match(g)==null))
            return Finish("藏品归属或附加效果待核");
        if(rows.Any(x=>x.Blocked is "券价待核" or "余额待核" or "受限搜索" or "身份待核" or
            "资格或身份冲突" or "藏品条件或生存待核" or "保留专项判定")||
            rows.Any(x=>x.Action.Original==Actionability.Take&&x.Blocked!=""))return Finish("保留原判");
        if(rows.All(x=>x.Blocked!=""))return Finish("无可比较候选");
        input=new(topic,field.Target?.id,run.Floor>0?run.Floor:null,run.Difficulty,balance,setup.ReserveHope,
            setup.Capacity,Snapshot(field.Active),Snapshot(team),Snapshot(field.Fit.Needs),
            Snapshot(field.Plan.Missing),Snapshot(field.Plan.Partial),original.Observed?.Complete==true);
        rows.Add(new(new(null,"留希望",0,balance,null,null,null,false,false,false,null,0,0,0,
            Array.Empty<Role>(),Array.Empty<SkillChange>(),0),""));
        if(score==null&&!budgeted)return Finish("未注入策略");
        string? strong=null;
        var parent=current;current=null;
        try {
            var ratings=budgeted?ActionBudget16.Recruit(input,rows.Where(x=>x.Blocked=="")
                .Select(x=>x.Action).ToArray(),ranking,boundLevels,n=>strong=n):null;
            if(budgeted&&ratings==null)return Finish("比较资料不全");
            for(int i=0,k=0;i<rows.Count;i++){
                var row=rows[i];
                if(row.Blocked=="")rows[i]=row with{Score=budgeted?ratings![k++]:score!(input,row.Action)};
            }
        } catch(Exception){return Finish("策略异常");}
        finally{current=parent;}
        var allowed=rows.Where(x=>x.Blocked=="").ToArray();
        if(allowed.Any(x=>x.Score is not {} v||v.Lower>v.Upper||string.IsNullOrWhiteSpace(v.Basis)))
            return Finish("策略缺证或区间无效");
        var winner=allowed.MaxBy(x=>x.Score!.Lower)!;
        if(allowed.Any(x=>x!=winner&&x.Score!.Upper>=winner.Score!.Lower))return Finish("区间重叠");
        string? favored=!budgeted||strong==winner.Action.Name?winner.Action.Name:null;
        if(winner.Action.Name==before)return Finish("原判胜出",original with{PolicyWinner=favored});
        var next=options.ToArray();
        if(winner.Action.Save){
            for(int i=0;i<next.Length;i++)
                if(next[i].Spend)next[i]=next[i] with{Result=next[i].Result with{Status=Actionability.Save},
                    Note="保留希望，等下一次机会"};
            return Finish("改为留希望",original with{Options=next});
        }
        int index=rows.IndexOf(winner);
        var pick=next[index];
        Array.Copy(next,0,next,1,index);
        next[0]=pick with{Result=pick.Result with{Status=Actionability.Take},Eligibility="在可用希望内优先核对"};
        return Finish(before==null?"改为招募":"调整首选",original with{Options=next,PolicyWinner=favored});
    }
}
