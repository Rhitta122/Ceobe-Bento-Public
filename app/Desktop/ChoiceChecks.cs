// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Bento.Kitchen;
using BG=Tide.BossGuide;
using static Tide.LunchCoach;
namespace Tide;

internal static partial class LunchChecks
{
    static void CheckChoices(Action<bool,string> ok)
    {
        CheckLadder(ok);
        var r=Start();
        Balance(r,"希望","7/12");
        Edit(r).ReserveHope=3;
        var input="维什戴尔=7 伊内丝=4 *安赛尔 桃金娘";
        var view=Diagnose(r,null);
        string prev=JsonSerializer.Serialize(r);
        var answer=Compare(r,view,input);
        ok(answer.Observed is {Complete:false,Visible.Length:4},"单张券面保留可见全员，不能认定滚动完整");
        var a=answer.Observed!;
        ok(a.Affordable.Select(z=>z.Name).OrderBy(x=>x).SequenceEqual(new[]{"安赛尔","伊内丝","维什戴尔"}.OrderBy(x=>x)),
            "估计价不计已核实支付");
        ok(a.WithinBudget.Any(z=>z.Name=="伊内丝")&&a.WithinBudget.Any(z=>z.Name=="安赛尔")&&
            !a.WithinBudget.Any(z=>z.Name=="维什戴尔")&&answer.PriceSummary.Contains("留 3 希望后可付 2 人"),"预留后单独比较");
        ok(JsonSerializer.Serialize(r)==prev&&ChoiceBridge.Recruits(r).Members.Length==0,"比较和价格对照不写入本局");
        var book=new ChoiceEvidence();
        var first=new ChoiceEvidence.Card("甲",5);
        var plus=first with{Promotion=true,Cost=0};
        ok(!book.Confirm(first,false)&&!book.Confirm(plus,true)&&book.Members.Length==0,"预览和未招进阶不记人");
        ok(book.Confirm(first,true)&&!book.Confirm(first,true)&&book.Confirm(plus,true)&&!book.Confirm(plus,true)&&
            book.Members.Length==1&&book.Advancements.Length==1,"进阶与入队分开且不重复");
        book.Reset();
        ok(book.Confirm(first with{Direct=true},true)&&!book.Confirm(plus,true)&&book.Advancements.Length==1,"直升只记一次");
        book.Reset();
        var free=first with{Name="乙",Cost=0};
        foreach(bool ends in new[]{false,true})foreach(bool continuous in new[]{true,false}){
            var batch=book.Compare(new[]{first,free},5,2,ends,continuous);
            ok(batch.Complete==(ends&&continuous)&&batch.Affordable.Length==2&&batch.WithinBudget.SequenceEqual(new[]{free}),
                "覆盖两端与连续滚动必须同时成立");
        }
        ok(!book.Compare(new[]{first,first with{Cost=4}},7,0,true,true).Complete&&
            !book.Compare(new[]{first,first with{Cost=4}},7,0,true,true).Affordable.Any(),"同名冲突一律待核");
        var unknown=book.Compare(new[]{first,free},null,3,true,true);
        ok(!unknown.Complete&&unknown.Affordable.SequenceEqual(new[]{free})&&unknown.WithinBudget.SequenceEqual(new[]{free}),"希望未知不妨碍已核实免费，正价待核");
        ok(!book.Compare(new[]{first with{Cost=null}},7,1,true,true).Complete,"未知价不是完整监督");
        ok(book.Members.Length==0&&!book.Advancements.Any(),"不据名单推断实选");
        var state=new TrayState();
        state.Bind(r);
        var candidate=RelicBridge.Here.First(z=>z.Name=="铁卫-整固");
        void Inspect(){
            state.Inspect(candidate.Id,true);
            state.Selection.Add(new TeamRelics.Offer(new Owned(candidate),4));
        }
        Inspect();
        long old=state.Revision;
        ok(!state.Accept(candidate.Id,false,old,true)&&r.Bag.Count==0,"只查看商品不算取得");
        state.LeaveShop();
        ok(state.Selection.Count==0&&!state.Accept(candidate.Id,true,old,true),"离开后旧商品确认失效");
        Inspect();
        old=state.Revision;
        r.Floor++;
        state.Bind(r);
        ok(state.Selection.Count==0&&!state.Accept(candidate.Id,true,old,true),"切层清理候选与旧回调");
        Inspect();
        ok(state.Accept(candidate.Id,true,state.Revision,true)&&!state.Accept(candidate.Id,true,state.Revision,true),"确认一次，重复回执忽略");
        Shell.RecordRelic(r,candidate,true,null);
        state.Bind(r);
        ok(state.Selection.Count==0&&RelicBridge.View(r).Held.Length==1,"已取得物品离开待选栏");
        Shell.RecordRelic(r,candidate,false,null);
        state.Bind(r);Inspect();
        ok(state.Accept(candidate.Id,true,state.Revision,true),"换出后可以再次确认获得");
        state.Reset();
        ok(!state.Selection.Any()&&!state.FromShop(candidate.Id)&&!state.SameVisit(r),"新局不携带商店候选");
        if(Black){
            var temp=Compare(r,Diagnose(r,null),"伊内丝=3",Voucher.Emergency);
            ok(temp.Observed==null&&temp.PriceSummary=="","应急费用不混入希望");
        }
        if(!Catalog.Sui)return;
        var env=new Situation(Theme){At=new StageFacts{Who="黍",AllyManual=false},Skill=1};
        var relic=RelicBridge.Here.Single(z=>z.Id=="rogue_5_relic_fight_13");
        var actor=RelicBridge.People.Single(p=>p.Actor.Name=="黍").Actor;
        var gift=RelicMath.Apply(new[]{new Owned(relic)},actor,env);
        Influence[] empty=Array.Empty<Influence>();
        ChoiceEvidence.FirstCast? Try(bool on=true,bool placed=true,bool open=true,decimal? sp=20,decimal? rate=1,
            decimal? cutoff=12,Influence[]? oldSet=null,Influence[]? effects=null,int? slot=1)
            =>RecoveryCheck.First(actor,slot,on,placed,open,sp,rate,cutoff,relic,oldSet??empty,effects??gift);
        ok(Try() is {Before:20,After:10,MeetsNewDeadline:true},"零嘴背篓连续自然回技 20 → 10 秒");
        ok(Try(cutoff:10)?.MeetsNewDeadline==true&&Try(cutoff:20)?.MeetsNewDeadline==false&&
            Try(cutoff:null)?.MeetsNewDeadline==null,"首开临界与目标缺失");
        ok(Try(on:false)==null&&Try(placed:false)==null&&Try(open:false)==null,"未确认出战、未部署或锁技不报时间");
        ok(Try(sp:0)==null&&Try(sp:null)==null&&Try(rate:null)==null&&Try(rate:0)==null&&Try(slot:null)==null,"缺技能或差值不能推算");
        ok(Try(oldSet:gift)==null&&Try(effects:gift.Concat(gift).ToArray())==null,"拒绝同类叠加");
        foreach(bool? manual in new bool?[]{true,null}){
            var changed=env with{At=new StageFacts{Who="黍",AllyManual=manual}};
            ok(Try(effects:RelicMath.Apply(new[]{new Owned(relic)},actor,changed))==null,"队友手动或开技未知不报首开");
        }
        foreach(var kind in new[]{"INCREASE_WHEN_ATTACK","INCREASE_WHEN_TAKEN_DAMAGE","unknown"})
            ok(RecoveryCheck.First(actor with{Charge=new[]{kind}},1,true,true,true,20,1,12,relic,empty,gift)==null,"非自然回技或类型待核 "+kind);
    }
}
