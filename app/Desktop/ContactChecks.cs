// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using WP=Tide.LunchCoach.WatchPost;
namespace Tide;
public sealed partial class Shell
{
    void CheckContact(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap,Func<string,bool> has)
    {
        if(!testing||!example)throw new InvalidOperationException();
        const string key="接敌 · ";
        void Set(params string[] team){
            run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
            run.Ending=null;run.SamiScouts=null;run.CoachPrice=0;run.BossGoal="";run.StageId="";run.CoachTicket="";
            run.Garden=Catalog.Sui?new():null;run.Sarkaz=Catalog.Sarkaz?new():null;
            run.GoldOverride=17;run.Difficulty=15;run.Floor=3;
            Meal.Balance(run,"目标生命值","8/10");Meal.Balance(run,"希望","7/15");
            if(Meal.Black)Meal.Balance(run,"行动力","4");
            foreach(var n in team){Meal.AddMember(run,n,1);run.Team.Add(n);}
            var prefs=Meal.Edit(run);prefs.ReserveHope=3;prefs.Capacity=6;prefs.Target="";
            lunchKind=Meal.Voucher.Normal;
        }
        string Main="玫兰莎=0 月见夜=0 拉普兰德=4";
        string ticket=Main;
        Meal.WatchBoard Board(HopeBudget.Aim aim=default){
            var f=Meal.Diagnose(run,Meal.Target(run));
            var s=Meal.Compare(run,f,ticket,lunchKind);
            return Meal.ContactRoster(run,f,s,aim,lunchKind);
        }
        string Trace(Meal.WatchBoard b,Meal.WatchRead v)=>v.Check+" / "+v.Lead?.Pair+" / "+string.Join(",",b.Cards.Select(c=>c.Name+"-"+c.Move.Slot+"-"+c.FirstDP))+" / "+string.Join(",",v.Issues);
        var a=new Meal.WatchInputs{Initial=18,Total=35,Slots=2};
        Set("米格鲁");var x=Board();var read=x.Solve(a);
        ok(read.Lead is {Who:"月见夜",First:18,Total:34}&&read.Lead.Two.Name=="月见夜","同券已有前排 "+Trace(x,read));
        Set("克洛丝");x=Board();read=x.Solve(a);
        ok(read.Lead is {Who:"玫兰莎",First:15,Total:26}&&read.Lead.Two.Name=="克洛丝","同券已有对空 "+Trace(x,read));
        ok(read.Alternate?.Who=="月见夜","第二张不同的备选");
        Set("米格鲁","克洛丝");x=Board();read=x.Solve(a);
        ok(read.Lead is {Join:null,Total:29},"先用已编队 "+Trace(x,read));
        a.Slots=1;ok(x.Solve(a).Lead==null,"一格不当两格");a.Slots=2;
        a.Initial=19;a.Total=18;ok(x.Solve(a).Lead==null,"冲突预算");a.Initial=17;a.Total=35;
        ok(x.Solve(a).Lead?.Who=="玫兰莎","有费差才补位 "+Trace(x,x.Solve(a)));
        a.Prices["米格鲁"]=15;
        ok(x.Solve(a).Lead is {Join:null,First:15},"覆盖实际首放");
        a.When["米格鲁"]=Meal.Arrival.Unavailable;
        ok(x.Solve(a).Lead?.Who=="玫兰莎","冷却不冒充可用");
        a.When.Clear();a.Prices.Clear();a.Initial=18;
        Set("米格鲁");Meal.AddMember(run,"克洛丝",1);
        x=Board();ok(x.Solve(a).Lead?.Join?.Pool==Meal.Supply.Bench,"有替补先上替补 "+Trace(x,x.Solve(a)));
        Meal.MarkDuty(run,"克洛丝",Meal.Duty.Blocked);
        x=Board();ok(x.Solve(a).Lead?.Who=="月见夜"&&!x.Cards.Any(q=>q.Name=="克洛丝"),"本战受限");
        ticket="拉普兰德=4";a.Total=40;
        ok(Board().Solve(a).Lead?.Who=="拉普兰德","留三刚好够用");
        ok(Board(new(HopeBudget.Horizon.Separate,1)).Solve(a).Lead==null,"额外留一就不够");
        Meal.Edit(run).ReserveHope=4;
        ok(Board().Solve(a).Lead==null,"硬预留");Meal.Edit(run).ReserveHope=3;
        Meal.Edit(run).Capacity=1;ok(Board().Solve(a).Lead==null,"编队已满不等于有出场位");
        a.Spare=true;ok(Board().Solve(a).Lead==null,"不允许越过明确上限");
        Meal.Edit(run).Capacity=0;ok(Board().Solve(a).Lead!=null,"手动确认余位");a.Spare=false;
        ok(Board().Solve(a).Lead==null,"未确认上限");
        Set("米格鲁");ticket="月见夜";
        ok(Board().Solve(a).Lead==null,"未知实价");
        ticket="月见夜=0";a.First=WP.Air;a.Second=WP.Air;
        ok(Board().Solve(a).Lead==null,"只有一位对空不能包两路");
        Set("米格鲁","克洛丝");a.When["克洛丝"]=Meal.Arrival.Later;
        ok(Board().Solve(a).Lead==null,"再部署另填费用");a.Prices["克洛丝"]=24;
        read=Board().Solve(a);ok(read.Lead is {First:16,Total:40}&&read.Lead.Two.Name=="克洛丝","后手按手填价格 "+Trace(Board(),read));
        a.Total=39;ok(Board().Solve(a).Blocked?.Missing==1,"后手差一");
        a.Total=40;a.Second=WP.Heal;a.First=WP.Front;a.When.Clear();a.Prices.Clear();
        Set("米格鲁","安赛尔");ticket="赫默=3";Meal.Edit(run).Capacity=2;a.Replace="安赛尔";
        a.Second=WP.Air;ticket="克洛丝=0";
        x=Board();ok(x.Solve(a).Lead==null&&x.Solve(a).Issues.Any(q=>q.Contains("削弱")),"保护唯一医疗 "+Trace(x,x.Solve(a)));
        Set("米格鲁","安赛尔","苏苏洛");Meal.Edit(run).Capacity=3;
        x=Board();ok(x.Solve(a).Lead?.Who=="克洛丝","允许有替补的换位 "+Trace(x,x.Solve(a)));
        Meal.FixSkill(run,Meal.Target(run),"安赛尔",1);
        ok(Board().Solve(a).Lead==null,"指定技能保护");
        Set("米格鲁","圣聆初雪");Meal.AddMember(run,"圣聆初雪",2);
        ok(Meal.FixSkill(run,Meal.Target(run),"圣聆初雪",3),"锁定实际技能");
        a.Replace="";a.Second=WP.Burst;a.Total=50;a.Lead=17;
        x=Board();ok(x.Solve(a).Blocked?.Seconds==1&&x.Solve(a).Lead==null,"圣聆初雪七级首动前一秒 "+Trace(x,x.Solve(a)));
        a.Lead=18;ok(x.Solve(a).Lead?.Wait==18,"满十八秒只说明常规资源达到");
        a.Lead=null;ok(x.Solve(a).Lead==null,"未填可蓄力时间");
        Set("玛恩纳");ticket="克洛丝=0";a.Second=WP.Air;ok(Board().Solve(a).Lead==null,"玛恩纳不按落地常态挡");
        Set("米格鲁");ticket="+伊内丝=6";a.Second=WP.Reveal;Meal.Edit(run).ReserveHope=1;
        x=Board();ok(x.Solve(a).Lead?.Who=="伊内丝","精二反隐，留影哨另核 "+Trace(x,x.Solve(a)));
        ticket="伊内丝=6";ok(Board().Solve(a).Lead==null,"精一不能借精二反隐");
        Set("米格鲁","新约能天使");ticket="末药=2";a.Second=WP.Air;
        x=Board();read=x.Solve(a);
        ok(read.Lead?.Two.Note.Contains("失血")==true,"怪杰开局能对空，提醒失血 "+Trace(x,read));
        a.Replace="未录";ok(x.Solve(a).Lead==null,"撤销过期换人");a.Replace="";
        Set("米格鲁","安赛尔");ticket="梅=2";a.Second=WP.Heal;
        Meal.MarkDuty(run,"安赛尔",Meal.Duty.Last);
        ok(Board().Solve(a).Lead?.Two.Note.Contains("离队")==true,"应急人手仅用于当前战斗");
        ok(Meal.FinishDuty(run,new Dictionary<string,bool>{{"安赛尔",true}}),"据实核对参战再结转");
        ok(Board().Solve(a).Lead==null,"离队人员不补位");
        Set("米格鲁","芬");ticket="玫兰莎=0";a.Second=WP.Air;
        x=Board();ok(x.Solve(a).Lead==null&&x.Solve(a).Issues.Any(q=>q.Contains("缺对空")),"指出具体缺口");
        Set("米格鲁","克洛丝");ticket="玫兰莎=0";a.When["克洛丝"]=Meal.Arrival.Later;
        x=Board();ok(x.Solve(a).Lead==null&&x.Solve(a).Issues.Any(q=>q.Contains("牌价")),"冷却牌不沿用旧费");a.When.Clear();
        Set("米格鲁");ticket="拉普兰德=4";Meal.Edit(run).ReserveHope=4;
        x=Board();ok(x.Solve(a).Lead==null,"不动用未来资源");
        if(Meal.Black){
            Meal.Edit(run).ReserveHope=0;
            run.Bag.Add(new("指中狼","收藏品",id:"rogue_6_relic_assign_10"));
            ok(Board().Cards.Length==0,"指中狼尚未确认归属");
        }
        Set("米格鲁");ticket=Main;lunchQuote=ticket;
        MainRoute();tap("本局参谋");tap("参谋 · 招募");lunchQuote=ticket;LunchRefresh(false);
        page("entry",1160,680);
        string Before()=>JsonSerializer.Serialize(run);
        string book=Before();
        void Click(string s)=>tap(key+s);
        string Read(string label)=>EvidenceText(key+label);
        void Fill(string id,string number,string pad=""){
            Click(id);foreach(char c in number)Click(pad+"键 "+c);Click(pad+"键 完成");
        }
        ok(has(key+"打开"),"招募页有首波补位");Click("打开");
        page("setup",1080,650);
        ok(Read("预算口径").Contains("开场")&&Read("来源").Contains("同格兼顾"),"区分开场变费与单点兼岗");
        Fill("首张可用费","18");Fill("两人总预算","35");Fill("剩余部署位","2");
        ok(Read("结论").Contains("月见夜")&&Read("排法").Contains("34"),"实际首选 "+Read("结论")+Read("排法"));
        page("answer",1366,768);
        Click("再治疗");ok(Read("排法")=="","改需求重新核");Click("再对空");
        Click("手牌");ok(Read("牌价说明").Contains("重填"),"跨区牌价重新核对");Click("改价米格鲁");Fill("实价 米格鲁","12","实价 ");
        ok(Read("排法").Contains("28"),"底栏实价覆盖 "+Read("排法"));
        Click("米格鲁后手");ok(Read("排法")=="","后手不能顶第一手");Click("米格鲁首放");
        ok(Read("排法").Contains("34"),"换阶段清旧价格");
        Fill("实价 米格鲁","0","实价 ");
        ok(Read("排法").Contains("首张 0 费")&&Read("排法").Contains("合计 16 费"),"0费牌价不是未读 "+Read("排法"));
        Click("重填");ok(Read("排法").Contains("34")&&Read("结论").Contains("条件试排")&&!has(key+"牌价说明"),"重填清除预算和0费手牌");
        Click("返回");Click("打开");ok(Read("结论").Contains("条件试排"),"退出清假设");
        ok(Before()==book,"操作只读");
        Click("返回");
        string boss=Meal.Theme switch{3=>"ro3_b_5",4=>"ro4_b_7",5=>"ro5_b_4_b",_=>"ro6_b_6"};
        Meal.Edit(run).Target=boss;
        lunchQuote=Main;LunchRefresh(false);Click("打开");page("goal",1280,720);
        ok(Read("首领").Contains(Meal.CounterBook(boss,15)!.Tactic),"复用本关首领分工 "+Read("首领"));
        Click("返回");Meal.Edit(run).Target="";tap("参谋 · 返回地图");Demo();tap("本局参谋");tap("参谋 · 招募");
        lunchQuote=Main;LunchRefresh(true);Click("打开");page("overlay",1366,768);
        ok(Read("排法").Length>0,"Tab浮栏相同入口");Click("返回");tap("参谋 · 返回地图");OpenHome();
    }
}
