using Bento.Strategy;
using BG=Tide.BossGuide;
using static Tide.LunchCoach;
namespace Tide;

internal static partial class LunchChecks
{
    static void PressureChecks(Action<bool,string> check)
    {
        var r=Start();
        foreach(var st in Catalog.Stages){
            var sheet=Dangers.Value[st.id];
            var state=Diagnose(r,st);
            // A single chosen rival is mutually exclusive with all other draws.
            // Keep the all-stage checks, then verify each optional rival separately.
            bool one=Black&&st.id=="ro6_duel_1";
            bool HasCode(string t)=>sheet.enemies.Any(e=>e.marks.Contains(t)&&(!one||e.min>0));
            if(one){
                var cards=Enumerable.Range(1,3).SelectMany(i=>Opponents(state,i)).ToArray();
                check(Solo(state)&&sheet.enemies.Length==38&&cards.Length==38&&
                    cards.Select(e=>e.id).Distinct().Count()==38&&sheet.enemies.All(e=>cards.Contains(e))&&
                    cards.All(e=>e.min==0&&e.max==1)&&cards.Count(e=>e.marks.Contains("hold3"))==2&&
                    cards.All(e=>SoloCheck(r,state,e).Contains("三挡")==e.marks.Contains("hold3"))&&
                    !state.Fit.Needs.Any(n=>n.Role==Role.HoldThree||n.Alternative==Role.HoldThree)&&
                    PressureHint(state)=="","搏杀只对实际三挡对手提示，另三十六名不借挡数要求");
            }
            bool HasRole(Role role)=>state.Fit.Needs.Any(n=>n.Role==role);
            check(HasRole(Role.HoldThree)==HasCode("hold3")&&
                state.Fit.Needs.Any(n=>n.Role==Role.HoldFour||n.Alternative==Role.HoldFour)==HasCode("hold4")&&
                HasRole(Role.Flurry)==HasCode("hitcount")&&
                (PressureHint(state)!="")==(HasCode("hold3")||HasCode("hold4")),st.id+" 单人阻挡和多段触发");
        }
        Stage S(string id)=>Catalog.Stages.Single(x=>x.id==id);
        Field Look(string name)=>Diagnose(r,S(name));
        int Rank(string name,int phase,int slot,Role role)=>Member(name,phase).Options.Single(x=>x.Slot==slot).Coverage(role);
        if(Catalog.Sui){
            check(Catalog.Stages.Where(s=>s.kind.StartsWith("首领")).All(s=>Diagnose(r,s).Tactics.Length>=2),
               "界园首领及止变均有阶段提示");
            var d=Catalog.Stages.Where(x=>x.id.Contains("_b_dlc1")&&x.kind.StartsWith("祸乱")).ToArray();
            check(d.Length==7&&d.Where(x=>Leader(x,Dangers.Value[x.id])).Select(x=>x.id).ToHashSet().SetEquals(
                new[]{"ro5_sv_7_b_dlc1","ro5_sv_10_b_dlc1"}),"祸乱乙只在关内有领袖时提高首领需求");
        }
        if(Catalog.Sarkaz){
            check(Leader(S("ro4_b_5_d"),Dangers.Value["ro4_b_5_d"]),"莲座变体保留首领");
            check(Catalog.Stages.Where(s=>s.kind.StartsWith("首领")||s.kind=="莲座").All(s=>Diagnose(r,s).Tactics.Length>0),
                "萨卡兹首领和莲座均有打法");
            r.Roster=new(){"芬","蛇屠箱","安赛尔","克洛丝"};r.Sarkaz!.Away.Add("克洛丝");
            foreach(string n in r.Roster)BG.SetRank(r,n,1);
            var stage=S("ro4_b_7");Edit(r).Target=stage.id;
            var state=JsonSerializer.Serialize(r);
            var test=new TrialCrew("test",r.Roster,true);
            check(Diagnose(r,stage,false,test).Active.Length==0,"没确认送达就不报阵容");
            test.Selected.UnionWith(new[]{"芬","蛇屠箱","克洛丝","逻各斯"});
            test.Slots["蛇屠箱"]=2;
            var only=Diagnose(r,stage,false,test);
            check(only.Active.ToHashSet().SetEquals(new[]{"芬","蛇屠箱"})&&only.Plan.Skills["蛇屠箱"].Slot==2&&
               only.Tactics.Any(x=>x.Contains("无忧觉"))&&Pinned(r,stage,"蛇屠箱")==0&&JsonSerializer.Serialize(r)==state,
               "已送达仍排除暂离和未招募，手选技能不写入");
        }
        if(Catalog.Sami){
            check(Catalog.Stages.Where(s=>s.kind.StartsWith("首领")&&s.id!="ro3_b_6").All(s=>Diagnose(r,s).Tactics.Length>=2),
                "萨米复用关内配置，园丁不新增专案");
            check(Look("ro3_b_5_b").Tactics.Any(x=>x.Contains("先兆者"))&&Look("ro3_b_5").Tactics.All(x=>!x.Contains("先兆者")),
                "木裂变体不串关");
            check(Look("ro3_b_4_b").Tactics.Any(x=>x.Contains("七成"))&&Look("ro3_b_4").Tactics.Any(x=>x.Contains("六成")),
                "独立敌人优先关内数值");
        }
        if(!Black)return;
        check(Rank("斑点",0,1,Role.HoldThree)==0&&Rank("斑点",1,1,Role.HoldThree)==2,"斑点精一才常驻三挡");
        check(Rank("煌",1,2,Role.HoldThree)==0&&Rank("煌",2,2,Role.HoldThree)==2,"近卫阻挡随实际精英重算");
        check(Rank("蛇屠箱",1,1,Role.HoldFour)==0&&Rank("蛇屠箱",1,2,Role.HoldFour)==1&&
           Rank("蛇屠箱",1,2,Role.HoldThree)==2,"蛇屠箱只在二技能期间摸到四挡");
        check(Rank("火神",1,2,Role.HoldThree)==0&&Rank("灰毫",1,2,Role.HoldThree)==0,
           "挡数下降和不挡技能不能报常驻三挡");
        check(Rank("年",2,3,Role.HoldFour)==0&&Rank("年",2,2,Role.HoldFour)==1,"给队友加挡不等同于自己挡四");
        check(Rank("玛恩纳",2,3,Role.HoldThree)==1&&Rank("玛恩纳",-1,0,Role.HoldThree)==0,"解放者要核对技能");
        check(Rank("若叶睦",2,1,Role.HoldFour)==1&&Rank("百炼嘉维尔",2,3,Role.HoldFour)==1,"核对技能达标而非常驻挡四");
        check(Rank("克洛丝",1,1,Role.Flurry)==1&&Rank("刻俄柏",2,2,Role.Flurry)==1&&Rank("刻俄柏",2,3,Role.Flurry)==0,
           "连射和缩短攻击间隔只作条件支持");
        check(Look("ro6_b_3").Tactics.Any(x=>x.Contains("减弱"))&&Look("ro6_b_3_b").Tactics.Any(x=>x.Contains("越走越痛")),
            "埃尔伯特两关接火方向相反");
        check(Look("ro6_b_2").Tactics.Any(x=>x.Contains("自然物"))&&Look("ro6_b_2_b").Tactics.All(x=>!x.Contains("自然物")),
            "赤金条不套到变体");
        check(Look("ro6_b_1_b").Tactics.Any(x=>x.Contains("闪现回转"))&&Look("ro6_b_1").Tactics.All(x=>!x.Contains("回转更快")),"汉科缩短冷却只报变体");
        check(Catalog.Stages.Where(x=>x.kind=="首领").All(x=>Diagnose(r,x).Tactics.Length>=2),"黑流十二首领有分段建议");
        check(PressureHint(Look("ro6_n_5_8")).Contains("分支")&&!PressureHint(Look("ro6_n_4_6")).Contains("分支"),
            "不把可选撼地遗众说成必出");
        r.Roster=new(){"蛇屠箱","芬","安赛尔"};
        foreach(string n in r.Roster)BG.SetRank(r,n,1);
        Edit(r).Target="ro6_n_4_6";
        var field=Look("ro6_n_4_6");
        check(field.Plan.Partial.Contains(Role.Flurry)&&PressureHint(field).Contains("蛇屠箱 2技"),"队伍实选技能提示挡四窗口");
        check(FixSkill(r,field.Target,"蛇屠箱",1)&&PressureHint(Look("ro6_n_4_6")).Contains("连续造成伤害"),"锁定一技后换用远程方案");
        r.Roster.Add("克洛丝");BG.SetRank(r,"克洛丝",1);
        field=Look("ro6_n_4_6");
        check(PressureHint(field).Contains("克洛丝 1技")&&!field.Plan.Missing.Contains(Role.HoldFour)&&
           !field.Plan.Missing.Contains(Role.Flurry),"连射能解撼地，不强求挡四");
        var alt=Look("ro6_e_4_6");
        check(alt.Plan.Partial.Contains(Role.HoldFour)&&alt.Plan.Partial.Contains(Role.Flurry)&&
            alt.Plan.Skills["蛇屠箱"].Slot==2&&Pinned(r,alt.Target,"蛇屠箱")==0,
            "紧急还有独立挡四敌人，普通一技锁定不限制紧急二技");
        Edit(r).Target="ro6_e_4_6";check(FixSkill(r,alt.Target,"蛇屠箱",1),"按紧急关单独指定一技");
        var fixedAlt=Look("ro6_e_4_6");
        check(fixedAlt.Plan.Missing.Contains(Role.HoldFour)&&fixedAlt.Plan.Partial.Contains(Role.Flurry),
            "紧急锁一技后，连射只覆盖撼地遗众");
        check(PressureHint(Look("ro6_n_3_1")).Contains("基础阻挡足够"),"换回三挡关卡");
    }
}
