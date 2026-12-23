using C=Tide.Community;
namespace Tide;

internal static class CommunityChecks {
    internal static void Check(Action<bool,string> ok){
        var q=C.Films;
        ok(q.Length==117&&q.Select(s=>s.source).Distinct().Count()==32&&q.Sum(f=>f.team.Count(u=>!u.extra))==459&&
            q.Count(f=>f.conditions!="")==59&&q.All(f=>f.stage!="ro3_b_6"),"影语集 · 32 个来源页，117 条阵表，459 个位置，附注保留");
        var f=q.Single(e=>e.no==2);
        ok(q.Count(e=>e.Includes(0))==117&&q.Count(e=>e.Includes(2))==58&&q.Count(e=>e.Includes(3))==19&&
            q.All(e=>e.Includes(1)!=e.Includes(3))&&q.Single(e=>e.no==75).Caution=="拼接片段"&&
            q.Single(e=>e.no==110).Caution=="依赖版本"&&q.Single(e=>e.no==8).Caution=="概率假设"&&
            q.Single(e=>e.no==114).Caution=="操作假设"&&q.Single(e=>e.no==4).Includes(1),
            "影语集 · 区分拼接、操作或概率假设与特定版本，保留有藏品要求的打法");
        var yato=q.Single(e=>e.no==34).team.Single(u=>u.name=="麒麟R夜刀");
        var bench=q.Single(e=>e.no==94);
        ok(q.Count(e=>e.review!=null)==116&&q.Sum(e=>e.review?.steps.Length??0)==915&&
            q.Sum(e=>e.team.Count(x=>x.uncertain))==8&&bench.team.Length==4&&
            C.Compare(bench,new Run(),bench.team.Where(u=>!u.extra).Select(u=>u.name).ToHashSet()).Missing==0&&
            q.Single(e=>e.no==96).Caution=="前后两段"&&q.Single(e=>e.no==101).Caution=="补位不全",
            "影语集 · 116 条时码复盘，另外八张落地未核的牌不影响同名匹配");
        ok(yato.skill==3&&yato.seenAt==86.6&&yato.Number==2&&yato.Move!.name=="乱舞"&&yato.Move.phase==1,
            "影语集 · 保留夜刀站标三技能，按原片二技能核对精英阶段");
        var r=new Run{BossGoal="ro3_b_6_b",StageId="ro3_n_5_8"};
        var invisible=q.Single(e=>e.no==90);
        ok(invisible.review==null&&invisible.unavailable?.Contains("稿件不可见")==true&&
            !(invisible with{review=f.review}).Valid()&&C.Match(new[]{invisible},r,false).Length==0&&
            C.Match(q.Where(x=>x.name==invisible.name),r,false).All(m=>m.Data.stage!="ro3_n_5_6"||m.Data.bv!=invisible.bv),
            "影语集 · 原作失效提示不能算战斗，不参与阵容匹配");
        var proxy=q.Single(e=>e.no==78);
        var standIn=proxy.team.Single(u=>u.extra);
        ok(standIn.name=="U-Official"&&standIn.seenAt==120.5&&standIn.Number==0&&standIn.Move==null&&
            !((standIn with{name="玛恩纳"}).Valid)&&!(proxy with{review=null}).Valid()&&
            C.Compare(proxy,r,proxy.team.Where(u=>!u.extra).Select(u=>u.name).ToHashSet()).Missing==1,
            "影语集 · 标记模拟控制的无技能补位，不能把阵表齐全判成原片齐全");
        var extra=q.Single(e=>e.no==49);
        var helper=extra.team.Single(u=>u.extra);
        ok(helper.name=="麒麟R夜刀"&&helper.seenAt==57.2&&helper.Number==3&&
            helper.Move?.name=="空中回旋乱舞"&&extra.team.Length==4&&!(extra with{review=null}).Valid()&&
            !(extra with{team=extra.team.Select(u=>u.extra?u with{seenAt=57}:u).ToArray()}).Valid()&&
            C.Compare(extra,r,extra.team.Where(u=>!u.extra).Select(u=>u.name).ToHashSet()).Missing==1,
            "影语集 · 原片补位需有姓名和技能时码，站内三人齐也要提示核对第四人");
        ok(C.Auto(r).SequenceEqual(new[]{"ro3_b_6_b"})&&q.Count(x=>C.Auto(r).Contains(x.stage))==6,"影语集 · 手动目标优先");
        r.BossGoal="";
        ok(q.Count(x=>C.Auto(r).Contains(x.stage))==1,"影语集 · 同名紧急不会混入普通");
        r.StageId="ro3_e_5_8";
        ok(q.Count(x=>C.Auto(r).Contains(x.stage))==6,"影语集 · 同名普通不会混入紧急");
        r.Team.Add("新约能天使");r.Roster.Add("伊内丝");
        var before=C.Match(new[]{f},r,false).Single();
        ok(before.Same==2&&before.Ready==0&&before.Items.Count(s=>s.State==C.Status.Unknown)==2,"影语集 · 未核实练度不算技能已解锁");
        r.Elite["新约能天使"]=1;r.Elite["伊内丝"]=2;
        var after=C.Match(new[]{f},r,false).Single();
        ok(after.Ready==1&&after.Same==2&&after.Items.Single(s=>s.Hero.name=="新约能天使").State==C.Status.Locked&&
            C.Match(new[]{f},r,true).Single().Ready==0,"影语集 · 区分已招、出战、技能受限");
        ok(f.review!=null&&f.Url(31.9)=="https://www.bilibili.com/video/BV1FRbQzzEzU/?t=31"&&
            !(f with{bv="bad/id"}).Valid()&&!(f with{source="ro3_/"}).Valid()&&
            !(f with{team=new[]{f.team[0] with{skill=25}}}).Valid()&&
            !(f with{review=f.review with{steps=f.review.steps.Reverse().ToArray()}}).Valid(),
            "影语集 · 时码按原址跳转，拒绝越界技能、错序和非站内链接");
    }
}
