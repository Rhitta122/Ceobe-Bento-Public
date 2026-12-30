using System.Windows.Automation;
using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
using Budget=Bento.Strategy.ChainBudget;
using Price=Bento.Strategy.ChainBudget.Cost;
using Decision=Tide.LunchCoach.ChainAction;
using Duty=Tide.LunchCoach.Duty;

namespace Tide;
public sealed partial class Shell
{
    static void VerifyFrontier(Action<bool,string> check)
    {
        var opts=new (int cost,int hope,int roles)[]{(0,0,0),(3,0,1),(0,2,1),(2,1,2),(4,0,2),(1,2,4),(0,4,7),(6,1,7)};
        var pools=new[]{opts,opts[1..5],opts[3..],opts[..^2],opts[..0],opts.Where((z,i)=>i%2==0).ToArray()};
        int tests=0;bool match=true;
        for(int has=0;has<8;has++)for(int want=0;want<8;want++)foreach(var alt in pools){
            var worlds=new[]{opts,alt};
            var cases=worlds.Select((p,j)=>new Budget.Branch("分支"+j,(has&want)==want?
                new Budget.Answer[]{new("已齐",default(Price))}:p.Where(t=>((t.roles|has)&want)==want)
                    .Select((t,i)=>new Budget.Answer("补"+i,new Price(t.cost,t.hope,0))).ToArray())).ToArray();
            var needs=Budget.Backwards(cases);
            for(int coins=0;coins<=7;coins++)for(int hope=0;hope<=5;hope++){
                bool expected=(has&want)==want||worlds.All(x=>x.Any(t=>t.cost<=coins&&t.hope<=hope&&((t.roles|has)&want)==want));
                match&=expected==needs.Any(p=>coins>=p.Need.Coins&&hope>=p.Need.Hope);tests++;
            }
        }
        check(match&&tests==18432,"384 组分支的 18432 个余额点逐一比对");
        var roads=new Budget.Road[]{new("付费",new Price(50,0,2)),new("探索",new Price(0,0,4))};
        Budget.Branch Later(string name,Price? cost)=>new(name,cost==null?Array.Empty<Budget.Answer>():new[]{new Budget.Answer("已核",cost)});
        var stay=Later("留队",default(Price));
        var unresolved=new Budget.Opening("不明",default(Price),new[]{stay},false);
        var longTerm=new Budget.Opening("长期",new Price(8,3,0),new[]{stay,stay});
        int n=0;
        foreach(bool hasReply in new[]{false,true}){
            var hire=new Budget.Opening("临时",new Price(2,0,0),new[]{Later("原队",hasReply?new Price(6,0,0):null),Later("缺席",new Price(0,3,0))});
            foreach(int g in new[]{54,56,61,62,80})foreach(int h in new[]{2,4,5})foreach(int ap in new[]{2,3,5}){
                var outcome=Budget.Solve(new Price(g,h,ap),new Price(4,2,1),new[]{hire,longTerm,unresolved},roads);
                var actual=outcome.Choices.Select(y=>y.Opening+y.Route).ToHashSet();
                var truth=new HashSet<string>();
                foreach(var road in roads){
                    var fare=road.Fare!.Value;
                    if(ap-1<fare.Actions||g-fare.Coins-4<8||h-2<3)continue;
                    truth.Add("长期"+road.Label);
                    if(hasReply)truth.Add("临时"+road.Label);
                }
                match&=truth.SetEquals(actual);n++;
            }
        }
        check(match&&n==90,"90 个路径与换人组合，分支无解不推荐应急");
        var options=new[]{new Budget.Answer("一",new Price(4,0,0)),new Budget.Answer("二",new Price(0,2,0)),
            new Budget.Answer("禁用",new Price(0,0,0),false),new Budget.Answer("贵",new Price(5,2,0)),new Budget.Answer("待核",null)};
        var table=Budget.Backwards(new[]{new Budget.Branch("先核",options),Later("再核",new Price(2,1,1))});
        check(table.Length==2&&table.Select(t=>t.Need).ToHashSet().SetEquals(new Price[]{new(4,1,1),new(2,2,1)}),
            "按分支分别取高，保留不可直接换算的两组货币");
        check(!Budget.Backwards(Array.Empty<Budget.Branch>()).Any()&&!Budget.Backwards(new[]{new Budget.Branch("未核",options,false)}).Any(),
            "分支为空和缺证都不计");
        check(Budget.Solve(null,new Price(),new[]{longTerm},roads).Choices.Length==0&&
            Budget.Solve(new Price(90,9,10),default(Price),new[]{longTerm},new Budget.Road[]{new("成本不明",null)}).Choices.Length==0,
            "路径或余额未知不建议支出");
        var dual=new Budget.Person("双职",Role.Heal|Role.Block);
        check(!Budget.Match(new[]{dual},new[]{Role.Heal,Role.Block}).Full&&
            Budget.Match(new[]{dual,new Budget.Person("单职",Role.Heal)},new[]{Role.Heal,Role.Block}).Full,"双职同一时刻只占一位，可重排分工");
        check(!Budget.Match(new[]{dual},new[]{Role.Heal,Role.Heal}).Full,"一名治疗不能填两个治疗位");
        bool refused=false;
        try{Budget.Match(new[]{dual,dual},new[]{Role.Heal});}catch(ArgumentException){refused=true;}
        check(refused,"相同身份不可重复上场");
        Budget.Cash prior=new(12,242,22,8),after=new(27,242,7,7);
        check(prior.Available(4)==8&&after.Available(4)==23&&prior.Sale(after,15,true),"单件已到账，金额和件数三项一致");
        check(!prior.Sale(after,15,false)&&!prior.Sale(after with{Appraisal=null},15,true)&&!prior.Sale(after with{Components=8},15,true)
            &&!prior.Sale(after with{Pocket=26},15,true)&&!(prior with{Pocket=null}).Available(0).HasValue,"报价或不一致回执不入账");
        Budget.Cash fullBox=new(1,242,48,8),soldVine=new(17,242,16,7);
        check(fullBox.Sale(soldVine,16,true,32)&&fullBox.Sale(new(3,242,44,7),2,true,4),
            "半价卖出板藤或单株恋心草，实际到账与单件估价分别核对");
        check(!fullBox.Sale(soldVine,16,true)&&!fullBox.Sale(soldVine,16,false,32)&&
            !fullBox.Sale(soldVine,16,true,31)&&!fullBox.Sale(soldVine with{Appraisal=17},16,true,31)&&
            !fullBox.Sale(soldVine with{Appraisal=28},16,true,20)&&!fullBox.Sale(soldVine with{Appraisal=32},16,true,32),
            "缺半价依据、缺回执、取整歧义、其他折扣或总估价不符均保留原账");
        check(!fullBox.Sale(soldVine with{Pocket=33},16,true,32)&&!fullBox.Sale(soldVine with{Components=6},16,true,32)&&
            !fullBox.Sale(soldVine with{Appraisal=null},16,true,32)&&!fullBox.Sale(soldVine,null,true,32)&&
            !fullBox.Sale(soldVine,0,true,0)&&!prior.Sale(after,15,true,15)&&
            !(fullBox with{Components=1}).Sale(soldVine with{Components=0},16,true,32),
            "半价不能放宽锭差、件数、缺项和输入冲突校验");
        check(new Budget.Cash(12,9000,9999,5).Available(2)==10&&new Budget.Cash(12,null,null,null).Available(2)==10,"投资与零件估值不影响当前余额");
        var state=new Meal.ChainState(5,true,true,false,false,true,false,true,true,false,false,false,50,true);
        int probes=0;
        foreach(int floor in Enumerable.Range(1,6))foreach(int fee in new[]{0,49,50,51})for(int flags=0;flags<512;flags++){
            bool Bit(int i)=>(flags&(1<<i))!=0;
            var candidate=state with{Floor=floor,Price=fee,Second=Bit(0),Alpha=Bit(1),Beta=Bit(2),Marked=Bit(3),Locked=Bit(4),
                Pay=Bit(5),Conflict=Bit(6),Other=Bit(7),Third=Bit(8)};
            bool wanted=floor==5&&fee==50&&(flags&249)==33&&(flags&6) is 2 or 4;
            match&=candidate.Fee==(wanted?50:0);probes++;
        }
        check(match&&probes==12288,"12288 个定位费反例含单盘、双盘、标记、报价、互斥与锁战");
    }

