// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    static LunchCoach.GateComparison ShopGate(QuoteBoard q,LunchCoach.GateOffer gate,ShopChoice.Decision plan){
        bool included=plan.First?.Pick.Entry.Candidate.Item.Name=="安玛的爱"||
            plan.Second?.Pick.Entry.Candidate.Item.Name=="安玛的爱";
        bool urgent=plan.First is {Rescue:true} or {Grade:RelicLadder.Band.T0};
        int? money=q.Data.Scene.Coins;
        string loss=gate.Price>0?ShopChoice.Loss(q.Data,money,money-gate.Price):"";
        var result=LunchCoach.CompareGate(gate,plan.Price,urgent,plan.VoucherReview,included,loss);
        int? combined=money-plan.Price-gate.Price;
        if(!included&&!plan.VoucherReview&&plan.Price>0&&gate.Stock is {} s&&combined>=s.HoldCoins&&
            ShopChoice.Loss(q.Data,money,combined) is {Length:>0} warning)
            result=result with{Detail=result.Detail+"合付时"+warning.Trim()};
        return result;
    }
    // Scoped to a single reading. No setting, user cash or inventory is mutated.
    void CompareShelf(Border host,MarketFrame active,Func<bool> valid,Action close)
    {
        var run=active.Owner;
        var snapshot=active.Quote;
        bool Live()=>valid()&&ReferenceEquals(active.Quote,snapshot)&&
            !snapshot.Short&&!snapshot.Detail&&!LunchCoach.ChainLocked(run);
        void Draw(){
            if(!Live())return;
            UIElement? comparison=null;
            bool Visible()=>Live()&&comparison!=null&&ReferenceEquals(host.Child,comparison);
            var q=QuoteShopFor(run,snapshot);
            var plan=MarketDecision(active,q);
            var first=plan.First?.Pick.Entry;
            var next=plan.Second?.Pick.Entry;
            var back=Named(Pill("回到商品",()=>{if(Visible())close();},false,true,32),"整店 · 返回");
            var head=Pair(T(Skin.Name+"   /   整店比较",18,Skin.Light,true),back);
            string source=active.Paused?"已暂停 · 上次货架":active.File?"截图试算":"窗口读取";
            int? money=snapshot.Money;
            var balance=WrapText(source+"  "+active.Seen.ToString("HH:mm:ss")+"    /    随身 "+(money?.ToString()??"待核")+
                " 锭    /    必留 "+q.Data.Reserve+" 锭    /    只比较已读到的藏品",13,Skin.Dim);
            balance.Uid="整店 · 余额";
            TextBlock Line(string title,string words,string tint,int size=14){
                var b=WrapText(words,size,tint,M(0,3,0,2));b.Uid="整店 · "+title;return b;
            }
            var page=V();
            string budget=active.Loot?"本页按已核 0 锭比较。未计入背包，随身锭不变。":first==null?"保留随身锭，不自动投资":
                (plan.VoucherReview?"先付这一笔":plan.Shared?"任选一件":next==null?"只买这一件":"两件均按当前价")+
                "   /   花 "+plan.Price+" 锭   /   余 "+plan.Remaining+" 锭   /   至少留 "+plan.Keep+" 锭";
            var gate=GateOnShelf(active,q);
            var comparisonGate=gate==null?null:ShopGate(q,gate,plan);
            bool preferGate=comparisonGate?.Prefer==true;
            if(gate!=null&&!preferGate)page.Children.Add(Line("重构","重构单买试算    /    "+gate.Advice,Skin.Accent));
            var explanation=preferGate?
                V(Line("选择",comparisonGate!.Lead,Skin.Accent,19),
                  Line("重构",gate!.Advice,Skin.Light,15),
                  Line("理由","改走别的结局或需立即补强，改看常规方案。",Skin.Second)):
                V(Line("选择",(gate==null?"":"常规方案    /    ")+plan.Reason,Skin.Accent,19),
                  Line("总价",budget,Skin.Light,15),Line("理由",plan.Detail,Skin.Light),Line("改选",plan.Switch,Skin.Dim,13));
            if(preferGate&&RelicBridge.Here.FirstOrDefault(i=>i.Name=="安玛的爱") is {} goalItem)
                PickArt.Lead(explanation,PickArt.Relic(goalItem,54),2);
            if(preferGate&&first!=null){
                explanation.Children.Add(Line("常规","常规方案    /    "+plan.Reason,Skin.Light,15));
                explanation.Children.Add(Line("总价",budget,Skin.Light));
                explanation.Children.Add(Line("改选",plan.Detail+" "+plan.Switch,Skin.Dim,13));
            }
            if(comparisonGate is {Detail.Length:>0})
                explanation.Children.Add(Line("合付",comparisonGate.Detail+" 只按现钱，不预支收入。",Skin.Second));
            if(first!=null&&!preferGate&&!plan.Shared)
                PickArt.Shelf(explanation,first.Candidate.Item,first.Price,next?.Candidate.Item,next?.Price);
            if(first!=null&&next!=null)
                explanation.Children.Add(Line("顺序","先确认第一笔，未到账的收益不能抵价。",Skin.Second));
            page.Children.Add(Boxed(explanation,Skin.Tile,0,13,null,Skin.Accent));page.Children.Add(Gap(7));
            void Option(string title,string shortName,string note){
                var sub=Line(shortName,note,Skin.Light);
                page.Children.Add(Boxed(V(T(title,14,Skin.Second,true),sub),Skin.Tile,0,11));page.Children.Add(Gap(5));
            }
            if(active.Loot){
                Option("01    /    离店前","留钱",plan.Leave);
                Option("02    /    再核对","战后","刷新、投资和取锭不计入这次比较。另核实坎诺特离开状态。");
                host.Child=comparison=Boxed(Area(V(head,balance,Rule(8)),Scroll(page),Rule(7)),Skin.Canvas,0,15);
                return;
            }
            Option("01    /    留钱离店","留钱",plan.Leave);
            Option("02    /    现在刷新","刷新",plan.Refresh);
            Option("03    /    投资一笔","投资",plan.Deposit);
            var controls=new WrapPanel();
            void Toggle(string title,string tag,bool flag,Action flip){
                var b=Pill((flag?"✓  ":"")+title,()=>{if(Visible()){flip();ShelfEdited(host);Draw();}},flag,true,32);
                b.Margin=M(0,0,7,5);controls.Children.Add(Named(b,"整店 · "+tag));
            }
            Toggle("已确认最后一家","末店",active.LastShop,()=>active.LastShop=!active.LastShop);
            Toggle("已核可投 1 锭存 1","本笔",active.CanInvest,()=>active.CanInvest=!active.CanInvest);
            var funds=Named(Pill("刷新与取锭",()=>{if(Visible())PlanShelf(host,active,QuoteShop(snapshot),valid,close);},true,true,32),"整店 · 筹款");
            page.Children.Add(WrapText("这三项都从进店现钱分别算。新货预算、招募希望和存款可在「刷新与取锭」核对。",13,Skin.Dim,M(0,3)));
            host.Child=comparison=Boxed(Area(V(head,balance,Rule(8)),Scroll(page),V(Rule(7),Pair(controls,funds))),Skin.Canvas,0,15);
        }
        Draw();
    }
}
