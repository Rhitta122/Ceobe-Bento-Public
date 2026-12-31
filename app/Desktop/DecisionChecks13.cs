// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using D=Bento.Strategy.DecisionReview;
using Offer=Bento.Strategy.TeamRelics.Offer;
using P=Bento.Strategy.Place;
namespace Tide;

// Deterministic adversarial preferences test control flow, not play quality.
internal static class DecisionChecks13
{
    internal static void Run(Action<bool,string> ok){
        int theme=LunchCoach.Theme;
        var journal=new List<D.Outcome>();
        T Apply<T>(D.Task kind,Func<D.Frame,double[]?> scores,Func<T> read){
            journal.Clear();
            return D.Compare(theme,kind,scores,journal,read);
        }
        string Trace()=>string.Join(",",journal.Select(j=>j.Reason+"/"+j.Count));
        double[] Second(D.Frame f)=>f.Options.Select((v,i)=>i==1?1d:0d).ToArray();
        var run=new Run{Floor=3,Difficulty=12,GoldOverride=46};
        foreach(var name in new[]{"史尔特尔","卡达","麒麟R夜刀","能天使"}){
            run.Roster.Add(name);run.Team.Add(name);run.Elite[name]=2;
        }
        run.HudStats["目标生命值"]="8/12";run.HudStats["希望"]="4/12";
        var book=RelicBridge.View(run);
        var shelf=new RelicShelf(book.Catalog,book.All,null,new[]{"史尔特尔","卡达","麒麟R夜刀","能天使"}.Select(n=>new NameTag(n,true,Work:Role.Burst)),
            book.Scene with{Coins=46,Hearts=8,Ceiling=12},6);
        string initial=JsonSerializer.Serialize(run);
        var goods=Goods(shelf);
        ok(goods.Length>=2,"决策通路 · 确认适用候选 "+string.Join("/",goods.Select(x=>x.Candidate.Item.Name)));
        var free=goods.Select(x=>x with{Price=0}).ToArray();
        RelicLadder.Line[] Rank(Offer[] items)=>RelicLadder.RankSelection(shelf,items,null,null,null,true);
        string Id(RelicLadder.Line a)=>a.Pick.Entry.Candidate.Item.Id;
        string IDs(Offer[] a)=>string.Join("/",Rank(a).Select(Id));
        var original=Rank(free);string fallback=IDs(free);
        var alt=Apply(D.Task.Reward,Second,()=>Rank(free));
        ok(Id(original[0])!=Id(alt[0])&&journal.Single().Reason=="changed"&&IDs(free)==fallback,
            "决策通路 · 免费首选切换并撤回 "+Trace()+" "+string.Join(",",original.Select(x=>x.Label)));
        var aimed=Apply(D.Task.Reward,f=>f.Options.Select(o=>o.Key==Id(alt[0])?3d:0d).ToArray(),
            ()=>Rank(free.Reverse().ToArray()));
        ok(Id(aimed[0])==Id(alt[0]),"决策通路 · 反转奖励按物品而非位置");
        foreach(var cb in new Func<D.Frame,double[]?>[]{f=>null,f=>Array.Empty<double>(),f=>new double[f.Options.Count],
            f=>throw new InvalidOperationException(),f=>f.Options.Select(x=>double.NaN).ToArray()}){
            string ids=Apply(D.Task.Reward,cb,()=>IDs(free));
            ok(ids==fallback&&!D.On(theme,D.Task.Reward),"决策通路 · 不完整、同分或异常恢复 "+Trace());
        }
        foreach(var part in new[]{free[0] with{Confirmed=false},free[0] with{RequiredForGoal=true},free[0] with{Price=null},free[1]}){
            int times=0;var mixed=new[]{part,free[1],free[^1]};
            var a=Apply(D.Task.Reward,f=>{times++;return Second(f);},()=>IDs(mixed));
            ok(times==0&&a==IDs(mixed),"决策通路 · 有疑问、重复或前置不改奖励");
        }
        var shop=new MerchantBudget.Shop(theme,46,6,Hope:4);
        ShopChoice.Decision Plan(Offer[] set,MerchantBudget.Shop? config=null)=>
            ShopChoice.Decide(config??shop,0,false,false,shelf,RelicLadder.RankSelection(shelf,set,null,null,null,false));
        var prior=Plan(goods);
        var pick=Apply(D.Task.Store,f=>f.Options.Select(o=>o.Cost>0&&o.Cost!=prior.Price?100d-o.Cost:0d).ToArray(),()=>Plan(goods));
        ok(prior.First!=null&&pick.First!=null&&pick.Price!=prior.Price&&pick.Remaining==46-pick.Price&&
            pick.Keep>=6&&pick.Reason.Contains(pick.First.Pick.Entry.Candidate.Item.Name),
            "决策通路 · 整店跨价换件且重算余款 "+Trace()+" "+prior.Price+"→"+pick.Price+" "+string.Join("/",Rank(goods).Select(x=>x.Label+"-"+x.Pick.Priority)));
        var leave=Apply(D.Task.Store,f=>f.Options.Select(o=>o.Action=="leave"?1d:0d).ToArray(),()=>Plan(goods));
        ok(leave.First==null&&leave.Second==null&&leave.Price==0&&leave.Remaining==46&&Plan(goods).Price==prior.Price,
            "决策通路 · 主动留钱并撤回");
        foreach(var config in new[]{shop with{Short=true},shop with{Cash=null},shop with{Locked=true},shop with{Reserve=10}}){
            int times=0;
            var blocked=Apply(D.Task.Store,f=>{times++;return Second(f);},()=>Plan(goods,config));
            ok(times==0&&blocked.First==null,"决策通路 · 余额或状态不完整不重排");
        }
        var expensive=goods.Select(x=>x with{Price=41}).ToArray();
        ok(Apply(D.Task.Store,Second,()=>Plan(expensive)).First==null,"决策通路 · 不能花掉最后一锭预留");
        int called=0;
        Apply(D.Task.Store,f=>{called++;return Second(f);},()=>Plan(new[]{goods[0],goods[1]with{Price=null}}));
        ok(called==0,"决策通路 · 未知报价不能动用");
        ok(initial==JsonSerializer.Serialize(run),"决策通路 · 比较不记交易或领取");
        void Branch(Func<int> suggest){
            int old=suggest();
            int other=Apply(D.Task.Route,Second,suggest);
            ok(old>=0&&other>=0&&old!=other&&suggest()==old,
                "决策通路 · 可达首步切换并撤回 "+old+"→"+other+" "+Trace());
            ok(Apply(D.Task.Route,f=>null,suggest)==old,"决策通路 · 路线弃权恢复");
        }
        if(theme==6){
            var e=new Expedition{Here=0,Floor=2,Energy=5,Coins=14,Reserve=8,Hope=4,Life=6,
                Cells=new[]{new Cell(0,0,P.Clear),new Cell(0,1,P.Rest),new Cell(1,0,P.Merchant),new Cell(1,1,P.Exit)},
                Roads=new[]{new Road(0,1,false),new Road(0,2,false),new Road(1,3,false),new Road(2,3,false)}};
            Branch(()=>RoutePlanner.Plan(e).Best.Steps.FirstOrDefault()?.To??-1);
            ok(Apply(D.Task.Route,Second,()=>RoutePlanner.Plan(e with{Energy=null})).Best.Steps.Length==0,"决策通路 · 行动力缺失不生成通路");
        }else if(theme==5){
            var b=GardenData.Read<Board[]>("illustrations")[0];
            b.edges=new(){new[]{4,5},new[]{5,9}};b.Garden!.Paid=new[]{new[]{4,5}};b.Garden.Prices=new[]{4};
            b.nodes[4].type="紧急作战";b.nodes[9].type="作战";
            var r=new Run{Difficulty=18};r.Take(b);var g=GardenData.Info(r);
            g.Bound=true;g.OverLife=8;g.Reserve=4;r.HudStats["票券"]="7";
            Branch(()=>GardenPlan.Best(r,b).FirstOrDefault()?.First??-1);
            r.HudStats["票券"]="6";
            ok(Apply(D.Task.Route,Second,()=>GardenPlan.Best(r,b)).All(y=>y.First!=4),"决策通路 · 票不足不能纵移");
        }else{
            var r=new Run{Floor=3,Difficulty=-1};
            var b=new Board{ok=true,template=Catalog.Topic,floor=3,source="本地试算"};
            if(theme==4){r.Sarkaz=new(){Life=6};b.MindMap=new(){Meter=new(2,10,50)};}
            void Add(double x,double y,int col,string name)=>b.nodes.Add(new(){col=col,row=y<.5?0:1,
                x=x,y=y,type=name,current=b.nodes.Count==0});
            Add(.14,.46,0,"作战");Add(.49,.32,1,"作战");Add(.49,.59,1,"作战");Add(.84,.59,2,"作战");
            b.edges=new(){new[]{0,1},new[]{0,2},new[]{2,3},new[]{1,3}};
            Branch(()=>theme==3?SamiRoute.Solve(b,r,new(),0,0,2,false).Main?.First??-1:
                SarkazRoute.Find(r,b).Best?.First.Index??-1);
        }
    }
    internal static Offer[] Goods(RelicShelf shelf){
        // Find real per-theme direct effects for the same four-person lineup.
        // IDs differ across topics. Select by ID before assigning distinct prices.
        var eligible=shelf.Catalog.Where(MarketMargin.Known).OrderBy(x=>x.Id,StringComparer.Ordinal)
            .Where(x=>x.Grant==0&&!x.Parts.Any(y=>y.key is "immediate_cost" or "count_a_to_b" or "item_cover_set"))
            .Select(x=>new Offer(new Owned(x),6))
            .Where(x=>{
                var row=RelicLadder.RankSelection(shelf,new[]{x},null,null,null,false).FirstOrDefault();
                return row!=null&&MarketMargin.Priority(row)&&row.Grade is RelicLadder.Band.T1 or RelicLadder.Band.T2&&
                    !row.Minor&&!row.Promotion&&!row.Rescue&&!row.Inspect&&!ShopChoice.LifeRisk(shelf,x.Candidate.Item);
            }).Take(3).ToArray();
        return eligible.Select((x,i)=>x with{Price=6+4*i}).ToArray();
    }
}

