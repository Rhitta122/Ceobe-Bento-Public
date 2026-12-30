using Hit=Tide.RosterReader.Result;
using Tx=Tide.TicketEvidence;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;

namespace Tide;
public sealed partial class Shell
{
    static BitmapSource SelectedTicket(string action,out Box[] words,string name="维什戴尔",bool conflict=false,int left=360)
    {
        var d=new DrawingVisual();
        using(var dc=d.RenderOpen()){
            dc.DrawRectangle(Brushes.DimGray,null,new Rect(0,0,854,480));
            var brush=new SolidColorBrush(Color.FromRgb(10,140,168));
            dc.DrawRectangle(brush,null,new Rect(left,89,160,73));
            if(conflict)dc.DrawRectangle(brush,null,new Rect(314,213,160,73));
        }
        var bmp=new RenderTargetBitmap(854,480,96,96,PixelFormats.Pbgra32);bmp.Render(d);bmp.Freeze();
        words=new[]{new Box("招募列表",6,13,58,13),new Box("进阶",180,104,26,15),new Box(name,left+43,137,89,14),
            new Box(action,left+112,111,23,11),new Box("芬",370,218,18,12)};
        return bmp;
    }
    static void CheckSelection(Action<bool,string> check){
        foreach(var verb in new[]{"招募","进阶"}){
            var img=SelectedTicket(verb,out var text);
            var r=Task.Run(()=>RosterReader.ReadFrame(img,text,false)).GetAwaiter().GetResult();
            check(r.Mark!=null&&r.Source=="招募列表"&&r.Selected==new Tx.Focus("维什戴尔",verb)&&!r.Eligible,
                "合成高亮卡片与文字框 · "+verb+" · 只看卡内动作");
        }
        foreach(var (multiple,x) in new[]{(true,360),(false,690)}){
            var frame=SelectedTicket("招募",out var text,conflict:multiple,left:x);
            check(TicketFocus.Read(frame,text).GetAwaiter().GetResult()==null,"多卡或贴边不提名");
        }
        var rect=new Int32Rect(360,89,160,73);
        SelectedTicket("进阶",out var words);
        check(TicketFocus.Parse(rect,words.Append(new Box("招募",470,112,23,11)).ToArray(),854,480)==null,"冲突动作不提名");
        check(TicketFocus.Parse(rect,words.Append(new Box("余",410,112,15,11)).ToArray(),854,480)==null,"同卡多名不推断");
        check(TicketFocus.Parse(rect,words.Where((_,i)=>i!=3).ToArray(),854,480)==null,"券页标题不能充当高亮动作");
    }

