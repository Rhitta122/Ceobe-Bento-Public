using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    const int LunchIndex=10;
    int lunchTab,lunchSpot=-1;
    long lunchRun=-1;
    string lunchTheme="";
    string lunchMap="",lunchQuote="",lunchPerson="";
    bool lunchSecond;
    Meal.Voucher lunchKind;
    int lunchSeats=3;
    Button LunchKey(bool game)
    {
        var key=Named(B("本局参谋",()=>OpenLunch(game),Skin.Tab,Skin.InkOnAccent,game?36:32,null,12),
            "本局参谋","先选目标关，再按本局队伍和余额比较路线与招募。");
        key.MinWidth=game?96:112;key.Focusable=!game;
        return key;
    }
    void OpenLunch(bool game)
    {
        lunchTrial=null;
        if(game)TogglePanel("参谋");else Nav(LunchIndex);
    }
    void LunchRefresh(bool game)
    {
        if(game)RefreshHud();else Nav(LunchIndex);
    }
    void LunchSave(bool game,Action<Run> write)
    {
        if(run.Done || storyTrial!=null)return;
        lunchSecond=false;
        Change(write,!game);
    }
    void LunchSet(bool game,Action<LunchSettings> write)=>LunchSave(game,r=>{
        var s=Meal.Edit(r);string old=s.Target;write(s);
        if(old!=s.Target)s.AffectedBattle="";
    });
    void LunchTurn(bool game,int tab)
    {
        lunchTab=tab;lunchSecond=false;
        LunchRefresh(game);
    }
    Board? LunchMap(bool game)
    {
        var view=game&&!previewHud?live:run.Map;
        if(view==null||view.floor!=run.Floor || !view.Valid() || view.source=="构型预览")return null;
        return view;
    }
    void LunchReturn(bool game)
    {
        lunchTrial=null;
        if(game){mode="地图";hudMap=null;RefreshHud();}else MainRoute();
    }
    Button LunchButton(string label,Action clicked,bool accent=false,string? testName=null)
    {
        var b=Named(B(label,clicked,accent?Skin.Tab:Skin.Tile,accent?Skin.InkOnAccent:Skin.Light,33,null,12),testName??label);
        b.Margin=M(0,0,5,4);b.FontSize=13;
        return b;
    }
    UIElement LunchLine(string caption,string value,bool focus=false)
    {
        var left=T(caption,13,Skin.Dim,false,M(0,4,12,4));left.MinWidth=68;
        var val=WrapText(value,13,focus?Skin.Accent:Skin.Light,M(0,3,0,3));
        return Left(left,val);
    }
    UIElement LunchHeading(string eyebrow,string title,string? caption=null)
    {
        var t=WrapText(title,20,Skin.Light,M(0,3,0,3));
        t.FontWeight=FontWeights.Bold;t.LineHeight=28;
        var column=V(T(eyebrow,12,Skin.Accent,true),t);
        if(!string.IsNullOrWhiteSpace(caption))column.Children.Add(WrapText(caption,13,Skin.Dim));
        column.Children.Add(Gap(10));
        return column;
    }
    UIElement LunchBlock(UIElement main,UIElement side,int percent=59)
    {
        var desk=new Grid();
        desk.ColumnDefinitions.Add(new(){Width=new GridLength(percent,GridUnitType.Star)});
        desk.ColumnDefinitions.Add(new(){Width=new GridLength(10)});
        desk.ColumnDefinitions.Add(new(){Width=new GridLength(100-percent,GridUnitType.Star)});
        var primary=Boxed(main,Skin.Paper,0,14);
        var detail=Boxed(side,Skin.Header,0,14);
        Grid.SetColumn(detail,2);desk.Children.Add(primary);desk.Children.Add(detail);
        return desk;
    }
    UIElement LunchBar(Meal.Field planned,bool game,Meal.Field view,Grid frame)
    {
        string[] labels=Meal.Black?new[]{"路线","招募","打法","本局设置","藏品","连打"}:new[]{"路线","招募","打法","本局设置","藏品"};
        var tabs=H();
        for(int i=0;i<labels.Length;i++){
            int index=i==5?7:i==4?5:i;
            var b=LunchButton(labels[i],()=>LunchTurn(game,index),index==lunchTab||index==3&&lunchTab==6,"参谋 · "+labels[i]);
            b.MinWidth=i==3?84:62;b.Margin=M(0,0,4);b.Height=35;tabs.Children.Add(b);
        }
        var back=LunchButton("返回地图",()=>LunchReturn(game),false,"参谋 · 返回地图");
        back.Margin=M(5,0);
        var group=H(MarginOf(Skin.Emblem(23,Skin.Accent),M(0,0,8)),T("本局参谋",17,Skin.Light,true,M(0,0,19)),tabs);
        var target=planned.Target;
        var setup=Meal.Read(run);
        string active=setup.Target!=""?"锁定":Meal.Preview(run) is {Options.Length:>1}?"变体待核":target==null?"未选择":target==run.Stage?"当前关":"目标预案";
        var label=Named(B("",()=>LunchTurn(game,4),Skin.Surface,Skin.Light,34,null,11),"参谋 · 更换目标");
        label.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        label.Content=Left(T(active+"   ",12,Skin.Second,true),Pair(
            T(Meal.GoalCaption(run,target),13,Skin.Light,true),T("  ▾",13,Skin.Accent)));
        label.MaxWidth=330;label.HorizontalAlignment=HorizontalAlignment.Right;
        var row=Left(group,Pair(label,back));
        string Count(int? n)=>n?.ToString()??"—";
        string money=Catalog.Sui?"票券 "+Count(GardenData.Ticket(run)):
          Catalog.Sami?"抗干扰 "+Count(SamiRoute.Budget(run)):
          Catalog.Sarkaz?"思维负荷 "+MindBrief():"行动力 "+(Meal.VerifyFirst(run)?"待核":Count(Meal.Stat(run,"行动力")));
        string selected=view.Fit.Capacity>0?"拟带 "+view.Plan.Skills.Count+" / "+view.Fit.Capacity:(view.TeamOnly?"编队":"可用")+" "+view.Active.Length+" 人";
        if(lunchTab is 6 or 7)selected="本战 "+view.Active.Length+" 人";
        else if(!ReferenceEquals(view,planned))selected=(lunchTab==2?"试算 ":"沿途 ")+selected;
        var status=H(T(selected,13,Skin.Light,true),
            T("      生命 "+Count(Meal.Life(run))+"      希望 "+Count(Meal.Hope(run))+"      锭 "+Count(Meal.Gold(run))+"      "+money,13,Skin.Dim));
        var sub=Pair(Left(status,T("      "+(lunchTab is 0 or 1?Meal.GapSummary(view):view.Gap),13,Skin.Accent,true)),T("  "+EndingRoute.Chain(run),12,Skin.Second));
        UIElement strip=sub;
        if(lunchTab==0&&EndingRoute.Selected(run).Length>0&&!run.Done){
            var details=JunctionKey(frame,game,"参谋");details.Height=28;details.Margin=M(7,0,0,0);
            strip=Pair(sub,details);
        }
        return Boxed(V(row,Gap(8),strip),Skin.Header,0,10,M(0,0,0,9));
    }
    UIElement LunchPage(bool game)
    {
        var map=LunchMap(game);string stamp=run.Map?.Signature()??"";
        if(lunchRun!=run.Id||lunchTheme!=Catalog.Topic){
            pantryLog.Reset();pantryHud.Reset();ForgetCampaign();
            crewDesk.Forget();crewHud.Forget();crewUndoBefore=null;
            lunchTheme=Catalog.Topic;lunchMap="";lunchEdits.Clear();
            lunchTab=0;lunchSpot=-1;lunchRun=run.Id;lunchSecond=false;
            lunchSeats=3;lunchPerson=lunchQuote="";lunchKind=Meal.Voucher.Normal;
        }
        if(lunchMap!=stamp){
            if(lunchMap!=""){lunchSeats=3;lunchPerson=lunchQuote="";lunchKind=Meal.Voucher.Normal;}
            lunchSpot=-1;lunchMap=stamp;lunchSecond=false;
        }
        NextRelic(game);
        var v=Meal.Diagnose(run,Meal.Target(run));
        if(lunchTab!=2||v.Target==null||run.Done||storyTrial!=null||lunchTrial?.View!=TrialStamp(game,v))lunchTrial=null;
        var trip=lunchTab is 6 or 7&&!v.TeamOnly?Meal.Diagnose(run,v.Target,true):lunchTrial!=null?Meal.Diagnose(run,v.Target,v.TeamOnly,lunchTrial):lunchTab==0&&!Meal.Black?Meal.OnRoad(run,v):v;
        UIElement content=lunchTab switch{
            1 when Meal.ChainLocked(run)=>LockedShopping(game),
            7 when Meal.Black=>BlackCampaign(game),
            1=>LunchRecruit(game,v),2=>LunchBattle(game,v,trip),3=>LunchSettingsPanel(game,v,map),4=>LunchTargets(game,v),5=>LunchPantry(game,v),
            6=>LunchFormation(game,trip),
            _=>Meal.Black ? LunchBlack(game,v,map) : LunchRoutes(game,v,trip,map)
        };
        if(!testing&&lunchPrevious!=lunchTab)Transit.Enter((FrameworkElement)content,true,lunchPrevious<=lunchTab?14:-14,154);
        lunchPrevious=lunchTab;
        var frame=new Grid();frame.Children.Add(Area(LunchBar(v,game,trip,frame),content));
        return frame;
    }
    int lunchPrevious=-1;

    UIElement LunchTargets(bool game,Meal.Field view)
    {
        var set=Meal.Read(run);
        var list=V();var summary=T("",12,Skin.Accent,true,M(0,5,0,6));
        var chain=Meal.Next(run);var focus=chain.SelectMany(q=>q.Options).Select(x=>x.id).ToHashSet();
        var search=Input("","输入关名、类别或编号");
        search.MaxLength=45;
        var auto=LunchButton("跟随当前关和结局",()=>{lunchTab=2;LunchSet(game,x=>x.Target="");},set.Target=="","参谋 · 自动目标");
        void Render(string q)
        {
            list.Children.Clear();
            var stages=Catalog.Stages.Where(x=>(x.Label+" "+x.id).Contains(q.Trim(),StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s=>s==view.Target).ThenByDescending(s=>focus.Contains(s.id)).ThenByDescending(s=>s.kind.StartsWith("首领")).ThenByDescending(s=>s.floors.Contains(run.Floor));
            int count=0;
            foreach(var stage in stages){
                var pick=LunchButton(stage.Label,()=>{lunchTab=2;LunchSet(game,s=>s.Target=stage.id);},set.Target==stage.id,"目标 · "+stage.id);
                pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                var ink=set.Target==stage.id?Skin.InkOnAccent:Skin.Light;
                pick.Content=Pair(T(stage.Label,13,ink,true),T(stage.id,12,ink));
                pick.IsEnabled=!run.Done&&storyTrial==null;list.Children.Add(pick);count++;
            }
            summary.Text=count==0?"本主题没有匹配关卡":$"{count}  项   /   同名关按变体和编号区分";
        }
        search.TextChanged+=(_,_)=>Render(search.Text);
        Render("");
        auto.IsEnabled=!run.Done&&storyTrial==null;
        var desc=V(LunchHeading("TARGET    /    关卡目标",view.Target?.Label??"先选一关",
            "只影响本局参谋。锁定目标不会把你记成已进关，也不会改写已选结局。"),auto,Gap(12),
            LunchLine("自动顺序","当前关 → 已选首领 → 结局预案"),
            LunchLine("连打","优先准备还没完成的前一战。已遇到的变体可从左边锁定。"),
            LunchLine("战斗中","优先核对现场分支、技能和关内规则。"));
        if(chain.Length>0)desc.Children.Add(Rule());
        foreach(var q in chain)desc.Children.Add(LunchLine(q.Id+" 结局",string.Join(" / ",q.Options.Select(s=>s.name).Distinct()),true));
        return LunchBlock(Area(V(search,summary),Scroll(list)),Scroll(desc),55);
    }
}
