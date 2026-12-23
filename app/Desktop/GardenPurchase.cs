using static Tide.V2;
namespace Tide;
// Conditional calculation only. A visit, even to buy a second serving,
// does not create two route steps. No stock, discounts or drops are assumed.
internal static class GardenPurchase
{
    internal sealed record Plan(int Meals,int Health,int? Ingots,int Fire,int? Gains,int? Market);
    internal sealed record Quote(Plan? Plan,string Why);
    // Only direct shelf prices. No expression evaluator or inferred discounts.
    internal static bool Total(string text,out int? sum,out int count){
        sum=null;count=0;
        if(string.IsNullOrWhiteSpace(text))return true;
        if(text.Length>96)return false;
        var terms=text.Replace('＋','+').Split('+');
        int s=0;
        foreach(string part in terms){
            string p=part.Trim();
            if(p.Length is 0 or >3||p.Any(x=>x<'0'||x>'9')||!int.TryParse(p,out int n)||n+s>999)return false;
            s+=n;
        }
        sum=s;count=terms.Length;return true;
    }
    internal static Quote Preview(Run r,Board b,int shop,int price,int keep){
        Quote Stop(string s)=>new(null,s);
        if(r.Done||r.Floor!=b.floor||b.floor<9||!b.Valid()||b.Garden!.Notice||r.Map?.Signature()!=b.Signature())
            return Stop("请按本局当前残识地图核对。");
        if(shop<0||shop>=b.nodes.Count||b.nodes[shop].type!="易与"||price is <0 or >999||keep is <1 or >999)
            return Stop("请核对店铺、总价与保留生命。");
        var open=GardenPlan.LitOptions(b);
        if(!open.Contains(shop))return Stop("该处易与还没有可直达的亮线证据。");
        if(GardenData.Candle(r,b) is not int fire||fire<1)return Stop("首步需要可用烛火。");
        if(GardenData.Life(r) is not int hp||hp is <1 or >999)return Stop("先核实目标生命。护盾不能支付。");
        int? cash=GardenMarket.Ingots(r);
        if(hp-price>=keep)return new(new(0,hp-price,cash,fire-1,0,null),
            $"直去 {GardenData.Pos(b.nodes[shop])}。购后余 {hp-price} 生命、{fire-1} 烛火，不必为这笔先买回复。");
        if(b.floor==10)return Stop("生命不足。今昔境的故肆只能换烛火。");
        int market=open.FirstOrDefault(k=>b.nodes[k].type=="故肆",-1);
        if(market<0)return Stop("生命不足，暂未看见已接通的故肆。");
        if(fire<2)return Stop("还得先去故肆。余火只够一处，本次无法连走两处。");
        if(r.Garden?.LifeCap is not int cap||cap<hp||cap>999)return Stop("请在资源页核对生命上限，才能算找余果腹。");
        if(price+keep>cap)return Stop($"即使回满 {cap}，支付后也留不够 {keep} 生命。");
        int meals=(price+keep-hp+5)/6;
        if(meals>2)return Stop("一次故肆最多两份，仍不够。先核对其他回复来源。");
        int cost=meals*10;
        if(cash is not int gold)return Stop($"至少需 {meals} 份。请按本次余额核实 {cost} 锭。");
        if(gold<cost)return Stop($"至少需 {meals} 份，还缺 {cost-gold} 锭。");
        var budget=GardenMarket.Budget(r);
        if(budget.DipsInto(cost))return Stop($"回复需 {cost} 锭，会动用预留。"+budget.Status);
        int heal=Math.Min(6*meals,cap-hp),left=hp+heal-price;
        string note=$"若有找余果腹，先到 {GardenData.Pos(b.nodes[market])} 买 {meals} 份，实回 {heal}。再到 {GardenData.Pos(b.nodes[shop])}，购后余 {left} 生命、{gold-cost} 锭、{fire-2} 烛火。";
        return new(new(meals,left,gold-cost,fire-2,heal,market),note);
    }
}
public sealed partial class Shell
{
    void GardenShopPreview(StackPanel side,Board b,int selected,bool game,Dictionary<int,Border> stops){
        var guard=GardenBalanceGuard(run);
        var price=GardenNumberBox(null,"同店生命标价，可输入 4+2",88);price.Name="GardenBuyPrice";price.MaxLength=0;
        var keep=GardenNumberBox(1,"购后至少留几点生命",47);keep.Name="GardenBuyHold";
        var note=WrapText("",13,Sub,M(0,6));note.Name="GardenBuyAdvice";
        void Flag(int pos,string label){
            if(!stops.TryGetValue(pos,out var pin))return;
            pin.Child=Center(label,17,Skin.InkOnAccent,true);
            pin.Visibility=Visibility.Visible;
        }
        void Show(){
            foreach(var pin in stops.Values)pin.Visibility=Visibility.Collapsed;
            if(!guard(run)){
                note.Text="地图或余额变动，请重开当前格。";note.Foreground=C(Amber);return;
            }
            if(!GardenPurchase.Total(price.Text,out var p,out int count)||!GardenNumber(keep.Text,999,out var k)||k==0){
                note.Text="按标价输入，如 4+2。合计 0 到 999，保留 1 到 999。";note.Foreground=C(Amber);return;
            }
            if(p==null||k==null){
                note.Text="填同店标价，如 4+2。只算一次到店，折后按实价填。";note.Foreground=C(Sub);return;
            }
            var q=GardenPurchase.Preview(run,b,selected,p.Value,k.Value);
            if(q.Plan?.Market is int first){Flag(first,"1");Flag(selected,"2");}
            else if(q.Plan!=null)Flag(selected,"1");
            note.Text=(count>1?$"{count} 件共 {p.Value} 生命。":"")+q.Why;note.Foreground=C(q.Plan==null?Amber:Skin.Second);
        }
        price.TextChanged+=(_,_)=>Show();keep.TextChanged+=(_,_)=>Show();
        var group=V(T("买前试算    /    目标生命",13,Skin.Accent,true,M(0,0,0,6)),
            H(T("总价  ",13,Ink),price,T("    留  ",13,Ink),keep),note);
        if(b.floor==9){
            var box=Pill("无封长盒原价 5",()=>price.Text="5",false,true,29,6);box.Name="GardenBuyBox";
            group.Children.Add(MarginOf(H(box,MarginOf(Pill("资源核对",()=>GardenGo(game,1),false,true,29,6),M(6))),M(0,6)));
        }else group.Children.Add(MarginOf(Pill("资源核对",()=>GardenGo(game,1),false,true,29,6),M(0,6)));
        Show();
        side.Children.Add(MarginOf(Boxed(group,Skin.Tile,0,9),M(0,8)));
        side.Children.Add(WrapText("数字标出试算顺序。请核对库存与标价，未扣账。",12,Muted,M(0,5)));
    }
}

