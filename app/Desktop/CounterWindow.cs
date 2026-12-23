// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // A skill window, a field object and a persistent talent are three
    // different answers. Only the existing persistent assignments can
    // satisfy the full-duration post in CounterLine.
    internal sealed record RevealOption(int Slot,int Rank,string How);
    internal static IEnumerable<RevealOption> Spotters(string name)
    {
        if(!People.Value.TryGetValue(name,out var actor))yield break;
        switch(actor.key){
            case "char_172_svrash":yield return new(0,2,"在场时攻击范围内持续反隐，另看站位与朝向。");break;
            case "char_4087_ines":yield return new(0,2,"攻击范围内反隐。撤退后影哨最多留一个。");break;
            case "char_336_folivo":yield return new(0,0,"摄影车周围八格反隐，要有落点和可用部署位。");break;
            case "char_4124_iana":yield return new(0,0,"幻影要先受击，只让攻击者短时显形。");break;
            case "char_4062_totter":yield return new(0,0,"本人可打隐匿，队友仍看不见。");break;
        }
        for(int i=0;i<actor.skills.Length;i++){
            var info=actor.skills[i];
            var cue=info.key switch{
                "skchr_svash2_2"=>"前方最多六个目标显形，7 级 5 秒、专三 6 秒。先对准迎敌方向。",
                "skchr_svash2_3"=>"开技覆盖扩大的攻击范围，7 级与专三均持续 48 秒，结束后要接续。",
                "skchr_mantra_3"=>"范围扩大后能破隐，7 级与专三均持续 40 秒，等敌人进圈再开。",
                "skchr_tknogi_1"=>"技能期间让攻击范围内的敌人显形，7 级 31 秒、专三 35 秒。",
                "skchr_elysm_2"=>"7 级与专三只对锁定的至多四人生效，持续 15 秒，后来进入的另核。",
                "skchr_horn_1"=>"要靠远程攻击打出照明区，7 级 7 秒、专三 8 秒。先找能打到的目标。",
                "skchr_iana_2"=>"开技让周围敌人显形，7 级与专三都持续 10 秒，别站得太远。",
                _=>""
            };
            if(cue!="")yield return new(i+1,info.phase,cue);
        }
    }

    static bool WantsReveal(Field f)=>f.Target!=null&&
        (f.Prep?.Match.Posts.Contains(Role.Reveal)==true||f.Fit.Needs.Any(n=>n.Role==Role.Reveal));
    internal static string RevealCue(Run r,Field f,string name,int rank,int? slot,bool owned)
    {
        if(!WantsReveal(f)||f.Prep is {Certain:false} or {Comparing:false}||rank<0||r.Done||VerifyFirst(r)||ChainLocked(r)||OneBattle(r,name))return "";
        var entry=Spotters(name).Where(t=>t.Rank<=rank)
            .OrderByDescending(t=>t.Slot>0&&t.Slot==slot)
            .ThenByDescending(t=>t.Slot>0).FirstOrDefault();
        if(entry==null)return "";
        if(entry.Slot>0&&LockRisk(r,name,!owned))
            return name+"  /  先核「指中狼」归属，锁住技能时不能按本技能破隐。";
        string use=entry.Slot==0?"天赋":entry.Slot==slot?entry.Slot+"技":
            owned&&Pinned(r,f.Target,name)>0?"已锁别技，改用"+entry.Slot+"技才可核":"另选"+entry.Slot+"技";
        return name+"  /  "+use+"   "+entry.How;
    }

    internal static string ReadyReveal(Run r,Field f)
    {
        if(!WantsReveal(f)||f.Prep is {CanGuide:false}||f.Plan.Limited||f.Unverified!=0||f.Unknown.Length>0)return "";
        if(f.Plan.Skills.Any(x=>x.Value.Coverage(Role.Reveal)==2&&f.Prep?.Excluded.Contains(x.Key)!=true))return "";
        var options=f.Active.Where(n=>!OneBattle(r,n)&&BattleAllowed(r,n)&&!BG.Away(r,n))
            .Select(n=>(n,slot:f.Plan.Skills.GetValueOrDefault(BG.Identity(n))?.Slot))
            .Where(x=>x.slot>0&&x.n!="铅踝")
            .OrderByDescending(x=>Spotters(x.n).Any(o=>o.Slot==x.slot&&o.Rank<=BG.Rank(r,x.n)))
            .ThenBy(x=>x.n,StringComparer.Ordinal);
        foreach(var x in options){
            var text=RevealCue(r,f,x.n,BG.Rank(r,x.n),x.slot,true);
            if(text!=""&&!LockRisk(r,x.n,false))return "已有条件解   "+text+" 不按常驻计。";
        }
        return "";
    }

    // Offer-stage what-if only. Neither this price nor the hypothetical
    // upgraded skill is written to the current grade, ticket or squad.
    internal sealed record StepUp(string Name,int First,int? Later,int Left,int Reserved,int Slot,Role Post,string Text);
    internal static StepUp? NextElite(Run r,Field f,Quote q,HopeBudget.Aim aim)
    {
        if(f.Prep is not {CanGuide:true,Certain:true} p||p.Gap==Role.None||r.Done||ChainLocked(r)||
           !aim.Valid||aim.Here!=null||aim.Final||VerifyFirst(r)||q.Grade!=1||q.Own||q.Returning||
           !q.PlainRecruit||!q.Quoted||q.Price is not int price||!q.Fits||!q.Result.Bid.Eligible||
           !q.Result.Bid.CanField||q.Result.Status is not (Actionability.Take or Actionability.Save)||
           q.Result.Limited||q.Result.Loses.Length!=0||q.Impact?.Effect?.LostSurvival==true||
           q.Result.Left is not int left||Hope(r) is not int hope||hope-price!=left||Life(r) is not >3||
           BG.Top(BG.Actors[q.Name])!=2||BG.Members(r).Contains(q.Name)||p.Excluded.Contains(BG.Identity(q.Name))||
           f.Target?.id!=p.Stage||r.StageId==p.Stage&&r.Stage!=null||
           Catalog.Sui&&(r.Floor>8||f.Target.name is "谋岁者" or "末狩")||
           Catalog.Sami&&r.Floor==8||Catalog.Sarkaz&&(r.Floor>=9||StoryCoach.DuelSlots(f.Target)>0))return null;
        int protect=aim.Floor(Math.Clamp(Read(r).ReserveHope,0,999));
        if(left<protect||q.Result.Bid.Member.Options.Any(o=>o.Coverage(p.Gap)==2)||
           LockRisk(r,q.Name,true)||BG.Away(r,q.Name)||!BattleAllowed(r,q.Name))return null;
        var future=Member(q.Name,2);
        var tested=new List<(Ability move,Plan next)>();
        foreach(var move in future.Options.Where(o=>o.Slot>0&&o.Coverage(p.Gap)==2)){
            var score=f.Fit.Evaluate(q.Result.Bid with{Member=future with{Options=new[]{move}}},out var next);
            if(next is not {Limited:false}||score.Limited||score.Loses.Length>0||score.Slot!=move.Slot||
               !CounterLine.Protects(f.Plan,next))continue;
            var line=CounterLine.Assign(p.Match.Posts,next.Skills,p.Excluded);
            if(!line.Keeps(p.Line)||line.Filled<=p.Line.Filled||
                !line.Posts.Where((post,i)=>line.Hands[i]==future.Id&&p.Line.Hands[i]=="").Contains(p.Gap))continue;
            tested.Add((move,next));
        }
        if(tested.Count==0)return null;
        var best=tested.OrderByDescending(t=>t.next.Score).ThenBy(t=>t.move.Slot).First().move;
        int? fee=BasePrice(r,BG.Actors[q.Name],true,Voucher.Normal);
        string ability=p.Gap==Role.Reveal?"反隐天赋":Title(p.Gap)+"（"+best.Slot+"技）";
        string budget=fee is not int nextPrice?"进阶实价待核":
            "再留约 "+nextPrice+"，两次共约 "+(price+nextPrice)+" 希望"+
            (left-protect<nextPrice?(protect==0?"，还差 ":"，保留 "+protect+" 后还差 ")+(nextPrice+protect-left):"");
        string text=q.Name+(p.Gap==Role.Reveal?"精二才有反隐天赋":"到精二可补"+ability)+
            "。若首招花 "+price+" 余 "+left+"，"+budget+"。"+
            "还要等"+BG.Actors[q.Name].job+"券或进阶机会，不保证再遇，以实价为准。";
        return new(q.Name,price,fee,left,protect,best.Slot,p.Gap,text);
    }
    internal static string UpgradeCue(Run r,Field f,Slate slate,HopeBudget.Aim ask)
    {
        if(slate.Hire!=null||slate.Skipped.Length>0||f.Prep is not {CanGuide:true} p||
           p.Gap==Role.None||slate.Options.Any(q=>q.Mechanism!=""||q.Counter is {Clean:true} && q.Counter.NewPost==p.Gap)||
           SwapFirst(r,f,p)!=""||slate.Options.Any(q=>!q.Quoted&&q.Result.Bid.Eligible&&q.Fits))return "";
        var rows=slate.Options.Select(q=>NextElite(r,f,q,ask)).OfType<StepUp>().ToArray();
        if(rows.Length==0)return "";
        var choice=rows.OrderBy(x=>x.Later.HasValue?x.First+x.Later.Value:int.MaxValue)
            .ThenBy(x=>x.First).First();
        return "两步试算    "+choice.Text+(choice.Post==Role.Reveal?" 赶不上进阶时，用短时反隐配合承伤。":"");
    }
}
