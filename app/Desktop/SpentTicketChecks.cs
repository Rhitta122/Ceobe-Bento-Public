// SPDX-License-Identifier: AGPL-3.0-only
using Hit=Tide.RosterReader.Result;
namespace Tide;

public sealed partial class Shell
{
    void CheckSpentTicket(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example||target!=null)throw new InvalidOperationException();
        db.NewRun();
        run.Done=false;run.Roster=new();run.Team=new();run.Elite=new();run.Steps=new();
        run.Bag=new();run.HudStats=new(){{"希望","5/20"}};run.Floor=2;run.GoldOverride=3;
        run.Lunch=null;run.SamiScouts=null;run.Sarkaz=Catalog.Sarkaz?new():null;run.Garden=Catalog.Sui?new():null;
        LunchCoach.AddMember(run,"梅",1);run.Team.Add("梅");
        const string text="梅=1";
        string State()=>JsonSerializer.Serialize(run);
        var clean=State();
        var blank=new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),2,1280,720);
        var offers=new Hit("招募列表",new[]{"Stormeye","蓝毒","白金","梅"},false);
        var grid=new Board{floor=2,ok=true,auto=false,source="局部回看"};
        var shot=blank with{Glimpse=grid};
        var drawer=blank with{MovementPanel=true};
        var finished=blank with{Words=new[]{new Box("已领取所有奖励",563,356,154,39)}};
        var source=blank with{RosterCandidates=offers};
        var item=HeldReader.Resolve("玻璃小鸟")!;
        var stock=blank with{Shop=new Stall(new[]{new Slot(item,6)},8)};
        var owned=blank with{Held=new HeldSheet(new[]{item},1),Goods=new[]{item}};
        var focus=System.Windows.Input.Keyboard.FocusedElement;
        void PageRead(Reading read)=>ObserveLunch(CheckFormation(read,false,false));
        MainRoute();OpenLunch(false);tap("参谋 · 招募");lunchQuote=text;LunchRefresh(false);
        Button? Adopt(){
            Button? Search(DependencyObject x){
                if(x is Button b&&(b.Uid=="参谋 · 采用此券"||System.Windows.Automation.AutomationProperties.GetName(b)=="参谋 · 采用此券"))return b;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(x);i++){
                    if(Search(VisualTreeHelper.GetChild(x,i)) is {} child)return child;
                }
                return null;
            }
            ((UIElement)Content).UpdateLayout();
            return Search((UIElement)Content);
        }
        PageRead(source);
        var offer=LiveCard;
        ok(offer is {Ticket:true}&&offer.Names.Contains("Stormeye"),"当前券可供比较");
        page("valid-offer",1152,680);
        var button=Adopt()??throw new InvalidOperationException("当前名单无采用入口");
        foreach(var weak in new[]{blank,blank with{Words=new[]{new Box("奖励",619,368,39,33)}},
            blank with{Words=new[]{new Box("已领取所有奖励",4,10,158,38)}},
            blank with{RosterCandidates=new Hit("画面待核",Array.Empty<string>(),false)}}){
            PageRead(weak);
            ok(SameCard(offer!),"短时转场或侧边文字不能当作已离开");
        }
        PageRead(shot);
        ok(LiveCard==null&&!SameCard(offer!),"回到局部地图不依赖完整地图识别");
        page("offer-closed",1152,680);
        ok(Adopt()==null&&lunchQuote==text,"旧券入口已撤，手动输入保留");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ok(lunchQuote==text,"旧按钮排队点击不覆盖已录入的实价");
        foreach(var after in new[]{drawer,finished,blank with{Event="线人"},blank with{Map=grid},
            shot with{RosterCandidates=offers},drawer with{RosterCandidates=offers}}){
            PageRead(source);
            var prior=LiveCard!;
            ok(prior?.Ticket==true,"新券仍可重新读取");
            PageRead(after);
            ok(LiveCard==null&&!SameCard(prior!)&&lunchQuote==text,"离券即清，叠图不重提名");
        }
        var operation=new Box("OPERATION",566,299,148,20);
        var code=new Box("ISW-NO",471,346,338,59);
        var tip=new Box("临时招募干员无需额外消耗希望",411,682,453,21);
        Hit Inspect(params Box[] words)=>RosterReader.Identify(words,1280,720,false);
        var load=Inspect(tip,code,operation);
        ok(load.Source==RosterReader.LoadingView&&!load.Eligible&&load.Names.Length==0,"作战载入底部提示不当招募列表");
        PageRead(source);
        var previous=LiveCard;
        PageRead(blank with{RosterCandidates=load,Words=new[]{tip,code,operation}});
        ok(previous?.Ticket==true&&LiveCard==null&&lunchQuote==text&&State()==clean,"作战载入打断旧券并保留手填");
        foreach(var weakTip in new[]{Inspect(tip,operation),Inspect(tip,code),
            Inspect(operation,code,new Box("临时招募",540,483,114,20)),
            Inspect(tip,code,operation,new Box("确认招募",1002,667,88,31)),
            Inspect(tip,code,operation,new Box("梅",511,215,25,22))})
            ok(weakTip.Source=="招募列表","缺一行标题或仍有真实券面证据不按载入处理");
        var countA=new Box("普通战斗次数",310,320,72,18);
        var countB=new Box("招募干员次数",306,378,80,18);
        var steps=new Box("通过步数",286,269,84,18);
        var levels=new Box("通过层数",286,215,84,18);
        Box[] review={new("保密等级16",590,395,100,18),new("获得了支援",580,425,120,18),
            new("选择了初始招募组合",519,454,242,18),new("难度下达成旧日重燃",520,244,240,18),
            new("斩业星熊",557,300,96,21)};
        Box[] recap={new("通过了作战",578,112,124,18),new("消耗了源石锭",565,251,150,18),
            new("获得了藏品",570,280,140,18),new("招募干员梅",580,308,120,18)};
        foreach(var lines in new[]{new[]{countA,countB,steps,levels},review,recap,recap.Append(new Box("获得先锋招募券",559,177,162,18)).ToArray()}){
            var seen=Inspect(lines);
            ok((seen.Source==RosterReader.RecapView)==(Catalog.Topic=="blackflow"),"回顾只对黑流的结算和记录生效");
            if(Catalog.Topic!="blackflow")continue;
            ok(!seen.Eligible&&seen.Names.Length==0,"回顾不含本局新增候选");
            PageRead(source);
            var oldCard=LiveCard;
            PageRead(blank with{RosterCandidates=seen,Words=lines});
            ok(oldCard?.Ticket==true&&LiveCard==null&&lunchQuote==text&&State()==clean,"回顾撤旧候选，手填和本局不改");
            foreach(var action in new[]{"确认招募","放弃","进阶","招募券","希望不足"})
                ok(Inspect(lines.Append(new Box(action,998,663,115,32)).ToArray()).Source=="招募列表","真实券面动作优先于回顾文字");
        }
        foreach(var weak in new[]{Inspect(countB),Inspect(steps,levels,countA,countB with{y=220}),Inspect(levels,countA,countB),
            Inspect(steps,levels,countA,countB with{x=652}),Inspect(steps,levels,countA,countB with{text="招募干员梅"}),
            Inspect(steps,countA,countB),Inspect(new Box("获得先锋招募券",559,177,162,18)),
            Inspect(recap.Append(new Box("获得先锋招募券",90,177,162,18)).ToArray()),
            Inspect(review.Skip(1).ToArray()),Inspect(recap.Skip(1).ToArray())})
            ok(weak.Source=="招募列表","残缺、位置错或无计数不能判回顾");
        // The same text and geometry outside Blackflow are not a hire page.
        var header=new Box("应急雇佣的干员将在协助一场作战后离开队伍",665,64,415,18);
        var leftTag=new Box("已有3名同类干员",545,106,110,14);
        var rightTag=new Box("已有2名同类干员",890,106,110,14);
        var rent=new Box("雇佣",904,600,46,19);
        var hireA=new Box("鸿雪",793,140,34,16);
        var hireB=new Box("缇缇",1140,140,34,16);
        var seats=new Box("剩余2次",989,600,72,19);
        var contact=Inspect(header,rent,seats,leftTag,rightTag,hireA,hireB);
        ok(contact.Contact==(Catalog.Topic=="blackflow"),"应急名单只在黑流读取");
        if(Catalog.Topic=="blackflow"){
            ok(contact.Source==RosterReader.HireView&&contact.HireSeats==2&&!contact.Eligible&&
                contact.Names.SequenceEqual(new[]{"鸿雪","缇缇"}),"雇佣只读本页两个格子，不按编队或希望券");
            foreach(var missing in new[]{Inspect(header,rent,hireA,hireB),Inspect(leftTag,rightTag,rent,hireA),
                Inspect(header,rightTag,rent,hireA),Inspect(header,rightTag,leftTag,hireA)})
                ok(!missing.Contact,"应急名单缺页头、对列或按钮不猜");
            var weak=Inspect(header,leftTag,rightTag,rent,hireA,hireB,new Box("芬",790,142,26,16));
            ok(weak.Names.SequenceEqual(new[]{"缇缇"})&&weak.HireSeats==null,"同格冲突的名字和没有核到的次数留空");
            var top=new Box("鸿雪加入了队伍，将在",1080,56,184,20);
            var bottom=new Box("协助一场作战后离开队",1078,84,184,20);
            var notice=Inspect(top,bottom);
            ok(notice.Source==RosterReader.HireNotice&&notice.HireName=="鸿雪"&&!notice.Eligible&&
                notice.Names.Length==0&&!TicketEvidence.Arrival(notice),"一战加入提示不交给永久招募");
            ok(!Inspect(top).Contact&&Inspect(bottom).HireName==null&&!Inspect(bottom,new Box("招募券",444,50,100,28)).Contact,
                "中央券不被右上角旧提醒取代，半条名字不补");
            ok(Inspect(top,bottom,header,rent,seats,leftTag,rightTag,hireA,hireB).Source==RosterReader.HireView,
                "上次雇佣文字未消失时仍认当前名单");
            foreach(var cover in new[]{"确认招募","留存这张招募券","开始行动"})
                ok(!Inspect(header,rent,seats,leftTag,rightTag,hireA,hireB,new Box(cover,454,61,143,22)).Contact,
                    "行动或普通券存在时不采用雇佣背景");
            var menu=blank with{RosterCandidates=contact};
            var oldText=lunchQuote;var oldKind=lunchKind;int oldSeats=lunchSeats;
            var beforeInbox=coachInbox.ToArray();
            PageRead(source);PageRead(menu);
            ok(LiveCard is {Rental:true,Count:2}&&Adopt()==null&&lunchQuote==oldText,
                "应急页不覆盖实价，收起原券入口");
            AddReading(contact,true);AddReading(notice,true);
            ok(coachInbox.SequenceEqual(beforeInbox)&&!ObserveCoach(menu,true),"导入和旧参谋不自动登记雇员");
            page("hire-read",1152,680);
            tap("参谋 · 试算雇佣");
            ok(lunchQuote=="鸿雪 缇缇"&&lunchSeats==2&&lunchKind==LunchCoach.Voucher.Emergency&&State()==clean,
                "主动采用仅转一战试算，不写锭数、希望与队员");
            page("hire-check",1152,680);
            var active=LiveCard!;
            PageRead(blank with{RosterCandidates=notice});
            ok(LiveCard==null&&!SameCard(active)&&lunchQuote=="鸿雪 缇缇","加入提示收起名单，已采用试算可留");
            foreach(var gap in new[]{blank,drawer,shot,stock,owned,menu with{Ambiguous=true},menu with{Prompt="确认"},
                 blank with{RosterCandidates=contact with{Names=Array.Empty<string>()}}}){
                PageRead(menu);var recent=LiveCard;
                PageRead(gap);
                ok(recent?.Rental==true&&LiveCard==null&&clean==State(),"转场、空读或移动后不沿用上页雇员");
            }
            PageRead(menu);var latest=LiveCard!;
            PageRead(menu with{RosterCandidates=contact with{HireSeats=1}});
            ok(!SameCard(latest)&&LiveCard?.Count==1,"同名单改变名额也要收起旧按钮");
            PageRead(source);
            ok(LiveCard is {Ticket:true,Rental:false}&&SameCard(latest)==false,"真实希望券可取代雇佣名单");
            lunchKind=oldKind;lunchQuote=oldText;lunchSeats=oldSeats;ForgetFormation();LunchRefresh(false);
        }
        PageRead(source);var earlier=LiveCard!;
        PageRead(source with{RosterCandidates=new Hit("招募列表",new[]{"芬"},false)});
        ok(!SameCard(earlier)&&LiveCard?.Names.SequenceEqual(new[]{"芬"})==true,"下一券只用该屏人名");
        tap("参谋 · 采用此券");
        ok(lunchQuote=="芬","正常采用仍仅填人名");
        PageRead(shot);
        ok(lunchQuote=="芬"&&LiveCard==null,"已主动采用的比较名单不丢失");
        var squad=new Hit("编队",new[]{"梅","芬"},true);
        RememberLunch(squad);var facts=LiveCard;
        PageRead(shot);
        ok(facts is {Ticket:false}&&SameCard(facts),"非券编队候选不走券面失效逻辑");
        ForgetFormation();
        ok(clean==State(),"券面切换不改干员、希望、零件与地图");
        long serial=200;
        try{
            target=new WindowsList.Target(new IntPtr(7),0,"隔离测试");
            long tick=Environment.TickCount64-4200;
            Hit See(Hit hit)=>CheckReceipt(hit with{Mark=new(++serial,tick+=150)},false);
            var h=new Hit("招募列表",new[]{"梅"},false){Selected=new("梅","进阶")};
            var incoming=new Hit("获得或进阶",new[]{"梅"},true);
            See(h);PageRead(shot);See(incoming);
            ok(CurrentReceipt==null,"局部图打断旧焦点，下一次出现同名不冒认进阶");
            See(h);See(incoming);var confirmed=CurrentReceipt;
            RememberLunch(offers);PageRead(shot);
            ok(confirmed is {Verb:"进阶",Complete:true}&&ReferenceEquals(CurrentReceipt,confirmed)&&LiveCard==null,
                "已形成的独立核对记录保留，不能自动升精");
        }finally{target=null;ForgetFormation();}
        ok(clean==State()&&ReferenceEquals(focus,System.Windows.Input.Keyboard.FocusedElement),"不改档不改变焦点");
        foreach(var other in new[]{owned,stock}){
            PageRead(source);var before=LiveCard;
            Apply(other,false,false);
            ok(before is {Ticket:true}&&LiveCard==null&&!SameCard(before)&&lunchQuote=="芬","背包与行商入口也清除上张券");
        }
    }
}