    static void ReceiptCases(Action<bool,string> check){
        var session=new Tx();long seq=0;
        Hit Mark(Hit shot,long tick,long hwnd=1)=>session.Observe("A",1,hwnd,shot with{Mark=new(++seq,tick)});
        const string name="维什戴尔";
        Hit Offer(string n,string verb="招募")=>new("招募列表",new[]{n},false){Selected=new(n,verb)};
        Hit Accept(string n)=>new("获得或进阶",new[]{n},true);
        const string longName="凯尔希·思衡托";
        var shortName=Accept("凯尔希");
        check(!Mark(Offer(name),1200).Eligible&&session.Current("A",1,1,1200)==null,"买券和焦点都不产生入队记录");
        check(!Mark(Accept(name),3501).Eligible||session.Current("A",1,1,3501)==null,"过期焦点不关联到达");
        session.Clear();Mark(Offer(name),1000);Mark(Offer("芬"),1250);Mark(Accept(name),1700);
        check(session.Current("A",1,1,1700) is {Complete:false},"相邻不同人弃判");
        session.Clear();Mark(Offer(name,"进阶"),1000);Mark(Offer(name),1100);Mark(Accept(name),1700);
        check(session.Current("A",1,1,1700) is {Complete:false},"同人动作冲突弃判");
        var changedAction=session.Current("A",1,1,1700);
        check(!Mark(Accept(name),1850).Eligible&&ReferenceEquals(changedAction,session.Current("A",1,1,1850)),
            "动作不一致，重读到达页不开放普通候选");
        foreach(string source in new[]{"获得或进阶","入队"}){
            Hit second=new(source,new[]{"安赛尔"},true);
            session.Clear();Mark(Offer(name),100);Mark(second,200);
            var conflict=session.Current("A",1,1,200);
            check(conflict is {Complete:false,Name:""}&&Mark(second,250) is {Source:"到达待核",Eligible:false,Names.Length:0}&&
                ReferenceEquals(conflict,session.Current("A",1,1,250)),source+" · 选中异名重读仍待核，不提供加人入口");
            session.Interrupt();
            check(!Mark(second,90200).Eligible&&ReferenceEquals(conflict,session.Current("A",1,1,90200))&&
                Mark(second,90201).Eligible&&session.Current("A",1,1,90201)==null,source+" · 重读不刷新冲突时限");
            session.Clear();Mark(Offer(name),1);Mark(Offer("安赛尔"),150);Mark(second,200);
            check(!Mark(Accept("安赛尔"),350).Eligible&&Mark(Accept("梅"),500).Eligible&&
                session.Current("A",1,1,500)==null,source+" · 不同高亮后重现末名仍待核，下一人保留普通核对");
            session.Clear();Mark(Offer(name),1);Mark(second,200);Mark(Offer("安赛尔"),260);Mark(second,320);
            check(session.Current("A",1,1,320) is {Complete:true,Name:"安赛尔",Verb:"招募"},source+" · 新券匹配可正常核对");
            session.Clear();Mark(Offer(name),1);Mark(second,200);session.Dismiss();
            check(Mark(second,250).Eligible&&session.Current("A",1,1,250)==null,source+" · 明确忽略后允许独立核对");
        }
        session.Clear();Mark(Offer(name),10);Mark(Accept(name),150,88);
        check(session.Current("A",1,88,151)==null,"换窗口后无共享票据");
        session.Clear();Mark(Offer(name),10);Mark(Accept(name),300);
        check(session.Current("A",1,1,300) is {Complete:true}&&session.Current("A",1,1,90301)==null&&
            session.Current("B",1,1,500)==null&&session.Current("A",2,1,500)==null,"到达证据有时效、主题和局次边界");
        session.Clear();check(Mark(shortName,1,0).Names.Length==0,"导入单张截断名不给捷径");
        session.Clear();Mark(Offer(longName),1000);Mark(shortName,1600);
        string[] labels={longName,"安赛尔"};
        var team=new Hit("编队",labels,true){Review=new(labels,Array.Empty<string>(),Array.Empty<string>(),"",2,false)};
        Mark(team with{Review=team.Review! with{Blocked=true}},2600);
        check(session.Current("A",1,1,2600) is {Complete:false},"受遮罩编队不能消歧");
        var missing=Mark(team with{Review=team.Review! with{Count=3}},2650);
        check(session.Current("A",1,1,2650) is {Complete:false}&&!missing.Names.Contains(longName),"槽位未读全不确认长名");
        var inter=Mark(team with{Review=team.Review! with{Names=new[]{"芬","安赛尔"}}},2700);
        check(session.Current("A",1,1,2700) is {Complete:false}&&!inter.Names.Contains(longName),"票据与本帧核实名单不合");
        var clash=Mark(team with{Names=labels.Append("凯尔希").ToArray()},2800);
        check(session.Current("A",1,1,2800) is {Complete:false}&&!clash.Names.Contains("凯尔希"),"同屏长短名不合并或放出短名");
        Mark(team,92000);check(session.Current("A",1,1,92000)==null,"不会回写超过 90 秒的编队");
        session.Clear();Mark(shortName,1);
        var small=new[]{"凯尔希","芬","安赛尔"};
        var abbreviated=Mark(new Hit("编队",small,true){Review=new(small,Array.Empty<string>(),Array.Empty<string>(),"",3,false)},1200);
        check(session.Current("A",1,1,1200) is {Complete:false}&&abbreviated.Names.SequenceEqual(small.Skip(1)),"无焦点短名不经编队走捷径");
        session.Clear();Mark(Offer(name),100);Mark(Accept(name) with{Names=new[]{"芬",name}},1500);
        check(session.Current("A",1,1,1510)==null,"到达多名不推断");
    }

