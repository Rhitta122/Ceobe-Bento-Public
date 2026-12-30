using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Ahead=Bento.Strategy.SquadHorizon;
using Hop=Bento.Strategy.SquadHorizon.Stop;
using K=Bento.Strategy.SquadHorizon.Kind;
namespace Tide;

internal static partial class LunchCoach
{
    static Hop Verify(string at,string task)=>new(at,"待核",K.Check,Task:task);
    internal static string GapSummary(Field v)
    {
        if(v.Active.Length==0)return "先补本局干员";
        var bits=new List<string>();
        if(v.Plan.Missing.Length>0)bits.Add("空缺 "+v.Plan.Missing.Length+" 项");
        if(v.Plan.Partial.Length>0)bits.Add("覆盖不足 "+v.Plan.Partial.Length+" 项");
        return bits.Count>0?string.Join(" · ",bits):"当前职责已覆盖";
    }
    static Hop Known(Run r,Spot p,string name,string cost="",bool end=false)
    {
        string pos=Point(p);
        if(name is "" or "未知" or "诡秘的预感" or "凶戾的预感" or "未知的凶戾" or "未知的诡秘" or "未明" or "迷雾重重" or "终点")
            return Verify(pos,"节点内容与连线");
        if(r.MerchantGone&&name==KeyNodes.Shop)
            return new(pos,name,K.Choice,cost,"行商已离开，只借路，不安排购物。",end);
        if(!r.Done&&EndingRoute.Selected(r).Length>0){
            var jobs=EndingRoute.Pending(r,r.Floor).Where(j=>j.Now.Accept(name)&&
                !(Black&&j.Key=="2.0"&&(name=="诡意行商"&&(r.Floor>3||r.MerchantGone||Gold(r)==0)||name=="不期而遇"&&r.Floor<2)))
                .Select(j=>j.Story.Title+" · "+j.Now.Task).ToArray();
            if(jobs.Length>0)return new(pos,name,K.Goal,cost,string.Join(" / ",jobs),true);
        }
        K kind=name switch{
            "紧急作战" or "险路恶敌"=>K.Hard,"作战" or "狭路相逢" or "“居民”据点" or "据点" or "居民据点"=>K.Fight,
            "诡意行商"=>K.Shop,"先行一步"=>K.Send,"安全的角落"=>K.Camp,
            "应急助力"=>K.Recruit,_=>K.Other};
        string advice=name switch{
            "失与得"=>"先核对代价，别交掉结局物或当前核心藏品。",
            "指点迷津"=>"核对伺烛客。优先保留进卷后仍能独立接线的组合。",
            "树篱之途"=>"先确认是否进树篱，再核对抗干扰。",
            "思维边界"=>"确认是否入断章和实际构想消耗。",
            "秘境行商"=>"先看零件能否补足后续移动，再核实兑换条件。",
            "曲折密道"=>"核对另一端是否可达。按实际落点重新核算行动力。",
            "险路尽头" or "险路小径" or "命运所指" or "误入奇境"=>"先核对去向和目标结局，换图后重排。",
            _=>""};
        return new(pos,name,advice==""?kind:K.Choice,cost,advice,
            end||name is "险路尽头" or "险路小径" or "命运所指" or "误入奇境" or "曲折密道" or "险路恶敌");
    }
    internal static IEnumerable<Hop> IceRoad(Run r,Board b,IEnumerable<SamiRoute.Leg> steps,int? budget)
    {
        foreach(var x in steps.Take(3)){
            var p=b.nodes[x.To];
            if(x.Fee>0&&!(budget>=x.Fee)){yield return Verify(Point(p),"抗干扰与进格条件");yield break;}
            budget-=x.Fee;
            string cost=x.Fee>0?"抗干扰 −"+x.Fee:"";
            var n=x.Guessed?Verify(Point(p),"隐藏格的真实内容"):Known(r,p,p.type,cost,x.EnterTree);
            yield return n with{Cost=cost};
            if(n.End||n.Type==K.Check)yield break;
        }
    }
    internal static IEnumerable<Hop> StoryRoad(Run r,Board b,IEnumerable<SarkazMove> steps,int pending=-1)
    {
        int i=0;
        foreach(var x in steps.Take(3)){
            var p=b.nodes[x.Index];
            if(i++==pending){yield return Verify(Point(p),"纵移价签、构想和负荷");yield break;}
            if(x.Roll!=null||x.Payment.Blocked||b.MindMap?.Unclear.Contains(x.Index)==true||SarkazData.Key(p.type)!=x.Node){
                yield return Verify(Point(p),"刷新结果、构想与负荷");yield break;
            }
            string cost=x.Payment.Outlay>0||x.Payment.Confusion||x.Payment.Refund>0?x.Payment.Detail:"";
            var n=Known(r,p,p.type,cost,x.Action==SarkazAction.Boundary);
            if(n.Type==K.Choice&&p.type=="思维边界")
                n=n with{Task=x.Action==SarkazAction.Boundary?"按入断章试算，进图后重排。":"按暂不入章试算，确认选项后核对负荷。"};
            yield return n;
            if(n.End)yield break;
        }
    }
    internal static IEnumerable<Hop> GardenRoad(Run r,Board b,GardenPlan.Option o)
    {
        int i=0;
        foreach(int at in new[]{o.First,o.Next,o.Third}){
            if(at<0)yield break;
            var p=b.nodes[at];
            string pos=GardenData.Pos(p);
            if(b.Garden==null||b.Garden.Weak.Contains(at)||p.type=="未明"){
                yield return Verify(pos,"格位、亮路和节点内容");yield break;
            }
            if(i==0&&o.Cost>0&&(!GardenPlan.Affordable(r,b)||o.Cost!=3||
                !GardenMap.Has(b.Garden.Paid,b.nodes.FindIndex(t=>t.current),at))){
                yield return Verify(pos,"纵移标价、票券和预留");yield break;
            }
            string cost=b.floor>8?"核对烛火与亮路":i==0&&o.Cost>0?"票券 −"+o.Cost:i>0?"走后复核连线":"";
            var n=Known(r,p,p.type,cost,i==0&&o.Recheck);
            // Garden interior trades can spend life, candles or vouchers.
            // Never treat a special purchase as an ordinary ingot shop.
            if(n.Type is not (K.Check or K.Goal)){
                var rule=i==0?o:GardenPlan.Explain(r,b,at,o.Cost);
                if(rule.Recheck)n=n with{Type=K.Goal,Task="结局条件",End=true};
                else if(p.type is "祸乱" or "易与" or "筹谋" or "拾遗" or "故肆" or "杂疑" or "传说" or "抉择" or "常乐")
                    n=n with{Type=K.Choice,Task=(p.type=="易与"?"按生命付款，至少留 1 点。":"")+rule.Why,End=n.End||p.type=="抉择"};
            }
            yield return n with{At=pos};
            if(n.End||n.Type==K.Check)yield break;
            i++;
        }
    }
    internal static IEnumerable<Hop> ForestRoad(Run r,Board b,Expedition e,IEnumerable<Move> steps,bool zone)
    {
        // Never credit rewards. The observed purse minus known debits is
        // also bounded by the planner's lowest projected spendable balance.
        int? left=e.Coins;
        bool cleared=e.Cells.Any(c=>c.Source&&c.Done);
        foreach(var x in steps.Take(3)){
            var p=b.nodes[x.To];
            if(zone||x.Uncertain||x.Kind is Place.Fog or Place.UnknownEvent or Place.UnknownFight or Place.UnconfirmedExit||
                e.Cells[x.To].Occupied||x.Land!=x.To){
                yield return Verify(Point(p),zone?"方针与扣费范围":"落点、占领与可见内容");yield break;
            }
            var cell=e.Cells[x.To];
            bool affected=cell.Affected&&!cleared&&!e.PolicyExempt;
            int debit=e.Drain+(affected&&e.Charge==Toll.Coin?2:0);
            left=x.Coins is int c&&left is int cash?Math.Max(0,Math.Min(c,cash-debit)):null;
            // The source tile itself still charges. Subsequent tiles do not.
            cleared|=cell.Source;
            string fee=debit>0?" · 扣 "+debit+" 锭":"";
            if(affected&&e.Charge==Toll.Life)fee+=" · 生命 −1";
            if(affected&&e.Charge==Toll.Shield)fee+=" · 核对护盾";
            var n=Known(r,p,RouteName(e,b,x),"余 "+x.Energy+" 行动力"+fee);
            if(x.First&&ForestExchange.Arrive(r,x) is {Length:>0} gate)
                n=n with{Task=(n.Task+" "+gate).Trim(),End=true};
            if(!x.First&&x.Via!=Gear.Express&&!x.Kind.CanRevisit()&&!x.Kind.IsExit())n=new(Point(p),"经过",K.Choice,n.Cost,"走过的格子不重复计收益。");
            yield return n with{CoinLimit=left is int balance?Math.Max(0,balance-e.Reserve):null,
                CheckBalance=left==null,Exposed=x.Life is int hp&&hp+(x.Shield??0)<=3,
                NoOutlook=e.Reroll||x.Energy<=0&&!x.Kind.IsExit(),
                TravelAward=x.Via==Gear.Snow?2:0};
            if(n.End)yield break;
        }
    }
    internal static Ahead.Look Horizon(Run r,Field v,IEnumerable<Hop>? path=null)
    {
        string hint=Catalog.Sami?"先保后续纵移和进树篱的抗干扰。":Catalog.Sarkaz?"保留构想，刷新后重新看负荷。":
            Catalog.Sui?(r.Floor>8?"只走亮路，保留烛火。":"核对票券与伺烛客，再确认下一列。"):"先保离场行动力，核对占领变化。";
        bool danger=Life(r) is int life&&life+(Shield(r)??0)<=3;
        if(ChainLocked(r))path=new Hop[]{new("05","保护证据",K.Choice,"","已锁入战斗，优先核对回费和治疗。",true)};
        var wallet=Purse(r);
        var road=r.Done?Array.Empty<Hop>():Ahead.Prefix(path??Array.Empty<Hop>()).ToArray();
        var s=new Ahead.State(wallet.Spendable,FreeHope(r),danger,v.Active.Length>0,hint,wallet.Reserve,ShopHope(r,road));
        return Ahead.PlanAhead(v.Fit,road,s,Title,r.Done?null:AfterBattle(r,v));
    }
    internal static string HorizonName(Field v,string id)=>v.Active.FirstOrDefault(a=>BossGuide.Identity(a)==id)??id;
    internal static string HorizonPriority(Field v,Ahead.Look look)
    {
        if(v.Plan.Skills.Count==0)return "缺少可用干员，请先核对本局名单。";
        var gap=look.Team.Gaps.FirstOrDefault();
        return gap==null?"当前职责已覆盖，核对技能和替补。":
            (look.Team.Pressure?"高压前":"当前")+(gap.Units==0?"先补":"先稳住")+Title(gap.Need.Role)+
            (gap.Units==0?"（空缺）":gap.Units%2!=0?"（有条件覆盖）":"（人数不足）");
    }
    internal static string LinkOnOffer(Field v,Ahead.Squad squad,Quote q,Run? owner=null)
    {
        var check=q.Result;
        if(!q.Spend||!q.Quoted||!q.Fits||!check.Bid.Eligible||!check.Bid.CanField||q.Price is not >=0||
            q.Price!=check.Bid.Cost||check.Slot==null||check.Limited||v.Plan.Limited||check.Loses.Length!=0)return "";
        var skill=check.Bid.Member.Options.FirstOrDefault(s=>s.Slot==check.Slot);
        if(skill==null)return "";
        foreach(var link in squad.Near){
            if(!check.Improves.Contains(link.Missing)||skill.Coverage(link.Missing)!=2||
                link.Anchor==check.Bid.Member.Id||check.Changes.Any(c=>c.Id==link.Anchor))continue;
            string name=HorizonName(v,link.Anchor);
            return (q.Own?"按本次进阶或资格变化，":"")+"可与"+name+"组成"+link.Name+"。"+
                (owner!=null&&OneBattle(owner,name)?(Black?"  随队打完即离队，未部署也算。":"  应急人员只计一场，核对实际参战。"):"");
        }
        return "";
    }
}

