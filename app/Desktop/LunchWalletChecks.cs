using static Tide.LunchCoach;
namespace Tide;

internal static partial class LunchChecks
{
    // Gold and hope stay on the real ledger. Verify the ranking, the warning
    // and the spendable amount separately, including when the hold exceeds cash.
    static void WalletChecks(Action<bool,string> ok)
    {
        Catalog.Set("blackflow");
        var r=Start();
        var s=Edit(r);r.Ending=new(){Topic=Catalog.Topic,Goals=new(){4}};
        s.ReserveGold=6;
        ok(Purse(r) is {Total:13,Reserve:10,Spendable:3}&&Purse(r).DipsInto(4),
           "黑流同一笔救人预算取高值，不再扣第二次");
        s.ReserveGold=20;
        ok(Purse(r).Spendable==0&&!Purse(r).DipsInto(0)&&Purse(r).DipsInto(1),"不足预留仍可拿免费资源");
        s.Stale=true;ok(Purse(r).Spendable==null&&Gold(r)==null,"旧余额待核，未按零锭或足够推荐");
        s.Stale=false;
        ok(Purse(r,-1).Total==null&&Purse(r,10000).Spendable==null,"损坏的余额不参与支出");
        Catalog.Set("sui");
        var x=Start();x.Floor=10;
        var g=x.Garden!;var t=Edit(x);
        g.Bound=g.ShieldChecked=g.GoldChecked=true;
        g.Reserve=2;x.HudStats["票券"]="8";x.HudStats["护盾"]="10";g.OverLife=11;
        int trials=0;
        // Enumerate independently. Each visit pays first. A threshold plan
        // cannot have a strictly cheaper subset that already reaches it.
        foreach(int cash in new[]{0,29,30,31,59,60,89,90,119,120,150,180})
        foreach(int keep in new[]{0,1,30,31,60})
        foreach(int marked in Enumerable.Range(0,16))
        foreach(int want in Enumerable.Range(1,6)){
            x.GoldOverride=cash;t.ReserveGold=keep;g.Redeemed=marked;
            int max=Math.Max(0,cash-keep)/30;
            var candidates=new List<GardenFuel.Plan>();
            for(int gold=0;gold<=max;gold++)
            for(int tickets=0;tickets<=((marked&1)==0?1:0);tickets++)
            for(int life=0;life<=((marked&4)==0?1:0);life++)
            for(int shield=0;shield<=((marked&8)==0?1:0);shield++){
                int fire=1;
                for(int j=0;j<gold;j++){fire--;fire+=j==0&&(marked&2)==0?3:2;}
                for(int j=0;j<tickets+life+shield;j++){fire--;fire+=3;}
                if(fire-1>=want)candidates.Add(new(tickets*6,gold*30,shield*10,life*10,tickets+gold+life+shield,fire-1));
            }
            var expected=candidates.Where(a=>!candidates.Any(b=>b!=a&&b.Gold<=a.Gold&&b.Life<=a.Life&&
                b.Shields<=a.Shields&&b.Tickets<=a.Tickets)).OrderBy(a=>a.Life).ThenBy(a=>a.Shields)
                .ThenBy(a=>a.Visits).ThenBy(a=>a.Tickets).ThenBy(a=>a.Gold);
            var plan=GardenFuel.Options(x,1,want);
            if(!expected.SequenceEqual(plan)||x.GoldOverride!=cash||g.Redeemed!=marked)
                throw new InvalidDataException($"换烛可选支出失配 {cash}/{keep}/{marked}/{want}");
            trials++;
        }
        ok(trials==5760,"界园 5760 组换烛独立枚举，余锭、重复兑换、净火、保命和资源排序一致");
        g.Redeemed=0;x.GoldOverride=30;t.ReserveGold=1;g.Reserve=3;g.OverLife=10;x.HudStats["护盾"]="9";
        ok(!GardenFuel.Options(x,1,1).Any()&&GardenMarket.Choices(x).All(q=>q.Enough==false),
           "界园同刻核对留票、留锭、末点生命和不够十盾");
        g.GoldChecked=false;
        ok(GardenMarket.Budget(x).Spendable==null&&!GardenFuel.Options(x,1,1).Any(),"界园未确认锭数，不能滚动换烛");
        g.GoldChecked=true;g.OverLife=1;g.LifeCap=20;x.GoldOverride=20;t.ReserveGold=10;
        ok(GardenMarket.Meal(x).Contains("第二份会动用预留"),"界园一份能买，不默认再买一份");
        Catalog.Set("sarkaz");
        var a=Start();
        var map=new Board{ok=true,template="sarkaz",floor=2,auto=true,MindMap=new(){Meter=new(5,6,32),Prices=new(){1}},
            nodes=new(){new(){type="作战",row=1,current=true},new(){type="诡意行商",row=1,col=1}},edges=new(){new[]{0,1}}};
        SarkazMove Step()=>SarkazRoute.Find(a,map,noSpend:true).Best?.First??throw new InvalidDataException("萨卡兹单步");
        var rich=Step();Edit(a).ReserveGold=12;var held=Step();
        ok(rich.Points>held.Points&&held.Reason.Contains("可用 1 锭")&&a.Gold==13,"萨卡兹同一货架保留预算降低优先度");
        foreach(string id in new[]{"芬","克洛丝","斑点","安赛尔","梓兰"})a.Roster.Add(id);
        map.nodes[1].type="先行一步";
        var all=Step();a.Sarkaz!.Away.Add("克洛丝");var shortHanded=Step();
        ok(all.Points>shortHanded.Points&&shortHanded.Reason.Contains("可用 4 人")&&shortHanded.Reason.Contains("2 希望"),
           "萨卡兹已离队的干员不能再派。保留不派拿希望的选项");
        a.Team.Add("芬");Edit(a).TeamOnly=true;
        ok(Step().Reason.Contains("可用 1 人")&&Hope(a)==7,"萨卡兹只看编队，未拿到的希望不垫付");
        Catalog.Set("sami");
        var ice=Start();ice.Floor=4;
        var road=RouteChecks.Cross();road.edges=new(){new[]{1,2},new[]{2,3},new[]{3,5}};road.nodes[3].type=KeyNodes.Shop;
        SamiRoute.Result Walk()=>SamiRoute.Solve(road,ice,new MemoryReport(),1,3,2);
        var full=Walk();Edit(ice).ReserveGold=12;var reduced=Walk();
        ok(full.Main?.Value>reduced.Main?.Value&&reduced.Note.Contains("可用 1 锭")&&!reduced.Note.Contains("锭少")&&
           reduced.Main is {Vertical:2,Cost:2}&&reduced.Main.Balance(2)==0,"萨米按可用锭估值，连走两条竖线仍扣两点");
        int checkedQuotes=0;
        foreach(int cash in new[]{0,3,6,13,99})foreach(int hope in new[]{0,2,6,9})
        foreach(int heldCoin in new[]{0,4,15})foreach(int heldHope in new[]{0,2,8})
        foreach(var quote in IceShop.Try(cash,hope,new(0,0),new(5,4),new(3,2),true)){
            int spendGold=cash-quote.Gold,spendHope=hope-quote.Hope;
            bool conflict=quote.Enough&&(spendGold>Math.Max(0,cash-heldCoin)||spendHope>Math.Max(0,hope-heldHope));
            if(conflict!=quote.DipsInto(cash,hope,heldCoin,heldHope))
                throw new InvalidDataException("萨米货架余额与预留冲突判断失配");
            checkedQuotes++;
        }
        ok(checkedQuotes==1080,"萨米 1080 笔货架核算，免锭、翻倍、先补希望、余款与留券预算");
        Catalog.Set("sui");
    }
}
