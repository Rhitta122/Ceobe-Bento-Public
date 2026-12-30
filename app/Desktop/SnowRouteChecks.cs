// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Tile=Bento.Strategy.Place;
namespace Tide;

public sealed partial class Shell
{
    void CheckSnowRoute(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!example||!testing||target!=null)throw new InvalidOperationException();
        if(!Meal.Black){
            ok(!Meal.ToggleTrail(run,new Board()),"不改其他主题的地图");
            return;
        }
        db.NewRun();run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
        run.Ending=null;run.BossGoal="";run.StageId="";run.SamiScouts=null;run.Difficulty=16;
        var b=new Board{floor=2,ok=true,auto=true,source="窗口识别",nodes=new(){
            new(){row=3,col=3,type="险路小径",current=true,x=.27,y=.79},
            new(){row=1,col=4,type="先行一步",x=.57,y=.27},
            new(){row=1,col=5,type="险路恶敌",x=.85,y=.27}},edges=new(){new[]{1,2}}};
        run.Floor=b.floor;run.Take(b);preview=null;chosen=-1;
        run.GoldOverride=3;run.HudStats["目标生命值"]="6/6";run.HudStats["护盾"]="2";
        run.HudStats["行动力"]="3";run.HudStats["希望"]="5/20";
        foreach(string name in new[]{"梅","桃金娘","能天使","古米","机械师","白面鸮"})ok(Meal.AddMember(run,name,2),"名单 "+name);
        run.Bag.Add(new("老妈妈的融雪","零件"));
        EndingRoute.Set(run,new[]{3});
        var state=Meal.Edit(run);Meal.Stamp(state,b);
        string held=Meal.Position(b.nodes[1]);state.Occupied.Add(held);
        var seen=new Reading(b,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),2,1280,720);
        var snapshot=Meal.Snapshot(run,b,0);
        Expedition Read()=>Meal.Snapshot(run,b,0).Scenario!;
        ok(snapshot.Scenario!=null&&Read().Cells[1].Occupied,"记录居民 "+snapshot.Message);
        ok(EndingRoute.Flow(run,b).Contains("小径")&&EndingWatch.Detect(run,seen)==null,"小径未确认不得提示已派遣");
        ok(RoutePlanner.Plan(Read()).Best.End==Stop.AlreadyThere,"未确认留下不代做选择");
        ok(Meal.ConfirmPart(run,b,Meal.Parts(run,b).Single().Index,1),"确认融雪余一次");
        MainRoute();tap("本局参谋");tap("参谋 · 路线");
        const string label="路线 · 自寻出路";
        ShowTestLine("小径 · 处理方式",1100,670);page("before",1100,670);tap(label);
        var scene=Read();
        ok(Meal.Declined(state,b)&&scene.Cells[0] is {Done:true,Type:Tile.Clear}&&b.nodes[0].type=="险路小径","只从已使用的小径试走");
        var p=RoutePlanner.Plan(scene).Best;
        ok(p.End==Stop.Fight&&p.Fights==2&&p.Fog==1&&p.Targets==0&&p.Steps.Length==2,"一处条件与两场作战 "+p.End+" "+p.Fog);
        var step=p.Steps[0];
        ok(step is {Via:Gear.Snow,Kind:Tile.UnknownFight,Targets:0,First:true,Uncertain:true,Price:1,Hope:7,Energy:2,Coins:3,Restore:0},
            "融雪按标记落地，接战不领旧事件");
        ok(Meal.RouteName(scene,b,step with{To=0,Kind=Tile.Clear,First=false})=="已用小径，按经过试算","折返不把已用小径重当出口");
        ok(Meal.RouteName(scene,b,step)=="流窜居民"&&p.Steps[1].Via==Gear.Walk,"旧事件不当派遣");
        ok(!RoutePlanner.Plan(scene with{Parts=Array.Empty<Stock>()}).Best.ReachesExit,"未确认装备时不造路");
        ok(RoutePlanner.Plan(scene with{Energy=0}).Best.Steps.Length==0,"零行动不可预支");
        ok(RoutePlanner.Plan(scene with{Hope=20}).Best.Steps[0].Hope==22,"不按旧的希望上限截断");
        ok(RoutePlanner.Plan(scene with{Hope=null}).Best.Steps[0].Hope==null,"缺初值不填最终希望");
        foreach(var t in Enum.GetValues<Tile>()){
            var cell=scene.Cells[1] with{Type=t};
            ok(Travel.CanJump(Gear.Snow,scene.Cells[0],cell,Tile.UnknownFight)==(t==Tile.Dispatch),"不外推到其他被占格 "+t);
        }
        ok(!Travel.CanJump(Gear.Snow,scene.Cells[1],scene.Cells[1],Tile.UnknownFight)&&
           !Travel.CanJump(Gear.Snow,scene.Cells[0],scene.Cells[1] with{Occupied=false},Tile.UnknownFight),"同格和非占领未知战不放行");
        ShowTestLine("小径 · 处理方式",1366,768);page("continued",1366,768);
        tap(label);
        ok(!Meal.Declined(state,b)&&RoutePlanner.Plan(Read()).Best.End==Stop.AlreadyThere,"撤回后恢复等待");
        ok(run.HudStats["行动力"]=="3"&&run.HudStats["希望"]=="5/20"&&Meal.Parts(run,b).Single().Remaining==1,"不代扣费、代领或代耗");
        ok(Meal.ToggleTrail(run,b),"再次确认");
        b.inferred.Add(new[]{1,2});
        ok(!Meal.Declined(state,b),"推断边变动不再沿用标记");
        b.inferred.Clear();
        b.nodes[0].type="空节点";b.nodes[0].col=3;b.nodes[0].row=1;
        b.edges.Add(new[]{0,1});Meal.Stamp(state,b);state.Occupied.Add(held);
        ok(!Meal.ToggleTrail(run,b)&&!Meal.Declined(state,b),"非小径不能确认");
        string Route()=>EndingRoute.Flow(run,b);
        ok(!Route().Contains("2行5列")&&Route().Contains("不能派遣")&&EndingWatch.Detect(run,seen)==null,"步行可达的被占格不派人 "+Route());
        state.Occupied.Clear();state.Visited.Add(held);
        ok(!Route().Contains("2行5列")&&EndingWatch.Detect(run,seen)==null,"已完成不再以原派遣点建议");
        state.Visited.Clear();
        ok(Route().Contains("2行5列")&&EndingWatch.Detect(run,seen)?.Label.Contains("先行一步")==true,"可用派遣点还原候选 "+Route());
        state.Occupied.Add(held);
        b.nodes[2].type="先行一步";
        ok(Route().Contains("2行6列")&&Route().Contains("战后重读")&&EndingWatch.Detect(run,seen)?.Label.Contains("2行6列")==true,"保留其他真派遣及途中的占领警示 "+Route());
        b.nodes[0].type="险路小径";b.nodes[0].row=3;b.edges.RemoveAt(1);b.nodes[2].type="险路恶敌";
        Meal.Stamp(state,b);ok(Meal.ToggleTrail(run,b),"换位前确认留在当前小径");
        var after=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(b))!;
        after.nodes[0].current=false;after.nodes[1].current=true;
        run.Take(after);
        ok(state.DeclinedTrail==null&&state.Occupied.Count==0,"切位清除本次小径和占领记录");
        ok(!Meal.ToggleTrail(run,b),"旧图不能提交新确认");
        var edge=new Board{floor=2,ok=true,auto=true,source="窗口识别",nodes=new(){
            new(){row=1,col=1,type="险路小径",current=true,x=.28,y=.50},
            new(){row=1,col=3,type="先行一步",x=.76,y=.50}},edges=new(){new[]{0,1}}};
        run.Take(edge);Meal.Stamp(state,edge);state.Occupied.Clear();state.Visited.Clear();
        run.HudStats["行动力"]="3";
        string Advice()=>EndingRoute.Flow(run,edge);
        ok(Meal.ToggleTrail(run,edge)&&Meal.VerifyFirst(run)&&Advice().Contains("位置或余额已变"),"换位后不得沿用旧余额");
        Meal.Balance(run,"希望","5/20");Meal.Balance(run,"源石锭","3");Meal.Balance(run,"行动力","3");
        ok(!Meal.VerifyFirst(run)&&Advice().Contains("未找到可步行")&&!Advice().Contains("沿线"),"小径后的无模板跨格边不算一步 "+Advice());
        edge.nodes[0].col=2;Meal.Stamp(state,edge);
        ok(Meal.ToggleTrail(run,edge)&&Advice().Contains("沿线 1 格"),"同图真实相邻仍可步行 "+Advice());
        run.HudStats["行动力"]="0";
        ok(Advice().Contains("追猎")&&!Advice().Contains("沿线"),"零行动不指示向外走 "+Advice());
        edge.floor=5;run.Floor=5;run.HudStats["行动力"]="2";
        Meal.Stamp(state,edge);ok(Meal.ToggleTrail(run,edge),"锁战前可据实标记");
        state.BlackPlan=new(){Owner=run.Id,EvidenceLock=true};
        ok(Meal.ChainLocked(run)&&!Meal.SameTrail(run,edge)&&!Meal.ToggleTrail(run,edge),"战斗锁定时禁止变更小径选择");
        ok(Advice().Contains("不能离开")&&!Advice().Contains("沿线")&&Meal.Snapshot(run,edge,0).Scenario==null,
            "锁战优先于已选小径和结局指引 "+Advice());
        state.DeclinedTrail=null;
        ok(Advice().Contains("不能离开")&&!Advice().Contains("直接离开"),"锁战中也不建议选择出口");
    }
}
