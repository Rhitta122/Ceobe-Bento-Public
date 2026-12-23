using System.Windows.Automation;
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Ahead=Bento.Strategy.SquadHorizon;
using Hop=Bento.Strategy.SquadHorizon.Stop;
using K=Bento.Strategy.SquadHorizon.Kind;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    // Independent --check-ui fixture. Never bind to the game, write a live
    // journal, submit a quote, send keyboard input or consume an API.
    void CheckHorizon(Action<bool,string> check,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException("只允许运行隔离示例");
        run.HudStats["希望"]="7/12";run.CoachTicket="";
        if(Meal.Black){
            run.StageId="ro6_b_4";run.HudStats["行动力"]="8";run.HudStats["目标生命值"]="4/8";
            Meal.AddMember(run,"芬",1);Meal.AddMember(run,"斑点",1);
        }
        const string tab="参谋侧栏 · ";
        string Saved()=>JsonSerializer.Serialize(run);
        string journal=Saved();
        void Shot(string name,int width=1366,int height=768)=>page(name,width,height);
        IEnumerable<T> Nodes<T>()where T:DependencyObject=>ThemeElements<T>((UIElement)Content);
        Button ButtonFor(string name)=>Nodes<Button>().Single(x=>AutomationProperties.GetName(x)==name);
        Ahead.Look Read(bool steps){
            var pane=Nodes<StackPanel>().Single(t=>t.Name==(steps?"HorizonSteps":"HorizonCrew"));
            var look=(Ahead.Look)pane.Tag;
            check(pane.ActualWidth>218&&pane.ActualHeight>0,"侧栏完成布局 "+pane.Name);
            check(look.Team.Systems.All(c=>c.First!=c.Second)&&look.Team.Systems.Length<=Ahead.Styles.Length,"一人一技，不独自算一组");
            if(steps){
                var road=look.Steps;
                check(road.Length is >0 and <=3&&road.Take(road.Length-1).All(z=>!z.Node.End&&z.Node.Type is not(K.Check or K.Goal)),
                    "决策按可知路段截断");
                check(ThemeElements<TextBlock>(pane).Count(t=>t.Uid.StartsWith("HorizonStop"))==road.Length,"逐步显示位置和停步");
                check(road.All(x=>ThemeElements<TextBlock>(pane).Any(t=>t.Text==x.Advice)),"屏幕文字与建议逐条一致");
            }
            return look;
        }
        static string Line(Ahead.Look read)=>string.Join("|",read.Steps.Select(t=>t.Node.At+" "+t.Node.Name+" "+t.Node.Cost+" "+t.Advice));
        MainRoute();tap("本局参谋");Shot("route");
        check(ButtonFor(tab+"路线对照").GetValue(AutomationProperties.ItemStatusProperty) is "当前","默认保留路线对照");
        tap(tab+"未来三步");Shot("steps");
        check(Nodes<TextBlock>().Any(t=>t.Text.Trim()=="v"+VersionLabel)&&VersionLabel.Length>=5,"页脚读取实际构建标识");
        var first=Read(true);string primary=Line(first);
        TestTrailView(check,page,tap,"main",1366,768);
        Shot("steps-small",990,600);Read(true);
        foreach(string label in new[]{"路线对照","未来三步","阵容体系"}){
            var b=ButtonFor(tab+label);
            check(b.ActualWidth>=78&&b.ActualHeight>=28,"小窗固定入口 "+label);
        }
        check(ButtonFor("推演路线 2").IsEnabled,"推演页直接比较备选");
        tap("推演路线 2");Shot("alternative");
        string alternate=Line(Read(true));
        TestTrailView(check,page,tap,"other",990,600);
        check(primary!=alternate,"切换后更新沿途建议");
        tap(tab+"阵容体系");Shot("alt-crew");
        check(Line(Read(false))==alternate,"体系跟随当前路线");
        tap(tab+"路线对照");Shot("alt-route");
        check(Meal.Black?lunchSecond:Nodes<TextBlock>().Any(t=>t.Text.StartsWith("备选 1")),"选线回写地图视图");
        tap("路线大图");tap("恢复路线对照");tap(tab+"未来三步");Shot("alt-restored");
        check(Line(Read(true))==alternate,"大图还原仍看相同路线");
        tap("推演路线 1");Shot("restored");
        check(Line(Read(true))==primary,"恢复优先建议");
        tap(tab+"阵容体系");Shot("crew");Shot("crew-small",990,600);
        check(Line(Read(false))==primary,"体系小窗与主路线一致");
        tap(tab+"路线对照");tap(Meal.Black?"切换备选路线":"路线方案 2");
        tap(tab+"未来三步");Shot("from-map");
        check(Line(Read(true))==alternate,"从原对照按钮切换也更新建议");
        tap("推演路线 1");
        check(Saved()==journal,"前后切换不改连线、地图、账本和队伍");
        lunchQuote="伊内丝=5 *安赛尔 维什戴尔=7 桃金娘=2";
        tap("参谋 · 招募");tap("参谋 · 比较券面");Shot("draft");Shot("draft-small",990,600);
        var draft=Read(false);
        check(draft.Steps.Length==0&&lunchTab==1,"招募按目标关独立核算");
        check(ButtonFor("参谋 · 改价 伊内丝").IsEnabled&&Saved()==journal,"招募可改价，查看不扣希望");
        tap("参谋 · 路线");tap("参谋 · 返回地图");
        Demo();TogglePanel("地图");OpenLunch(true);Shot("hud-route",1600,900);
        tap(tab+"未来三步");Shot("hud-steps",1600,900);
        check(previewHud&&mode=="参谋"&&Line(Read(true))==primary,"Tab 预览沿用相同路线");
        TestTrailView(check,page,tap,"hud",1600,900);
        tap(tab+"阵容体系");Shot("hud-crew",1600,900);Read(false);
        tap("参谋 · 招募");Shot("hud-draft",1600,900);Read(false);
        LunchReturn(true);check(mode=="地图","Tab 返回地图");
        Demo();
        check(Saved()==journal&&target==null&&panel==null&&!floating,"Tab 隔离回看，未连接游戏或改档");
        if(Catalog.Sami){
            // A new fully observed board for a three-step sample. Never
            // convert any guess to evidence in the preceding rehearsal.
            var exampleMap=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(run.Map))!;
            var observed=exampleMap.nodes.Single(t=>t.row==2&&t.col==3);
            check(observed.type==KeyNodes.Mystery,"原演示仍保留隐藏格");
            observed.type=KeyNodes.Shop;exampleMap.source="独立演示";exampleMap.auto=exampleMap.observed=false;
            run.Log("三步示例 · 已知行商",exampleMap);run.GoldOverride=22;
            Meal.Edit(run).ReserveGold=6;EndingRoute.Set(run,Array.Empty<int>(),true);
            MainRoute();OpenLunch(false);tap("参谋 · 路线");Shot("confirmed-menu");tap(tab+"未来三步");Shot("confirmed");
            var seen=Read(true).Steps;
            check(seen.Length==3&&seen[0].Node.Type==K.Send&&seen[1].Node.Type==K.Shop&&
                seen[1].Ceiling==16&&seen[2].Node.Type==K.Camp,"已知商店后完整三步，扣除 6 锭预留");
            check(seen[1].Advice.Contains("购物上限 16 锭")&&seen[1].Advice.Contains("预留 6 锭")&&
                seen[1].Advice.Contains("派人可用 7，不派可用 9 希望"),"锭、预留和招募希望分开说明");
            Shot("confirmed-small",990,600);
            var last=Nodes<TextBlock>().Single(t=>t.Text==seen[^1].Advice);
            var basePoint=last.TranslatePoint(new System.Windows.Point(0,last.ActualHeight),(UIElement)Content);
            check(basePoint.Y<=515&&basePoint.Y>225,"小窗口三步建议首屏可读");
            Shot("confirmed-150",1280,720);
            Shot("confirmed-wide",1920,1080);
            TestTrailView(check,page,tap,"branch",990,600);
            tap("参谋 · 返回地图");
            // Price-only comparison for a confirmed Sami ending. Both the map
            // and the quoted team belong exclusively to this throwaway journal.
            var lineUp=SampleCounters("","安赛尔","米格鲁","芬","克洛丝");
            run.Roster=lineUp.Roster;run.Elite=lineUp.Elite;run.Team=new();run.SamiScouts=null;
            run.Difficulty=15;run.Floor=4;
            run.HudStats["希望"]="5/5";run.HudStats["目标生命值"]="8/10";
            run.Lunch=null;run.BossGoal="";run.StageId="";
            Meal.Edit(run).Target="ro3_b_5_b";
            string beforePrice=Saved();
            MainRoute();OpenLunch(false);tap("参谋 · 路线");tap(tab+"未来三步");Shot("wood-start");
            Meal.Trail Price()=> (Meal.Trail)Nodes<StackPanel>().Single(o=>o.Name=="TrailBudget").Tag;
            var wood=Price();
            check(Read(true).Steps[1].Advice.Contains("派人可用 5，不派可用 7 希望"),"行商一并比较两种派遣决定");
            check(wood is {Lure:true,Ask:7,Plan:{Threshold:true,After:7,Ceiling:7}}&&wood.Verdict.Contains("酒神")&&
                wood.Choice.Contains("5/5 → 7/7"),"虚无之偶按实际队伍和派遣分支预估酒神 "+wood);
            tap("沿途希望 · 定位");ShowTestLine("沿途希望 · 差额",1366,768);Shot("budget-wood");
            tap("沿途希望 · 少一");
            check(Price() is {Ask:6,Lure:false}&&!Price().Verdict.Contains("酒神"),"改为自定报价，不显示酒神实价");
            tap("推演路线 2");Shot("wood-other");
            var side=Price();
            check(Read(true).Steps[0].Advice.Contains("招募可用 5 希望"),"直达行商不计先行一步");
            check(side.Plan==null&&!side.Choice.Contains("7/7")&&(!side.Interactive||side.Ask==6),
                "另一条路不沿用此处的希望收益 "+side);
            tap("推演路线 1");Shot("wood-back",990,600);
            check(Price() is {Ask:6,Lure:false,Plan:{Threshold:true}},"回切只保留本次试价，重新核算已知节点");
            tap("沿途希望 · 还原");
            check(Price()==wood&&Saved()==beforePrice,"还原后重算对策价格，路线、队员和账目未变");
            tap("参谋 · 返回地图");run.Elite=new();
        }
        // End with a separate, minimal two-person scenario. This run is the
        // isolated demo journal, never the user's real party or balances.
        run.Steps=new();run.Floor=2;run.StageId="";run.Roster=new();run.Team=new();run.SamiScouts=null;
        run.Lunch=null;run.Garden=Catalog.Sui?new():null;run.Sarkaz=Catalog.Sarkaz?new():null;
        run.HudStats["希望"]="7/12";run.HudStats["目标生命值"]="7/8";run.CoachTicket="";
        Meal.AddMember(run,"米格鲁",1);
        MainRoute();OpenLunch(false);
        lunchKind=Meal.Voucher.Normal;lunchQuote="安赛尔=0";
        string ticket=Saved();
        tap("参谋 · 招募");tap("参谋 · 比较券面");Shot("partner");
        check(Nodes<TextBlock>().Any(t=>t.Text.Contains("可与米格鲁组成接线续航")),"实际报价补搭档的界面提示");
        check(Saved()==ticket,"比较搭档不改实际名单");
        lunchQuote="安赛尔";LunchRefresh(false);Shot("estimate");
        check(!Nodes<TextBlock>().Any(t=>t.Text.Contains("可与米格鲁组成"))&&Saved()==ticket,"估价不提示确定搭档");
        lunchQuote="安赛尔=2";Meal.Edit(run).ReserveHope=6;
        string withheld=Saved();LunchRefresh(false);Shot("reserve");
        check(!Nodes<TextBlock>().Any(t=>t.Text.Contains("可与米格鲁组成"))&&Saved()==withheld,"撤回搭档提示且保留希望");
        Meal.Edit(run).ReserveHope=0;lunchQuote="安赛尔=0";LunchRefresh(false);
        tap("参谋 · 路线");Shot("no-map");
        check(!Nodes<StackPanel>().Any(t=>t.Name=="HorizonSteps"),"无地图可看阵容，不造路线");
        CheckHorizonRules(check);
        CheckBranchRules(check);
    }

    static void CheckHorizonRules(Action<bool,string> check)
    {
        // Real voucher parser, roles and skill tables for each theme.
        var r=new Run{Floor=2,Difficulty=15,GoldOverride=13,HudStats=new(){{"希望","7/12"},{"目标生命值","7/8"},{"行动力","8"}},
            Sarkaz=Catalog.Sarkaz?new():null,Garden=Catalog.Sui?new():null};
        Meal.AddMember(r,"米格鲁",1);
        var field=Meal.Diagnose(r,null);
        var team=Meal.Horizon(r,field).Team;
        string save=JsonSerializer.Serialize(r);
        check(team.Near.Any(l=>l.Anchor=="米格鲁"&&l.Missing==Role.Heal),"从已招米格鲁发现缺续航");
        var tag=Meal.Compare(r,field,"安赛尔=0").Options.Single();
        string Pair(Meal.Quote q)=>Meal.LinkOnOffer(field,team,q);
        check(tag.Quoted&&tag.Price==0&&tag.Result.Bid.Cost==0&&tag.Spend&&Pair(tag).Contains("米格鲁"),"明示零价可补现有接线");
        check(Pair(Meal.Compare(r,field,"安赛尔").Options.Single())=="","未标价的估算免费不承诺搭档");
        check(Pair(tag with{Price=1})==""&&Pair(tag with{Fits=false})=="","报价不符或不可上场时不提示");
        check(Pair(tag with{Result=tag.Result with{Limited=true}})==""&&
            Pair(tag with{Result=tag.Result with{Changes=new[]{new SkillChange("米格鲁",1,null)}}})=="","有限搜索或原搭档离场不提示");
        check(Pair(tag with{Result=tag.Result with{Loses=new[]{Role.Block}}})=="","挤掉另一职责不承诺纯提升");
        check(Pair(Meal.Compare(r,field,"安赛尔=9").Options.Single())=="","超出希望无搭档建议");
        check(JsonSerializer.Serialize(r)==save,"读报价不持有也不支付");
        Meal.Edit(r).ReserveHope=6;
        var held=Meal.Compare(r,Meal.Diagnose(r,null),"安赛尔=2").Options.Single();
        check(held.Price==2&&!held.Spend&&Pair(held)=="","预留希望不被搭档建议突破");
        Meal.Edit(r).ReserveHope=0;Meal.Edit(r).Capacity=1;
        var confined=Meal.Diagnose(r,null);
        var few=Meal.Compare(r,confined,"安赛尔=0").Options.Single();
        check(Meal.LinkOnOffer(confined,Meal.Horizon(r,confined).Team,few)=="","一席不得呈现两人可同时上场");
        Meal.Edit(r).Capacity=0;r.CoachTicket="先锋";
        var wrong=Meal.Compare(r,field,"安赛尔=0").Options.Single();
        check(!wrong.Spend&&Pair(wrong)=="","职业券不符");
        r.CoachTicket="";
        Meal.AddMember(r,"安赛尔",1);
        var full=Meal.Horizon(r,Meal.Diagnose(r,null));
        check(full.Team.Systems.Any(c=>c.Name=="接线续航"&&c.First=="米格鲁"&&c.Second=="安赛尔"),"实际名单加入后才计组合");
        r.Team=new(){"米格鲁"};
        check(!Meal.Horizon(r,Meal.Diagnose(r,null,true)).Team.Systems.Any(c=>c.Name=="接线续航"),"只看编队不借用替补");
        if(Meal.Black)Meal.Edit(r).Out.Add("安赛尔");
        else if(Catalog.Sarkaz)r.Sarkaz!.Away.Add("安赛尔");
        else if(Catalog.Sui)r.Garden!.Away.Add("安赛尔");
        else r.SamiScouts=new(){"安赛尔"};
        check(Meal.Horizon(r,Meal.Diagnose(r,null)).Team.Systems.Length==0,"派遣暂离不形成稳定搭配");
        var shop=new Hop("1","商店",K.Shop);var hard=new Hop("2","紧急",K.Hard);
        var stop=new Hop("3","待核",K.Check,Task:"节点");var goal=new Hop("4","任务",K.Goal,Task:"结局");
        if(Catalog.Sui){
            check(Meal.Purse(r).Spendable==null&&Meal.Horizon(r,field,new[]{shop}).Steps.Single().Ceiling==null,
                "界园未确认锭数前不报可买额度");
            r.Garden!.GoldChecked=true;
        }
        var ahead=Meal.Horizon(r,field,new[]{shop,hard,shop,hard});
        check(ahead.Steps.Length==3&&ahead.Team.Pressure&&ahead.Steps[0].Ceiling>0&&ahead.Steps[2].Ceiling==null,"先店后战，最多安排一笔");
        var hidden=Meal.Horizon(r,field,new[]{shop,stop,hard});
        check(!hidden.Team.Pressure&&hidden.Steps.Length==2&&hidden.Steps[0].Ceiling==null,"隐藏格之后不预测花费和压力");
        var pending=Meal.Horizon(r,field,new[]{shop,goal,hard});
        check(pending.Steps.Length==2&&pending.Steps[0].Ceiling==null,"结局交付前留足资源");
        check(Meal.Horizon(r,field,new[]{shop,hard with{CoinLimit=2}}).Steps[0].Ceiling==2,"后续移动扣费约束第一笔");
        check(Meal.Horizon(r,field,new[]{shop,hard with{CheckBalance=true}}).Steps[0].Ceiling==null,"未知余额不报额度");
        var moved=Meal.Horizon(r,field,new[]{new Hop("1","先行一步",K.Send),hard});
        check(moved.Steps[0].Advice.Contains("留全队"),"高压前派遣预警");
        check(Meal.Horizon(r,field,new[]{new Hop("1","先行一步",K.Send)}).Steps[0].Advice.Contains("米格鲁"),"具体标记派遣风险");
        r.Done=true;
        check(Meal.Horizon(r,field,new[]{shop}).Steps.Length==0,"结算不继续运营");
        r.Done=false;
        CheckHorizonRoads(check,r);
        if(!Catalog.Sami)return;
        Member Person(string id,Role role,Role partial=Role.None)=>new(id,new[]{new Ability(1,role,partial)});
        check(Ahead.Styles.Select(q=>q.Style).Distinct().Count()==6,"六类不同体系");
        foreach(var p in Ahead.Styles){
            var needs=new[]{new Need(p.Left,20),new Need(p.Right,20)};
            var a=Person("甲",p.Left);var b=Person("乙",p.Right);
            Ahead.Squad See(params Member[] crew)=>Ahead.Inspect(new Roster(needs,crew,9),false,false);
            bool Has(Ahead.Squad q)=>q.Systems.Any(c=>c.Name==p.Style);
            check(!Has(See(Person("甲",p.Left|p.Right))),p.Style+" 不自成双人组");
            check(!Has(See(a,Person("乙",Role.None,p.Right),Person("丙",Role.None,p.Right))),p.Style+" 两个条件覆盖不算稳定");
            check(!Has(See(new Member("甲",new[]{new Ability(1,p.Left),new Ability(2,p.Right)}))),p.Style+" 不跨技能");
            check(Has(See(a,b))&&See(a,b).KeyMembers.Length==2,p.Style+" 双人且两位都要保护");
            var backup=See(a,b,Person("丙",p.Left),Person("丁",p.Right));
            check(backup.Systems.Any(c=>c.Name==p.Style&&c.Backups==2)&&backup.KeyMembers.Length==0,p.Style+" 两边均可轮替");
            check(See(a).Near.Any(l=>l.Name==p.Style&&l.Missing==p.Right)&&
                  See(b).Near.Any(l=>l.Name==p.Style&&l.Missing==p.Left),p.Style+" 双向缺口");
        }
        var weights=new Roster(new[]{new Need(Role.Heal,20),new Need(Role.Air,12)},
            new[]{Person("甲",Role.None,Role.Heal)},7);
        check(Ahead.Inspect(weights,false,false).Gaps[0].Need.Role==Role.Air&&
              Ahead.Inspect(weights,true,false).Gaps[0].Need.Role==Role.Heal&&
              Ahead.Inspect(weights,false,true).Gaps[0].Need.Role==Role.Heal,"高压及低生命时条件续航优先复核");
        var noTeam=new Roster(new[]{new Need(Role.Block,25)},Array.Empty<Member>(),7);
        var setup=new Ahead.State(9,2,false,true,"核对后继续");
        var before=JsonSerializer.Serialize(weights.Before);
        var samples=new[]{shop,hard,stop,goal,new Hop("1","临雇",K.Recruit),new Hop("2","派遣",K.Send),
            new Hop("3","收尾",K.Choice,Task:"结束",End:true),new Hop("1","等待",K.Other),new Hop("2","营地",K.Camp)};
        int cases=0;
        foreach(var a in samples)foreach(var b in samples)foreach(var c in samples){
            var road=new[]{a,b,c,hard};
            int cut=Array.FindIndex(road,t=>t.End||t.Type is K.Goal or K.Check);
            int count=cut<0?3:Math.Min(3,cut+1);
            var forecast=Ahead.PlanAhead(weights,road,setup,Meal.Title);
            var limited=Ahead.PlanAhead(noTeam,road,setup,Meal.Title);
            if(!forecast.Steps.Select(t=>t.Node).SequenceEqual(road.Take(count))||
                forecast.Steps.Count(t=>t.Ceiling!=null)>1||forecast.Steps.Any(t=>t.Ceiling>9)||
                limited.Steps.Any(t=>t.Ceiling!=null)||forecast.Team.Pressure!=road.Take(count).Contains(hard))
                throw new InvalidOperationException("停步或余额不符 "+string.Join(" ",road.Select(t=>t.Type)));
            cases++;
        }
        check(cases==729&&JsonSerializer.Serialize(weights.Before)==before,"729 组分支不越界、不重付、不改变拟带技能");
    }
    static void CheckHorizonRoads(Action<bool,string> check,Run r)
    {
        var b=new Board{floor=2,ok=true,nodes=new(){
            new(){row=1,col=0,type="起点",current=true},
            new(){row=2,col=0,type="先行一步"},
            new(){row=2,col=1,type="诡意行商"},
            new(){row=2,col=2,type="险路尽头"}},edges=new(){new[]{0,1},new[]{1,2},new[]{2,3}}};
        r.Log("隔离路线",b);
        if(Catalog.Sami){
            var first=new SamiRoute.Leg(1,true,false,"先行一步",false,0,0);
            var shop=new SamiRoute.Leg(2,false,false,"诡意行商",false,0,0);
            var tree=first with{EnterTree=true};
            Hop[] Road(int? signal,params SamiRoute.Leg[] sequence)=>Meal.IceRoad(r,b,sequence,signal).ToArray();
            check(Road(null,first,shop).Single().Type==K.Check&&Road(0,first).Single().Type==K.Check,"纵移无余额不放行");
            check(Road(1,tree).Single().Type==K.Check&&Road(2,tree,shop).Single().Cost.EndsWith("−2"),"进树篱及纵移合计两次，换图停步");
            check(Road(1,first,shop)[1].Type==K.Shop,"走明线不额外扣费");
            check(Road(3,first with{Guessed=true},shop).Single() is {Type:K.Check,Cost:"抗干扰 −1"},"有抗干扰不揭示隐藏格");
            r.MerchantGone=true;
            check(Road(1,shop).Single() is {Type:K.Choice,Task:"行商已离开，只借路，不安排购物。"},"已离开的行商不分配购物预算");
            r.MerchantGone=false;
            EndingRoute.Set(r,new[]{3});
            string copy=JsonSerializer.Serialize(r);
            check(Road(1,first,shop).Single() is {Type:K.Goal,End:true}&&JsonSerializer.Serialize(r)==copy,"路网提示不认定取得，不越过结局步骤");
            EndingRoute.Set(r,Array.Empty<int>(),true);
            check(Road(1,first,shop)[0].Type==K.Send,"仅提醒时不假定已开结局");
        }else if(Catalog.Sarkaz){
            b.MindMap=new();var mind=new Mind(5,1,12);
            var bill=new SarkazPayment(mind,0,3,0,0,new(2,1,12),new(2,1,12),5,false,false,"");
            var step=new SarkazMove(1,SarkazData.Key(b.nodes[1].type),true,SarkazAction.Visit,null,bill,0,"");
            Hop One(SarkazMove s,int pending=-1)=>Meal.StoryRoad(r,b,new[]{s},pending).Single();
            check(One(step).Cost==bill.Detail&&One(step).Type==K.Send,"按实付价签显示构想");
            check(One(step,0).Type==K.Check&&One(step with{Payment=bill with{Blocked=true}}).Type==K.Check,"纵移费用待确认或负荷阻滞停步");
            check(One(step with{Roll=new RollOffer(1,step.Node,"")}).Type==K.Check,"刷新候选不入已知路段");
            r.MerchantGone=true;
            var blank=step with{Index=2,Node=SarkazData.Key(b.nodes[2].type)};
            check(One(blank).Type==K.Choice&&One(blank).Task.Contains("已离开"),"离店记录优先于商店图标");
            r.MerchantGone=false;
            b.MindMap.Unclear.Add(1);
            check(One(step).Type==K.Check,"读数不明不判断收益");
            b.MindMap.Unclear.Clear();b.nodes[1].type="命运所指";
            EndingRoute.Set(r,new[]{2});
            check(One(step with{Node=SarkazData.Key(b.nodes[1].type)}).Type==K.Goal,"戴冠式待核先停步");
        }else if(Catalog.Sui){
            b.Garden=new(){Paid=new[]{new[]{0,1}}};r.Garden!.Bound=true;r.Garden.Reserve=3;
            r.HudStats["票券"]="6";
            var offer=new GardenPlan.Option(1,3,12,"",2,3);
            Hop[] Read()=>Meal.GardenRoad(r,b,offer).ToArray();
            check(Read().Length==3&&Read()[0].Cost=="票券 −3","有标价且扣后不侵占预留");
            r.Garden.Reserve=4;
            check(Read().Single().Type==K.Check,"纵移挤占预留时停止");
            r.Garden.Reserve=0;b.Garden.Paid=Array.Empty<int[]>();
            check(Read().Single().Type==K.Check,"无标价不认票券支付");
            b.Garden.Paid=new[]{new[]{0,1}};b.Garden.Weak=new[]{2};
            check(Read().Length==2&&Read()[1].Type==K.Check,"弱读数不当可购物");
            b.Garden.Weak=Array.Empty<int>();b.floor=r.Floor=9;
            Hop Detail(string key){
                b.nodes[2].type=key;
                return Meal.GardenRoad(r,b,GardenPlan.Explain(r,b,2)).Single();
            }
            check(Detail("祸乱").Task.Contains("伺烛客"),"祸乱不借非伺烛客出战");
            check(Detail("易与").Task.Contains("生命")&&Detail("筹谋").Task.Contains("生命"),"残识交易按生命核算");
            check(Detail("未明").Type==K.Check,"未明格不透支烛火");
        }else{
            var e=new Expedition{
                Coins=13,Reserve=2,Life=5,Hope=7,Shield=0,Drain=1,Energy=6,Floor=2,
                Charge=Toll.Coin,Cells=new[]{new Cell(0,0,Bento.Strategy.Place.Clear),
                    new Cell(0,1,Bento.Strategy.Place.Merchant),new Cell(0,2,Bento.Strategy.Place.Elite,Affected:true,Source:true),
                    new Cell(0,3,Bento.Strategy.Place.Exit,Affected:true)},
                Roads=new[]{new Road(0,1,false),new Road(1,2,false),new Road(2,3,false)}};
            b.nodes[1].type="诡意行商";b.nodes[2].type="紧急作战";
            var path=RoutePlanner.Plan(e).Best.Steps;
            check(path.Length==3&&path.Select(m=>m.Coins).SequenceEqual(new int?[]{12,9,8}),"主规划器直接验证理想源清除后停止扣费");
            Hop[] Road(Expedition scene,params Move[] row)=>Meal.ForestRoad(r,b,scene,row,false).ToArray();
            check(Road(e,path).Select(n=>n.CoinLimit).SequenceEqual(new int?[]{10,7,6}),"三步余量保留 2 锭，不重复扣方针");
            var first=path[0];var reward=first with{Via=Gear.Tendril,Coins=16};
            check(Road(e,reward).Single().CoinLimit==10,"不预支触须收入");
            check(Road(e,first with{Coins=null}).Single().CheckBalance,"缺少确认余额不给购物额度");
            check(Meal.ForestRoad(r,b,e,path,true).Single().Type==K.Check,"方针范围待核即停步");
            check(Road(e,first with{Land=2}).Single().Type==K.Check&&Road(e,first with{Uncertain=true}).Single().Type==K.Check,"落点不同或占领未核不作承诺");
            var life=e with{Life=4,Charge=Toll.Life};
            check(Road(life,RoutePlanner.Plan(life).Best.Steps)[1].Exposed,"移动后的低血量用于判断战前风险");
            var cleared=e with{Cells=e.Cells.Select(c=>c with{Done=c.Source}).ToArray()};
            var quiet=RoutePlanner.Plan(cleared).Best.Steps;
            check(Road(cleared,quiet).Last().CoinLimit==8,"已有完成标志不重复扣费");
            b.nodes[1].type="先行一步";
            EndingRoute.Set(r,new[]{3});
            check(Road(e,first with{Kind=Bento.Strategy.Place.Dispatch},path[1]).Single().Type==K.Goal,"派遣遇结局前置不当普通收益");
        }
    }
}
