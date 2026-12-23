// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
using Budget=Bento.Strategy.HopeBudget;
namespace Tide;

public sealed partial class Shell
{
    static void CheckCurrentPool(Action<bool,string> ok)
    {
        var call=Meal.Conditions.Value["skchr_phatm2_2"];
        ok(call.adjust=="."&&call.note==Meal.Recovery("酒神",2)&&call.note.Contains("首个目标先到")&&
           call.note.Contains("时间到")&&call.note.Contains("离场后"),"诱导到达和到期两种收猫条件在各入口一致，保留原职责");
        ok(Meal.Recovery("酒神",1)!=call.note&&Meal.Recovery("酒神",3)!=call.note,"不串用酒神其他技能");
        var entries=Meal.CounterPool.Value;
        var actual=entries.Select(a=>(a.Actor.name,a.Skill.Slot,a.Key)).Distinct().ToHashSet();
        var catalogue=Meal.People.Value.Values.SelectMany(a=>a.skills.Select((s,i)=>(a.name,i+1,s.key))).ToHashSet();
        ok(actual.Count>=983&&actual.SetEquals(catalogue),"候选库与本版技能 ID、形态和槽位一致");
        ok(entries.All(a=>Meal.People.Value[a.Actor.name].skills[a.Skill.Slot-1].phase<=a.Grade&&
             BG.Top(a.Actor)>=a.Grade),"不预支精英阶段");
        var (id,name,slot)=Meal.Black?("ro6_b_6","纯烬艾雅法拉",3):
            Catalog.Sui?("ro5_b_4_b","真言",3):Catalog.Sarkaz?("ro4_b_7","可露希尔",2):("ro3_b_6_b","新约能天使",1);
        var r=SampleCounters(id,"安赛尔","米格鲁","芬","克洛丝");
        var view=Meal.Diagnose(r,r.Stage);
        var p=view.Prep!;
        string Test(int rank)=>Meal.TechCard(r,view,p,name,rank,slot);
        ok(Test(2).Contains(name)&&(slot!=3||Test(1)=="")&&Test(-1)=="","技能对照按实际阶段 "+name);
        ok(Meal.TechCard(r,view,p with{Certain=false},name,2,slot)=="","待核分支不移植专用打法");
        ok(Meal.TechCard(r,view,p with{Comparing=false},name,2,slot)=="","普通图优先");
        if(Catalog.Sui){
            r.StageId="ro5_b_10";var battle=Meal.Diagnose(r,r.Stage);
            ok(Meal.TechCard(r,battle,battle.Prep!,"国度",1,2).Contains("防闪避"),"朔壳与国度二技能");
            ok(Meal.TechCard(r,battle,battle.Prep!,"蕾缪安",1,2).Contains("通缉"),"蕾缪安要先通缉");
            ok(Meal.TechCard(r,battle,battle.Prep!,"真言",2,3)=="","反隐不能代替防闪避");
        }
        if(!Catalog.Sami){
            ok(Meal.Lure(r,view,p with{Stage="ro3_b_5"})==null,"其他主题不移植猫的诱导");
            return;
        }
        BossTests.Check(ok);
        const string ticket="酒神=7 铃兰=7 灵知=7 令=7 梓兰=0";
        foreach(string key in new[]{"ro3_b_5","ro3_b_5_b"}){
            var w=SampleCounters(key,"安赛尔","米格鲁","芬","克洛丝");
            Meal.Field Look()=>Meal.Diagnose(w,w.Stage);
            Meal.Slate Compare(string input=ticket)=>Meal.Compare(w,Look(),input);
            bool Lift(string input=ticket)=>Compare(input).Options.Any(q=>q.Mechanism!="");
            var before=JsonSerializer.Serialize(w);
            var q=Compare();var top=q.Options[0];var v=Look();
            ok(top.Name=="酒神"&&top.Spend&&top.Mechanism!=""&&top.Grade==1&&top.Result.Slot==2&&top.Result.Left==1&&
               top.Result.Bid.Fit==60&&top.Proposed!.Skills["酒神"].Slot==2,"同价辅助券按诱导选精一二技 "+key);
            ok(Meal.CompareCounter(w,v,q,new()).Contains("酒神二技能"),"可达地格与蓝门");
            ok(Meal.LookAhead(w,v,q,new()).What==Budget.Intent.Use,"该报对策时不提示没补上新分工");
            var save=new Budget.Aim(Budget.Horizon.Together,3);
            ok(Meal.LookAhead(w,v,q,save).What==Budget.Intent.Hold&&Meal.CompareCounter(w,v,q,save).Contains("挤占"),"保下张券的希望");
            ok(Meal.LookAhead(w,v,Compare("*酒神 铃兰=7"),new()).What==Budget.Intent.Free,"零希望仍占一券");
            ok(Lift("+酒神=7 铃兰=7")&&Compare("+酒神=7").Options[0].Result.Slot==2,"直升保留二技");
            ok(!Lift("酒神 铃兰=7")&&!Lift("酒神=7 铃兰")&&!Lift(ticket+" 不存在的人")&&!Lift("酒神=3 酒神=4"),"未核价或跳过姓名不作对策调序");
            ok(Meal.CatPrice(w,v,q)==null&&Meal.CatPrice(w,v,Compare("铃兰=7 梓兰=0"))==7&&
               Meal.CatPrice(w,v,Compare("铃兰=7 缺名"))==null,"只给未见的酒神试留，不预支折扣");
            ok(JsonSerializer.Serialize(w)==before,"试比较不动本局");
            var old=BG.Build(w,BG.Resolve(w)!);
            var choices=BG.RankTicket(w,old,"辅助",0,BG.ReadOffers("酒神=7 铃兰=7",out _));
            ok(old.Needs.Length<=12&&choices[0].Person.name=="酒神"&&choices[0].Skill.slot==2&&
                choices[0].Gains.Any(a=>a.Contains("诱导"))&&!choices[0].Gains.Any(a=>a.Contains("截冲")),"萨米决战页独立计诱导，不冒充截冲");
            w.CoachTicket="先锋";ok(!Lift(),"错券拒绝");w.CoachTicket="辅助";ok(Lift(),"辅助券纳入");w.CoachTicket="";
            Meal.Edit(w).ReserveHope=2;
            var held=BG.RankTicket(w,old,"辅助",0,BG.ReadOffers("酒神=7",out _)).Single();
            ok(!held.Enough&&held.Pay.Contains("已留")&&!BG.Confirm(w,choices[0]),"决战页手动预留与过期确认");
            ok(IceLessons.Guidance(choices[0],old,true).Contains("30 秒"),"暖机与再部署分开");
            ok(!Lift()&&Compare("酒神=7").Options[0].Result.Status==Actionability.Save,"手动预留不破");
            Meal.Edit(w).ReserveHope=0;
            Meal.Edit(w).Capacity=4;ok(!Lift(),"没空位不能假定能换人");Meal.Edit(w).Capacity=0;
            w.HudStats["希望"]="4/14";ok(!Lift(),"付不起不触发");
            w.HudStats.Remove("希望");ok(!Lift(),"希望未明不触发");w.HudStats["希望"]="8/14";
            w.HudStats["目标生命值"]="2/10";ok(!Lift(),"低血不抢救场位");w.HudStats["目标生命值"]="8/10";
            w.Elite.Remove("芬");ok(!Lift(),"未知练度先核");w.Elite["芬"]=1;
            ok(Meal.AddMember(w,"酒神",1)&&!Lift()&&Look().Plan.Skills["酒神"].Slot==2,"已招不为二技再进阶");
            ok(BossTactics.Sequence(BG.Build(w,BG.Resolve(w)!)).Any(x=>x.Cue=="诱导改道"&&
               x.Text.Contains(key=="ro3_b_5"?"右上":"左上")),"决战页按蓝门分图提示");
            ok(Meal.FixSkill(w,w.Stage,"酒神",1)&&Look().Plan.Skills["酒神"].Slot==1&&
               Meal.Lure(w,Look(),Look().Prep!)!.Advice.Contains("已锁"),"手选一技优先，不假定二技");
            ok(BG.Dispatch(w,"酒神",true)&&!Look().Plan.Skills.ContainsKey("酒神")&&
               Meal.Lure(w,Look(),Look().Prep!)!.Advice.Contains("归队"),"派遣不重复领收益");
            ok(BG.Dispatch(w,"酒神",false)&&!Lift(),"归队不重招");
            var supplied=SampleCounters(key,"安赛尔","米格鲁","芬","克洛丝","圣聆初雪");
            var first=Meal.Diagnose(supplied,supplied.Stage);
            ok(Meal.Lure(supplied,first,first.Prep!)!.Search,"初雪精一没有三技能");
            BG.SetRank(supplied,"圣聆初雪",2);
            first=Meal.Diagnose(supplied,supplied.Stage);
            ok(!Meal.Lure(supplied,first,first.Prep!)!.Search&&Meal.Compare(supplied,first,ticket).Options.All(t=>t.Mechanism==""),"已解锁初雪三技先看已有方案");
            var strong=SampleCounters(key,"安赛尔","米格鲁","芬","伊内丝","维什戴尔","逻各斯");
            foreach(var n in new[]{"伊内丝","维什戴尔","逻各斯"})BG.SetRank(strong,n,2);
            var team=Meal.Diagnose(strong,strong.Stage);
            ok(Meal.Compare(strong,team,ticket).Options[0] is {Name:"酒神",Result.Slot:2,Mechanism.Length:>0},"输出已齐，改道仍有独立价值");
        }
        var next=SampleCounters("","安赛尔","米格鲁","芬","克洛丝");
        next.BossGoal="2";
        var shared=Meal.Diagnose(next,Meal.Target(next));
        ok(shared.Prep is {Certain:false} watch&&watch.Variants.Length==2&&Meal.Lure(next,shared,watch)?.Where=="实际"&&
           Meal.Compare(next,shared,ticket).Options[0].Mechanism!="","未分普通与变体时只按两图共通的诱导，不猜蓝门");
        next.StageId="ro3_b_4";var now=Meal.Diagnose(next,Meal.Target(next));
        ok(Meal.Compare(next,now,ticket).Options.All(o=>o.Mechanism==""),"途中有当前关时不预支木裂对策");
        var thin=SampleCounters("ro3_b_5_b","安赛尔","米格鲁","芬","斑点");
        ok(Meal.Compare(thin,Meal.Diagnose(thin,thin.Stage),ticket).Options.All(o=>o.Mechanism==""),"先找独立对空，猫不代打无人机");
        foreach(string key in new[]{"ro3_b_6_b","ro3_b_7_b","ro3_b_4",""}){
            var other=SampleCounters(key,"安赛尔","米格鲁","芬","克洛丝");
            var team=Meal.Diagnose(other,other.Stage);
            ok(Meal.Compare(other,team,ticket).Options.All(x=>x.Mechanism==""&&x.Result.Bid.Fit==0),"其他目标没有木裂加权 "+key);
        }
    }
}
