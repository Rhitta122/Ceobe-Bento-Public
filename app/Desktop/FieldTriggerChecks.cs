using Bento.Strategy;
using static Bento.Strategy.TeamRelics;
using static Bento.Strategy.RelicLadder;
using Gate=Bento.Strategy.FieldTriggers.Gate;

namespace Tide;

internal static class FieldTriggerChecks
{
    internal static void Run(Action<bool,string> check)
    {
        void Ok(bool value,string title)=>check(value,"技能条件 · "+title);
        var theme=LunchCoach.Theme;
        var catalog=RelicBridge.Here;
        if(theme!=6){
            Ok(catalog.Length>200&&catalog.All(x=>FieldTriggers.Read(x)==Gate.None),"其他主题不复用黑流 ID");
            return;
        }
        var people=RelicBridge.People.Select(RelicBridge.WithMoves).ToArray();
        var names=people.ToDictionary(a=>a.Name);
        Benefit B(string title)=>catalog.Single(x=>x.Name==title);
        var triggers=catalog.Where(x=>FieldTriggers.Read(x)!=Gate.None).ToArray();
        Ok(triggers.Length==11&&triggers.Select(FieldTriggers.Read).Distinct().Count()==11,"十一件按主题、名称、效果与数值对齐");
        foreach(var b in triggers){
            Ok(FieldTriggers.Read(b with{Theme=4})==Gate.None&&FieldTriggers.Read(b with{Name=b.Name+"?"})==Gate.None&&
                FieldTriggers.Read(b with{Id=b.Id+"0"})==Gate.None&&FieldTriggers.Read(b with{Parts=Array.Empty<BuffPart>()})==Gate.None,b.Name+" 拒绝错版");
        }
        var arms=("晓歌2 凯尔希·思衡托2 流明3 烛煌3 维伊3 谬因3 予愿安洁莉娜3 新约能天使1 新约能天使2 新约能天使3 望3 艾拉3 "+
            "假日威龙陈1 假日威龙陈2 假日威龙陈3 提丰3 灰烬2 维什戴尔3 蕾缪安1 蕾缪安2 蕾缪安3 天空盒2 熔泉2 隐现1 隐现2 克莱门莎3 "+
            "圣约送葬人1 圣约送葬人2 圣约送葬人3 医生1 导火索1 信仰搅拌机2 信仰搅拌机3 号角2 机械师1 机械师2 涤火杰西卡3 极光2").Split(' ').ToHashSet();
        const string book="《炎国字汇》",poems="《雅集》",print="传芳雕版",haste="三尺万象",sky="天穹尘埃",
            wall="古老壁画",star="万星园之辉",cold="冰中火",pet="“阿猛”",valley="河谷祭祈",cycle="第一法则";
        int skills=0,hands=0,ammo=0;var actual=new HashSet<string>();
        Ok(people.Length==453&&names.Count==453,"四百五十三人同一份名册");
        var shots=new[]{B(book),B(poems),B(haste),B(print)};
        foreach(var who in people){
            var actor=IceReach.Info!.actors[who.Name];bool pass=who.Uses?.Moves.Length==actor.skills.Length;
            foreach(var move in actor.skills){
                skills++;
                var context=new Situation(6){Skill=move.slot,KnownRank=2};
                string id=who.Name+move.slot;
                bool known=arms.Contains(id);
                if(known)ammo++;
                foreach(var b in shots){
                    var e=RelicEffect.Resolve(new(b),who,context);
                    pass&=known==(e.Mode==Channel.Trigger)&&e.Terms.Length==0&&
                        (known?e.Action.Contains(move.name):!e.Relevant);
                    if(e.Relevant)actual.Add(id);
                }
                var skyRule=RelicEffect.Resolve(new(B(sky)),who,context);
                bool manual=actor.tile=="RANGED"&&move.type=="MANUAL";
                if(skyRule.Relevant)hands++;
                pass&=manual==skyRule.Relevant&&skyRule.Terms.Length==0;
            }
            if(!pass)throw new InvalidOperationException("技能条件未对齐 "+who.Name);
        }
        Ok(skills==983&&arms.SetEquals(actual)&&ammo==38&&hands==375,"983 技能各核四件弹药与一件手动浮空，38 个弹药技，375 个远程手动技");
        Influence Hit(string relic,string name,int? use,int rank=2,params Owned[] bag)
            =>RelicEffect.Resolve(new(B(relic)),names[name],new Situation(6){Skill=use,KnownRank=rank}.With(bag));
        Ok(people.Count(x=>x.Uses?.Moves.Length==0)==22&&people.Where(x=>x.Uses?.Moves.Length==0).All(x=>triggers.All(b=>!Hit(b.Name,x.Name,null).Relevant)),"22 名确无技能者与缺资料分开");
        Ok(Hit(book,"凯尔希·思衡托",2).Action.Contains("余 3 补 3")&&
            Hit(poems,"凯尔希·思衡托",2).Action.Contains("余 3 补 5"),"十发弹匣触发线与两种补量");
        Ok(Hit(haste,"机械师",2).Action.Contains("破盾")&&!Hit(haste,"机械师",3).Relevant,"机械师按破盾消耗，换三技能不套用");
        Ok(Hit(print,"望",3).Action.Contains("棋子")&&!Hit(book,"望",2).Relevant,"棋子和弹药分列");
        Ok(Hit(book,"新约能天使",2).Action.Contains("成功偷取")&&Hit(book,"新约能天使",3).Action.Contains("消耗 5"),"换技能更新额外弹药与单次耗弹");
        Ok(!Hit(print,"信仰搅拌机",1).Relevant&&!Hit(book,"莱伊",2).Relevant&&!Hit(poems,"逻各斯",3).Relevant,"补弹、猎手自身装填和清除子弹不作自身弹药技");
        Ok(Hit(book,"流明",3).Action.Contains("异常目标")&&Hit(book,"医生",1).Relevant&&!Hit(book,"医生",2).Relevant,"装有子弹的技能与激素子弹分开");
        Ok(Hit(haste,"新约能天使",null).Action.Contains("待确认")&&Hit(haste,"新约能天使",4).Mode==Channel.Check,"槽位漏读或越界不替选");
        Ok(Hit(haste,"维什戴尔",3,1).Mode==Channel.Check,"精一不预支三技能");
        Ok(!Hit(sky,"酒神",2).Relevant&&Hit(sky,"酒神",3).Relevant&&!Hit(sky,"机械师",2).Relevant,"看远程和手动，自动回复不代表手动开启");
        Ok(!Hit(star,"酒神",3).Relevant&&Hit(star,"酒神",3,2,new Owned(B(sky))).Action.Contains(sky)&&
            !Hit(star,"酒神",2,2,new Owned(B(sky))).Relevant,"有天穹尘埃才追加可执行的远程手动来源");
        Ok(!Hit(wall,"凯尔希·思衡托",2).Relevant&&Hit(wall,"安洁莉娜",3).Action.Contains("失重"),"停顿不当失重");
        Ok(Hit(star,"重岳",2).Action.Contains("第一天赋")&&Hit(wall,"艾丽妮",2).Action.Contains("重量")&&
            Hit(star,"遥",3).Action.Contains("浮泡"),"浮空的前置条件不省略");
        Ok(Hit(cold,"酒神",2).Action.Contains("神经")&&Hit(valley,"酒神",2).Action.Contains("实际进入")&&
            !Hit(pet,"酒神",2).Relevant,"神经积条与爆发、元素伤害分开");
        Ok(Hit(cold,"真言",2).Action.Contains("神经")&&Hit(pet,"真言",3).Action.Contains("麻痹")&&
            !Hit(valley,"真言",3).Relevant,"麻痹跳跃不是直接积条");
        Ok(Hit(valley,"烛煌",2).Action.Contains("灼燃")&&Hit(valley,"克莱门莎",1).Action.Contains("侵蚀")&&
            Hit(valley,"菲莱",2).Action.Contains("凋亡")&&!Hit(valley,"菲莱",1).Relevant,"自身消除损伤不算敌方积条");
        Ok(!Hit(valley,"妮芙",3).Relevant&&Hit(pet,"妮芙",3).Action.Contains("凋亡爆发"),"仅吃爆发时不冒充供条");
        Ok(Hit(cycle,"望",3).Action.Contains("首开不提前")&&Hit(cycle,"望",3).Terms.Length==0,"技能结束返技力不改首动");
        Ok(Hit(book,"望",3,2,new Owned(B(poems))).Action.Contains("顺序待核")&&
            Hit(cold,"克莱门莎",3,2,new Owned(B(pet))).Action.Contains("叠加待核"),"同类联动不报相加或相乘");
        var stop=new Owned(B("指中狼")){Owners=new[]{"青枳"}};
        Ok(Hit(book,"望",3,2,stop).Mode==Channel.Trigger&&Hit(book,"望",3,2,stop with{Owners=new[]{"望"}}).Mode==Channel.Check&&
            Hit(book,"望",3,2,new Owned(stop.Item)).Mode==Channel.Check,"禁技只阻断实际领取人，归属未知先核实");
        var auto=new Owned(B("零食盒")){Owners=new[]{"酒神"}};
        Ok(Hit(sky,"酒神",3,2,auto).Mode==Channel.Check&&!Hit(star,"酒神",3,2,auto,new Owned(B(sky))).Relevant&&
            Hit(sky,"清流",2,1,auto).Relevant,"自动开技者不能借天穹尘埃给队友提供浮空");

        NameTag Tag(string name,int? slot,int tier=2)=>new(name,true,false,slot){UpgradeRank=tier};
        var carrier=Tag("凯尔希·思衡托",2);
        var crew=new[]{carrier,Tag("望",3),Tag("机械师",2),Tag("新约能天使",2),
            Tag("酒神",2),Tag("青枳",2),Tag("讯使",2),Tag("清流",2),Tag("可露希尔",2)};
        StoredItem Stock(string n)=>new(){Id=B(n).Id};
        RelicShelf Pack(NameTag[] roster,params StoredItem[] stock)=>new(catalog,people,null,roster,
            new Situation(theme,14),4,stock:stock);
        Offer OfferOf(string n,int? price=0)=>new(new Owned(B(n)),price);
        Line Picked(RelicShelf s,Offer o,RelicOutlook? goal=null)=>Rank(s,new[]{o},plan:goal).Single();
        var team=Pack(crew);
        foreach(var who in new[]{"望","流明","蕾缪安"}){
            var specialist=Pack(new[]{Tag(who,3)},Stock(print));
            Ok(!Picked(Pack(new[]{Tag(who,3)}),OfferOf(print)).Inspect&&
                FieldTriggers.ForBid(specialist,who,3,2,false)=="",who+" S3 不凭弹药标签预支雕版收益");
            Ok(Picked(Pack(new[]{Tag(who,3)}),OfferOf(haste)).Inspect==(who=="流明"),who+" S3 攻速要核行动方式");
        }
        Ok(Hit(print,"流明",3).Action.Contains("治疗不是伤害")&&Hit(haste,"望",3).Action.Contains("部署频率")&&
            Hit(haste,"蕾缪安",3).Action.Contains("加快锁定")&&Hit(haste,"机械师",2).Action.Contains("不加快补盾"),
            "治疗、棋子、锁定、破盾不折算成连续攻击");
        var candidates=Rank(team,new[]{OfferOf(star),OfferOf(book)});
        Ok(candidates[0].Pick.Entry.Candidate.Item.Name==book&&candidates[0].Inspect&&
            candidates[0].Grade==Band.Check&&!candidates[0].Pick.Immediate&&
            candidates[0].Pick.People.Length==4&&candidates[0].Reason.Contains("4 人"),"同券面四位弹药技先核，未硬算 T1");
        Ok(candidates[1].Pick.People.Length==0&&!candidates[1].Inspect,"未装备的天穹尘埃不提供浮空");
        var withSky=Pack(crew,Stock(sky));
        var wind=Picked(withSky,OfferOf(star));
        Ok(wind.Inspect&&wind.Pick.People.Any(u=>u.Name==carrier.Name)&&!wind.Pick.People.Any(u=>u.Name=="酒神"),"只加一个已持有来源，浮空联动改变");
        var only=Pack(new[]{Tag("酒神",2,1)},Stock(cold),Stock(pet));
        var pair=Rank(only,new[]{OfferOf(cycle),OfferOf(valley)});
        Ok(pair[0].Inspect&&pair[0].Pick.Entry.Candidate.Item.Name==valley&&pair[0].Reason.Contains("神经")&&
            pair[1].Reason.Contains("第二轮"),"神经损伤与技能周转分列，先核实爆发");
        Ok(only.Held.Length==2&&only.Held.All(z=>z.Item.Name!=valley),"推荐不写持有");
        var stored=Pack(new[]{carrier},Stock(book));
        var disabled=Pack(new[]{carrier},new StoredItem{Id=B("指中狼").Id,Owners=new[]{carrier.Name}});
        Ok(!Picked(disabled,OfferOf(print)).Inspect&&
            !Picked(Pack(new[]{carrier},Stock("指中狼")),OfferOf(book)).Inspect,"禁技与待分配不挤前");
        foreach(var altered in new[]{carrier with{Skill=1},carrier with{Skill=null},carrier with{Lineup=false},
            carrier with{Away=true},carrier with{UpgradeRank=-1},carrier with{UpgradeRank=0}})
            Ok(!Picked(Pack(new[]{altered}),OfferOf(book)).Inspect,
                $"变更槽位 {altered.Skill}、出战 {altered.Lineup}、离队 {altered.Away}、精英 {altered.UpgradeRank} 后拦截");
        Ok(!Picked(stored,OfferOf(book)).Inspect&&!Picked(stored,OfferOf(poems)).Inspect,"相同与叠加未定不置前");
        Ok(Picked(Pack(new[]{carrier},new StoredItem{Id=B(book).Id,Used=true}),OfferOf(poems)).Inspect,"已消耗不会制造假冲突");
        var ticket=stored.Evaluate(carrier.Name,2,1);
        Ok(ticket is {Items.Length:1}&&ticket.Items[0].AttackPct==0&&ticket.Items[0].SpeedPoints==0&&
            FieldTriggers.ForBid(stored,carrier.Name,2,1,false).Contains(book),"反查券面提到适用条件，变化量不凭空加攻");
        Ok(FieldTriggers.ForBid(stored,carrier.Name,2,1,true).Contains("不重复")&&
            FieldTriggers.ForBid(stored,carrier.Name,2,0,false)==""&&FieldTriggers.ForBid(stored,carrier.Name,1,2,false)=="","进阶、未解锁和非弹药技能");
        Ok(Picked(team,OfferOf(book,11)).Grade==Band.Blocked&&Picked(team,OfferOf(book,null)).Grade==Band.Blocked&&
            Picked(team,OfferOf(book) with{Confirmed=false}).Grade==Band.Blocked,"不越过标价、预留或确认");
        var shop=Picked(team,OfferOf(book,10));
        Ok(shop.Pick.Remaining==4&&shop.Grade==Band.Check&&!MarketMargin.Priority(shop),"正好留足预留仍不凭弹药技自动花锭");
        var goal=Picked(team,OfferOf(book,10),RelicOutlook.Empty(6) with{Keep=8});
        Ok(!goal.Inspect&&goal.Reason.Contains("购后不足"),"结局预留提示不可挤掉");
        var dup=Rank(team,new[]{OfferOf(print,8),OfferOf(print,8)});
        Ok(dup.All(z=>z.Grade==Band.Blocked&&!z.Inspect),"重复报价待核");
        var incomplete=Pack(crew,new StoredItem{Id="unmatched"});
        Ok(!Picked(incomplete,OfferOf(book)).Inspect&&FieldTriggers.ForBid(incomplete,carrier.Name,2,2,false)=="","持有缺项保持待核");
        var body=new TestBody{Hp=1600,Atk=700,Hit=Element.Arts,EnemyRes=25,Speed=100};
        var before=team.Compare(carrier.Name,body,B(print));
        Ok(before.Before==before.After&&before.Changes.Length==0,"叠层条件不平铺到面板");
        var profile=new ActorSpec(carrier.Name,"medic");
        Ok(triggers.All(item=>FieldTriggers.Resolve(new(item),profile,new Situation(6))==null)&&
            RelicEffect.Resolve(new(B(valley)),profile,new Situation(6)).Mode==Channel.Trigger,
            "只查图鉴无技能明细时保留原有对象和条件");
        Ok(Hit(book,carrier.Name,2).Partial&&Hit(cold,"酒神",2).Partial&&
            !Hit(cold,"讯使",2).Partial,"已核触发来源也不当作已触发的面板增益");
        Ok(RelicEffect.Resolve(new(B(book)),profile,new Situation(6){Skill=2}).Mode==Channel.Check,"技能资料缺失要提示");
        Ok(RelicEffect.Resolve(new(B(book)),names[carrier.Name] with{Job="sniper"},new Situation(6){Skill=2}).Mode==Channel.Check,"手动职业不一致停止推断");
        const string mech="机械师";
        var run=new Run{Floor=4,Difficulty=16,GoldOverride=19,CoachTicket="重装",
            HudStats=new(){{"希望","7/12"},{"目标生命值","1/7"},{"行动力","0"}}};
        LunchCoach.Quote Read(string price,LunchCoach.Voucher v=LunchCoach.Voucher.Normal)=>
            LunchCoach.Compare(run,LunchCoach.Diagnose(run,null),price,v).Options.Single();
        bool Engine(LunchCoach.Quote q)=>q.Eligibility.Contains("结构性原理")&&q.Eligibility.Contains("标准引擎");
        var free=Read("*机械师");
        Ok(Read(mech) is {Price:null,Quoted:false,Spend:false} missing&&missing.Eligibility.Contains("首招实价")&&
            missing.Result.Status==Actionability.Verify,"精通未知不按常规六星猜首招");
        Ok(Read("机械师=3") is {Price:3,Quoted:true} three&&three.Result.Left==4&&
            three.Eligibility.Contains("扩箱")&&!Engine(three),"券面给三只扣三，不先领进阶零件");
        Ok(Read("+机械师=3") is {Price:3,Grade:2} direct&&Engine(direct)&&direct.Eligibility.Contains("只核一次"),
            "直升确认后才看对应零件");
        Ok(free.Price==0&&!Engine(free)&&!free.Eligibility.Contains("扩箱"),"临招不假定扩箱");
        var hire=Read("机械师=4",LunchCoach.Voucher.Emergency);
        Ok(hire.Verb=="应急"&&hire.Price==4&&!Engine(hire),"应急走实价锭数");
        run.CoachTicket="医疗";
        Ok(Read(mech) is {Spend:false,Eligibility:""},"异券不借精通推介");
        run.CoachTicket="重装";run.Roster.Add(mech);BossGuide.SetRank(run,mech,1);
        Ok(Read(mech) is {Spend:false,Price:null} pending&&pending.Eligibility.Contains("进阶实价"),
            "精通未知不拿三希望套进阶");
        var plus=Read("进阶券 机械师");
        Ok(Engine(plus)&&plus is {Own:true,Price:0}&&plus.Eligibility.Contains("不再扩箱"),"实用进阶券，不重复首招容量");
        LunchCoach.Edit(run).ReserveHope=6;
        Ok(!Engine(Read("机械师=3"))&&Engine(Read("机械师=1")),"正好保留六希望才看后手");
        BossGuide.SetRank(run,mech,2);
        Ok(!Engine(Read("进阶券 机械师"))&&run.Bag.Count==0&&run.Roster.Count==1,"满阶不再提示，试算不入账");
        var first=Tag(mech,2,1) with{UpgradeJob=names[mech].Job};
        Line Manual(NameTag op,int? price=4)=>Picked(Pack(new[]{op}),OfferOf("铁卫-新典训",price));
        Ok(Manual(first).Grade==Band.T2&&Manual(first).Reason.Contains("结构性原理")&&
            Manual(first).Pick.Remaining==10,"典训只提醒已出战精一机械师的可选后手，不加评分");
        Ok(!Manual(first with{UpgradeRank=2}).Reason.Contains("结构性原理")&&
            !Manual(first with{Lineup=false}).Reason.Contains("结构性原理")&&
            !Manual(first,null).Reason.Contains("结构性原理")&&!Manual(first,11).Reason.Contains("结构性原理"),
            "未编队、已精二、缺价和突破预留均不推介");
        // 起飞是第一天赋的条件，精零的一技能本身不提供失重。
        const string flyer="予愿安洁莉娜";
        foreach(string lift in new[]{star,wall}){
            var talent=Hit(lift,flyer,1,1);
            Ok(!Hit(lift,flyer,1,0).Relevant&&!Hit(lift,"安洁莉娜",1).Relevant&&
                Hit(lift,flyer,1,2).Mode==Channel.Trigger&&talent.Mode==Channel.Trigger&&
                talent.Action.Contains("起飞")&&talent.Action.Contains("失重")&&talent.Terms.Length==0,
                lift+" 精一解锁起飞天赋，原版与精零不借用");
            var glide=Hit(lift,flyer,2,1);
            Ok(glide.Action.Contains("浮空")&&glide.Action.Contains("失重")&&glide.Terms.Length==0&&
                Hit(lift,flyer,3,1).Mode==Channel.Check&&Hit(lift,flyer,3).Action.Contains("失重"),
                lift+" 掠过地面与范围失重分开核，不预叠加");
            var pendingSkill=Hit(lift,flyer,null,1);
            Ok(pendingSkill.Action.Contains("S1/S2")&&!pendingSkill.Action.Contains("S3")&&
                Hit(lift,flyer,null,2).Action.Contains("S1/S2/S3")&&Hit(lift,flyer,1,-1).Mode==Channel.Check&&
                Hit(lift,flyer,1,3).Mode==Channel.Check&&Hit(lift,flyer,4).Mode==Channel.Check&&
                !Hit(lift,flyer,null,0).Relevant,lift+" 先核技能与精英阶段，不选未解锁技能");
            var assigned=stop with{Owners=new[]{flyer}};
            Ok(Hit(lift,flyer,1,2,assigned).Mode==Channel.Check&&Hit(lift,flyer,1,1,stop).Mode==Channel.Trigger,
                lift+" 禁用按人，不借他人的指中狼");
            var flight=Tag(flyer,1,1);
            var take=Picked(Pack(new[]{flight}),OfferOf(lift));
            Ok(take.Inspect&&take.Grade==Band.Check&&!take.Pick.Immediate&&take.Reason.Contains(flyer+" S1")&&
                take.Reason.Contains("失重"),lift+" 出战一技能可先核，没有保底即伤或保底击杀");
            Ok(new[]{flight with{Lineup=false},flight with{Away=true},flight with{UpgradeRank=0},flight with{UpgradeRank=-1},Tag(flyer,null)}
               .All(a=>!Picked(Pack(new[]{a}),OfferOf(lift)).Inspect)&&
               !Picked(Pack(new[]{flight},new StoredItem{Id=stop.Item.Id,Owners=new[]{flyer}}),OfferOf(lift)).Inspect,
               lift+" 未上场、暂离、无天赋与禁技不置前");
            var heldFlight=Pack(new[]{flight},Stock(lift));
            Ok(FieldTriggers.ForBid(heldFlight,flyer,1,1,false).Contains(lift)&&FieldTriggers.ForBid(heldFlight,flyer,1,2,true).Contains("不重复")&&
               FieldTriggers.ForBid(heldFlight,flyer,1,0,false)==""&&FieldTriggers.ForBid(heldFlight,flyer,null,2,false)=="",
               lift+" 反查招募按待上场技能，不重复计旧增益");
            var canPay=Pack(new[]{flight});
            Ok(Picked(canPay,OfferOf(lift,10)).Inspect&&Picked(canPay,OfferOf(lift,11)).Grade==Band.Blocked&&
               Picked(canPay,OfferOf(lift,null)).Grade==Band.Blocked&&!Picked(canPay,OfferOf(lift) with{Confirmed=false}).Inspect,
               lift+" 不越过实价、确认与预留");
        }
        const string vest="战术背心",bless="赐福新生",fert="液体化肥";
        var jacket=B(vest);
        Ok(FieldTriggers.Vest(jacket)&&!FieldTriggers.Vest(jacket with{Id="rogue_6_relic_fight_10"})&&
           !FieldTriggers.Vest(jacket with{Theme=4})&&!FieldTriggers.Vest(jacket with{Parts=B(bless).Parts})&&
           !FieldTriggers.Vest(jacket with{Name="护盾"}),"战术背心核对主题、原条目、作用对象与倍率");
        var operator2=Tag("机械师",2,1);
        var vestOffer=OfferOf(vest,10);
        Line InspectVest(params NameTag[] fields)=>Picked(Pack(fields),vestOffer);
        var jacketPick=InspectVest(operator2,carrier);
        Ok(jacketPick.Inspect&&jacketPick.Grade==Band.Check&&!jacketPick.Pick.Immediate&&jacketPick.Reason.Contains("机械师 S2")&&
           jacketPick.Reason.Contains("弹药")&&jacketPick.Reason.Contains("140%")&&!jacketPick.Reason.Contains(carrier.Name),
           "战术背心核对机械师破盾与弹药消耗，思衡托的护盾无效");
        Ok(InspectVest(Tag("机械师",1,2)).Inspect&&!InspectVest(Tag("机械师",1,1)).Inspect&&
           InspectVest(Tag("斥罪",3)).Inspect&&InspectVest(Tag("新约能天使",2)).Inspect,
           "精二部署天赋和主动屏障分开，斥罪与新约能天使按技能");
        Ok(new[]{operator2 with{Lineup=false},operator2 with{Away=true},operator2 with{UpgradeRank=0},
            operator2 with{UpgradeRank=-1},Tag("机械师",null),Tag("机械师",4),Tag("凯尔希·思衡托",2),
            Tag("可露希尔",1),Tag("纯烬艾雅法拉",2),Tag("菲莱",1),Tag("烛煌",3)}
            .All(x=>!InspectVest(x).Inspect),"离队、缺技能、倒地、护盾与损伤屏障不置前");
        var linked=Pack(new[]{operator2},Stock(vest));
        Ok(FieldTriggers.ForBid(linked,"机械师",2,1,false,true).Contains("弹药")&&
           FieldTriggers.ForBid(linked,"机械师",1,2,true,true).Contains("不重复")&&
           FieldTriggers.ForBid(linked,"机械师",1,1,false,true)==""&&FieldTriggers.ForBid(linked,carrier.Name,2,2,false,true)=="",
           "按已有背心反查技能与精英阶段，护盾不冒领");
        Ok(FieldTriggers.ForBid(linked,"机械师",2,1,false)=="","背心不把估算的免费首招当作券面实价");
        var ally=InspectVest(Tag("凛御银灰",1),Tag("娜斯提",2));
        Ok(!ally.Inspect&&ally.Reason.Contains("风雪之眼")&&ally.Reason.Contains("前方")&&
           !InspectVest(Tag("凛御银灰",2)).Reason.Contains("风雪之眼"),
           "银灰一技能与装置给实际目标屏障，不按施放者常驻");
        var bothBarriers=Picked(Pack(new[]{operator2},Stock(bless),Stock(fert)),vestOffer);
        var danger=Picked(linked,OfferOf(fert));
        Ok(bothBarriers.Reason.Contains("其他人")&&bothBarriers.Reason.Contains("50 生命")&&
           danger.Grade==Band.Risk&&!danger.Inspect&&danger.Reason.Contains("先保生存")&&
           Picked(linked,OfferOf(bless)).Reason.Contains("首位"),
           "化肥换屏障保留失血风险，赐福首位与其他来源分开");
        var noMove=Pack(new[]{operator2},new StoredItem{Id=stop.Item.Id,Owners=new[]{operator2.Name}});
        var noDebt=Pack(new[]{operator2});
        Ok(!Picked(noMove,vestOffer).Inspect&&!Picked(linked,vestOffer).Inspect&&
           Picked(noDebt,OfferOf(vest,11)).Grade==Band.Blocked&&Picked(noDebt,OfferOf(vest,null)).Grade==Band.Blocked&&
           !Picked(noDebt,vestOffer with{Confirmed=false}).Inspect,
           "背心候选服从禁用、持有、报价、确认及预留");
        Influence Jacket(string target,bool active)=>RelicEffect.Resolve(new(jacket),names[operator2.Name],
            new Situation(6){Skill=2,KnownRank=2,At=new StageFacts{Who=target,Shielded=active}});
        Ok(Jacket("机械师",false).Action.Contains("暂不计")&&Jacket("机械师",true).Action.Contains("140%")&&
           Jacket(carrier.Name,false).Action.Contains("弹药")&&Jacket("机械师",true).Terms.Length==0,
           "屏障消失停算，不借用旁人状态，不换算常驻面板");
        var key=OfferOf("失落之钥",6);
        var testRun=new Run{Floor=6};
        var unknown=Picked(team,key,RouteRead.For(testRun,6));
        testRun.HudStats["指挥等级"]="9";
        var below=Picked(team,key,RouteRead.For(testRun,6));
        testRun.HudStats["指挥等级"]="10";
        var last=RouteRead.For(testRun,6);
        var capped=Picked(team,key,last);
        Ok(unknown.Reason.Contains("先核指挥等级")&&below.Reason.Contains("经验 +30%")&&
            !below.Reason.Contains("才有")&&capped.Reason.Contains("补发")&&!capped.Reason.Contains("经验 +"),
            "失落之钥分开未核等级、升级前和满级后取得");
        Ok(capped.Reason.Contains("先付 6 锭，余 8")&&capped.Reason.Contains("才有 58")&&
            capped.Pick.Remaining==8&&capped.Grade==Band.Check&&capped.Order==unknown.Order&&team.Scene.Coins==14,
            "补发只作第二种试算，原余额和排序不变");
        Ok(Picked(team,key with{Price=11},last).Grade==Band.Blocked&&
            Picked(team,key with{Price=15},last).Grade==Band.Blocked&&
            !Picked(team,key with{Price=null},last).Reason.Contains("补发")&&
            !Picked(team,key with{Confirmed=false},last).Reason.Contains("补发"),
            "不能用预期补发凑本金、抵预留或绕过报价");
        var freeKey=Picked(team,key with{Price=0},last);
        Ok(freeKey.Pick.Remaining==14&&freeKey.Reason.Contains("未到账")&&!freeKey.Reason.Contains("先付")&&
            !Picked(Pack(crew,Stock("失落之钥")),key,last).Reason.Contains("补发"),
            "免费与已持有的失落之钥均不预支");
        Ok(Picked(team,OfferOf("Blaze的电锯"),last).Reason.Contains("距离")&&
            Picked(team,OfferOf("几丁质刺刃"),last).Reason.Contains("随机一名"),
            "距离增伤和随机单人增益不能当作常驻全队属性");
        var flask=OfferOf("热水壶",4);var kiss=OfferOf("女妖之吻-γ",8);
        Line[] Need(int? gap,params Offer[] opts)=>Rank(team,opts,gap);
        var firstPot=Need(1,kiss,flask);
        Ok(firstPot[0].Pick.Entry==flask&&firstPot[0].Reason.Contains("少花 4 锭")&&
            firstPot[0].Reason.Contains("多给 10 希望")&&firstPot[0].Pick.Remaining==10&&
            firstPot[1].Pick.Remaining==6&&Need(2,flask,kiss)[0].Pick.Entry==flask,"按本张券希望缺口比较两件已核实价");
        Ok(Need(3,flask,kiss)[0].Pick.Entry==kiss&&Need(null,flask,kiss)[0].Pick.Entry==kiss&&
            Need(1,flask with{Price=8},kiss)[0].Pick.Entry==kiss,"希望未填、缺三与同价不按少花反转");
        Ok(new[]{flask with{Price=null},flask with{Price=0},flask with{Confirmed=false},
            flask with{Price=11},flask with{RequiredForGoal=true},OfferOf("红色蝴蝶结",4)}
            .All(o=>Need(1,o,kiss).All(v=>!v.Reason.Contains("只补本券"))),"免费、歧义、缺钱、结局与额外部署位另算");
        Ok(!Need(1,kiss,flask,flask).Any(v=>v.Reason.Contains("只补本券"))&&
            !Rank(Pack(crew,Stock("热水壶")),new[]{flask,kiss},1).Any(v=>v.Reason.Contains("只补本券"))&&
            team.Scene.Coins==14&&team.Reserve==4,"重复货架和已持有不补价，试算不改锭和预留");
        var sheet=OfferOf("古旧乐谱残章",6);
        var zeroBasket=Need(2,kiss,sheet,flask with{Price=0});
        var seat=Need(2,sheet,OfferOf("蓝色丝巾",3),kiss,flask);
        Ok(zeroBasket[0].Pick.Entry==kiss&&zeroBasket[0].Reason.StartsWith("希望 +12")&&zeroBasket[0].Reason.Contains("热水壶确为 0 锭")&&
            zeroBasket.All(x=>!x.Reason.Contains("只补本券")),"混合比较先提示零锭已够，不拿两件付费品互比");
        Ok(seat[0].Pick.Entry==kiss&&seat[0].Reason.Contains("蓝色丝巾花 3 锭")&&
            seat.All(x=>!x.Reason.Contains("只补本券")),"有席位收益的候选也能补齐，保留复合比较");
        Ok(Need(2,kiss,sheet,flask)[0].Pick.Entry==flask&&
            Need(2,kiss,sheet,flask with{Confirmed=false})[0].Pick.Entry==kiss,
            "三个价格均核清再建议更省的选择，未知留待核");
    }
}