    void CheckReceipts(Action<bool,string> check,Action<string,int,int> page,Action<string> tap){
        if(!testing||!example||target!=null)throw new InvalidOperationException("只允许隔离演示");
        CheckSelection(check);ReceiptCases(check);
        const string name="维什戴尔",full="凯尔希·思衡托";
        run.Done=false;run.Roster=new();run.Team=new();run.Elite=new();run.Steps=new();run.Lunch=null;
        run.Bag=new();run.HudStats=new(){{"希望","4/12"},{"行动力","3"}};run.Floor=3;run.GoldOverride=23;
        run.SamiScouts=null;run.Sarkaz=Catalog.Sarkaz?new():null;run.Garden=Catalog.Sui?new():null;
        Meal.AddMember(run,name,1);run.Team.Add(name);
        var origin=JsonSerializer.Serialize(run);
        MainRoute();OpenLunch(false);tap("参谋 · 招募");
        long serial=200;long tick=Environment.TickCount64-3500;
        Hit Observe(Hit shot)=>CheckReceipt(shot with{Mark=new(++serial,tick+=300)},false);
        Hit Offer(string n,string verb)=>new("招募列表",new[]{n},false){Selected=new(n,verb)};
        Hit Arrival(string n)=>new("获得或进阶",new[]{n},true);
        target=new WindowsList.Target(new IntPtr(7),0,"测试窗口");
        try{
            Observe(Offer(name,"进阶"));var seen=Observe(Arrival(name));
            var pending=CurrentReceipt;LunchRefresh(false);page("promotion",1366,768);
            check(pending is {Complete:true,Verb:"进阶"}&&!seen.Eligible&&LunchCard.From(run,seen,tick)==null&&
                origin==JsonSerializer.Serialize(run),"进阶只提名，不串到普通加入");
            tap("到达 · 确认");page("promoted",950,580);
            check(CurrentReceipt==null&&BG.Rank(run,name)==2&&BG.Members(run).SequenceEqual(new[]{name})&&
                run.Team.Count==1&&Meal.Hope(run)==4&&run.GoldOverride==23,"确认进阶人数不增加，不猜希望");
            Observe(Offer(full,"招募"));var truncated=Observe(Arrival("凯尔希"));
            LunchRefresh(false);page("waiting",1152,680);
            check(CurrentReceipt is {Complete:false}&&truncated.Names.Length==0&&!BG.Members(run).Contains("凯尔希"),
                "截断到达先待核");
            string[] m={full,name};
            Observe(new Hit("编队",m,true){Review=new(m,Array.Empty<string>(),Array.Empty<string>(),"",2,false)});
            tap("参谋 · 本局设置");page("corrected",1366,768);
            check(CurrentReceipt is {Complete:true,Name:full}&&BG.Members(run).Length==1,"后续编队消歧后只供核对");
            tap("到达 · 确认");
            check(BG.Members(run).Length==2&&!BG.Members(run).Contains("凯尔希")&&BG.Members(run).Contains(full)&&BG.Rank(run,full)==-1&&
                run.Team.SequenceEqual(new[]{name})&&Meal.Hope(run)==4,"只核对长名，不分配技能、资格和价格");
            Observe(Offer("芬","招募"));Observe(Arrival("芬"));LunchRefresh(false);
            var before=JsonSerializer.Serialize(run);
            tap("到达 · 忽略");check(before==JsonSerializer.Serialize(run)&&CurrentReceipt==null,"忽略无档案变化");
            var temp=new Tx.Note(name,"进阶","",1,true);
            check(!CanRecord(run,temp)&&!CanRecord(run,temp with{Verb="招募"}),"不重复进阶或招募");
        }finally{target=null;ForgetFormation();}
    }
}
