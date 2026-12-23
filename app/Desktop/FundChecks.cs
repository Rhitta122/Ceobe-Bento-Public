// Isolated test fixtures. No screen capture, real shop or user account.
using MB=Bento.Strategy.MerchantBudget;
namespace Tide;
public sealed partial class Shell
{
    readonly Dictionary<string,Action<int?>> fundSelect=new();
    void CheckShuttle(Action<bool,string> ok,Action<string,int,int> shot,Action<string> click){
        string Result()=>EvidenceText("筹款 · 刷新");
        click("商店 · 筹款");fundSelect["可刷"](0);
        ok(Result().Contains("已没有"),"普通次数耗尽");
        click("筹款 · 午商梭");click("筹款 · 买空");click("筹款 · 免票");
        ok(Result().Contains("核对午商梭"),"还要确认实际收费");
        click("筹款 · 本次票价");click("筹款 · 0");click("筹款 · 确认");
        ok(Result().Contains("额外免票"),"普通次数零仍可额外刷新");
        shot("fund-shuttle",1366,768);click("筹款 · 午商梭");
        ok(!Result().Contains("额外免票"),"撤回持有后撤回免票");
        click("筹款 · 返回");
    }
    void CheckTightShelf(Action<bool,string> ok,Action<string,int,int> shot,Action<string> click){
        var before=JsonSerializer.Serialize(run);
        var live=hudMarket!;
        click("商店 · 筹款");
        shot("fund-tight",1366,768);
        ok(EvidenceText("筹款 · 买 铁卫-整固").Contains("需取 3 锭，扣存款 6")&&
           EvidenceText("筹款 · 作用 铁卫-整固").Contains("黍")&&
           EvidenceText("筹款 · 买 玻璃小鸟").Contains("存款不足"),"只有足额时以取出后的钱单独试算受益人");
        click("筹款 · 返回");
        ok(before==JsonSerializer.Serialize(run)&&live.Quote.Money==7&&QuoteShop(live.Quote).Top==null,"试算不能给真实货架加钱");
    }
    void CheckMarketPlanning(Action<bool,string> ok,Action<string,int,int> shot,Action<string> click)
    {
        if(!testing||!example||hudMarket==null)throw new InvalidOperationException();
        var orig=JsonSerializer.Serialize(run);var frame=hudMarket;
        if(Catalog.Sami){
            long n=0;
            // Independent fee oracle (triangular sum, capped tail) vs per-coin loop.
            foreach(int theme in Enumerable.Range(3,4))
            foreach(int setting in theme==4?new[]{0,3,5}:new[]{0})
            foreach(int count in Enumerable.Range(0,theme==4&&setting>0?21:13))
            foreach(int seq in theme==6?Enumerable.Range(0,count+1):new[]{count})
            foreach(int balance in new[]{0,1,5,6,10,24,30,71,99,400})
            foreach(int keep in new[]{0,2,7})
            foreach(int cash in new[]{0,2,7,13,22,31})
            foreach(int reserve in new[]{0,1,5,12})
            foreach(int price in new[]{0,1,2,3,4,7,8,12,14,16,24}){
                var state=new MB.Shop(theme,cash,reserve,balance,keep,count,seq,theme==4?setting:null,true);
                int limit=theme==4&&setting>=3?20:12,cap=theme>4||setting==5?7:12;
                int Series(int k){int m=Math.Min(k,cap);return m*(m+1)/2+Math.Max(0,k-cap)*cap;}
                int need=price==0?0:Math.Max(0,price+reserve-cash);
                int gold=Series(seq+need)-Series(seq);
                bool feasible=need==0||need<=limit-count&&gold+keep<=balance;
                var v=MB.Buy(state,price);
                if(v.Meets!=feasible||v.UsesBank!=(feasible&&need>0)||v.Need!=need||
                   feasible&&(v.Final!=cash+need-price||(v.Debited??0)!=gold)||
                   v.UsesBank&&(v.Balance!=balance-gold||v.Left!=limit-count-need))
                   throw new Exception("取款校验 "+state+"/"+price);
                n++;
            }
            ok(n>1000000,"含同店累计取款与回店重计价的独立对照 "+n);
            var plain=new MB.Shop(4,8,0,396,0,0,null,null,true,1);
            ok(MB.Charge(plain,12)==78&&MB.Charge(plain,13)==null&&MB.Charge(plain with{Fixed=3},20)==174&&
               MB.Charge(plain with{Fixed=5},20)==119,"萨卡兹基础与固化三、五级");
            ok(MB.Buy(plain,16) is {Need:8,Debited:36,Final:0}&&
               MB.Buy(plain with{Cash=13},16) is {Need:3,Debited:6,Balance:390},"卖出五项后重读余额，取款才从八改三");
            ok(MB.Charge(plain with{Theme=3},12)==78&&MB.Charge(plain with{Theme=5},12)==63&&
               MB.Charge(plain with{Theme=6},12)==63,"基础提取最多12，费率分主题");
            var ice=plain with{Theme=3,Cash=3,Bank=638};
            ok(MB.Buy(ice,8) is {Need:5,Debited:15,Balance:623,Final:0}&&MB.Roll(ice).Price==0,"印记商店支援取五扣十五");
            ok(MB.Buy(ice with{Used=null},8).Status==MB.Outcome.Check&&
               MB.Buy(ice with{Bank=null},8).Status==MB.Outcome.Check&&MB.Buy(ice with{On=false},8).Status==MB.Outcome.Check&&
               MB.Buy(ice with{Used=10},8).Status==MB.Outcome.Pass&&MB.Buy(ice with{Saved=627},8).Status==MB.Outcome.Pass,
               "不补未知取款入口与额度，不冲破保底");
            ok(!MB.Buy(plain,null).Meets&&!MB.Buy(plain,2,true).Meets&&!MB.Buy(plain,2,false,true).Meets&&
               !MB.Buy(plain with{Short=true},0).Meets&&!MB.Buy(plain with{Locked=true},5).Meets&&
               !MB.Buy(plain with{Theme=2},1).Meets&&!MB.Buy(plain with{Fixed=7},1).Meets&&
               !MB.Buy(plain with{Cash=null},1).Meets&&!MB.Buy(plain,-1).Meets,"未知、越界、已售、已持、强锁和冲突均弃判");
            var doubleCash=ice with{Echo=1,DoubleDraw=true};
            ok(MB.Buy(doubleCash,8)is{Need:5,Received:6,Count:3,Debited:6,Final:1,Left:9}&&
               MB.Buy(doubleCash with{Used=10},8).Status==MB.Outcome.Pass&&
               MB.Buy(doubleCash with{Used=9},8)is{Need:5,Count:3,Debited:33,Left:0}&&
               MB.Buy(doubleCash with{Echo=0},8).Status==MB.Outcome.Check,"萨米缺五实取三，次数和锭不混用");
            ok(MB.Balance(doubleCash with{Hope=1,Want=7},0,4)is{Gain:4,After:2}&&
                MB.Balance(doubleCash with{Hope=1,Want=7,Echo=2},0,4)is{Gain:8,After:0}&&
                MB.Balance(doubleCash with{Theme=4},0,4)==null,"协语普通分开，其他主题不套密文");
            var black=plain with{Theme=6,Used=5,Series=5,Cash=32,Bank=558,RollsLeft=4,Charge=8};
            ok(MB.Charge(black,5)==34&&MB.Charge(black with{Series=0},5)==15&&
               MB.Charge(black with{Series=0},8)==null&&MB.FreeLimit(black with{Series=0})==7,"回店5次重计费少扣19仍至多再取七");
            ok(MB.Roll(black) is {Price:8,Final:24}&&!MB.Roll(black with{RollsLeft=0}).Meets&&
               !MB.Roll(black with{Charge=null}).Meets&&!MB.Roll(black with{RollsLeft=5}).Meets,"黑流只核画面价与已确认刷新数");
            var garden=plain with{Theme=5,Cash=100,Charge=2,Tickets=2,RollsLeft=2,GardenTier=0};
            ok(MB.Roll(garden) is {Currency:MB.Unit.Ticket,Final:0,UsesBank:false}&&
               !MB.Roll(garden with{TicketReserve=1}).Meets&&!MB.Roll(garden with{Tickets=null}).Meets&&
               MB.Roll(garden with{Tickets=1}).Need==1,"界园刷货只花票，不能从存款补");
            var shuttle=garden with{GardenTier=null,RollsLeft=0,Shuttle=true,SoldOut=true,Extra=true,Charge=0,Tickets=0};
            ok(MB.Roll(shuttle) is{Extra:true,Price:0,Final:0}&&MB.Roll(shuttle with{Shuttle=false}).Status==MB.Outcome.Check&&
               !MB.Roll(shuttle with{SoldOut=false}).Meets&&!MB.Roll(shuttle with{Charge=1}).Meets&&!MB.Roll(shuttle with{Extra=false}).Meets,
               "午商梭另计，原次数用完仍可免票。物品、整架和弹窗缺一不算");
            ok(!MB.Roll(garden with{Charge=3}).Meets&&!MB.Roll(black with{Charge=0}).Meets&&!MB.Roll(black with{Charge=12}).Meets&&
               !MB.Roll(garden with{Charge=3,Tickets=999}).Meets,"次数与价目矛盾不建议付款");
            int exercised=0;
            for(int levelBand=-1;levelBand<=19;levelBand++)for(int left=1;left<=3;left++)
            for(int ask=0;ask<=5;ask++)for(int have=0;have<=12;have++)for(int keep=0;keep<=4;keep++){
                var terms=garden with{RollsLeft=left,Tickets=have,TicketReserve=keep,Charge=ask,GardenTier=MB.GardenPriceBand(levelBand)};
                int quoted=(levelBand>=12?new[]{4,3,2}:new[]{3,2,1})[left-1];
                bool known=levelBand>=0&&levelBand<=18&&ask==quoted;
                var receipt=MB.Roll(terms);
                bool can=known&&have-ask>=keep;
                if(receipt.Meets!=can||receipt.UsesBank||receipt.Debited!=null||receipt.Currency!=MB.Unit.Ticket||
                    (known&&receipt.Need!=Math.Max(0,keep+ask-have))||(!known&&receipt.Status!=MB.Outcome.Check)||
                    (can&&receipt.Final!=have-ask))throw new Exception("票券档位或预留 "+levelBand+"/"+left+"/"+ask+"/"+have+"/"+keep);
                exercised++;
            }
            ok(exercised==24570,"界园刷新独立票价表核对 "+exercised+" 种，难度 12 和 18、未知、错价及预留");
            var high=garden with{GardenTier=1,RollsLeft=3,Charge=2,Tickets=59};
            ok(MB.Roll(high).Final==57&&MB.Roll(high with{RollsLeft=2,Charge=3,Tickets=58}).Final==55&&
                MB.Roll(high with{RollsLeft=1,Charge=4,Tickets=55}).Final==51,"外部回放逐次重读 59→57、58→55、55→51");
            ok(MB.Pair(high,12).Then is{Price:2,Final:57,Debited:null}&&
                MB.Roll(high with{RollsLeft=4,Charge=0}).Status==MB.Outcome.Check,"买完以票券刷新，不改普通上限");
            ok(MB.Balance(plain with{Hope=4,Want=7},3,4)is{Gap:3,After:0}&&
               MB.Balance(plain with{Hope=4,Want=7},10,4)is{Gap:6,After:2}&&
               MB.Balance(plain with{Hope=10,Want=7},10,4)is{Gap:0,After:0}&&
               MB.Balance(plain,10,4)==null,"合计希望和手动预留不叠算、不透支、不猜余额");
            var pair=MB.Pair(black with{Used=0,Series=null,Cash=8,Bank=45,Reserve=2},8);
            ok(pair.First is{Need:2,Debited:3}&&pair.Then is{Need:8,Debited:46,Status:MB.Outcome.Pass},"同一笔钱不能同时买东西和刷货");
            ok(MB.Pair(black with{Used=0,Series=null,Cash=8,Bank=49,Reserve=2},8).Then is
               {Need:8,Debited:46,Balance:0,Left:2,Final:2},"两笔顺延，从第三锭计价，保住随身预留");
            ok(MB.Cup(48)==63&&MB.Cup(44)==56&&MB.Cup(40)==56&&MB.Cup(37)==49&&MB.Cup(34)==42&&MB.Cup(null)==null,
               "金酒逐笔跨档，不把余额当攻速");
        }
        string Report(string name)=>EvidenceText("筹款 · "+name);
        void Number(string name,int price){
            click("筹款 · "+name);
            foreach(char c in price.ToString())click("筹款 · "+c);
            click("筹款 · 确认");
        }
        click("商店 · 筹款");
        shot("fund-start",1366,768);
        ok(Report("额度").Contains("有取款入口")&&Report("刷新").Contains("核对剩余"),"首次不猜次数和存款");
        Number("存款",396);fundSelect["已取"](0);fundSelect["可刷"](Catalog.Sui?2:LunchCoach.Black?4:1);
        if(Catalog.Sui){
            if(frame.Estimate?.GardenTier!=0)click("筹款 · 常规票");
            Number("本次票价",2);Number("手里票券",1);
        }
        if(LunchCoach.Black)Number("本次锭价",8);
        Number("现有希望",4);Number("要留合计",7);
        ok(Report("后手").Contains("还差 3")&&Report("希望 玻璃小鸟").Contains("补足原缺口 3"),"玻璃小鸟只计候选收益");
        ok(Report("缺口选项").Contains("玻璃小鸟")&&Report("缺口选项").Contains("还差 6 锭"),"保住预留，不把相互排斥两项同时推");
        shot("fund-shop",1600,900);
        ok(Report("额度").Contains("最多再取 12")&&Report("刷新").Contains(Catalog.Sui?"票券不足":LunchCoach.Black?"8 锭":"免费"),"按主题报价 "+Report("刷新"));
        if(Catalog.Sui){
            click("筹款 · 加价票");ok(frame.Estimate?.Charge==null,"切难度清上次报价");
            Number("本次票价",2);Number("手里票券",58);
            ok(Report("刷新").Contains("不符"),"高难第二刷不能沿用普通价");
            Number("本次票价",3);
            ok(Report("刷新").Contains("55 票"),"实价高难第二刷按 3 票算");
            shot("fund-surcharge",1366,768);
            click("筹款 · 加价票");Number("本次票价",3);
            ok(Report("刷新").Contains("难度"),"撤回难度时再核实");
        }
        if(Catalog.Sami){
            fundSelect["憧憬"](1);click("筹款 · 实收");
            ok(Report("额度").Contains("实收共 24")&&Report("希望 玻璃小鸟").Contains("希望 +4"),"核对实收才允许两锭");
            fundSelect["憧憬"](2);
            ok(!frame.Estimate!.Value.DoubleDraw&&Report("希望 玻璃小鸟").Contains("希望 +8"),"协语改变后重核实收");
            click("筹款 · 实收");shot("fund-double",1600,900);fundSelect["憧憬"](0);
        }
        Number("要留合计",10);ok(Report("希望 玻璃小鸟").Contains("6 → 2"),"补不足时不写够用");
        if(Catalog.Sarkaz){fundSelect["固化"](3);ok(!frame.Estimate!.Value.Verified,"固化切换必须重核已取数");fundSelect["已取"](1);
            ok(Report("额度").Contains("再取 19"),"确认固化后不重置已取");}
        if(LunchCoach.Black){fundSelect["已取"](5);click("筹款 · 回店");
            ok(Report("额度").Contains("再取 7")&&Report("额度").Contains("下一锭扣 1"),"已确认回店价格和原额度");
            fundSelect["回店已取"](2);
            ok(Report("额度").Contains("再取 7")&&Report("额度").Contains("下一锭扣 3"),"已取五中回店取二，第三笔扣三");
        }
        shot("fund-small",990,600);
        var sample=frame.Estimate;
        click("筹款 · 返回");click("商店 · 筹款");
        ok(frame.Estimate==sample,"同一货架内保存试算");
        click("筹款 · 清空");ok(frame.Estimate!.Value is {Bank:null,Used:null,RollsLeft:null,On:false},"清除不写档");
        Number("存款",25);fundSelect["已取"](0);
        click("筹款 · 返回");
        ok(ReferenceEquals(frame,hudMarket)&&frame.Quote==frame.Panel&&orig==JsonSerializer.Serialize(run),"预览不提交、不记购买、不改余额");
    }
}
