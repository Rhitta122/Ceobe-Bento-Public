// SPDX-License-Identifier: AGPL-3.0-only
using System.Windows.Automation;
using Gate=Tide.LunchCoach;
using P=Bento.Strategy.Reconstruction;
namespace Tide;

internal static class ShopFixChecks13
{
    internal static void Run(Action<bool,string> ok){
        var stock=new P.Stock(3,66,19,0,0,false,false,false);
        var gate=Gate.GatePrice(stock,16)!;
        Gate.GateComparison Pair(int amount,bool urgent=false,bool ticket=false)=>
            Gate.CompareGate(gate,amount,urgent,ticket,false,"");
        ok(gate.Saves&&Pair(8).Prefer&&Pair(8).Detail.Contains("合付 24 锭，余 42 锭")&&
            Pair(8).Detail.Contains("失去单买"),"萨米 · 合付后低于 50，不能沿用单买减负");
        ok(!Pair(8,true).Prefer&&Pair(8,true).Detail.Contains("救急"),"萨米 · 救急不被重构压掉");
        ok(!Pair(8,false,true).Prefer&&!Pair(8,false,true).Detail.Contains("合付"),"萨米 · 券价不明不合算");
        ok(!Gate.CompareGate(gate,8,false,false,false,"持锭掉档").Prefer,"萨米 · 持锭掉档需再核");
        ok(!Gate.CompareGate(gate,16,false,false,true,"").Prefer,"萨米 · 不重复计爱");
        var helm=Gate.GatePrice(stock with{Helm=true,Coins=24,HoldCoins=1},16)!;
        ok(Gate.CompareGate(helm,8,false,false,false,"").Detail.Contains("还差 1 锭"),"萨米 · 预留差一锭，返款不预支");
        ok(Gate.CompareGate(helm,7,false,false,false,"").Detail.Contains("余 1 锭，预计 0 项"),"萨米 · 持盔不再扣 50");
        ok(!Gate.GatePrice(stock with{Gift=true},16)!.Saves&&
            !Gate.GatePrice(stock with{Coins=65},16)!.Saves,"萨米 · 已有赠礼或单买差一锭不催买");
        ok(Gate.GatePrice(stock,null)!.After==null&&Gate.GatePrice(stock with{Hope=null},16)!.After==null,
            "萨米 · 缺价或缺希望不虚报减负");
    }
}

