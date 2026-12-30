// SPDX-License-Identifier: AGPL-3.0-only
using Meal=Tide.LunchCoach;
namespace Tide;
public sealed partial class Shell
{
    void CheckOpeningWindow(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!example||!testing||target!=null)throw new InvalidOperationException();
        const string a="可露希尔",b="圣聆初雪",key="落地顺序 · ",book="钝爪-先机";
        string goal=Meal.Black?"ro6_b_6":Catalog.Sui?"ro5_b_5":Catalog.Sarkaz?"ro4_b_7":"ro3_b_5";
        var focus=Catalog.Stages.Single(t=>t.id==goal);
        db.NewRun();
        run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
        run.Ending=null;run.BossGoal="";run.StageId="";run.SamiScouts=null;
        run.CoachTicket="先锋";run.Difficulty=15;run.HudStats["希望"]="8/14";
        run.Garden=Catalog.Sui?new():null;run.Sarkaz=Catalog.Sarkaz?new():null;
        Meal.Edit(run).Target=goal;
        foreach(string n in new[]{a,b,"伊内丝"})ok(Meal.AddMember(run,n,2),"双手阵容 "+n);
        ok(Meal.FixSkill(run,focus,a,2),"锁定可露希尔二技能");
        var v=Meal.Diagnose(run,focus);
        Meal.Landing[] Pair(int? cash=30,int? free=2,int? next=24)=>Meal.Sequence(run,v,cash,free,new(a,14),new(b,next));
        Meal.OpeningWindow? Gain(int lv=7,int? cash=30,int? free=2)=>Meal.PreviewOpening(run,v,Pair(cash,free),lv);
        ok(Pair().Length==2&&Pair()[0].Complete&&Pair()[1] is {Complete:false,Left:-8}&&Gain() is {InitialGap:13,Skill:7,Book:0,Before:-8,After:-1},"二技能七级差一费，不借范围返费");
        ok(Gain(1) is {InitialGap:25,Skill:5}&&Gain(8) is {InitialGap:11,Skill:8,After:0}&&Gain(10) is {InitialGap:6,Skill:10},"技能等级差异独立");
        ok(Gain(0)==null&&Gain(11)==null&&Gain(7,13)==null&&Gain(7,null)==null&&Gain(7,30,null)==null&&
            Meal.PreviewOpening(run,v,Pair(next:null),7)==null,"缺值和未落第一人不能开技垫费");
        ok(Gain(10,40,1) is {ClearSlot:false}&&Gain(7,40) is {Before:2},"无位与够费分开");
        foreach(var bad in new[]{new Goods(book,"收藏品"){Layers=0},new(book,"收藏品",used:true),new(book,"收藏品",id:"rogue_5_relic_book_1"),new(book,"零件")}){
            run.Bag.Clear();run.Bag.Add(bad);ok(Gain() is {Book:0},"排除失效属性 "+bad.id+" / "+bad.type);
        }
        run.Bag.Clear();run.Bag.Add(new(book,"收藏品"));
        ok(Gain()!.After==(Meal.Black?2:-1),"只在树海开技有钝爪三费");
        ok(Meal.FixSkill(run,focus,a,1)&&Meal.PreviewOpening(run,Meal.Diagnose(run,focus),Pair(),7)==null,"更换一技能撤下比较");
        ok(Meal.FixSkill(run,focus,a,2),"恢复二技能");
        string Saved()=>JsonSerializer.Serialize(run);
        MainRoute();tap("本局参谋");tap("参谋 · 打法");
        var before=Saved();
        void Fill(string name,int n){
            tap(key+name);foreach(char digit in n.ToString())tap(key+"键 "+digit);
            tap(key+"键 完成");
        }
        tap(key+"展开");tap(key+a);tap(key+b);
        Fill("当前费用",30);Fill("剩余部署位",2);Fill(a+"实价",14);Fill(b+"实价",24);
        tap(key+"试算等级 7");
        ShowTestLine(key+"开技比较");
        string note=EvidenceText(key+"开技比较");
        ok(note.Contains(Meal.Black?"余 2 费":"仍差 1 费")&&note.Contains("还差 13 点")&&
           EvidenceText(key+"检查 2").Contains("差 8 费")&&EvidenceText(key+"首手提醒").Contains("先付全价"),"打法页假设不抵当前实收");
        page("activation",1366,768);
        tap(key+"试算等级 10");
        ok(EvidenceText(key+"开技比较").Contains("还差 6 点"),"切专三");
        Fill("剩余部署位",1);
        ok(EvidenceText(key+"开技比较").Contains("先腾位"),"不足两位不推荐");
        ShowTestLine(key+"开技比较",1100,670);page("slots",1100,670);
        tap(key+"续排");
        ok(EvidenceText(key+"检查 1").Contains("填手牌实价")&&EvidenceText(key+"上手变化").Contains("30 秒内另回"),"落地确认只认重读，不重复累加");
        tap(key+"重排");
        ok(before==Saved(),"试算返费不写阵容、不动财物");
        // All figures below are the price on the card, not a discounted estimate.
        var cv=Meal.Diagnose(run,focus);
        Meal.Landing[] Burst(int? balance,int? slots,int lower,int? one,int? two)=>
            Meal.SequenceAt(run,cv,balance,slots,lower,new(a,one),new(b,two));
        ok(Meal.CanSchedule(run,cv)&&Burst(1,1,0,4,2).Single() is {Complete:false,Left:-3},"未确认时仍按零费下限");
        ok(Burst(1,1,-3,4,2)[0] is {Complete:true,Left:-3}&&
           Burst(1,1,-3,5,2).Single() is {Complete:false,Left:-4}&&
           Burst(1,1,-4,5,2)[0].Complete,"精二可露希尔随队，强化多一费须另核");
        ok(Burst(0,2,-3,2,2)[1] is {Complete:false,Left:-4}&&
           Burst(0,2,-3,3,3)[1] is {Complete:false,Left:-6},"连续部署共用同一下限，不重置负数");
        ok(Burst(-3,1,-3,0,1)[0].Complete&&!Burst(-3,1,-3,1,1).Single().Complete&&
           !Burst(-3,0,-3,0,0).Single().Complete,"负数能下零费仍须看部署位");
        ok(Burst(null,1,-3,0,0).Single().Left==null&&!Burst(1,null,-3,4,0).Single().Complete&&
           Burst(1,2,-3,null,0).Single().Left==null,"未知余额、席位和实价不能借下限跳过");
        ok(!Burst(-4,2,-3,0,0).Any()&&!Burst(-1,2,0,0,0).Any()&&
           !Burst(1,2,-5,2,2).Any()&&!Burst(1,2,1,2,2).Any(),"拒绝越界欠费和未登记下限");
        run.Bag.Clear();
        var test=Meal.PreviewOpening(run,cv,Burst(12,2,-3,14,8),7);
        ok(test is {Before:-10,After:-3,Floor:-3}&&test.Caption(b).Contains("开技前差 7 费")&&
           test.Caption(b).Contains("付后 -3 费"),"二技能只加开技首笔，按真实负余额比较");
        run.Bag.Add(new(book,"收藏品"));
        tap(key+a);tap(key+b);
        Fill("当前费用",12);Fill("剩余部署位",2);Fill(a+"实价",14);Fill(b+"实价",8);
        tap(key+"下限 -3");tap(key+"试算等级 7");
        ok(EvidenceText(key+"检查 1").Contains("付后 -2 费")&&EvidenceText(key+"检查 2").Contains("差 7 费")&&
           EvidenceText(key+"开技比较").Contains(Meal.Black?"余 0 费":"付后 -3 费"),"下限与开技回费分开核对");
        ShowTestLine(key+"开技比较",1100,670);page("signed",1100,670);
        tap(key+"续排");Fill("当前费用",1);Fill("剩余部署位",1);Fill(b+"实价",4);
        ok(EvidenceText(key+"检查 1").Contains("差 3 费"),"落地后清空下限，重新核实");
        tap(key+"下限 -3");
        ok(EvidenceText(key+"检查 1").Contains("付后 -3 费"),"现有一费可按实价四费试算");
        tap(key+"当前 -2");
        ok(EvidenceText(key+"检查 1").Contains("差 3 费"),"已有欠费不能截成零");
        tap(key+"当前费用");tap(key+"键 退格");tap(key+"键 完成");
        ok(EvidenceText(key+"检查 1").Contains("填当前费用"),"负数退格撤销读数");
        tap(key+"下限 -4");tap(key+"当前 -4");tap(key+"下限 -3");
        ok(EvidenceText(key+"检查 1").Contains("填当前费用"),"撤回强化时清除不兼容负数");
        tap(key+"重排");
        ok(before==Saved(),"负费试算不写回费用和本局状态");
        if(!Meal.Black)return;
        var sample=SampleCounters(goal,"伊内丝","逻各斯");
        sample.CoachTicket="先锋";sample.HudStats["希望"]="8/14";sample.Bag.Clear();
        var field=Meal.Diagnose(sample,focus);
        Meal.Quote Q(string suffix="=6")=>Meal.Compare(sample,field,a+suffix).Options.Single();
        var raw=Q();
        sample.Bag.Add(new(book,"收藏品"));
        ok(!raw.Eligibility.Contains(book)&&Q().Eligibility.Contains(book)&&raw.Price==Q().Price&&raw.Result.Status==Q().Result.Status,
            "实际券面带条件说明，钝爪不降券价");
        ok(!Q("=9").Eligibility.Contains(book)&&!Q("").Eligibility.Contains(book),"不够希望或未报价不劝招");
        Meal.Edit(sample).ReserveHope=4;
        ok(!Q().Eligibility.Contains(book),"保留希望优先");
    }
}
