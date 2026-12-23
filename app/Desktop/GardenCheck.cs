using BG=Tide.BossGuide;
using GS=Tide.GardenStudy;
namespace Tide;
public sealed partial class Shell
{
    internal void GardenCheck(string dir,string[] args){
        string log=Path.Combine(dir,"garden-tests.txt");
        File.WriteAllText(log,"");
        void Check(bool ok,string label){
            if(!ok)throw new InvalidDataException(label);
            File.AppendAllText(log,"通过 "+label+Environment.NewLine);
        }
        if(args.FirstOrDefault()=="--prompt-replay"){ReviewIntervals(dir,true);return;}
        if(args.FirstOrDefault()=="--pace-replay"){ReviewIntervals(dir);return;}
        if(args.FirstOrDefault()=="--opening-replay"){ReviewOpening(dir);return;}
        if(args.FirstOrDefault()=="--light"){CheckLightFrames(args[1],Check);return;}
        if(args.FirstOrDefault()=="--pairs"){
            var pairs=JsonSerializer.Deserialize<Board[][]>(File.ReadAllBytes(args[1]));
            if(pairs==null||pairs.Length==0)throw new InvalidDataException("没有路线可核对");
            for(int idx=0;idx<pairs.Length;idx++){
                var pair=pairs[idx];
                Check(pair.Length==2&&pair.All(b=>b.Garden!=null&&b.Valid())&&
                    GardenFlow.SameView(pair[0],pair[1])&&GardenFlow.SameView(pair[1],pair[0]),$"窗口与原帧路线一致 {idx+1}");
            }
            return;
        }
        if(args.FirstOrDefault()=="--pipe"){
            var surface=GardenInput();
            try{
                var b=StoryVision.Parse(surface,true).GetAwaiter().GetResult();
                File.WriteAllText(Path.Combine(dir,"input.json"),JsonSerializer.Serialize(b));
                int zone=int.Parse(args[1]);
                Check(zone==0?!b.Valid():b.Valid()&&b.floor==zone,"图像管道 "+zone+" 区 "+b.message);
                if(zone>0)Check(b.Garden!=null&&b.MindMap==null&&b.inferred.Count==0,"禁止混入其他主题与猜测连线");
            }finally{StoryVision.Close().GetAwaiter().GetResult();}
            return;
        }
        Stage StageBy(string key)=>Catalog.Stages.Single(s=>s.id==key);
        {
            // BV1EfV86HENc, 26:42; BV1X4Gy61EpU, 38:11. The second screenshot
            // has a completely visible grid despite the original warning.
            const string source="请合上残识菜单";
            var candleFailure=new Board{ok=false,template="sui",message=source};
            var message=StoryVision.ExplainMiss(candleFailure,true);
            Check(message.Contains("烛火未读清")&&!message.Contains("菜单")&&candleFailure.message==source&&
                !candleFailure.ok&&!candleFailure.Valid()&&candleFailure.Garden==null,"烛火读数不稳不能断言打开了菜单，也不补入地图");
            Check(StoryVision.ExplainMiss(candleFailure,false)==source&&StoryVision.ExplainMiss(null,true)=="未定位地图"&&
                StoryVision.ExplainMiss(new Board{message="地图组件异常",template="sui"},true)=="地图组件异常",
                "其他主题或其他错误仍保留原话");
        }
        Check(Catalog.Topic=="sui"&&Catalog.Stages.Length==178&&Catalog.Stages.Select(t=>t.Label).Distinct().Count()==178,"四主题与 178 个可区分关卡");
        Check(Catalog.Stages.Sum(t=>t.enemies.Length)==1228&&Catalog.Stages.SelectMany(s=>s.enemies).Select(q=>q.id).Distinct().Count()==350,"关卡敌人组合");
        Check(Catalog.Items.Length==581&&GardenData.Coins.Value.Length==108&&GardenData.N18.Value.Count>=50,"资料及 N18 变化");
        var ag=StageBy("ro5_b_6");var hunt=StageBy("ro5_b_7");var match=StageBy("ro5_b_9_c");
        Check(ag.floors.SequenceEqual(new[]{6})&&hunt.floors.SequenceEqual(new[]{7})&&match.floors.SequenceEqual(new[]{8}),"第六层双分支、来去处编号独立");
        Check(StoryVision.Resolve(new[]{new Box("止变",0,0,40,20)},"",out var ambiguous)==null&&ambiguous,"同名止变不误判分支");
        var three=new[]{new Box("是非境",392,8,112,28),new Box("祸乱",130,145,72,24),new Box("杂疑",357,244,72,24)};
        Reading Read(Board? b,params Box[] words)=>new(b,null,false,"测试输入",words,Array.Empty<Item>(),b?.floor??0,960,540);
        Check(ExpeditionFollow.Detect(Read(null,three))?.Topic=="sui","区域与两处节点能确认残识");
        Check(ExpeditionFollow.Detect(Read(null,three.Append(new Box("潮迹",80,40,41,18)).ToArray()))==null,"拒绝识别助手自己的主题");
        Check(ExpeditionFollow.Detect(Read(null,three.Take(2).ToArray()))==null,"单点不切主题");
        for(int i=0;i<gardenDemos.Value.Length;i++){
            var source=GardenExample(i);Check(source.Valid(),"样图有效 "+i);
            var again=GardenExample(i);Check(GardenFlow.SameView(source,again),"两帧位置一致 "+i);
            again.edges.Reverse();
            Check(GardenFlow.SameView(source,again),"连线枚举顺序不算换图 "+i);
            if(again.floor>8)Check(Enumerable.Range(0,source.nodes.Count).All(t=>GardenPlan.Trail(source,t).SequenceEqual(GardenPlan.Trail(again,t))),"同长路径稳定 "+i);
            again.nodes[0].x+=.02;Check(!GardenFlow.SameView(source,again),"位置变动等待复核 "+i);
            source.edges.Add(source.edges[0].Reverse().ToArray());Check(!source.Valid(),"禁止逆向重复线 "+i);
        }
        {
            // BV1o37T6fETK at 444.5 s. Two window paths differed by one
            // horizontal pixel, swapping the order of edges 3→6 and 5→7.
            Board ReadingCup(int lastX){
                var b=new Board{template="sui",floor=1,ok=true,auto=true,Garden=new GardenMap{Mode=820,DeskFit=true}};
                var labels=new[]{"作战","作战","紧急作战","得偿所愿","不期而遇","不期而遇","诡意行商","诡意行商"};
                for(int i=0;i<8;i++){
                    int k=i/3,m=k<2?1+i%3*2:2+i%3*2;
                    b.nodes.Add(new Spot{col=k,row=m,type=labels[i],x=(k==0?228:k==1?516:lastX)/820d,y=(95+40*m)/480d});
                }
                b.edges=new(){new[]{0,3},new[]{1,4},new[]{2,5},new[]{4,7},new[]{3,6},new[]{5,7},new[]{0,1},new[]{3,4}};
                return b;
            }
            var cupFrame=ReadingCup(804);var window=ReadingCup(805);
            (window.edges[4],window.edges[5])=(window.edges[5],window.edges[4]);
            Check(cupFrame.Valid()&&window.Valid()&&GardenFlow.SameView(cupFrame,window),"仙术杯洪陆楼 · 同向边交换顺序稳定");
            window.edges[0]=new[]{3,0};
            Check(!GardenFlow.SameView(cupFrame,window)&&!window.Valid(),"首列连线方向不能在排序时丢失");
            window.edges[0]=new[]{0,4};
            Check(!GardenFlow.SameView(cupFrame,window)&&window.Valid(),"换终点必须重新读图");
            window.edges[0]=new[]{0,3};window.edges.RemoveAt(3);
            Check(!GardenFlow.SameView(cupFrame,window)&&window.Valid(),"少一条跨列连线也不复用");
        }
        var x=GardenExample(0);var r=new Run();r.Take(x);
        bool Side()=>GardenPlan.Best(r,x).Any(z=>z.First==4&&z.Cost==3);
        Check(!Side(),"未知余额不引导纵移");
        for(int balance=0;balance<=15;balance++)for(int keep=0;keep<=10;keep++){
            SetTickets(r,balance,keep);Check(Side()==(balance-keep>=3),"纵移 ×3 余额 "+balance+" 预留 "+keep);
        }
        SetTickets(r,7,4);var prices=x.Garden!.Prices;
        x.Garden.Prices=Array.Empty<int>();Check(!x.Valid()&&!Side(),"竖线依赖价签");x.Garden.Prices=prices;
        var paid=x.Garden.Paid;x.Garden.Paid=Array.Empty<int[]>();Check(!Side(),"孤立价签不推可走");x.Garden.Paid=paid;
        x.Garden.Notice=true;Check(!Side(),"遮挡不出建议");x.Garden.Notice=false;
        r.Take(GardenExample(1));Check(!Side()&&GardenData.Ticket(r)==null,"换图后释放上次票券余额");
        var y=GardenExample(3);r.Take(y);var g=GardenData.Info(r);
        Check(GardenPlan.LitOptions(y).Length==4&&!GardenPlan.LitOptions(y).Contains(18),"排除未接通的亮格");
        g.Candles=0;Check(GardenPlan.Best(r,y).Count==0,"无烛火不推荐开新格");g.Candles=1;
        int fog=y.nodes.FindIndex(n=>n.type=="未明");var z2=GardenExample(3);
        y.Garden!.Forecast=new[]{new GardenGuess(fog,"祸乱",40)};
        Check(y.Valid()&&GardenFlow.SameView(z2,y)&&!GardenPlan.Best(r,y).Any(p=>p.First==fog),"预测不修改观测、学习标签或排序");
        y.Garden.Forecast=new[]{new GardenGuess(y.Garden.Origin,"筹谋",79)};Check(!y.Valid(),"禁止覆盖可见格");
        y.Garden.Forecast=Array.Empty<GardenGuess>();
        Check(GardenData.Exchange(0,false,true)==1&&GardenData.Exchange(1,false,false)==1&&GardenData.Exchange(2,false,true)==2&&GardenData.Exchange(4,false,true)==3,"普通筹谋的生命阶梯");
        Check(GardenData.Exchange(2,true,false)==2&&GardenData.Exchange(2,true,true)==1,"花队需确认第三次选择");
        Check(GardenMoney.CoinInfo(new Goods("花-平沙之盾","通宝"),15,null).Contains("75%")&&GardenMoney.CoinInfo(new Goods("花-茧成绢","通宝"),null,31).Contains("7 锭"),"平沙之盾和茧成绢取整");
        Check(!GardenMoney.CanCast(new Goods("花-烽火台","通宝")),"不可投出的通宝");
        var pricing=new GardenRun();
        Check(GardenMoney.Budget(pricing,13)==(6,1)&&GardenMoney.Budget(pricing,12)==(5,3),"13 生命可换六次，扣到零不计");
        pricing.Flower=true;pricing.Exchanges=2;
        Check(GardenMoney.Budget(pricing,11)==(4,1)&&GardenMoney.BudgetNote(pricing,11).Contains("普通价"),"未确认的花队第三次以普通价格估算");
        pricing.ThirdChosen=true;
        Check(GardenMoney.Budget(pricing,11)==(10,1)&&GardenMoney.Budget(pricing,1)==(0,1)&&GardenMoney.Budget(pricing,null)==null,"专属选项与最低保留");
        foreach(bool flower in new[]{false,true})foreach(bool extra in new[]{false,true}){
            bool exact=true;
            for(int current=0;current<6;current++)for(int hp=1;hp<=55;hp++){
                var c=new GardenRun{Exchanges=current,Flower=flower,ThirdChosen=extra};
                int Total(int n)=>flower&&extra&&current>=2?n:Enumerable.Range(current,n).Sum(i=>i<=1?1:i<=3?2:3);
                var b=GardenMoney.Budget(c,hp)!.Value;
                exact&=b.Left==hp-Total(b.Number)&&b.Left>=1&&Total(b.Number+1)>=hp;
            }
            Check(exact,"核算筹谋上限 "+flower+" / "+extra);
        }
        var stamp=new GardenRun();
        foreach(var (n,cash,price,left)in new[]{(0,32,3,29),(1,29,6,23),(2,23,10,13)}){
            stamp.Gilded=n;
            Check(GardenMoney.GildNext(stamp)==price&&GardenMoney.GildQuote(stamp,cash).Contains("余 "+left+" 锭"),"会友第 "+(n+1)+" 次附着，锭与生命独立");
        }
        Check(GardenMoney.GildQuote(stamp,9).Contains("还差 1 锭")&&GardenMoney.GildQuote(stamp,null).Contains("核对"),"未知与源石锭不足");
        stamp.Gilded=3;Check(GardenMoney.GildNext(stamp)==null,"无第 4 次附着");
        stamp.Exchanges=1;stamp.Gilded=0;Check(GardenMoney.GildNext(stamp)==null,"已经换币后不再试算附着");
        Check(GardenMoney.GildRisk(new Goods("花-界园行","通宝",used:true)).Contains("失去")&&GardenMoney.GildRisk(new Goods("厉-战血流","通宝",memo:"锈色")).Contains("覆盖"),"交换已投出币、原品相风险");
        Check(GS.Model.Reviewed.All(z=>z.Shelf!=1||z.Stage.Length!=0)&&GS.Model.Reviewed.Count(z=>z.Label=="附着品相"&&z.Shelf==3)>=3,"研习页覆盖附着、部署和待核样本");
        var rate=new Run{Difficulty=18};var dim=GardenExample(5);rate.Take(dim);
        var market=GardenData.Info(rate);
        var shop=dim.nodes.FindIndex(a=>a.type=="故肆");
        Check(dim.floor==10&&GardenPlan.LitOptions(dim).Contains(shop),"按亮线找到今昔境故肆");
        bool CanMarket()=>GardenPlan.Best(rate,dim).Any(o=>o.First==shop);
        Check(!CanMarket(),"本局资源未核对不引导兑换");
        {
            foreach(var area in GardenScenery.All){
                bool correct=GardenScenery.Reward(area,null)==null&&GardenScenery.Reward(area,-1)==null&&GardenScenery.Reward(area,10000)==null;
                foreach(int p in Enumerable.Range(0,85).Append(9999)){
                    int expected=area.Name switch{
                        "花-龙门盛景"=>new[]{12,24,36,48,60}.Count(th=>th<=p),
                        "厉-勾吴盛景"=>p switch{0=>3,1=>2,2=>1,_=>0},
                        _=>p<5?p:5
                    };
                    correct&=GardenScenery.Reward(area,p)==expected&&GardenScenery.Tell(area,p).Contains(expected+" 件");
                }
                Check(correct,"盛景离盒边界，按单枚试算不重叠 "+area.Name);
            }
            var coinsRun=new Run();
            var coinsInfo=GardenData.Info(coinsRun);
            coinsRun.GoldOverride=88;
            var empty=GardenSwap.Quote(coinsRun);
            Check(empty.Prices.Length==3&&empty.Prices[1].After=="先核余额"&&empty.Prices[2].After=="先核生命"&&empty.Inventory.StartsWith("未登记"),"全换不套旧锭或默认生命");
            coinsRun.Bag.Add(new Goods("花-烽火台","通宝"));
            coinsRun.Bag.Add(new Goods("厉-商路难行 · 锈色","通宝",used:true));
            coinsRun.Bag.Add(new Goods("花-龙门盛景","通宝"));
            coinsRun.Bag.Add(new Goods("花-茧成绢","收藏品"));
            coinsInfo.OverLife=5;coinsInfo.GoldChecked=true;
            var five=GardenSwap.Quote(coinsRun);
            Check(five.Prices[1].After=="交出 88 锭"&&five.Prices[2].Caution&&five.Prices[2].After=="没有余量","全换不预支烽火台");
            Check(five.Inventory.Contains("3 枚")&&five.Inventory.Contains("1 枚")&&five.Risks.Length==3&&five.Risks.Any(x=>x.Contains("纵线"))&&five.Risks.Any(x=>x.Contains("结算顺序")),"整盒风险含离盒、投出和价签，过滤同名异类");
            coinsInfo.OverLife=6;coinsRun.GoldOverride=0;
            var six=GardenSwap.Quote(coinsRun);
            Check(!six.Prices[2].Caution&&six.Prices[2].After=="余 1 生命"&&six.Prices[1].After=="交出 0 锭"&&coinsInfo.OverLife==6&&coinsRun.Bag.Count==4&&coinsRun.Bag[1].used,"全换先扣直接代价，试算不写回");
        }
        market.OverLife=10;Check(!CanMarket(),"不计算最后十点生命");
        market.OverLife=11;Check(CanMarket(),"有生命余量时可显示高代价选项");
        market.Redeemed=GardenMarket.Life;Check(!CanMarket(),"生命档只兑一次");
        SetTickets(rate,10,5);Check(!CanMarket(),"兑换不能占用预留票券");
        SetTickets(rate,10,4);Check(CanMarket(),"十票换六留四");
        market.Redeemed|=GardenMarket.Ticket;market.Candles=1;
        rate.GoldOverride=91;market.GoldChecked=true;
        var goldQ=GardenMarket.Choices(rate).Single(q=>q.Kind==GardenMarket.Gold);
        Check(goldQ.Price==30&&goldQ.Net==2&&goldQ.Remaining==61&&CanMarket(),"首次 30 锭净增 2，不从 91 到 62 推定只需 29");
        market.Redeemed|=GardenMarket.Gold;rate.GoldOverride=95;
        var againQ=GardenMarket.Choices(rate).Single(q=>q.Kind==GardenMarket.Gold);
        Check(againQ.Reward==2&&againQ.Net==1&&againQ.Remaining==65&&CanMarket(),"追加 30 锭净增 1");
        rate.GoldOverride=29;Check(!CanMarket(),"未知进账不能提前抵扣");
        rate.HudStats["护盾"]="10";market.ShieldChecked=true;
        Check(CanMarket(),"盾可全付");market.Redeemed|=GardenMarket.Shield;
        Check(!CanMarket(),"用过一次盾不再计");
        var fuelRun=new Run{Difficulty=18};fuelRun.Take(GardenExample(5));var ft=GardenData.Info(fuelRun);
        ft.OverLife=31;fuelRun.HudStats["护盾"]="43";ft.ShieldChecked=true;SetTickets(fuelRun,9,3);
        GardenFuel.Plan[] Quotes(int goal,int? at=6)=>GardenFuel.Options(fuelRun,at,goal);
        var triple=Quotes(6);
        Check(triple.Length==1&&triple[0]==new GardenFuel.Plan(6,0,10,10,3,6),"今昔境故肆连入三次，模拟、臆想、修饰，6 到 12");
        Check(Quotes(6,0).Length==0&&Quotes(6,null).Length==0&&Quotes(0).Length==0,"起始烛火未知或为零、目标为空均不出方案");
        SetTickets(fuelRun,9,4);Check(Quotes(6).Length==0,"三次换火仍需扣除票券预留");
        fuelRun.GoldOverride=150;ft.GoldChecked=true;
        Check(Quotes(6)[0]==new GardenFuel.Plan(0,150,0,0,5,6),"五笔锭，首笔净二、后续各一，优先保命和护盾");
        ft.Redeemed=GardenMarket.Gold;
        Check(Quotes(6)[0]==new GardenFuel.Plan(0,120,10,0,5,6),"首笔用过后锭只加一，余额不足时再看盾");
        int configurations=0;
        for(int used=0;used<16;used++){
            bool correct=true;
            foreach(int goldCount in new[]{0,29,30,59,60,91,180})
            foreach(int lifeCount in new[]{10,11})
            foreach(int shieldCount in new[]{9,10})
            foreach(int reserve in new[]{3,4})
            foreach(int goal in Enumerable.Range(1,6)){
                ft.Redeemed=used;ft.OverLife=lifeCount;SetTickets(fuelRun,9,reserve);
                fuelRun.HudStats["护盾"]=shieldCount.ToString();fuelRun.GoldOverride=goldCount;
                var expected=new HashSet<GardenFuel.Plan>();
                // Walk each possible transaction sequence. Allow repeats only
                // for gold and stop at the first point the target is reached.
                void Walk(int t,int g,int h,int l,int n,int k){
                    if(k>=goal){expected.Add(new(t,g,h,l,n,k));return;}
                    if(t==0&&(used&1)==0&&9-6>=reserve)Walk(6,g,h,l,n+1,k+2);
                    if(g+30<=goldCount)Walk(t,g+30,h,l,n+1,k+(g==0&&(used&2)==0?2:1));
                    if(l==0&&lifeCount>10&&(used&4)==0)Walk(t,g,h,10,n+1,k+2);
                    if(h==0&&shieldCount>=10&&(used&8)==0)Walk(t,g,10,l,n+1,k+2);
                }
                Walk(0,0,0,0,0,0);
                var supported=expected.Where(a=>!expected.Any(c=>a!=c&&a.Gold>=c.Gold&&a.Tickets>=c.Tickets&&a.Life>=c.Life&&a.Shields>=c.Shields)).ToHashSet();
                var observed=Quotes(goal,1);
                correct&=supported.SetEquals(observed)&&observed.Distinct().Count()==observed.Length;
                configurations++;
            }
            Check(correct,"连换烛火与逐次模拟一致，已兑位 "+used);
        }
        Check(configurations==5376&&ft.Redeemed==15&&fuelRun.GoldOverride==180,"5376 组换火条件，不动真实手记");
        rate.Take(GardenExample(4));
        Check(GardenMarket.Ingots(rate)==null&&GardenMarket.Shields(rate)==null&&rate.GoldOverride==29&&market.Redeemed==15,"换图保留手记与已兑标记，旧余额不参与推演");
        var funds=new Run{Garden=new()};
        funds.Take(GardenExample(0));NoteShields(funds,15);NoteIngots(funds,31);SetTickets(funds,6,2);
        var priorGuard=GardenBalanceGuard(funds);
        Check(priorGuard(funds)&&!priorGuard(new Run()),"核对表只认本局");
        funds.Take(GardenExample(0));
        Check(!priorGuard(funds)&&funds.Map!.savedGold==null&&!funds.Map.resources.ContainsKey("票券")&&!funds.Map.resources.ContainsKey("护盾"),"新图不保存上一图的余额");
        var freshGuard=GardenBalanceGuard(funds);
        NoteIngots(funds,null);NoteShields(funds,null);
        Check(freshGuard(funds)&&funds.GoldOverride==31&&GardenData.Stat(funds,"护盾")==15&&GardenMarket.Ingots(funds)==null&&GardenMarket.Shields(funds)==null,"调整希望不确认旧余额");
        NoteShields(funds,0);NoteIngots(funds,0);
        Check(!freshGuard(funds)&&GardenMarket.Shields(funds)==0&&GardenMarket.Ingots(funds)==0,"另一窗口改为零后旧表失效");
        NoteIngots(funds,null);NoteShields(funds,null);
        Check(funds.GoldOverride==null&&GardenData.Stat(funds,"护盾")==null,"已确认的数字允许清空");
        var revised=GardenBalanceGuard(funds);funds.Difficulty=18;
        Check(!revised(funds),"校正难度后不复用旧表");
        rate.GoldOverride=57;market.GoldChecked=true;market.LifeCap=12;
        Check(GardenMarket.Meal(rate).Contains("回 6")&&GardenMarket.Meal(rate).Contains("回 5"),"是非境连续两份找余果腹截断");
        market.OverLife=12;Check(GardenMarket.Meal(rate).Contains("已满"),"满血不引导继续买");
        var case28=GardenExample(4);var shopper=new Run{Difficulty=18,BossGoal="ro5_b_7"};shopper.Take(case28);
        var session=GardenData.Info(shopper);session.Aim="走结局";
        int dealer=GardenPlan.LitOptions(case28).First(j=>case28.nodes[j].type=="易与");
        int tavern=GardenPlan.LitOptions(case28).First(j=>case28.nodes[j].type=="故肆");
        GardenPurchase.Plan? Buy(int price,int hold=1)=>GardenPurchase.Preview(shopper,case28,dealer,price,hold).Plan;
        Check(GardenPurchase.Total(" 4＋2 + 0 ",out var basket,out int goods)&&basket==6&&goods==3,"易与按实际标价合计，允许零价和全角加号");
        Check(GardenPurchase.Total("4+2",out basket,out goods)&&basket==6&&goods==2&&GardenPurchase.Total(" ",out var blank,out _)&&blank==null,"两件标价与未填分开");
        Check(new[]{"4+","4++2","++4","2*3","4-2","-2","9.0","999+1","1000","3 2",new string('0',97)}.All(v=>!GardenPurchase.Total(v,out _,out _)),"未完成输入和非加法都不留旧路线");
        {
            var gateRun=new Run();
            gateRun.Bag.Add(new Goods("追忆仪","通宝"));
            Check(!GardenEnding.Recall(gateRun,3),"同名其他物品不作门票");
            gateRun.Bag.Add(new Goods("追忆仪","收藏品"));
            Check(GardenEnding.Recall(gateRun,3)&&GardenStash.Gate(gateRun,3,1).Contains("探查")&&!GardenEnding.Recall(gateRun,1)&&!GardenEnding.Recall(gateRun,9),"已记追忆仪才提示核对编队，首层及境内不弹");
            gateRun.Bag.Add(new Goods("“小磨唧”","收藏品"));
            Check(!GardenEnding.Recall(gateRun,3),"已拿小磨唧不再次引导录忆");
        }
        Check(Buy(5)==null&&Buy(0)?.Health==1,"免费商品也须确认生命和烛火，未知锭不推购买回复");
        NoteShields(shopper,150);NoteIngots(shopper,57);
        Check(Buy(5)==null,"缺上限不能靠护盾付费");
        session.LifeCap=12;
        Check(Buy(5)==new GardenPurchase.Plan(1,2,47,0,6,tavern),"28 段盘面按原价 5 假设，回 6 后保留 2");
        Check(Buy(5,3)==new GardenPurchase.Plan(2,7,37,0,11,tavern)&&Buy(11)?.Health==1&&Buy(12)==null,"追加第二份只回 5，绝不扣至零");
        Check(GardenEnding.Route(shopper,case28,tavern)?.Why.Contains("无封长盒")==true,"走长卷分支前可核价回血");
        var purse=LunchCoach.Edit(shopper);
        purse.ReserveGold=47;
        Check(Buy(5)?.Ingots==47&&Buy(5,3)==null,"同样缺血，留 47 锭只能买一份，不能连买两份");
        purse.ReserveGold=48;
        Check(Buy(5)==null&&Buy(0)?.Ingots==57&&shopper.Gold==57,"预留差一锭不推荐先买回复，直达免费商品保留");
        purse.ReserveGold=0;
        var baseLit=case28.Garden!.Bright;
        case28.Garden.Bright=baseLit.Where(j=>j!=tavern).ToArray();
        Check(Buy(5)==null,"未亮故肆不能借道");
        case28.Garden.Bright=baseLit.Where(j=>j!=dealer).ToArray();
        Check(Buy(0)==null,"未亮商店连免费商品也不作指引");case28.Garden.Bright=baseLit;
        int tries=0;bool tradeOk=true;
        foreach(int hp in new[]{1,2,6,7,12})
        foreach(int cap in new[]{12,16,22})
        foreach(int gold in new[]{0,9,10,19,20})
        foreach(int fire in new[]{0,1,2,3})
        foreach(int price in new[]{0,1,5,6,7,11,12,13,14,20})
        foreach(int hold in new[]{1,2,4}){
            session.OverLife=hp;session.LifeCap=cap;session.Candles=fire;NoteIngots(shopper,gold);
            GardenPurchase.Plan? expected=null;
            int actual=hp;
            for(int servings=0;servings<=2;servings++){
                if(servings>0)actual=Math.Min(actual+6,cap);
                int steps=servings>0?2:1;
                if(fire>=steps&&gold>=servings*10&&actual-price>=hold){
                    expected=new(servings,actual-price,gold-servings*10,fire-steps,actual-hp,servings==0?null:tavern);
                    break;
                }
            }
            tradeOk&=Buy(price,hold)==expected;tries++;
        }
        Check(tradeOk&&tries==9000&&shopper.Steps.Count==1,"9000 组先回血再买逐笔推演，不修改本局");
        session.OverLife=1;session.LifeCap=12;session.Candles=2;
        shopper.Take(GardenExample(4));shopper.Garden!.OverLife=6;
        var other=GardenExample(5);shopper.Take(other);shopper.Garden.OverLife=1;NoteIngots(shopper,57);
        int deepShop=GardenPlan.LitOptions(other).First(j=>other.nodes[j].type!="故肆");
        other.nodes[deepShop].type="易与";
        Check(GardenPurchase.Preview(shopper,other,deepShop,5,1).Why.Contains("今昔境"),"今昔境不套用是非境回血选项");
        var zBoard=new Run{Difficulty=18,Garden=new(),Floor=1,CoachTicket="近卫"};
        var gateStage=StageBy("ro5_n_1_6");var checkExit=StageBy("ro5_n_6_2");
        const string zName="怒潮凛冬";
        zBoard.Garden.OverHope=8;
        var zOffer=GS.Compare(zBoard,gateStage,BG.ReadOffers("怒潮凛冬=7",out _).Single(),false);
        Check(zOffer.Ready&&GS.After(zOffer)==1&&GS.Accept(zBoard,zOffer,gateStage),"助战详情不改变初招精英上限");
        int zRank=BG.Rank(zBoard,zName);
        Check(zRank==1&&GS.Skills(zName,zRank).Length==2&&GS.Practice(zBoard,gateStage,zName,zRank).Contains("24/53"),"初招不按专精三或精二处理");
        Check(!GS.Practice(zBoard,checkExit,zName,zRank).Contains("底路")&&GS.Practice(zBoard,StageBy("ro5_e_1_6"),zName,zRank).IndexOf("底排",StringComparison.Ordinal)<0,"精一和紧急关不套精二及普通站位");
        zBoard.Bag.Add(new Goods("摩根队长佳酿","收藏品"));zBoard.Bag.Add(new Goods("折戟-浴血","收藏品"));
        var zPlan=GS.Practice(zBoard,checkExit,zName,2);
        Check(zPlan.Contains("底路")&&zPlan.Contains("七级还差 12")&&zPlan.Contains("专三还差 2")&&zPlan.Contains("攻击后回 2"),"佳酿和浴血区分初始与攻击后技力");
        Check(!GS.Practice(zBoard,StageBy("ro5_e_6_2"),zName,2).Contains("底路")&&!GS.Practice(zBoard,gateStage,zName,-1).Contains("七级"),"未核精英和未验证变体不列点位");
        Check(GS.Practice(zBoard,gateStage,"赤刃明霄陈",1).Contains("治疗范围")&&!GS.Practice(zBoard,gateStage,"赤刃明霄陈",1).Contains("剑气")&&GS.Practice(zBoard,gateStage,"赤刃明霄陈",2).Contains("剑气"),"陈的二技能移位与精二剑气分开");
        Check(GS.Model.Reviewed.Any(c=>c.Kind=="borrow"&&c.Op=="赤刃明霄陈")&&GS.Model.Reviewed.Count(c=>c.Matches(gateStage))>=2,"凭票入内可以对照两种开局，助战单列");
        var team=new Run{Difficulty=18,Garden=new(),Floor=6};var cfg=team.Garden!;
        foreach(var who in new[]{"芬","桃金娘","伊内丝","古米","白面鸮"}){CoachAdd(team,who,true);BG.SetRank(team,who,1);}
        cfg.Away.Add("芬");cfg.Guests.AddRange(new[]{"芬","白面鸮","古米"});cfg.InScroll.Add("古米");
        Check(GS.Roster(team,ag).SequenceEqual(new[]{"白面鸮"})&&GS.Roster(team,StageBy("ro5_sv_5_b")).SequenceEqual(new[]{"白面鸮"}),"谋岁者与祸乱查验伺烛客");
        Check(GS.Roster(team,hunt).SequenceEqual(new[]{"古米"})&&!GardenPlan.Active(team,false).Contains("古米"),"仅入卷者预排末狩");
        Check(GS.Roster(team,match).Length==4&&!GS.Roster(team,match).Contains("芬"),"来去处解除结局禁用，普通暂离仍需归队");
        CoachDrop(team,"古米");Check(!cfg.InScroll.Contains("古米")&&!cfg.Guests.Contains("古米"),"删除成员清理两项资格");
        var testTrial=StageBy("ro5_fs_4");
        Check(Catalog.Stages.Where(a=>a.kind.StartsWith("明烛")).All(a=>!GS.Candle(a)&&a.note.Contains("准备期")&&!a.note.Contains("仅按本局伺烛客")),"十个明烛版本不能混同祸乱");
        Check(GS.Roster(team,testTrial).Contains("伊内丝")&&!GS.Roster(team,testTrial).Contains("古米"),"试炼允许非伺烛客协助");
        Check(GS.Model.Reviewed.Any(c=>c.Op=="斩业星熊"&&c.Matches(testTrial)&&!c.Matches(StageBy("ro5_fs_4_b"))),"赴陨双台与单台录像分开");
        var storm=new Run{Garden=new(),GoldOverride=112};
        CoachAdd(storm,"斩业星熊",true);BG.SetRank(storm,"斩业星熊",1);
        Check(!TrialTeam(testTrial,storm,GS.Roster(storm,testTrial)).Contains("11 秒")&&MeteorNotes(storm).Contains("先核对"),"精一不建议三技能，未核锭数不估总段数");
        BG.SetRank(storm,"斩业星熊",2);storm.Garden!.GoldChecked=true;
        Check(MeteorNotes(storm).Contains("29 段")&&TrialTeam(testTrial,storm,GS.Roster(storm,testTrial)).Contains("超过 11 秒"),"112 锭落雷首末约 11.2 秒，代承不是全程保护");
        storm.GoldOverride=111;Check(MeteorNotes(storm).Contains("28 段")&&!TrialTeam(testTrial,storm,GS.Roster(storm,testTrial)).Contains("超过 11 秒"),"111 锭落雷首末约 10.8 秒");
        cfg.OverHope=5;team.CoachTicket="术师";
        GS.Offer Option(string v,bool rite=false)=>GS.Compare(team,ag,BG.ReadOffers(v,out _).Single(),rite);
        Check(!Option("电弧=2").Ready&&!Option("圣聆初雪").Ready&&!Option("圣聆初雪=6").Ready,"券不符、缺价和超支均拦截");
        var offer=Option("圣聆初雪=5",true);cfg.OverHope=0;
        Check(!GS.Accept(team,offer,ag)&&!BG.Members(team).Contains("圣聆初雪"),"希望刚变化不可确认旧方案");
        cfg.OverHope=5;Check(GS.Accept(team,offer,ag)&&cfg.Guests.Contains("圣聆初雪")&&BG.Rank(team,"圣聆初雪")==1&&GardenData.Hope(team)==null,"确认特殊招募，燃烛后等新希望读数");
        Check(!GS.Accept(team,offer,ag)&&GS.Skills("圣聆初雪",1).Length==2,"一次确认，精一不上三技能");
        Check(GS.Accept(team,Option("进阶券 圣聆初雪"),ag)&&BG.Rank(team,"圣聆初雪")==2&&!Option("圣聆初雪=0",true).Ready,"已燃烛精二不可重复消费");
        cfg.Guests.Remove("圣聆初雪");var light=Option("圣聆初雪=0",true);
        Check(light.Ready&&light.Verb=="仅秉烛"&&!Option("圣聆初雪=1",true).Ready&&GS.Accept(team,light,ag),"仅秉烛不重复进阶");
        Check(GS.Model.Reviewed.Any(q=>q.No==18&&q.Matches(match)&&!q.Matches(StageBy("ro5_b_9_a")))&&GS.Model.Reviewed.Any(q=>q.No==17&&q.Matches(StageBy("ro5_sv_5_b"))),"实战选支与同名版区分");
        Check(GS.Model.Reviewed.All(q=>q.End>=q.At&&q.Bv.StartsWith("BV")&&q.Skills.All(p=>BG.Actors[p.Key].moves.Length>=p.Value)),"研习时码与技能序号");
        foreach(var t in Catalog.Stages){
            var hints=GardenEnding.Brief(team,t);
            Check(t.kind.StartsWith("明烛")?TrialNotes(t,team).Length>0:t.floors.All(f=>f>=1&&f<=10),t.id+" · "+t.Label);
        }
        var forecastRun=new Run{Difficulty=18};
        Board CaptureBoard(string? revealed=null,bool observe=true){
            var board=GardenExample(3);board.auto=true;board.observed=observe;board.source=observe?"窗口识别":"截图导入";
            var meta=board.Garden!;meta.Eligible=true;
            if(revealed!=null)board.nodes[fog].type=revealed;
            else meta.Forecast=new[]{new GardenGuess(fog,"祸乱",68)};
            return board;
        }
        var seed=CaptureBoard();GardenAudit.Prepare(forecastRun,seed,CaptureBoard());
        Check(seed.Garden!.Anchor&&seed.Garden.Forecast.Length==1,"首次开图与两次一致结果绑定");
        forecastRun.Take(seed);forecastRun.Take(CaptureBoard("祸乱",false));
        Check(GardenAudit.Review(forecastRun).Single().Waiting==1,"导入文件不能充当揭晓");
        {
            Board Adjusted(string? kind=null){
                var u=CaptureBoard(kind);var v=u.Garden!;
                v.Life=v.Hope=null;v.Eligible=false;v.Mode=820;v.DeskFit=true;v.Forecast=Array.Empty<GardenGuess>();
                return u;
            }
            var resized=Adjusted();var priorRead=Adjusted();
            Check(resized.Valid()&&GardenFlow.SameView(resized,priorRead),"宽度校正 · 仅校正地图坐标");
            priorRead.Garden!.DeskFit=false;
            Check(!GardenFlow.SameView(resized,priorRead),"宽度校正 · 不与普通画面共同确认");
            GardenAudit.Prepare(forecastRun,resized,Adjusted());
            Check(!resized.Garden!.Anchor&&resized.Garden.Forecast.Length==0,"宽度校正 · 不承接旧推测");
            var shown=Adjusted("祸乱");
            forecastRun.Take(shown);
            Check(GardenAudit.Review(forecastRun).Single().Waiting==1,"宽度校正 · 禁用自动判分");
            foreach(int i in Enumerable.Range(0,6)){
                var a1=Adjusted();var checkedMap=a1.Garden!;
                switch(i){
                    case 0:checkedMap.Anchor=true;break;
                    case 1:checkedMap.Life=18;break;
                    case 2:checkedMap.Hope=7;break;
                    case 3:checkedMap.Eligible=true;break;
                    case 4:checkedMap.Mode=90;break;
                    case 5:checkedMap.Forecast=new[]{new GardenGuess(fog,"杂疑",91)};break;
                }
                Check(!a1.Valid(),"宽度校正 · 拒绝越权字段 "+i);
            }
        }
        var weak=CaptureBoard("杂疑");weak.Garden!.Weak=new[]{fog};forecastRun.Take(weak);
        Check(GardenAudit.Review(forecastRun).Single().Closed==0,"弱读数不参与判分");
        var hiddenAgain=CaptureBoard();hiddenAgain.Garden!.Forecast=new[]{new GardenGuess(fog,"杂疑",80)};
        GardenAudit.Prepare(forecastRun,hiddenAgain,CaptureBoard());
        Check(!hiddenAgain.Garden.Anchor&&hiddenAgain.Garden.Forecast.Single().Name=="祸乱","后续推测不能覆盖首次提示");
        forecastRun.Take(hiddenAgain);
        var reveal=CaptureBoard("祸乱");
        reveal.nodes.Reverse();var total=reveal.nodes.Count;
        int ReverseIndex(int n)=>total-1-n;
        int[] Swap(int[] pair)=>pair.Select(ReverseIndex).ToArray();
        reveal.edges=reveal.edges.Select(Swap).ToList();
        var aux=reveal.Garden!;aux.Origin=ReverseIndex(aux.Origin);
        aux.Lit=aux.Lit.Select(Swap).ToArray();aux.Bright=aux.Bright.Select(ReverseIndex).ToArray();
        Check(reveal.Valid(),"重排索引后拓扑仍有效");forecastRun.Take(reveal);forecastRun.Take(reveal);
        var proof=GardenAudit.Review(forecastRun).Single();
        Check(proof.Correct==1&&proof.Closed==1&&proof.Rows.Length==1,"按格位核对，视角重排与重复揭晓只算一次");
        var direct=GardenRevisit.Across(new[]{forecastRun,forecastRun}).Single();
        Check(direct.Open==seed&&direct.From==fog&&direct.Shown==reveal&&direct.To==ReverseIndex(fog),"跨档案去重，按原坐标找首次揭晓，排除单图和弱读");
        var rightLog=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(forecastRun))!;
        rightLog.Id=70;
        var wrongLog=new Run{Id=71,Difficulty=18};
        var w1=CaptureBoard();GardenAudit.Prepare(wrongLog,w1,CaptureBoard());wrongLog.Take(w1);
        wrongLog.Take(CaptureBoard("拾遗"));wrongLog.Take(CaptureBoard("拾遗"));
        var pendingLog=new Run{Id=72,Difficulty=18};
        var waitingFrame=CaptureBoard();GardenAudit.Prepare(pendingLog,waitingFrame,CaptureBoard());pendingLog.Take(waitingFrame);
        var skipLog=new Run{Id=73,Difficulty=15};skipLog.Take(waitingFrame);
        var stale=CaptureBoard();GardenAudit.Prepare(forecastRun,stale,CaptureBoard());
        Check(stale.Garden!.Forecast.Length==0,"揭晓后不重新提示");
        forecastRun.Take(CaptureBoard("易与"));
        Check(GardenAudit.Review(forecastRun).Single().Conflict==1&&GardenAudit.Review(forecastRun).Single().Closed==0,"后续矛盾作废，不投多数票");
        var historyRows=new[]{forecastRun,rightLog,wrongLog,pendingLog,skipLog};
        var checks=GardenRevisit.Across(historyRows);
        Check(checks.Length==4&&checks.Count(v=>v.Mark.Resolved)==2&&checks.Count(v=>v.Mark.Right)==1&&checks.Count(v=>v.Shown!=null)==2,"待核、冲突、不适用难度不进命中分母");
        var miss=GardenRevisit.Errors(checks).Single();Check(miss.Owner==wrongLog&&miss.Mark.Actual=="拾遗"&&miss.Mark.Tile==direct.Mark.Tile,"误报能回到同格两张图");
        foreach(int difficulty in new[]{-1,0,15,17}){
            var board=CaptureBoard();GardenAudit.Prepare(new Run{Difficulty=difficulty},board,CaptureBoard());
            Check(!board.Garden!.Anchor&&board.Garden.Forecast.Length==0,"所选难度非 N18 不使用开图预测 "+difficulty);
        }
        {
            var schedule=new GardenCadence();var fresh=CaptureBoard();fresh.observed=false;
            var changed=CaptureBoard("易与");var obscured=CaptureBoard();obscured.Garden!.Weak=new[]{fog};
            obscured.Garden.Forecast=Array.Empty<GardenGuess>();
            Check(GardenCadence.Contradicts(fresh,changed)&&!GardenCadence.Contradicts(fresh,obscured),"补读遇到揭晓立即作废，单次遮挡不能确认或覆盖");
            changed=CaptureBoard();changed.Garden!.Candle=7;fresh.Garden!.Candle=5;
            Check(GardenCadence.Contradicts(fresh,changed),"补读发现烛火变化不沿用旧图");
            Check(!GardenCadence.Contradicts(CaptureBoard("祸乱"),reveal)&&GardenCadence.Contradicts(fresh,reveal),"补读按坐标比较揭晓，不比较序号");
            Check(schedule.Delay(100,210,fresh,false)==1900,"未授权快读时维持常速");
            Check(schedule.Delay(100,210,fresh,true)==366,"确认间隔扣除首次处理耗时");
            Check(!schedule.Take(575)&&schedule.Take(576)&&!schedule.Take(610),"快读只能按时执行一次");
            Check(schedule.Delay(610,660,fresh,true)==1900,"残识动画期间不连发");
            Check(schedule.Delay(4200,4800,fresh,true)==80,"慢读也要让出窗口线程");
            Check(!schedule.Take(5400),"卡顿后过期的快读不补发");
            schedule.Reset();schedule.Delay(100,210,fresh,true);schedule.Drop();
            Check(!schedule.Take(580),"普通读图优先取消挂起的快读");
            schedule.Reset();fresh.observed=true;
            Check(schedule.Delay(100,210,fresh,true)==1900,"已完成双读不连续加速");
            fresh.observed=false;fresh.source="手动读取";
            Check(schedule.Delay(100,210,fresh,true)==1900,"手动与截图不触发快速复核");
            fresh.source="窗口识别";fresh.Garden!.Eligible=false;
            Check(schedule.Delay(100,210,fresh,true)==1900,"非开图状态不触发快速复核");
            Check(schedule.Delay(100,210,GardenExample(0),true)==1900,"外境不改变读取节奏");
        }
        var shot=CaptureBoard(null,false);GardenAudit.Prepare(new Run{Difficulty=18},shot,CaptureBoard());
        Check(!shot.Garden!.Anchor&&shot.Garden.Forecast.Length==0,"单张截图只展示实读");
        var weakTip=GardenExample(3);weakTip.Garden!.Weak=weakTip.Garden.Bright;
        Check(!GardenPlan.LitOptions(weakTip).Any(),"弱读的亮格不作路线建议");
        team.Bag.Add(new Goods("不息","收藏品"));cfg.Guests.Add("白面鸮");
        Check(GS.Missing(team,match,new[]{"白面鸮"}).Contains("治疗")&&!GS.Missing(team,ag,new[]{"白面鸮"}).Contains("治疗"),"来去处不息削弱时按缺治疗预警");
        // Difficulty corrections on an unchanged board must neither expose
        // stale hints nor create a fake second movement in the history.
        {
            db.NewRun();ResetGarden();ClearCoach();run.Difficulty=15;
            ApplyGarden(Read(CaptureBoard()),false,false);
            ApplyGarden(Read(CaptureBoard()),false,false);
            Check(run.Map?.observed==true&&run.Map.Garden!.Forecast.Length==0,"N15 开图只保存实读");
            int cursor=run.Steps.Count;Garden.Candles=5;Garden.OverHope=6;
            GardenGrade(false,18);
            ApplyGarden(Read(CaptureBoard()),false,false);
            Check(!run.Map!.Garden!.Anchor&&run.Steps.Count==cursor,"改为 N18 后不借用上一难度的帧");
            ApplyGarden(Read(CaptureBoard()),false,false);
            Check(run.Map.Garden.Anchor&&run.Steps.Count==cursor&&GardenData.Guess(run,run.Map,fog)!=null,"原地确认 N18 后双帧补首提示，不增步");
            Check(Garden.Candles==5&&Garden.OverHope==6&&GardenAudit.Review(run).Single().Waiting==1,"补提示不碰手记并可追溯");
            GardenGrade(false,17);
            Check(GardenData.Guess(run,run.Map,fog)==null&&!GardenAudit.Review(run).Any(),"校正难度后立即隐藏旧提示和判分");
            Check(GardenData.Guess(forecastRun,seed,fog)!=null&&GardenData.Guess(run,seed,fog)==null,"历史提示以所选局的难度为准");
            GardenGrade(false,18);
            ApplyGarden(Read(CaptureBoard()),true,false);
            int n=run.Steps.Count;
            ApplyGarden(Read(CaptureBoard()),false,false);
            Check(run.Steps.Count==n&&run.Map?.source=="手动读取","手动窗口帧不能伪装成首次自动确认");
            ApplyGarden(Read(CaptureBoard()),false,false);
            Check(run.Map!.observed&&run.Map.Garden!.Forecast.Length==1,"手读后两次自动确认才恢复首次提示");
            db.NewRun();ResetGarden();ClearCoach();
        }
        var probe=GardenExample(0);probe.auto=true;
        var before=run.Steps.Count;
        ApplyGarden(Read(probe),false,false);Check(before==run.Steps.Count,"首帧不记步");
        ApplyGarden(Read(probe),false,false);Check(before+1==run.Steps.Count&&run.Map!.observed,"双帧入账");
        ApplyGarden(Read(probe),false,false);Check(before+1==run.Steps.Count,"重复帧去重");
        ApplyGarden(Read(GardenExample(3)),true,true);ApplyGarden(Read(probe),false,false);ApplyGarden(Read(probe),false,false);
        Check(gardenHold&&run.Floor==9&&!run.Map!.observed,"截图锁定，无自动训练");
        ReleaseGardenView("已恢复跟随");
        ApplyGarden(Read(probe),false,false);Check(!gardenHold&&run.Floor==9,"恢复自动跟随后仍需首帧复核");
        ApplyGarden(Read(probe),false,false);Check(run.Floor==3,"第二帧可恢复记录");
        db.NewRun();ResetGarden();ClearCoach();SeedGarden(db);Check(run.Bag.Count==3&&run.Roster.Count>=4,"演示名单与通宝");
        example=true;gardenHold=true;VisitGardenDemo(3,false);
        Check(!gardenHold&&reading==null&&status.Text.Contains("独立演示")&&!status.Text.Contains("查阅截图")&&hudMessage==status.Text,"从截图切回演示不沿用锁定状态");
        {
            var one=GS.Model.Reviewed.First(x=>x.Stage=="凭票入内"&&x.Op=="赤刃明霄陈");
            bool Has(string s,bool chosen=false,bool crew=false,params string[] avail)=>
                GardenLookup.Fits(one,0,GardenLookup.Terms(s),null,avail,chosen,crew);
            Check(Has("明霄陈，凭票  "+one.Bv.ToLowerInvariant())&&!Has("明霄陈 末狩"),"研习搜索多词交集与不区分大小写的 BV");
            Check(!Has("凭票",true)&&!Has("",false,true,"陈")&&Has("",false,true,one.Op),"未确认关卡不猜同关，同名异格分开");
            Check(!GardenLookup.Fits(one,3,Array.Empty<string>(),null,Array.Empty<string>(),false,false),"搜索遵守栏目");
            gardenFind="无封长盒";gardenSameParty=gardenSameStage=true;ResetGarden();
            Check(gardenFind==""&&!gardenSameParty&&!gardenSameStage,"新局不沿用旧检索");
        }
        var evidence=GardenResults.Evidence;
        Check(evidence is {Valid:true}&&evidence.Fit==GS.Model.Uploads,"训练说明与研习记录一致");
        if(evidence is {Complete:true})Check(evidence.Team!.Rule==GS.Model.Rule,"抓位规则与检验一致");
        if(evidence is {Complete:true}){
            var nine=GardenResults.Details(evidence.Zones[0]);var ten=GardenResults.Details(evidence.Zones[1]);
            Check(nine.Length==3&&!nine[0].Safe&&nine[0].Hit==2&&nine[2].Count==27&&nine[2].Hit==27&&!evidence.Zones[0].Live,"是非境单类失准时整组保留实读");
            Check(ten.Length==2&&ten.All(v=>v.Safe)&&ten[0].Hit==25&&ten[1].Hit==42&&ten[1].Count==73&&evidence.Zones[1].Live,"今昔境分类计数对齐");
            Check(GardenResults.Details(evidence.Zones[1],ten.Take(1).ToArray()).Length==0
                  &&GardenResults.Details(evidence.Zones[1],new[]{ten[0],ten[1] with{Count=74}}).Length==0
                  &&GardenResults.Details(evidence.Zones[1],new[]{ten[0],ten[1] with{Type=1}}).Length==0,"漏行、分母不一或重复类型不能显示明细");
        }
        var toy=new GardenResults.Sample(9,80,9,true,new[]{4},16,18,3,4,21,5,7,18,21);
        Check(toy.Valid&&toy.Scope=="只提示拾遗"&&!(toy with{Kinds=new[]{11}}).Valid&&!(toy with{Rated=14}).Valid&&!(toy with{AtSame=16}).Valid&&!(toy with{Correct=20}).Valid,"提示开关与未知格检查");
        {
            var pages=GardenLibrary.All;
            Check(pages.Length==30&&pages.Select(z=>z.Id).Distinct().Count()==30&&pages.Select(z=>z.Bv).Distinct().Count()==30
                &&pages.Sum(z=>z.Crew.Length)==111&&pages.Select(z=>z.Map).Distinct().Count()==29,"影语集界园卡片、原稿与人选");
            foreach(var page in pages){
                Check(page.Valid&&page.Match(StageBy(page.Map))&&page.Link().EndsWith("?p=1&t=0"),"影语集 / "+page.Id+" / "+page.Heading);
                foreach(var z in page.Crew)Check(z.Valid,z.Move+" 技能与解锁条件");
            }
            var memoryCase=pages.Single(s=>s.Bv=="BV1Pqf2BDEtQ");
            Check(memoryCase.Conflict&&memoryCase.TitleLevel==18&&memoryCase.Level==15&&(memoryCase.Study.Length==0?memoryCase.DisplayLevel.Contains("待核"):memoryCase.Confirmed&&memoryCase.FrameAt==3&&memoryCase.DisplayLevel.Contains("实拍 N18"))&&!memoryCase.SameLevel(15)&&!memoryCase.SameLevel(18),"录忆的目录与原稿标题分开，不算同难");
            Check(!(memoryCase with{TitleLevel=19}).Valid&&pages.Single(z=>z.Id==12).SameLevel(15)&&pages.Single(z=>z.Id==25).SameLevel(18),"对比难度的标题不改写主难度");
            CheckGardenCharge(Check);
        CheckFieldbook(Check);
        CheckLight(Check);
        {
            var start=new Run{Difficulty=18,CoachTicket="近卫"};
            var own=GardenData.Info(start);own.OverHope=7;
            var normal=StageBy("ro5_n_1_6");
            GS.Offer[] ChoicesFor(string text,Stage st,bool ignite=false)=>BG.ReadOffers(text,out _)
                .Select(k=>GS.Compare(start,st,k,ignite)).OrderByDescending(x=>x.Weight).ToArray();
            FirstContact.Pairing? Line(string t,Stage st,bool ignite=false)=>FirstContact.Compare(ChoicesFor(t,st,ignite));
            const string guards="骋风=0  玫兰莎=0";
            const string ranged="圣聆初雪=7  莫菲丝=7";
            Check(Line(guards,normal) is {Initial:"玫兰莎",Other:"骋风"} block&&block.Line.Contains("基础挡 1")&&
                FirstContact.Opening("骋风",1).Contains("12 技力")&&FirstContact.Opening("骋风",0).Contains("4 级")&&
                !FirstContact.Opening("骋风",-1).Contains("技力"),"骋风面板阻挡不能当常态，开局对照使用实际精英档");
            Check(Line("司霆惊蛰=7 羽毛笔=3",normal)?.Initial=="羽毛笔"&&FirstContact.Opening("司霆惊蛰",1).Contains("初始够用一次"),
                "起飞与地面阻挡分开，第一招初始技力超过单次需求");
            Check(Line(guards,hunt)==null&&Line(guards,ag)==null&&Line(guards,ag,true)?.Initial=="玫兰莎",
                "末狩需入卷，谋岁者先核伺烛客资格");
            Check(Line(ranged,normal)==null,"不能跨券给首波选项");
            start.CoachTicket="术师";
            Check(Line(ranged,normal) is {Initial:"莫菲丝",Other:"圣聆初雪"}&&FirstContact.Opening("圣聆初雪",2).Contains("积雪")
                &&FirstContact.Opening("莫菲丝",1).Contains("卡尔顿"),"首波区分普通攻击、积雪和击倒后的召唤物");
            Check(Line("圣聆初雪=7 林=7",normal)==null&&Line("圣聆初雪 莫菲丝=7",normal)==null,"两名阵法或漏券价不比较常态");
            own.OverHope=6;
            Check(Line("圣聆初雪=6 莫菲丝=7",normal)==null&&Line("圣聆初雪=7 莫菲丝=6",normal)==null,"两边都要过希望门槛");
            own.OverHope=7;CoachAdd(start,"莫菲丝",true);BG.SetRank(start,"莫菲丝",1);
            Check(Line(ranged,normal)==null&&FirstContact.Lineup(GS.Roster(start,normal))=="","进阶券不当作开局新增站场");
            CoachAdd(start,"林",true);BG.SetRank(start,"林",1);
            Check(FirstContact.Lineup(GS.Roster(start,normal)).Contains("林")&&FirstContact.Lineup(GS.Roster(start,ag))=="","未燃烛的阵法术师不参与谋岁者预排");
            var types=BG.Actors.Values.Where(t=>t.branch is "librator" or "phalanx").ToArray();
            Check(types.Length==9&&types.All(x=>FirstContact.Opening(x.name,1).Contains("一技能 7 级"))&&FirstContact.Opening("缺少资料",2)=="",
                "四名解放者与五名阵法术师逐人核对技力入口");
            var geeks=BG.Actors.Values.Where(t=>t.branch=="geek").Select(t=>t.name).ToArray();
            Check(geeks.Length==3&&geeks.All(n=>GS.Roles(BG.Actors[n]).Contains("常态对空")&&FirstContact.Opening(n,1).Contains("对空"))&&
                GS.Missing(start,normal,new[]{"阿","空构"}).Contains("高台输出"),"怪杰逐个核对对空能力，阿与空构不代替主要输出");
            var en=new Run{Difficulty=18,CoachTicket="特种"};var gew=GardenData.Info(en);
            CoachAdd(en,"新约能天使",true);BG.SetRank(en,"新约能天使",1);
            bool Enough(Stage st)=>!GS.Missing(en,st,GS.Roster(en,st)).Contains("高台输出");
            Check(Enough(normal)&&!Enough(ag)&&!Enough(hunt)&&FirstContact.Lineup(GS.Roster(en,normal)).Contains("持续失血")&&
                FirstContact.Opening("新约能天使",1).Contains("弹药"),"确认新约能天使并核对燃烛和入卷，按可用阵容补高台");
            gew.Away.Add(BG.Identity("新约能天使"));
            Check(!Enough(normal)&&FirstContact.Lineup(GS.Roster(en,normal))=="","暂离的怪杰不补输出");
        }
            var guideRun=new Run{Difficulty=18,Garden=new()};
            Check(pages.Sum(z=>z.Study.Length)==32&&pages.Sum(z=>z.Study.Sum(v=>v.Points.Length))==260&&pages.Count(z=>z.ReferenceOnly)==6&&pages.Count(z=>z.AllowTicket)==3,"32 段录像的 260 处时码，6 份只对照片段，3 份可按券面提示");
            foreach(var paper in pages.Where(s=>s.ReferenceOnly)){
                var copyRun=new Run{Difficulty=paper.Level,Garden=new(){OverHope=9}};
                foreach(var op in paper.Crew){CoachAdd(copyRun,op.Name,true);BG.SetRank(copyRun,op.Name,2);}
                var links=GardenLibrary.Context(paper,copyRun);
                Check(!links.Pass(paper.Level,false,true,Array.Empty<string>())&&links.Pass(paper.Level,false,false,Array.Empty<string>())&&!paper.AllowTicket,"整张阵表齐也不能覆盖原稿差异 "+paper.Name);
            }
            Check(pages[20].Difference.Contains("手牵手")&&pages[20].Crew[0].Number==2&&!pages[20].AllowTicket&&pages[20].Study[0].Points.Any(p=>p.At==118&&p.Observation.Contains("39/40")),"电弧三技能实拍不可按站标二技能推荐");
            Check(pages[24].Difference.Contains("电弧")&&pages[24].Study[0].Points.Any(p=>p.At==174&&p.Observation.Contains("电弧"))&&!pages[24].AllowTicket,"水月与酒神外还实际部署了第三人");
            var small=pages.Single(x=>x.Id==22);
            var member=small.Crew.First();
            Check(!GardenLibrary.Context(small,guideRun).Pass(18,true,true,Array.Empty<string>()),"没有合适干员时不算只差一人");
            CoachAdd(guideRun,member.Name,true);BG.SetRank(guideRun,member.Name,2);
            var fitted=GardenLibrary.Context(small,guideRun);
            Check(fitted.Missing==1&&fitted.Pass(18,true,true,GardenLookup.Terms(small.Name+" "+member.Name+" "+member.Skill))&&!fitted.Pass(15,true,true,Array.Empty<string>()),"同难两人稿已有一人可用，按技能匹配");
            guideRun.Garden.Away.Add(BG.Identity(member.Name));
            Check(!GardenLibrary.Context(small,guideRun).Pass(18,true,true,Array.Empty<string>()),"暂离后不再满足缺一人筛选");
            Check(!GardenLibrary.Context(memoryCase,guideRun).Pass(18,true,false,Array.Empty<string>()),"难度有冲突的不入同难筛选");
            var ordinary=StageBy("ro5_n_5_1");var urgent=StageBy("ro5_e_5_1");
            Check(GardenLibrary.Related(ordinary,15).Single().Id==13&&GardenLibrary.Related(urgent,15).Single().Id==14,"青山不语与紧急分开");
            Check(!GardenLibrary.Related(StageBy("ro5_b_9_c"),18).Any()&&GardenLibrary.Related(StageBy("ro5_b_9_a"),18).Single().Level==0,"化镇抚 N0 不套到其他止变");
            var past=StageBy("ro5_b_5");
            Check(GardenLibrary.Related(past,18).First().Id==3&&GardenLibrary.Related(past,15).First().Id==4,"同关按难度对照");
            var testRun=new Run{Difficulty=18,Garden=new(){OverHope=7}};
            var guideMember=pages.Single(p=>p.Id==3).Crew.First(z=>z.Name=="斩业星熊");
            CoachAdd(testRun,guideMember.Name,true);BG.SetRank(testRun,guideMember.Name,1);
            bool OnHand()=>guideMember.Eligible(testRun,GS.Roster(testRun,past));
            Check(!OnHand(),"精一不能确认三技能");
            BG.SetRank(testRun,guideMember.Name,2);Check(OnHand(),"精二只核技能");
            testRun.Garden.Away.Add(BG.Identity(guideMember.Name));Check(!OnHand(),"暂离不进已开数");
            testRun.Garden.Away.Clear();testRun.Garden.InScroll.Add(BG.Identity(guideMember.Name));Check(!OnHand(),"入卷不计昔字如烟名单");
            var opt=GS.Compare(testRun,past,BG.ReadOffers("赤刃明霄陈=7",out _).Single(),false);
            Check(opt.Ready&&GardenLibrary.TicketHint(testRun,past,opt)=="","特殊限制攻略不加入券面");
            var target=StageBy("ro5_n_5_4");var q=GS.Compare(testRun,target,BG.ReadOffers("望=7",out _).Single(),false);
            var sample=GardenLibrary.Related(target,18).Single();
            Check(q.Ready&&GardenLibrary.TicketHint(testRun,target,q).Contains("还需精2")==sample.Study.Any(z=>z.Matched),"相同券价与精英门槛分开");
            Check(GardenLibrary.TicketHint(testRun,target,q with {Stop="希望不足"})=="","希望不足不提示");
            testRun.Difficulty=15;Check(GardenLibrary.TicketHint(testRun,target,q)=="","跨难度不提示");
            var duo=pages.Single(p=>p.Id==25);
            var pair=duo with {Difference="",Partial=false,Study=new[]{new GardenLibrary.Segment(1,"测试","测试",true,Array.Empty<GardenLibrary.Moment>())}};
            var map=StageBy(pair.Map);var subject=new Run{Difficulty=18,Garden=new(){OverHope=7}};
            string one=pair.Crew[0].Name,two=pair.Crew[1].Name;
            CoachAdd(subject,one,true);BG.SetRank(subject,one,2);
            GS.Offer Ticket(string s)=>GS.Compare(subject,map,BG.ReadOffers(s,out _).Single(),false);
            var recruit=Ticket(two+"=7");
            Check(recruit.Ready&&GardenLibrary.Project(subject,map,recruit,duo)==null&&GardenLibrary.TicketHint(subject,map,recruit)=="","真实峥嵘战功第三人缺口阻止券面推荐");
            var post=GardenLibrary.Project(subject,map,recruit,pair);
            Check(post?.Open==2&&post.Hint.Contains("模组需精2")&&post.Hint.Contains("2/2"),"纸面技能到位，不算模组到位");
            Check(GardenData.Hope(subject)==7&&!BG.Members(subject).Contains(two)&&BG.Rank(subject,one)==2,"试算不改希望或阵容");
            Check(GardenLibrary.Project(subject,map,recruit,pair with{Warn="特殊条件"})==null
                  &&GardenLibrary.Project(subject,map,recruit,pair with{Study=Array.Empty<GardenLibrary.Segment>()})==null
                  &&GardenLibrary.Project(subject,urgent,recruit,pair)==null,"警告、无实看片段或错关时隐藏试算");
            subject.Garden.OverHope=6;
            Check(GardenLibrary.Project(subject,map,recruit,pair)==null&&GardenLibrary.Project(subject,map,Ticket(two+"=7"),pair)==null,"余量变化后不沿用券面试算");
            subject.Garden.OverHope=7;subject.Garden.Away.Add(BG.Identity(one));
            post=GardenLibrary.Project(subject,map,Ticket("+"+two+"=7"),pair);
            Check(post?.Open==1&&post.Hint.Contains(one)&&post.Hint.Contains("不在可用名单")&&!post.Hint.Contains("模组需精2"),"暂离不补位，直升人选仍需核实模组");
            subject.Garden.Away.Clear();subject.Garden.InScroll.Add(BG.Identity(one));
            Check(GardenLibrary.Project(subject,map,Ticket(two+"=7"),pair)?.Open==1,"入卷不能替代在场");
            var single=sample with{Study=pair.Study};
            subject.Garden.InScroll.Clear();
            var gate=Ticket("望=7");
            var scene=StageBy(single.Map);
            string owner=single.Crew.First(m=>m.Name!="望").Name;
            var off=GS.Compare(subject,scene,gate.Ticket,false);
            Check(GardenLibrary.Project(subject,scene,off,single) is {Open:0} partial&&partial.Hint.Contains("还需精2"),"精一时目标三技能仍未开启");
            CoachAdd(subject,owner,true);BG.SetRank(subject,owner,2);
            var boosted=GS.Compare(subject,scene,Ticket("+望=7").Ticket,false);
            Check(GardenLibrary.Project(subject,scene,boosted,single)?.Open==2,"直升模拟加入已可上场队友");
        }
        {
            var clips=GardenForks.All;
            Check(clips.Length==31&&clips.Select(h=>h.Key).Distinct().Count()==31&&clips.Count(b=>b.Side)==16
                &&clips.Select(b=>b.Bv).Distinct().Count()==17&&clips.Select(b=>b.Stage).Distinct().Count()==25,"岔路去重和标题交叉核对");
            foreach(var clip in clips){
                Check(clip.Valid&&clip.Link(clip.From).StartsWith("https://www.bilibili.com/video/"+clip.Bv+"/?p="+clip.Part+"&t="),"岔路 "+clip.Key);
                Check(!(clip with{Side=!clip.Side}).Valid&&!(clip with{Chosen=-1}).Valid&&!(clip with{Intro=clip.From}).Valid,"拒绝错位的路线和时码 "+clip.Key);
            }
            var proof9=clips.First();var f9=new Run{Difficulty=18};var b9=GardenExample(0);f9.Take(b9);
            Check(proof9.Title=="背山面水"&&proof9.Note.Contains("7 → 4")&&proof9.Stage.StartsWith("ro5_e_"),"第九段紧急背山面水、另一次纵移");
            Check(GardenForks.Find(f9,b9,4)==null&&GardenForks.Trade(f9,b9,4)=="","余券未确认不推荐纵移对照");
            SetTickets(f9,7,4);
            Check(GardenForks.Find(f9,b9,4)?.Key==proof9.Key&&GardenForks.Find(f9,b9,3)==null,"只对照同区同向的可负担路线");
            string trade=GardenForks.Trade(f9,b9,4);
            Check(trade.Contains("失与得")&&trade.Contains("先行一步")&&trade.Contains("狭路相逢")&&!trade.Contains("指点迷津"),"直属出口得失，不跨两条纵线");
            f9.Difficulty=15;Check(GardenForks.Find(f9,b9,4)==null,"N15 不拿 N18 战例作同难对照");
            var mixed=GardenExample(0);mixed.edges.Add(new[]{4,9});f9.Take(mixed);SetTickets(f9,6,3);
            Check(GardenForks.Trade(f9,mixed,4).Contains("仍能接")&&!GardenForks.Trade(f9,mixed,4).Contains("未见直连"),"能接回原路时保留共同出口");
            SetTickets(f9,6,4);Check(GardenForks.Trade(f9,mixed,4)=="","不可挪用保底");
        }
        CheckToss(Check);CheckReach(Check);TransferChecks(Check);JourneyChecks(Check);StashChecks(Check);BandChecks(Check);
        if(GardenVisits.All is {} visits){
            var sample=visits.Clips.First();
            Check(visits.Valid&&visits.Clips.Select(x=>x.Bv).Distinct().Count()==8,"天师府 · 八稿独立时码");
            Check(visits.Clips.Where(x=>x.Cup).Select(x=>x.No).Distinct().SequenceEqual(new[]{8}),"仙术杯只标选手来源");
            Check(!(visits with{Clips=visits.Clips.Append(sample).ToArray()}).Valid&&!(visits with{Uid=1544225}).Valid,"拒绝重复时码、混淆作者");
            Check(!(sample with{Level=19}).Valid&&!(sample with{Proof="0"}).Valid&&!(sample with{Times=new[]{0.0,double.NaN}}).Valid&&
                  !(sample with{Times=new[]{0d,(double)sample.Duration}}).Valid,"拒绝残缺证据、非法难度和片尾以外的时码");
            Check((sample with{Bv="file:///temp"}).Link(0)==""&&sample.Link(sample.Times.Length)==""&&sample.Link(-1)=="","跳转不接受任意地址或越界索引");
            foreach(var item in visits.Clips){
                Check(item.Fits(item.Kind,new[]{item.Bv.ToLowerInvariant(),item.Title})&&item.Fits("仙术杯",Array.Empty<string>())==item.Cup&&
                      !item.Fits("全部",new[]{item.Title,"不在索引内的短语"}),"战例分类和组合词 "+item.Title);
                Check(item.Times.Select((t,i)=>item.Link(i)=="https://www.bilibili.com/video/"+item.Bv+"/?p=1&t="+(int)t).All(x=>x),
                      "原作链接只指向本稿各核实时刻 "+item.Title);
            }
            Check(GardenVisits.Context(new Run{Done=true},sample).Contains("已结束")&&
                  GardenVisits.Context(new Run{Difficulty=-1},sample).Contains("先核实难度"),"已结束或难度未知时不外推");
        }
        if(args.Contains("--logic"))return;
        void Snap(string name,int width=1280,int height=794,UIElement? node=null){
            var el=node??(UIElement)Content;
            System.Windows.Documents.TextElement.SetFontFamily(el,FontFamily);
            el.Measure(new Size(width,height));el.Arrange(new Rect(0,0,width,height));el.UpdateLayout();
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(el);
            LocalVision.Save(image,Path.Combine(dir,name+".png"));
        }
        var repeat=GardenRecap(historyRows,true);
        Snap("verify-history",984,544,repeat);
        var wrong=ItemsOf<Button>(repeat).Single(b=>b.Name=="RevisitWrong");
        wrong.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        repeat.UpdateLayout();
        Check(ItemsOf<TextBlock>(repeat).Any(t=>t.Text.Contains("共 4 格"))&&GardenRevisit.Errors(GardenRevisit.Across(historyRows)).Count()==1,"切换核对视图不更改记录");
        Nav(HomeIndex);Snap("home");
        for(int i=0;i<6;i++){
            GardenGo(false,i);Snap("tab-"+i);Snap("compact-"+i,968,620);
        }
        gardenFilter=5;GardenGo(false,5);Snap("validation");Snap("validation-compact",968,620);gardenFilter=0;
        if(GardenResults.Evidence is {Complete:true}){
            foreach(int zone in new[]{9,10}){
                var badge=ItemsOf<Button>((UIElement)Content).Single(q=>q.Name=="DetailArea"+zone);
                badge.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            Snap("validation-detail",1280,948);
            Check(ItemsOf<TextBlock>((UIElement)Content).Any(z=>z.ActualHeight>0&&z.Text.Contains("误报 31")),"检验页能打开分类明细");
        }
        {
            string saved=JsonSerializer.Serialize(run);
            UIElement Root()=>(UIElement)Content;
            bool HasField(string name)=>ItemsOf<Button>(Root()).Any(x=>x.Name==name);
            string ReadField(string name)=>ItemsOf<TextBlock>(Root()).Single(x=>x.Name==name).Text;
            void FieldClick(string name){
                var btn=ItemsOf<Button>(Root()).Single(x=>x.Name==name);
                btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var el=Root();el.Measure(new Size(1280,794));el.Arrange(new Rect(0,0,1280,794));el.UpdateLayout();
            }
            FieldClick("OpenField");FieldClick("FieldSpot0");
            Check(fieldMode==0&&ReadField("FieldSelected").Contains("未明")&&!HasField("FieldJump")&&!HasField("FieldMiss26"),"复盘先看开局，不提前标注");
            Snap("edge-open");FieldClick("FieldMode1");Snap("edge-guess");
            Check(ReadField("FieldSelected").Contains("试算")&&!HasField("FieldJump")&&ReadField("FieldStatus").Contains("最外"),"试算只说选择，不报答案");
            FieldClick("FieldOpen");
            Check(ReadField("FieldSelected").Contains("实读")&&HasField("FieldJump"),"揭晓后才显示所选问号时码");
            FieldClick("FieldMiss26");Snap("edge-reveal");Snap("edge-compact",968,620);
            Check(fieldSpot==26&&ReadField("FieldSelected").Contains("F4")&&ReadField("FieldSelected").Contains("拾遗"),"可以直接定位未能报出的拾遗");
            previewHud=true;mode="地图";Snap("edge-hud",1600,900,Hud());previewHud=false;mode="";
            for(int k=1;k<=8;k++){
                FieldClick("FieldNext");
                Check(fieldIssue==k%8&&fieldSpot==-1&&fieldMode==0&&!HasField("FieldJump")&&HasField("FieldSpot17"),"切换独立开局复盘 "+k);
            }
            FieldClick("FieldPrev");Check(fieldIssue==7,"上一稿可循环");
            FieldClick("FieldExit");FieldClick("OpenFare");
            Check(Enumerable.Range(0,8).All(j=>HasField("FieldFare"+j))&&!HasField("FieldPick"),"纵移八个时刻独立可查");
            Snap("fare-steps");Snap("fare-compact",968,620);FieldClick("FieldExit");
            Check(fieldPage==0&&HasField("OpenField")&&saved==JsonSerializer.Serialize(run),"复盘开关、回图和票券示例不改本局");
            gardenFilter=0;
        }
        OpenGardenPath(GardenForks.All[0],false);Snap("fork");
        var oldJournal=run.Steps.Count;
        ItemsOf<Button>((DependencyObject)Content).Single(x=>x.Name=="ShowAfter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(gardenAfter&&gardenFilter==7&&run.Steps.Count==oldJournal,"点击回图，不计入本局");Snap("fork-after");Snap("fork-small",968,620);
        {
            var original=JsonSerializer.Serialize(run);
            void JourneyButton(string key){
                ItemsOf<Button>((DependencyObject)Content).Single(x=>x.Name==key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var outer=(UIElement)Content;outer.Measure(new Size(970,655));outer.Arrange(new Rect(0,0,970,655));outer.UpdateLayout();
            }
            string JourneyText(string key)=>ItemsOf<TextBlock>((DependencyObject)Content).Single(x=>x.Name==key).Text;
            JourneyButton("TripSwitch");
            Check(gardenJourney&&JourneyText("TripNow").Contains("先行一步")&&JourneyText("TripBalance").Contains("全段 9 票"),"打开连续纵移，三签逐步复核");
            Snap("trip-begin",1200,834);
            JourneyButton("TripStep1");JourneyButton("TripBudget");
            Check(JourneyText("TripNow").Contains("误入奇境")&&JourneyText("TripBalance").Contains("还缺 4"),"看下一段重新算预留");
            Snap("trip-next",970,655);
            var tip=ItemsOf<TextBlock>((UIElement)Content).Single(t=>t.Name=="TripBalance");
            var bounds=tip.TranslatePoint(new Point(0,tip.ActualHeight),(UIElement)Content);
            Check(bounds.Y>180&&bounds.Y<480&&tip.Text.Contains("还缺 4")&&JourneyText("TripCompare").Contains("下一次回图"),"小窗无需滚动能看到差额，第二格提示更新");
            var tripMap=ItemsOf<Border>((UIElement)Content).Single(e=>e.Name=="TripMap");
            var tripPanel=ItemsOf<ScrollViewer>((UIElement)Content).Single(e=>e.Name=="TripPane");
            var mapEnd=tripMap.TranslatePoint(new Point(0,tripMap.ActualHeight),tripPanel).Y;
            Check(mapEnd<=tripPanel.ActualHeight&&tripMap.ActualHeight>=163,$"小窗地图底边 {mapEnd:0}/{tripPanel.ActualHeight:0}");
            previewHud=true;mode="地图";Snap("trip-hud",1600,900,Hud());previewHud=false;mode="";
            JourneyButton("TripStep2");JourneyButton("TripStep3");
            Check(JourneyText("TripNow").Contains("指点迷津")&&JourneyText("TripBalance").Contains("到此 9 票"),"看见三次移动后位置，试算不当作原局余额");
            JourneyButton("TripPick11");JourneyButton("TripBudget");
            Check(JourneyText("TripCompare").Contains("另有")&&gardenTurn==0,"换稿后从移动前开始看替代路线");
            Snap("trip-compare",1160,829);
            JourneyButton("TripPick14");
            Check(JourneyText("TripCompare").Contains("看清终点"),"未见的终点不反向补标");
            JourneyButton("TripPick0");JourneyButton("TripSwitch");
            Check(!gardenJourney&&gardenAfter&&JsonSerializer.Serialize(run)==original,"保留原岔路的前后页和本局，示例预算不写入资源");
        }
        OpenGardenSheet(3,false);Snap("guide");Snap("guide-compact",968,620);
        TextBlock GuideCount()=>ItemsOf<TextBlock>((UIElement)Content).Single(z=>z.Name=="GuideCount");
        var frame=(UIElement)Content;
        var finder=ItemsOf<TextBox>(frame).Single(z=>z.Name=="GuideQuery");
        void ClickFilter(string key){
            ItemsOf<Button>(frame).Single(z=>z.Name==key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));frame.UpdateLayout();
        }
        finder.Text="录忆 BV1Pqf2BDEtQ";frame.UpdateLayout();
        Check(GuideCount().Text=="原稿   1 / 30","多词交集搜原作");
        ClickFilter("GuideGrade");
        Check(GuideCount().Text=="原稿   0 / 30","冲突难度场景不入同难");
        ClickFilter("GuideReset");
        Check(GuideCount().Text=="原稿   30 / 30"&&finder.Text==""&&frame==Content,"清除原作筛选不重建页面");
        ClickFilter("GuideNear");
        Check(GuideCount().Text!="原稿   0 / 30"&&GuideCount().Text!="原稿   30 / 30","按关卡资格筛选可用人选");Snap("guide-near",968,620);
        OpenGardenSheet(14,false);Snap("guide-urgent");
        OpenGardenSheet(21,false);Snap("guide-skill-mismatch",968,644);
        frame=(UIElement)Content;
        int chargeSteps=run.Steps.Count;
        ClickFilter("ChargeFold");
        string ChargeText()=>ItemsOf<TextBlock>(frame).Single(x=>x.Name=="ChargeNeed").Text;
        TextBox CurrentSp()=>ItemsOf<TextBox>(frame).Single(b=>b.Name=="ChargeReading");
        Check(ChargeText().Contains("25 技力")&&ItemsOf<TextBlock>(frame).Any(x=>x.Text.Contains("S3 手牵手")),"阵表保留二技能，实际录像从三技能七级打开");
        ClickFilter("ChargeL10");CurrentSp().Text="39";
        Check(ChargeText().Contains("还差 1 技力"),"电弧三技能专三实拍读数 39");
        frame.UpdateLayout();Snap("guide-charge",968,644);
        var checkHeight=CurrentSp().TranslatePoint(new Point(0,0),frame).Y;
        Check(checkHeight>170&&checkHeight<500,"窄窗展开时可直接看见当前技力输入，位置 "+checkHeight);
        ClickFilter("ChargeS2");Check(CurrentSp().Text==""&&ChargeText().Contains("9 技力"),"切换技能清空旧读数，保留所选等级");
        CurrentSp().Text="39";Check(ChargeText().Contains("超出"),"不能把三技能读数直接套入二技能");
        ClickFilter("ChargeL7");Check(CurrentSp().Text==""&&ChargeText().Contains("20 技力"),"切换等级重新算基础差额");
        ClickFilter("ChargeFold");
        Check(!ItemsOf<Border>(frame).Any(x=>x.Name=="ChargeCard")&&chargeSteps==run.Steps.Count,"收起后不保存临时技能读数");
        var liveCharge=ChargeCard(true,GardenCharge.Index("灵知")!,1,true,2);
        Snap("charge-hud",428,298,liveCharge);
        {
            var compare=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Rows=1};
            void Explain(string label,string who,int no,string sp,string word){
                var card=ChargeCard(false,GardenCharge.Index(who)!,2,true,no);
                ItemsOf<TextBox>(card).Single(b=>b.Name=="ChargeReading").Text=sp;
                var lines=ItemsOf<TextBlock>(card).Select(t=>t.Text).ToArray();
                Check(lines.Contains("总技力")&&lines.Any(z=>z.Contains(word)),who+" · 总技力包含已存，"+word);
                compare.Children.Add(V(T(label,15,Skin.Light,true,M(4,6,3,8)),card));
            }
            Explain("01    蓄满强化","温米",2,"40","本次为强化档");
            Explain("02    分次使用","圣聆初雪",1,"19","再存一次差 5");
            Explain("03    出手前蓄力","焰狐龙梓兰",3,"25","3 秒");
            Snap("charge-stored",1152,362,Boxed(compare,Skin.Tile,0,12,M(0)));
        }
        Check(!ItemsOf<TextBox>(liveCharge).Any()&&ItemsOf<TextBlock>(liveCharge).Any(t=>t.Text.Contains("蓄满")),"浮栏只查档位，不抢键盘输入");
        gardenFilter=0;gardenLibraryId=0;
        for(int j=1;j<=5;j++){Nav(j);Snap("page-"+j);}
        Nav(4);Snap("recap-entry");
        ItemsOf<Button>((UIElement)Content).Single(b=>b.Name=="OpenRevisit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(gardenRecap,"个人数据能进入开图对照");Snap("recap-empty",968,620);gardenRecap=false;
        VisitGardenDemo(0,false);SetTickets(run,7,1);gardenNode=4;
        GardenGo(false,0);Snap("side");
        run.Difficulty=18;Garden.OverHope=7;coachOffers="赤刃明霄陈=7 玫兰莎=0 羽毛笔=3";
        GardenGo(false,2);Snap("offers");
        {
            int? wasHope=Garden.OverHope;string wasTarget=gardenTarget,wasVoucher=coachOffers,wasJob=run.CoachTicket;
            bool wasSpecial=gardenRite;
            gardenTarget="ro5_n_1_6";Garden.OverHope=7;gardenRite=false;run.CoachTicket="术师";
            coachOffers="莫菲丝=7 圣聆初雪=7";
            int journal=run.Steps.Count;
            GardenGo(false,2);Snap("first-caster",1272,884);
            var opener=(UIElement)Content;
            string Matched()=>ItemsOf<TextBlock>(opener).Single(q=>q.Name=="OpeningCompare").Text;
            Check(ItemsOf<Button>(opener).Count(t=>t.Name.StartsWith("AddOffer")&&t.IsEnabled)==2&&
                ItemsOf<TextBlock>(opener).Any(t=>t.Text.Contains("新约能天使")&&t.Text.Contains("持续失血"))&&
                !ItemsOf<TextBlock>(opener).Any(t=>t.Text.StartsWith("先核    ")&&t.Text.Contains("高台输出")),"当前名单已有人补高台，仍提醒核治疗覆盖");
            Check(Matched().Contains("莫菲丝")&&Matched().Contains("圣聆初雪"),"术师券显示首波优先与天赋区别");
            ItemsOf<TextBox>(opener).Single(t=>t.Name=="CurrentHope").Text="5";opener.UpdateLayout();
            Check(ItemsOf<Button>(opener).Where(t=>t.Name.StartsWith("AddOffer")).All(b=>!b.IsEnabled),
                "希望编辑中不沿用旧比较确认");
            run.CoachTicket="近卫";coachOffers="骋风=0 玫兰莎=0";GardenGo(false,2);Snap("first-block",1048,743);
            opener=(UIElement)Content;
            Check(Matched().Contains("基础挡 1")&&run.Steps.Count==journal,"近卫比较不修改本局");
            run.CoachTicket=wasJob;Garden.OverHope=wasHope;gardenRite=wasSpecial;
            gardenTarget=wasTarget;coachOffers=wasVoucher;
        }
        gardenTarget="ro5_b_9_c";GardenGo(false,3);Snap("duel");
        previewHud=true;mode="";
        Snap("bar",1600,900,Hud());mode="地图";
        for(int i=0;i<6;i++){gardenTab=i;Snap("hud-"+i,1600,900,Hud());}
        mode="藏品";Snap("hud-bag",1600,900,Hud());previewHud=false;mode="";
        VisitGardenDemo(5,false);
        Check(gardenNode==shop&&GardenData.Ticket(run)==10&&Garden.Reserve==4&&GardenMarket.Ingots(run)==62&&Garden.Redeemed==GardenMarket.Gold,"今昔境演示展示追加计价");
        GardenGo(false,0);Snap("market");
        IEnumerable<TItem> ItemsOf<TItem>(DependencyObject parent) where TItem:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var child=VisualTreeHelper.GetChild(parent,i);
                if(child is TItem childItem)yield return childItem;
                foreach(var q in ItemsOf<TItem>(child))yield return q;
            }
        }
        var currentBody=(UIElement)Content;var priorGold=run.Gold;int usedBefore=Garden.Redeemed;
        Snap("marketSmall",968,620);
        foreach(int goal in new[]{4,2,6,4}){
            var action=ItemsOf<Button>(currentBody).Single(x=>x.Content is TextBlock tb&&tb.Text=="+"+goal);
            action.BringIntoView();currentBody.UpdateLayout();
            action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            currentBody.UpdateLayout();
            Check(currentBody==Content&&gardenGoal==goal&&run.Gold==priorGold&&Garden.Redeemed==usedBefore,"切换净补 +"+goal+" 无页面重建或扣款");
        }
        Snap("market4",968,620);
        GardenGo(false,1);Snap("wages",968,620);
        TextBox FindCash(string label)=>ItemsOf<TextBox>((UIElement)Content).Single(z=>System.Windows.Automation.AutomationProperties.GetName(z).StartsWith(label+"   "));
        Button CashSave()=>ItemsOf<Button>((UIElement)Content).Single(z=>z.Name=="ConfirmGardenBalance");
        NoteIngots(run,36);NoteShields(run,11);run.Take(GardenExample(5));GardenGo(false,1);
        void LayoutCash(){
            var view=(UIElement)Content;view.Measure(new Size(1180,720));view.Arrange(new Rect(0,0,1180,720));view.UpdateLayout();
        }
        LayoutCash();
        Check(FindCash("源石锭").Text==""&&FindCash("护盾").Text=="","换图表单不预填旧余额");
        FindCash("希望").Text="8";CashSave().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));LayoutCash();
        Check(Garden.OverHope==8&&run.GoldOverride==36&&!Garden.GoldChecked&&!Garden.ShieldChecked,"实点仅改希望");
        var staleSave=CashSave();FindCash("源石锭").Text="12";run.Take(GardenExample(5));
        int afterChange=run.Steps.Count;
        staleSave.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(staleSave.Content as string=="重新核对当前资源"&&run.Steps.Count==afterChange&&!Garden.GoldChecked&&Garden.OverHope==null,"表单打开时换图不覆盖");
        staleSave.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));LayoutCash();
        Check(FindCash("希望").Text==""&&FindCash("源石锭").Text=="","刷新后重填");
        VisitGardenDemo(4,false);
        Check(gardenNode==dealer&&Garden.LifeCap==12&&GardenMarket.Ingots(run)==57&&Garden.Redeemed==0,"切到是非境后段直接定位易与，不继承今昔境的首笔");
        gardenNode=dealer;GardenGo(false,0);LayoutCash();
        var calcView=(UIElement)Content;
        Button boxButton=ItemsOf<Button>(calcView).Single(z=>z.Name=="GardenBuyBox");
        var shopText=ItemsOf<TextBlock>(calcView).Single(z=>z.Name=="GardenBuyAdvice");
        boxButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(shopText.Text.Contains("余 2 生命、47 锭")&&run.Gold==57,"核原价一份，保留当前余额");
        boxButton.BringIntoView();calcView.UpdateLayout();Snap("buy");
        ItemsOf<TextBox>(calcView).Single(z=>z.Name=="GardenBuyHold").Text="4";
        Check(shopText.Text.Contains("余 7 生命、37 锭")&&calcView==Content,"改保留值，结果即时更新，不重绘整页");
        boxButton.BringIntoView();calcView.UpdateLayout();Snap("buy-compact",968,620);
        int PinCount()=>ItemsOf<Border>(calcView).Count(z=>z.Name.StartsWith("PurchasePin")&&z.Visibility==Visibility.Visible);
        Check(PinCount()==2,"先故肆再易与标出两个停靠点");
        ItemsOf<TextBox>(calcView).Single(z=>z.Name=="GardenBuyPrice").Text="11";
        Check(PinCount()==0,"支出过高时清除地图标记");
        ItemsOf<TextBox>(calcView).Single(z=>z.Name=="GardenBuyHold").Text="1";
        ItemsOf<TextBox>(calcView).Single(z=>z.Name=="GardenBuyPrice").Text="0";
        Check(PinCount()==1,"免费商品只标易与");
        var basketInput=ItemsOf<TextBox>(calcView).Single(z=>z.Name=="GardenBuyPrice");
        basketInput.Text="4+2";
        Check(PinCount()==2&&shopText.Text.Contains("2 件共 6 生命")&&shopText.Text.Contains("余 1 生命、47 锭")&&run.Gold==57,"复核易与舞鞋加线团，试算同店只走一次");
        basketInput.BringIntoView();calcView.UpdateLayout();Snap("buy-pair",968,620);
        basketInput.Text="4+";
        Check(PinCount()==0&&!shopText.Text.Contains("余 1 生命"),"输入中清空路线与旧报价");
        run.Difficulty=18;run.CoachTicket="近卫";Garden.OverHope=7;gardenTarget="ro5_n_1_6";coachOffers="赤刃明霄陈=7 玫兰莎=0 羽毛笔=3";
        GardenGo(false,2);LayoutCash();var voucher=(UIElement)Content;
        var addFirst=ItemsOf<Button>(voucher).Single(z=>z.Name=="AddOffer0");
        var compareBtn=ItemsOf<Button>(voucher).Single(z=>z.Name=="CompareOffers");
        var hopeInput=ItemsOf<TextBox>(voucher).Single(z=>z.Name=="CurrentHope");
        var still=GardenExample(4);still.Garden!.Hope=7;run.Take(still);int oldCount=run.Roster.Count;
        addFirst.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(run.Roster.Count==oldCount&&GardenData.Hope(run)==7,"地图变动，即使希望相同也不提交旧招募结果");
        hopeInput.Text="10";compareBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));LayoutCash();
        Check(Garden.OverHope==null&&GardenData.Hope(run)==7&&ItemsOf<TextBox>((UIElement)Content).Single(z=>z.Name=="CurrentHope").Text=="7","重新比较沿用本次读数，不写入旧表的新输入");
        {
            coachNote="";var duo=GardenLibrary.All.Single(x=>x.Id==16);
            run.Difficulty=18;run.CoachTicket="";gardenTarget=duo.Map;gardenRite=false;
            Garden.OverHope=7;
            foreach(int index in new[]{0,2}){CoachAdd(run,duo.Crew[index].Name,true);BG.SetRank(run,duo.Crew[index].Name,2);}
            coachOffers=duo.Crew[1].Name+"=7";
            var history=run.Steps.Count;
            int size=run.Roster.Count;
            GardenGo(false,2);LayoutCash();Snap("guide-offer",968,620);
            var src=(UIElement)Content;
            var book=ItemsOf<Button>(src).Single(z=>z.Name=="AfterPlan0");
            var price=ItemsOf<TextBox>(src).Single(z=>z.Name=="CurrentHope");
            var peek=ItemsOf<StackPanel>(src).Single(z=>z.Name=="VoucherCharge0");
            var openSkill=ItemsOf<Button>(peek).Single(z=>z.Name=="ChargeFold");
            openSkill.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));LayoutCash();
            Check(ItemsOf<TextBlock>(peek).Any(z=>z.Text.Contains("试算券后精1")&&z.Text.Contains("需精2"))&&
                !ItemsOf<TextBox>(peek).Any(),"券上预排望三技能，精一时只查表，不能套实战读数");
            Snap("charge-voucher",968,680);
            price.Text="6";
            Check(!book.IsEnabled&&ItemsOf<StackPanel>(src).Any(v=>v.Visibility==Visibility.Collapsed&&ItemsOf<StackPanel>(v).Contains(peek)),"新希望未比较时关闭旧影语集和技力试算");
            price.Text="7";Check(book.IsEnabled,"恢复显示试算时的价格");
            book.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(gardenLibraryId==16&&gardenFilter==6&&run.Steps.Count==history&&run.Roster.Count==size&&GardenData.Hope(run)==7,"从券面查同关原作不写入模拟干员、希望或日志");
            Snap("guide-direct",968,620);
        }
        VisitGardenDemo(0,false);GardenGo(false,1);LayoutCash();
        Button CashButton(string name,int j=0)=>ItemsOf<Button>((UIElement)Content).Where(x=>x.Name==name).ElementAt(j);
        TextBox CoinInput(int j)=>ItemsOf<TextBox>((UIElement)Content).Where(x=>x.Name=="TossInput").ElementAt(j);
        void CoinClick(string name,int j=0){CashButton(name,j).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));LayoutCash();}
        void ScrollMoney(double dy,int width=968,int height=644){
            var view=(UIElement)Content;view.Measure(new Size(width,height));view.Arrange(new Rect(0,0,width,height));view.UpdateLayout();
            var box=ItemsOf<ScrollViewer>(view).Single(x=>x.Name=="TossScroll");
            if(dy<0)box.ScrollToEnd();else box.ScrollToVerticalOffset(dy);
            box.UpdateLayout();view.UpdateLayout();
        }
        Check(run.Bag.Count>=3&&run.Bag[1].name=="花-茧成绢"&&!CashButton("TossMark",2).IsEnabled,"限投出物品");
        StackPanel SwapPanel()=>ItemsOf<StackPanel>((UIElement)Content).Single(t=>t.Name=="FullSwapDetail");
        Check(SwapPanel().Visibility==Visibility.Collapsed,"未见全换不默认打开");
        CoinClick("FullSwap");
        Check(SwapPanel().Visibility==Visibility.Visible&&ItemsOf<TextBlock>(SwapPanel()).Any(x=>x.Text.Contains("交出 31 锭"))&&ItemsOf<TextBlock>(SwapPanel()).Any(x=>x.Text.Contains("续航")),"试算整盒，使用已核余额");
        Say("演示记录   ·   仅在出现抛出钱盒时试算");ScrollMoney(284);Snap("full-swap",968,644);
        FindCash("源石锭").Text="71";CoinClick("FullSwap");
        Check(SwapPanel().Visibility==Visibility.Collapsed&&GardenMarket.Ingots(run)==31,"编辑草稿立即收起，保存前不沿用旧额");
        CoinClick("TossMark");
        Check(!run.Bag[0].used&&FindCash("源石锭").Text=="71","正在编辑资源时不丢失草稿");
        if(GardenVisits.All!=null)Check(ItemsOf<Button>(SwapPanel()).Count(t=>t.Name=="FullSwapCase")==0,"关闭全换不留不可见跳转");
        {
            var earlier=run.Bag.ToArray();
            run.Bag.Add(new Goods("花-龙门盛景","通宝"));run.Bag.Add(new Goods("厉-勾吴盛景","通宝",used:true));
            GardenGo(false,1);LayoutCash();CoinClick("FullSwap");
            if(GardenVisits.All!=null)Check(ItemsOf<Button>(SwapPanel()).Count(t=>t.Name=="FullSwapCase")==3,"全换三条战例分开核对");
            var inputs=ItemsOf<TextBox>(SwapPanel()).Where(t=>t.Name=="SceneryAmount").ToArray();
            var quotes=ItemsOf<TextBlock>(SwapPanel()).Where(t=>t.Name=="SceneryQuote").ToArray();
            Check(inputs.Length==2&&inputs.All(t=>t.Text=="")&&quotes[0].Text.Contains("结算"),"盛景不按投出状态猜次数，不假定扣款顺序");
            CoinClick("SceneryCash");inputs[1].Text="2";
            Check(quotes[0].Text.Contains("可换 2 件")&&quotes[0].Text.Contains("再有 5 锭")&&quotes[1].Text.Contains("得 1 件"),"31 锭和勾吴投出两次分开显示");
            Say("演示记录   ·   离盒前试算不同结算顺序");ScrollMoney(661,1072,706);Snap("swap-payout",1072,706);
            CoinClick("SceneryZero");inputs[1].Text="5+";
            Check(quotes[0].Text.Contains("可换 0 件")&&quotes[1].Text.Contains("整数")&&run.Gold==31,"先付清对照并拒绝错误次数");
            run.Bag=earlier.ToList();inputs[1].Text="3";
            Check(quotes[1].Text.Contains("重新核对"),"钱盒已变化不显示原试算");
        }
        GardenGo(false,1);LayoutCash();CoinClick("TossMark");CoinClick("TossMark",1);
        Check(run.Bag[0].used&&run.Bag[1].used&&CoinInput(0).Text==""&&CoinInput(1).Text=="","标记投出不推定旧余额");
        CoinInput(0).Text="-1";CoinClick("TossSave");Check(run.Bag[0].Toss==null,"实际点击不存负护盾");
        CoinInput(0).Text="15";CoinClick("TossSave");CoinInput(1).Text="396";CoinClick("TossSave",1);
        Check(run.Bag[0].Toss?.Basis==15&&run.Bag[1].Toss?.Basis==396&&GardenMarket.Ingots(run)==31,"投出数值与现有余额分开");
        CoinClick("KeepCoin0");CoinClick("KeepCoin1");
        Check(ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Text.Contains("扣完余 26 锭")),"留钱试算立即更新");
        Say("演示记录   ·   试算留钱不会扣除本局资源");ScrollMoney(286,1112,772);Snap("keep-coins",1112,772);
        CoinClick("Rethrow");
        Check(!GardenToss.Kept(run.Bag[1])&&CashButton("Rethrow").Content as string=="确认已重投","先显示将清除的效果");
        CoinClick("KeepCoin0");
        Check(CashButton("Rethrow").Content as string=="登记已重投","修改留钱方案需重新确认");
        CoinClick("Rethrow");CoinClick("Rethrow");
        Check(GardenToss.Kept(run.Bag[1])&&!run.Bag[0].used&&CoinInput(0).Text=="396"&&!GardenMoney.HasFlower(run)&&GardenData.Ticket(run)==null,"重投结果与分队标记分离");
        ScrollMoney(-1,1112,772);Snap("kept-result",1112,772);
        Undo();GardenGo(false,1);LayoutCash();
        Check(run.Bag[0].Toss?.Basis==15&&run.Bag[1].Toss?.Basis==396&&!GardenToss.Kept(run.Bag[1])&&GardenData.Ticket(run)==7,"撤销重投恢复两枚投出和票券");
        CoinClick("KeepCoin1");CoinClick("Rethrow");var late=CashButton("Rethrow");
        run.Take(GardenExample(4));late.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!run.Bag.Any(x=>x.used&&x.type=="通宝")&&run.Steps.Last().board!=null,"旧浮栏不能向下一层写入上层留钱");
        VisitGardenDemo(0,false);SetTickets(run,7,4);GardenGo(false,0);LayoutCash();
        CoinClick("GardenTile7");
        string TraceText()=>ItemsOf<TextBlock>((UIElement)Content).Single(x=>x.Name=="ReachPath").Text;
        Check(TraceText()=="B6  ›  B4  ›  C3"&&ItemsOf<Border>((UIElement)Content).Count(x=>x.Name.StartsWith("ReachStep"))==2,"点远处先行一步，纵移与前进按顺序标号");
        Snap("reach-draft",1064,684);
        {
            SetTickets(run,14,7);GardenGo(false,0);LayoutCash();int beforeQuote=run.Steps.Count;
            CoinClick("GardenTile3");
            string QuoteText(string id)=>ItemsOf<TextBlock>((UIElement)Content).Single(t=>t.Name==id).Text;
            Check(QuoteText("FutureBudget").Contains("14 → 11 → 8")&&QuoteText("FutureCheck").Contains("B2")&&
                QuoteText("FutureRoute").Contains("B4")&&ItemsOf<Border>((UIElement)Content).Count(x=>x.Name=="CheckNextPrice")==1&&
                !ItemsOf<Border>((UIElement)Content).Any(x=>x.Name.StartsWith("ReachStep")),"待核段只标一个核价点，不用实线序号");
            Say("演示记录    ·    第二次纵移要等价签");Snap("reach-two",1192,810);
            SetTickets(run,9,4);GardenGo(false,0);LayoutCash();
            Check(QuoteText("FutureBudget").Contains("会占预留 1")&&run.Steps.Count==beforeQuote&&GardenData.Ticket(run)==9,"预留变化时及时重算，不代扣");
            Snap("reach-low",960,646);
            CoinClick("GardenTile3");
            Check(!ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Name.StartsWith("Future")),"关闭试算后清除待核预算");
        }
        VisitGardenDemo(1,false);GardenGo(false,0);LayoutCash();
        CoinClick("GardenTile10");var outline=TraceText();int stories=run.Steps.Count;
        CoinClick("CyclePath");
        Check(TraceText()!=outline&&run.Steps.Count==stories,"切换同目标的不同连线不写入本局");
        Snap("reach-shop",1064,684);
        CoinClick("CyclePath");Check(TraceText()=="A4  ›  A2  ›  B3  ›  C7","首步纵移路线排在两条免费线路之后");
        Snap("reach-detour",1064,684);
        SetTickets(run,2,0);GardenGo(false,0);LayoutCash();
        Check(outline=="A4  ›  B5  ›  C7"&&TraceText()=="A4  ›  B3  ›  C7"&&
              ItemsOf<Border>((UIElement)Content).Count(x=>x.Name.StartsWith("ReachStep"))==2,"票券不足时移除绕行，改走可补票券的先行一步");
        Check(ItemsOf<Button>((UIElement)Content).Where(z=>z.Name.StartsWith("GardenTile")).All(z=>z.Content is Grid plane&&plane.ActualHeight>=46),"格框填满实际点击区");
        CoinClick("GardenTile10");Check(!ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Name=="ReachPath"),"取消目标恢复平常推荐");
        {
            var instrument=new Goods("追忆仪","收藏品");
            run.Bag.Add(instrument);
            int beforeRecall=run.Steps.Count;
            GardenGo(false,0);LayoutCash();CoinClick("GardenTile0");
            Check(ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Text.Contains("探查中")),"误入奇境携追忆仪可查特殊战斗");
            Snap("recall-route",968,620);CoinClick("VisitRecall");
            Check(gardenTab==3&&gardenTarget=="ro5_b_8"&&!gardenTeam&&run.Steps.Count==beforeRecall&&run.Bag.Contains(instrument),"看录忆阵容不计入本局选择");
            Snap("recall-battle",968,620);
            run.Bag.Remove(instrument);gardenNode=-1;
            TextBox Field(string name)=>ItemsOf<TextBox>((UIElement)Content).Single(t=>t.Name==name);
            run.Difficulty=18;run.CoachTicket="近卫";Garden.OverHope=6;
            gardenTarget="ro5_sv_5_b";coachOffers="陈=0";coachNote="";gardenRite=false;
            GardenGo(false,2);LayoutCash();
            Field("CurrentOffers").Text="陈=1";CoinClick("OpenStash");
            Check(!gardenSaved&&Field("CurrentOffers").Text=="陈=1","编辑中的券面不被留存页清空");
            Field("CurrentOffers").Text="陈=0";CoinClick("OpenStash");
            Check(gardenSaved&&GardenStash.Current(run).Length==0,"从下一张券查看留存");
            Field("StashLimit").Text="3";CoinClick("StoreSlip");
            Check(GardenStash.Current(run).Length==0,"先确认留存上限，再登记券");
            CoinClick("ConfirmLimit");CoinClick("ChooseSlip4");CoinClick("StoreSlip");CoinClick("StoreSlip");
            CoinClick("SlipGroup3");CoinClick("StoreSlip");
            Check(GardenStash.Current(run).Select(q=>q.Kind).SequenceEqual(new[]{"caster","caster","double_1"})&&
                   !CashButton("StoreSlip").IsEnabled,"选券种、连续同名和双职业登记，不静默替换");
            Snap("stash-compact",968,620);Snap("stash",1192,746);
            var saved=GardenStash.Current(run);
            CoinClick("PresentSlip2");
            Check(presented==saved[1]&&gardenRite&&Field("CurrentOffers").Text==""&&GardenStash.Current(run).Length==3,"出示清空旧名单，比较前不扣张数");
            CoinClick("SwitchRite");
            Check(presented==null&&!gardenRite&&GardenStash.Current(run).Length==3,"取消出示不消费");
            GardenGo(false,0);LayoutCash();CoinClick("GardenTile0");
            Check(ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Text.Contains("少得 1 点基础烛火")),"非首层奇境入口可核对燃烛代价");
            CoinClick("OpenStash");Check(gardenSaved&&GardenStash.Current(run).Length==3,"入口预览不扣券");
            GardenGo(false,0);LayoutCash();CoinClick("GardenTile3");CoinClick("OpenStash");CoinClick("PresentSlip2");
            Check(gardenTab==2&&presented==saved[1],"从图上指点迷津出示对应的一张");
            Field("CurrentOffers").Text="圣聆初雪=6  电弧=2";CoinClick("CompareOffers");
            Check(ItemsOf<Button>((UIElement)Content).Count(x=>x.Name.StartsWith("AddOffer"))==1&&
                  ItemsOf<TextBlock>((UIElement)Content).Any(t=>t.Text.Contains("不在这张留存券")),"留存只按本券允许的职业");
            Snap("presented",1040,694);
            var oldAdd=CashButton("AddOffer0");CoinClick("AddOffer0");int after=run.Steps.Count;
            oldAdd.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));LayoutCash();
            Check(GardenStash.Current(run).SequenceEqual(new[]{saved[0],saved[2]})&&Garden.Guests.Contains("圣聆初雪")&&
                  run.Steps.Count==after&&GardenData.Hope(run)==null,"实点仅消费出示的第二张，确认回执后才标伺烛客");
            Undo();GardenGo(false,2);LayoutCash();
            Check(GardenStash.Current(run).SequenceEqual(saved)&&!Garden.Guests.Contains("圣聆初雪")&&
                  GardenData.Hope(run)==6&&presented==null,"撤销一并恢复原券序、希望和伺烛客");
            CoinClick("OpenStash");CoinClick("DropSlip3");
            Check(GardenStash.Current(run).Length==3,"移出券需要先核对");
            CoinClick("DropSlip3");CoinClick("SlipGroup6");CoinClick("ChooseSlip41");CoinClick("StoreSlip");CoinClick("PresentSlip3");
            Field("CurrentOffers").Text="*望 *能天使";CoinClick("CompareOffers");
            Check(!ItemsOf<Button>((UIElement)Content).Any(t=>t.Name.StartsWith("AddOffer")),"随机券不构造自选名单");
            GardenGrade(false,14);LayoutCash();
            Check(presented==null&&!gardenRite&&Field("CurrentOffers").Text==""&&GardenStash.Current(run).Length==3&&GardenStash.Slots(run)==null,
                "难度修改撤销出示，重核券面和上限，保留现有三张券");
        }
        {
            VisitGardenDemo(1,false);GardenGo(false,0);
            run.Difficulty=18;Garden.Aim=GardenBand.Seek;
            SetGardenBand(false,1);coachOffers="陈=0";
            var old=GardenBand.Selected(run);var stable=run.Map!.Signature();var ticket=GardenStash.Current(run);
            var item=GardenItem(Catalog.Items.Single(x=>x.id==GardenBand.Ids[4]),false);
            Snap("band-catalog",514,440,item);
            ItemsOf<Button>(item).Single(x=>x.Name=="ChooseGardenBand").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snap("band-entrance",968,620);
            Check(GardenBand.Selected(run)==4&&old==1&&run.Map?.Signature()==stable&&coachOffers=="陈=0"&&
                GardenStash.Current(run).SequenceEqual(ticket),"实点天师府保留券面与已留存的券，读图不变");
            Check(ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Text.Contains("本层分队另加 2")),
                "残识入口按本局档位显示");
            Undo();GardenGo(false,0);
            Check(GardenBand.Selected(run)==1&&run.Map?.Signature()==stable,"撤销分队切换退回花队");
            SetGardenBand(false,4);
            VisitGardenDemo(3,false);GardenGo(false,0);gardenNode=10;GardenGo(false,0);
            var candles=GardenData.Candle(run,run.Map!);
            var beforeRule=JsonSerializer.Serialize(run.Map);
            SelectGardenNode(14,false);Snap("edge-rule");
            Check(ItemsOf<TextBlock>((UIElement)Content).Single(x=>x.Name=="FieldBoundary").Text.Contains("尚未揭晓")&&
                run.Map!.nodes[14].type=="未明"&&beforeRule==JsonSerializer.Serialize(run.Map)&&run.Map.Garden!.Forecast.Length==0,"点边列给规则，保留问号，不加预测");
            string LightText(string key)=>ItemsOf<TextBlock>((UIElement)Content).Single(x=>x.Name==key).Text;
            Check(LightText("LightBudget").Contains("余 6")&&LightText("LightPath")=="D4 › C4 › B4 › A4","点 A4 查开路与剩余烛火");
            var noChange=JsonSerializer.Serialize(run);
            SelectGardenNode(7,false);Snap("light-first");
            string picked=LightText("LightFrom");
            ItemsOf<Button>((UIElement)Content).Single(x=>x.Name=="SwitchLight").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snap("light-other",968,620);previewHud=true;mode="地图";Snap("light-hud",1600,900,Hud());previewHud=false;mode="";
            Check(picked!=LightText("LightFrom")&&LightText("LightPath").EndsWith("E2")&&JsonSerializer.Serialize(run)==noChange,"开路换起步格不改地图、资源或本局历史");
            SelectGardenNode(20,false);LayoutCash();
            Check(LightText("LightMissing").Contains("灰线")&&!ItemsOf<Button>((UIElement)Content).Any(x=>x.Name=="SwitchLight"),"切换到缺线路径不留之前的起点");
            SelectGardenNode(10,false);
            Check(!ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Name=="FieldBoundary"),"离开边列就收起规则");
            Snap("band-ember",1280,794);Snap("band-compact",968,620);
            Check(ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Text.Contains("暗格不算已完成"))&&
                ItemsOf<TextBlock>((UIElement)Content).Any(x=>x.Text.Contains("另有 1 处同类")),"界园残识面板区分亮线和全清");
            previewHud=true;mode="地图";Snap("band-hud",1600,900,Hud());previewHud=false;mode="";
            Check(GardenData.Candle(run,run.Map!)==candles&&candles==run.Map!.Garden!.Candle,"局内查看分队不重复添加烛火");
        }
        if(GardenVisits.All is {} reels){
            var original=(run.Steps.Count,run.Roster.Count,run.Map?.Signature(),GardenData.Hope(run),GardenBand.Selected(run));
            gardenFilter=0;GardenGo(false,5);LayoutCash();
            var nav=ItemsOf<Button>((UIElement)Content).Single(b=>b.Content is TextBlock t&&t.Text=="天师府");
            nav.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));LayoutCash();
            string ReadCount()=>ItemsOf<TextBlock>((UIElement)Content).Single(z=>z.Name=="VisitCount").Text;
            void FindVisit(string term){
                ItemsOf<TextBox>((UIElement)Content).Single(z=>z.Name=="VisitInput").Text=term;
                CoinClick("VisitSearch");
            }
            Check(gardenFilter==8&&ReadCount().Contains("/   "+reels.Clips.Length+" 条"),"研习实点天师府，战例数一致");
            Snap("visits");Snap("visits-compact",968,620);
            CoinClick("VisitClip"+(reels.Clips.Length-1));
            Check(visitIndex==reels.Clips.Length-1&&ItemsOf<Button>((UIElement)Content).Count(x=>x.Name.StartsWith("VisitTime"))==reels.Clips.Last().Times.Length,"选择最后一条战例，复核全部时码入口");
            FindVisit("仙术杯 "+reels.Clips.Last().Bv.ToLowerInvariant());
            Check(visitIndex==0&&ReadCount().Contains("/   "+reels.Clips.Count(x=>x.Cup)+" 条"),"搜索选手视角和稿号，重置页内选中项");
            Snap("visits-cup");
            previewHud=true;mode="地图";Snap("visits-hud",1600,900,Hud());previewHud=false;mode="";
            FindVisit("没有这样的战例001");
            Check(ReadCount().Contains("/   0 条")&&!ItemsOf<Button>((UIElement)Content).Any(x=>x.Name.StartsWith("VisitTime")),"空结果不沿用前一段跳转按钮");
            CoinClick("VisitAll");
            Check(visitTerms==""&&ReadCount().Contains("/   "+reels.Clips.Length+" 条")&&
                 original==(run.Steps.Count,run.Roster.Count,run.Map?.Signature(),GardenData.Hope(run),GardenBand.Selected(run)),"查看、检索、还原不改变本局或日志");
        }
        Check(true,"四套界园页面尺寸与 Tab");
    }
}
