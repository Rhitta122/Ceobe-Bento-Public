using BG=Tide.BossGuide;
namespace Tide;

internal static class ReplayHintsTests {
    internal static void Check(Action<bool,string> ok){
        const string actor="新约能天使",partner="逻各斯";
        var src=new ReplayHints.Source(40,"BV0123456789",1,999,new string('A',64),15,3600,true,true);
        var split=new ReplayHints.Cue(40,src.bv,1,src.cid,src.sha,15,"哨兵",actor,partner,0,"split",90.5,"astra");
        var r=new Run{Difficulty=15,BossGoal="ro3_b_6_b",Team=new(){partner},Elite=new(){{partner,1}},
            CoachTicket="特种",HudStats=new(){{"希望","7"}}};
        BG.Plan Plan()=>BG.Build(r,BG.Resolve(r)!);
        byte[] Pack<T>(params T[] data)=>JsonSerializer.SerializeToUtf8Bytes(data);
        ReplayHints Example(ReplayHints.Cue c)=>ReplayHints.Parse(Pack(src),Pack(c));
        var replay=Example(split);
        BG.Pick Pick()=>BG.RankTicket(r,Plan(),"特种",0,BG.ReadOffers(actor+"=6",out _)).Single();
        var plan=Plan();var pick=Pick();
        string draft=replay.Draft(plan,r,pick);
        ok(draft.Contains(actor)&&draft.Contains(partner)&&draft.Contains("#40 P1 00:01:30")&&
            !replay.Fight(plan,r).Any()&&Pick().Score==pick.Score,"实录只补充对应券面，未招不算已上阵，录数不改分");
        ok(Example(split with{skill=3}).Draft(plan,r,pick)==""&&pick.Skill.slot==2,
            "普通首招不套用精二技能实录");
        r.CoachTicket="术师";
        ok(replay.Draft(plan,r,pick)=="","职业券变化即撤回实录");
        r.CoachTicket="特种";r.HudStats["希望"]="5";
        ok(replay.Draft(plan,r,Pick())==""&&replay.Draft(plan,r,pick)=="","希望不足或报价过期不提示");
        r.HudStats.Clear();
        ok(replay.Draft(plan,r,Pick())=="","付费希望未知时不鼓励抓位");
        r.Roster.Add(actor);r.Elite[actor]=1;
        ok(!replay.Fight(Plan(),r).Any(),"有实际编队时替补不上阵");
        r.Team.Add(actor);r.Roster.Clear();plan=Plan();
        bool Shows(ReplayHints source)=>source.Fight(plan,r).Any();
        ok(SamiCombos.Hints(plan,r,replay).Any(x=>x.Contains("补另一侧")&&x.Contains("#40"))&&
            !Shows(Example(split with{skill=3})),"战斗配合采用当前编队及建议技能");
        r.DeploymentLimit=1;
        ok(!Shows(replay),"仅有一个部署位不建议双人分线");
        r.DeploymentLimit=0;r.Elite.Remove(partner);
        ok(!Shows(replay),"搭档精英阶段未核，暂不安排配合");
        r.Elite[partner]=1;r.Team.Remove(partner);
        ok(!Shows(replay),"搭档不在编队即撤回过期建议");
        r.Team.Add(partner);r.Difficulty=14;
        ok(!Shows(replay),"N15 观察不擅自推广到其他难度");
        r.Difficulty=15;r.BossGoal="3";
        ok(!Shows(replay)&&!replay.Fight(Plan(),r).Any(),"目标不明确不引用上次战斗");
        r.BossGoal="ro3_b_6";
        ok(!Example(split with{stage="园丁"}).Fight(Plan(),r).Any(),"不引入园丁实录");
        r.BossGoal="ro3_b_6_b";
        var preview=split with{actor=partner,partner="",tag="preview",origin="checked"};
        ok(Example(preview).Fight(plan,r).Single().Contains("扣费")&&
            Example(preview with{tag="rotate"}).Fight(plan,r).Single().Contains("再部署")&&
            Example(preview with{tag="slot"}).Fight(plan,r).Single().Contains("占位"),
            "模板只说明选位、费用、转场和实际占位");
        ok(new[]{src with{removed=false},src with{eof=false},src with{seconds=90.5},src with{difficulty=14},
            src with{number=41},src with{bv="BV1123456789"},src with{part=2},src with{cid=998},
            src with{sha=new string('B',64)}}.All(s=>!Shows(ReplayHints.Parse(Pack(s),Pack(split)))),
            "片源身份、片尾、清理和时码都须核对");
        ok(!Shows(ReplayHints.Parse(Pack(src,src),Pack(split)))&&!Shows(ReplayHints.Parse(Pack(src),Pack(split,split)))&&
            !Shows(ReplayHints.Parse(Pack(src),Encoding.UTF8.GetBytes("[{")))&&
            !Shows(ReplayHints.Parse(Pack(src),Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new[]{split}).Replace(
                "\"skill\":0,",""))))&&!Shows(Example(split with{origin="scan"}))&&!Shows(Example(split with{tag="其他"}))&&
            !Shows(Example(split with{partner=""})),"重复、截断、缺项及未经复核记录不生效");
        r.BossGoal="ro3_b_5";r.Team=new(){"可露希尔"};r.Elite=new(){{"可露希尔",1}};
        var cost=Example(preview with{actor="可露希尔",stage="萨米之熵",tag="overdraft"});
        ok(cost.Fight(Plan(),r).Single().Contains("先攒足"),"负费用录像只提示正常局先攒费");
        r.Done=true;
        ok(!cost.Fight(Plan(),r).Any(),"已结算局不再提示");
        var video=src with{number=48,bv="BV1Q39CBGEBs",seconds=5000};
        var drop=split with{number=48,bv=video.bv,actor="德克萨斯",partner="",tag="slot",at=4765.5};
        var fact=new ReplayHints.Fact(48,drop.cid,drop.sha,drop.stage,drop.actor,drop.tag,drop.at,12,5,7,6,true);
        r=new Run{Difficulty=15,BossGoal="ro3_b_6_b",CoachTicket="先锋",HudStats=new(){{"希望","6"}}};
        var example=ReplayHints.Parse(Pack(video),Pack(drop),Pack(fact));
        var texas=BG.RankTicket(r,Plan(),"先锋",0,BG.ReadOffers("德克萨斯=4",out _)).Single();
        bool Specific(string v)=>v.Contains("右下")&&v.Contains("12→5")&&v.Contains("7→6")&&v.Contains("本局费用");
        ok(Specific(example.Draft(Plan(),r,texas)),"先锋券显示开局实录，录像费用不替代本局希望报价");
        r.Team.Add("缄默德克萨斯");r.Elite["缄默德克萨斯"]=2;
        ok(!example.Fight(Plan(),r).Any(),"德克萨斯与缄默德克萨斯分开");
        r.Team.Add("德克萨斯");r.Elite["德克萨斯"]=1;
        ok(Specific(example.Fight(Plan(),r).Single()),"实际编队匹配已核时码、费用及占位");
        bool Generic(byte[]? table)=>ReplayHints.Parse(Pack(video),Pack(drop),table)
            .Fight(Plan(),r).Single().Contains("核对实际剩余部署位");
        ok(Generic(null)&&Generic(Encoding.UTF8.GetBytes("[{"))&&Generic(Pack(fact,fact))&&
            new[]{fact with{number=47},fact with{cid=997},fact with{sha=new string('C',64)},
                fact with{stage="萨米之熵"},fact with{actor="缄默德克萨斯"},fact with{tag="rotate"},
                fact with{at=4765},fact with{cost1=11},fact with{cost2=-99},fact with{free2=7}}
                .All(f=>Generic(Pack(f))),"观测表缺失、损坏、重复、错配或数字矛盾只保留通用提示");
        ok((fact with{tag="preview",free2=7,cost2=12}).Consistent()&&
            (fact with{tag="rotate",free2=8,cost2=17}).Consistent()&&
            (fact with{tag="overdraft",cost2=-8}).Consistent()&&
            !(fact with{tag="rotate"}).Consistent()&&!(fact with{cost2=13}).Consistent(),
            "部署、撤回、取消与透支使用各自动作的费用及部署位条件");
        var swap=drop with{actor="怒潮凛冬",tag="rotate",stage="萨米之熵",at=4201.017};
        var swapFact=fact with{actor=swap.actor,tag=swap.tag,stage=swap.stage,at=swap.at,cost1=21,cost2=28,free1=1,free2=2,opening=false};
        r=new Run{Difficulty=15,BossGoal="ro3_b_5",Team=new(){swap.actor},Elite=new(){{swap.actor,1}}};
        string Show(ReplayHints.Cue cue,byte[]? proof)=>string.Join("/",ReplayHints.Parse(Pack(video),Pack(cue),proof).Fight(Plan(),r));
        var verified=Pack(swapFact);
        ok(Show(swap,verified).Contains("21→28")&&Show(swap,verified).Contains("1→2"),
            "没有专项技能表时可据实提示上阵干员的换防");
        ok(Show(swap,null)==""&&Show(swap,Pack(swapFact with{cost2=20}))==""&&
           Show(swap with{skill=2},verified)==""&&Show(swap with{actor="凛冬"},verified)=="",
            "换防旁证必须同名、同动作、有数值，不推断技能");
        r.Elite.Clear();
        ok(Show(swap,verified)=="","等级不明时不追加无专项技能表的提示");
        r.Elite[swap.actor]=1;r.Team.Clear();r.Roster.Add(swap.actor);
        ok(Show(swap,verified)=="","无专项技能表时只提示实际编队，不向候补外推");
    }
}