public sealed partial class Shell
{
    // Detached WPF controls and fresh in-memory runs. Never create or
    // replace a journal row, open a game window, or invoke a capture.
    internal void CheckShopFix13(Action<bool,string> ok){
        if(!testing||!example||!offline||!Dispatcher.CheckAccess())throw new InvalidOperationException("仅限离线独立演示");
        var r=new Run{Floor=3,GoldOverride=99};
        var host=new Border();
        IEnumerable<FrameworkElement> Walk(DependencyObject node){
            if(node is FrameworkElement element)yield return element;
            foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                foreach(var entry in Walk(child))yield return entry;
        }
        T Find<T>(string key) where T:FrameworkElement=>Walk(host).OfType<T>()
            .FirstOrDefault(b=>b.Uid==key||AutomationProperties.GetName(b)==key)
            ??throw new InvalidOperationException("未找到控件 "+key);
        void Click(string key)=>Find<Button>(key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        string Label(string key)=>Find<TextBlock>(key).Text;
        string Before()=>JsonSerializer.Serialize(r);
        if(LunchCoach.Black){
            r.HudStats["零件容量"]="0/14";r.HudStats["行动力"]="5";
            var before=Before();
            var sheet=new MechanicSheet(MechanicMode.Buy,new[]{new PartOffer(1,"标准引擎",10)},3);
            var frame=new MarketFrame(r,Catalog.Topic,new Stall(Array.Empty<Slot>(),12){Mechanic=sheet},false){PartsStable=true};
            bool valid=true;
            host.Child=ReviewMechanic(frame,sheet,()=>valid,()=>{});
            var fee=Find<TextBox>("黄店当页刷新费");
            ((Action<int>)Find<Button>("黄店下一步").Tag)(1);
            void Reach()=>Click("黄店核实可达1");
            void Check()=>Click("黄店确认当前页");
            string Why()=>Label("黄店理由1");
            string Header()=>Label("黄店刷新后手");
            Reach();
            ok(Why().Contains("可动用 9 锭，同价货还差 1 锭"),"黄店 · 首读 3");
            var stale=Find<Button>("黄店核实可达1");
            fee.Text="5";
            ok(Label("黄店建议1").Contains("待核对")&&!Header().Contains("刷新后"),"黄店 · 编辑即撤回");
            Check();stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ok(!Why().Contains("同价货还差"),"黄店 · 旧路线控件不能恢复已撤回的可达性");
            Reach();
            ok(Header().Contains("最多可花 7 锭")&&Why().Contains("可动用 7 锭，同价货还差 3 锭")&&
                Label("黄商店读数").Contains("已手动"),"黄店 · 3 改 5 后页首和单件一致");
            foreach(string text in new[]{"","2?","0","1"}){
                fee.Text=text;Check();Reach();
                ok(!Why().Contains("同价货还差")&&Header().Contains(text==""||text=="2?"?"刷新费待核":
                    text=="0"?"最多可花 12 锭":"最多可花 11 锭"),"黄店 · 清空、残价、免费与二次核对 "+text);
            }
            valid=false;
            var fresh=sheet with{Refresh=null};
            host.Child=ReviewMechanic(new MarketFrame(r,Catalog.Topic,new Stall(Array.Empty<Slot>(),12){Mechanic=fresh},false)
                {PartsStable=true},fresh,()=>true,()=>{});
            fee.Text="7";
            ok(Find<TextBox>("黄店当页刷新费").Text==""&&Header().Contains("刷新费待核")&&before==Before(),
                "黄店 · 换页不借旧值，试算不入账");
        }else if(Catalog.Sami){
            r.Difficulty=12;r.Roster.Add("能天使");r.Team.Add("能天使");r.Elite["能天使"]=2;
            r.HudStats["希望"]="3/30";r.HudStats["抗干扰指数"]="3";r.HudStats["目标生命值"]="8/17";
            EndingRoute.Set(r,new[]{4});
            var before=Before();
            Slot Item(string name,int price)=>new(Catalog.Items.Single(x=>x.name==name),price);
            var shelf=new Stall(new[]{Item("安玛的爱",16),Item("玻璃小鸟",8),Item("红色蝴蝶结",4)},66);
            var frame=new MarketFrame(r,Catalog.Topic,shelf,true){
                Estimate=new Bento.Strategy.MerchantBudget.Shop(3,66,0,Hope:3,Want:9)};
            CompareShelf(host,frame,()=>true,()=>{});
            ok(Label("整店 · 选择").Contains("安玛的爱")&&Label("整店 · 合付").Contains("合付 28 锭，余 38 锭")&&
                Label("整店 · 常规").Contains("玻璃小鸟")&&Before()==before,"萨米 · 真实整店入口并列两件常规货和重构，不写档");
            EndingRoute.Set(r,Array.Empty<int>(),true);CompareShelf(host,frame,()=>true,()=>{});
            ok(!Walk(host).Any(x=>x.Uid=="整店 · 合付")&&Label("整店 · 选择").Contains("玻璃小鸟"),
                "萨米 · 同架撤回四结局恢复常规");
        }else if(Catalog.Sui){
            r.Floor=10;r.GoldOverride=30;
            var g=GardenData.Info(r);g.GoldChecked=g.Bound=true;g.Reserve=2;r.HudStats["票券"]="14";
            var before=Before();
            ok(GardenMarket.DeepHint(r,1,out _).StartsWith("票券")&&GardenFuel.Options(r,1,2)[0].Tickets==6&&before==Before(),
                "界园 · 同收益时票有余量，单次和连换均保锭");
            r.HudStats["票券"]="13";
            ok(GardenMarket.DeepHint(r,1,out _).StartsWith("锭"),"界园 · 扣预留后不足另 6 票，保票");
            r.HudStats["票券"]="14";g.Aim="补票券";
            ok(GardenMarket.DeepHint(r,1,out _).StartsWith("锭"),"界园 · 玩家明确补票时保票");
            g.Redeemed=GardenMarket.Gold;
            ok(GardenMarket.DeepHint(r,1,out _).StartsWith("票券"),"界园 · 追加锭净增不同，不当同价");
            r.GoldOverride=0;g.Redeemed=GardenMarket.Ticket;g.OverLife=15;
            EndingRoute.Set(r,new[]{4});
            ok(GardenMarket.DeepHint(r,1,out _).Contains("无封长盒")&&GardenFuel.Options(r,1,2).Length==0,
                "界园 · 换后只剩五生命，保留长盒与存活余量");
            g.OverLife=16;
            ok(GardenMarket.DeepHint(r,1,out _).StartsWith("生命")&&GardenFuel.Options(r,1,2)[0].Life==10,
                "界园 · 换后六生命足够支付长盒并存活");
            g.OverLife=15;EndingRoute.Set(r,Array.Empty<int>(),true);
            ok(GardenMarket.DeepHint(r,1,out _).StartsWith("生命"),"界园 · 撤回长盒目标解除预留");
        }
    }
}
