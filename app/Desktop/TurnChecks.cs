// SPDX-License-Identifier: AGPL-3.0-only
using System.Windows.Automation;
using TP=Tide.TurningPoint;
using Mode129=Tide.TurningPoint.Kind;
using Gate129=Tide.TurningPoint.State;

namespace Tide;
public sealed partial class Shell
{
    void CheckTurns(Action<bool,string> ok,Action<string,int,int> shot,Action<string> tap,Func<string,bool> has){
        if(!testing||!example)throw new InvalidOperationException();
        const string k=TurnKey;
        int theme=LunchCoach.Theme;
        var focusCase=theme switch{
            3=>("ro3_b_7",Mode129.Life,"30"),
            4=>("ro4_b_7",Mode129.Life,"转场"),
            5=>("ro5_b_5_b",Mode129.Deploy,"剩余位"),
            _=>("ro6_b_6",Mode129.Life,"下一批")
        };
        ok(TP.Focus(theme,focusCase.Item1,focusCase.Item2).Contains(focusCase.Item3),"本题关卡警示");
        ok(TP.Focus(theme,focusCase.Item1,Mode129.Shop)==""&&TP.Focus(theme,null,Mode129.Life)=="","缺关或切换比较项不混用");
        ok(TP.Focus(theme==3?4:3,focusCase.Item1,focusCase.Item2)=="","跨主题无异关提示");
        var sample=theme switch{6=>"2 2 1 1",5=>"5 5 0 0",4=>"4 0 2 1 50 30 3 0 0",_=>"1 1 1 0 1 1 0 1"};
        void Verify(Mode129 mode,string input,Gate129 state,string caption,bool confirmed=true){
            var result=TP.Evaluate(theme,mode,input.Split(' '),confirmed);
            ok(result.Status==state,"复盘 "+caption+" / "+result.Title+" "+result.Original+" | "+result.Alternative);
        }
        Verify(Mode129.Life,"3 2 1 1",Gate129.Both,"不能按事后死亡改判");
        Verify(Mode129.Life,"3 2 0 2",Gate129.Change,"双扣后留一不足后续");
        Verify(Mode129.Life,"2 2 1 0",Gate129.Change,"保留至少一点");
        Verify(Mode129.Life,"1 2 1 1",Gate129.Neither,"只有一命");
        Verify(Mode129.Life,"0 2 1 0",Gate129.Missing,"退回归零前");
        Verify(Mode129.Life,"5  0 1",Gate129.Missing,"计数走满不代表知道净损");
        Verify(Mode129.Life,"5 5 0 1",Gate129.Check,"实漏不能反推挽救",false);
        var wait=TP.Evaluate(theme,Mode129.Deploy,"10 11 0 5 1 0 0 0".Split(' '),true);
        ok(wait.Status==Gate129.Change&&wait.Alternative.Contains("空窗")&&wait.Advice.Contains("接敌时间")&&!wait.Advice.Contains("立即落地"),"暂等不能当作零费替补");
        Verify(Mode129.Shop,"5 5 0 2",Gate129.Change,"保留硬预留");
        Verify(Mode129.Deploy,"35 46 13 3 1 1 5.5 16.2",Gate129.Neither,"回转未好");
        Verify(Mode129.Deploy,"31 46 13 2 1 1 0 10.3",Gate129.Neither,"回转好了仍买不起");
        var price=TP.Evaluate(theme,Mode129.Deploy,"30 31 30 8 1 1 0 0".Split(' '),true);
        ok(price.Status==Gate129.Change&&price.Advice.Contains("标价")&&!price.Advice.Contains("回场中"),"临界价变化不甩锅冷却");
        Verify(Mode129.Life,"41 30 0 1",Gate129.Both,"合计口径只扣一次");
        Verify(Mode129.Life,"1 0 0 1",Gate129.Both,"净损口径不重复扣盾");
        var free=TP.Evaluate(theme,Mode129.Deploy,"0 0 0 0 1 0 0 0".Split(' '),true);
        ok(free.Status==Gate129.Change&&free.Original.Contains("位")&&!free.Original.Contains("不占位"),"零费实际占一位");
        Verify(Mode129.Deploy,"75 18 36 4 1 1 7 0",Gate129.Change,"贵的一手能上，便宜的一手还在回转");
        Verify(Mode129.Shop,"3 2 5 1",Gate129.Keep,"只算当时可花");
        Verify(Mode129.Hope,"7 6 2 2",Gate129.Check,"只有价格",false);
        Verify(Mode129.Hope,"7 6 2 2",Gate129.Change,"同券切换保希望");
        Verify(Mode129.Hope,"7 6 -1 2",Gate129.Missing,"拒绝凭空收入");
        Verify(Mode129.Skill,"2 2 1 1",Gate129.Change,"下一层未满不影响现有次数");
        Verify(Mode129.Timing,"2.65 2.7 2.6 0",Gate129.Change,"战斗秒");
        Verify(Mode129.Timing,"2.65 2.7 2.6 0.05",Gate129.Check,"压线复核");
        Verify(Mode129.Timing,"2.65 1 2.60 0.06",Gate129.Keep,"保留安全余量");
        Verify(Mode129.Deploy,"99 30 31 3 1 1 0 2.6",Gate129.Keep,"高费不代表可回场");
        Verify(Mode129.Deploy,"99 30 31 0 1 1 0 0",Gate129.Neither,"没位置");
        Verify(Mode129.Deploy,"99 30 31 0 1 0 0 0",Gate129.Change,"不占位的备选");
        Verify(Mode129.Deploy,"15 18 5 2 1 1 0 0",Gate129.Change,"满足部署费");
        Verify(Mode129.Route,sample,Gate129.Change,"本主题改路");
        if(theme==6){
            Verify(Mode129.Life,"14 12 13 1",Gate129.Both,"分批承受十二点仍可守住");
            Verify(Mode129.Life,"2 2 1 1",Gate129.Change,"最后两点撤回整批放漏");
        }
        if(theme==5)Verify(Mode129.Route,"2 5 0 1",Gate129.Change,"护盾不能付生命代价");
        if(theme==3){
            Verify(Mode129.Life,"18 30 0 1",Gate129.Change,"三十点净损失不能放");
            Verify(Mode129.Route,"0 1 0 0 1 1 1 1",Gate129.Change,"回补不能垫纵移");
            Verify(Mode129.Route,"6 0 1 6 0 0 1 1",Gate129.Both,"常规回补上限");
            Verify(Mode129.Route,"1 0 2 0 1 1 0 1",Gate129.Missing,"禁止多跳合并");
        }
        if(theme==4){
            Verify(Mode129.Route,"7 0 0 2 39 38 3 4 5",Gate129.Both,"混乱可过");
            Verify(Mode129.Route,"7 1 1 0 50 30 3 2 3",Gate129.Neither,"事件不能提前解阻滞");
            Verify(Mode129.Route,"7 1 1 0 48 30 3 2 3",Gate129.Both,"恰好阻滞点可过");
            Verify(Mode129.Route,"7 1 1 0 12 30 3 2 3",Gate129.Missing,"负荷冲突");
        }
        if(theme==5)Verify(Mode129.Route,"6 5 0 0",Gate129.Both,"生命支付留一");
        if(theme==6)Verify(Mode129.Route,"1 1 1 1",Gate129.Neither,"不跨层借行动");
        foreach(var mode in Enum.GetValues<Mode129>()){
            int size=TP.Describe(theme,mode).Fields.Length;
            for(int i=0;i<size;i++){
                var numbers=Enumerable.Repeat("1",size).ToArray();numbers[i]="";
                ok(TP.Evaluate(theme,mode,numbers,true).Status==Gate129.Missing,"空缺不默填 "+mode+" "+i);
            }
        }
        void Click(string label)=>tap(k+label);
        T Select<T>(string key) where T:DependencyObject{
            var root=(UIElement)Content;
            root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();
            return ThemeElements<T>(page).FirstOrDefault(w=>AutomationProperties.GetName(w)==k+key)
                ??throw new InvalidOperationException("找不到 "+key);
        }
        TurnDesk Book()=>turns??throw new InvalidOperationException("复盘未打开");
        void Set(Mode129 mode,string input,string a,string b){
            if(Book().Mode!=mode)Click("比较 "+mode);
            var labels=TP.Describe(theme,mode).Fields;var parts=input.Split(' ');
            Select<TextBox>("原案").Text=a;Select<TextBox>("备选").Text=b;
            for(int j=0;j<labels.Length;j++)Select<TextBox>(labels[j]).Text=parts[j];
            ok(!Book().Draft.Confirm,"改字后重新确认");
            Select<CheckBox>("条件").IsChecked=true;
            Click("加入");
        }
        old=null;storyRunId=run.Id;gardenHistory=run.Id;gardenRecap=recStats=false;
        var at=new DateTime(2026,1,1,18,0,0);
        run.Steps.Clear();
        for(int j=0;j<14;j++)run.Steps.Add(new(at.AddSeconds((j==0?3:j)*53),j switch{
            0=>"抵达岔路，核对资源",9=>"途经诡意行商",13=>"进入下一战",_=>"沿途记录   ·   "+(j+1)
        },Math.Min(5,j/3+1),j==13?focusCase.Item1:""));
        string Before()=>System.Text.Json.JsonSerializer.Serialize(run);
        string prior=Before();
        Nav(4);shot("turn-entry",1200,720);
        Click("打开");ok(Book().Position==13,"打开所选局");
        if(Book().Mode!=focusCase.Item2)Click("比较 "+focusCase.Item2);
        shot("turn-focus",1200,720);
        ok(ThemeElements<TextBlock>(page).Any(t=>t.Text.Contains(TP.Focus(theme,focusCase.Item1,focusCase.Item2))),"指定关卡提示出现在复盘正文");
        Click("标注 失败");
        Set(Mode129.Life,"3 2 1 2","放走高扣血敌人","优先拦截");
        ok(Book().First?.Index==13,"锁定较晚的改选");
        Click("上页");ok(Book().Position==9,"按序号翻页");
        Set(Mode129.Shop,"10 8 3 5","两件都买","只补治疗");
        ok(Book().First?.Index==9,"更早的机会覆盖较晚改选");
        Click("最初");Click("比较 Chance");Click("加入");
        Click("#02");Click("比较 Vision");Click("加入");
        ok(Book().First?.Index==9&&Book().Checked().Count()==4,"随机和误读分开");
        Click("回到最早");ok(Book().Position==9&&Book().Mode==Mode129.Shop,"定位已核条件");
        Select<TextBox>("改后总价").Text="7";
        ok(!Book().Draft.Confirm,"编辑撤回确认");
        Click("加入");ok(Book().First?.Index==13&&Book().Draft.Held?.Result.Status==Gate129.Check,"改价不沿用确认");
        Click("最初");
        Set(Mode129.Route,sample,theme switch{6=>"绕路追节点",5=>"先付生命",4=>"直接进点",_=>"纵移再进树篱"},
            theme switch{6=>"先走短路",5=>"保住目标生命",4=>"先花构想解阻滞",_=>"确认途中回补"});
        ok(Book().First?.Index==0,"按记录顺序比较，不按系统时间或战果");
        foreach(string outcome in new[]{"重开","险胜"}){Click("标注 "+outcome);ok(Book().Outcome==outcome&&Book().First?.Index==0,"结果不倒推 "+outcome);}
        shot("turn-route",1366,768);
        shot("turn-compact",1120,680);
        Click("移除");ok(Book().First?.Index==13,"移除后重排");
        Set(Mode129.Deploy,"99 31 30 3 1 1 2.6 0","等回场","临时接线");
        ok(Book().First?.Mode==Mode129.Deploy,"空位与回场分开");
        shot("turn-deploy",1440,880);
        Click("比较 Timing");Click("比较 Skill");Click("比较 Hope");
        Click("返回");ok(turns==null&&has(k+"打开")&&prior==Before(),"仅试算不落盘");
        Click("打开");ok(!Book().Checked().Any(),"返回后清空");
        Nav(1);ok(turns==null,"跨页清空");
        var archive=new Run{Id=run.Id+400,Done=true,Cleared=false};
        var previous=new TurnDesk(archive,run);
        ok(previous.Steps.Length==0&&previous.Number==archive.Id&&previous.Outcome=="未定","未通关不推断重开与否");
        turns=previous;Nav(4);shot("turn-empty",1200,720);
        ok(Book().Number==archive.Id,"档案分离");
        Click("返回");
        turns=new(run,archive);Nav(4);
        ok(turns==null,"局次变化失效");
        var b1=new Board{gold=5,savedGold=15,floor=3};
        var s1=new Step(at,"",3,"",b1);
        ok(TP.AtStep(theme,s1).Contains("锭数不一致"),"来源冲突");
        b1.rewrite=true;ok(!TP.AtStep(theme,s1).Contains("15"),"不套改写前的值");
        ok(prior==Before(),"复盘未写入背包、进度或编队");
        var board=new Board{ok=true,auto=true,source="识别",floor=3,gold=9,savedGold=9,
            template=theme switch{6=>"floor-3",5=>"sui",4=>"sarkaz",_=>"sami"}};
        if(theme==6)board.meters=new(2,5,8,9);
        if(theme==5)board.Garden=new(){Life=5,Hope=6,Candle=9};
        if(theme==4)board.MindMap=new(){Meter=new(4,50,30)};
        if(theme==3)board.resources["抗干扰指数"]="1";
        var priorStep=new Step(at,"核对本步",3,"",board);
        archive.Steps.Add(priorStep);turns=new(archive,run){Mode=Mode129.Route};Nav(4);
        Select<TextBox>(TP.Describe(theme,Mode129.Route).Fields[1]).Text="1";
        Select<CheckBox>("条件").IsChecked=true;
        Click("带入");
        ok(!Book().Draft.Confirm&&Book().Draft.Data[1]=="1"&&Book().Draft.Data[0]==sample.Split(' ')[0],"快照只补空格且需重新确认");
        if(theme==4)ok(Book().Draft.Data[4]=="50"&&Book().Draft.Data[5]=="30"&&Book().Draft.Data[6]=="","不从终局借每缕负荷");
        ok(TP.Hints(theme,Mode129.Shop,priorStep)[0]=="9","锭数两路一致");
        board.savedGold=10;ok(TP.Hints(theme,Mode129.Shop,priorStep).Count==0,"锭数冲突不带入");
        board.rewrite=true;ok(!TP.Hints(theme,Mode129.Route,priorStep).Any(),"改写不带入");
        Click("返回");ok(prior==Before(),"档案带入不改当前局");
    }
}