public sealed partial class Shell
{
    // The three views share one map and a single route selection. They do
    // not modify the save or run another planner when the viewer changes.
    sealed record HorizonRail(FrameworkElement View,Action<IEnumerable<Hop>,int,int,Action<int>> Bind,Action ShowRoute);

    HorizonRail HorizonViews(ScrollViewer route,Meal.Field field,bool game)
    {
        var header=new Grid{Margin=M(12,9,12,0)};
        var labels=new[]{"路线对照","未来三步","阵容体系"};
        var buttons=new Button[labels.Length];
        Border article=new(){Margin=M(14,12,13,14)};
        ScrollViewer readout=Scroll(article);
        readout.Visibility=Visibility.Collapsed;
        var layers=new Grid{Children={route,readout}};
        var surface=Area(header,layers);
        int mode=-1,chosen=0,total=0;
        int? tryPrice=null;
        Action<int>? select=null;
        IEnumerable<Hop> trail=Array.Empty<Hop>();
        Ahead.Look? cached=null;
        void ContentForSelection(Border target,ScrollViewer viewer){
            if(mode<=0)return;
            var look=cached??=Meal.Horizon(run,field,trail);
            var content=V();
            if(total>1){
                var selector=new Grid{Margin=M(0,0,0,12)};
                for(int j=0;j<total;j++){
                    int k=j;bool current=k==chosen;
                    selector.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
                    string text=j==0?"优先":"备选 "+j;
                    var key=Named(B(text,()=>{if(k!=chosen)select?.Invoke(k);},current?Skin.Tab:Skin.Tile,
                        current?Skin.InkOnAccent:Skin.Light,30,null,2),"推演路线 "+(j+1),"在地图和参谋中同时查看"+text+"路线");
                    key.Margin=M(j==0?0:3,0,0,0);
                    System.Windows.Automation.AutomationProperties.SetItemStatus(key,current?"当前":"可选");
                    Grid.SetColumn(key,j);selector.Children.Add(key);
                }
                content.Children.Add(selector);
            }
            content.Children.Add(mode==1?HorizonSteps(field,look,TrailCard(field,look,tryPrice,x=>tryPrice=x)):LunchHorizon(field,game,look));
            target.Child=content;viewer.ScrollToTop();
        }
        void Open(int index){
            if(mode==index)return;
            mode=index;
            for(int j=0;j<buttons.Length;j++){
                bool selected=j==index;
                var b=buttons[j];
                b.Background=C(selected?Skin.Active:Skin.Canvas);
                b.Content=T(labels[j],14,selected?Skin.Accent:Skin.Dim,true);
                b.BorderBrush=C(selected?Skin.Tab:Skin.Stroke);
                b.BorderThickness=M(0,0,0,selected?3:1);
                System.Windows.Automation.AutomationProperties.SetItemStatus(b,selected?"当前":"可选");
            }
            route.Visibility=mode==0?Visibility.Visible:Visibility.Collapsed;
            readout.Visibility=mode==0?Visibility.Collapsed:Visibility.Visible;
            if(mode==0)article.Child=null;else ContentForSelection(article,readout);
        }
        for(int j=0;j<labels.Length;j++){
            int k=j;
            header.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            var b=Named(B("",()=>Open(k),Skin.Canvas,Skin.Light,35,null,1),"参谋侧栏 · "+labels[k]);
            buttons[j]=b;b.Margin=M(j==0?0:2,0,0,0);
            b.GotKeyboardFocus+=(_,_)=>b.BorderBrush=C(Skin.Light);
            b.LostKeyboardFocus+=(_,_)=>b.BorderBrush=C(mode==k?Skin.Tab:Skin.Stroke);
            Grid.SetColumn(b,j);header.Children.Add(b);
        }
        Open(0);
        void Bind(IEnumerable<Hop> path,int index,int count,Action<int> go){
            trail=path;chosen=index;total=count;select=go;cached=null;
            ContentForSelection(article,readout);
        }
        return new(surface,Bind,()=>Open(0));
    }

