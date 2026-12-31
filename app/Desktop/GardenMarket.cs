using static Tide.V2;
namespace Tide;

// Prices are from the Chinese choice table, checked by counterprobes.py.
// A quote can use only resource readings confirmed for this board. It
// never spends anything and never marks an exchange as completed.
internal static class GardenMarket
{
    internal const int Ticket=1,Gold=2,Life=4,Shield=8;
    internal sealed record Quote(int Kind,string Name,int Price,int Reward,bool Used,int? Remaining,bool? Enough,string Note){
        internal int Net=>Reward-1;
    }
    internal static int? Ingots(Run r)=>r.Garden?.GoldChecked==true?r.Gold:r.AutoNumber("源石锭");
    internal static LunchCoach.Wallet Budget(Run r)=>LunchCoach.Purse(r,Ingots(r));
    internal static int? Shields(Run r)=>r.Garden?.ShieldChecked==true?GardenData.Stat(r,"护盾"):r.AutoNumber("护盾");
    internal static Quote[] Choices(Run r){
        var g=r.Garden;
        int lifeFloor=Catalog.Sui&&r.Floor==10?Math.Max(1,RouteRead.For(r,5).LifeNeeded):1;
        Quote Offer(int kind,string name,int? balance,int cost,int hold){
            bool marked=((g?.Redeemed??0)&kind)!=0;
            bool over=marked&&kind!=Gold;
            int reward=marked&&kind==Gold?2:3;
            int? left=balance-cost;
            bool? ok=over?false:left is null?null:left>=hold;
            string hint=over?"本局已记":ok==null?"余额待核":left<0?"差 "+(-left):ok==true?"余 "+left:
                kind==Life?left==0?"不能付到 0":"无封长盒需留 "+hold+" 生命":"会占用预留";
            return new(kind,name,cost,reward,over,left,ok,hint);
        }
        return new[]{
            Offer(Ticket,"票券",GardenData.Ticket(r),6,Math.Max(0,g?.Reserve??0)),
            Offer(Gold,"锭",Ingots(r),30,LunchCoach.GoldReserve(r)),
            Offer(Life,"生命",GardenData.Life(r),10,lifeFloor),
            Offer(Shield,"护盾",Shields(r),10,0)
        };
    }
    // Break a tie only for two confirmed first exchanges. Tickets must
    // still cover a full six beyond the player's reserve after paying.
    internal static bool KeepGold(Run r,Quote[] offers){
        if(r.Garden?.Aim=="补票券")return false;
        var gold=offers.Single(q=>q.Kind==Gold);
        var tickets=offers.Single(q=>q.Kind==Ticket);
        return gold.Enough==true&&tickets.Enough==true&&gold.Net==tickets.Net&&
            tickets.Remaining-Math.Max(0,r.Garden?.Reserve??0)>=tickets.Price&&
            gold.Remaining-LunchCoach.GoldReserve(r)<gold.Price;
    }
    internal static string DeepHint(Run r,int? fire,out int score){
        var offers=Choices(r);
        bool keep=KeepGold(r,offers);
        var match=offers.Where(q=>q.Enough==true).OrderByDescending(x=>x.Net).ThenBy(x=>x.Kind switch{
            Gold=>keep?1:0,Ticket=>keep?0:1,Shield=>2,_=>3
        }).FirstOrDefault();
        score=0;
        if(match==null)return offers.FirstOrDefault(x=>x.Note.StartsWith("无封长盒")) is {} blocked?
            blocked.Note+"，先核其他资源。":offers.Any(x=>x.Enough==null)?"先核对票券、锭、生命或护盾，以及已用的兑换。":"已核资源没有可安全支付的兑换。";
        if(fire is not >0)return "先确认有可用烛火，再看兑换。";
        score=(fire<=2?102:64)-(match.Kind==Life?48:match.Kind==Shield?14:0)-(match.Net==1?8:0);
        string note=match.Name+" −"+match.Price+"，烛火 +"+match.Reward+"。算上本次探索约净增 "+match.Net+"。";
        if(keep)return note+"同样补火，扣预留后仍有至少 6 票，先留 30 锭。核对选项还在。";
        return note+(match.Kind==Life?"生命支出大，优先保命。":"按登记试算，核对选项还在。");
    }
    internal static string Meal(Run r){
        var g=r.Garden;int? life=GardenData.Life(r),cap=g?.LifeCap,gold=Budget(r).Spendable;
        if(life!=null&&cap==life)return "生命已满，无需为回血花锭。";
        if(Budget(r).DipsInto(10))return Budget(r).Status+"找余果腹每份 10 锭，会动用预留。";
        if(gold<10)return "找余果腹至少要 10 锭。先看其他可用选项。";
        if(life==null||cap==null||cap<life)return "找余果腹每份 10 锭，回复至多 6 点。确认生命上限后再决定要不要追加。";
        int gap=cap.Value-life.Value;
        int a=Math.Min(6,gap),b=Math.Min(6,gap-a);
        string extra=b==0?"一份足够。":Budget(r).DipsInto(20)?"第二份会动用预留。":gold<20?"不够再买一份。":"再花 10 锭最多回 "+b+"。";
        return "找余果腹花 10 锭可回 "+a+"。"+extra+(gold==null?"先核余额。":"");
    }
    internal static string SurfaceHint(Run r,bool careful,out int score){
        var gold=Budget(r).Spendable;
        score=careful&&gold>=10?105:gold==null?41:gold>=8?56:24;
        return careful&&(gold>=10||Budget(r).DipsInto(10))?Meal(r):"看本次点睛的选项。可再做一次同项，别把锭换护盾当成回复生命。";
    }
}
public sealed partial class Shell
{
    void GardenMarketPanel(StackPanel side,Board b,bool game){
        var f=GardenData.Candle(run,b);
        var wallet=GardenMarket.Budget(run);
        if(wallet.Reserve>0)side.Children.Add(WrapText(wallet.Status,13,Skin.Second,M(0,6)));
        var active=run.Bag.Where(x=>x.type=="通宝"&&x.used&&x.memo=="锈色"&&GardenMoney.CanCast(x)).ToList();
        if(b.floor==9){
            side.Children.Add(WrapText("是非境  ·  点睛",14,Skin.Second,M(0,7)));
            side.Children.Add(WrapText(GardenMarket.Meal(run),13,Ink,M(0,4)));
            side.Children.Add(WrapText("找令会意  8 锭换随机收藏品。找夕描躯  10 锭换 5 盾。找年锻鳞  5 生命换 15 锭。只看实际提供的项目。",12,Sub,M(0,5)));
            side.Children.Add(MarginOf(Pill("核对生命与锭",()=>GardenGo(game,1),false,true,29),M(0,7)));
        }else{
            side.Children.Add(WrapText("今昔境  ·  点一下标记已换",14,Skin.Second,M(0,7)));
            foreach(var q in GardenMarket.Choices(run)){
                bool marked=(Garden.Redeemed&q.Kind)!=0;
                var button=Pill((marked?"✓ ":"")+q.Name+"  "+q.Price,()=>GardenChange(game,r=>{
                    var g=GardenData.Info(r);
                    g.Redeemed^=q.Kind;
                    if(q.Kind==GardenMarket.Gold)g.GoldChecked=false;
                    r.Log("今昔境 · "+q.Name+(marked?"取消首笔标记":"已换首笔，余额另核"));
                }),marked,true,30,7);
                string show=q.Used?"本局已换":(marked?"追加 ":"")+"+"+q.Reward+" 火   ·   "+q.Note;
                side.Children.Add(MarginOf(Pair(button,T(show,12,q.Enough==true?Skin.Second:Sub)),M(0,6)));
            }
            side.Children.Add(WrapText("每种首笔仅一次。锭勾选后按追加计，不自动扣账。",12,Sub,M(0,6)));
            GardenFuelPanel(side,b,f);
            side.Children.Add(MarginOf(Pill("核对资源",()=>GardenGo(game,1),false,true,29),M(0,6)));
        }
        if(active.Count>0)side.Children.Add(WrapText("锈色已记投出，过节点可能另有进账。仍按标价准备源石锭。",12,Amber,M(0,7)));
    }
}