    static void PreparePair(Run save){
        save.Done=false;save.Team=new();save.Roster=new();save.Elite=new();save.Steps=new();save.Lunch=null;
        save.Ending=null;save.Bag=new();save.StageId="";save.CoachTicket="";
        save.HudStats=new(){{"希望","5/12"},{"目标生命值","11/12"},{"行动力","3"}};
        save.BossGoal="";save.Floor=5;save.Difficulty=15;save.GoldOverride=62;
        save.Bag.Add(new("沙盘α","收藏品"));save.Bag.Add(new("怦然信标","收藏品"));
        EndingRoute.Set(save,new[]{2,3});
        foreach(var n in new[]{"芬","米格鲁","安赛尔","芙蓉","克洛丝","史都华德","玛恩纳","苏苏洛","砾"})
            Meal.AddMember(save,n,n=="玛恩纳"?2:1);
        save.Team=save.Roster.Take(7).ToList();
        var cfg=Meal.Edit(save);cfg.Capacity=8;cfg.ReserveGold=4;cfg.ReserveHope=2;cfg.Target="ro6_b_5";
        Meal.MarkDuty(save,"安赛尔",Duty.Last);Meal.MarkDuty(save,"苏苏洛",Duty.Checked);
    }
    static void ChainLogic(Action<bool,string> check)
    {
        VerifyFrontier(check);
        Run t=new(){Id=78};PreparePair(t);
        var s=Meal.Read(t);
        check(Meal.Chain(t) is{Pair:true,Alpha:true,Beacon:true,Discs:1,Fee:0}&&Meal.Purse(t).Spendable==58,"单盘五层未选时保持手动预留");
        check(!Meal.RouteChoice(t,Decision.Pay)&&!Meal.Chain(t).Pay,"未出现报价不让选择定位");
        Meal.RouteChoice(t,Decision.Quote);check(Meal.GoldReserve(t)==4,"已见报价不等于预留");
        Meal.RouteChoice(t,Decision.Pay);
        check(Meal.GoldReserve(t)==54&&Meal.Purse(t).Spendable==8&&Meal.Gold(t)==62&&s.ReserveGold==4,"原余额、手动预留、额外定位分账");
        var snapshot=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(t))!;
        check(Meal.MarkerReserve(snapshot)==50,"读回同层同位置的确认记录");
        snapshot.Id++;check(Meal.MarkerReserve(snapshot)==0,"新局不继承定位费");
        t.Bag.Add(new("沙盘β","收藏品"));
        check(Meal.Chain(t).DeployTax==5&&Meal.GoldReserve(t)==4&&!Meal.RouteChoice(t,Decision.Quote),"双盘自动释放额外定位费，不动手填预留");
        Meal.DropOldOffer(t);t.Bag.RemoveAt(t.Bag.Count-1);
        check(Meal.Chain(t).Price==null&&Meal.MarkerReserve(t)==0,"双盘之后更正为单盘，须重新确认报价");
        Meal.RouteChoice(t,Decision.Quote);Meal.RouteChoice(t,Decision.Pay);
        t.Bag.Add(new("谒日之祈","收藏品"));
        check(!Meal.Chain(t).Pair&&Meal.MarkerReserve(t)==0&&Meal.Chain(t).Guide().Any(x=>x.Contains("冲突")),"救助路线冲突自动停步");
        t.Bag.RemoveAt(t.Bag.Count-1);
        EndingRoute.Set(t,new[]{3});
        check(Meal.GoldReserve(t)==4,"切目标释放定位");
        EndingRoute.Set(t,new[]{2,3});
        check(Meal.MarkerReserve(t)==0,"切回目标不复用旧报价");
        var board=new Board{floor=5,ok=true,source="测试",template="test-local",nodes=new(){
            new(){type="空节点",row=0,col=0,x=.1,y=.3,current=true},new(){type="命运所指",row=0,col=1,x=.5,y=.3},
            new(){type="险路尽头",row=0,col=2,x=.8,y=.3},new(){type="空节点",row=1,col=0,x=.1,y=.8}},
            edges=new(){new[]{0,1},new[]{1,2},new[]{0,3}}};
        t.Take(board);Meal.RouteChoice(t,Decision.Quote);Meal.RouteChoice(t,Decision.Pay);
        var signal=Meal.Horizon(t,Meal.Diagnose(t,Meal.Target(t)),new[]{new SquadHorizon.Stop("1","商店",SquadHorizon.Kind.Shop)});
        check(signal.Steps[0].Advice.Contains("8 锭")&&signal.Steps[0].Advice.Contains("54 锭"),"三步建议读取同一笔定位预留");
        check(Meal.Snapshot(t,board,0).Scenario?.Reserve==54,"路线规划复用定位费");
        Meal.RouteChoice(t,Decision.Mark);
        check(Meal.GoldReserve(t)==4&&Meal.VerifyFirst(t)&&Meal.Gold(t)==null,"确认标记后只释放额外预留并要求核实实付");
        Meal.RouteChoice(t,Decision.Lock);
        check(Meal.ChainLocked(t)&&Meal.Snapshot(t,board,0).Scenario==null&&Meal.Compare(t,Meal.Diagnose(t,null),"斑点=0").Options.Length==0,
            "锁战不再派生路线、购物或招募");
        var hop=Meal.Horizon(t,Meal.Diagnose(t,null),new[]{new SquadHorizon.Stop("1","商店",SquadHorizon.Kind.Shop)});
        check(hop.Steps.Length==1&&hop.Steps[0].Advice.Contains("锁入战斗"),"三步建议锁战停止补买");
        var next=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(board))!;next.floor=6;
        t.Take(next);
        check(Meal.NeedsFloorRead(t)&&Meal.VerifyFirst(t)&&!Meal.ChainLocked(t)&&Meal.Gold(t)==null&&Meal.Hope(t)==null&&
            Meal.Snapshot(t,next,0).Scenario==null,"转层不能沿用上层行动值、报价或余额");
        Meal.Balance(t,"源石锭","7");Meal.Balance(t,"希望","1");Meal.Balance(t,"行动力","4");
        check(!Meal.VerifyFirst(t)&&Meal.Read(t).BalanceFloor==6&&Meal.Gold(t)==7&&Meal.Hope(t)==1&&Meal.Stat(t,"行动力")==4,
            "转层重新核对后才恢复");
        PreparePair(t);t.Floor=3;t.Bag.RemoveAt(1);
        EndingRoute.Mark(t,EndingBook.All[2],0,t.Floor);
        check(Meal.Chain(t).Sent&&!Meal.Chain(t).Beacon&&Meal.Chain(t).Guide().Any(z=>z.Contains("不提前计入"))&&Meal.Hope(t)==5,
            "树源派遣与归队信标分开，不预支希望");
        PreparePair(t);
        var local=new ChainSheet{ReserveAP=1,Known=true};
        var entry=ChainSheet.Choices(t,"",Meal.Voucher.Normal,3);
        foreach(var n in t.Team)local.Selected[n]=new(n=="玛恩纳"?3:1,true);
        local.Ways[0]=new("主线",new Price(0,0,2));
        var item=local.Forecast(t,entry);
        check(item.Now.Full&&!item.Later.Full&&item.Later.Gaps.SequenceEqual(new[]{Role.Heal})&&item.Plans.Choices.Length==0,
            "确认应急人员不能补后场第二治疗");
        local.Patches.Add(new("苏苏洛",1,false,1,"",new Price(6,0,0),true));
        item=local.Forecast(t,entry);
        check(item.Plans.Choices.Length==1&&item.Plans.Choices[0].Hold==new Price(10,2,1),"后备有实际条件与代价才计后战");
        local.Split=true;local.Missing="玛恩纳";
        check(!local.Forecast(t,entry).Plans.Choices.Any(),"任一后战分支缺人都不可承诺");
        local.Patches.Add(new("苏苏洛",1,false,2,"",new Price(0,3,0),true));
        item=local.Forecast(t,entry);
        check(item.Plans.Choices.Single().Hold==new Price(10,5,1),"各分支不同时发生，留足两种货币");
        Meal.Edit(t).Out.Add("苏苏洛");
        check(!local.Forecast(t,entry).Plans.Choices.Any(),"后备已暂离，旧试算不可挪用");
        Meal.Edit(t).Out.Clear();Meal.MarkDuty(t,"米格鲁",Duty.Blocked);
        check(!local.Forecast(t,entry).Plans.Choices.Any(),"本战限制不算已补齐");
        var rental=new ChainSheet.Entry("夜莺",2,true,2,false);
        check(!ChainSheet.Fits(rental,new("夜莺",2,true,0,"",new Price(2,0,0),true))&&
              !ChainSheet.Fits(rental,new("夜莺",2,false,1,"",new Price(2,0,0),true))&&
              !ChainSheet.Fits(rental,new("夜莺",2,false,0,"",new Price(0,0,0),true)),
              "应急报价不能留队、预借或换价");
    }

    void CheckChain(Action<bool,string> check,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException("只允许隔离示例");
        if(Meal.Black){ChainLogic(check);PreparePair(run);}
        MainRoute();OpenLunch(false);
        void Draw(string key,int w=1366,int h=768)=>page(key,w,h);
        var root=(FrameworkElement)Content;
        void Layout(){
            root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();
        }
        IEnumerable<T> Elements<T>()where T:DependencyObject=>ThemeElements<T>(root);
        bool Label(string key){Layout();return Elements<TextBlock>().Any(t=>t.Text.Contains(key));}
        void Enter(string key,string value){
            Layout();var box=Elements<TextBox>().First(t=>AutomationProperties.GetName(t)=="连打 · 输入 "+key);
            box.Text=value;
        }
        void Hit(string id)=>tap("连打 · "+id);
        Draw("access",950,580);
        bool menu=Elements<Button>().Any(q=>AutomationProperties.GetName(q)=="参谋 · 连打");
        check(menu==Meal.Black,"只在黑流显示连打入口");
        if(!Meal.Black){check(Meal.MarkerReserve(run)==0&&!Meal.ChainLocked(run),"无跨主题定位或锁战");return;}
        tap("参谋 · 连打");Draw("clues");Draw("clues-small",950,580);
        check(lunchTab==7&&Label("沙盘 α"),"黑流连打入口可达");
        Hit("报价");check(Meal.MarkerReserve(run)==0,"点击已见不自动付款");
        Hit("定位");Draw("marker");Draw("marker-150",1280,720);
        check(Label("另留手填")||Label("预留 54")||Label("留 54"),"定位手动预留总计可见");
        check(Meal.GoldReserve(run)==54&&run.GoldOverride==62,"定位只预留不扣款");
        Hit("定位");check(Meal.GoldReserve(run)==4&&Meal.Read(run).ReserveGold==4,"撤销定位不动手填");
        Hit("定位");Hit("削弱");
        check(Meal.Chain(run).Untuned&&!EndingRoute.Pending(run,6,false).Any(q=>q.Key=="3.2"),"无削弱不建议调谐");
        Hit("削弱");check(EndingRoute.Pending(run,6,false).Any(q=>q.Key=="3.2"),"可选削弱可恢复");
        string origin=JsonSerializer.Serialize(run);
        Hit("看两战");
        foreach(var n in run.Team.ToArray()){
            Hit("技能 "+n+" "+(n=="玛恩纳"?3:1));
            if(n!="安赛尔")Hit("留队 "+n);
        }
        Draw("crew");Draw("crew-small",950,580);
        check(Label("已核 7 人")&&Label("留队 6 人"),"编队区分当前与后战");
        Hit("去预算");Enter("保留","1");Hit("留行动");
        Enter("主线锭","0");Enter("主线希望","0");Enter("主线行动","2");Hit("主线");Hit("原队");
        check(Label("后战有未核分支"),"临时人员离开时先核对后备");
        Hit("时点 1");Hit("人选 苏苏洛");Hit("替补技能 1");
        Enter("换锭","6");Enter("换希望","0");Enter("换行动","0");Hit("加选项");
        check(Label("可比较 1 组"),"已确认后战替补和实价");
        Hit("分支");Hit("缺席 玛恩纳");check(Label("核对后再决定"),"第二分支也必须有解");
        Hit("时点 2");Hit("人选 苏苏洛");Hit("替补技能 1");
        Enter("换锭","0");Enter("换希望","3");Enter("换行动","0");Hit("加选项");
        Draw("budget");Draw("budget-small",950,580);
        check(Label("可比较 1 组")&&Label("10 锭  /  5 希望  /  1 行动")&&Label("2 锭  /  0 希望  /  0 行动"),
            "页面分支预算保留 50 定位、4 手动与两种后备费用");
        Enter("主线锭","9");check(!Label("可比较 1 组")&&blackDesk.Ways[0]==null,"改价立刻撤回旧建议");
        Hit("主线");check(Label("少 7 锭"),"不足时显示准确缺口");
        check(JsonSerializer.Serialize(run)==origin,"预算试算未改变阵容、结局或余额");
        Hit("页0");Hit("准备锁战");Hit("锁战");Draw("locked");
        tap("参谋 · 招募");
        check(Label("停止补买"),"锁战时招募入口不再推销");
        Hit("核对锁战");Hit("锁战");
        check(!Meal.ChainLocked(run)&&Meal.MarkerReserve(run)==0&&Meal.Read(run).ReserveGold==4,"锁战可纠正且不恢复过期报价");
        Hit("页3");Enter("投资","242");Enter("原估价","22");Enter("原件","8");
        Enter("出价","15");Enter("新锭","77");Enter("新估价","7");Enter("新件","7");
        Hit("算交易");check(!Label("确认新余额")&&Meal.Gold(run)==62,"孤立价格和估价不改写余额");
        Enter("半价原估","x");Hit("回执");
        check(!Label("确认新余额")&&Meal.Gold(run)==62,"半价栏误填不能悄悄退到等价核账");
        Enter("半价原估","");
        Hit("回执");Draw("sale");
        check(Label("确认新余额 77")&&Meal.Gold(run)==62,"已见回执还需主动确认余额");
        Hit("确认到账");check(Meal.Gold(run)==77&&Meal.Hope(run)==5&&run.Bag.Count==2,"实际到账后只改随身锭，没收走零件");
        Hit("页3");Enter("原估价","48");Enter("原件","8");Enter("出价","16");
        Enter("新锭","93");Enter("新估价","16");Enter("新件","7");Hit("回执");
        check(!Label("确认新余额")&&Meal.Gold(run)==77,"未核单件原估价不能反推出半价");
        Enter("半价原估","32");Hit("算交易");
        check(!Label("确认新余额")&&Meal.Gold(run)==77,"补填半价原估价后须重新确认回执");
        Hit("回执");Draw("sale-half",950,580);
        check(Label("确认新余额 93")&&Label("估价减少 32，随身锭增加 16")&&Meal.Gold(run)==77,"半价原估与到账分列，确认前不动余额");
        Enter("半价原估","31");Hit("回执");
        check(!Label("确认新余额")&&Meal.Gold(run)==77,"改成与报价不符的单件估价后撤回旧确认");
        Enter("半价原估","32");Hit("回执");Hit("确认到账");
        check(Meal.Gold(run)==93&&Meal.Hope(run)==5&&run.Bag.Count==2,"核实半价回执后只加实收，保留希望与手记");
        Hit("页0");Hit("报价");Hit("定位");Hit("标记");Draw("marked");
        check(Meal.MarkerReserve(run)==0&&Meal.VerifyFirst(run)&&Meal.Gold(run)==null,"已标记后重核实付");
        Hit("资源");check(lunchTab==3&&Label("核对后再保存"),"手动核实入口");
        tap("参谋 · 返回地图");Demo();TogglePanel("地图");OpenLunch(true);tap("参谋 · 连打");Draw("hud",1600,900);
        check(previewHud&&mode=="参谋"&&lunchTab==7&&target==null&&!floating,"浮栏可达，不连接真实游戏");
    }
}