    UIElement HorizonSteps(Meal.Field field,Ahead.Look look,UIElement? budget)
    {
        var body=V();body.Name="HorizonSteps";body.Tag=look;
        bool stop=look.Steps.LastOrDefault()?.Node.Type is K.Check or K.Goal;
        string status=look.Steps.Length==0?"暂无线索":stop?"先核对再继续":"按当前记录推演";
        UIElement tail=T(status,12,stop?Amber:Skin.Dim);
        if(budget is FrameworkElement pane&&pane.Tag is true){
            var jump=Named(B("试算希望 ↓",()=>pane.BringIntoView(),Skin.Tile,Skin.Accent,25,null,7),"沿途希望 · 定位");
            jump.ToolTip="用本局余额和预留试算目标干员，不计未获得的券。";
            tail=jump;
        }
        body.Children.Add(Pair(AtlasLabel("沿途决策",look.Steps.Length+" 步"),tail));
        if(field.Prep!=null)body.Children.Add(CounterTrace(field,look));
        if(Meal.StatusHint(run,field) is {Length:>0} marks)body.Children.Add(WrapText(marks,13,Skin.Second,M(0,5)));
        if(look.Steps.Length==0){
            body.Children.Add(Gap(12));body.Children.Add(AtlasText("还没有可核对的下一步。请先查看路线对照，确认当前位置、连线和可用资源。",14,Skin.Dim));
            return body;
        }
        int i=0;
        foreach(var step in look.Steps){
            var n=step.Node;
            bool wait=n.Type is K.Check or K.Goal;
            string tone=wait?Amber:Skin.Accent;
            var number=Boxed(V2.Center((++i).ToString("00"),14,wait?Amber:Skin.InkOnAccent,true),
                wait?Skin.Tile:Skin.Tab,0,0);
            number.Height=29;number.Width=34;
            var line=new Border{Width=1,Background=C(Skin.Stroke),Margin=M(0,3,0,0),MinHeight=10};
            var lane=Area(number,i==look.Steps.Length?new Border():line);
            lane.Margin=M(0,0,12,0);
            var heading=AtlasText(n.At+"   "+n.Name,16,Skin.Light,true);
            heading.Uid="HorizonStop"+i;
            var data=V();
            if(n.Cost.Length is >0 and <=9&&heading.Text.Length<=13){
                var inline=new WrapPanel();
                inline.Children.Add(heading);
                inline.Children.Add(MarginOf(AtlasText(n.Cost,13,tone,true),M(10,2,0,0)));
                data.Children.Add(inline);
            }else{
                data.Children.Add(heading);
                if(n.Cost.Length!=0)data.Children.Add(AtlasText(n.Cost,13,tone,true));
            }
            data.Children.Add(Gap(3));
            data.Children.Add(AtlasText(step.Advice,14,wait?Amber:Skin.Light));
            data.Children.Add(Gap(look.Steps.Length==3?10:15));
            if(i==1)body.Children.Add(Gap(13));
            body.Children.Add(Left(lane,data));
        }
        body.Children.Add(Rule(4));
        body.Children.Add(AtlasText(Meal.HorizonPriority(field,look),14,Skin.Accent,true));
        if(budget!=null)body.Children.Add(budget);
        body.Children.Add(Gap(4));
        body.Children.Add(AtlasText("按已记录的资源和拟带技能推演。选项、购物或派遣确认后，请按新状态重算。",12,Skin.Dim));
        return body;
    }

