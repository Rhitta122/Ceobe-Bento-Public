// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Coach=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    void CheckCrosspaths(Action<bool,string> ok,Action<string,int,int> shot,Action<string> tap,Func<string,System.Windows.Controls.TextBox> fieldBox){
        if(!testing||!offline||!example)throw new InvalidOperationException();
        db.NewRun();ClearHeld();ClearMarket();ResetSami();ResetStory();ResetGarden();undo.Clear();
        run.Floor=Catalog.Sami?3:5;run.GoldOverride=23;run.HudStats["目标生命值"]="8/17";
        run.HudStats["希望"]="4/30";run.HudStats["抗干扰指数"]="1";
        run.Lunch=null;run.Bag.Clear();run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Ending=null;
        run.StageId=run.BossGoal="";run.Done=false;run.Difficulty=12;
        int goal=Catalog.Sami?3:1;
        foreach(string s in new[]{"米格鲁","安赛尔","克洛丝"}){Coach.AddMember(run,s,1);run.Team.Add(s);}
        EndingRoute.Set(run,new[]{goal});
        Coach.Junction J()=>Coach.Fork(run,Coach.ForkInput.From(run));
        Coach.Hedge Advice()=>Coach.CounterFor(J(),goal)!;
        void AsSeen(string id,int f,string key){
            run.StageId=id;run.Floor=f;
            var save=JsonSerializer.Serialize(run);
            OpenEndings(goal);shot(key+"-narrow",958,580);
            ok(EvidenceText("结局对策 · 题头").Contains(run.Stage!.name),"当前变体 · "+key);
            tap("取舍 · 打开结局");
            shot(key+"-plan",1320,728);tap("取舍 · 返回");
            ok(save==JsonSerializer.Serialize(run),"预览无副作用 · "+key);
        }
        void Devices(){
            var supply=RelicBridge.Here.Where(TeamRelics.Tool).OrderBy(b=>b.Id).ToArray();
            ok(supply.Length==6&&supply.All(b=>b.Theme==Coach.Theme&&
                !TeamRelics.Tool(b with{Id=b.Id+"0"})&&!TeamRelics.Tool(b with{Name="支援未知"})),
                "只匹配本主题的六种支援");
            var probe=new Run{GoldOverride=15};
            if(Catalog.Sui){
                ok(Coach.Gold(probe)==null,"界园未核余额不能拿旧记录购买");
                GardenData.Info(probe).GoldChecked=true;
            }
            var first=supply[0];
            var second=supply[3];
            RecordRelic(probe,first,true,null);
            probe.Bag[0]=probe.Bag[0] with{memo="上次确认"};
            var before=JsonSerializer.Serialize(probe);
            var view=RelicBridge.View(probe);
            var offers=supply.Skip(1).Select(b=>new TeamRelics.Offer(new Owned(b),8)).ToArray();
            var lines=RelicLadder.Rank(view,offers);
            ok(lines.Length==5&&lines.All(x=>x.Grade==RelicLadder.Band.Check&&x.Reason.Contains("替换支援补给站")&&x.Pick.Remaining==7)
                &&before==JsonSerializer.Serialize(probe),"预览换入五种不同支援 · 不改持有");
            var blocked=RelicLadder.Rank(view,new[]{offers[1] with{Price=16},offers[2] with{Confirmed=false}});
            ok(blocked.All(x=>x.Grade==RelicLadder.Band.Blocked),"道具不能绕过实际余额或未确认价签");
            RecordRelic(probe,second,true,null);
            RecordRelic(probe,second,true,null);
            ok(RelicBridge.Current(probe).SequenceEqual(new[]{second.Name})&&probe.Bag[0].used&&
                probe.Bag[0].memo=="上次确认"&&!RelicBridge.View(probe).Has(first),
                "确认起重机只换出旧件，保留备注，重复确认不叠放");
            RecordRelic(probe,first,true,null);
            ok(RelicBridge.Current(probe).SequenceEqual(new[]{first.Name})&&probe.Bag[1].used,"再次取得只留一个生效道具");
            var wrong=new Goods(first.Name,"收藏品",id:Coach.Theme==3?"rogue_4_active_tool_1":"rogue_3_active_tool_1");
            ok(!RelicBridge.IsSupport(wrong)&&RelicBridge.IsSupport(new(first.Name,"收藏品")),"跨主题拒绝，旧版无编号可识别");
            var legacy=new[]{new Owned(first),new Owned(second)};
            ok(TeamRelics.ToolNote(supply[1],legacy).Contains("多条"),"旧记录有冲突不选最后一件");
        }
        Devices();
        void PromotionCheck(){
            var trial=new Run{GoldOverride=25};
            if(Catalog.Sui)GardenData.Info(trial).GoldChecked=true;
            string name="凯尔希·思衡托";
            Coach.AddMember(trial,name,1);
            Coach.AddMember(trial,"近卫阿米娅",2);
            trial.Team.AddRange(new[]{name,"近卫阿米娅"});
            var shelf=RelicBridge.View(trial);
            var book=shelf.Catalog.Single(b=>MarketMargin.Book(b)=="medic");
            var known=JsonSerializer.Serialize(trial);
            TeamRelics.Offer Rank(Benefit b)=>new(new Owned(b),8);
            var shop=new MerchantBudget.Shop(Coach.Theme,25,0,Hope:2);
            var offer=Rank(book);
            RelicLadder.Line One(RelicShelf r)=>RelicLadder.Rank(r,new[]{offer}).Single();
            var line=One(shelf);
            ok(line.Promotion&&line.Reason.Contains(name)&&line.Pick.Remaining==17,"典训 · 出战精一，付8后余17");
            var choice=ShopChoice.Decide(shop,0,false,false,shelf,new[]{line});
            ok(choice.First==line&&choice.Gain==0&&choice.Detail.Contains("0 希望")&&choice.Price==8&&
               choice.Switch.Contains("进阶名单"),"复核当场可选性，进阶不增加希望或人数");
            ok(ShopChoice.Decide(shop with{Short=true},0,false,false,shelf,new[]{line}).First==null&&
                ShopChoice.Decide(shop with{Want=4},0,false,false,shelf,new[]{line}).First==null,
                "典训不掩盖余额及已确认的希望缺口");
            if(Coach.Theme is 3 or 4){
                var person=shelf.Roster.First(x=>x.Name==name);
                var receipt=shop with{Cash=28,Hope=3};
                RelicShelf Ready(NameTag player,int purse=28,int hold=0)=>new(shelf.Catalog,shelf.All,null,
                    new[]{player},shelf.Scene with{Coins=purse},hold);
                var ready=Ready(person);
                var cards=ready.Catalog.Where(b=>b.Name.StartsWith("游戏室管理员权限卡")).OrderBy(b=>b.Id).ToArray();
                ok(cards.Length==4,"四档权限卡独立记录");
                for(int j=0;j<cards.Length;j++){
                    var b=cards[j];
                    var expected=Catalog.Sami?new[]{0,2,2,4}[j]:j;
                    int hope=Catalog.Sami&&j>=2?1:0;
                    ok(MarketMargin.Admin(b)==(expected,hope)&&
                        MarketMargin.Admin(b with{Id="别的版本"})==null&&
                        MarketMargin.Admin(b with{Text=b.Text+"?"})==null&&
                        MarketMargin.Admin(b with{Parts=b.Parts.Concat(b.Parts).ToArray()})==null,
                        "逐档核实主题、文字与实际发放 "+b.Name);
                    var target=new TeamRelics.Offer(new Owned(b),6);
                    RelicLadder.Line Test(RelicShelf team)=>RelicLadder.Rank(team,new[]{target}).Single();
                    var one=Test(ready);
                    var pay=ShopChoice.Decide(receipt,0,false,false,ready,new[]{one});
                    ok(one.Promotion&&one.Reason.Contains(name)&&pay.First==one&&pay.Price==6&&pay.Remaining==22&&
                       pay.Gain==hope&&(expected==0||pay.Switch.Contains("到账才有 "+(22+expected)))&&
                       (hope==0||pay.Switch.Contains("希望 3 → 4")),
                       "权限卡按实价先付后返 "+b.Name+" "+pay.Reason+" "+pay.Switch);
                    ok(!Test(Ready(person,4)).Promotion&&!Test(Ready(person,28,23)).Promotion&&
                       !Test(Ready(person with{Away=true})).Promotion&&!Test(Ready(person with{Lineup=false})).Promotion&&
                       !Test(Ready(person with{UpgradeRank=2})).Promotion&&
                       !Test(Ready(person with{UpgradeRank=-2})).Promotion&&
                       !Test(Ready(person with{UpgradeJob="sniper"})).Promotion,
                       "权限卡不预借返锭或假定替补、临时干员与已精二可选 "+b.Name);
                    ok(RelicLadder.Rank(ready,new[]{target,target}).All(x=>!x.Promotion)&&
                       !RelicLadder.Rank(ready,new[]{target with{Confirmed=false}}).Single().Promotion&&
                       ShopChoice.Decide(receipt with{NextPrice=23,RollsLeft=1,Charge=0},0,false,false,ready,new[]{one}).First==null,
                       "重价、未确认与刷新预算优先 "+b.Name);
                }
                var later=shop with{NextPrice=8,SecondPrice=8,RollsLeft=1,Charge=0};
                var preserved=ShopChoice.Decide(later,0,false,false,shelf,new[]{line});
                ok(MarketMargin.Budget(later) is {Room:9}&&preserved.First==null&&preserved.Keep==16&&
                    preserved.Remaining==25&&preserved.Reason.Contains("预算"),
                    "另留两件，余9仍不以8锭典训抢首位 "+preserved.Reason);
                ok(ShopChoice.Decide(later with{NextPrice=null,SecondPrice=null},0,false,false,shelf,new[]{line}).First==line,
                    "取消新货计划后可再看本架典训");
            }
            ok(RelicLadder.Rank(shelf,new[]{offer,offer}).All(x=>!x.Promotion)&&
                !RelicLadder.Rank(shelf,new[]{offer with{Price=null}}).Single().Promotion,
                "重价、未知价不可进阶");
            ok(known==JsonSerializer.Serialize(trial),"读典训不改真实等级");
            if(Catalog.Sarkaz){
                var rod=Rank(shelf.Item("断杖-织法者")!);
                var lines=RelicLadder.Rank(shelf,new[]{offer,rod});
                var decision=ShopChoice.Decide(shop,0,false,false,shelf,lines);
                ok(decision.First?.Promotion==true&&lines.Last().Grade==RelicLadder.Band.T3,
                    "近卫阿米娅不是术师，无术师时优先核对医疗典训");
                var m=new Run{GoldOverride=25};Coach.AddMember(m,"阿米娅",1);m.Team.Add("阿米娅");
                ok(RelicLadder.Rank(RelicBridge.View(m),new[]{rod}).Single().Reason.Contains("阿米娅按术师"),
                    "按名字录入的阿米娅 · 买前提示核对职业");
            }
            trial.Team.Remove(name);
            ok(!One(RelicBridge.View(trial)).Promotion,"已有但未确认上场的对象不能索要典训");
            trial.Team.Add(name);
            foreach(int grade in new[]{-1,0,2}){
                Coach.AddMember(trial,name,grade);
                ok(!One(RelicBridge.View(trial)).Promotion,"未核、精零、精二不能以典训为优先 "+grade);
            }
            Coach.AddMember(trial,name,1);
            Coach.AddMember(trial,"白面鸮",1);trial.Team.Add("白面鸮");
            ok(One(RelicBridge.View(trial)).Reason.Contains("只选一人"),"多名精一，仍只进阶一人");
        }
        PromotionCheck();
        int supported=RelicBridge.Here.Count(t=>FieldLinks.Rule(t)!=null);
        bool Extra(Benefit b)=>b.Name is "支柱-援护" or "铁卫-突破" or "折戟-锋刃" or "锈刃-研磨" or "折戟-裂岩" or "断杖-波纹";
        int priorKinds=RelicBridge.Here.Count(t=>!Extra(t)&&FieldLinks.Rule(t)!=null);
        ok(priorKinds==(Catalog.Sami?22:Catalog.Sarkaz?19:0),"供层、分支与编队协议按本主题核定 "+priorKinds);
        ok(supported==(Catalog.Sami?26:Catalog.Sarkaz?25:0),"先锋以外的减费、落地、范围和近卫加攻 "+supported);
        if(Catalog.Sami||Catalog.Sarkaz){
            var shelf=RelicBridge.View(run);
            var protocol=shelf.Item("破坏协议-压制")!;
            var sample=new[]{new NameTag("砾",true),new NameTag("望",true),new NameTag("史都华德",true),
                new NameTag("阿消",false),new NameTag("林",true,true),new NameTag("古米",true)};
            RelicShelf New(NameTag[] all,params Benefit[] items)=>new(shelf.Catalog,shelf.All,null,all,shelf.Scene,
                stock:items.Select(x=>new StoredItem{Id=x.Id}));
            if(Catalog.Sarkaz){
                var only=new NameTag("维什戴尔",true);
                RelicShelf Single(NameTag who,int? life=1,params string[] names)=>new(shelf.Catalog,shelf.All,null,
                    new[]{who},shelf.Scene with{Hearts=life,Ceiling=2,Coins=82},stock:names.Select(s=>new StoredItem{Id=shelf.Item(s)!.Id}));
                TeamRelics.Offer O(string key,int cost=0)=>new(new Owned(shelf.Item(key)!),cost);
                var gun=O("轰鸣之手");var miss=O("裂岩之手");var mark=O("坎诺特印记");
                var actual=Single(only);
                RelicLadder.Line Best(NameTag who)=>RelicLadder.Rank(Single(who),new[]{miss,mark,gun})[0];
                var best=Best(only);
                var inverted=RelicLadder.Rank(actual,new[]{gun,mark,miss});
                ok(inverted[0].Pick.Entry==gun&&inverted[0].Grade==best.Grade&&inverted[0].Reason==best.Reason,
                   "单人编队倒序仍先核有触发条件的免费选项");
                var gallery=RelicLadder.Catalog(actual);
                ok(gallery.Any(r=>r.Inspect)&&gallery.Select(r=>r.Grade).SequenceEqual(gallery.Select(r=>r.Grade).OrderBy(g=>g)),
                   "整套图鉴按梯度分组，不插入本组三选一的比较次序");
                ok(best.Pick.Entry==gun&&best.Inspect&&best.Grade==RelicLadder.Band.Check&&best.Reason.Contains("首击")&&
                    best.Reason.Contains("5秒")&&best.Reason.Contains("维什戴尔"),"条件匹配在无适配者之前 "+best.Reason);
                foreach(var other in new[]{only with{Away=true},only with{Lineup=false},new NameTag("能天使",true)}){
                    var row=RelicLadder.Rank(Single(other),new[]{gun}).Single();
                    ok(!row.Inspect&&row.Grade!=RelicLadder.Band.T2,"职业不等于分支，替补与暂离不抬级 "+other.Name);
                }
                var paid=RelicLadder.Rank(actual,new[]{miss with{Price=12},gun with{Price=16}});
                ok(paid[0].Inspect&&paid[0].Grade==RelicLadder.Band.Check&&!MarketMargin.Priority(paid[0])&&
                    ShopChoice.Decide(new(4,82,0),0,false,false,actual,paid).First==null,
                    "实价在名单中先核触发，不让有条件收益自动花钱");
                var crown=O("国王的延伸");var flash=O("“小格兰法洛”");
                var live=Single(only,1,"高闪相机");
                var compare=RelicLadder.Rank(live,new[]{miss,flash,crown});
                ok(compare[0].Grade==RelicLadder.Band.T2&&compare[0].Reason.Contains("3%")&&
                    compare[1].Inspect&&compare[1].Reason.Contains("高闪相机")&&compare[1].Reason.Contains("第一漏")&&
                    compare[2].Pick.Entry==miss,"一血、漏后备选、无人适用分开 "+string.Join("/",compare.Select(x=>x.Reason)));
                foreach(int? hp in new int?[]{null,2,3}){
                    var none=RelicLadder.Rank(Single(only,hp),new[]{crown,flash});
                    ok(none.All(x=>x.Grade==RelicLadder.Band.Check&&!x.Inspect),"血量未确认、超上限、回升，不能继续吃国王 "+hp);
                }
                var eventOptions=new[]{O("美愿时代的留恋"),O("死仇时代的恨意"),O("希望时代的涂鸦")};
                var compareGift=RelicLadder.Rank(actual,eventOptions,3);
                ok(compareGift[0].Reason.Contains("希望 +3")&&compareGift[0].Reason.Contains("不再出紧急")&&
                    compareGift[1].Reason.Contains("82 → 92")&&compareGift[2].Grade==RelicLadder.Band.Risk,
                    "相遇 · 只凭已核希望缺口比较，不承诺刷新 "+string.Join("/",compareGift.Select(x=>x.Reason)));
                var paired=New(new[]{new NameTag("宴",true),new NameTag("乌尔比安"),new NameTag("卡达",true)});
                var matrix=RelicLadder.Rank(paired,new[]{O("折戟-裂岩",12),O("断杖-波纹",12),O("波纹之手",16)});
                ok(matrix.Single(x=>x.Pick.Entry.Candidate.Item.Name=="折戟-裂岩") is {Inspect:true} disk&&
                   disk.Reason.Contains("宴")&&!disk.Reason.Contains("乌尔比安")&&disk.Reason.Contains("16%")&&
                   matrix.Any(x=>x.Reason.Contains("法伤来源不限术师"))&&matrix.Any(x=>x.Reason.Contains("卡达")&&x.Reason.Contains("锁技")),
                   "实放供层和个人触发分离 "+string.Join("/",matrix.Select(x=>x.Reason)));
                ok(new[]{gun,O("波纹之手"),O("折戟-裂岩"),O("断杖-波纹")}.All(q=>
                    FieldLinks.Rule(q.Candidate.Item with{Text="未核版本"})==null),"改描述不套未核磁盘和手");
            }
            foreach(var (card,carrier,other,part) in new[]{("支柱-援护","浊心斯卡蒂","红","提供者"),
                 ("铁卫-突破","黍","伊内丝","−3"),("折戟-锋刃","史尔特尔","白面鸮","+25%"),
                 ("锈刃-研磨","麒麟R夜刀","德克萨斯","再部署")}){
                var item=shelf.Item(card)!;
                var squad=new[]{new NameTag(carrier,true),new NameTag(other,true)};
                var ownedCard=New(squad,item);
                string reason=RelicLadder.Rank(New(squad),new[]{new TeamRelics.Offer(new Owned(item),0)}).Single().Reason;
                ok(FieldLinks.ForBid(ownedCard,carrier,false).Contains(part)&&FieldLinks.ForBid(ownedCard,other,false)==""&&
                   FieldLinks.Rule(item with{Id="未核"})==null&&FieldLinks.Rule(item with{Text="旧"})==null,
                   "已持和职业反例 "+card);
                ok(reason.Contains(carrier)&&reason.Contains(part),"领取前核范围和对象 "+card+" "+reason);
            }
            var blade=shelf.Item("折戟-破釜沉舟")!;
            var mix=new[]{new NameTag("乌尔比安",true),new NameTag("仇白",true),new NameTag("锏",true,true),new NameTag("铎铃")};
            var bladeLine=RelicLadder.Rank(New(mix),new[]{new TeamRelics.Offer(new Owned(blade),16)}).Single();
            ok(bladeLine.Reason.Contains("乌尔比安")&&bladeLine.Reason.Contains("仍是 0")&&bladeLine.Reason.Contains("仇白")&&
                !bladeLine.Reason.Contains("铎铃")&&!bladeLine.Reason.Contains("锏")&&bladeLine.Grade==RelicLadder.Band.Risk,
                "重剑手和同队近卫分开核减防，保留风险 "+bladeLine.Reason);
            var held=New(sample,blade);
            ok(FieldLinks.ForBid(held,"石英",false).Contains("仍是 0")&&FieldLinks.ForBid(held,"锏",false).Contains("承伤")&&
               FieldLinks.ForBid(held,"锏",false).Contains("−40%")&&FieldLinks.ForBid(held,"黍",false)=="","已持不诱导硬转");
            foreach(var (card,directName,skip) in new[]{("医者-妙手","调香师","黍"),("残弩-百步穿杨","维什戴尔","艾拉"),("锈刃-可视静谧","艾拉","维什戴尔")}){
                var buff=shelf.Item(card)!;
                ok(FieldLinks.ForBid(New(sample,buff),directName,false).Contains(card)&&FieldLinks.ForBid(New(sample,buff),skip,false)==""&&
                   FieldLinks.Rule(buff with{Text="改版"})==null,"核对应职业与版本 "+card);
            }
            if(Catalog.Sami){
                var turbo=shelf.Item("极速之手")!;
                var torch=shelf.Item("不灭的火炬")!;
                var horn=shelf.Item("岩角号")!;
                var heldSpeed=New(sample,torch,horn,turbo);
                string fast=FieldLinks.ForBid(heldSpeed,"缄默德克萨斯",false);
                ok(fast.Contains("+120")&&fast.Contains("岩角号")&&fast.Contains("不灭的火炬")&&
                   FieldLinks.ForBid(heldSpeed,"艾拉",false)=="","邻位冲突看同一人 "+fast);
                var compare=RelicLadder.Rank(New(new[]{new NameTag("艾拉",true),new NameTag("砾",true)},horn),
                    new[]{new TeamRelics.Offer(new Owned(turbo),0)}).Single().Reason;
                ok(compare.Contains("砾")&&compare.Contains("岩角号")&&!compare.Contains("艾拉"),"免费拿之前看分支 "+compare);
            }
            var cup=shelf.Item("金酒之杯")!;
            var seven=new[]{"莫斯提马","温蒂","林","麒麟R夜刀","伊桑","阿","澄闪","浊心斯卡蒂","焰影苇草","纯烬艾雅法拉","伊内丝","锏"}
                .Select(n=>new NameTag(n,true)).Append(new NameTag("霍尔海雅",true,true)).Append(new NameTag("砾",false)).ToArray();
            RelicShelf Cup(int pocket,int reserve=0)=>new(shelf.Catalog,shelf.All,null,seven,shelf.Scene with{Coins=pocket},reserve,
                stock:new[]{new StoredItem{Id=cup.Id}});
            string tPaid=FieldLinks.SpeedTrade(Cup(62),protocol,12);
            ok(tPaid.Contains("余 50")&&tPaid.Contains("7 人各净变 +28")&&tPaid.Contains("其他人 −14"),
                "实编7人协议扣持锭，未计暂离及后备 "+tPaid);
            ok(FieldLinks.SpeedTrade(Cup(62,51),protocol,12)==""&&FieldLinks.SpeedTrade(Cup(62),protocol,null)==""&&
                FieldLinks.SpeedTrade(Cup(62),protocol with{Text="旧"},12)=="","余钱与实价及版本三核");
            var gift=shelf.Item("赤金的远征")!;
            var pack=RelicLadder.Rank(Cup(31),new[]{new TeamRelics.Offer(new Owned(gift),0)});
            var free=ShopChoice.AfterClear(Cup(31),pack,2,0,15);
            ok(free.First!=null&&free.Price==0&&free.Remaining==31&&free.Detail.Contains("2 → 6")&&free.Detail.Contains("同时部署 +1"),
                "领远征后开券才有6希望和双格，不给未领取项记账 "+free.Reason+" "+free.Detail);
            ok(ShopChoice.AfterClear(Cup(31),new[]{pack[0],pack[0]},2,0,15).First==null,"重复远征不领");
            {
                var capCamp=shelf.Item("林间夜话-γ")!;
                var capLand=shelf.Item("地形图-γ")!;
                var caps=Cup(4);
                TeamRelics.Offer FreeCap(Benefit b,int? toll=0)=>new(new Owned(b),toll);
                var capLines=RelicLadder.Rank(caps,new[]{FreeCap(capLand),FreeCap(capCamp)});
                var choose=ShopChoice.AfterClear(caps,capLines,0,0,15);
                ok(choose.First?.Pick.Entry.Candidate.Item==capCamp&&choose.Price==0&&choose.Remaining==4&&
                    choose.Detail.Contains("部署 +2")&&choose.Detail.Contains(Catalog.Sami?"防御 +8%":"防御 +10%")&&
                    choose.Detail.Contains("0.5%")==Catalog.Sami,"同名两主题限额与实场分开 "+choose.Reason+" "+choose.Detail);
                ok(capLines.Any(z=>z.Reason.Contains("部署 +1")&&z.Reason.Contains(Catalog.Sami?"防御 +6%":"防御 +8%"))&&
                    FieldLinks.FreeSpace(capCamp with{Text="旧版"})==null&&FieldLinks.FreeSpace(capLand with{Parts=capCamp.Parts})==null,
                    "地形图与夜话同系列不同效果，旧版不套");
                foreach(int? mark in new int?[]{null,8}){
                    var closed=RelicLadder.Rank(caps,new[]{FreeCap(capCamp,mark)});
                    ok(ShopChoice.AfterClear(caps,closed,0,0,15).First==null,"实价或未知不套 0 锭 "+mark);
                }
                if(Catalog.Sami){
                    var ribbonCap=shelf.Item("红色蝴蝶结-γ")!;
                    var ribbon=ShopChoice.AfterClear(caps,RelicLadder.Rank(caps,new[]{FreeCap(capCamp),FreeCap(ribbonCap)}),1,2,15);
                    ok(ribbon.First?.Pick.Entry.Candidate.Item==ribbonCap&&ribbon.Detail.Contains("1 → 5")&&
                        ribbon.Detail.Contains("可用 3")&&ribbon.Detail.Contains("常规决战不算这 2 位"),"红结先补4，决战只加一位 "+ribbon.Detail);
                    var source=shelf.Item("宁静泉流")!;
                    var notesSignal=new List<string>();
                    var flow=RelicEconomy.Project(caps.Scene with{RecordedSignal=6,Hearts=7,Ceiling=7},
                        RelicEconomy.Read(source),4,notesSignal);
                    ok(flow is {RecordedSignal:null,Hearts:10,Ceiling:10}&&notesSignal.Any(x=>x.Contains("常规视野已覆盖")&&
                        x.Contains("实收"))&&!notesSignal.Any(x=>x.Contains("6 → 8")),"泉流标注不预支，目标生命照算 "+string.Join(" ",notesSignal));
                    var afterStock=new[]{"断杖-苦难巫咒","林间夜话-γ","残弩-交叉火力","折戟-典训"}
                        .Select(n=>FreeCap(shelf.Item(n)!)).ToArray();
                    var noPaid=Cup(0);
                    var declared=ShopChoice.AfterClear(noPaid,RelicLadder.Rank(noPaid,afterStock),4,0,15);
                    ok(declared.First?.Pick.Entry.Candidate.Item==capCamp&&declared.Remaining==0,
                        "零价仍避开损血，先看攻防和部署位 "+declared.Reason+" "+declared.Detail);
                }
            }
            if(Catalog.Sami){
                var fire=shelf.Item("不灭的火炬")!;
                var pay=Cup(56);
                var lines=RelicLadder.Rank(pay,new[]{new TeamRelics.Offer(new Owned(fire),18),new TeamRelics.Offer(new Owned(protocol),12)});
                string pair=FieldLinks.SpeedPair(pay,lines,0);
                ok(pair.Contains("共付 30")&&pair.Contains("余 26")&&pair.Contains("合计 0")&&pair.Contains("邻 1 人 +30")&&
                    pair.Contains("其他人无邻位 −42"),"先花6锭，再看同架两件 "+pair);
                ok(ShopChoice.Decide(new MerchantBudget.Shop(3,56,0),0,false,false,pay,lines).Detail.Contains(pair)&&pair.Length>0&&
                   FieldLinks.SpeedPair(pay,lines,27)==""&&FieldLinks.SpeedPair(pay,lines.Concat(lines).ToArray(),0)=="",
                    "整店合计与手动预留，重价冲突不拼单");
                ok(FieldLinks.SpeedTrade(pay,fire,18).Contains("邻 1 人 +2"),"单火炬18跨四档");
            }
            var claws=shelf.Item("钝爪-爆发")!;
            var sp6=shelf.Item("古高卢银币")!;
            var cast=new NameTag("豆苗",true,false,1){UpgradeRank=2};
            var spTeam=new[]{cast,new NameTag("伊内丝",true,false,2){UpgradeRank=1},
                new NameTag("桃金娘",true,true,1){UpgradeRank=2},new NameTag("嵯峨")};
            var spOffer=new TeamRelics.Offer(new Owned(claws),0);
            string SpLine(RelicShelf x,TeamRelics.Offer o)=>RelicLadder.Rank(x,new[]{o},null,RelicBridge.People).Single().Reason;
            var standard=New(spTeam,sp6);
            var spNote=SpLine(standard,spOffer);
            ok(spNote.Contains("七级17→2、专三9→0")&&spNote.Contains("伊内丝")&&spNote.Contains("七级3→0")
                &&!spNote.Contains("桃金娘 首次")&&!spNote.Contains("嵯峨 首次")&&!spNote.Contains("S3"),"七级和专三只按首次门槛，实编 "+spNote);
            var uncertain=SpLine(New(spTeam,shelf.Item("钝爪-熟稔")!,sp6),spOffer);
            ok(uncertain.Contains("取整")&&!uncertain.Contains("七级"),"另有技能消耗修正不给绝对值 "+uncertain);
            var spSolo=SpLine(New(new[]{cast with{UpgradeRank=1}}),spOffer);
            ok(spSolo.Contains("七级23→8")&&!spSolo.Contains("专三")&&!spSolo.Contains("S2"),"精一指定技能 "+spSolo);
            ok(!SpLine(New(new[]{cast with{UpgradeRank=-1}}),spOffer).Contains("七级"),"精英未知不猜");
            ok(!SpLine(standard,spOffer with{Confirmed=false}).Contains("七级")&&
                !SpLine(standard,spOffer with{Price=null}).Contains("七级")&&
                !SpLine(New(spTeam,claws),spOffer).Contains("七级"),"未核或重复不算");
            string Quote(string name,int skill,int rank=2,bool own=false)=>FieldLinks.FrontBid(
                New(spTeam,claws,sp6),RelicBridge.People,name,skill,rank,own);
            ok(Quote("伊内丝",3).Contains("特殊或被动")&&Quote("夜刀",1,0).Contains("没有可充能")
                &&Quote("玫兰莎",1)==""&&Quote("伊内丝",3,1).Contains("先核技能"),"跳过被动或未解锁");
            ok(Quote("豆苗",1,2,true).Contains("不重复")&&Quote("豆苗",1).Contains("专三9→0")
                &&Quote("豆苗",1,1).Contains("七级17→2")&&Quote("芬",1,1).Contains("七级13→0"),"券面反查和银币冲抵");
            ok(FieldLinks.FrontBid(standard,RelicBridge.People,"豆苗",1,2,false)=="","没持有不算");
            var loaded=New(sample,protocol);
            string hint=FieldLinks.ForBid(loaded,"阿消",false);
            ok(hint.Contains("3 人")&&hint.Contains("+18")&&hint.Contains("+24")&&hint.Contains("同类换人"),"三人在队与净增一人 "+hint);
            var promote=FieldLinks.ForBid(loaded,"望",true);
            ok(promote.Contains("+18")&&!promote.Contains("+24")&&FieldLinks.ForBid(loaded,"古米",true)=="","晋升、职业和替补");
            ok(FieldLinks.ForBid(New(new[]{new NameTag("砾")},protocol),"阿消",false).Contains("编队待核"),"未编队不报零");
            ok(FieldLinks.ForBid(New(new[]{new NameTag("砾",true),new NameTag("名字待核",true)},protocol),"望",false)
                .Contains("编队待核"),"未知不漏减");
            ok(FieldLinks.Rule(protocol with{Theme=Catalog.Sami?4:3})==null&&FieldLinks.Rule(protocol with{Name="未确认"})==null,"主题错位不套协议");
            var stock=New(sample);
            string Preview(Benefit b)=>RelicLadder.Rank(stock,new[]{new TeamRelics.Offer(new Owned(b),8)}).Single().Reason;
            string text=Preview(protocol);
            ok(text.Contains("+18")&&text.Contains("砾")&&!stock.Held.Any(),"货架三位只算实编 "+text);
            ok(hint.Contains("术师或特种")&&!hint.Contains("一名术师和特种"),"协议计算两职业的合并人数");
            if(Catalog.Sarkaz){
                var group=new[]{"医疗阿米娅","蜜莓","凯尔希","能天使","锡人","银灰","罗比菈塔","煌"};
                var board=New(group.Select(n=>new NameTag(n,true)).Append(new NameTag("蓝毒")).ToArray());
                var strike=shelf.Item("远程协议-遥击")!;
                var canvas=shelf.Item("统帅肖像")!;
                var tape=shelf.Item("精神治疗录像带")!;
                var feud=shelf.Item("死仇时代的恨意")!;
                var owner=board.Find("能天使");
                var body=new TestBody{Hp=1000,Atk=500};
                var eq=new[]{new Owned(feud),new Owned(strike)};
                var family=eq.Append(new Owned(canvas)).ToArray();
                var start=RelicMath.Apply(eq,owner,board.Scene);
                var finish=RelicMath.Apply(family,owner,board.Scene with{Boss=false});
                var big=RelicMath.Apply(family,owner,board.Scene with{Boss=true});
                var check=RelicMath.Compare(body,start,finish);
                ok(check.Before.Attack==760&&check.After.Attack==810&&check.After.Life==1100,"医狙四人、双方加攻和肖像的常规面板 "+check.Before.Attack+"→"+check.After.Attack+"/"+check.After.Life+
                    " · "+string.Join("；",finish.Select(x=>x.Summary)));
                var boss=RelicMath.Compute(body,big,new List<string>());
                ok(boss.Attack==910&&boss.Life==1300&&RelicMargin.Attack(start,big)==3000m/152,"险路额外 20 点百分比，只比较同类词条");
                var fresh=RelicMath.Apply(family,board.Find("银灰"),board.Scene with{Boss=true});
                ok(RelicMath.Compute(body,fresh,new List<string>()).Attack==750,"非医狙不叠协议");
                var roster=board.Scene.Team!;
                for(int n=1;n<=6;n++){
                    var list=roster.Where(a=>a.Job is "sniper" or "medic").Append(board.Find("白金")).Append(board.Find("蓝毒")).Take(n).ToArray();
                    var s=RelicMath.Apply(family,owner,board.Scene with{Team=list.Append(list[0]).ToArray(),Boss=true});
                    ok(RelicMath.Compute(body,s,new List<string>()).Attack==750+40*n,"实编逐人计数、重复不叠 "+n);
                }
                var link=start.Single(t=>t.Source.Id==strike.Id);
                var other=start.Single(t=>t.Source.Id==feud.Id);
                bool Combine(Influence x)=>RelicMath.Combine(Stat.Attack,new[]{x,other});
                ok(other.Amount(Stat.FoeAttack)==20&&Combine(link)&&!Combine(link with{Partial=true})&&!Combine(link with{Mode=Channel.Trigger})&&
                   !Combine(link with{Source=strike with{Theme=3}})&&!Combine(link with{Source=strike with{Name="待核"}})&&
                   !Combine(link with{Terms=new[]{new Delta(Stat.Attack,31)}}),"非同层、数量冲突和未知不得算");
                ok(Preview(canvas).Contains("各 +30%")&&Preview(tape).Contains("免疫"),"全队、限定与控制三者分开");
                ok(FieldLinks.SharedTip(canvas with{Text="版本改变"})=="","不外推异版文本");
                var locked=RelicLadder.Rank(board,new[]{new TeamRelics.Offer(new Owned(canvas),990)});
                ok(locked.Single().Grade==RelicLadder.Band.Blocked&&!locked[0].Reason.Contains("各 +30%"),"买不起优先");
            }
            if(Catalog.Sami){
                var edge=shelf.Item("锈刃-锋芒发硎")!;
                string force=Preview(edge);
                ok(force.Contains("砾")&&force.Contains("望")&&force.Contains("推拉")&&force.Contains("+40%"),"特种攻击和力度分开 "+force);
                ok(FieldLinks.ForBid(New(sample,edge),"阿消",false).Contains("推拉")&&
                    FieldLinks.ForBid(New(sample,edge),"史都华德",false)=="","已持锈刃的适用职业");
            }
        }
        LargeVoucher();
        void LargeVoucher(){
            // Quoted cards are a set of visible candidates, never proof of the two scroll ends.
            run.StageId="";run.Floor=3;run.Bag.Clear();run.CoachTicket="重装";
            var big=BossGuide.Actors.Values.Where(a=>a.job=="重装"&&!a.loan&&a.name!="米格鲁")
                .Select(a=>a.name).OrderBy(x=>x,StringComparer.Ordinal).Take(36).ToArray();
            var prices=string.Join(" ",big.Select((n,i)=>n+"="+(i%3==0?0:7)));
            Coach.Slate CheckBid(string input,Coach.Voucher kind=Coach.Voucher.Normal)=>
                Coach.Compare(run,Coach.Diagnose(run,Coach.Target(run)),input,kind);
            var slate=CheckBid(prices);
            ok(big.Length==36&&slate.Options.Length==36&&slate.Skipped.Length==0&&
               slate.Options.All(o=>!o.Spend||o.Price==0)&&slate.Observed is {Visible.Length:36,Complete:false},
               "36 人分屏合并，保留预算与不完整标记 "+slate.Hint);
            var conflict=CheckBid(prices+" "+big[0]+"=2");
            ok(conflict.Options.Length==35&&!conflict.Options.Any(o=>o.Name==big[0])&&
               conflict.Skipped.Any(n=>n.Contains("冲突")),"大券冲突项两价都撤");
            if(Coach.Black)ok(CheckBid(prices,Coach.Voucher.Emergency).Options.Length==0,"应急雇佣仍只收本屏");
            run.CoachTicket="";
            var multi=BossGuide.Actors.Values.Where(a=>!a.loan&&a.stars>=5&&BossGuide.Canon(a.name)==a.name)
                .OrderBy(a=>a.name,StringComparer.Ordinal).Take(173).Select(a=>a.name+"=7").ToArray();
            var all=CheckBid(string.Join(" ",multi));
            ok(multi.Length==173&&all.Options.Length==multi.Length&&all.Options.All(a=>!a.Spend)&&
                all.Observed is {Complete:false},"跨职业只比较实际给定的报价");
            MainRoute();OpenLunch(false);tap("参谋 · 招募");
            lunchKind=Coach.Voucher.Normal;lunchQuote=string.Join(" ",multi.Take(47));var prev=JsonSerializer.Serialize(run);
            LunchRefresh(false);shot("multi",1100,640);
            int Count()=>ThemeElements<System.Windows.Controls.TextBlock>((DependencyObject)Content).Count(x=>x.Uid.StartsWith("留希望 · 排列 "));
            ok(Count()==24,"先显示部分，保留所有实价");
            tap("参谋 · 展开更多券面");shot("more",1250,720);
            ok(Count()==47&&prev==JsonSerializer.Serialize(run),"展开剩余 23 份不改档");
            lunchQuote="";tap("参谋 · 返回地图");
        }
        run.Floor=Catalog.Sami?3:5;
        if(Catalog.Sami){
            run.Floor=2;run.Bag.Add(new("路网","收藏品"));run.Log("获得收藏品 · 路网");run.Floor=3;
            var board=new Board{floor=3,template="sami",ok=true};
            void At(int c,int y,string label)=>board.nodes.Add(new Spot{col=c,x=.1+.23*c,y=.25+.18*y,row=y,type=label});
            At(0,0,"作战");At(0,1,"不期而遇");At(0,2,"先行一步");At(1,2,"紧急作战");At(2,2,"命运所指");
            At(1,0,"作战");At(2,0,"命运所指");At(1,1,"作战");At(2,1,"作战");
            board.edges=new(){new[]{0,1},new[]{1,2},new[]{2,3},new[]{3,4},new[]{0,5},new[]{5,6},new[]{7,8}};
            var edit=new RouteChanges(board);
            SamiRoute.Result Go(int? steps,int option=0)=>SamiRoute.Solve(board,run,new(),0,option,steps,false,edit);
            var save=board.Signature();
            ok(Go(null).Note.Contains("余额待核")&&Go(0).Note.Contains("还差 2 点")&&Go(1).Note.Contains("还差 1 点"),"三线底路不足与未读分开");
            ok(Go(2).Main is {First:1,Cost:2}&&Go(2).Note.Contains("现有 2 点够到命运"),"目标自动接线，纵移两次");
            ok(edit.Mark(1,SamiCredit.Migration)&&Go(0).Note.Contains("还差 1 点")&&Go(1).Main?.First==1,
                "进格先付再补，起手不能预支");
            edit.ClearMarks();
            foreach(var pair in new[]{new[]{3,7},new[]{4,8}}){
                board.edges.Add(pair);
                ok(!Go(3).Note.Contains("悲观者囚笼")&&edit.Skip(pair[1])&&!Go(3).Note.Contains("三线底路")&&
                    Go(3).Main?.First!=1,"标走过不能消掉原有纵线 "+pair[0]);
                edit.Restore();board.edges.Remove(pair);
            }
            board.rewrite=true;ok(!Go(3).Note.Contains("三线底路"),"改写拒推");board.rewrite=false;
            ok(!Go(3,6).Note.Contains("三线底路")&&save==board.Signature(),"二线不套，原图不改");
            {
                var trail=new Run{Floor=4};trail.Bag.Add(new("路网","收藏品"));trail.Log("获得收藏品 · 路网");trail.Floor=5;
                {
                    var fork=new Board{floor=5,template="sami",ok=true,observed=true};
                    void Add(int c,int row,string name)=>fork.nodes.Add(new Spot{
                        col=c,row=row,x=.12+.16*c,y=.15+.11*row,type=name});
                    Add(0,4,"诡意行商");Add(0,2,"失与得");
                    Add(1,2,"作战");Add(1,4,"紧急作战");Add(2,2,"作战");Add(2,5,"凶戾的预感");Add(3,2,"命运所指");Add(3,4,"命运所指");
                    fork.edges=new(){new[]{0,1},new[]{1,2},new[]{0,3},new[]{2,4},new[]{3,5},new[]{4,6},new[]{5,7}};
                    var changes=new RouteChanges(fork);
                    SamiRoute.Result Plan(int op=7,int from=0)=>SamiRoute.Solve(fork,trail,new(),from,op,5,false,changes);
                    bool Watch()=>Plan().Note.Contains("底部战斗尚未揭晓");
                    string fingerprint=fork.Signature();
                    ok(Watch()&&Plan().Main is {First:3,Targets:0,Cost:0}&&Plan().Note.Contains(SamiRoute.NoTarget)&&
                        Plan().Alternate is {First:1,Cost:1}&&Plan().AlternateNote.Contains("待核"),"只露凶戾，保留免费核对线和原收益线 "+Plan().Note);
                    ok(!Plan(1).Note.Contains("尚未揭晓")&&Plan(1).Main?.First==1,"不影响稳健目标");
                    fork.rewrite=true;ok(!Plan().Has&&Plan().Note.Contains("先别纵移")&&Plan(1).Has,"改写中的付费岔路等重读");
                    var paid=Plan(7,1);
                    ok(paid.Has,"向下保底时不套上转提示");
                    fork.rewrite=false;fork.nodes[5].type="紧急作战";
                    ok(Plan().Note.Contains("至少留 0 点")&&Plan().Main?.First==3&&!Watch(),"看清紧急再提示明确底路");
                    fork.edges.Add(new[]{2,3});
                    ok(Plan().Main?.Cost==2&&Plan().Alternate?.Cost==0&&Plan().Note.Contains("走法要花 2 点")&&
                        Plan().Note.Contains("备选也接同一处命运")&&!Plan().AlternateNote.Contains("走法要花"),"明确绕路实付与底路最低成本");
                    fork.edges.RemoveAt(fork.edges.Count-1);
                    fork.nodes[5].type="作战";ok(Plan().Main?.First==1&&!Watch(),"普通战不借提示");
                    fork.nodes[5].type="凶戾的预感";
                    foreach(var e in new[]{new[]{4,5},new[]{6,7},new[]{4,7},new[]{5,6}}){
                        fork.edges.Add(e);ok(!Watch(),"排除纵线、双入和双出");fork.edges.RemoveAt(fork.edges.Count-1);
                    }
                    fork.inferred.Add(new[]{1,2});ok(!Watch(),"推测线不当已核");fork.inferred.Clear();
                    ok(changes.Skip(2)&&!Watch(),"用户排除以后不猜");changes.Restore();
                    trail.HudStats["目标生命值"]="1/20";
                    ok(Plan().Main?.First==1,"低生命保留原风险偏好");
                    trail.HudStats.Remove("目标生命值");
                    ok(Plan(7,1).Main?.First==2&&Watch()&&fingerprint==fork.Signature(),"不从上面花抗硬下，不改图");
                }
                Board Crop(bool past){
                    var p=new Board{template="sami",source="窗口 · 可见节点",floor=5,ok=true,auto=true,observed=true,
                                    time=DateTime.Today.AddMinutes(past?34:35)};
                    void Pin(int x,int y,string value,bool here=false){
                        int c=x+(past?1:0);
                        p.nodes.Add(new Spot{type=value,row=y,col=c,x=.09+.16*c,y=.2+.08*y,current=here});
                    }
                    Pin(0,1,"失与得");Pin(0,3,"作战");Pin(0,5,"得偿所愿");Pin(0,7,past?"紧急作战":"诡意行商",!past);
                    Pin(1,7,"命运所指");Pin(1,5,past?"凶戾的预感":"作战");Pin(2,5,"诡秘的预感");Pin(3,6,"命运所指");
                    Pin(1,3,"紧急作战");Pin(3,4,"命运所指");
                    p.edges=new(){new[]{3,4},new[]{4,6},new[]{2,5},new[]{5,6},new[]{6,7},new[]{1,8},new[]{6,9}};
                    return p;
                }
                var from=Crop(true);var landed=Crop(false);var trial=new RouteChanges(landed);
                SamiRoute.Result After()=>SamiRoute.Solve(landed,trail,new(),3,7,0,false,trial);
                bool Clue()=>After().Note.Contains("核对是否为悲观者囚笼");
                var rawRoute=After();
                ok(rawRoute.Main?.First==4&&!Clue(),"单图无原紧急，商店不推囚笼");
                trail.Log("旧",from);trail.Log("本图",landed);
                var kept=JsonSerializer.Serialize(trail);
                ok(Clue()&&After().Main?.First==4&&After().Main?.Value==rawRoute.Main?.Value&&
                    !After().Note.Contains(SamiRoute.NoTarget)&&kept==JsonSerializer.Serialize(trail),"只提醒核对，商店不回写成紧急，命运不算赠礼 "+After().Note);
                foreach(var p in new[]{from,landed}){
                    p.edges.Add(new[]{4,5});ok(!Clue(),"命运有纵线不接旧图");p.edges.RemoveAt(p.edges.Count-1);
                    p.edges.Add(new[]{3,2});ok(!Clue(),"入口有纵线不接旧图");p.edges.RemoveAt(p.edges.Count-1);
                    p.edges.Add(new[]{2,4});ok(!Clue(),"命运两处入口不接旧图");p.edges.RemoveAt(p.edges.Count-1);
                    p.observed=false;ok(!Clue(),"未核实不接");p.observed=true;
                    p.inferred.Add(new[]{3,4});ok(!Clue(),"推测边不接");p.inferred.Clear();
                    p.nodes[6].type="险路恶敌";ok(!Clue(),"首领前一格不接");p.nodes[6].type="诡秘的预感";
                    p.nodes[6].manual=true;ok(!Clue(),"手改地标不接");p.nodes[6].manual=false;
                }
                from.nodes[0].type="作战";from.nodes[2].type="作战";ok(!Clue(),"无邻近地标不接");
                from.nodes[0].type="失与得";from.nodes[2].type="得偿所愿";
                from.nodes[3].type="作战";ok(!Clue(),"原图普通作战不能当紧急");from.nodes[3].type="紧急作战";
                trial.Skip(5);ok(!Clue(),"试算去边不接");trial.Restore();
                landed.rewrite=true;ok(!Clue(),"过渡帧不接");landed.rewrite=false;
                trail.IgnoredAreas=new(){5};ok(!Clue(),"已排除的层不接");trail.IgnoredAreas=null;
                ok(Clue(),"恢复条件");trail.Bag.Add(new("无垠赠礼","收藏品"));ok(!Clue(),"已取得不再问");
            }
            run.Bag.Add(new("无垠赠礼","收藏品"));
            ok(!Go(3).Note.Contains("三线底路")&&Advice().Posts.SequenceEqual(new[]{Role.Heal,Role.Burst}),"拿花后不再追底路，不预支哨兵");
            AsSeen("ro3_b_6_b",6,"sentinel");
            ok(Advice().Posts.Count(t=>t==Role.Air)==2&&Advice().Detail.Contains("2.5 秒")&&Advice().Detail.Contains("苗圃"),"哨兵第二波双岗和设施");
            run.StageId="ro3_b_6";ok(!Advice().Detail.Contains("2.5 秒")&&Advice().Detail.Contains("5 秒")&&
                Advice().Detail.Contains("10 秒")&&Advice().Detail.Contains("范围内苗圃"),"园丁不借哨兵窗口");
            run.Bag.Add(new("猎人的洞察","收藏品",used:true));
            ok(!Advice().Detail.Contains("50% 防御"),"已用藏品不计");
            run.Bag[^1]=new("猎人的洞察","收藏品",id:"rogue_3_relic_fight_6");
            ok(!Advice().Detail.Contains("50% 防御"),"名实冲突不计");
            run.Bag[^1]=new("猎人的洞察","收藏品");
            run.Bag.Add(new("“永夜的窥视”","收藏品"));
            string garden=Advice().Detail;
            ok(garden.Contains("50% 防御")&&garden.Contains("解除无敌")&&garden.Contains("250")&&!garden.Contains("125"),
                "园丁洞察穿透不破无敌，满窗损耗 "+garden);
            run.StageId="ro3_b_6_b";
            string sentry=Advice().Detail;
            ok(sentry.Contains("克雷松")&&sentry.Contains("125")&&!sentry.Contains("250")&&sentry.Contains("2.5 秒"),
                "哨兵另算持续损耗 "+sentry);
            run.StageId="";
            ok(!Advice().Detail.Contains("猎人的洞察"),"未知战斗不提前套克雷松");
            var insight=RelicBridge.Here.Single(v=>v.Name=="猎人的洞察");
            ok(FieldLinks.Cresson(new[]{insight with{Text="旧"},insight with{Theme=4}},true)=="","主题或版本不同不作答");
        }else if(Catalog.Sarkaz){
            var h=Coach.ForkInput.From(run);
            string Why(int? load,int? cap,int? ideas){
                h.Load=load;h.Limit=cap;h.Ideas=ideas;
                var v=Coach.Fork(run,h).Lines.Single(l=>l.Key=="first-page");
                return v.Move+v.Why+v.Fallback;
            }
            ok(Why(13,7,3).Contains("临界点至少要到 9")&&Why(23,12,4).Contains("临界点至少要到 16")&&
                Why(19,12,3).Contains("临界点至少要到 13")&&Why(19,13,3).Contains("能走但仍混乱")&&
                !Why(19,13,3).Contains("至少要到"),"减负仍不够，换分担人后刚好通行");
            var atm=new MerchantBudget.Shop(4,6,0,Bank:880,Used:0,Fixed:5,On:true);
            ok(MerchantBudget.Buy(atm,26) is {UsesBank:true,Count:20,Received:20,Debited:119,Balance:761,Final:0}&&
                MerchantBudget.FreeLimit(atm with{Fixed=null})==12&&MerchantBudget.Charge(atm with{Fixed=null},20)==null&&
                MerchantBudget.Charge(atm with{Used=20},1)==null,"固化五级才按每次最多扣七计这笔，未核仍以十二为限");
            var solo=new Run{Difficulty=12,StageId="ro4_b_4",Floor=5,Sarkaz=new()};
            foreach(var id in new[]{"维什戴尔","古米"}){Coach.AddMember(solo,id,2);solo.Team.Add(id);}
            string Solo()=>Coach.PageSeats(solo,solo.Stage!,new SarkazEffects(solo,5));
            ok(Solo().Contains("接替者")&&!Solo().Contains("仅一人"),"两人可用才提示留人");
            solo.Sarkaz.Away.Add("古米");
            solo.Bag.Add(new("“拱门”与“呼救”","收藏品"));
            ok(Solo().Contains("仅一人")&&!Solo().Contains("接替者")&&Solo().Contains("拱门不保"),"队员暂离，单人不建议留替补，首领不借拱门");
            solo.Bag[0]=solo.Bag[0] with{used=true};
            solo.Team.Clear();
            ok(!Solo().Contains("拱门")&&Solo().Contains("先核谁"),"消耗和未录队伍不当有接替者");
            var wishTest=new Run{Floor=5,Difficulty=12,Sarkaz=new()};
            var witness=new Board{template="sarkaz",floor=5,ok=true,MindMap=new(){Meter=new(3,9,16)}};
            wishTest.Log("机会成本",witness);
            ok(Coach.WishTrade(wishTest)=="","未取得美愿不引导全拿");
            wishTest.Bag.Add(new("美愿时代的留恋","收藏品"));
            string Trial()=>RelicBridge.Purchasing(wishTest,RelicBridge.View(wishTest)).Wish;
            var beforeLedger=JsonSerializer.Serialize(wishTest);
            ok(Trial().Contains("单取留 3")&&Trial().Contains("全拿余 0")&&Trial().Contains("全拿会缺 3")&&
                Trial().Contains("免费刷新")&&beforeLedger==JsonSerializer.Serialize(wishTest),"三缕留纵移和一次付费刷新，未扣款 "+Trial());
            wishTest.Sarkaz.Reserve=1;
            ok(Trial().Contains("低于预留"),"全拿先保预留");
            wishTest.Difficulty=16;
            witness.MindMap.Meter=new(8,24,26);
            ok(Trial().Contains("共需 4")&&Trial().Contains("动用 0"),"高难三缕纵移 + 一缕刷新 + 已留一缕");
            witness.MindMap.Meter=new(2,6,16);
            ok(Trial().Contains("还差 1 缕"),"少于三缕不预支");
            witness.MindMap.Meter=new(2,5,16);
            ok(!Trial().Contains("差 1 缕")&&Trial().Contains("先核对"),"构想和负荷错位弃算");
            witness.floor=4;
            witness.MindMap.Meter=new(8,24,26);
            ok(!Trial().Contains("共需"),"旧层不套新层开路预算");
            wishTest.Bag[0]=wishTest.Bag[0] with{used=true};
            ok(Trial()=="","已消耗不建议全拿");
            ok(Why(55,32,4).Contains("至少减 7")&&Why(55,32,4).Contains("共减 23")&&Why(55,32,4).Contains("清晰共需 8 缕"),"解除阻滞和回清晰两价");
            ok(Why(48,32,4).Contains("能走但仍混乱")&&Why(32,32,4).Contains("承受 0"),"临界两端");
            ok(Why(41,22,3).Contains("至少减 8")&&Why(42,28,1).Contains("能走但仍混乱"),"41/22 和恰好 42/28");
            ok(Why(32,21,2).Contains("至少减 1")&&Why(31,21,2).Contains("共减 10"),"奇数临界");
            ok(!Why(null,21,2).Contains("减 1")&&!Why(55,32,20).Contains("合法支付")&&Why(55,32,20).Contains("核对可用构想"),"未读或自相矛盾不算实价");
            for(int f=1;f<=3;f++){
                run.Floor=f;
                Coach.ForkLine? Early(int? load,int? cap){
                    h.Load=load;h.Limit=cap;h.Ideas=1;return Coach.Fork(run,h).Lines.SingleOrDefault(l=>l.Key=="first-load");
                }
                ok(Early(55,37)?.Move.Contains("再增 1 就阻滞")==true&&Early(69,46)?.Move.Contains("再增 1 就阻滞")==true,"混乱临界点不禁止通行 "+f);
                ok(Early(72,46)?.Move.Contains("至少减 3")==true&&Early(38,26)?.Move.Contains("再增 2")==true,"早层加量前查余量 "+f);
                ok(Early(null,46)==null&&Early(46,46)==null&&Early(20,17)?.Fallback.Contains("预览不算")==true,"早层无效或清晰不打扰 "+f);
            }
            run.Floor=5;
            run.Difficulty=18;ok(Why(26,21,1).Contains("−20%"),"崩溃时的进战损失");
            run.Difficulty=4;ok(!Why(26,21,1).Contains("部署费 +"),"低难不借高难惩罚");
            run.Difficulty=13;
            foreach(var suffix in new[]{"","_b","_c","_d"}){
                run.StageId="ro4_b_4"+suffix;
                ok(Advice().Detail.Contains("朝向")&&Advice().Detail.Contains("部署费 +3")&&
                    J().Lines.Any(l=>l.Key=="first-boss"),"四种终战先核读数 "+suffix);
                var scene=run.Stage!;
                run.Sarkaz??=new();var state=run.Sarkaz;
                state.Era="";state.LimitAt="";run.DeploymentLimit=4;
                ok(Advice().Detail.Contains("未下人")&&!Advice().Detail.Contains("约 "),"未确认不报人数 "+suffix);
                state.Era="拥挤年代 · 鼎盛期";
                ok(Advice().Detail.Contains("拥挤年代"),"拥挤年代提醒核位 "+suffix);
                state.LimitAt=LimitStamp(run,scene);
                ok(ActiveLimit(scene)==4&&Advice().Detail.Contains("部署上限 4 人")&&
                   J().Lines.Any(z=>z.Key=="first-boss"&&z.Fallback.Contains("部署上限 4 人")&&z.Fallback.Contains("再部署冷却")),"与本战手填同步 "+suffix);
                run.DeploymentLimit=16;
                ok(!Advice().Detail.Contains("上限 16"),"异常值拒用 "+suffix);
                run.DeploymentLimit=4;state.Era="";
                ok(ActiveLimit(scene)==0&&!Advice().Detail.Contains("上限 4"),"切换年代不复用 "+suffix);
                run.DeploymentLimit=0;state.LimitAt="";
            }
            AsSeen("ro4_b_4",5,"professor");
            run.StageId="";run.Floor=4;run.Difficulty=18;run.CoachTicket="特种";
            var settings=run.Sarkaz??=new();
            Coach.AddMember(run,"锡人",1);settings.Foresight=settings.Desensitized=settings.TinThree=true;
            var road=new Board{template="sarkaz",ok=true,floor=4,MindMap=new(){Meter=new Mind(3,41,32)}};
            run.Log("负荷对照",road);
            void Stamp(){
                var e=new SarkazEffects(run,4);settings.ConfirmedBearers=SarkazBearers.Stamp(e,SarkazBearers.Members(run,e));
            }
            Coach.Quote ReadTin(string input="锡人=2")=>Coach.Compare(run,Coach.Diagnose(run,Coach.Target(run)),input).Options.Single();
            var before=ReadTin();
            ok(before.Eligibility.Contains("未确认分担")&&!before.Eligibility.Contains("41/40"),"未分担不加："+before.Eligibility+before.Result.Status);
            settings.Bearers.Add("锡人");Stamp();
            var prior=JsonSerializer.Serialize(run);
            var tin=ReadTin();
            ok(tin.Eligibility.Contains("41/32 → 41/40")&&tin.Eligibility.Contains("差 1")&&tin.Eligibility.Contains("花 2 希望余 2")&&
                tin.Result.Status==before.Result.Status,"只算增量，离清晰仍差一点 "+tin.Eligibility);
            ok(!ReadTin("锡人=7").Eligibility.Contains("41/40")&&!ReadTin("锡人").Eligibility.Contains("41/40"),"标价不足与估价不算");
            ok(ReadTin("进阶券 锡人").Eligibility.Contains("免希望")&&!ReadTin("+锡人=0").Eligibility.Contains("免希望"),"进阶券免希望，已招与直升互斥");
            ok(JsonSerializer.Serialize(run)==prior,"推演不改当前分担、精英或希望");
            settings.TinThree=false;
            ok(!ReadTin().Eligibility.Contains("41/40"),"过期确认不沿用");
            settings.TinThree=true;
            road.MindMap.Meter=new(4,37,30);
            string Gift(int cost=8){
                var data=RelicBridge.View(run);
                var item=data.Catalog.Single(b=>b.Name=="铭记的贺礼");
                return MarketMargin.Card(data,new TeamRelics.Offer(new Owned(item),cost),RelicBridge.Purchasing(run,data));
            }
            ok(Gift().Contains("37/35")&&Gift().Contains("差 2")&&!Gift(cost:24).Contains("37/35"),"标价与临界点独立 "+Gift());
            ok(ReadTin().Eligibility.Contains("37/38")&&ReadTin().Eligibility.Contains("清晰"),"进阶足够时不额外要求买贺礼");
            road.MindMap.Meter=new(2,56,32);
            ok(Gift().Contains("减至少 1"),"提高后仍阻滞");
            road.MindMap.Meter=new(2,36,32);
            ok(Gift().Contains("36/37")&&Gift().Contains("清晰"),"跨清晰线");
            foreach(var m in new[]{new Mind(2,31,32),new Mind(26,36,32),new Mind(3,null,32)}){
                road.MindMap.Meter=m;ok(Coach.GiftPreview(run)=="","清晰、矛盾或缺项不提示 "+m.Label);
            }
            road.MindMap.Meter=new(1,37,30);
            run.Floor=5;
            ok(Coach.GiftPreview(run)==""&&!ReadTin().Eligibility.Contains("37/38"),"不沿用楼下读数");
            run.CoachTicket="";settings.Bearers.Clear();settings.ConfirmedBearers="";
            run.Roster.Remove("锡人");run.Elite.Remove("锡人");
        }else{
            ok(!J().Lines.Any(l=>l.Key=="first-page"||l.Key=="first-boss"),"其他主题不套萨卡兹读数");
            ok(!Advice().Detail.Contains("囚笼"),"其他主题不套萨米触发");
            OpenEndings(goal);shot("guard",1240,720);return;
        }
        run.StageId="";run.Floor=4;run.Bag.Clear();
        string title=Catalog.Sami?"断杖-和声":"轰鸣之手",who=Catalog.Sami?"史都华德":"林";
        int price=Catalog.Sami?8:16;
        var relic=RelicBridge.Here.Single(b=>b.Name==title);
        RelicLadder.Line Test(int? n){
            var s=RelicBridge.View(run);
            return RelicLadder.Rank(s,new[]{new TeamRelics.Offer(new Owned(relic),n)}).Single();
        }
        ok(Test(price).Reason.Contains("别为单件转队"),"不押未招人选");
        Coach.AddMember(run,who,1);
        ok(Test(price).Reason.Contains("待核上阵"),"替补不算在场");
        run.Team.Add(who);
        var why=Test(price).Reason;
        ok(why.Contains(who)&&why.Contains(Catalog.Sami?"12%":"5秒")&&why.Contains("买后余 "+(23-price)),"实价核对目标与条件 "+why);
        ok(!Test(null).Reason.Contains("买后余")&&Test(24).Grade==RelicLadder.Band.Blocked,"未知价与超款");
        ok(run.Bag.Count==0,"试算没入账");
        run.Bag.Add(new(title,"收藏品"));
        Coach.Quote[] Results()=>Coach.Compare(run,Coach.Diagnose(run,Coach.Target(run)),who+"=2 逻各斯=7").Options;
        var rows=Results();
        ok(rows.Length==2&&rows.Single(q=>q.Name==who).Eligibility.Contains("晋升不新增"),"已有晋升不重复加人");
        var outsider=rows.Single(q=>q.Name=="逻各斯");
        ok(!outsider.Spend&&outsider.Eligibility.Contains(Catalog.Sami?"供层":"不吃加成"),"职业与分支分开，超希望保护");
        run.Bag[0]=run.Bag[0] with{used=true};
        ok(Results().All(q=>!q.Eligibility.Contains(title)),"已消耗不再触发抓位提示");
        if(Catalog.Sarkaz){
            var gift=RelicBridge.Here.Single(b=>b.Name=="奥秘之手");
            foreach(string form in new[]{"阿米娅","近卫阿米娅","医疗阿米娅"}){
                run.Team.Clear();run.Roster.Clear();run.Elite.Clear();run.Bag.Clear();
                Coach.AddMember(run,form,1);run.Team.Add(form);
                var shelf=RelicBridge.View(run);
                var deal=RelicLadder.Rank(shelf,new[]{new TeamRelics.Offer(new Owned(gift),16)}).Single();
                bool caster=form=="阿米娅";
                ok(deal.Reason.Contains("仅术师形态")&&deal.Reason.Contains("编队可用")==caster,
                    "奥秘按本局形态 "+form+" "+deal.Reason);
                run.Bag.Add(new("奥秘之手","收藏品"));run.CoachTicket="近卫";
                var offer=Coach.Compare(run,Coach.Diagnose(run,Coach.Target(run)),form+"=0").Options.Single();
                ok(offer.Own&&offer.Grade==2&&offer.Eligibility.Contains(caster?"仅按术师形态":"当前形态不吃")&&run.Team.Single()==form,
                    "跨券晋升不切换 "+form+" "+offer.Eligibility);
                run.CoachTicket="";
            }
        }
        db.NewRun();ClearHeld();ClearMarket();ResetSami();ResetStory();ResetGarden();undo.Clear();
        run.Bag.Clear();run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Cabinet=null;
        run.Floor=5;run.StageId=run.CoachTicket=run.BossGoal="";run.Difficulty=Catalog.Sami?15:12;
        run.GoldOverride=28;run.HudStats["希望"]="3/20";run.HudStats["目标生命值"]="1/2";
        run.Lunch=null;run.Ending=null;run.Done=false;
        string captain=Catalog.Sarkaz?"维什戴尔":"凯尔希·思衡托";
        Coach.AddMember(run,captain,1);run.Team.Add(captain);
        {
            var card=Catalog.Items.Single(x=>x.type=="收藏品"&&x.name=="游戏室管理员权限卡-γ");
            var sample=new Stall(new[]{new Slot(card,6)},28);
            var snapshot=JsonSerializer.Serialize(run);
            market=new MarketFrame(run,Catalog.Topic,sample,true);
            OpenMarket(false,market);
            shot("admin",1090,638);
            var tip=EvidenceText("商店 · 条件 "+card.id);
            int net=Catalog.Sami?26:25;
            ok(tip.Contains("到账后 "+net+" 锭")&&tip.Contains("希望 3 → 4")==Catalog.Sami,"逐件先实付，后看返还 "+tip);
            tap("商店 · 整店比较");shot("payment",1330,743);
            var after=EvidenceText("整店 · 改选");
            ok(EvidenceText("整店 · 选择").Contains(card.name)&&EvidenceText("整店 · 总价").Contains("余 22")
                &&after.Contains("到账才有 "+net+" 锭")&&after.Contains("希望 3 → 4")==Catalog.Sami,
                "整店实付六锭，按主题看到账 "+after);
            tap("整店 · 返回");
            if(Catalog.Sami){
                market.Estimate=new MerchantBudget.Shop(3,28,0,Echo:1);
                OpenMarket(false,market);
                var echo=EvidenceText("商店 · 条件 "+card.id);
                ok(echo.Contains("倍率")&&!echo.Contains("到账后 26")&&!echo.Contains("希望 3 → 4"),"额外倍率不沿用普通到账 "+echo);
            }
            tap("关闭购物建议");ClearMarket();
            ok(snapshot==JsonSerializer.Serialize(run),"试算后未记收支或晋升");
        }
        if(Catalog.Sarkaz){
            run.Sarkaz=new();
            run.Bag.Add(new("美愿时代的留恋","收藏品"));
            run.Log("本层读数",new Board{template="sarkaz",floor=5,ok=true,MindMap=new(){Meter=new(3,9,16)}});
            reading=null;
            var free=new[]{"裂岩之手","坎诺特印记","轰鸣之手"}.Select(k=>
                new TeamRelics.Offer(new Owned(RelicBridge.Here.Single(x=>x.Name==k)),0)).ToArray();
            var linked=free.Last().Candidate.Item;
            var snapshot=JsonSerializer.Serialize(run);
            void Browse(TeamRelics.Offer[] offers){
                OpenRelic(false,linked);tap("藏品 · 掉落与商店");
                foreach(var testOffer in offers){
                    var selected=testOffer.Candidate.Item;
                    fieldBox("藏品 · 按名称、职业或效果查找").Text=selected.Name;
                    tap("藏品 · 条目 "+selected.Id);
                    if(testOffer.Price==0)tap("藏品 · 免费掉落");
                    else{
                        fieldBox("藏品 · 商店价格").Text=testOffer.Price.ToString()!;
                        tap("藏品 · 标价比较");
                    }
                }
                fieldBox("藏品 · 按名称、职业或效果查找").Text="";
            }
            Browse(free);shot("wish",1130,700);shot("wish-compact",958,580);
            var plan=EvidenceText("美愿 · 全拿与留路");
            ok(plan.Contains("单取留 3")&&plan.Contains("全拿余 0")&&
               EvidenceText("藏品 · 本组梯度 "+linked.Id).StartsWith("待核"),"三件免费给全拿代价，待核首击 "+plan);
            tap("藏品 · 清空本组候选");
            Browse(new[]{free[0] with{Price=1},free[1],free[2]});
            ok(EvidenceText("美愿 · 全拿与留路")==""&&pantryLog.Selection.Count==3,"混入行商价格不再显示全拿");
            tap("藏品 · 清空本组候选");
            ok(pantryLog.Selection.Count==0&&snapshot==JsonSerializer.Serialize(run),"离店清空，不扣构想不领藏品");
        }
    }
}
