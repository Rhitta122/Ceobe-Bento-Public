// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using MB=Bento.Strategy.MerchantBudget;
using MM=Bento.Strategy.MarketMargin;
namespace Tide;

public sealed partial class Shell
{
    // Independent arithmetic and synthetic, isolated visual tests. Never read a real run.
    void VerifyBudget(Action<bool,string> ok,Action<string,int,int> shot,Action<string> tap,Func<string,TextBox> edit)
    {
        if(!example||!testing)throw new InvalidOperationException("仅供隔离验收");
        db.NewRun();ClearHeld();ClearMarket();ResetSami();ResetStory();ResetGarden();undo.Clear();Nav(2);
        int t=LunchCoach.Theme;
        var all=RelicBridge.Here;
        Benefit Row(string name)=>all.Single(b=>b.Name==name);
        var gamma=Row("古旧乐谱残章-γ");
        var blood=Row("折戟-浴血");
        var book=Row(t==6?"断杖-新典训":"断杖-典训");
        var cup=Row("金酒之杯");
        var books=all.Where(b=>MM.Book(b)!="").ToArray();
        int gain=t==5?3:4;
        ok(MM.Direct(gamma)==gain&&MM.Direct(cup)==0&&MM.Direct(blood)==0,"独立核对复合希望和无即时收益项");
        var other=RelicBridge.All.First(z=>z.Theme!=t&&z.Name==gamma.Name);
        ok(MM.Direct(gamma with{Parts=other.Parts})==0&&MM.Direct(gamma with{Text="结算时希望+"+gain})==0&&
            MM.Direct(gamma with{Parts=gamma.Parts.Concat(gamma.Parts).ToArray()})==0,"不串主题、延迟效果或重复奖励");
        ok(books.Length==8&&books.Select(MM.Book).Distinct().Count()==8&&MM.Book(book)=="caster","八职业典训与新典训");
        var allHope=all.Where(x=>MM.Direct(x)>0).ToArray();
        ok(allHope.Length==(t switch{3=>49,4=>35,5=>32,_=>20})&&allHope.All(x=>
            x.Parts.Count(p=>p.key=="immediate_reward"&&p.S("id")=="rogue_"+t+"_population"&&p.N("count")==MM.Direct(x))==1),
            "独立希望分量 "+allHope.Length+" 项");
        int checks=0;
        for(int h=0;h<=24;h++)for(int protect=0;protect<=13;protect++)for(int n=1;n<=9;n++){
            var q=MM.Payment(h,protect,n)!.Value;
            var prices=Enumerable.Range(1,40).Where(price=>price+protect>h&&price+protect<=h+n).ToArray();
            if(q.Total!=h+n||!prices.SequenceEqual(Enumerable.Range(q.Low,Math.Max(0,q.High-q.Low+1))))
                throw new InvalidOperationException("报价区间");
            checks++;
        }
        ok(checks==3150&&MM.Payment(999,0,1)==null&&MM.Payment(null,0,1)==null&&MM.Payment(5,-1,3)==null,"报价区间逐档枚举 "+checks+" 组，含保留高于现有希望");
        var s=new MB.Shop(t,31,0,RollsLeft:t==5?3:t==6?4:1,Charge:t==5?2:t==6?4:0,
            GardenTier:t==5?1:null,Tickets:t==5?3:null,TicketReserve:t==5?1:0,Hope:3,NextPrice:12,SecondPrice:12);
        int fee=t==6?4:0;
        ok(MM.Budget(s) is {} demo&&demo.Room==7-fee&&demo.Floor==24+fee&&demo.Tickets==(t==5?2:0),"31 锭，分开核价、预留和两件预算");
        ok(MM.Budget(s with{RollsLeft=0})==null&&MM.Budget(s with{Cash=null})==null&&MM.Budget(s with{Locked=true})==null&&
            MM.Budget(s with{Short=true})==null&&MM.Budget(s with{NextPrice=null})==null&&MM.Budget(s with{SecondPrice=-1})==null,
            "次数、价格、余额和锁定不明时不押注刷新");
        if(t==5)ok(MM.Budget(s with{Tickets=2})==null&&MM.Budget(s with{Tickets=200,Charge=1})==null,"高难票价、票券预留和随身锭互不替代");
        if(t==6)ok(MM.Budget(s)!.Value.Compare(4).Contains("少 1 锭")&&MM.Budget(s with{Cash=27})!.Value.Room==-1,"多花四锭会丢掉第二件的空间");
        checks=0;
        for(int pocket=0;pocket<=40;pocket++)for(int protect=0;protect<=9;protect++)foreach(int a in new[]{0,3,8,12,16,20})foreach(int z in new[]{0,5,12}){
            var row=MM.Budget(s with{NextPrice=a,SecondPrice=z,Cash=pocket,Reserve=protect});
            if(row==null||row.Value.Room!=pocket-protect-fee-a-z||row.Value.CanRefresh!=(pocket-fee>=protect))
                throw new InvalidOperationException("留钱边界 "+pocket+"/"+protect+"/"+a+"/"+z);
            checks++;
        }
        ok(checks==7380,"换货余量按现金逐笔比对 "+checks+" 组");
        var offer=s with{Cash=13,Bank=475,On=true,Used=0};
        var low=MB.Buy(offer,16);
        var plus=MB.Buy(offer with{Reserve=5},16);
        ok(low.Debited==6&&low.Final==0&&plus.Debited==(t is 5 or 6?35:36)&&plus.Final==5&&
            MB.Buy(offer with{Reserve=5,Cash=5},16).Status==MB.Outcome.Pass,"先买还是取款，分档封顶和取款上限");
        run.HudStats["希望"]="3/12";run.HudStats["目标生命值"]="6/8";run.Difficulty=12;run.GoldOverride=31;
        LunchCoach.Edit(run).ReserveGold=0;LunchCoach.Edit(run).ReserveHope=2;
        if(t==5){
            GardenData.Info(run).OverHope=3;
            ok(LunchCoach.Gold(run)==null,"未核实随身锭时不把界园票券或旧值当余额");
            GardenData.Info(run).GoldChecked=true;
        }
        void Add(string name,int rank,bool team){
            run.Roster.Add(name);if(team)run.Team.Add(name);run.Elite[name]=rank;
        }
        Add("青枳",1,true);Add("泡普卡",1,true);Add("澄闪",1,true);Add("德克萨斯",1,false);Add("艾雅法拉",2,false);
        var data=RelicBridge.View(run);
        int matrix=0;
        foreach(var item in books)foreach(var actor in RelicBridge.People){
            var a=actor.Actor;
            string word="立即进阶一个【"+a.RoleName+"】";
            if((a.Job==MM.Book(item))!=item.Text.StartsWith(word,StringComparison.Ordinal))
                throw new InvalidOperationException("职业不符 "+item.Name+"/"+a.Name);
            matrix++;
        }
        ok(matrix==8*453,"逐职业核对典训作用范围 "+matrix+" 对，不等于能立即进阶");
        var actual=RelicBridge.Purchasing(run,data);
        ok(actual.Hope==3&&actual.Hard==2&&data.Scene.Team?.Length==3,"只用当局确认的三位出战，手留二希望");
        ok(MM.Preview(offer,2,data,gamma,8) is {} range&&range.High==1+gain&&range.Low==2&&
            MM.Preview(offer with{Reserve=6},2,data,gamma,8)==null&&MM.Preview(offer,2,data,gamma,0)==null&&
            MM.Preview(offer,2,data,other,8)==null,"可付新档位、预留超支、免费掉落和跨主题");
        string learner=MM.ClassNote(data,book,actual);
        ok(learner.Contains("澄闪")&&!learner.Contains("艾雅法拉")&&learner.Contains("不新增"),"只列可核对的精一对象 "+learner);
        var spare=new RelicShelf(data.Catalog,data.All,null,new[]{new NameTag("泡普卡",true,true),new NameTag("青枳",true),new NameTag("澄闪",false,true)},data.Scene);
        ok(!MM.ClassNote(spare,book,actual).Contains("澄闪")&&MM.ClassNote(spare,blood,actual).Contains("先留钱"),"临时不可用不算进阶和近卫收益");
        ok(MM.ClassNote(data,blood,actual).Contains("泡普卡")&&MM.ClassNote(data,blood,actual).Contains("攻击后"),"浴血按出战近卫和攻击后条件");
        ok(MM.ClassNote(data,Row("湖中神盾"),actual).Contains("开战时"),"神盾不当即时治疗");
        ok(MM.Step(data,cup,13,0).Contains("不足 5")&&MM.Step(data,cup,13,5).Contains("+7"),"新购金酒按付后余额");
        if(t<=4){
            string temp=MM.ClassNote(data,Row("突击协议-散兵"),actual);
            ok(temp.Contains("20%")&&!temp.Contains("德克萨斯"),"散兵计编队，不数已招替补");
        }
        if(t==4)ok(MM.ClassNote(data,Row("贪婪天平"),actual).Contains("不预支"),"不花未到账的三锭");
        if(t<=5){
            var stamp=Row("坎诺特印记");
            RecordRelic(run,stamp,true,null);var marked=RelicBridge.View(run);
            ok(MM.Preview(offer,0,marked,gamma,8)?.Stamp==(t<=4?1:0)&&MM.Preview(offer,0,marked,stamp,8)==null,
               "行商成交和通关转存分开，买印记本身不多记一笔");
            if(t==3)ok(MM.Preview(offer with{Echo=2},0,marked,gamma,8)==null,"协语与印记叠加先确认实收");
            RecordRelic(run,stamp,false,null);ok(!MM.HasMark(RelicBridge.View(run)),"移除印记立即撤销");
        }
        Slot ItemFor(Benefit b,int number)=>new(Catalog.Items.Single(x=>x.id==b.Id),number);
        var sheet=new Stall(new[]{ItemFor(gamma,8),ItemFor(book,4),ItemFor(blood,16)},31);
        var one=sheet with{Rows=new[]{ItemFor(Row("玻璃小鸟"),12)}};
        ok(QuoteShop(one).Top==null,"只知有希望收益，没确认缺口时不催买");
        var msg=new Reading(null,null,false,sheet.Summary,Array.Empty<Box>(),Array.Empty<Item>(),run.Floor){Shop=sheet};
        string before=JsonSerializer.Serialize(run);
        void Number(string name,int price){
            tap("筹款 · "+name);foreach(char c in price.ToString())tap("筹款 · "+c);tap("筹款 · 确认");
        }
        Apply(msg,true,true);shot("shelf",1366,768);
        string Hit(string key)=>EvidenceText("商店 · 条件 "+key);
        ok(Hit(gamma.Id).Contains("2–"+(1+gain))&&Hit(gamma.Id).Contains(t==5?"远程":"攻速"),"桌面实价和同名差异 "+Hit(gamma.Id));
        ok(Hit(book.Id).Contains("澄闪"),"桌面可查进阶对象");
        tap("商店 · 筹款");fundSelect["可刷"](s.RollsLeft);
        if(t==5){Number("本次票价",2);Number("手里票券",3);Number("预留票券",1);}
        if(t==6)Number("本次锭价",4);
        Number("第一件",12);Number("第二件",12);
        Number("要留合计",6);
        string Read(string word)=>EvidenceText("筹款 · "+word);
        shot("envelope",1600,900);shot("compact",960,580);
        ok(Read("现钱上限").Contains("最多再花 "+(7-fee)+" 锭"),"桌面余额和购货空间 "+Read("现钱上限"));
        ok(Read("新货 "+book.Name).Contains(t==6?"少 1 锭":"另余 3 锭"),"分件比较剩余额度 "+Read("新货 "+book.Name));
        ok(Read("希望 "+gamma.Name).Contains("2–"+(1+gain)),"筹款同价区间一致");
        tap("筹款 · 移除预算");ok(Read("现钱上限")=="","只清试算");
        tap("筹款 · 返回");tap("关闭购物建议");
        Apply(msg,false,false);
        if(MarketFor(true)!=null)throw new InvalidOperationException("导图复送不能变为浮栏实况");
        ApplyObserved(msg with{},false,false,Environment.TickCount64-450);
        if(MarketFor(true) is not {CheckingCash:true,Quote.Money:null})
            throw new InvalidOperationException("导图后的首张实况不能核准余额");
        Apply(msg with{},false,false);Demo();tap("查看购买建议");tap("商店 · 筹款");fundSelect["可刷"](s.RollsLeft);
        if(t==5){Number("本次票价",2);Number("手里票券",3);}
        if(t==6)Number("本次锭价",4);
        Number("第一件",12);Number("第二件",12);shot("hud",1600,900);
        ok(Read("现钱上限").Contains("最多再花 "+(7-fee)+" 锭"),"浮栏试算可见 "+Read("现钱上限"));
        ok(MarketChoice(hudMarket!,QuoteShop(sheet))==null,"保留新货预算，当前非救命商品不能抬头首推");
        tap("筹款 · 返回");Demo();ClearMarket();
        ok(before==JsonSerializer.Serialize(run),"试算不改本局");
        var special=t switch{6=>Row("沙盘β"),5=>Row("圆木轮"),4=>Row("巴别塔誓言"),_=>Row("人偶之家")};
        var priceSheet=sheet with{Rows=new[]{ItemFor(special,1)}};
        Apply(msg with{Shop=priceSheet},true,true);
        var extra=EvidenceText("商店 · 首放 "+special.Id);
        ok(extra.Contains("费"),"首放 · 商店核对出战改价或开场费用 "+extra);
        shot("price-offer",1366,768);tap("关闭购物建议");ClearMarket();
        ok(before==JsonSerializer.Serialize(run),"首放 · 候选不入袋");
        OpenRelic(false,special);tap("藏品 · 掉落与商店");tap("藏品 · 条目 "+special.Id);
        edit("藏品 · 商店价格").Text="1";tap("藏品 · 标价比较");
        var offerText=EvidenceText("藏品 · 首放 "+special.Id);
        ok(offerText==extra,"首放 · 同价同队手填和货架一致 "+offerText);
        shot("price-compare",1366,768);
        OpenRelic(false,gamma);tap("藏品 · 掉落与商店");tap("藏品 · 条目 "+gamma.Id);
        edit("藏品 · 商店价格").Text="8";tap("藏品 · 标价比较");shot("manual",1366,768);
        var manual=EvidenceText("藏品 · 试算 "+gamma.Id);
        ok(manual.Contains("2–"+(1+gain)),"手填页和实价一致 "+manual);
        if(t==5){
            var complex=Row("无墨长卷");
            ok(complex.Parts.Any(p=>p.N("rate")==0.3m)&&MM.Direct(complex)==0&&MM.Preview(offer,2,data,complex,8)==null,
                "无墨长卷含额外系数，不作确定可付档");
            var cart=Row("奔兽战车");
            ok(all.Count(b=>GardenCost.Condition(b).Length>0)==3&&GardenCost.Check(gamma,120,144,20)==null,"界园三种 99 费门槛");
            ok(GardenCost.Check(cart,144,144,46) is {Left:98,Retains:false,Floor:145,MaxPrice:45}&&
                GardenCost.Check(cart,144,144,45) is {Left:99,Retains:true}&&GardenCost.Check(cart,144,143,12)==null,
                "144、145 分界与上限矛盾");
            RecordRelic(run,cart,true,null);OpenRelic(false,cart);shot("dp-start",1366,768);
            void Fill(string name,string z)=>edit("藏品 · "+name).Text=z;
            Fill("场上费用","144");Fill("费用上限","144");Fill("本次部署费","46");shot("dp-98",1366,768);
            string Dp()=>EvidenceText("藏品 · 保档试算");
            ok(Dp().Contains("等满仍少 1")&&Dp().Contains("45 费以内"),"等满仍掉档 "+Dp());
            Fill("本次部署费","45");ok(Dp().Contains("仍在 99"),"改价实时复算");
            Fill("费用上限","");ok(!Dp().Contains("仍在"),"输入缺失清空旧判断");
        }
        db.NewRun();ok(CurrentMarket==null,"换局清除商店");
    }
}