public sealed partial class Shell
{
    // Same calculation and WPF controls as the player's whole-shop screen.
    internal void CheckMarketSwitch13(Action<bool,string> ok){
        if(!testing||!example||!offline||!Dispatcher.CheckAccess())throw new InvalidOperationException();
        var r=new Run{Floor=3,Difficulty=12,GoldOverride=46};
        foreach(var name in new[]{"史尔特尔","卡达","麒麟R夜刀","能天使"}){
            r.Roster.Add(name);r.Team.Add(name);r.Elite[name]=2;
        }
        r.HudStats["目标生命值"]="8/12";r.HudStats["希望"]="4/12";
        if(Catalog.Sui)GardenData.Info(r).GoldChecked=GardenData.Info(r).Bound=true;
        var shelf=RelicBridge.View(r,LunchCoach.Diagnose(r,LunchCoach.Target(r)));
        var roles=string.Join("/",shelf.Roster.Select(a=>a.Name+"="+a.Work));
        ok(shelf.Roster.Any(a=>a.Work!=Role.None),"整店界面 · 本局阵容由参谋识别职责 "+roles);
        var frozen=JsonSerializer.Serialize(r);
        var rows=DecisionChecks13.Goods(shelf).Select(o=>new Slot(Catalog.Items.Single(c=>c.id==o.Candidate.Item.Id),o.Price)).ToArray();
        ok(rows.Length>=2,"整店界面 · 已确认报价 "+string.Join("/",rows.Select(x=>x.Item.name)));
        var host=new Border();
        var market=new MarketFrame(r,Catalog.Topic,new Stall(rows,46),true);
        IEnumerable<FrameworkElement> Walk(DependencyObject node){
            if(node is FrameworkElement element)yield return element;
            foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
                foreach(var entry in Walk(child))yield return entry;
        }
        (string Choice,string Total) Paint(){
            CompareShelf(host,market,()=>true,()=>{});
            string Label(string key)=>Walk(host).OfType<TextBlock>().First(x=>x.Uid=="整店 · "+key).Text;
            return (Label("选择"),Label("总价"));
        }
        var journal=new List<D.Outcome>();
        var baseline=Paint();
        var before=market.Quote;
        foreach(var unsafeQuote in new[]{before with{ButtonUnknown=true},before with{Short=true},before with{Detail=true}}){
            var uncertain=new MarketFrame(r,Catalog.Topic,unsafeQuote,true);
            var q=QuoteShopFor(r,unsafeQuote);
            int calls=0;
            D.Compare(LunchCoach.Theme,D.Task.Store,f=>{calls++;return null;},journal,()=>MarketChoice(uncertain,q));
            ok(calls==0,"整店界面 · 未知按钮、余额不足或仅有详情不作整店改选");
        }
        journal.Clear();
        var other=D.Compare(LunchCoach.Theme,D.Task.Store,
            f=>f.Options.Select(o=>o.Action=="buy"&&o.Key!=f.Options[0].Key?1.0/(1+o.Cost):0d).ToArray(),journal,Paint);
        var key=journal.Single().Selected;
        var item=rows.FirstOrDefault(x=>x.Item.id==key);
        ok(item!=null&&other.Choice.Contains(item.Item.name)&&other.Choice!=baseline.Choice&&
           other.Total.Contains("余 "+(46-item.Price)+" 锭"),"整店界面 · 实际选择与余款 "+baseline.Choice+" → "+other.Choice+" "+other.Total+" "+journal.Single().Reason);
        var leave=D.Compare(LunchCoach.Theme,D.Task.Store,
            f=>f.Options.Select(o=>o.Action=="leave"?1d:0d).ToArray(),journal,Paint);
        ok(leave.Total.Contains("保留随身锭")&&leave.Choice.Contains("留钱")&&Paint()==baseline&&
           frozen==JsonSerializer.Serialize(r),"整店界面 · 留钱、撤回、确认未写入");
    }
}
