using Bento.Strategy;
using BG=Tide.BossGuide;
using static Tide.LunchCoach;
namespace Tide;

internal static partial class LunchChecks
{
    static Run Start()=>new(){
        Floor=2,Difficulty=15,GoldOverride=13,HudStats=new(){{"希望","7/12"},{"目标生命值","7/8"},{"行动力","2"}},
        Sarkaz=Catalog.Sarkaz?new():null,Garden=Catalog.Sui?new():null
    };
    static Board Map()=>new(){
        ok=true,floor=2,source="测试",template="test-local",
        nodes=new(){
            new(){type="空节点",row=0,col=0,x=.1,y=.2,current=true},
            new(){type="不期而遇",row=0,col=1,x=.4,y=.2},
            new(){type="险路尽头",row=0,col=2,x=.7,y=.2},
            new(){type="险路小径",row=1,col=0,x=.1,y=.6}
        },
        edges=new(){new[]{0,1},new[]{1,2},new[]{0,3}}
    };
    static void CheckPartStock(Action<bool,string> check)
    {
        var b=Map();var r=Start();r.Log("测试",b);
        Goods Engine(int price)=>new("标准引擎","零件",price);
        r.Bag.AddRange(new[]{new Goods("报废轮子","零件",1),Engine(6),Engine(7)});
        bool Match(params int[] counts)=>Parts(r,b).Select(p=>p.Remaining).SequenceEqual(counts);
        check(ConfirmPart(r,b,0,1)&&ConfirmPart(r,b,1,3)&&ConfirmPart(r,b,2,1),"加工品余次 · 同名分件确认");
        EditWithParts(r,x=>x.Bag[2]=x.Bag[2] with{value=8},2);
        check(Match(1,3,1),"加工品余次 · 单独核价保留");
        EditWithParts(r,x=>x.Bag.RemoveAt(1));
        check(Match(1,0),"加工品余次 · 移位重核，原位保留");
        EditWithParts(r,x=>x.Bag.Add(Engine(9)));
        r=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;b=r.Map!;
        check(Match(1,0,0)&&Snapshot(r,b,0).Scenario?.Parts.Length==1,"加工品余次 · 同名补回与重开不复活");
        ConfirmPart(r,b,1,2);ConfirmPart(r,b,2,3);
        EditWithParts(r,x=>x.Bag[1]=Engine(8));
        check(Match(1,0,3),"加工品余次 · 同名同价替换只撤原件");
        ConfirmPart(r,b,1,1);
        EditWithParts(r,x=>x.Bag.Reverse(1,2));
        check(Match(1,0,0),"加工品余次 · 同名换序不沿用");
        EditWithParts(r,x=>x.Bag.AddRange(new[]{Engine(10),new Goods("测试","收藏品")}));
        check(Match(1,0,0,0),"加工品余次 · 补录不重置原位，不预支新件");
    }
    internal static void Verify(Action<bool,string> check)
    {
        Catalog.Set("blackflow");
        check(!JsonSerializer.Serialize(new Run()).Contains("Lunch"),"旧档形状不变");
        check(People.Value.Count==453 && Dangers.Value.Count==530,"索引 453 名册条目和 530 关");
        CheckConditions(check);
        foreach(var (id,p) in People.Value){
            var a=BG.Actors[id];
            bool good=p.branch==a.branch&&p.skills.Select(x=>(x.name,x.phase)).SequenceEqual(a.moves.Select(x=>(x.name,x.phase)))&&
                Enumerable.Range(-1,BG.Top(a)+2).All(i=>Member(id,i).Options.All(x=>x.Slot==0||i>=0&&i>=a.moves[x.Slot-1].phase));
            check(good,id+" 阶段与技能");
        }
        check(Member("圣聆初雪",1).Options.All(x=>x.Slot!=3)&&ClockText("圣聆初雪",3).Contains("差 18")&&
            ClockText("圣聆初雪",3).Contains("差 8 "),"圣聆初雪的三技能初动");
        check(Member("玛恩纳",2).Options.All(x=>(x.Primary&Role.Block)==0),"解放者不作常驻阻挡");
        check(Member("维什戴尔",1).Options.All(x=>x.Coverage(Role.Air)==0),"掷弹手不能当常驻对空");
        check(Member("伊内丝",1).Options.All(x=>x.Coverage(Role.Reveal)==0)&&Member("伊内丝",2).Options.Any(x=>x.Coverage(Role.Reveal)==2),"反隐天赋阶段");
        check(Member("Mon3tr",2).Options.Single(x=>x.Slot==3).Coverage(Role.Heal)<2,"换技能后核对医疗空窗");
        check(Member("纯烬艾雅法拉",2).Options.All(a=>a.Coverage(Role.Area)==0&&a.Coverage(Role.Element)==2),"范围元素治疗不补清杂");
        check(Member("夜莺",2).Options.Single(a=>a.Slot==2).Coverage(Role.Arts)==0,"吸收法伤不算输出");
        check(Member("塞雷娅",2).Options.Single(a=>a.Slot==3).Coverage(Role.Arts)==0,"法伤放大不等于自身输出");
        check(Member("阿米娅",2).Options.Single(a=>a.Slot==2).Coverage(Role.Control)==0&&Recovery("阿米娅",2).Contains("空窗"),"自身晕眩不补控场");
        check(Member("幽灵鲨",2).Options.Single(a=>a.Slot==2).Coverage(Role.Control)==0,"锁血收招不控敌");
        check(Member("波登可",1).Options.Single(a=>a.Slot==1).Coverage(Role.Heal)==1&&
            Member("波登可",1).Options.Single(a=>a.Slot==2).Coverage(Role.Heal)==0,"不同技能切换职责");
        check(Member("布洛卡",2).Options.Single(a=>a.Slot==2).Coverage(Role.Control)>0&&Recovery("布洛卡",2)!="","自晕也可控敌，单独判定");
        check(Member("艾拉",2).Options.Single(a=>a.Slot==2).Coverage(Role.Area)>0&&Member("艾拉",2).Options.Single(a=>a.Slot==3).Coverage(Role.Area)==0,"陷阱范围不等于范围输出");
        var riskRun=Start();var roles=new[]{new Need(Role.Heal,24),new Need(Role.Block,21),new Need(Role.Air,18)};
        var exclusive=new Member("leader",new[]{new Ability(1,Role.Heal),new Ability(2,Role.Air)});
        var group=new[]{exclusive,new Member("tank",new[]{new Ability(1,Role.Block)}),new Member("bench",new[]{new Ability(1,Role.Income)})};
        var teams=new Roster(roles,group,8);
        check(TeamRisk(riskRun,teams)==1 && teams.Before.Missing.Contains(Role.Air),"地图不叠算同一人的互斥技能");
        var whole=group.Append(new Member("air",new[]{new Ability(1,Role.Air)})).ToArray();
        check(TeamRisk(riskRun,new Roster(roles,whole,8))==0 && TeamRisk(riskRun,new Roster(roles,whole,8,0,2))==2,
            "有名单但上场名额不足时不按全队战力规划");
        int total=0;
        foreach(string key in new[]{"blackflow","sui","sarkaz","sami"}){
            Catalog.Set(key);
            CheckChoices(check);
            var notes=TopicReview.Current(key);
            check(notes.Length>=2&&notes.All(x=>x.Valid)&&notes[0].Figure.StartsWith(Catalog.Stages.Count()+" 关")&&
                TopicReview.Current("other").Length==0,"本版核验按主题提供");
            TestGoals(check);
            TestCards(check);
            PressureChecks(check);
            CheckScopedSkills(check);
            var capCase=Start();
            foreach(string id in new[]{"克洛丝","安赛尔","斑点"})AddMember(capCase,id,1);
            var before=Diagnose(capCase,null);
            Edit(capCase).Capacity=1;
            var after=Diagnose(capCase,null);
            check(before.Fit.Capacity==0 && after.Fit.Capacity==1 && after.Plan.Skills.Count<=1 &&
                before.Active.SequenceEqual(after.Active) && RouteRisk(capCase)==Diagnose(capCase,Target(capCase)).Risk,
                key+" 席位单独约束，保留本局候补");
            if(Black){
                var test=Compare(capCase,after,"伊内丝=2 纯烬艾雅法拉=3 维什戴尔=2",Voucher.Emergency,3);
                check(test.Options.Length==3 && test.Hire is {Picks.Length:1,Assignment.Skills.Count:1},"应急多人同样使用编队上限");
            }
            var r=Start();
            foreach(var st in Catalog.Stages){
                var data=Dangers.Value[st.id];total+=data.enemies.Length;
                var pairs=st.enemies.Select(x=>(x.id,x.min,x.max)).ToArray();
                check(pairs.SequenceEqual(data.enemies.Select(x=>(x.id,(int?)x.min,(int?)x.max))) &&
                    Diagnose(r,st).Plan.Missing.Length>0,st.id+" 关内覆盖、变体与上下界");
            }
            check(Compare(r,Diagnose(r,null),"我没写对").Options.Length==0,"错名不回退到全池");
            check(Compare(r,Diagnose(r,null),"伊内丝=4 伊内丝=5").Options.Length==0,"价格冲突");
            check(Compare(r,Diagnose(r,null),"进阶券 伊内丝").Options.Single().Result.Status==Actionability.Invalid,"未招不能进阶");
            r.Roster.Add("伊内丝");
            check(Compare(r,Diagnose(r,null),"伊内丝=3").Options.Single().Result.Status==Actionability.Invalid,"阶段未知先核对");
            BG.SetRank(r,"伊内丝",1);
            check(Compare(r,Diagnose(r,null),"进阶券 伊内丝").Options.Single() is {Price:0,Grade:2},"进阶券确认为零");
            BG.SetRank(r,"伊内丝",2);
            check(Compare(r,Diagnose(r,null),"伊内丝=3").Options.Single().Result.Status==Actionability.Invalid,"满阶不能再升");
            r.CoachTicket="医疗";
            check(Compare(r,Diagnose(r,null),"逻各斯=1").Options.Single().Result.Status==Actionability.Invalid,"券职业限制");
            r.CoachTicket="";
            r.Roster.Clear();r.Elite.Clear();
            var s=Edit(r);s.ReserveHope=5;
            check(Compare(r,Diagnose(r,null),"纯烬艾雅法拉=4").Options.Single().Result.Status==Actionability.Save,"保护希望");
            check(Compare(r,Diagnose(r,null),"纯烬艾雅法拉=8").Options.Single().Result.Status==Actionability.CannotPay,"超出希望");
            r.HudStats.Remove("希望");
            check(Compare(r,Diagnose(r,null),"纯烬艾雅法拉=6").Options.Single().Result.Status==Actionability.Verify,"希望待核");
            check(Compare(r,Diagnose(r,null),"*纯烬艾雅法拉").Options.Single().Spend,"免费不受未知余额影响");
            r.HudStats["希望"]="18/2";
            check(Hope(r)==null,"畸形余额不引用");
            var ask=Start();
            ask.Roster=new(){"芬","克洛丝","米格鲁"};
            foreach(var n in ask.Roster)BG.SetRank(ask,n,1);
            string ticket="安赛尔 克洛丝 芬";
            check(Compare(ask,Diagnose(ask,null),ticket).Options[0] is {Name:"安赛尔",Spend:true},"同券先补治疗");
            ask.Roster[1]="安赛尔";BG.SetRank(ask,"安赛尔",1);
            check(Compare(ask,Diagnose(ask,null),ticket).Options[0] is {Name:"克洛丝",Spend:true},"同券反转补对空");
            if(Catalog.Sui){
                var g=ask.Garden!;g.InScroll.Add("安赛尔");g.Guests.Add("芬");
                var last=Catalog.Stages.First(x=>x.name=="末狩");var candle=Catalog.Stages.First(x=>x.name=="谋岁者");
                check(Ready(ask,last).SequenceEqual(new[]{"安赛尔"})&&Ready(ask,candle).SequenceEqual(new[]{"芬"}),"卷内与伺烛客分开");
                check(!Compare(ask,Diagnose(ask,candle),"克洛丝=0").Options[0].Spend,"沿途成员不冒充燃烛资格");
                check(Compare(ask,Diagnose(ask,candle),"克洛丝=0",Voucher.Candle).Options[0].Fits,"秉烛可补资格");
                check(BasePrice(ask,BG.Actors["白面鸮"],false,Voucher.Normal)==3,"界园五星加价");
                Edit(ask).Target=last.id;
                var scroll=Diagnose(ask,Target(ask));
                var outside=OnRoad(ask,scroll);
                check(outside.Active.ToHashSet().SetEquals(new[]{"芬","米格鲁"})&&scroll.Active.SequenceEqual(new[]{"安赛尔"})&&
                    Target(ask)==last,"末狩只限制备战，卷内不接沿途");
                ask.Floor=9;
                var inside=OnRoad(ask,scroll);
                check(inside.Active.SequenceEqual(new[]{"芬"})&&RoadNote(ask,scroll).Contains("伺烛客"),"切入残识按实际伺烛客");
                var lit=Diagnose(ask,candle);
                check(ReferenceEquals(OnRoad(ask,lit),lit),"残识沿用同条件的伺烛客目标");
                ask.Floor=3;ask.Team=new(){"米格鲁"};
                check(OnRoad(ask,Diagnose(ask,candle,true)).Active.SequenceEqual(new[]{"米格鲁"}),"目标关限员解除时保留只看编队");
            }
            if(Catalog.Sarkaz){
                ask.Sarkaz!.Away.Add("芬");check(!Ready(ask,null).Contains("芬"),"萨卡兹暂离");
                var duel=Catalog.Stages.First(x=>x.name=="轻舟共渡");
                check(Diagnose(ask,duel).Fit.Needs.Any(n=>n.Role==Role.Air&&n.Count>=2),"轻舟共渡有第二对空位");
                Edit(ask).Capacity=7;Edit(ask).Target=duel.id;
                var pair=Diagnose(ask,Target(ask));var travel=OnRoad(ask,pair);
                check(pair.Fit.Capacity==2&&travel.Fit.Capacity==7&&Target(ask)==duel&&!travel.Active.Contains("芬"),
                    "双人关不压低沿途上限，不恢复暂离");
                Edit(ask).Capacity=1;
                check(OnRoad(ask,Diagnose(ask,duel)).Fit.Capacity==1,"双人关沿途尊重手填一人");
            }
            if(Catalog.Sami){
                ask.SamiScouts=new(){"芬"};check(!Ready(ask,null).Contains("芬"),"萨米派遣");
                check(Diagnose(ask,Catalog.Stages.First(x=>x.name=="哨兵")).Tactics.Any(s=>s.Contains("左右分流")),"哨兵分支");
            }
        }
        check(total==3325,"关敌组合总数");
        Catalog.Set("blackflow");
        TestDistrict(check);
        TestFlow(check);
        WalletChecks(check);
        RelicChecks(check);
    }
    static void TestCards(Action<bool,string> ok)
    {
        var r=Start();
        RosterReader.Result Shot(params string[] text)=>RosterReader.Identify(text.Select((x,i)=>new Box(x,180,140+i*56,130,24)).ToArray(),1280,720,true);
        var order=Shot("确认招募","伊内丝","克洛丝");
        var proof=LunchCard.From(r,order,1000)!;
        ok(proof is {Ticket:true,Names.Length:2}&&proof.NewNames(r).Length==0,"招募候选不进入队伍");
        ok(proof!.Valid(r,1001)&&!proof.Valid(r,999)&&!proof.Valid(r,121001),"票面有时限，不跨时钟复用");
        ok(LunchCard.From(r,Shot("本局参谋","本局设置","招募","伊内丝","克洛丝"),1)==null,"拒收助手的招募页");
        ok(LunchCard.From(r,Shot("伊内丝","克洛丝"),1)==null,"孤立姓名没有录入入口");
        ok(LunchCard.From(r,Shot("编队","伊内丝","确认招募","克洛丝"),1) is {Ticket:true},"可招与编队字样并存，按券面处理");
        var team=LunchCard.From(r,Shot("已招募干员","伊内丝","克洛丝"),1)!;
        ok(team is {Ticket:false}&&team.NewNames(r).Length==2&&r.Roster.Count==0,"已招页面没混入券面且不主动落库");
        AddMember(r,"伊内丝",1);
        ok(team!.NewNames(r).SequenceEqual(new[]{"克洛丝"})&&BG.Rank(r,"伊内丝")==1,"不重复加入，不重置阶段");
        ok(LunchCard.From(r,new("入队",new[]{"伊内丝","克洛丝"},true),1)==null,"到队多名冲突弃判");
        ok(!(team with{Topic="other"}).Valid(r,1)&&!(team with{RunId=team.RunId+1}).Valid(r,1),"切换主题或局号后拒收");
        r.Done=true;ok(!team.Valid(r,2)&&LunchCard.From(r,order,2)==null,"结算后不接受下一局名单");
    }
    static void CheckConditions(Action<bool,string> ok)
    {
        var relevant=People.Value.Values.SelectMany(p=>p.skills.Select((s,i)=>(p,s,i)))
            .Where(x=>Conditions.Value.ContainsKey(x.s.key)).ToArray();
        ok(relevant.Length==173&&Conditions.Value.Count==173,"已核 173 条选技条件");
        foreach(var (p,move,i) in relevant){
            var f=Conditions.Value[move.key];
            ok(Recovery(p.name,i+1)==f.note&&f.note.Length>9&&Member(p.name,move.phase).Options.Any(o=>o.Slot==i+1)&&
                Member(p.name,move.phase-1).Options.All(o=>o.Slot!=i+1),p.name+(i+1)+" 仅已解锁技能显示相应条件");
        }
        Ability Get(string n,int slot)=>Member(n,2).Options.Single(x=>x.Slot==slot);
        ok(Get("令",2).Coverage(Role.Area)==1&&Get("黑键",2).Coverage(Role.Area)==1&&Get("黑键",1).Coverage(Role.Area)==0,
            "双目标和残影只作条件清杂，技能不串计");
        ok(Get("水月",3).Coverage(Role.Area)==2&&Get("水月",1).Coverage(Role.Area)==2&&Recovery("水月",3).Contains("不足三名"),
            "分支群攻不加倍，命中不足另计失血");
        ok(Get("浊心斯卡蒂",3).Coverage(Role.Heal)==0&&Get("浊心斯卡蒂",2).Coverage(Role.Heal)==1&&
            Recovery("浊心斯卡蒂",3).Contains("失血"),"三技能停疗，不把鼓舞当回复");
        ok(Recovery("赫德雷",3).Contains("失血")&&Recovery("赫德雷",3).Contains("攻击时")&&
            !Recovery("赫德雷",3).Contains("己方单位的晕眩"),"赫德雷自损与攻击回复并存");
        ok(Get("崖心",2).Coverage(Role.Arts)==1&&Get("崖心",2).Coverage(Role.Area)==1,"真伤与多目标同时核实");
        ok(Get("战车",1).Coverage(Role.Area)==1&&Get("遥",2).Coverage(Role.Area)==1&&
            Get("司霆惊蛰",2).Coverage(Role.Area)==1&&Get("斩业星熊",3).Coverage(Role.Area)==1&&
            Get("塑心",2).Coverage(Role.Area)==1&&Get("闪击",2).Coverage(Role.Area)==1,"不同触发条件不等同常驻清杂");
        ok(Get("司霆惊蛰",3).Coverage(Role.Control)==0&&Recovery("司霆惊蛰",3).Contains("普攻"),
            "战栗不算拦停能力");
        ok(Get("蒂比",2).Coverage(Role.Arts)==0&&Get("止颂",3).Coverage(Role.Arts)==0,
            "闪避和自伤不补法伤");
        ok(Get("莫菲丝",3).Coverage(Role.Control)==0&&Get("莫菲丝",2).Coverage(Role.Control)>0,
            "能打沉睡与主动沉睡区分");
        ok(Get("伊芙利特",3).Coverage(Role.Air)==1&&Get("伊芙利特",2).Coverage(Role.Air)==2&&
            Get("号角",2).Coverage(Role.Arts)==1,"地面灼烧覆盖与过载法伤另核");
        ok(Get("Mon3tr",3).Coverage(Role.Heal)==0&&Recovery("Mon3tr",3).Contains("只回自己")&&
            Recovery("凯尔希",3).Contains("召唤物"),"同名召唤物、自疗与队伍治疗分开");
        var example=new Roster(new[]{new Need(Role.Area,20)},Array.Empty<Member>(),12);
        var letter=example.Evaluate(new(Member("维什戴尔",2),0));
        ok(letter.EquivalentSlots.SequenceEqual(new[]{1,2,3})&&CompareSkills("维什戴尔",letter.EquivalentSlots).Contains("大溅射"),
            "同能补清杂时列出技能用途，避免把排序当优先级");
        ok(!CompareSkills("维什戴尔",example.Evaluate(new(Member("维什戴尔",1),0)).EquivalentSlots).Contains("大溅射"),
            "精一不显示三技能用途");
    }
    static void CheckScopedSkills(Action<bool,string> ok){
        var r=Start();
        string n="浊心斯卡蒂";
        var one=Catalog.Stages.First(x=>x.id=="ro"+Theme+"_b_4");
        var next=Catalog.Stages.First(x=>x.id!=one.id);
        Edit(r).Target=one.id;
        ok(!FixSkill(r,one,n,3)&&AddMember(r,n,-1)&&!FixSkill(r,one,n,3),"名单与阶段未核不能指定");
        ok(AddMember(r,n,1)&&FixSkill(r,one,n,2)&&!FixSkill(r,one,n,3)&&!FixSkill(r,next,n,1),"只允许给本局本关指定可用技能");
        ok(AddMember(r,n,2)&&Pinned(r,one,n)==2&&Equipped(r,one,n,2).Options.Single().Slot==2,"晋升后保留原先已选技能");
        ok(FixSkill(r,one,n,3)&&Equipped(r,one,n,2).Options.Single().Coverage(Role.Heal)==0,"停疗影响补位");
        ok(Pinned(r,next,n)==0&&Equipped(r,next,n,2).Options.Length==3,"换目标不沿用上一关选技");
        var copy=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;
        ok(Pinned(copy,one,n)==3&&FixSkill(copy,one,n,0)&&Equipped(copy,one,n,2).Options.Length==3,"存档回读并恢复自动");
        Edit(r).Target=next.id;ok(!FixSkill(r,one,n,0)&&Pinned(r,one,n)==3,"过期菜单不改其他关卡");
        ok(AddMember(r,n,1)&&Pinned(r,one,n)==0&&AddMember(r,n,2)&&Pinned(r,one,n)==0,"纠正阶段后未解锁技能不复活");
        r.Done=true;ok(!FixSkill(r,next,n,1),"已结算不可改选技能");
    }
    static void TestGoals(Action<bool,string> check)
    {
        var r=Start();EndingRoute.Set(r,new[]{1,3});
        check(Target(r)?.id=="ro"+Theme+"_b_4","连打先准备五层目标");
        var one=EndingBook.All.First();
        EndingRoute.Mark(r,one,one.Steps.Length-1,5);
        check(Preview(r)?.Id==3,"已确认前一战，转下一战");
        r.Floor=6;EndingRoute.Mark(r,one,one.Steps.Length-1,5);
        check(Preview(r)?.Id==3,"跨层后跳过旧层首领");
        EndingRoute.Set(r,new[]{1,3},true);
        check(Target(r)==null&&Preview(r)==null,"仅提醒不强推结局目标");
        r=Start();
        foreach(var story in EndingBook.All){
            EndingRoute.Set(r,new[]{story.Id});
            var plan=Preview(r);
            check(plan?.Id==story.Id&&plan.Options.Length>0,story.Title+" 有预案入口");
        }
        if(Black){
            EndingRoute.Set(r,new[]{3});r.Bag.Add(new("祭日之契","收藏品"));
            check(Preview(r)==null,"已确认互斥信物，黑流不强推畸症");
        }
        if(Catalog.Sui){
            EndingRoute.Set(r,new[]{5});
            check(Target(r)?.id=="ro5_b_10"&&Preview(r)?.Options.Length==7,"定乾坤和六条分支");
            EndingRoute.Set(r,new[]{2});r.Bag.Add(new("无墨长卷","收藏品"));
            check(Target(r)?.id=="ro5_b_5_b","入卷切换往昔难忆");
        }
        if(Catalog.Sarkaz){
            r=Start();r.Sarkaz!.Second=true;
            check(Target(r)?.id=="ro4_b_5","兼容原版萨卡兹目标");
            r.Bag.Add(new("滚动先祖","收藏品"));r.Bag.Add(new("阿纳萨羯磨","收藏品"));
            check(Target(r)?.id=="ro4_b_5_d","双条件联动加难变体");
            r=Start();r.Sarkaz!.Fourth=true;r.Bag.Add(new("片瓣","收藏品"));
            check(Target(r)?.id=="ro4_duel_b","取片瓣后先备双对空");
            r=Start();r.Floor=9;r.Sarkaz!.Third=true;r.Bag.Add(new("时与光","收藏品"));
            check(Target(r)?.id=="ro4_t_7","断章内先处理时光凯旋");
        }
        if(Catalog.Sami){
            r=Start();r.BossGoal="2";check(Target(r)?.id=="ro3_b_5","兼容二结局");
            r.BossGoal="3";check(Target(r)==null&&Preview(r)?.Options.Length==2,"三结局等分支，绝不默认已进哨兵或园丁");
            r.StageId="ro3_b_6_b";check(Target(r)?.name=="哨兵","三结局跟随实况");
            Edit(r).Target="ro3_b_5_b";check(Target(r)?.name=="虚无之偶"&&r.Stage?.name=="哨兵","锁定不改实况");
        }
    }
    static void TestFlow(Action<bool,string> check)
    {
        var r=Start();var b=Map();r.Take(b);var s=Edit(r);
        var a=BG.Actors["伊内丝"];
        check(BasePrice(r,a,false,Voucher.Normal)==7&&BasePrice(r,a,false,Voucher.Initial)==6,"黑流初始与后续");
        s.Squad="突击战术";check(BasePrice(r,a,false,Voucher.Normal)==5&&BasePrice(r,a,true,Voucher.Normal)==2,"职业分队");
        s.Squad="地面突破";check(BasePrice(r,a,false,Voucher.Normal)==5&&BasePrice(r,a,true,Voucher.Normal)==3,"突破分队不减进阶");
        s.Squad="";
        r.Ending=new(){Topic=Catalog.Topic,Goals=new(){4}};
        check(GoldReserve(r)==10,"救人预算");
        var emergency=Compare(r,Diagnose(r,null),"纯烬艾雅法拉",Voucher.Emergency).Options[0];
        var cheap=Compare(r,Diagnose(r,null),"纯烬艾雅法拉=2 斑点=1 克洛丝=3",Voucher.Emergency,2);
        check(cheap.Hire is {Picks.Length:2,Cost:3,Left:10} && cheap.Hire.Picks.Contains("斑点") && cheap.Hire.Picks.Contains("纯烬艾雅法拉"),"折扣两人组合仍留足十锭");
        check(Compare(r,Diagnose(r,null),"纯烬艾雅法拉=2 斑点=1",Voucher.Emergency,1).Hire?.Picks.Length==1,"剩一席不推多人");
        check(Compare(r,Diagnose(r,null),"伊内丝=3 斑点=3 克洛丝=3",Voucher.Emergency).Hire?.Picks.Length==1,"各自可付也要合并核账");
        check(Compare(r,Diagnose(r,null),"纯烬艾雅法拉=5",Voucher.Emergency).Hire==null,"不接受异常应急标价");
        check(Compare(r,Diagnose(r,null),"纯烬艾雅法拉=2",Voucher.Emergency,0).Options.Length==0,"无名额");
        check(r.Roster.Count==0&&Gold(r)==13,"应急仅试算，不当常驻成员");
        check(Requote("伊内丝=4 *安赛尔 +逻各斯=6","伊内丝","伊内丝=3")=="伊内丝=3 *安赛尔 +逻各斯=6","逐人改价保留临招和直升");
        check(Requote("进阶券 伊内丝","伊内丝","")=="","移除最后候选清除进阶券标记");
        check(Requote("伊内丝=1 伊内丝=2 逻各斯","逻各斯","") is null,"存在冲突不静默抹掉其他人");
        check(emergency.Result.Status==Actionability.Save && emergency.Pay.Contains("锭"),"留十锭救人");
        r.GoldOverride=14;
        check(Compare(r,Diagnose(r,null),"纯烬艾雅法拉",Voucher.Emergency).Options[0].Spend,"有十四锭可比较应急");
        r.GoldOverride=null;
        var unknown=Compare(r,Diagnose(r,null),"安赛尔=2",Voucher.Emergency);
        check(unknown.Hire==null&&unknown.Options.Single().Advice.Contains("锭"),"应急余额未知只提醒核对锭");
        r.GoldOverride=14;
        var snap=Snapshot(r,b,Diagnose(r,null));
        check(RouteRisk(r)==Diagnose(r,null).Risk,"地图入口和详细路线使用同一队伍风险");
        var search=new LunchSearch();
        var same=search.Start(snap.Scenario!);
        check(ReferenceEquals(same,search.Start(snap.Scenario! with{})),"同一局面共享计算");
        check(same.GetAwaiter().GetResult().Best.ReachesExit,"异步入口能取得完整路线");
        var changed=search.Start(snap.Scenario! with{Energy=0});
        check(!ReferenceEquals(changed,same)&&changed.GetAwaiter().GetResult().Best.End==Stop.Pursuit,"切换行动力重新计算");
        search.Clear();search.Clear();
        foreach(var shape in Catalog.Maps){
            var hidden=Board.Preview(shape);hidden.auto=true;hidden.source="窗口识别";
            hidden.nodes.Single(n=>n.type=="起点").current=true;
            var ends=hidden.nodes.Where(n=>n.type=="终点").ToHashSet();
            foreach(var entry in ends)entry.type="未知的诡秘";
            var plain=Start();plain.Floor=hidden.floor;
            var scene=Snapshot(plain,hidden,0).Scenario!;
            check(ends.Count>0&&EndingRoute.ExitHints(hidden,true).SetEquals(ends)&&
                scene.Cells.Count(c=>c.Type==Place.UnconfirmedExit)==ends.Count&&ends.All(s=>s.type=="未知的诡秘"),"隐藏出口只提示 "+shape.id);
            hidden.edges.RemoveAt(0);
            check(EndingRoute.ExitHints(hidden,true).Count==0,"残图保留未知 "+shape.id);
        }
        check(snap.Scenario!=null&&RoutePlanner.Plan(snap.Scenario).Best is{End:Stop.Depart,Targets:>0},"四结局尽头优先");
        b.inferred.Add(new[]{1,2});
        check(RoutePlanner.Plan(Snapshot(r,b,Diagnose(r,null)).Scenario!).Best.Targets==0,"不走推测线");
        r.Bag.Add(new("一次性喷气背包","零件",90));r.Bag.Add(new("小八界","零件",90));
        check(Snapshot(r,b,Diagnose(r,null)).Scenario!.Parts.Length==0,"估价不推余次");
        check(!ConfirmPart(r,b,0,2)&&ConfirmPart(r,b,0,1)&&ConfirmPart(r,b,1,1),"真实余次数");
        var z=Snapshot(r,b,Diagnose(r,null)).Scenario!;
        var fly=RoutePlanner.Plan(z).Best;
        check(z.Parts.Length==1&&fly.Targets>0&&fly.Steps[^1] is {Via:Gear.Jet,To:2}&&
            fly.Steps.Count(v=>v.Via==Gear.Jet)==1&&fly.Steps.All(v=>v.Via!=Gear.Randomizer),"定向飞跃，排除小八界");
        check(RoutePlanner.Plan(z with{Mode=Intent.Rush}).Best.Steps[0].Via==Gear.Jet,"赶路才要求第一步直飞");
        var next=Map();next.nodes[0].current=false;next.nodes[1].current=true;r.Take(next);
        check(s.Stale&&Snapshot(r,next,Diagnose(r,null)).Scenario==null&&Parts(r,next).All(p=>p.Remaining==0),"位置变化需要核对");
        r.Roster.Add("克洛丝");s.Out.Add("克洛丝");check(!Ready(r,null).Contains("克洛丝"),"黑流暂离");
        check(Examples.Value.Length==31&&Examples.Value.All(g=>g.stage!="ro6_t_11"&&g.crew.All(v=>People.Value[v.name].skills[v.skill-1].name==v.ability)),"同关攻略保留技能，排除错版");
        var stored=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;
        check(Read(stored).Out.Contains("克洛丝")&&Read(stored).Stale,"新档回读");
        check(Hope(r)==null&&Life(r)==null&&Gold(r)==null&&Shield(r)==null,"移动后招募不会使用上一步的预算");
        var user=Start();var map=Map();
        map.template="floor-2-01";map.auto=true;map.source="窗口识别";
        map.meters=new(2,7,7,13);
        user.Take(map);
        check(!VerifyFirst(user)&&MapMeters.For(map)?.ap==2,"本步读数和已确认数值相同");
        var frame2=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(map))!;
        frame2.meters=new(1,7,0,20);
        check(MapMeters.For(frame2)?.VerifiedGold(22)==null&&MapMeters.For(frame2)?.VerifiedGold(20)==20,"金锭两路分歧不写入 22");
        check(map.Signature()!=frame2.Signature()&&Current(map)==Current(frame2),"同格余额新读数需单独确认");
        user.Take(frame2);
        check(VerifyFirst(user)&&Stat(user,"希望")==7&&user.GoldOverride==13,"同格新读数提醒，保留原始人工记录");
        check(BalanceText(user,"希望",7,frame2.meters)=="7/12"&&BalanceText(user,"希望",7,frame2.meters,true)=="0","保留手记的有效上限，识别零不抄旧上限");
        check(BalanceText(user,"行动力",null,frame2.meters)=="1"&&BalanceText(user,"护盾",null,frame2.meters)=="","有证据才建议数值");
        Balance(user,"希望","0");Balance(user,"源石锭","20");Balance(user,"行动力","1");
        check(!VerifyFirst(user)&&Hope(user)==0&&Gold(user)==20&&Stat(user,"行动力")==1,"核对后才更新资源和规划");
        check(new MapMeters(-5,1024,10000,-1).At("行动力")==null&&new MapMeters(gold:-1).VerifiedGold(-1)==null,"拒绝越界数值");
        frame2.nodes[0].manual=true;
        check(MapMeters.For(frame2)==null,"手动校正后不再带入原位置读数");
        CheckPartStock(check);
        Catalog.Set("sui");check(Read(stored).Out.Count==0,"跨主题不复用状态");
    }
}
