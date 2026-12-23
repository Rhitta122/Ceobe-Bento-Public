using BG=Tide.BossGuide;
using GS=Tide.GardenStudy;
namespace Tide;

// Class traits are handled separately from recruitment associations.
// This comparison only concerns the time before a first skill, excluding
// team buffs, collectibles and waiting for unobserved summons.
internal static class FirstContact
{
    internal static string Before(string name,string branch)=>branch switch{
        "librator" when name=="司霆惊蛰"=>"未开技不挡地面。起飞和概率落雷另核。",
        "librator"=>"开技前不普攻，地面阻挡为 0。先留人接敌。",
        "phalanx" when name=="圣聆初雪"=>"开技前不普攻，地面积雪另算。先核前排能撑多久。",
        "geek" when name=="新约能天使"=>"可对空，会持续流失生命。友方消耗弹药能为她回血，留意空弹期和外来伤害。",
        "geek" when name is "阿" or "空构"=>"常态能对空，会持续流失生命。另核输出和治疗。",
        "phalanx" when name=="林"=>"初始状态不普攻。一技能切换后再核输出。",
        "phalanx"=>"开技前不普攻。按接敌时机决定是否留技。",
        _=>""
    };
    static bool Verified(string n,out IceReach.Actor a){
        a=IceReach.Info?.actors.GetValueOrDefault(n)!;
        return a!=null&&BG.Actors.TryGetValue(n,out var actor)&&actor.name==a.name&&actor.branch==a.branch;
    }
    internal static string Opening(string n,int rank){
        if(!Verified(n,out var a))return "";
        if(n=="莫菲丝")return "可普攻对空。要靠卡尔顿接敌，先让敌人在攻击范围内倒下，别把未生成的召唤物算进开局阻挡。";
        var caution=Before(n,a.branch);
        if(a.branch=="geek"||caution==""||rank<0||rank>2||GardenCharge.Index(n) is not {} row)return caution;
        var one=row.skills.FirstOrDefault(q=>q.slot==1);
        int level=rank==0?4:7;
        if(one==null||one.rank>rank||GardenCharge.Gap(one,level) is not int gap)return caution;
        return caution+$"按一技能 {level} 级，"+(gap>0?$"初始还差 {gap} 技力。":"初始够用一次，仍需手动开。");
    }
    internal static string Lineup(IEnumerable<string> eligible){
        var selected=eligible.Distinct().Where(n=>Verified(n,out _)).Select(n=>BG.Actors[n]);
        var geek=selected.Where(a=>a.branch=="geek"&&Before(a.name,a.branch)!="").Select(a=>a.name).ToArray();
        var close=selected.Where(a=>a.branch=="librator").Select(a=>a.name).ToArray();
        var platform=selected.Where(a=>a.branch=="phalanx").Select(a=>a.name).ToArray();
        return string.Join(" ",new[]{
            close.Length>0?string.Join("、",close)+"开技前不挡地面。":"",
            platform.Length>0?string.Join("、",platform)+"初始不普攻，另核天赋和首轮启动。":"",
            geek.Length>0?string.Join("、",geek)+"可对空。注意持续失血，先核治疗覆盖。":""
        }.Where(s=>s!=""));
    }
    internal sealed record Pairing(string Initial,string Other,string Line);
    internal static Pairing? Compare(GS.Offer[] offers){
        // Use only one comparable job. Never displace an upgrade, burn a
        // stored ticket or compare across a choice of professions.
        var pool=offers.Where(q=>q.Ready&&q.Counts&&!q.Member&&q.Ticket.Price>=0&&Verified(q.Name,out _)).ToArray();
        if(pool.Length<2||pool.Select(p=>BG.Actors[p.Name].job).Distinct().Count()!=1)return null;
        string job=BG.Actors[pool[0].Name].job;
        if(job is not ("近卫" or "术师"))return null;
        bool delayed(GS.Offer p)=>BG.Actors[p.Name].branch is "librator" or "phalanx";
        bool other(GS.Offer p){
            if(delayed(p)||!Verified(p.Name,out var a))return false;
            return job=="近卫"?a.BasicBlock(GS.After(p))>0:
                a.tile=="RANGED"&&a.branch is "corecaster" or "chain" or "splashcaster" or "blastcaster" or "funnel" or "soulcaster";
        }
        var late=pool.FirstOrDefault(delayed);
        var now=pool.FirstOrDefault(other);
        if(late==null||now==null||!Verified(now.Name,out var unit))return null;
        string tag=job=="近卫"?$"若落地就要挡人，先看{now.Name}（基础挡 {unit.BasicBlock(GS.After(now))}）。{late.Name}开技前不挡地面。":
            $"若首波就要普攻，先看{now.Name}。{late.Name}要另核开技或天赋。";
        return new(now.Name,late.Name,tag+"仍需核对费用和站位。");
    }
}
