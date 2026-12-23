// SPDX-License-Identifier: AGPL-3.0-only
using Meal=Tide.LunchCoach;
using W=Tide.LunchCoach.WishKind;
namespace Tide;

public sealed partial class Shell
{
    void CheckWish(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException();
        Goods Hold(string name)=>new(name,"收藏品",id:Catalog.Items.Single(t=>t.name==name&&t.type=="收藏品").id);
        const string goal="ro4_b_7",label="美愿时代的留恋";
        var exampleRun=SampleCounters(Catalog.Sarkaz?goal:"","安赛尔");
        exampleRun.Bag.Add(new(label,"收藏品",id:"rogue_4_relic_explore_6"));
        ok((Meal.CurrentWish(exampleRun,150)!=null)==Catalog.Sarkaz,"美愿只在对应主题出现");
        if(!Catalog.Sarkaz)return;
        Meal.Wish Get(int? money=150,int? life=8,int? max=10)=>Meal.ForecastWish(exampleRun,money,life,max)!;
        ok(Get().Kind==W.Cup&&Get(149).Kind==W.Toy&&Get(80).Kind==W.Toy&&Get(79).Kind==W.Unknown,"80 与 150 两侧");
        ok(Get(null,1,1).Kind==W.Check&&Get(150,1,1).Kind==W.Cup&&Get(149,1).Kind==W.Toy,"锭数优先于一血，未知不归零");
        ok(Get(79,1).Name=="国王的新枪"&&Get(79,null).Kind==W.Check&&Get(79,8,2).Kind==W.Check,"一血与缺值");
        exampleRun.Bag.Add(Hold("王命凡形"));
        ok(Get(14,1,1).Name=="国王的新枪"&&Get(14,9,9).Name=="魔王的床榻"&&Get(14,9,null).Kind==W.Check,"国王优先，魔王看上限");
        foreach(var x in new[]{"国王的新枪","诸王的冠冕","国王的铠甲","国王的延伸","魔王的床榻","魔王的旗帜","魔王的祭器"}){
            ok(Get(14,1,1).Name==x,"剔除已有 "+x);exampleRun.Bag.Add(Hold(x));
        }
        ok(Get(1,1,1).Kind==W.Unknown,"全部取得后只说随机");
        exampleRun.Bag.Add(Hold("金酒之杯"));ok(Get().Kind==W.Toy,"金酒已持有");
        exampleRun.Bag.Add(Hold("投币玩具"));ok(Get(null).Kind==W.Unknown,"两种锭数藏品均持有");
        exampleRun=SampleCounters(goal);
        exampleRun.Bag.Add(Hold(label));ok(Get().Kind==W.Check,"没有名单不押锭档");
        string[] six={"菲亚梅塔","阿斯卡纶","酒神","能天使","异客","铃兰","风笛","山"};
        string[] names={"轰鸣","久居","奥秘","烟花","波纹","扣挠","掠食","裂岩"};
        exampleRun.Roster.AddRange(six.Reverse());
        for(int i=0;i<six.Length;i++){
            ok(Get(null,null,null).Name==names[i]+"之手"&&Get().Why.Contains(six[i]),"按优先级而非加入顺序 "+names[i]);
            exampleRun.Bag.Add(Hold(names[i]+"之手"));
        }
        ok(Get().Kind==W.Disk&&Get().Name.Split(" / ").Length==4&&Get().Why.Contains("待核"),"多个磁盘不编顺序");
        foreach(var book in new[]{"锈刃-久居","断杖-波纹","钝爪-掠食","折戟-裂岩"}){
            ok(Get().Name.Contains(book),"磁盘 "+book);exampleRun.Bag.Add(Hold(book));
        }
        ok(Get().Kind==W.Cup,"已持有全部手与磁盘");
        exampleRun=SampleCounters(goal,"晓歌","讯使","安赛尔","羽毛笔");
        var talisman=Hold(label);
        foreach(var wrong in new[]{talisman with{used=true},talisman with{id="rogue_5_relic_explore_6"},talisman with{Layers=0}}){
            exampleRun.Bag.Clear();exampleRun.Bag.Add(wrong);ok(!Meal.WishHeld(exampleRun),"过期、跨主题、消耗不触发");
        }
        exampleRun.Bag.Clear();exampleRun.Bag.Add(new(label,"收藏品"));ok(Get().Kind==W.Cup,"五星不能据此找手，旧版唯一名称有效");
        exampleRun.Bag.Add(Hold("掠食之手"));ok(Get().Kind==W.Cup,"四星不借磁盘");
        exampleRun.Bag.Add(Hold("裂岩之手"));ok(Get().Name=="折戟-裂岩","五星已持手可找磁盘");
        ok(Meal.CurrentWish(exampleRun,177,"能天使")?.Name=="烟花之手","当前规则先查新增分支");
        ok(Meal.WishPurchase(exampleRun,150,1,Hold("折戟-裂岩").id).Contains("投币玩具")&&
            Meal.WishPurchase(exampleRun,150,null,"")==""&&Meal.WishPurchase(exampleRun,80,81,"")=="","货价未知或付不起不试算");
        ok(Meal.WishPurchase(exampleRun,80,1,"")==""&&Meal.WishPurchase(exampleRun,150,1,"")=="","当前磁盘不会被锭数改变");
        run.Bag.Clear();run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Lunch=null;run.Steps.Clear();
        run.GoldOverride=38;run.Sarkaz=new();run.HudStats["目标生命值"]="9/10";
        Meal.AddMember(run,"伊内丝",1);run.Bag.Add(talisman);
        run.CoachTicket="狙击";Meal.Edit(run).ReserveGold=38;
        var before=JsonSerializer.Serialize(run);
        const string id="美愿 · ";
        void InputWish(string field,int n){
            tap(id+field);foreach(char c in n.ToString())tap(id+"键 "+c);tap(id+"键 完成");
        }
        MainRoute();tap("本局参谋");tap("参谋 · 路线");tap(id+"展开");InputWish("再收",112);
        ok(EvidenceText(id+"结果").Contains("150 锭")&&EvidenceText(id+"结果").Contains("金酒之杯"),"只在手填收入后到达150");
        ShowTestLine(id+"结果");page("wish",1366,768);InputWish("先花",1);
        ok(EvidenceText(id+"结果").Contains("149 锭")&&EvidenceText(id+"结果").Contains("投币玩具")&&
            EvidenceText(id+"预留").Contains("38"),"先花1跌档并动用预留");
        InputWish("先花",39);ok(EvidenceText(id+"结果").Contains("提前"),"不预支");
        lunchQuote="能天使=7";tap("参谋 · 招募");tap("参谋 · 比较券面");
        ok(EvidenceText(id+"券面 能天使").Contains("烟花之手"),"当前券面先查烟花");
        ShowTestLine(id+"券面 能天使");page("wish-ticket",1366,768);
        tap("参谋 · 返回地图");Demo();TogglePanel("地图");OpenLunch(true);tap("参谋 · 路线");tap(id+"展开");
        ok(EvidenceText(id+"结果").Contains("38 锭"),"浮栏不继承桌面假设收入");
        InputWish("随身锭",150);ok(EvidenceText(id+"结果").Contains("金酒之杯"),"浮栏手填");
        ShowTestLine(id+"结果",1600,900);page("wish-hud",1600,900);LunchReturn(true);Demo();
        ok(before==JsonSerializer.Serialize(run),"美愿试算不改档");
        var item=Catalog.Items.Single(i=>i.name=="铁卫-整固"&&i.type=="收藏品");
        var shelf=new Stall(new[]{new Slot(item,1)},150);
        ReceiveMarket(new Reading(null,null,false,"试算",Array.Empty<Box>(),Array.Empty<Item>(),0){Shop=shelf},shelf,true,true);
        page("wish-shop",1366,768);
        ok(EvidenceText(id+"购后 "+item.id).Contains("金酒之杯 → 投币玩具")&&before==JsonSerializer.Serialize(run),
            "使用本店150，不能套用档案38或把试算写回");
    }
}
