// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Hop=Bento.Strategy.SquadHorizon.Stop;
using K=Bento.Strategy.SquadHorizon.Kind;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    static Run SampleCounters(string stage,params string[] names)
    {
        var x=new Run{Floor=4,Difficulty=15,StageId=stage,GoldOverride=14,
            HudStats=new(){{"希望","8/14"},{"目标生命值","8/10"},{"护盾","0"},{"行动力","7"}},
            Sarkaz=Catalog.Sarkaz?new():null,Garden=Catalog.Sui?new():null};
        foreach(string n in names)
            if(!Meal.AddMember(x,n,1))throw new InvalidOperationException(n);
        return x;
    }
    static void CounterRules(Action<bool,string> check)
    {
        const Role air=Role.Air,heal=Role.Heal,hit=Role.Burst;
        var combo=new[]{air,air,heal,hit};
        var crew=new Dictionary<string,Ability>{{"甲",new(1,air|hit)},{"乙",new(1,heal,air)},{"丙",new(1,air)}};
        var a=CounterLine.Assign(combo,crew);
        check(a.Filled==3&&a.Gap==hit&&a.Hands.Distinct().Count()==4,"两路对空与治疗分开，条件不占稳定岗");
        crew["丁"]=new(2,air);var b=CounterLine.Assign(combo,crew);
        check(b.Filled==4&&b.Hands[3]=="甲"&&b.Gap==Role.None&&b.Keeps(a),"让兼任者换手，空出爆发");
        check(CounterLine.Assign(combo,crew,new HashSet<string>{"丁"}).Filled==3,"应急已离场不预借");
        check(CounterLine.Assign(combo,crew.Reverse().ToDictionary(q=>q.Key,q=>q.Value)).Hands.SequenceEqual(b.Hands),"同阵容与输入顺序无关");
        var list=Catalog.Stages.Where(s=>System.Text.RegularExpressions.Regex.IsMatch(s.id,"^ro[3-6]_b_([4-9]|10)(_|$)")).ToArray();
        check(list.Length==(Meal.Black?6:Catalog.Sui?14:Catalog.Sarkaz?11:8),"对照本主题全部终盘及衔接关编号");
        foreach(var s in list){
            foreach(int diff in new[]{-1,12,14,18}){
                var v=Meal.CounterBook(s.id,diff);
                check(v!=null&&v.Posts.Length is >=2 and <=4&&v.Task!=""&&v.Tactic!="","分支 "+s.id+" / "+diff);
            }
            var r=SampleCounters(s.id,"安赛尔","米格鲁","芬","克洛丝");
            var first=Meal.Diagnose(r,r.Stage);
            check(first.Prep is {Certain:true} prep&&prep.Stage==s.id&&prep.Line.Hands.Where(n=>n!="").Distinct().Count()==prep.Line.Filled,
                "明确关卡识别且不重复站位 "+s.id);
            var save=JsonSerializer.Serialize(r);
            var result=Meal.Compare(r,first,"伊内丝=7 调香师=2 砾=1 白雪=2");
            check(JsonSerializer.Serialize(r)==save&&result.Options.Length==4&&result.Options.All(z=>z.Counter is not {Clean:true}||
                z.Spend&&z.Fits&&z.Result.Loses.Length==0&&z.Price==z.Ticket.Price),"只用可出场实价，不记入队 "+s.id);
        }
        var key=Meal.Black?"ro6_b_6":Catalog.Sui?"ro5_b_5":Catalog.Sarkaz?"ro4_b_4":"ro3_b_6_b";
        string candidate=Meal.Black?"调香师":Catalog.Sami?"梅":"砾";
        var who=SampleCounters(key,"安赛尔","米格鲁","芬","克洛丝");
        Meal.Field View()=>Meal.Diagnose(who,who.Stage);
        Meal.Quote Offer(string tag)=>Meal.Compare(who,View(),tag).Options.Single();
        var start=View();var basis=start.Prep!;
        check(basis.CanGuide&&basis.Gap!=Role.None,"有目标且沿途有接线和续航");
        check(Meal.Seeking(who,start),"有实际缺口，考虑补给机会");
        check(Offer(candidate+"=2").Counter is {Clean:true},"精一实价可补独立位置 "+candidate);
        check(Offer(candidate+"=10").Result.Status==Actionability.CannotPay&&Offer(candidate+"=10").Counter is not {Clean:true},"希望不足不可付");
        check(Offer(candidate).Counter is not {Clean:true},"未报实价不作花费建议");
        Meal.Edit(who).ReserveHope=7;
        check(Offer(candidate+"=2").Result.Status==Actionability.Save&&Offer(candidate+"=2").Counter is not {Clean:true},"手动预留优先");
        Meal.Edit(who).ReserveHope=0;who.CoachTicket="先锋";
        check(Offer(candidate+"=2").Result.Status==Actionability.Invalid,"职业不符不抬位");
        who.CoachTicket="";
        Meal.Edit(who).Capacity=2;
        check(!View().Prep!.CanGuide,"编队位不足不预支");
        Meal.Edit(who).Capacity=0;
        who.HudStats["目标生命值"]="1/10";
        check(View().Prep!.GuardRoad&&!Meal.Seeking(who,View()),"低血不为对策绕路");
        who.HudStats["目标生命值"]="8/10";
        check(Meal.AddMember(who,candidate,1)&&View().Prep!.Line.Filled>basis.Line.Filled,"核实入队以后重算");
        who.Team.Add(candidate);
        check(Meal.MarkDuty(who,candidate,Meal.Duty.Last)&&View().Prep!.Line.Filled==basis.Line.Filled,"不能提前借用战后离开的干员");
        check(Meal.MarkDuty(who,candidate,Meal.Duty.Normal)&&View().Prep!.Line.Filled>basis.Line.Filled,"撤销离队后恢复");
        who.Done=true;
        check(View().Prep==null,"结算清空建议");
        who.Done=false;who.StageId="";who.BossGoal="";who.Ending=null;
        check(Meal.Diagnose(who,null).Prep==null,"无目标不指派结局对策");
        CheckCounterRoute(check,key);
    }
    static void CheckCounterRoute(Action<bool,string> ok,string key)
    {
        var r=SampleCounters(key,"安赛尔","米格鲁","芬","克洛丝");
        var v=Meal.Diagnose(r,r.Stage);
        Hop low=new("A","诡意行商",K.Shop,CoinLimit:2);
        string Route(params Hop[] x)=>Meal.CounterPath(r,v,x)??"";
        if(Catalog.Sui){
            ok(Route(low).Contains("先核对"),"未核实锭数不可拿路线预计值代替");
            r.Garden!.GoldChecked=true;
        }
        ok(Route(low).Contains("先留钱")&&Route(low with{CoinLimit=7}).Contains("7 锭"),"只花沿途核过的可用锭");
        ok(Route(low with{CheckBalance=true}).Contains("先核对"),"不明余额不预支");
        var eventStop=new Hop("B","失与得",K.Choice);
        var shop=low with{CoinLimit=7};
        var second=Meal.Horizon(r,v,new[]{eventStop,shop}).Steps.Last();
        ok(second.Ceiling==null&&second.Advice.Contains("失与得")&&Route(eventStop,shop).Contains("行商")&&
           !Route(eventStop,shop).Contains("7 锭"),"事件后有商店，先核对支付再看余额");
        ok(Route(shop,new Hop("C","作战",K.Fight,CoinLimit:2)).Contains("先留钱"),"后续扣费压低首店上限");
        ok(Route(shop,new Hop("C","隐格",K.Check)).Contains("先核对")&&!Route(shop,new Hop("C","前置",K.Goal)).Contains("7 锭"),"后续未明不承诺额度");
        ok(Route(new Hop("B","隐藏",K.Check),low).Contains("先看清"),"未明格停止向后押注");
        ok(Route(new Hop("B","任意",K.Goal),low).Contains("前置"),"结局窗口不当成普通商店");
        ok(Route(new Hop("C","应急助力",K.Recruit)).Contains("本战"),"应急不作长线补位");
        ok(Route(new Hop("C","转层",K.Choice,End:true),low).Contains("没有确认"),"跨层重核");
        if(Meal.Black){
            var e=new Expedition{Hope=6,HopeCap=10,Life=7,Shield=0,Coins=13,Reserve=5,Risk=0,Preparing=true};
            int Gain(Expedition c,Bento.Strategy.Place place=Bento.Strategy.Place.Merchant,int? cash=13,bool occupied=false,Gear gear=Gear.Walk)=>
                Rewards.Value(c,place,gear,true,cash,c.Hope,c.Life,c.Shield,occupied)-
                Rewards.Value(c with{Preparing=false},place,gear,true,cash,c.Hope,c.Life,c.Shield,occupied);
            ok(Gain(e)>0&&Gain(e,cash:10)==0&&Gain(e,cash:null)==0&&Gain(e with{Coins=10},cash:18)==0,"结局硬留与沿途实扣");
            ok(Gain(e,occupied:true)==0&&Gain(e,gear:Gear.Express)==0&&Gain(e,Bento.Strategy.Place.Fog)==0&&Gain(e,Bento.Strategy.Place.Elite)==0,"占领、伪装、未明和紧急不加分");
            ok(Gain(e with{Priority=4})==0&&Gain(e with{Risk=2})==0&&Gain(e with{MissingShopSlots=1})==0,"前置优先，危险与货架缩水不加分");
            ok(Gain(e with{Vessels=true,Stored=1},Bento.Strategy.Place.Rest)>0&&Gain(e with{Stored=1},Bento.Strategy.Place.Rest)==0,"安全角落取券要有血管");
            Meal.Edit(r).Saved=2;
            ok(Route(new Hop("D","险路尽头",K.Choice,End:true)).Contains("不能再存"),"先核实留存券再用");
            r.Difficulty=12;
            ok(Meal.CounterBook("ro6_b_5",12)!.Posts.Count(y=>y==Role.Heal)==1&&
                Meal.CounterBook("ro6_b_5",14)!.Posts.Count(y=>y==Role.Heal)==2,"高难混沌源阶与变体不套同组");
        }else{
            Board map=new(){floor=r.Floor};
            r.Log("试算",map);
            int Add()=>Meal.Adjust(r,v,map)("诡意行商")-Meal.Adjust(r,v with{Prep=null},map)("诡意行商");
            if(Catalog.Sui){
                r.Garden!.GoldChecked=false;
                ok(Add()==0,"界园锭数未核实不优待行商");
                r.Garden!.GoldChecked=true;
            }
            ok(Add()==2,"明牌有余钱时比较补缺机会");
            Meal.Edit(r).ReserveGold=12;ok(Add()==0,"预留优先");
            Meal.Edit(r).ReserveGold=0;r.MerchantGone=true;ok(Add()==0,"行商离场停止加分");
            if(Catalog.Sami){
                var frost=SampleCounters("ro3_b_5_b","芬","米格鲁","安赛尔","梓兰");
                var team=Meal.Diagnose(frost,frost.Stage);
                var ticket=Meal.Compare(frost,team,"暴行=0 泡普卡=0 玫兰莎=0 银灰=0 霜叶=0");
                string note=Meal.CompareCounter(frost,team,ticket,new());
                ok(ticket.Options[0].Name=="霜叶"&&ticket.Options[0].TieNote==""&&
                    ticket.Options[0].Result.Utility>ticket.Options.Single(q=>q.Name=="银灰").Result.Utility&&note.Contains("霜叶接稳定对空")&&note.Contains("梓兰接法伤")&&
                    !note.Contains("霜叶接法伤"),"物理对空接替梓兰，不能让霜叶承担法伤");
                var promoted=Meal.Compare(frost,team,"暴行=0 泡普卡=0 玫兰莎=0 银灰=0 霜叶=2");
                ok(promoted.Options[0].TieNote=="","需要多花希望时不平移顺位");
                ok(Meal.AddMember(frost,"巡林者",0),"验证真实同价同分的队伍");
                var tied=Meal.Diagnose(frost,frost.Stage);
                var equal=Meal.Compare(frost,tied,"杰克=0 霜叶=0");
                ok(equal.Options[0].Name=="霜叶"&&equal.Options[0].TieNote!=""&&
                   equal.Options[0].Result.Utility==equal.Options[1].Result.Utility&&
                   Meal.CompareCounter(frost,tied,equal,new()).Contains("梓兰接法伤"),"真实同分时额外补出独立空中位");
                ok(Meal.Compare(frost,tied,"杰克=0 霜叶=2").Options[0].TieNote=="","同分规则不挤掉省希望选择");
                r.StageId="";r.BossGoal="3";
                var blind=Meal.Diagnose(r,Meal.Target(r));
                ok(blind.Prep is {Certain:false} plan&&plan.Match.Posts.SequenceEqual(new[]{Role.Heal,Role.Burst})&&
                   plan.Variants.Contains("ro3_b_6_b"),"萨米三结局待核只准备共通位");
            }
            if(Catalog.Sui){
                r.StageId="ro5_b_6";r.Garden!.Guests.Add("安赛尔");
                var lone=Meal.Diagnose(r,r.Stage);ok(lone.Active.SequenceEqual(new[]{"安赛尔"})&&!Meal.Seeking(r,lone),"伺烛与沿途不混");
                r.StageId="ro5_b_7";r.Garden.InScroll.Add("芬");ok(Meal.Diagnose(r,r.Stage).Active.SequenceEqual(new[]{"芬"}),"末狩按入卷");
            }
        }
    }
    void CheckCounters(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException();
        CounterRules(ok);
        CheckCurrentPool(ok);
        TimingCases(ok);
        run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
        run.Ending=null;run.BossGoal="";run.StageId="";run.CoachTicket="";run.SamiScouts=null;
        run.Difficulty=15;run.HudStats["希望"]="8/14";run.HudStats["目标生命值"]="8/10";run.HudStats["护盾"]="0";run.GoldOverride=14;
        run.Garden=Catalog.Sui?new():null;run.Sarkaz=Catalog.Sarkaz?new():null;
        foreach(var n in new[]{"安赛尔","米格鲁","芬","克洛丝"})ok(Meal.AddMember(run,n,1),"示例 "+n);
        string goal=Meal.Black?"ro6_b_6":Catalog.Sui?"ro5_b_5":Catalog.Sarkaz?"ro4_b_4":"ro3_b_6_b";
        Meal.Edit(run).Target=goal;
        string code=Meal.Black?"调香师":Catalog.Sami?"梅":"砾";
        string quote=Meal.Black?"调香师=2 末药=2 清流=2":Catalog.Sami?"梅=2 白雪=2 流星=2":"砾=2 红=2 阿消=2";
        string Saved()=>JsonSerializer.Serialize(run);
        string baseline=Saved();
        MainRoute();tap("本局参谋");
        void Shot(string k,int w=1366,int h=768)=>page(k,w,h);
        IEnumerable<T> Nodes<T>()where T:DependencyObject=>ThemeElements<T>((UIElement)Content);
        Shot("route");
        tap("参谋侧栏 · 未来三步");Shot("steps");Shot("small-steps",990,600);
        ok(Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 路线机会"),"主线决战机会");
        tap("推演路线 2");Shot("alternate");
        ok(Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 路线机会"),"备线决战机会");
        tap("参谋侧栏 · 阵容体系");Shot("crew");
        lunchQuote=quote;tap("参谋 · 招募");tap("参谋 · 比较券面");Shot("draft");Shot("draft-small",990,600);
        ok(Nodes<StackPanel>().Any(t=>t.Uid=="备战 · 对策分工"&&t.ActualWidth>200),"决战分工面板可达");
        ok(Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 本券 "+code),"候选对策与技能");
        ok(Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 对照"),"同张券比较");
        ok(Saved()==baseline,"切换路线与招募不写档");
        tap("参谋 · 返回地图");
        Demo();TogglePanel("地图");OpenLunch(true);lunchQuote=quote;tap("参谋 · 招募");Shot("hud-draft",1600,900);
        ok(previewHud&&mode=="参谋"&&Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 本券 "+code),"浮栏与桌面同一入口");
        LunchReturn(true);Demo();ok(Saved()==baseline,"浮栏预览不改档");
        if(Catalog.Sui||Meal.Black){
            bool black=Meal.Black;
            if(black)foreach(var n in new[]{"调香师","史都华德","泡普卡","暗索"})ok(Meal.AddMember(run,n,1),"示例补位 "+n);
            run.Floor=4;run.StageId="";
            Meal.Edit(run).Target=black?"ro6_b_6":"ro5_b_4_b";
            run.HudStats["希望"]=black?"6/14":"9/14";
            var exact=Saved();string id=black?"畸症束缚":"两步试算";
            string test=black?"*酒神 梓兰=0 铃兰=7":"银灰=7";
            MainRoute();tap("本局参谋");lunchQuote=test;tap("参谋 · 招募");tap("参谋 · 比较券面");
            string shot=black?"bind":"twostep";
            Shot(shot,1600,900);Shot(shot+"-small",990,600);
            var checkView=Meal.Diagnose(run,Meal.Target(run));var checkSlate=Meal.Compare(run,checkView,test);
            var show=Nodes<TextBlock>().FirstOrDefault(n=>n.Uid=="备战 · "+id);
            ok(show?.Text.Contains(black?"一技能":"还差 1")==true,"桌面 "+id+" · "+(show?.Text??Meal.UpgradeCue(run,checkView,checkSlate,new())));
            ok(Saved()==exact,"桌面试算保留原档");
            tap("参谋 · 返回地图");
            Demo();TogglePanel("地图");OpenLunch(true);lunchQuote=test;tap("参谋 · 招募");Shot(shot+"-hud",1600,900);
            ok(previewHud&&Nodes<TextBlock>().Any(n=>n.Uid=="备战 · "+id),"浮栏 "+id);
            LunchReturn(true);Demo();ok(Saved()==exact,"浮栏不改动试算档");
            if(black){
                run.Difficulty=5;run.HudStats["行动力"]="6";run.HudStats["希望"]="1/8";
                var edge=new Board{floor=4,ok=true,gold=14};
                string[] labels={"起点","先行一步","林间空地","险路尽头"};
                for(int i=0;i<labels.Length;i++){
                    edge.nodes.Add(new(){row=1,col=i+1,x=.18+i*.20,y=.5,current=i==0,type=labels[i]});
                    if(i>0)edge.edges.Add(new[]{i-1,i});
                }
                run.Log("演示 · 出口前派遣",edge);
                void Visit(string name,string contains){
                    var start=Saved();MainRoute();tap("本局参谋");tap("参谋 · 路线");Shot(name);
                    ok(Nodes<TextBlock>().Any(t=>t.Uid=="参谋 · 派遣时机"&&t.Text.Contains(contains))&&start==Saved(),"派遣路线 · "+contains);
                    tap("参谋 · 返回地图");
                }
                Visit("dispatch","明牌战斗");
                var fight=new Board{floor=4,ok=true,gold=14,edges=edge.edges,nodes=edge.nodes.Select(t=>new Spot{
                    type=t.col==3?"作战":t.type,row=t.row,col=t.col,x=t.x,y=t.y,current=t.current}).ToList()};
                run.Log("演示 · 战前派遣",fight);
                Visit("dispatch-fight","还要接战");
            }else{
                Meal.AddMember(run,"极境",1);Meal.FixSkill(run,Meal.Target(run),"极境",2);
                var start=Saved();MainRoute();tap("本局参谋");
                lunchQuote="银灰=7 月禾=2 真言=7";tap("参谋 · 招募");tap("参谋 · 比较券面");Shot("spotter",1600,900);
                ok(Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 已有反隐"&&t.Text.Contains("锁定"))&&
                    Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 反隐 月禾")&&start==Saved(),"已有技能与候选分开核对");
                tap("参谋 · 返回地图");
            }
        }
        if(Catalog.Sami){
            foreach(var stage in new[]{"ro3_b_5_b","ro3_b_5"}){
                Meal.Edit(run).Target=stage;MainRoute();tap("本局参谋");
                lunchQuote="酒神=7 铃兰=7 灵知=7 梓兰=0";tap("参谋 · 招募");tap("参谋 · 比较券面");
                Shot("wine-"+stage,1600,900);Shot("wine-small-"+stage,990,600);
                ok(Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 木裂诱导"&&t.Text.Contains("25 秒"))&&
                   Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 对照"&&t.Text.Contains("酒神二技能")),"落点与当前券面 "+stage);
                tap("参谋 · 返回地图");
            }
            MainRoute();tap("本局参谋");lunchQuote="铃兰=7 灵知=7";tap("参谋 · 招募");tap("参谋 · 比较券面");
            var old=Saved();tap("留希望 · 酒神");Shot("reserve-cat");
            ok(Nodes<TextBlock>().Any(t=>t.Uid=="留希望 · 门槛"&&t.Text.Contains("合计要留 7"))&&
               !Nodes<Button>().Any(b=>b.Uid=="留希望 · 酒神")&&Saved()==old,"标准首招试留只比较当前券面");
            tap("参谋 · 返回地图");
            Demo();TogglePanel("地图");OpenLunch(true);lunchQuote="酒神=7 铃兰=7";tap("参谋 · 招募");Shot("wine-hud",1600,900);
            ok(previewHud&&Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 对照"&&t.Text.Contains("酒神二技能")),"浮栏同步诱导");
            LunchReturn(true);Demo();
            Meal.Edit(run).Target="";run.BossGoal="3";MainRoute();tap("本局参谋");tap("参谋 · 招募");Shot("common");
            tap("备战 · 选 ro3_b_6_b");Shot("sentinel");
            ok(Meal.Target(run)?.id=="ro3_b_6_b"&&run.BossGoal=="3","手选变体不写结局进度");
            tap("备战 · 恢复跟随");Shot("follow");
            ok(Meal.Target(run)==null&&run.BossGoal=="3","跟随待核分支");
            tap("参谋 · 返回地图");
            const string op="新约能天使";
            Meal.Edit(run).Target="ro3_b_6_b";
            ok(Meal.AddMember(run,op,1)&&Meal.FixSkill(run,Meal.Target(run),op,2),"新约能天使 S2 手选");
            string Trigger(){
                var v=Meal.Diagnose(run,Meal.Target(run));
                return v.Prep is {} p?Meal.SentinelFire(run,v,p):"";
            }
            ok(Trigger().Contains("若本战带上")&&Trigger().Contains("仇恨最高")&&Trigger().Contains("起手动作"),"只按本场技能建议 "+Trigger());
            string backup=Saved();MainRoute();tap("本局参谋");tap("参谋 · 招募");Shot("warmup",1366,768);Shot("warmup-small",990,600);
            bool ActionShown()=>Nodes<TextBlock>().Any(t=>t.Uid=="备战 · 哨兵起手"&&t.Text.Contains("起手动作")&&t.ActualWidth>100);
            ok(ActionShown()&&Saved()==backup,"哨兵手选二技能 · 桌面");
            tap("参谋 · 返回地图");Demo();TogglePanel("地图");OpenLunch(true);tap("参谋 · 招募");Shot("warmup-hud",1600,900);
            ok(previewHud&&ActionShown(),"哨兵手选二技能 · 浮栏");LunchReturn(true);Demo();
            ok(Saved()==backup,"哨兵提示不记开技");
            ok(Meal.FixSkill(run,Meal.Target(run),op,1)&&Trigger()=="","非二技能不套");
            ok(Meal.FixSkill(run,Meal.Target(run),op,2)&&BG.Dispatch(run,op,true)&&Trigger()=="","派遣时不预借");
            ok(BG.Dispatch(run,op,false)&&Trigger()!="","归队恢复");
            Meal.Edit(run).Target="ro3_b_6";ok(Trigger()=="","园丁不借用哨兵时机");
        }
    }
}
