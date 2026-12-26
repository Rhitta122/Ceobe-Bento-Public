// Internal off-screen checks only. Does not access the user's profile.
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using HT=Bento.Strategy.HopeBudget;
using HM=Bento.Strategy.HopeBudget.Horizon;
using HI=Bento.Strategy.HopeBudget.Intent;
using HBMark=Bento.Strategy.HopeBudget.Pick;
namespace Tide;

public sealed partial class Shell
{
    Action<int>? testLater,testGrowth,testSetFocus;
    HBMark[] testChoices=Array.Empty<HBMark>();
    readonly Dictionary<string,Action<int>> testOld=new();
    void CheckHope(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap,Func<string,bool> has)
    {
        if(!example||!testing)throw new InvalidOperationException();
        HT.Aim goal=new(HM.Together,7);
        if(Catalog.Sami){
            int count=0;
            foreach(int h in Enumerable.Range(0,31))
            foreach(int f in Enumerable.Range(0,13))
            foreach(int q in Enumerable.Range(0,13))
            foreach(int g in Enumerable.Range(0,13))
            foreach(int plus in new[]{0,1,3,7,12})
            foreach(var type in new[]{HM.Together,HM.Separate}){
                var mode=g==0&&plus==0?new():new HT.Aim(type,g,plus);
                var a=HT.Account(h,f,q,mode)!.Value;
                int need=type==HM.Separate?g+plus+f:Math.Max(f,g+plus);
                if(a.Allowed!=(q==0||h>=q+f)||a.Left!=h-q||a.Short!=Math.Max(0,need-h+q)||
                    a.ExtraShort<0||a.ExtraShort>q||a.WasShort!=Math.Max(0,need-h))throw new InvalidOperationException("账目不符");
                count++;
            }
            var person=new HBMark("麒麟R夜刀","首招",7,HT.Portion.Recruit);
            var book=new HT.Aim(HM.Together,7,3,person);
            var settle=HT.Redeem(10,0,book,person);
            ok(settle is {Cash.Left:3,Cash.Short:0,StillNeed:3},"招募目标本人7，保留3进阶");
            ok(HT.Redeem(10,4,book,person) is {Cash.Allowed:false},"本人也不能自动解除硬预留");
            ok(HT.Redeem(10,2,book with{Mode=HM.Separate},person) is {Cash.Floor:5,Cash.Short:2},"本人也只抵计划单项");
            ok(HT.Redeem(10,0,book,person with{Price=5})==null&&
               HT.Redeem(10,0,book,person with{Name="夜刀"})==null&&
               HT.Redeem(10,0,book,person with{Action="进阶"})==null,"异价、截断名和异动作不能代抵");
            var up=new HBMark("维什戴尔","进阶",0,HT.Portion.Advance);
            ok(HT.Redeem(4,0,new(HM.Together,0,3,up),up) is {Additional:-3,Cash.Left:4,StillNeed:0},"强化训练免进阶，不预扣也不加三点");
            ok(HT.Redeem(2,0,new(HM.Together,0,0,up),up)==null&&
                HT.Redeem(2,0,new(HM.Together,3,0,up),up)==null,"不替未设目标或另一项抵扣");
            int settleCases=0;
            foreach(var part in Enum.GetValues<HT.Portion>())foreach(int ask in new[]{0,1,2,3,4,5,6,7,8,10,12})
            foreach(int advance in new[]{0,1,2,3,5,7})foreach(int have in Enumerable.Range(0,23))
            foreach(int hard in new[]{0,1,2,7,12})foreach(int fee in new[]{0,1,2,3,5,7,10,12})
            foreach(bool plus in new[]{false,true}){
                var tag=person with{Leg=part,Price=fee};
                var planned=new HT.Aim(plus?HM.Separate:HM.Together,ask,advance,tag);
                var check=HT.Redeem(have,hard,planned,tag);
                bool present=(part==HT.Portion.Advance||ask>0)&&(part==HT.Portion.Recruit||advance>0);
                int keep=part==HT.Portion.Recruit?advance:part==HT.Portion.Advance?ask:0;
                int cover=plus?keep+hard:Math.Max(keep,hard);
                if(present!=check.HasValue||check is {} cost&&(cost.StillNeed!=keep||cost.Cash.Left!=have-fee||
                    cost.Cash.Allowed!=(fee==0||have>=hard+fee)||cost.Cash.Floor!=cover||cost.Cash.Short!=Math.Max(0,cover+fee-have)||
                    cost.Additional!=fee-ask-advance+keep))throw new InvalidOperationException("抵扣试算不符");
                settleCases++;
            }
            ok(settleCases==364320,"逐笔实价与预留复算 "+settleCases);
            ok(count==681070,"希望 / 预留 / 后手 / 进阶 / 是否重合 "+count+" 组");
            ok(HT.Account(null,0,0,goal)==null&&HT.Account(9,-1,0,goal)==null&&HT.Account(9,0,-1,goal)==null&&
               HT.Account(9,0,null,goal)==null&&HT.Account(9,0,7,new(HM.Last,1))==null&&HT.Account(9,0,7,new(HM.Separate,13))==null,
               "未知、矛盾及负数拒绝试算");
            ok(HT.Account(9,0,3,goal) is {Short:1} && HT.Account(9,0,1,goal) is {Short:0}&&HT.Account(9,0,0,goal) is {Short:0},
               "9 希望，付 3 后差 1，付 1 和不花都够留 7");
            ok(HT.Account(6,2,3,new(HM.Separate,7,3)) is {WasShort:6,Short:9,ExtraShort:3},
               "本已不够，报价只加增量缺口");
        }
        var fit=new Roster(new[]{new Need(Role.Air,42),new Need(Role.Heal,38),new Need(Role.Area,25)},
            Array.Empty<Member>(),9,0,3);
        HT.Option Make(string name,int price,Role steady,Role maybe=Role.None,bool eligible=true){
            var review=fit.Evaluate(new Bid(new(name,new[]{new Ability(1,steady,maybe)}),price,eligible),out var after);
            return new(name,review,after,true,false);
        }
        HT.Reading Read(HT.Option[] roster,bool danger=false,bool known=true,bool later=false,bool target=false)
            =>HT.Read(fit,9,0,later?new(HM.Last):goal,roster,known,danger,target);
        var expensive=Make("精确",3,Role.Air);
        var free=Make("低价",0,Role.Air);
        var no=Make("条件",0,Role.None,Role.Air);
        var medicine=Make("奶",5,Role.Heal);
        var dual=Make("双用",3,Role.Air|Role.Area);
        ok(Read(new[]{expensive,free}) is {What:HI.Bridge,Alternative.Name:"低价",Other.Left:9},"当前同职责可过渡");
        ok(Read(new[]{expensive,no}).What==HI.Hold,"条件对空没有替代稳定对空");
        var partial=Read(new[]{dual,free});
        ok(partial.What==HI.Hold&&partial.Partial?.Name=="低价"&&partial.Foregone.SequenceEqual(new[]{Role.Area}),"单岗不能等同双岗，也要说明便宜替补少了什么");
        ok(Read(new[]{expensive},target:true).What==HI.Trade,"有关键目标时暴露取舍");
        ok(HT.Read(fit,9,0,new(HM.BeforeReset),new[]{expensive},true,false,false).What==HI.Use,"只在主动确认清空时放开后手");
        ok(HT.Account(9,7,3,new(HM.BeforeReset)) is {Allowed:false},"即将清空也保住手动硬预留");
        ok(Read(new[]{expensive},later:true).What==HI.Use,"仅明示末券解除假设目标");
        ok(Read(new[]{free}).What==HI.Free,"零价仍耗掉本张券");
        ok(Read(new[]{medicine},danger:true).What==HI.Trade,"生命危急要权衡花费");
        ok(Read(new[]{medicine}).What==HI.Hold,"相同角色费用，能扛则留");
        ok(Read(new[]{medicine with{Risk=true}}).What==HI.Verify,"失去生存线先查风险");
        ok(Read(new[]{expensive,free with {Exact=false}}).What==HI.Verify,"估价不作为低费替代");
        ok(Read(new[]{expensive},known:false).What==HI.Verify,"未确认阵容不报首选");
        ok(Read(new[]{free,free}).What==HI.Verify,"重复报价拒绝");
        ok(Read(new[]{expensive,Make("禁",0,Role.Air,eligible:false)}).What==HI.Hold,"无资格报价不作替代");
        ok(Read(new[]{expensive,Make("低",2,Role.Air)}).What==HI.Bridge,"花两点恰好够留");
        ok(Read(new[]{medicine,Make("低",3,Role.Heal)}).What==HI.Hold,"过渡本身仍超支");
        ok(Read(new[]{expensive with{Quote=expensive.Quote with{Left=7}}}).What==HI.Verify,"余额对不上就待核");
        ok(Read(new[]{expensive with{Quote=expensive.Quote with{Limited=true}}}).What==HI.Verify,"有限搜索不报确定推荐");
        ok(Read(new[]{expensive with{Quote=expensive.Quote with{Loses=new[]{Role.Heal}}}}).What==HI.Trade,"原职责丢失要核");
        run.CoachTicket="";run.Difficulty=15;run.Floor=2;
        run.Team.Clear();run.Roster.Clear();run.StageId="";run.BossGoal="";
        Meal.AddMember(run,"芬",1);Meal.AddMember(run,"斑点",1);
        var s=Meal.Edit(run);s.TeamOnly=false;s.Target="";s.ReserveHope=2;
        Meal.Balance(run,"希望","9/12");Meal.Balance(run,"目标生命值","8/8");
        if(Meal.Black)Meal.Balance(run,"行动力","4");
        MainRoute();tap("本局参谋");lunchQuote="白金=3 克洛丝=0 蓝毒=3 能天使=7";
        var before=JsonSerializer.Serialize(run);
        tap("参谋 · 招募");tap("参谋 · 比较券面");
        ok(has("留希望 · 后手")&&has("留希望 · 进阶")&&has("留希望 · 末券"),"本局参谋有试算入口");
        ok(EvidenceText("留希望 · 门槛").Contains("希望 9"),"试算取当前希望");
        levelRun=run;levelFloor=run.Floor;levelAt=Environment.TickCount64;lastMeter=new CommandForecast.Meter(2,8,Goal:24);
        testLater!(7);
        ok(EvidenceText("留希望 · 门槛").Contains("合计要留 7"),"预留默认同一笔");
        ok(EvidenceText("留希望 · 门槛").Contains("含手动预留"),"口径明示，默认后手含已有预留");
        page("draft-7",1366,768);
        ok(has("留希望 · 一战"),"战后试算接入本券后手");
        page("after-battle",1366,768);
        tap("留希望 · 一战");ClearLevelReadings();
        testGrowth!(3);
        ok(EvidenceText("留希望 · 门槛").Contains("合计要留 10"),"再考虑进阶");
        ok(has("留希望 · 本券目标")&&testChoices.Any(z=>z.Name=="能天使"&&z.Price==7),"实价可标记本人");
        void Stake(string who,HT.Portion leg){
            int p=Array.FindIndex(testChoices,q=>q.Name==who&&q.Leg==leg);
            if(p<0)throw new Exception("未找到目标 "+who+" / "+string.Join(",",testChoices.Select(x=>x.Name+x.Action)));
            testSetFocus!(p+1);
        }
        Stake("能天使",HT.Portion.Recruit);
        page("current-9",1366,768);
        ok(EvidenceText("留希望 · 建议").Contains("付后余 2")&&EvidenceText("留希望 · 建议").Contains("仍差 1")&&
           EvidenceText("留希望 · 建议").Contains("留 3 给进阶"),"本人招募后只差进阶1");
        ok(EvidenceText("留希望 · 抵扣说明").Contains("原计划就差 1"),"余额原本不足，不虚构新增缺口");
        tap("留希望 · 分开");
        ok(EvidenceText("留希望 · 建议").Contains("仍差 3"),"另加手动预留2");
        Stake("克洛丝",HT.Portion.Recruit);
        ok(EvidenceText("留希望 · 建议").Contains("不花希望")&&EvidenceText("留希望 · 建议").Contains("付后余 9")&&
           EvidenceText("留希望 · 抵扣说明").Contains("仍占"),"零价不自动增加七点");
        testSetFocus!(0);
        ok(EvidenceText("留希望 · 门槛").Contains("合计要留 12"),"分开预算");
        ok(EvidenceText("留希望 · 门槛").Contains("另加手动预留"),"预留分开时明确另加");
        page("draft-12",990,600);
        tap("留希望 · 末券");
        ok(!has("留希望 · 后手")&&EvidenceText("留希望 · 门槛").Contains("手动预留 2"),"末券不计目标且保手动预留");
        page("last",1100,650);
        tap("留希望 · 末券");ok(EvidenceText("留希望 · 门槛").Contains("合计要留 12"),"撤销末券恢复原试算");
        tap("留希望 · 末券");
        tap("参谋 · 路线");tap("参谋 · 招募");
        page("after-return",1152,648);
        ok(has("留希望 · 后手")&&EvidenceText("留希望 · 门槛").Contains("下张券价可试填"),"离开不保留末券和假设 "+EvidenceText("留希望 · 门槛"));
        ok(before==JsonSerializer.Serialize(run),"全程只试算不写记录");
        if(Catalog.Sui){
            var pro=new Run();pro.Difficulty=18;
            ok(Meal.ResetAt(pro)==Meal.Window.Regular,"未选结局不自动释放希望");
            EndingRoute.Set(pro,new[]{2,5});
            ok(Meal.ResetAt(pro)==Meal.Window.FirstBuyInk,"二五连打隐蝶墨优先");
            pro.Bag.Add(new Goods("隐蝶墨","收藏品"));
            ok(Meal.ResetAt(pro)==Meal.Window.Considering,"已换隐蝶墨可选择试算");
            pro.Bag.Add(new Goods("追忆仪","收藏品",used:true));
            ok(Meal.ResetAt(pro)==Meal.Window.Used,"已消耗不二次清空");
            ok(Meal.CompareStored(3,2,10,0,goal) is (1,_)&&Meal.CompareStored(1,0,10,0,goal) is (1,_),"真实先存后用差一，按实价");
            ok(Meal.CompareStored(null,2,10,0,goal).Saving==null&&Meal.CompareStored(3,null,10,0,goal).Saving==null,"不拿估价推断节省");
            ok(Meal.CompareStored(3,6,8,4,goal) is (-3,_)&&Meal.CompareStored(3,6,8,4,goal).Message.Contains("预留"),"重开更贵且挤占手动预留");
            ok(GardenStash.Capacity(pro,1)&&GardenStash.Store(pro,GardenStash.Deck.Cards.First().Id)&&
                Meal.KeepTicket(pro,Meal.Voucher.Normal,partial,goal).Contains("已满"),"满券拒绝替换");
            run.Bag.Clear();run.Ending=null;EndingRoute.Set(run,new[]{5});
            LunchRefresh(false);page("before-ink",1366,768);
            ok(has("留希望 · 点墨")&&Meal.ResetAt(run)==Meal.Window.Considering,"五结局未领才能点墨试算");
            testLater!(7);string prev=JsonSerializer.Serialize(run);tap("留希望 · 点墨");page("ink",990,600);
            ok(!has("留希望 · 末券")&&EvidenceText("留希望 · 门槛").Contains("点墨前")&&
                EvidenceText("留希望 · 清空提醒").Contains("重读余额"),"点墨前不自动扣希望");
            tap("留希望 · 点墨");
            ok(has("留希望 · 后手")&&EvidenceText("留希望 · 门槛").Contains("合计要留 7")&&prev==JsonSerializer.Serialize(run),"撤销点墨恢复且不写档");
            run.Bag.Add(new Goods("追忆仪","收藏品"));LunchRefresh(false);page("after-ink",990,600);
            ok(!has("留希望 · 点墨")&&EvidenceText("留希望 · 清空提醒").Contains("不重复"),"已领后重新按现钱算");
            run.Bag.Clear();run.Ending=null;
            // Replay only the visible offer and current balance. Any fabricated alternatives are separate controls.
            Meal.AddMember(run,"凛御银灰",1);
            lunchKind=Meal.Voucher.Candle;
            Meal.Balance(run,"希望","10/35");
            lunchQuote="凛御银灰=2";LunchRefresh(false);
            page("check-candle",1366,768);
            string raised="进阶 凛御银灰";
            string Trace(){
                var st=Meal.Compare(run,Meal.Diagnose(run,Meal.Target(run)),lunchQuote,lunchKind,lunchSeats);
                return " "+lunchKind+" "+lunchQuote+" "+Meal.Hope(run)+" "+string.Join(",",testOld.Keys)+" / "+st.Hint+
                    " / "+string.Join("+",st.Options.Select(q=>q.Verb+q.Name+"/"+q.Note+"/"+q.Quoted+"/"+q.Result.Bid.Eligible+"/"+q.Result.Bid.CanField+"/"+q.Price+"/"+q.Result.Left+"/"+q.Result.Status));
            }
            ok(has("留希望 · 存前 "+raised)&&!has("留希望 · 存前 招募 凛御银灰"),"已招精一仅比较同人进阶"+Trace());
            var shadow=JsonSerializer.Serialize(run);
            testOld![raised](4);
            ok(EvidenceText("留希望 · 差价 "+raised).Contains("3 → 2，少花 1")&&
                EvidenceText("留希望 · 差价 "+raised).Contains("付后余 8"),"实价3与2差1，仅扣本次希望");
            testLater!(7);testGrowth!(3);
            ok(EvidenceText("留希望 · 差价 "+raised).Contains("后手差 2"),"重算仍是同一张券");
            page("candle-requote",1366,768);
            testOld![raised](0);
            ok(!EvidenceText("留希望 · 差价 "+raised).Contains("→"),"撤销前次实价");
            ok(shadow==JsonSerializer.Serialize(run),"报价不写入希望或藏品");
            lunchQuote="凛御银灰";LunchRefresh(false);page("unknown-price",1100,650);
            ok(!has("留希望 · 存前 "+raised),"存后缺实价不比较");
            lunchQuote="凛御银灰=2 电弧=2";LunchRefresh(false);page("two-price",1200,675);
            ok(has("留希望 · 存前 "+raised)&&has("留希望 · 存前 招募 电弧"),"同券多人按本人和动作绑定"+Trace());
            ok(EvidenceText("留希望 · 建议").Contains("另算，还能用 6")&&EvidenceText("留希望 · 建议").Contains("另需 7–8"),"10 花 2 余 8，独立预留 2 后只有 6 能用");
            testOld!["招募 电弧"](4);UpdateLayout();
            ok(!EvidenceText("留希望 · 差价 "+raised).Contains("→")&&EvidenceText("留希望 · 差价 招募 电弧").Contains("少花 1"),"另一个人不继承前价");
            page("separate",990,600);
            lunchKind=Meal.Voucher.Normal;LunchRefresh(false);page("ordinary",1152,648);
            ok(!has("留希望 · 存前 "+raised),"普通券不套秉烛价");
            lunchKind=Meal.Voucher.Candle;lunchQuote="斑点=0";LunchRefresh(false);page("only",1152,648);
            ok(!has("留希望 · 存前 招募 斑点")&&!has("留希望 · 存前 进阶 斑点"),"仅秉烛不能冒充招募或进阶");
            Meal.Balance(run,"希望","0/35");lunchQuote="克洛丝=0";LunchRefresh(false);page("zero",1152,648);
            ok(has("留希望 · 存前 招募 克洛丝"),"零余额也可对照免费项"+Trace());
            testOld!["招募 克洛丝"](1);UpdateLayout();
            ok(EvidenceText("留希望 · 差价 招募 克洛丝").Contains("相同"),"零价不再套负价");
            Meal.Balance(run,"希望","9/12");lunchKind=Meal.Voucher.Normal;
        }else ok(!has("留希望 · 点墨"),"其他主题不弹点墨");
        if(Meal.Black){
            ok(EvidenceText("留希望 · 存券").Contains("险路小径"),"提醒小径取不出");
            lunchKind=Meal.Voucher.Emergency;lunchQuote="夜烟=3";LunchRefresh(false);
            page("hire",1366,768);ok(!has("留希望 · 末券"),"雇人花锭不动希望");
            lunchKind=Meal.Voucher.Normal;
        }
        // Actual timing patterns, with synthetic context and no guessed prices.
        s.ReserveHope=0;
        Meal.Balance(run,"希望","10/75");
        lunchQuote="麒麟R夜刀=7 水月=7";LunchRefresh(false);
        testLater!(7);testGrowth!(3);
        var keepBefore=JsonSerializer.Serialize(run);
        Stake("麒麟R夜刀",HT.Portion.Recruit);
        ok(EvidenceText("留希望 · 建议").Contains("付后余 3")&&EvidenceText("留希望 · 建议").Contains("留 3 给进阶")&&
           !EvidenceText("留希望 · 建议").Contains("仍差"),"10点留7+3，本人招募够用");
        page("yato",1180,677);
        ok(EvidenceText("留希望 · 排列 麒麟R夜刀").StartsWith("目标 · ")&&!EvidenceText("留希望 · 排列 水月").Contains("目标"),"只有指定干员带目标标示");
        testLater!(5);
        ok(EvidenceText("留希望 · 门槛").Contains("后续想留 5"),"换计划不沿用原人");
        Stake("麒麟R夜刀",HT.Portion.Recruit);
        ok(EvidenceText("留希望 · 建议").Contains("比计划贵 2")&&
           keepBefore==JsonSerializer.Serialize(run),"成本上涨要明示，未动本局");
        lunchQuote="+麒麟R夜刀=5";LunchRefresh(false);
        testLater!(7);testGrowth!(3);
        Stake("麒麟R夜刀",HT.Portion.Recruit);
        ok(EvidenceText("留希望 · 建议").Contains("留 3 给进阶"),"直升默认只抵招募");
        Stake("麒麟R夜刀",HT.Portion.Both);
        ok(EvidenceText("留希望 · 建议").Contains("少花 5")&&EvidenceText("留希望 · 抵扣说明").Contains("同人直升"),"明确同人直升后算两项");
        page("direct",990,600);
        Meal.AddMember(run,"维什戴尔",1);Meal.Balance(run,"希望","4/25");
        lunchQuote="进阶券 维什戴尔";LunchRefresh(false);
        testGrowth!(3);
        Stake("维什戴尔",HT.Portion.Advance);
        ok(EvidenceText("留希望 · 建议").Contains("不花希望")&&EvidenceText("留希望 · 建议").Contains("付后余 4")&&
           !testChoices.Any(c=>c.Leg==HT.Portion.Recruit),"强化训练进阶，未重复算首招或返还");
        page("free-up",1160,665);
        s.ReserveHope=4;lunchQuote="维什戴尔=3";LunchRefresh(false);
        testGrowth!(3);Stake("维什戴尔",HT.Portion.Advance);
        ok(EvidenceText("留希望 · 建议").Contains("不自动解除"),"本人也不能冲破手动预留");
        s.ReserveHope=0;lunchQuote="维什戴尔=7";LunchRefresh(false);
        testGrowth!(3);Stake("维什戴尔",HT.Portion.Advance);
        ok(EvidenceText("留希望 · 建议").Contains("现缺 3"),"支付不足不拿未来收入补");
        s.ReserveHope=2;Meal.Balance(run,"希望","9/12");
        lunchQuote="罗比菈塔=0 凯尔希=7";
        tap("参谋 · 返回地图");Demo();tap("本局参谋");tap("参谋 · 招募");
        page("hud-before",1366,768);ok(has("留希望 · 末券"),"浮栏进入希望试算");
        testLater!(7);
        page("hud-7",1366,768);tap("留希望 · 末券");
        ok(!has("留希望 · 后手"),"浮栏变更试算");
        tap("参谋 · 返回地图");OpenHome();
        MainRoute();tap("本局参谋");tap("参谋 · 招募");
        CheckTicketEffects(ok,page,tap,has);
    }
}
