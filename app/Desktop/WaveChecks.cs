// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Job=Tide.LunchCoach.Challenge;
using Phase=Tide.LunchCoach.Standby;
namespace Tide;
public sealed partial class Shell
{
    void CheckWaves(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap,Func<string,bool> has)
    {
        if(!testing||!example)throw new InvalidOperationException();
        const string key="关键波 · ";
        int theme=Meal.Theme;
        string target=theme switch{6=>"ro6_b_6",5=>"ro5_b_7",4=>"ro4_b_8",_=>"ro3_b_5_b"};
        void Set(params string[] team){
            run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
            run.Ending=null;run.SamiScouts=null;run.CoachPrice=0;run.BossGoal="";run.StageId="";run.CoachTicket="";
            run.Garden=Catalog.Sui?new():null;run.Sarkaz=Catalog.Sarkaz?new():null;
            run.GoldOverride=18;run.Difficulty=15;run.Floor=3;
            Meal.Balance(run,"目标生命值","8/10");Meal.Balance(run,"希望","7/15");
            if(Meal.Black)Meal.Balance(run,"行动力","4");
            foreach(var n in team){Meal.AddMember(run,n,1);run.Team.Add(n);}
            var prefs=Meal.Edit(run);prefs.ReserveHope=3;prefs.Capacity=9;prefs.Target=theme==5?"ro5_n_1_1":target;
            lunchKind=Meal.Voucher.Normal;
        }
        void Fix(string n,int slot,int grade=2){
            if(grade==2)Meal.AddMember(run,n,2);
            ok(Meal.FixSkill(run,Meal.Target(run),n,slot),"已固定本关 "+n+" "+slot);
        }
        Meal.WatchBoard Board(string ticket=""){
            var f=Meal.Diagnose(run,Meal.Target(run));
            return Meal.ContactRoster(run,f,Meal.Compare(run,f,ticket,lunchKind),new(),lunchKind,true);
        }
        string ordinary="ro"+theme+"_n_1_1";
        Meal.WaveInput Setup(Job job)=>new(){Job=job,Cash=99,Places=1,Lead=60};
        var a=Setup(Job.Block);
        string stage=ordinary;
        Set("米格鲁");var x=Board();
        Meal.WaveVerdict Solve()=>Meal.PlayWave(stage,x,a);
        string Trace(){
            var t=Solve();
            return t.Stop+" + "+t.First?.Line+" / "+t.Near?.Line+" "+t.Near?.Missing+" "+t.Near?.Blocked+" "+string.Join(" ",t.Questions);
        }
        int found=0,lanes=0;
        foreach(var s in Catalog.Stages){
            var rows=Meal.Directions(s.id);var steps=Meal.Breaks(s.id);
            if(rows.Count>0)found++;
            lanes+=rows.Count;
            ok(steps.Length>0&&rows.Count<=7&&rows.Count<=3+Math.Max(1,rows.Select(w=>w.Enemy).Distinct().Count())&&rows.Distinct().Count()==rows.Count&&rows.All(p=>p.Wave>0&&p.Route>=0&&p.From!=p.To&&Meal.PathCue(s.id,p)!=""),"配置指向本关 "+s.id);
        }
        var expected=theme switch{6=>(122,250),5=>(156,340),4=>(116,232),_=>(99,193)};
        ok((found,lanes)==expected,"非随机主波摘录 "+found+"/"+lanes);
        ok(Meal.Directions("unknown").Count==0,"无来路不给坐标");
        Set("蛇屠箱","米格鲁");Fix("蛇屠箱",2,1);x=Board();
        a.Need=4;a.Lead=39;a.Span=20;
        ok(Solve().First==null,"两人不拼四挡 "+Trace());
        a.Lead=40;ok(Solve().First is {Card.Name:"蛇屠箱",Free:4,Span:30,Wait:40},"技能窗口边界 "+Trace());
        a.Span=31;ok(Solve().First==null,"临时挡不覆盖长线");
        a.Span=null;ok(Solve().First==null,"临时挡缺维持条件");
        a.Need=3;a.Lead=0;ok(Solve().First is {Wait:0,Span:null},"基础挡无需开技 "+Trace());
        a.Places=0;ok(Solve().First==null,"有钱无位置");a.Places=1;
        Set("蛇屠箱");Fix("蛇屠箱",1,1);x=Board();a.Need=4;a.Span=10;a.Lead=50;
        ok(Solve().First==null,"不偷换锁定一技能");
        Set("余","安赛尔");Fix("余",2);x=Board();
        a.Lead=14;ok(Solve().First==null,"七级差一秒");
        a.Edit("余").Master=true;a.Lead=6;
        ok(Solve().First is {Card.Name:"余",Wait:6}&&Solve().First!.Caution.Contains("占位"),"专三二技能提示占位 "+Trace());
        a.Lead=5;ok(Solve().First==null,"专三差一秒");
        a=Setup(Job.Block);a.Live=true;a.Need=4;a.Span=8;a.Lead=3;a.Places=0;a.Cash=0;
        ok(Solve().First==null,"现场未点亮手牌不推人");
        a.Shift("余",Phase.OnSite);var c=a.Edit("余");c.Free=3;c.Last=11;
        ok(Solve().First==null,"已开技的余挡不重加技能");
        c.Free=4;c.Last=10;ok(Solve().First==null,"临时余挡接敌后只剩七秒");
        c.Last=11;ok(Solve().First is {Fee:0,Free:4},"站场不重扣费用和位置 "+Trace());
        c.Free=0;ok(Solve().First==null,"当前已满");
        a.Shift("余",Phase.InHand);ok(a.Edit("余").Free==null&&Solve().First==null,"换状态清旧挡数");
        Set("维什戴尔","黑键","安赛尔");Fix("维什戴尔",3);Fix("黑键",3);x=Board();
        a=Setup(Job.Burst);a.Lead=14;
        ok(Solve().First is {Card.Name:"黑键",Wait:14}&&Solve().First!.Caution.Contains("领袖"),"黑键三只打精英领袖 "+Trace());
        a.Lead=13;ok(Solve().First==null,"七级黑键还差一秒");
        a.Edit("黑键").Master=true;a.Lead=10;ok(Solve().First is {Wait:10},"精二专三 "+Trace());
        a=Setup(Job.Burst);a.Live=true;a.Lead=49;
        a.Shift("维什戴尔",Phase.Returning);c=a.Edit("维什戴尔");c.Price=39;
        ok(Solve().First==null,"缺实际回场");
        c.Cool=27;ok(Solve().First==null&&Solve().Near?.Blocked.Contains("晚 1")==true,"有九十九费也赶不上 "+Trace());
        a.Lead=50;ok(Solve().First is {Wait:50,Fee:39},"回场再首动");
        a.Cash=38;ok(Solve().First==null,"换区实价差一");
        a.Cash=99;c.Price=null;ok(Solve().First==null,"不能回退到首放费用");
        c.Price=39;stage="ro4_b_8";
        ok(Solve().First==null,"封印状态不明");c.Unseal=1;
        ok(Solve().First==null,"解封也占时间");a.Lead=51;
        ok(Solve().First is {Wait:51},"计入解封 "+Trace());
        c.Unseal=0;a.Shift("黑键",Phase.OnSite);var d=a.Edit("黑键");d.Unseal=0;d.Ready=6;
        ok(Solve().First is {Wait:6,Fee:0}&&Solve().Second?.Card.Name=="维什戴尔","先用现场人手 "+Trace());
        a.Shift("黑键",Phase.Out);ok(Solve().First?.Card.Name=="维什戴尔","排除当前不可用");
        stage=ordinary;
        Set("电弧");Fix("电弧",2,1);x=Board();a=Setup(Job.Air);a.Live=true;
        a.Shift("电弧",Phase.InHand);a.Edit("电弧").Price=13;a.Cash=12;
        ok(Solve().First==null,"对空也按本战部署费");
        a.Cash=13;
        ok(Solve().First is {Fee:13,Card.Name:"电弧"} pick&&pick.Caution.Contains("赛柯")&&
           Solve().Second==null,"本体对空，二技能召唤物不占下一路 "+Trace());
        a.Places=0;ok(Solve().First==null,"没有本体位置");
        a.Shift("电弧",Phase.OnSite);a.Cash=0;
        ok(Solve().First is {Fee:0}&&Solve().Second==null,"在场只看本体");
        a.Job=Job.Block;ok(Solve().First==null,"没有给召唤物虚设阻挡");
        Set("米格鲁","安赛尔");a=Setup(Job.Air);x=Board("克洛丝=0 月见夜=0");
        ok(Solve().First is {Card.Price:0}&&Solve().Second?.Card.Id!=Solve().First?.Card.Id,"实价券补位 "+Trace());
        ok(Meal.PlayWave(stage,x,a,false).First==null,"沿途保护不推新人");
        a.Live=true;ok(Solve().First==null,"券面不能进战斗");a.Live=false;
        x=Board("克洛丝");ok(Solve().First==null,"待核价格");
        x=Board("能天使=6");ok(Solve().First==null,"预留优先");
        Meal.Edit(run).Capacity=2;x=Board("克洛丝=0");a.Replace="安赛尔";
        ok(Solve().First==null,"不丢唯一续航");
        a.Replace="";a.Room=true;ok(Solve().First==null,"明确满编不可跳过");
        if(Catalog.Sami){
            Set("酒神","安赛尔","米格鲁");stage=target;Fix("酒神",2,1);x=Board();
            a=Setup(Job.Lure);a.Cash=20;a.Lead=30;
            ok(Solve().First==null,"本体首费外还要留猫费 "+Trace());
            a.Cash=21;ok(Solve().First is {Wait:30,Fee:21},"精一七级诱导 "+Trace());
            a.Lead=29;ok(Solve().First==null,"预热不足");
            a.Live=true;a.Cash=5;a.Places=0;a.Shift("酒神",Phase.OnSite);
            c=a.Edit("酒神");c.Ready=0;ok(Solve().First==null,"实战必须核猫");
            c.Token=25;a.Lead=24;ok(Solve().First==null,"猫未好");
            a.Lead=25;ok(Solve().First is {Wait:25,Fee:5},"本体在场只留猫费 "+Trace());
            stage=ordinary;ok(Solve().First==null,"不同关不挪用");
            ok(Meal.Directions("ro3_b_5").Any(q=>q.Route==12&&q.From=="H2")&&
                Meal.Directions(target).Any(q=>q.Route==5&&q.From=="G12"),"变体反向");
        }
        Set("米格鲁","安赛尔","余","维什戴尔","酒神","克洛丝");Fix("余",2);Fix("维什戴尔",3);Fix("酒神",2,1);
        if(Catalog.Sui){
            Meal.Edit(run).Target=target;
            ok(Board().Cards.Length==0,"末狩不得借用画外干员");
            foreach(var name in run.Team)run.Garden!.InScroll.Add(name);
            ok(Board("月见夜=0").Cards.All(q=>q.Name!="月见夜"),"末狩本券新人须另入卷");
            Fix("余",2);Fix("维什戴尔",3);Fix("酒神",2,1);
        }
        string Read(string name)=>EvidenceText(key+name);
        void Click(string s)=>tap(key+s);
        void Fill(string name,string value,string more=""){
            Click(more+name);foreach(var t in value)Click(more+"键 "+t);Click(more+"键 完成");
        }
        MainRoute();tap("本局参谋");tap("参谋 · 打法");
        page("entry",1080,650);
        var before=JsonSerializer.Serialize(run);
        string snapshot=before;
        Click("打开");ok(Read("战术")!="","目标关可复核实际阵容 "+Read("暂停"));
        Click("来路");ok(Read("路线0").Contains("第 "),"路线编号与配置");page("map",1280,720);
        void CheckSketch(int i){
            Click("选路"+i);
            var shown=ThemeElements<StackPanel>((FrameworkElement)Content).Single(p=>p.Uid.StartsWith("来路图 · ",StringComparison.Ordinal));
            ok(Read("路线"+i).EndsWith(" R"+shown.Uid.Split(' ')[^1]),"选路图、起终点与文字编号同步 "+i);
        }
        CheckSketch(0);
        if(has(key+"选路1")){CheckSketch(1);page("selected",1120,665);}
        ok(before==JsonSerializer.Serialize(run),"点击来路不改编队或招募状态");Click("来路");
        int spot=theme switch{6=>2,5=>1,4=>1,_=>1};Click("节点"+spot);
        Fill("可用费","40");Fill("空部署位","1");Fill("可用秒数","35");
        if(theme==4){Click("看维什戴尔");Fill("解封秒数","2","牌 ");}
        if(theme is 5 or 6)Fill("需撑秒数","12");
        string actor=theme switch{4=>"维什戴尔",3=>"酒神",_=>"余"};
        ok(Read("首选").Contains(actor),"目标岗位  "+Read("首选")+Read("提醒")+Read("差距"));
        page("target",1160,680);
        Click("实战");ok(Read("首选")=="","不得复用战前时限和预测");
        Click("爆发");Fill("可用费","99");Fill("空部署位","1");Fill("可用秒数","49");
        Click("看维什戴尔");Click("冷却");Fill("牌面费用","39","牌 ");Fill("回场秒数","27","牌 ");
        if(theme==4)Fill("解封秒数","0","牌 ");
        ok(Read("差距").Contains("晚 1")&&Read("首选")=="","回场和技力分段 "+Read("差距"));
        page("later",1366,768);
        Click("专三");ok(Read("首选").Contains("维什戴尔")&&Read("首选").Contains("37 秒"),"专三后可接 "+Read("首选"));
        Click("重填");ok(Read("首选")==""&&!has(key+"回场秒数"),"换区清空");
        Click("返回");ok(JsonSerializer.Serialize(run)==snapshot,"打法试算不写记录");
        tap("参谋 · 招募");lunchQuote="月见夜=0 梅=2";LunchRefresh(false);
        before=JsonSerializer.Serialize(run);
        page("offers",1080,650);
        ok(has(key+"打开")&&has("接敌 · 打开"),"招募两个试算均可用");
        Click("打开");Click("对空");Fill("可用费","18");Fill("空部署位","1");
        if(theme==4){Click("看克洛丝");Fill("解封秒数","0","牌 ");}
        ok(Read("首选").Contains("克洛丝"),"编队先于券  "+Read("首选")+Read("差距"));
        Click("返回");ok(before==JsonSerializer.Serialize(run),"不消费券和希望");
        tap("参谋 · 返回地图");Demo();tap("本局参谋");tap("参谋 · 招募");
        lunchQuote="梅=2";LunchRefresh(true);Click("打开");Click("来路");
        ok(Read("路线0")!="","浮栏同一条路线");page("overlay",1366,768);
        Click("返回");
        tap("参谋 · 返回地图");
        Set("米格鲁","安赛尔","维什戴尔","克洛丝");
        Fix("维什戴尔",3);
        string multi=theme switch{6=>"ro6_b_4_b",5=>"ro5_b_2",4=>"ro4_n_5_4",_=>"ro3_b_7"};
        string[] wanted=theme switch{
            6=>new[]{"卡德霍","C3 → D7","C11 → D7","G7 → D7"},
            5=>new[]{"玉双剑","炭长矛","枣大刀"},
            4=>new[]{"腐败骑士","凋零骑士"},
            _=>new[]{"哈兰杜汗","路加萨尔古斯"}
        };
        Meal.Edit(run).Target=multi;
        MainRoute();tap("本局参谋");tap("参谋 · 打法");Click("打开");
        Click("来路");string listed=string.Join(" / ",Enumerable.Range(0,Meal.Directions(multi).Count).Select(i=>Read("路线"+i)));
        ok(wanted.All(n=>listed.Contains(n)),"各路同列 "+listed);
        CheckSketch(1);page("second-route",1120,655);
        Click("节点1");ok(Read("战术").Contains(theme switch{6=>"C11",5=>"枣大刀",4=>"凋零骑士",_=>"征服"}),"切换来路战术 "+Read("战术"));
        page("allies",1280,720);
        Click("返回");tap("参谋 · 返回地图");
        if(theme==6){
            foreach(string route in new[]{"ro6_n_7_2","ro6_e_7_2"}){
                bool urgent=route=="ro6_e_7_2";
                Meal.Edit(run).Target=route;MainRoute();tap("本局参谋");tap("参谋 · 打法");
                var previous=JsonSerializer.Serialize(run);
                Click("打开");
                var cues=Meal.Breaks(route);
                ok(cues.Length==4&&cues[0].Job==Job.Air&&cues[1].Job==Job.Air&&cues[2].Job==Job.Block&&cues[2].Block==4&&cues[3].Job==Job.Burst,"不解之缘 · 核对空、四挡和爆发 "+route);
                ok(Read("战术").Contains("H13")&&Read("战术").Contains("战场深视炮手")==urgent,"不解之缘 · 掩体和炮手分难度 "+route);
                Click("节点1");ok(Read("战术").Contains("两名乘客")&&Read("战术").Contains("G11"),"不解之缘 · 别漏校车乘客 "+route);
                Click("节点2");ok(Read("战术").Contains("单人")&&Read("战术").Contains("G10")&&Read("装置")=="","不解之缘 · 不串用活木试算 "+route);
                Click("节点3");ok(Read("战术").Contains("B12")&&Read("战术").Contains("上尉"),"不解之缘 · 留一轮爆发 "+route);
                Click("返回");ok(previous==JsonSerializer.Serialize(run),"不解之缘 · 不改本局 "+route);
                tap("参谋 · 返回地图");
            }
            const string wood="ro6_t_7";
            ok(Meal.VaultMargin("ro6_t_2",70,20)=="","活木 · 不套用到其他关");
            ok(Meal.VaultMargin(wood,49,0).Contains("还差 1 点部署费"),"活木 · 不靠未确认透支开装置");
            ok(Meal.VaultMargin(wood,50,null).Contains("余 0 费")&&Meal.VaultMargin(wood,50,null).Contains("待核"),"活木 · 刚够装置也要核对守线");
            ok(Meal.VaultMargin(wood,66,17).Contains("还差 1 费"),"活木 · 先留费再看能否开");
            ok(Meal.VaultMargin(wood,66,16).Contains("余 0 费"),"活木 · 临界相等");
            ok(Meal.VaultMargin(wood,66,14).Contains("余 2 费"),"活木 · 另算现场回费");
            ok(Meal.VaultMargin(wood,-1,0).Contains("先填")&&Meal.VaultMargin(wood,1000,0).Contains("先填"),"活木 · 越界不投入试算");
            Meal.Edit(run).Target=wood;MainRoute();tap("本局参谋");tap("参谋 · 打法");
            var safe=JsonSerializer.Serialize(run);
            Click("打开");
            ok(Read("战术").Contains("保险柜")&&Read("装置")=="","活木 · 先核关卡");
            Click("节点1");ok(Read("战术").Contains("拾取")&&Read("装置")=="","活木 · 破柜后要落地");
            Click("节点2");ok(Read("战术").Contains("战后得 1 个零件")&&Read("装置").Contains("先填"),"活木 · 单次核价");
            Click("实战");Fill("可用费","49");
            ok(Read("装置").Contains("还差 1 点部署费"),"活木 · 缺费不能开");
            Click("重填");Fill("可用费","66");
            ok(Read("装置").Contains("余 16 费")&&Read("装置").Contains("待核"),"活木 · 无首选不承诺守线");
            Click("节点0");ok(Read("装置")=="","活木 · 切阶段收起");
            Click("节点2");ok(Read("装置").Contains("先填"),"活木 · 切回重填");
            Click("返回");ok(safe==JsonSerializer.Serialize(run),"活木 · 试算不改钱和背包");
            tap("参谋 · 返回地图");
        }
        if(theme==4){
            Meal.Edit(run).Target="ro4_b_7";
            Fix("维什戴尔",3);
            MainRoute();tap("本局参谋");tap("参谋 · 招募");lunchQuote="黑键=1";LunchRefresh(false);
            before=JsonSerializer.Serialize(run);
            Click("打开");Click("节点2");
            Fill("可用费","99");Fill("空部署位","6");Fill("可用秒数","30");
            ok(Read("首选").Contains("维什戴尔"),"转场前先试排 "+Read("提醒"));
            Click("节点3");
            ok(Read("莲座")!=""&&Read("首选")==""&&!has(key+"战前")&&!has(key+"看黑键"),"决战不借旧牌、改带与新招");
            Fill("可用费","99");Fill("空部署位","6");Fill("可用秒数","23");
            Click("看维什戴尔");ok(!has(key+"待放")&&!has(key+"冷却")&&Read("首选")=="","莲座未送达");
            Click("送达");Click("待放");ok(Read("首选")=="","决战手牌不能沿用牌价");
            Fill("牌面费用","39","牌 ");
            ok(Read("首选").Contains("维什戴尔")&&Read("首选余量").Contains("60 费"),"按决战当前价格重算 "+Read("首选"));
            page("lotus",1160,680);
            Click("冷却");Fill("牌面费用","39","牌 ");Fill("回场秒数","1","牌 ");
            ok(Read("首选")==""&&Read("差距").Contains("晚 1"),"后续退场不永久免冷却");
            Click("送达");ok(!has(key+"冷却")&&Read("首选")==""&&Read("差距")=="","撤回送达清干员状态");
            Click("送达");Click("在场");Fill("待开秒数","0","牌 ");ok(Read("首选")!="","在场就绪");
            Click("重填");Click("看维什戴尔");ok(Read("首选")==""&&!has(key+"待放"),"换区清除送达");
            Click("节点2");ok(has(key+"战前")&&!has(key+"送达"),"前区仍可重新试排");Click("返回");
            ok(before==JsonSerializer.Serialize(run),"莲座复核不写档");
            tap("参谋 · 返回地图");
        }
        OpenHome();
    }
}
