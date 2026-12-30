// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using MB=Bento.Strategy.MerchantBudget;
namespace Tide;

public sealed partial class Shell
{
    void CheckBasket(Action<bool,string> ok,Action<string,int,int> shot,Action<string> tap)
    {
        if(!example||!testing)throw new InvalidOperationException("只允许在独立测试档运行");
        db.NewRun();ClearHeld();ClearMarket();ResetSami();ResetStory();ResetGarden();undo.Clear();Nav(2);
        int t=LunchCoach.Theme;
        run.Difficulty=12;run.HudStats["希望"]="3/12";run.HudStats["目标生命值"]="7/9";
        run.GoldOverride=72;LunchCoach.Edit(run).ReserveGold=2;LunchCoach.Edit(run).ReserveHope=2;
        if(t==5){GardenData.Info(run).OverHope=3;GardenData.Info(run).GoldChecked=true;}
        run.Roster.Add("能天使");run.Elite["能天使"]=2;run.Team.Add("能天使");
        string before=JsonSerializer.Serialize(run);
        const string low="凉拌海草",bird="玻璃小鸟",bow="红色蝴蝶结",attack="残弩-神速";
        Slot Pick(string name,int? price)=>new(Catalog.Items.Single(x=>x.name==name),price);
        Reading Read(Stall sheet)=>new Reading(null,null,false,sheet.Summary,Array.Empty<Box>(),Array.Empty<Item>(),run.Floor){Shop=sheet};
        Stall shelf=new(new[]{Pick(bird,8),Pick(bow,4)},19);
        var pair=QuoteShop(shelf);
        Box Token(string label,int x,int y=472)=>new Box(label,x,y,21*label.Length,22);
        var split=StallReader.PurchaseMessage(new[]{Token("不足",966),Token("源石锭数量",855)});
        var broken=shelf with{Detail=true,Short=split.Blocked};
        ok(split.Blocked&&QuoteShop(broken).Top==null&&MarketChoice(new MarketFrame(run,Catalog.Topic,broken,true),QuoteShop(broken))==null,
            "余额看似足够，按钮分段提示不足，单件也不推荐");
        ok(StallReader.PurchaseMessage(new[]{Token("余",820),Token("额",842),Token("不",864),Token("足",886)}).Blocked,
            "逐字拆开仍保留余额不足提示");
        ok(StallReader.PurchaseMessage(new[]{Token("数量不足",843,300),Token("确认",856),Token("购买",902)})==(false,true),
            "说明文字不能覆盖已核实的确认按钮");
        ok(!StallReader.PurchaseMessage(new[]{Token("数量",856),Token("不足",902,501)}).Blocked&&
            !StallReader.PurchaseMessage(new[]{Token("余额",812),Token("不足",1005)}).Blocked,
            "不同列和不同基线不拼成不足");
        ok(StallReader.RepeatedName("二抬肩輿","是否消耗12购买二抬肩舆？")&&
            !StallReader.RepeatedName("二抬肩輿","是否消耗12购买其他物品？")&&
            !StallReader.RepeatedName("肩輿","是否消耗12购买二抬肩舆？"),"商品名与付款提示都报全才接受繁简差异");
        ok(StallReader.WeakButton("源石锭数员不足")&&StallReader.WeakButton("源石锭数量不足")&&
            !StallReader.WeakButton("确认购买")&&!StallReader.WeakButton("源石锭数量")&&
            !StallReader.WeakButton("条件不足")&&!StallReader.WeakButton("源石锭数量不足时"),"暗按钮复核只否决明确的余额不足");
        ok(pair.HoldHope==2&&pair.Hope==3&&pair.Data.Reserve==2,"现金、希望、保留分别核对");
        MB.Shop shop=new(t,19,2,Hope:3,Want:9);
        ShopChoice.Decision Bill(MB.Shop er)=>ShopChoice.Decide(er,2,false,false,pair.Data,pair.Lines);
        var both=Bill(shop);
        ok(both.First?.Pick.Entry.Candidate.Item.Name==bird&&both.Second?.Pick.Entry.Candidate.Item.Name==bow&&
            both.Remaining==7&&both.Gain==6,"两件合计12，余7并补齐6希望 "+both.Reason);
        ok(Bill(shop with{Want=5}) is {Price:4,Second:null,Remaining:15},"单件刚好，不凑单");
        ok(Bill(shop with{Want=3}).First==null&&Bill(shop with{Want=12}).First==null,"已足和仍差不硬买");
        ok(Bill(shop with{Hope=null}).First==null&&Bill(shop with{Cash=null}).First==null,"缺希望或钱不猜");
        ok(Bill(shop with{Reserve=0}).First==null&&Bill(shop with{Short=true}).First==null&&
            Bill(shop with{Locked=true}).First==null&&Bill(shop with{Theme=t==3?6:3}).First==null,"拒绝陈旧、混主题、锁定");
        ok(ShopChoice.Decide(shop,2,false,false,pair.Data,pair.Lines.Reverse().ToArray())==both,"单价与顺序重排一致");
        var duplicated=shelf with{Rows=shelf.Rows.Append(Pick(bird,9)).ToArray()};
        var dup=QuoteShop(duplicated);
        ok(ShopChoice.Decide(shop,2,false,false,dup.Data,dup.Lines).First==null,"冲突品不参与合计");
        var noCash=shelf with{Rows=new[]{Pick(bird,null),Pick(bow,4)}};
        var un=QuoteShop(noCash);
        ok(ShopChoice.Decide(shop,2,false,false,un.Data,un.Lines).First==null,"未读价格不送");
        var sold=shelf with{Rows=new[]{shelf.Rows[0] with{Sold=true},shelf.Rows[1]}};
        var gone=QuoteShop(sold);
        ok(ShopChoice.Decide(shop,2,false,false,gone.Data,gone.Lines).First==null,"不买已售罄");
        var bank=shop with{Bank=27,Used=0,On=true};
        ok(Bill(bank).InvestLeft==null&&ShopChoice.Decide(bank,2,false,true,pair.Data,pair.Lines).InvestLeft==18,
            "能取款不代表能投资，明确确认只对照一笔");
        ok(ShopChoice.Decide(bank with{Bank=999},2,false,true,pair.Data,pair.Lines).InvestLeft==null,
            "银行已满不扣钱");
        ok(Bill(shop with{SecondPrice=6,RollsLeft=1}).First==null,"只录第二件不得跳过刷新预算核对");
        if(t is 4 or 5){
            Benefit ItemOf(string name)=>QuoteShop(new Stall(new[]{Pick(name,4)},19)).Lines.Single().Pick.Entry.Candidate.Item;
            var flag=ItemOf("魔王的旗帜");var bed=ItemOf("魔王的床榻");var kettle=ItemOf("热水壶");
            var full=new Situation(t,19){Hearts=6,Ceiling=6,InitialShields=3};
            var op=new ActorSpec("能天使","sniper");
            Influence ReadAt(Benefit x,Situation at)=>RelicEffect.Resolve(new Owned(x),op,at);
            ok(ReadAt(flag,full).Amount(Stat.Speed)==(t==4?30:50),"满生命旗帜核对本主题实际攻速");
            var armour=ReadAt(bed,full);
            ok(armour.Amount(Stat.Defence)==20&&armour.Amount(Stat.Resist)==10,"床榻百分比防御和固定法抗分列");
            foreach(var env in new[]{full with{Hearts=5},full with{Ceiling=null},full with{Hearts=7},full with{Ceiling=7}})
                ok(ReadAt(flag,env).Terms.Length==0&&ReadAt(bed,env).Terms.Length==0,"未满、矛盾和上限未知不用护盾补");
            ok(ReadAt(flag with{Parts=Array.Empty<BuffPart>()},full).Terms.Length==0&&
                ReadAt(flag with{Name="其他"},full).Terms.Length==0&&
                ReadAt(flag,full with{Theme=t==4?5:4}).Terms.Length==0,"不按名称或别的主题硬套");
            var testShelf=new RelicShelf(new[]{flag,kettle,bed},new[]{op},new(),Array.Empty<NameTag>(),full,2,"",Role.Air);
            ok(!ShopChoice.LifeRisk(testShelf,flag,kettle)&&!ShopChoice.LifeRisk(testShelf,kettle,bed)&&
                !ShopChoice.LifeRisk(testShelf,flag,bed),"满血加上限不破坏魔王效果");
            // Keep the original two acquisition orders and check the real
            // full-health conflict separately, against the armor that drains HP.
            var drain=ItemOf("国王的铠甲");
            var amended=full with{Ceiling=7};
            ok(!ShopChoice.LifeRisk(testShelf,flag,kettle)&&!ShopChoice.LifeRisk(testShelf,kettle,bed)&&
               !ShopChoice.LifeRisk(testShelf,flag,bed)&&ReadAt(flag,amended).Terms.Length==0&&
               ShopChoice.LifeRisk(testShelf,flag,drain)&&ShopChoice.LifeRisk(testShelf,drain,bed),
               "先拿满血藏品再抬上限也要核对");
            var conflicting=QuoteShop(new Stall(new[]{Pick(flag.Name,4),Pick(drain.Name,4)},19));
            var reverse=QuoteShop(new Stall(new[]{Pick(drain.Name,4),Pick(bed.Name,4)},19));
            var conflictShelf=new RelicShelf(new[]{flag,drain,bed},new[]{op},new(),Array.Empty<NameTag>(),full,2,"",Role.Air);
            ok(ShopChoice.Decide(shop with{Want=4},2,false,false,conflictShelf,conflicting.Lines).Second==null&&
               ShopChoice.Decide(shop with{Want=4},2,false,false,conflictShelf,reverse.Lines).Second==null&&
               RelicEconomy.LifeWarning(full,new[]{new Owned(flag)},drain).Contains("满生命"),
               "不把会损失满血条件的两件相加");
            var next=RelicEconomy.Project(full,RelicEconomy.Read(kettle),15,new());
            ok(next.Hearts>6&&next.Hearts==next.Ceiling&&ReadAt(flag,next).Amount(Stat.Speed)==(t==4?30:50)&&
               ReadAt(bed,next).Amount(Stat.Defence)==20,"加水壶照常保留旗帜与床榻");
            var king=ItemOf("诸王的冠冕");
            var one=full with{Hearts=1};
            ok(RelicEconomy.LifeWarning(one,new[]{new Owned(king)},kettle).Contains("诸王的冠冕")&&
               RelicEconomy.LifeWarning(full,new[]{new Owned(king)},kettle)=="","一血拿壶与满血拿壶分开");
            var lift=TeamRelics.Choose(one,Array.Empty<TeamRelics.Teammate>(),new[]{new Owned(king)},
               new[]{new TeamRelics.Offer(new Owned(kettle),4)}).Single();
            ok(lift.Priority==TeamRelics.Tier.Risk&&lift.Why.Contains("1 生命")&&lift.Remaining==15,
               "持冠冕时目标高于一血需比较代价，护盾不算生命");
            var group=QuoteShop(new Stall(new[]{Pick(flag.Name,4),Pick(kettle.Name,4)},19));
            var plan=ShopChoice.Decide(shop with{Want=4},2,false,false,testShelf,group.Lines);
            ok(!plan.Detail.Contains("失去满生命")&&plan.Price<=8,"满血组合不误报失效");
        }
        // Direct hope is payable before any unconfirmed squad or map benefits.
        string piece=t==4?"死魂灵残躯":t==3?"独奏八音盒-γ":"古旧乐谱残章-γ";
        int inc=t switch{4=>2,3=>6,5=>3,_=>4};
        var missing=new Stall(new[]{Pick(piece,12)},14);
        var sample=QuoteShop(missing);
        var number=shop with{Cash=14,Want=3+inc};
        var quoted=ShopChoice.Decide(number,2,false,false,sample.Data,sample.Lines);
        ok(quoted.Price==12&&quoted.Gain==inc&&quoted.Remaining==2&&
            quoted.First?.Pick.Entry.Candidate.Item.Name==piece,"仅核定本主题的立即希望 "+piece+" "+quoted.Reason);
        var lowered=QuoteShop(missing with{Money=13});
        ok(ShopChoice.Decide(number with{Cash=13},2,false,false,lowered.Data,lowered.Lines).First==null,
            "补希望也不能用保底锭");
        Slot original=missing.Rows[0];
        foreach(var same in new[]{original,original with{Price=8},original with{Sold=true},original with{Price=null}}){
            var check=QuoteShop(missing with{Rows=new[]{original,same}});
            ok(check.Lines.Single().Pick.Entry.Price==null&&ShopChoice.Decide(number,2,false,false,check.Data,check.Lines).First==null,
                "同屏重复或售罄冲突，标价待核");
        }
        ok(ShopChoice.Decide(number,2,false,false,sample.Data,sample.Lines)==quoted,"分开的两帧不互相污染");
        var raw=sample.Lines.Single();
        var cautious=raw with{Grade=RelicLadder.Band.Check};
        ok(ShopChoice.HopeOnly(cautious)&&!ShopChoice.HopeOnly(cautious with{GoalReview=true})&&
            !ShopChoice.HopeOnly(cautious with{ProjectedGrowth=true}),"未核关卡和成长不混算");
        var lost=new Stall(new[]{Pick(piece,null)},4,true);
        ok(MarketChoice(new MarketFrame(run,Catalog.Topic,lost,true),QuoteShop(lost))==null,
            "没有价格的结账画面不能直接建议购买");
        if(t==5){
            var candle=new Stall(new[]{Pick("临渊符",null)},2,true);
            ok(MarketChoice(new MarketFrame(run,Catalog.Topic,candle,true),QuoteShop(candle))==null,
                "票券商店无锭标价，临渊符不参与锭商店建议");
            var cup=QuoteShop(new Stall(new[]{Pick("桂花杯",16)},18));
            var step=ShopChoice.Decide(shop with{Cash=18,Want=7},2,false,false,cup.Data,cup.Lines);
            ok(step.Price==16&&step.Remaining==2&&step.Gain==4&&step.Switch.Contains("到账后余 7"),
                "桂花杯按总价先付，返款到账再用 "+step.Switch);
        }
        var weak=new Stall(new[]{Pick(low,12)},16);
        var f=new MarketFrame(run,Catalog.Topic,weak,true);
        var w=QuoteShop(weak);
        ok(MarketChoice(f,w)==null,"只有微小面板收益，仍可留钱 "+w.Lines[0].Reason);
        f.LastShop=true;
        ok(MarketChoice(f,w)?.Pick.Entry.Candidate.Item.Name==low,"确认末店后可考虑小幅提升 "+w.Lines[0].Reason);
        void Number(string name,int price){
            tap("筹款 · "+name);
            foreach(char c in price.ToString())tap("筹款 · "+c);
            tap("筹款 · 确认");
        }
        string See(string tag)=>EvidenceText("整店 · "+tag);
        Apply(Read(weak),true,true);
        tap("商店 · 整店比较");
        ok(See("选择").Contains("先留钱")&&See("理由").Contains("余 4"),"桌面不硬推本页最佳 "+See("选择"));
        shot("keep",1366,768);
        tap("整店 · 末店");ok(See("选择").Contains(low)&&See("总价").Contains("余 4"),"末店条件改选");
        tap("整店 · 返回");tap("商店 · 整店比较");ok(deskMarket!.LastShop,"同一架保留试算");
        Apply(Read(shelf),true,true);tap("商店 · 整店比较");
        ok(!deskMarket!.LastShop&&!deskMarket.CanInvest,"新报价清空两项确认");
        tap("整店 · 筹款");Number("要留合计",9);Number("存款",27);
        fundSelect["可刷"](t switch{5=>3,6=>4,_=>1});
        if(t==5){Number("本次票价",2);Number("手里票券",3);Number("预留票券",1);}
        if(t==6)Number("本次锭价",4);
        tap("筹款 · 整店比较");tap("整店 · 本笔");
        ok(See("选择").Contains(bird)&&See("选择").Contains(bow)&&See("顺序").Contains("未到账")&&
            See("总价").Contains("花 12")&&See("总价").Contains("余 7"),"两件名、付款与余款 "+See("选择"));
        ok(See("投资").Contains("19 → 18")&&See("投资").Contains("27 → 28"),"投资从起点对照 "+See("投资"));
        ok(See("刷新").Contains(t==6?"余 15":t==5?"余 1 票":"免费")&&See("留钱").Contains("19"),"保留随身与刷新成本 "+See("刷新"));
        shot("basket",1600,900);shot("compact",960,580);
        tap("整店 · 返回");tap("试算标价 "+bird);tap("试算 4");tap("试算 0");tap("试算 完成");
        tap("商店 · 整店比较");ok(See("顺序")==""&&See("选择").Contains("留钱"),"手改实价取消既有组合 "+See("选择"));
        tap("整店 · 筹款");tap("筹款 · 清空");tap("筹款 · 返回");
        ok(!deskMarket!.CanInvest,"清空试算也撤回投资开关");
        tap("关闭购物建议");
        if(t==5){
            var take=MB.Buy(new MB.Shop(5,9,0,800,Used:0,On:true),16);
            ok(take.UsesBank&&take.Count==7&&take.Debited==28&&take.Balance==772&&take.Final==0,
                "桂花杯需要手头九锭加实取七锭，扣存款二十八");
            var ledger=new Stall(new[]{Pick("桂花杯",16)},11);
            Apply(Read(ledger),true,true);tap("商店 · 筹款");Number("存款",800);fundSelect["已取"](0);
            ok(EvidenceText("筹款 · 买 桂花杯").Contains("扣存款 28")&&EvidenceText("筹款 · 核实 桂花杯").Contains("到账后余 7"),
                "单独保留二锭后，返五锭也要等到账再计 "+EvidenceText("筹款 · 买 桂花杯"));
            tap("筹款 · 返回");tap("关闭购物建议");
        }
        if(t is 3 or 4){
            var box=new Stall(new[]{Pick("被撬开的道具箱-γ",8)},10);
            var bq=QuoteShop(box);
            var req=new MB.Shop(t,10,2,Hope:2,Want:5){VoucherPrice=4};
            ShopChoice.Decision Trial(MB.Shop s)=>ShopChoice.Decide(s,0,false,false,bq.Data,bq.Lines);
            var right=Trial(req);
            ok(right is {VoucherReview:true,First:not null,Price:8,Remaining:2,Gain:4}&&right.Switch.Contains("余 3 锭")&&
                right.Detail.Contains("2 → 6")&&right.Detail.Contains("到账后余 7"),"预留 2，先付到 2、返后 7、再付券价 4 "+right.Reason+" "+right.Detail);
            var nudge=Trial(req with{Want=null,VoucherPrice=null});
            ok(nudge.VoucherReview&&nudge.First==null&&nudge.Price==0&&nudge.Detail.Contains("可付 5 锭"),
                "没核券面只给范围，不承诺购买 "+nudge.Detail);
            foreach(var bad in new[]{req with{VoucherPrice=0},req with{VoucherPrice=6},req with{VoucherPrice=1000},
                req with{Want=7},req with{Want=2},req with{Want=null},req with{Hope=null},req with{NextPrice=4,RollsLeft=1},
                req with{Locked=true},req with{Short=true}})
                ok(Trial(bad).First==null,"券价、希望不足或未核、已足、锁定都不下结论");
            var shortBox=QuoteShop(box with{Money=9});
            ok(ShopChoice.Decide(req with{Cash=9},0,false,false,shortBox.Data,shortBox.Lines).First==null,
                "即使确定返五锭，首笔也不能透支预留");
            var conflict=QuoteShop(box with{Rows=box.Rows.Concat(box.Rows).ToArray()});
            ok(ShopChoice.Decide(req,0,false,false,conflict.Data,conflict.Lines).First==null,"重复不连算");
            if(t==3)ok(Trial(req with{Echo=2}).First==null,"协语不套普通到账计划");
            Apply(Read(box),true,true);
            ok(EvidenceText("商店 · 同店券").Contains("最多可付 5 锭"),"货架标出可付范围");
            tap("商店 · 筹款");Number("现有希望",2);Number("要留合计",6);Number("本架券价",4);
            ok(EvidenceText("筹款 · 同店券").Contains("买完余 3 锭"),"经筹款算到买券后");
            tap("筹款 · 整店比较");
            ok(See("选择").Contains("被撬开")&&See("总价").Contains("余 2")&&
                See("理由").Contains("可用 4")&&See("改选").Contains("买完余 3"),"整店保留两份预留 "+See("选择"));
            shot("voucher-after",1366,768);
            tap("整店 · 筹款");Number("本架券价",6);tap("筹款 · 整店比较");
            ok(See("选择").Contains("先保留")&&See("理由").Contains("6 锭"),"抬价后停止付款");
            tap("整店 · 筹款");tap("筹款 · 取消券价");tap("筹款 · 返回");
            ok(deskMarket!.Estimate?.VoucherPrice==null,"取消本架券价");
            tap("关闭购物建议");
        }
        var useful=new Stall(new[]{Pick(attack,10),Pick(bird,7)},19);
        ApplyObserved(Read(useful),false,false,Environment.TickCount64-450);
        if(MarketFor(true) is not {CheckingCash:true,Quote.Money:null})
            throw new InvalidOperationException("整店比较须等独立画面确认余额");
        Apply(Read(useful),false,false);Demo();tap("查看购买建议");tap("商店 · 筹款");Number("要留合计",7);
        tap("筹款 · 返回");tap("商店 · 整店比较");
        ok(See("选择").Contains(attack)&&See("选择").Contains(bird)&&See("理由").Contains("能天使"),"Tab 同样按主力和希望比较 "+See("选择")+" "+See("理由"));
        shot("floating",1600,900);shot("floating-small",1366,768);
        tap("整店 · 返回");tap("关闭购物建议");Demo();ClearMarket();
        ok(JsonSerializer.Serialize(run)==before&&run.GoldOverride==72&&run.Bag.Count==0,"不花钱、不记录购买、不写实况");
        db.NewRun();ok(LiveMarket==null,"下一局不沿用报价");
    }
}
