// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Sale=Tide.ForestExchange;
namespace Tide;

public sealed partial class Shell
{
    void CheckSaleWindow(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!example||!testing||target!=null)throw new InvalidOperationException();
        db.NewRun();
        run.GoldOverride=1;run.Lunch=null;run.HudStats["零件容量"]="8/12";run.Bag.Clear();
        Goods Part(string name,int value)=>new(name,"零件",value);
        var vine=Part("板藤",32);
        run.Bag.AddRange(new[]{vine,Part("回声玉米",4),Part("恋心草",4),Part("恋心草",4),
            Part("结构性原理",1),Part("老妈妈的融雪",1),Part("试作外骨骼",1),Part("一次性喷气背包",1),
            new Goods("装饰性佯谬","收藏品")});
        if(!Meal.Black){
            ok(Sale.SellOnly(run,0,16,0).IfSold==null&&Sale.ShelfNote(run)==""&&
               Sale.VineCost(run,"试作外骨骼",4,0)=="","其他主题不打开黄商报价");
            return;
        }
        run.Difficulty=16;
        {
            var trial=new Run{Id=132,Floor=2,Difficulty=16,GoldOverride=22};
            var bed=new Goods("空床","收藏品",id:"rogue_6_relic_cargo_3");
            trial.Bag.AddRange(new[]{Part("血橙",4),bed});
            trial.HudStats["零件容量"]="1/5";
            ForestMarketHints.Result BuyBed()=>ForestMarketHints.ForRun(trial,"标准引擎","加工品",6,
                new(22,0,Sale.Read(trial).Free,new[]{"血橙","空床"},ForestMarketHints.Goal.Fight,true,false,false));
            Sale.Plan SwapBed(string name)=>Sale.Compare(trial,0,1,name,4,0,null);
            var original=JsonSerializer.Serialize(trial);
            ok(BuyBed().Choice==ForestMarketHints.Verdict.Compare&&BuyBed().Terms.Contains("失去空床")&&
               !SwapBed("标准引擎").Detail.Contains("空床")&&SwapBed("多生苔藓").Detail.Contains("失去空床"),
               "空床 · 买一件跌破四格，换一件不变，换苔藓净占三格");
            ok(JsonSerializer.Serialize(trial)==original,"空床 · 买和换不改档");
            foreach(var (label,bad) in new[]{("错号",bed with{id="rogue_6_relic_cargo_2"}),("零层",bed with{Layers=0}),
                ("负层",bed with{Layers=-1}),("已耗",bed with{used=true}),("错类",bed with{type="支援道具"}),("异名",bed with{name="另一件"})}){
                trial.Bag[1]=bad;
                var suspect=BuyBed();
                ok(suspect.Choice==ForestMarketHints.Verdict.Compare&&!suspect.Terms.Contains("空床")&&!SwapBed("多生苔藓").Detail.Contains("空床"),
                    "空床 · 名单仍有同名时不凭"+label+"记录减费或提级");
            }
            trial.Bag[1]=bed with{id=""};
            ok(BuyBed().Terms.Contains("缺少编号")&&!SwapBed("多生苔藓").Detail.Contains("失去空床"),"空床 · 旧档先核对");
            trial.Bag[1]=bed;trial.HudStats["零件容量"]="1/4";
            original=JsonSerializer.Serialize(trial);
            var only=Sale.SellOnly(trial,0,1,0);
            var drop=Sale.SellOnly(trial,0,null,0);
            ok(only.IfSold==23&&only.Text.Contains("实际腾出")&&drop.IfSold==null&&drop.Text.Contains("丢弃，不计卖价")&&
               !BuyBed().Terms.Contains("空床")&&!SwapBed("标准引擎").Detail.Contains("空床"),"空床 · 三回四只看净腾格，未报价不入账");
            ok(JsonSerializer.Serialize(trial)==original,"空床 · 单卖和丢弃提示不改档");
            trial.HudStats["零件容量"]="2/4";
            ok(!Sale.SellOnly(trial,0,1,0).Text.Contains("空床"),"空床 · 件数不符先核箱位");
        }
        var b=Board.Preview(Catalog.Maps.Single(z=>z.id=="floor-2-09"));b.auto=true;b.source="窗口识别";
        foreach(var n in b.nodes){
            n.current=n.row==2&&n.col==3;
            n.type=n.current?"秘境行商":n.row==3&&n.col==4?"险路尽头":"空节点";
        }
        run.Floor=b.floor;run.Take(b);preview=null;chosen=-1;run.HudStats["行动力"]="3";
        var s=Meal.Edit(run);Meal.Stamp(s,b);s.Idea=5;s.Policy=3;s.ReserveGold=2;
        string at=Meal.Position(b.Here!);
        ok(Sale.ShelfNote(run)=="","没有确认影响格不套折价");
        s.Affected.Add(at);
        ok(Sale.ShelfNote(run).Contains("50%"),"本层受影响商店提示核实售价");
        s.DistrictCleared=true;ok(Sale.ShelfNote(run)=="","清源后不沿用旧折价");s.DistrictCleared=false;
        ok(Sale.Valuation(run.Bag)==(48,0),"零件共48是估价");
        var stop=Sale.SellOnly(run,0,16,0);
        ok(stop.IfSold==17&&stop.Text.Contains("留 2 后可用 15")&&stop.Text.Contains("到 36")&&stop.Text.Contains("不加丢弃"),"板藤按报价16仅加一次，另算未来增长");
        ok(Sale.SellOnly(run,2,2,0) is {IfSold:3} grass&&grass.Text.Contains("剩 1 株")&&grass.Text.Contains("漏怪")&&grass.Text.Contains("到 10"),"按单件核草仍有代价");
        ok(Sale.SellOnly(run,1,2,2).Text.Contains("进阶不算")&&Sale.SellOnly(run,7,1,0).Text.Contains("免行动力"),"玉米不能靠晋升，喷气背包有回程价值");
        var trade=Sale.Compare(run,2,2,"报废假肢",2,0,null);
        ok(trade.Advice==Sale.Decision.Save,"卖一件后若继续买会破预留");
        ok(Sale.SellOnly(run,0,null,0).IfSold==null&&Sale.SellOnly(run,0,-1,0).IfSold==null,"无报价不能算卖出");
        run.HudStats["零件容量"]="9/12";
        ok(Sale.SellOnly(run,0,16,0).IfSold==null,"缺一件先核对");run.HudStats["零件容量"]="8/12";
        run.Bag[0]=vine with{id="rogue_5_scrap_G_09"};
        ok(Sale.SellOnly(run,0,16,0).IfSold==null,"异主题ID退出");
        run.Bag[0]=vine with{used=true};run.HudStats["零件容量"]="7/12";
        ok(Sale.SellOnly(run,0,16,0).IfSold==null,"已消耗不出售");
        run.Bag[0]=vine;run.HudStats["零件容量"]="8/12";
        {
            var saleRun=new Run{Id=132,Floor=5,Difficulty=16,GoldOverride=36};
            saleRun.HudStats["零件容量"]="11/11";
            saleRun.Bag.AddRange(new[]{Part("回声玉米",70),Part("回声玉米",55),Part("生逝",22),
                Part("血橙",10),Part("无缘果",44),Part("报废轮子",1),Part("标准引擎",1),
                Part("气垫底座",1),Part("一次性喷气背包",1),Part("结构性原理",1),Part("鸣笛",1)});
            var snapshot=JsonSerializer.Serialize(saleRun);
            Sale.SalePreview Preview(int? actual)=>Sale.SellOnly(saleRun,2,actual,10);
            var sold=Preview(22);
            ok(sold.IfSold==58&&sold.Text.Contains("留 10 后可用 48")&&sold.Text.Contains("满箱变 10/11")&&
               sold.Text.Contains("空出 1 格")&&sold.Text.Contains("207 → 185")&&sold.Text.Contains("最后一件生逝"),
                "满箱 · 卖出末件生逝，空位、估价和下步扣锭分开");
            ok(Sale.RefreshIfSold(saleRun,2,22,10,8).Contains("最多可花 40 锭")&&
                Sale.RefreshIfSold(saleRun,3,10,10,8).Contains("最多可花 27 锭"),
                "满箱 · 卖血橙仍留生逝移动费，刷新另扣");
            ok(Preview(11).IfSold==47&&Preview(11).Text.Contains("207 → 185")&&
                !Preview(null).Text.Contains("空出")&&Preview(null).IfSold==null,
                "满箱 · 实价折半不把估价也折半，缺价不借钱或箱位");
            ok(snapshot==JsonSerializer.Serialize(saleRun),"满箱 · 反复试算不写本局");
            var orange=saleRun.Bag[3];
            saleRun.Bag[3]=Part("生逝",10);
            ok(!Preview(22).Text.Contains("最后一件")&&Preview(22).Text.Contains("下步扣 1 锭"),
                "满箱 · 同名两件只移出一件");
            saleRun.Bag[3]=orange with{value=null};
            ok(Preview(22).Text.Contains("空出 1 格")&&!Preview(22).Text.Contains("估价合计"),
                "满箱 · 任一估价未知，只报箱位和已核实价");
            saleRun.Bag[3]=orange with{id="rogue_4_relic_003"};
            ok(!Preview(22).Text.Contains("满箱变"),"满箱 · 混入异主题编号不承诺空格");
            saleRun.Bag[3]=orange;
            foreach(var size in new[]{"11","10/11","11/12","11/10","?"}){
                saleRun.HudStats["零件容量"]=size;
                ok(!Preview(22).Text.Contains("满箱变"),"满箱 · 容量未核或非满箱 "+size);
            }
        }
        {
            var cargo=new Run{Id=132,Floor=5,Difficulty=16,GoldOverride=29};
            cargo.HudStats["零件容量"]="11/11";
            var red=new Goods("悲伤的红","收藏品",id:"rogue_6_relic_cargo_2");
            cargo.Bag.AddRange(new[]{Part("血橙",2),Part("血橙",2),Part("血橙",10),Part("无缘果",44),
                Part("多生苔藓",6),Part("报废轮子",1),Part("标准引擎",1),Part("气垫底座",1),
                Part("一次性喷气背包",1),Part("结构性原理",1),Part("鸣笛",1),red,
                new Goods("树海贵宾套餐","收藏品"),new Goods("金酒之杯","收藏品")});
            string Red(int i=8,int? p=1)=>Sale.SellOnly(cargo,i,p,10).Text;
            var original=JsonSerializer.Serialize(cargo);
            var txt=Red();
            ok(txt.Contains("悲伤的红按 11→10 件")&&txt.Contains("+88%→+80%")&&
                txt.Contains("70→69")&&txt.Contains("+42%→+39%")&&txt.Contains("攻速增加 7 点"),
                "悲伤的红 · 六加工五自然，移走背包分别算件数、估值与到账");
            ok(Red(1,2).Contains("+88%→+80%")&&Red(1,2).Contains("70→68")&&
                Red(0,null).Contains("+88%→+80%")&&Sale.SellOnly(cargo,0,null,10).IfSold==null,
                "悲伤的红 · 同名自然物只算一件，缺价只看移出代价");
            ok(original==JsonSerializer.Serialize(cargo),"悲伤的红 · 预览不改账");
            foreach(var (label,item) in new[]{("层数不符",red with{Layers=8}),("零层",red with{Layers=0}),
                ("同名错号",red with{id="rogue_6_relic_cargo_3"}),("错类",red with{type="支援道具"}),
                ("旧档缺编号",red with{id=""}),("已用",red with{used=true})}){
                cargo.Bag[11]=item;
                ok(!Red().Contains("+88%"),"悲伤的红 · 不凭"+label+"推算");
            }
            cargo.Bag[11]=red with{Layers=11};
            ok(Red().Contains("+88%→+80%"),"悲伤的红 · 当前显示层数与件数吻合");
            cargo.Bag.Add(red);
            ok(!Red().Contains("+88%"),"悲伤的红 · 不叠重复记录");
            cargo.Bag.RemoveAt(cargo.Bag.Count-1);
            foreach(var size in new[]{"11","12/13","?"}){
                cargo.HudStats["零件容量"]=size;
                ok(!Red().Contains("+88%")&&Sale.VerifiedBox(cargo)==null,
                    "悲伤的红 · 容量或件数未核不计算 "+size);
            }
            cargo.HudStats["零件容量"]="11/11";
            cargo.Bag[4]=cargo.Bag[4] with{id="rogue_5_scrap_001"};
            ok(!Red().Contains("+88%")&&Sale.VerifiedBox(cargo)==null,"悲伤的红 · 异主题零件先核实");
        }
        {
            const string caster="预备干员-术师";
            var copy=new Run{Id=133,Floor=5,Difficulty=16};
            copy.HudStats["希望"]="5";
            copy.Roster.Add(caster);
            BossGuide.SetRank(copy,caster,0);
            var watch=Meal.Diagnose(copy,null);
            var beforeCopy=JsonSerializer.Serialize(copy);
            Meal.Quote ReadOne(string input,Meal.Voucher kind=Meal.Voucher.Normal)=>
                Meal.Compare(copy,watch,input,kind).Options.Single(x=>x.Name==caster);
            string marked="*"+caster+"=0";
            var seen=ReadOne(marked+" 梓兰=0");
            ok(seen.Verb=="同名待核"&&seen.Advice.Contains("入队且总人数增加")&&!seen.Spend&&seen.Price==0,
                "同名临招 · 先查入队和人数，不作进阶或可花希望建议");
            ok(ReadOne(marked,Meal.Voucher.Retrieved).Advice==seen.Advice,
                "同名临招 · 取回券仍核实本次入队");
            ok(!ReadOne(caster+"=0").Advice.Contains("同名临招")&&!ReadOne(caster+"=2").Advice.Contains("同名临招")&&
               !ReadOne(marked,Meal.Voucher.Emergency).Advice.Contains("同名临招"),
                "同名临招 · 未见临招标记、普通价或应急券不能借用");
            var conflict=Meal.Compare(copy,watch,marked+" "+caster+"=1");
            ok(conflict.Skipped.Length!=0&&!conflict.Options.Any(x=>x.Name==caster),
                "同名临招 · 两个标价冲突时保留原拦截");
            ok(beforeCopy==JsonSerializer.Serialize(copy),"同名临招 · 无论几次预览都不记入账本");
        }
        int ncase=0,errors=0;
        for(int cash=0;cash<=16;cash++)foreach(int? price in new int?[]{null,-1,0,1,2,16,32,100000})
        foreach(int? value in new int?[]{null,1,4,32,49,50})foreach(int reserve in new[]{0,1,2,5,17})
        foreach(bool present in new[]{false,true}){
            run.GoldOverride=cash;run.Bag[0]=vine with{value=value,used=!present};run.HudStats["零件容量"]=present?"8/12":"7/12";
            var calc=Sale.SellOnly(run,0,price,reserve);
            int? amount=present&&price>=0&&price<=99999-cash?cash+price:null;
            int floor=Math.Max(2,reserve);
            if(calc.IfSold!=amount||amount is int paid&&
                !calc.Text.Contains(paid>=floor?$"可用 {paid-floor}。":$"还差 {floor-paid}。"))errors++;
            ncase++;
        }
        ok(ncase==8160&&errors==0,"8160 组账户、实价、估价、预留、消耗分开，差异 "+errors);
        {
            Run BoxRun(int money){
                var r=new Run{Id=69,Floor=3,GoldOverride=money,Difficulty=16};
                r.Bag.AddRange(new[]{Part("板藤",410),Part("生逝",1),Part("生逝",1),Part("生逝",1) with{used=true}});
                r.HudStats["零件容量"]="3/12";
                return r;
            }
            void Audit(bool pass,string title)=>ok(pass,"售后预算 · "+title);
            var trial=BoxRun(9);
            var old=JsonSerializer.Serialize(trial);
            string Stop(int amount)=>Sale.SellOnly(trial,0,amount,10).Text;
            Audit(Stop(2).Contains("若卖出有 11 锭")&&Stop(2).Contains("还差 1 锭")&&!Stop(2).Contains("后可用"),"两件生逝先守住预留");
            Audit(Stop(3).Contains("没有余钱")&&Stop(4).Contains("最多可花 1 锭"),"留足与只剩一锭分开");
            Audit(Sale.SellOnly(trial,1,2,10).Text.Contains("下步扣 1 锭，没有余钱"),"卖掉一件后只算剩下的一件");
            Audit(Sale.RefreshIfSold(trial,0,16,10,12).Contains("合计最多可花 1 锭"),"估四百一十按售十六算");
            Audit(Sale.RefreshIfSold(trial,1,16,10,12).Contains("合计最多可花 2 锭"),"售生逝后的刷新按剩余件数算");
            Audit(Sale.RefreshIfSold(trial,3,8,0,4)==""&&Sale.RefreshIfSold(trial,2,null,0,4)==""&&
                Sale.RefreshIfSold(trial,0,0,0,null)==""&&Sale.RefreshIfSold(trial,-1,0,0,0)=="","耗尽或缺任一报价不联算");
            Audit(Sale.RefreshIfSold(trial,0,2,0,12).Contains("刷新还差 1 锭")&&Sale.Refresh(trial,12,0).Contains("刷新还差 3 锭"),"现款与模拟卖出绝不互借");
            Audit(Sale.RefreshIfSold(trial,0,8,10,8).Contains("单是预留就差 1 锭，再算下步生逝扣 2 锭，共差 3 锭")&&
                !Sale.RefreshIfSold(trial,0,2,10,12).Contains("不预支卖价"),"预留不足也标明再移动后的缺口");
            var mistyped=BoxRun(9);
            mistyped.Bag[2]=mistyped.Bag[2] with{id="mismatched"};
            Audit(Sale.SellOnly(mistyped,0,16,10).IfSold==null&&Sale.RefreshIfSold(mistyped,0,16,10,12)=="","生逝编号冲突拒报可花金额");
            Audit(JsonSerializer.Serialize(trial)==old,"只比价不改持有");
            trial.HudStats["零件容量"]="4/12";
            Audit(Sale.RefreshIfSold(trial,0,1,0,0)=="","数量不符先核对");
            trial=BoxRun(11);trial.Bag.Clear();trial.Bag.Add(Part("血橙",2));trial.HudStats["零件容量"]="1/12";
            Audit(Sale.RefreshIfSold(trial,0,2,0,12).Contains("最多可花 1 锭")&&
                Sale.RefreshIfSold(trial,0,2,1,12).Contains("没有余钱"),"刚好能刷未必能买两锭货");
        }
        run.Bag[0]=vine;run.GoldOverride=13;run.HudStats["零件容量"]="8/12";
        ok(Sale.VineCost(run,"报废假肢",2,0).Contains("从 32 到 36")&&Sale.VineCost(run,"结构性原理",2,0)==""&&
           Sale.VineCost(run,"报废假肢",12,0)=="","板藤不替代现金或伪造在售项目");
        run.GoldOverride=1;
        bagTab=1;Nav(2);string saved=JsonSerializer.Serialize(run);
        TWidget Locate<TWidget>(string uid) where TWidget:FrameworkElement{
            TWidget? Find(DependencyObject root){
                if(root is TWidget widget&&(widget.Uid==uid||System.Windows.Automation.AutomationProperties.GetName(widget)==uid))return widget;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                    var a=Find(VisualTreeHelper.GetChild(root,i));
                    if(a!=null)return a;
                }
                return null;
            }
            ((UIElement)Content).UpdateLayout();
            return Find((UIElement)Content)??throw new InvalidOperationException(uid);
        }
        void PickIndex(string id,int choice)=>((Action<int>)Locate<Button>(id).Tag)(choice);
        tap("黄商店");tap("换件试算");
        void Quote(int choice,string gold){
            PickIndex("换件出售",choice);var edit=Locate<TextBox>("本次卖价");
            ok(edit.Text=="","切换待售件清上次报价");edit.Text=gold;
        }
        Quote(1,"16");
        ok(EvidenceText("只卖不买").Contains("17 锭")&&EvidenceText("本店折价").Contains("50%"),"只卖停手不强行选商品");
        {
            var ticket=Locate<TextBox>("刷新实价");
            ticket.Text="12";
            string CompareRoll()=>EvidenceText("刷新预算");
            ok(CompareRoll().Contains("不卖，按当前余额")&&CompareRoll().Contains("刷新还差 11 锭")&&
               CompareRoll().Contains("若只卖这件")&&CompareRoll().Contains("合计最多可花 3 锭"),"售后预算 · 只卖与按原余额分支并列");
            page("sell-before-roll",1100,670);
            ticket.Text="17";
            ok(CompareRoll().Contains("还差 2 锭")&&!CompareRoll().Contains("合计最多可花"),"售后预算 · 改刷新价不留旧结论");
            ticket.Clear();
            ok(!CompareRoll().Contains("若只卖这件")&&EvidenceText("只卖不买").Contains("17 锭"),"售后预算 · 清刷新价保留独立卖单");
        }
        page("sell-without-buy",1100,670);Quote(3,"2");
        PickIndex("换件购入",1+Array.FindIndex(Catalog.Items.Where(x=>x.type=="零件").ToArray(),x=>x.name=="报废假肢"));
        Locate<TextBox>("本次买价").Text="2";
        ok(EvidenceText("只卖不买").Contains("剩 1 株")&&EvidenceText("换件建议").Contains("先留钱"),"卖后继续买提示风险，保留只卖余额");
        page("pause-swap",1366,768);tap("清空本次报价");
        ok(EvidenceText("只卖不买")==""&&Locate<TextBox>("本次卖价").Text=="","换货清空报价");
        ok(saved==JsonSerializer.Serialize(run),"完整试算不写持有、余额、路线");
        tap("收起换件");run.GoldOverride=13;
        PickIndex("换件购入",1+Array.FindIndex(Catalog.Items.Where(x=>x.type=="零件").ToArray(),x=>x.name=="一次性喷气背包"));
        Locate<TextBox>("本次买价").Text="8";
        ok(EvidenceText("板藤对照").Contains("付 8 锭"),"实际报价与估价分栏");
        page("vine-cost",1100,670);
        run.Bag[0]=vine with{value=44};Locate<TextBox>("本次买价").Text="4";
        ok(EvidenceText("板藤对照")==""&&EvidenceText("换件建议").Contains("重新核价"),"当前清单已变，弃用试算");
        tap("返回零件箱");
        var originalParts=run.Bag.ToArray();
        var originalGold=run.GoldOverride;
        run.Bag.Clear();
        run.GoldOverride=2;
        run.HudStats["零件容量"]="20/12";
        run.Bag.AddRange(new[]{Part("血蕈",20),Part("板藤",30),Part("板藤",70),Part("多生苔藓",17)});
        for(int k=0;k<16;k++)run.Bag.Add(Part(k%2==0?"枯苔藓球":"标准引擎",1));
        string priorBag=JsonSerializer.Serialize(run);
        var stopFull=Sale.SellOnly(run,0,20,0);
        ok(stopFull.IfSold==22&&stopFull.Text.Contains("19/12")&&stopFull.Text.Contains("仍超载 7 件"),"超载只卖一件，按实价算钱和剩余件数");
        ok(Sale.SellOnly(run,1,5,0) is {IfSold:7} first&&first.Text.Contains("估价 30")&&
           Sale.SellOnly(run,2,5,0) is {IfSold:7} second&&second.Text.Contains("估价 70"),"同名区分个体，估价不当卖价");
        ok(Sale.SellOnly(run,1,null,0).IfSold==null&&Sale.SellOnly(run,1,0,0).IfSold==2&&
            Sale.SellOnly(run,1,99998,0).IfSold==null,"超载缺价拒算，零价不涨钱，余额超界拒算");
        ok(Sale.Compare(run,0,20,"报废轮子",1,0,null).Advice==Sale.Decision.Verify,"只卖试算不放开超载换件");
        ok(Sale.OnPurchase(run,"多生苔藓",12,0,22) is string detail&&detail.Contains("板藤 2 株各 +16")&&
           detail.Contains("多生苔藓 1 株各 +4")&&detail.Contains("合计 +36")&&detail.Contains("仍要付 12 锭")&&
           detail.Contains("超载 12 件"),"苔藓和三个球按四次，只计原有零件，不把成长算成现金");
        ok(Sale.OnPurchase(run,"白模狗",4,0,6).Contains("合计 +9")&&Sale.VineCost(run,"白模狗",4,0)=="",
            "核过本页实价和余额，不能套用旧余额");
        ok(priorBag==JsonSerializer.Serialize(run),"超载报价不写入持有、预留和余额");
        foreach(string invalid in new[]{"12","19/12","0/12","20/0","-1","99999/12",""}){
            run.HudStats["零件容量"]=invalid;
            ok(Sale.SellOnly(run,0,20,0).IfSold==null&&Sale.OnPurchase(run,"白模狗",4,0,22)=="","超载核对明示件数与容量 "+(invalid==""?"空":invalid));
        }
        run.HudStats["零件容量"]="20/12";
        var oldSlot=run.Bag[14];
        run.Bag[14]=oldSlot with{id="rogue_5_scrap_G_09"};
        ok(Sale.SellOnly(run,0,20,0).IfSold==null&&Sale.OnPurchase(run,"白模狗",4,0,22)=="","其他槽的编号不符也先核清清单");
        run.Bag[14]=oldSlot;
        run.Bag[3]=run.Bag[3] with{used=true};
        run.HudStats["零件容量"]="19/18";
        ok(Sale.SellOnly(run,3,4,0).IfSold==null&&Sale.SellOnly(run,0,10,0) is {IfSold:12} one&&
           one.Text.Contains("18/18")&&one.Text.Contains("刚好满箱"),"消耗件不计数，最后一件清完恢复到满箱");
        ok(Sale.OnPurchase(run,"白模狗",4,0,6).Contains("合计 +8"),"去掉苔藓后只计两株板藤");
        run.Bag[3]=run.Bag[3] with{used=false};run.HudStats["零件容量"]="20/12";
        run.Bag[4]=Part("生逝",1);
        ok(Sale.OnPurchase(run,"白模狗",4,0,6)==""&&Sale.OnPurchase(run,"生逝",4,0,7)==""&&
           Sale.OnPurchase(run,"白模狗",4,0,7).Contains("合计 +9"),"持有和待买生逝都留一步，涨估价不能挤占预留");
        run.Bag[4]=Part("枯苔藓球",1);
        int attempts=0,failed=0;
        for(int cap=1;cap<=20;cap++)foreach(int seen in new[]{19,20,21})
        foreach(int quote in new[]{-1,0,1,4,20,99997,99998})foreach(int floor in new[]{0,2,23}){
            run.HudStats["零件容量"]=$"{seen}/{cap}";
            int? expected=seen==20&&quote>=0&&quote<=99997?2+quote:null;
            var actual=Sale.SellOnly(run,0,quote,floor);
            if(actual.IfSold!=expected||expected!=null&&cap<20&&(!actual.Text.Contains($"19/{cap}，")||
                cap<19&&!actual.Text.Contains($"仍超载 {19-cap} 件")))failed++;
            attempts++;
        }
        ok(attempts==1260&&failed==0,"1260 组已见件数、限额、卖价和保留边界");
        run.HudStats["零件容量"]="20/12";
        bagTab=1;Nav(2);
        string beforeSell=JsonSerializer.Serialize(run);
        tap("黄商店");tap("换件试算");Quote(1,"20");
        ok(EvidenceText("只卖不买").Contains("22 锭")&&EvidenceText("只卖不买").Contains("仍超载 7 件")&&
            EvidenceText("换件建议").Contains("实际成交后重读余额和箱位"),"超载零件箱实际入口能试卖");
        page("overweight-sale",1100,670);Quote(2,"5");
        ok(EvidenceText("只卖不买").Contains("估价 30")&&EvidenceText("只卖不买").Contains("7 锭"),"切换目标后只用新报价");
        ok(beforeSell==JsonSerializer.Serialize(run),"试卖只读，手动仍需重读余额");
        run.GoldOverride=22;Locate<TextBox>("本次卖价").Text="6";
        ok(EvidenceText("只卖不买")==""&&EvidenceText("换件建议").Contains("余额已变"),"出售后余额有变不复用旧货架");
        tap("清空本次报价");tap("收起换件");
        PickIndex("换件购入",1+Array.FindIndex(Catalog.Items.Where(x=>x.type=="零件").ToArray(),x=>x.name=="多生苔藓"));
        Locate<TextBox>("本次买价").Text="12";
        ok(EvidenceText("板藤对照").Contains("合计 +36")&&EvidenceText("换件建议").Contains("待核对"),"成长提示不放宽超载时的建议");
        page("overweight-valuation",1100,670);
        tap("返回零件箱");
        {
            // Two identically named moss pieces have different estimates. The
            // vendor's offer can also differ from either recorded estimate.
            var over=new Run{Id=132,Floor=6,Difficulty=16,GoldOverride=257};
            over.HudStats["零件容量"]="14/11";
            over.Bag.AddRange(new[]{Part("多生苔藓",17),Part("多生苔藓",5),
                Part("枯苔藓球",2),Part("枯苔藓球",2),Part("枯苔藓球",2),Part("枯苔藓球",2),
                Part("恋家果",20),Part("生逝",37),Part("生逝",37),Part("报废轮子",1),
                Part("标准引擎",1),Part("气垫底座",1),Part("力反馈方向盘",1),Part("鸣笛",1)});
            void AuditSale(bool success,string label)=>ok(success,"超载比较 · "+label);
            var snap=JsonSerializer.Serialize(over);
            Sale.SalePreview Fruit(int? amount)=>Sale.SellOnly(over,6,amount,10);
            var soldFruit=Fruit(20);
            AuditSale(soldFruit.IfSold==277&&soldFruit.Text.Contains("13/11")&&soldFruit.Text.Contains("仍超载 2 件")&&
                soldFruit.Text.Contains("129 → 109")&&soldFruit.Text.Contains("20 → 18")&&
                soldFruit.Text.Contains("下步扣 2 锭")&&soldFruit.Text.Contains("最多可花 265 锭"),"卖恋家果，超载、估价和移动预留分开");
            AuditSale(Fruit(10).IfSold==267&&Fruit(10).Text.Contains("129 → 109")&&Fruit(10).Text.Contains("下家卖价另看"),
                "折价不再从估价扣十锭");
            AuditSale(Fruit(0).IfSold==257&&Fruit(0).Text.Contains("129 → 109")&&Fruit(null).IfSold==null&&
                !Fruit(null).Text.Contains("129 → 109"),"零和没填不同，卖价未核不借收入");
            AuditSale(Sale.SellOnly(over,0,5,10).Text.Contains("129 → 112")&&Sale.SellOnly(over,1,5,10).Text.Contains("129 → 124"),
                "同名同报价也只减选中那件的估价");
            AuditSale(Sale.SellOnly(over,8,37,10).Text.Contains("129 → 92")&&Sale.SellOnly(over,8,37,10).Text.Contains("下步扣 1 锭"),
                "卖一件生逝仍保留另一件扣款");
            AuditSale(JsonSerializer.Serialize(over)==snap,"连续换报价不改现金、估价和件数");
            var fruit=over.Bag[6];var wheel=over.Bag[9];
            over.Bag[9]=wheel with{value=null};
            AuditSale(!Fruit(20).Text.Contains("估价合计")&&Fruit(20).Text.Contains("20 → 18")&&Fruit(20).IfSold==277,"另一件估价不明只计单件");
            over.Bag[9]=wheel;
            over.Bag[6]=fruit with{value=null};
            AuditSale(!Fruit(20).Text.Contains("估价合计")&&!Fruit(20).Text.Contains("20 → 18"),"卖价不能倒填这件的估价");
            over.Bag[6]=fruit with{value=1};
            AuditSale(!Fruit(20).Text.Contains("1 → -1")&&Fruit(20).Text.Contains("先核现值"),"接近零不推负估价");
            int pass=0;
            for(int n=3;n<=101;n++){
                over.Bag[6]=fruit with{value=n};
                var t=Fruit(20).Text;
                if(t.Contains($"基础估价 {n} → {n-2}")&&t.Contains("跌破 50")== (n is 50 or 51)&&
                   t.Contains($"合计 {109+n} → 109")&&!t.Contains("达到 50"))pass++;
            }
            AuditSale(pass==99,"仅单件五十或五十一的基础变化可能跨线");
            over.Bag[6]=fruit;over.HudStats["零件容量"]="13/11";
            AuditSale(Fruit(20).IfSold==null&&!Fruit(20).Text.Contains("20 → 18"),"箱内件数冲突，先暂停");
            over.HudStats["零件容量"]="14/11";over.Bag[6]=fruit with{id="rogue_6_scrap_G_08"};
            AuditSale(Fruit(20).IfSold==null,"同主题编号不一致也不试卖");
            over.Bag[6]=fruit;over.HudStats["零件容量"]="15/16";over.Bag.Add(Part("白模坎诺特",1));
            var sale=Sale.Compare(over,6,20,"报废轮子",2,10,null);
            AuditSale(sale.Detail.Contains("移动没有基础增值")&&!sale.Detail.Contains("不再成长")&&
                !sale.Detail.Contains("增长待核"),"恋家果不按待涨价提示");
            run.Bag.Clear();run.Bag.AddRange(over.Bag.Take(14));run.GoldOverride=257;
            run.HudStats["零件容量"]="14/11";bagTab=1;Nav(2);
            var beforePrice=JsonSerializer.Serialize(run);
            tap("黄商店");tap("换件试算");Quote(7,"20");
            var quoteText=EvidenceText("只卖不买");
            AuditSale(quoteText.Contains("129 → 109")&&quoteText.Contains("20 → 18")&&quoteText.Contains("仍超载 2 件")&&
                quoteText.Contains("277 锭"),"换件面板填卖价看估值与剩余超载");
            page("fruit-sale",1100,670);
            Quote(1,"5");
            AuditSale(EvidenceText("只卖不买").Contains("129 → 112")&&!EvidenceText("只卖不买").Contains("20 → 18"),"改选第一株不沿用恋家果");
            Quote(2,"5");
            AuditSale(EvidenceText("只卖不买").Contains("129 → 124")&&beforePrice==JsonSerializer.Serialize(run),"改选第二株更新估值，实账不动");
            tap("返回零件箱");
        }
        run.Bag.Clear();run.Bag.AddRange(originalParts);run.GoldOverride=originalGold;
        run.HudStats["零件容量"]="8/12";
    }
}
