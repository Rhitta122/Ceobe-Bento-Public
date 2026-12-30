// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using MB=Bento.Strategy.MerchantBudget;
namespace Tide;

public sealed partial class Shell
{
    void CheckDuoWindow(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!example||!testing||target!=null)throw new InvalidOperationException();
        const string a="望",b="凯尔希·思衡托",c="伊内丝",key="落地顺序 · ";
        string goal=Meal.Black?"ro6_duel_2":Catalog.Sui?"ro5_b_5":Catalog.Sarkaz?"ro4_b_7":"ro3_b_5";
        var focus=Catalog.Stages.Single(t=>t.id==goal);
        db.NewRun();
        run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
        run.Ending=null;run.BossGoal="";run.StageId="";run.SamiScouts=null;
        run.CoachTicket="医疗";run.Difficulty=15;run.HudStats["希望"]="6/11";
        run.Garden=Catalog.Sui?new():null;run.Sarkaz=Catalog.Sarkaz?new():null;
        Meal.Edit(run).Target=goal;
        foreach(string n in new[]{a,b,c})ok(Meal.AddMember(run,n,2),"手牌名单 "+n);
        var v=Meal.Diagnose(run,focus);
        ok(Meal.Duo(v)==Meal.Black,"只在指定狭路核对双人");
        bool Three(Meal.Field f)=>Meal.Sequence(run,f,50,8,new(b,17),new(a,11),new(c,8)).Length==3;
        ok(Three(v)!=Meal.Black,"普通关仍可排第三人");
        var bank=new MB.Shop(6,2,0,119,Used:0,On:true);
        if(Meal.Black){
            var ordinary=Meal.Diagnose(run,Catalog.Stages.Single(x=>x.id=="ro6_duel_1"));
            // The other Blackflow duel is a ONE-person selection, not a
            // standard three-card opener. Also exercise a real ordinary map.
            var open=Meal.Diagnose(run,Catalog.Stages.Single(x=>x.id=="ro6_c_2"));
            bool SoloHand(){
                var one=new Meal.LandingQueue();one.Pair.Add(b);
                if(!one.Bind(run,ordinary)||!one.Within(ordinary)||one.Within(v)||one.Within(open))return false;
                one.Cash=31;one.Slots=6;one.Hand.Add(new(b,24));one.Hand.Add(new(c,1));
                if(one.Within(ordinary)||one.Continue(run,ordinary,b))return false;
                one.Hand.RemoveAt(1);
                if(!one.Continue(run,ordinary,b)||one.CountUsed!=1||one.Cash!=null||one.Slots!=null)return false;
                one.Hand.Add(new(a,1));
                return !one.Within(ordinary)&&!one.Continue(run,ordinary,a);
            }
            ok(!Meal.Duo(ordinary)&&Meal.Solo(ordinary)&&!Meal.Solo(v)&&!Three(ordinary)&&
                Meal.Sequence(run,ordinary,50,8,new(b,17),new(a,11)).Length==0&&
                Meal.Sequence(run,ordinary,31,6,new Meal.Drop(b,24)).Single() is {Left:7,Free:5,Complete:true}&&
                Meal.Preselect(open)==0&&Three(open)&&SoloHand(),"其他狭路不套共斗");
            int[] fees={1,2,3,4,5,6,7,7};
            for(int i=0;i<fees.Length;i++)
                ok(MB.Charge(bank with{Used=i},1)==fees[i],"同店连续第 "+(i+1)+" 次取钱");
            ok(MB.Charge(bank,8)==35&&MB.Charge(bank with{Used=4,Bank=109},4)==25&&
                MB.Charge(bank with{Used=4,Series=0,Bank=109},4)==10,"重开面板与确认回店分开");
            ok(MB.Buy(bank,10) is {UsesBank:true,Debited:35,Balance:84,Received:8,Final:0,Left:4}&&
                MB.Charge(bank with{Used=8},5)==null,"存款扣费封顶与取钱次数分开");
            ok(MB.Buy(bank,16) is {Status:MB.Outcome.Pass}&&
                MB.Buy(bank with{Cash=18,Reserve=2},16) is {UsesBank:false,Final:2}&&
                MB.Buy(bank with{Cash=18,Reserve=3},16) is {UsesBank:true,Final:3},"估价不能付款，卖出后用新余额");
            var form=Meal.Member("医疗阿米娅",1).Options.Single(x=>x.Slot==2);
            ok((form.Primary&Role.Heal)==0&&(form.Conditional&Role.Heal)!=0,"医阿二技能标为条件治疗");
            var sample=new Run();
            sample.Bag.Add(new("人偶之家","收藏品"));
            ok(Meal.EntryCosts.For(sample).FlatStart==10,"人偶之家开场加费");
            var gate=new Meal.LandingQueue();
            gate.Pair.Add(a);ok(!gate.Bind(run,v),"单张不能核完");
            gate.Pair.Add(a);ok(!gate.Bind(run,v),"重复不能凑人数");
            gate.Pair[1]="医疗阿米娅";ok(!gate.Bind(run,v),"局外干员不占手牌");
            gate.Pair[1]=b;ok(!gate.Bind(run,ordinary)&&gate.Bind(run,v)&&!gate.Bind(run,v),"手牌只绑定一次");
            gate.Cash=50;gate.Slots=8;gate.Hand.Add(new(c,4));
            ok(!gate.Within(v)&&!gate.Continue(run,v,c),"第三者不能混入手牌");
            gate.Hand.Clear();gate.Hand.Add(new(b,17));gate.Hand.Add(new(a,11));
            ok(gate.Within(v)&&!gate.Within(ordinary)&&!gate.Continue(run,v,a)&&gate.Continue(run,v,b)&&
                gate.Cash==null&&gate.Slots==null&&gate.Hand.Single().Price==null,"先后可调，落地后清价");
            gate.Hand.Add(new(b,0));
            ok(!gate.Within(v),"不得用余位重复首人");
            gate.Reset();
            ok(gate.Pair.Count==0&&gate.CountUsed==0&&!gate.Bound&&gate.Hand.Count==0,"重选清除原手牌");
        }
        string Saved()=>JsonSerializer.Serialize(run);
        MainRoute();tap("本局参谋");tap("参谋 · 打法");
        string before=Saved();
        Button? ButtonFor(string name){
            var root=(FrameworkElement)Content;
            root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();
            return ThemeElements<Button>(root).FirstOrDefault(t=>System.Windows.Automation.AutomationProperties.GetName(t)==key+name);
        }
        void Fill(string name,int n){
            tap(key+name);foreach(char digit in n.ToString())tap(key+"键 "+digit);
            tap(key+"键 完成");
        }
        tap(key+"展开");
        if(Meal.Black){
            ok(ButtonFor(a)==null&&ButtonFor("确认两人") is {IsEnabled:false},"未核清前不显示价格试算");
            tap(key+"点名 "+a);tap(key+"点名 "+b);
            ok(ButtonFor("点名 "+c) is {IsEnabled:false},"预选上限与部署位无关");
            ShowTestLine(key+"两人限制");page("confirm-pair",1366,768);
            tap(key+"确认两人");
            ok(ButtonFor(c)==null&&EvidenceText(key+"实战名单").Contains(a+"、"+b),"只读已核定的两张牌");
        }else ok(ButtonFor(a)!=null&&ButtonFor("确认两人")==null,"原有试排入口");
        tap(key+b);tap(key+a);
        Fill("当前费用",50);Fill("剩余部署位",8);Fill(b+"实价",17);Fill(a+"实价",11);
        ok(EvidenceText(key+"检查 2").Contains("余 22 费")&&EvidenceText(key+"检查 2").Contains("余 6 位"),"按落地实价扣费不预计自然回复");
        ShowTestLine(key+"检查 2",1100,670);page("real-cost",1100,670);
        if(Meal.Black){
            tap(key+"续排");
            ok(EvidenceText(key+"检查 1").Contains("填手牌实价")&&ButtonFor(c)==null&&ButtonFor(b)==null,"续排重新核价");
            Fill("当前费用",33);Fill("剩余部署位",7);Fill(a+"实价",11);tap(key+"续排");
            ok(EvidenceText(key+"双人完成").Contains("不增加")&&ButtonFor(c)==null,"余位多也不能增员");
            tap(key+"换人");
            ok(ButtonFor("确认两人") is {IsEnabled:false}&&ButtonFor("点名 "+c) is {IsEnabled:true},"换人撤销旧状态");
            ok(ButtonFor("仅一人试算")==null&&EvidenceText(key+"狭路留人").Contains("若黑潭出现"),"共斗只按词条提醒，不猜当前处境");
            tap(key+"点名 "+a);
            ok(ButtonFor("确认两人") is {IsEnabled:false}&&ButtonFor("仅一人试算") is {IsEnabled:true}&&
                EvidenceText(key+"单人核对").Contains("第二张没看清"),"有一张也不自动当成完整手牌");
            tap(key+"点名 "+b);
            ok(ButtonFor("仅一人试算")==null,"两人已满不显示单人试算");
            tap(key+"点名 "+b);
            ShowTestLine(key+"单人核对",950,580);page("duo-one-check",950,580);
            tap(key+"仅一人试算");
            ok(ButtonFor(b)==null&&ButtonFor(c)==null&&EvidenceText(key+"实战名单").Contains("共斗单人试算  ·  "+a)&&
                EvidenceText(key+"狭路留人").Contains(a+"即使没部署"),"一人试算只显示选中者，提醒下一场复核");
            tap(key+a);
            Fill("当前费用",90);Fill("剩余部署位",10);
            ok(ButtonFor("续排")==null&&EvidenceText(key+"检查 1").Contains("填手牌实价"),"只选一人也不能沿用预选零费");
            Fill(a+"实价",18);
            ok(EvidenceText(key+"检查 1").Contains("余 72 费")&&EvidenceText(key+"检查 1").Contains("余 9 位"),"一人按实价试算余费与部署位");
            ShowTestLine(key+"检查 1",1100,670);page("duo-one-price",1100,670);
            tap(key+"续排");
            ok(ButtonFor(b)==null&&ButtonFor(a)==null&&ButtonFor("续排")==null&&EvidenceText(key+"共斗单人完成").Contains("不补第二人"),"确认单人已下后不补第二人");
            tap(key+"换人");
            ok(ButtonFor("仅一人试算")==null&&ButtonFor("确认两人") is {IsEnabled:false}&&ButtonFor("点名 "+c) is {IsEnabled:true},"重核清空单人姓名和价格");
            var test=new Meal.LandingQueue();
            var duel=Meal.Diagnose(run,Catalog.Stages.Single(x=>x.id=="ro6_duel_1"));
            test.Pair.Add(b);
            ok(!test.BindOne(run,duel)&&!test.Bind(run,v)&&test.BindOne(run,v)&&test.Within(v)&&!test.Within(duel),"共斗单人仍识别为共斗，搏杀不能借入");
            test.Pair[0]=a;
            ok(!test.Within(v),"绑定后换人必须重核");
            test.Reset();test.Pair.Add(b);test.Pair.Add(c);
            ok(!test.BindOne(run,v)&&test.Bind(run,v)&&test.Limit(v)==2,"恢复双人不能绕过完整核对");
        }
        ok(Saved()==before,"排人和价格只试算");
    }
}