    UIElement LunchHorizon(Meal.Field v,bool game,Ahead.Look? current=null,bool showCounter=true)
    {
        var look=current??Meal.Horizon(run,v);
        var team=look.Team;
        var panel=V();panel.Name="HorizonCrew";panel.Tag=look;
        if(showCounter&&v.Prep!=null)panel.Children.Add(CounterPanel(v,game,true));
        panel.Children.Add(Pair(AtlasLabel("阵容体系",team.Systems.Length+" 组"),
            T(v.TeamOnly?"按编队试算":"按可用名单试算",12,Skin.Dim)));
        panel.Children.Add(Gap(8));
        panel.Children.Add(AtlasText(Meal.HorizonPriority(v,look),15,Skin.Accent,true));
        if(Meal.StatusHint(run,v) is {Length:>0} roster)
            panel.Children.Add(WrapText(roster,13,Skin.Second,M(0,4)));
        if(look.Recheck!="")panel.Children.Add(AtlasText(look.Recheck,13,Skin.Second));
        if(v.Plan.Skills.Count>0){
            string Name(string id)=>Meal.HorizonName(v,id);
            string Label(string id)=>Name(id)+(v.Plan.Skills[id].Slot is int n&&n>0?" S"+n:"");
            if(team.Near.FirstOrDefault() is {} link){
                string lead=team.Gaps[0].Need.Role==link.Missing?"差一位":"补齐首要缺口后";
                panel.Children.Add(PickArt.With(PickArt.Face(Name(link.Anchor),34,v.Plan.Skills[link.Anchor].Slot),AtlasText(lead+"   "+Label(link.Anchor)+" 搭配"+Meal.Title(link.Missing)+"位，可组成"+link.Name+"。",13,Skin.Second)));
            }
            if(team.Systems.Length==0&&team.Near.Length==0)panel.Children.Add(AtlasText("当前技能方案还没有稳定的双人搭配。",13,Skin.Dim));
            panel.Children.Add(Gap(7));
            foreach(var pair in team.Systems){
                var key=T(pair.Name,13,Skin.Accent,true,M(0,4,10,4));key.MinWidth=62;
                var players=AtlasText(Label(pair.First)+" ＋ "+Label(pair.Second)+(pair.Backups==2?"  ·  有后备待核":""),13,Skin.Light);
                players.Margin=M(0,3,0,3);
                panel.Children.Add(Left(key,PickArt.People(new[]{Name(pair.First),Name(pair.Second)},players)));
            }
            if(team.KeyMembers.Length>0)panel.Children.Add(LunchLine("派遣慎选",string.Join("、",team.KeyMembers.Select(Name))));
            if(v.Target!=null)panel.Children.Add(AtlasText("目标关「"+v.Target.name+"」  ·  实际遭遇以地图为准",12,Skin.Dim));
            if(current!=null){
                panel.Children.Add(Gap(5));
                panel.Children.Add(AtlasText("每人只按一种拟带技能计算。不同组合可能共用干员，组数不代表能同时出战。",12,Skin.Dim));
                if(v.Unverified>0||v.Unknown.Length>0)panel.Children.Add(AtlasText("精英阶段待核 "+v.Unverified+" 人，未匹配 "+v.Unknown.Length+" 人。",12,Skin.Second));
            }
            if(v.Plan.Limited)panel.Children.Add(AtlasText("只比较了部分技能方案，请核对实际编队。",12,Skin.Second));
        }
        if(!run.Done&&storyTrial==null){
            panel.Children.Add(Gap(7));
            panel.Children.Add(FormationKey(game));
        }
        panel.Children.Add(Rule());
        return panel;
    }
}
