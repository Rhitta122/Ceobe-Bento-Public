// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Turn=Tide.ForestReturn;
namespace Tide;

public sealed partial class Shell
{
    void CheckChaseWindow(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!example||!testing||target!=null)throw new InvalidOperationException();
        Goods Relic(string name)=>new(name,"收藏品");
        var needle=Relic("“鸡尾酒针”");var plant=Relic("植浆");var scout=Relic("探测先锋");var seal=Relic("猎印");
        string Notes(params Goods[] items)=>Turn.ChaseEffects(items);
        if(!Meal.Black){
            ok(Notes(needle,plant,scout,seal)=="","其他主题不引入追猎");
            return;
        }
        ok(Notes(needle).Contains("触发")&&Notes(needle).Contains("+20")&&!Notes(needle).Contains("%"),"针按触发算攻速");
        ok(!Notes(needle).Contains("完成")&&Notes(plant).Contains("打完"),"触发和完成分开");
        ok(Notes(plant,Relic("犬植浆"))==""&&Notes(plant with{used=true})=="","不重复承诺犬植浆");
        ok(Notes(needle with{Layers=0})==""&&Notes(needle with{id=Turn.Detector})==""&&Notes(needle,needle)=="","无层数、冲突和重复针不计");
        ok(!Notes(seal).Contains("法抗")&&Notes(scout,seal).Contains("法抗 +10")&&Notes(scout,seal).Contains("−1"),"猎印需要探测先锋层数，下区有代价");
        ok(Notes(scout,scout).Contains("核实")&&!Notes(scout,scout).Contains("−1"),"探测先锋记录重复只警告不扣款");
        ok(Turn.Pursuit(new[]{plant},false).Contains("不预支升级希望"),"特殊战没有已知升级收入");
        ok(BattleExperience.After(3,7,13,false) is {Xp:20,Gain:0}&&BattleExperience.After(3,20,0,false) is {Xp:20,Gain:0},"仅按两场各自结算");
        ok(BattleExperience.After(3,23,13,false) is {Level:4,Gain:>0}&&BattleExperience.After(3,23,0,false) is {Level:3,Gain:0},"一场能升级不推另一场也能");
        db.NewRun();run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
        run.Ending=null;run.BossGoal="";run.StageId="";run.SamiScouts=null;run.Difficulty=16;
        var b=Board.Preview(Catalog.Maps.Single(z=>z.id=="floor-1-single-exit"));b.auto=true;b.source="窗口识别";
        foreach(var n in b.nodes){
            var code=n.row*10+n.col;n.current=code==12;
            n.type=code switch{10 or 21=>"作战",13=>"诡意行商",14=>"险路尽头",_=>"空节点"};
        }
        run.Floor=b.floor;run.Take(b);preview=null;chosen=-1;
        run.GoldOverride=11;run.HudStats["目标生命值"]="2/4";run.HudStats["护盾"]="2";
        run.HudStats["行动力"]="1";run.HudStats["希望"]="3/15";
        foreach(string name in new[]{"黍","白面鸮","能天使","维娜·维多利亚","梅","机械师"})ok(Meal.AddMember(run,name,2),"名单 "+name);
        run.Bag.Add(needle);run.Bag.Add(new("报废轮子","零件"));Meal.Edit(run).Style=Intent.Balance;
        ok(Meal.ConfirmPart(run,b,Meal.Parts(run,b).Single().Index,1),"确认轮子一次");
        var state=Meal.Edit(run);Meal.Stamp(state,b);state.Visited.Add(Meal.Position(b.nodes.Single(x=>x.type=="诡意行商")));
        var input=Meal.Snapshot(run,b,1);
        ok(input.Scenario is {}&&!input.CheckZone,"读取实际余额和地图 "+input.Message);
        var e=input.Scenario!;
        var normal=RoutePlanner.Plan(e);var hunt=e with{Mode=Intent.Pursuit};
        var fight=RoutePlanner.Plan(hunt);
        string Show(Expedition x,Journey? j=null,bool pending=false)=>Turn.Contrast(x,j??normal.Best,pending,run.Bag);
        ok(normal.Best.End==Stop.Depart&&fight.Best.End==Stop.Pursuit&&fight.Best.Steps.Single().Kind==Bento.Strategy.Place.Fight,"均衡出门与主动多打一场");
        ok(Show(e).Contains("轮子到2行1列")&&Show(e).Contains("攻速")&&Show(hunt,fight.Best).Contains("2行5列"),"对照中分别指明已见目标");
        foreach(var x in new[]{e with{Mode=Intent.Rush},e with{Mode=Intent.Preserve},e with{Energy=null},e with{Energy=0},
            e with{Energy=2},e with{Life=1},e with{Shield=null},e with{Risk=2},e with{Risk=3},e with{NeedCrossing=true},
            e with{Rescue=true},e with{Priority=1},e with{Reroll=true},e with{LastFree=true},e with{Charge=Toll.Life},
            e with{Overloaded=true},e with{Parts=Array.Empty<Stock>()},e with{Parts=new[]{new Stock(Gear.Wheels,0)}},e with{Parts=new[]{new Stock(Gear.Prosthesis,1)}}})
            ok(Show(x)=="","换条件不硬推 "+x.Mode+" "+x.Energy+" "+x.Risk);
        ok(Show(e with{Cells=e.Cells.Select(z=>z.Type==Bento.Strategy.Place.Merchant?z with{Done=false}:z).ToArray()})=="","另一种模式优先商店时不编造战斗");
        ok(Show(e,null,true)==""&&Show(e,normal.Best with{Fog=1})==""&&Show(e,normal.Best with{Steps=Array.Empty<Move>()})=="","空方案与迷雾不推");
        var first=normal.Best.Steps.Single();
        foreach(var step in new[]{first with{Uncertain=true},first with{Restore=1},first with{Price=0},first with{Energy=1},
            first with{Land=e.Here},first with{Targets=1},first with{Life=1},first with{Shield=1},first with{Slot=-1},
            first with{Slot=4},first with{Via=Gear.Walk}}){
            ok(Show(e,normal.Best with{Steps=new[]{step}})=="","拒绝过期落点、余次、资源和未经实读的跨格步行");
        }
        var left=fight.Best.Steps.Single().To;
        ok(Show(e with{Cells=e.Cells.Select((z,i)=>i==left?z with{Done=true}:z).ToArray()})=="","先前打过不可再领");
        ok(Show(e with{Cells=e.Cells.Select((z,i)=>i==left?z with{Type=Bento.Strategy.Place.UnknownFight}:z).ToArray()})=="","未知作战不当普通");
        const string label="参谋 · 追猎取舍";
        MainRoute();tap("本局参谋");tap("参谋 · 路线");ShowTestLine(label,1100,670);
        ok(EvidenceText(label).Contains("2行1列"),"左侧为有代价的条件机会");
        page("one-more",1100,670);tap("路线 · 主动追猎");
        ShowTestLine(label,1366,768);ok(EvidenceText(label).Contains("2行5列"),"主动追猎仍可看到离场的办法");
        page("instead-exit",1366,768);tap("路线 · 赶路");
        ok(!EvidenceText(label).Contains("主动追猎"),"赶路不加推追猎");
        ok(run.HudStats["行动力"]=="1"&&run.HudStats["希望"]=="3/15"&&run.Bag.Count==2&&Meal.Parts(run,b).Single().Remaining==1,"比较不扣资源");
    }
}
