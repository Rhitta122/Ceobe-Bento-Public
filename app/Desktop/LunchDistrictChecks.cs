using Bento.Strategy;
using BG=Tide.BossGuide;
using static Tide.LunchCoach;
namespace Tide;

internal static partial class LunchChecks
{
    static void TestDistrict(Action<bool,string> check)
    {
        var r=Start();var board=Map();
        board.edges.RemoveAt(2);
        r.Take(board);var s=Edit(r);
        void OK(bool x,string n)=>check(x,"本层实托邦 · "+n);
        var stage=Catalog.Stages.Single(x=>x.id=="ro6_n_2_1");
        var hard=Catalog.Stages.Single(x=>x.id=="ro6_e_2_1");
        var future=Catalog.Stages.Single(x=>x.id=="ro6_b_6");
        s.Target=stage.id;
        r.HudStats["目标生命值"]="1";r.HudStats["护盾"]="1";
        s.Squad="文明开化";
        Expedition Snap()=>Snapshot(r,board,0).Scenario!;
        Journey Go()=>RoutePlanner.Plan(Snap()).Best;
        r.Bag.Add(new("激进","收藏品"));r.Bag.Add(new("改良","收藏品"));
        OK(Snap().Charge==Toll.None&&Go().ReachesExit&&Snapshot(r,board,0).CheckZone,"旧记录不自动扣费");
        OK(!SetDistrict(r,board,11,1)&&!SetDistrict(r,board,2,5)&&!Same(s,board),"越界数据拒绝");
        OK(SetDistrict(r,board,7)&&Same(s,board)&&!Linked(r,board,stage),"理念不等于确认进入本关");
        s.Affected.Add(Position(board.nodes[1]));
        OK(Snapshot(r,board,0).Scenario==null&&Snapshot(r,board,0).Message.Contains("方针"),"已标格先核方针");
        OK(SetDistrict(r,board,toll:0)&&Go().ReachesExit,"无方针不借用背包");
        SetDistrict(r,board,toll:3);
        OK(Go().End==Stop.None&&NoStep(Snap()).Contains("激进"),"一血不走激进");
        r.HudStats.Remove("目标生命值");OK(!Go().ReachesExit,"未知生命不走激进");
        r.HudStats["目标生命值"]="3";OK(Go().Steps[^1].Life==2,"未强化要付生命");
        SetDistrict(r,board,toll:1);OK(Go().Steps[^1].Coins==11,"改良扣两锭");
        SetDistrict(r,board,toll:2);OK(Go().Steps[^1].Shield==0,"修正扣盾");
        SetDistrict(r,board,toll:4);OK(Go().Steps[^1].Coins==13,"估价不增加余额");
        s.Squad="文明开化·强化";
        foreach(int rule in Enumerable.Range(1,4)){
            SetDistrict(r,board,toll:rule);
            OK(Snap() is {PolicyExempt:true,Civilization:true}&&Go().Steps[^1] is {Coins:13,Shield:1,Life:3},"免疫方针 "+rule);
        }
        SetDistrict(r,board,5,2);
        board.nodes[1].type="诡意行商";
        OK(!CanLink(r,board,stage)&&Snap().MissingShopSlots==3&&
            Go().Score<RoutePlanner.Plan(Snap() with {MissingShopSlots=0}).Best.Score&&Go().Steps[^1].Coins==13,"商店减栏不免疫、不虚扣余额");
        board.nodes[1].type="紧急作战";s.Source=Position(board.nodes[1]);s.Affected.Add(Position(board.nodes[2]));
        s.Squad="文明开化";SetDistrict(r,board,7,3);
        OK(Go().Steps[^1] is {Life:2,Energy:2},"先付费，过源回两点，后续免扣");
        s.Visited.Add(s.Source);
        OK(Go().Steps[^1] is {Life:3,Energy:0}&&!CanLink(r,board,stage),"已清除不二次领取");
        s.Visited.Clear();
        OK(ToggleBattle(r,board,stage)&&Linked(r,board,stage)&&!Linked(r,board,hard),"普通和紧急按关卡隔离");
        var saved=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;
        OK(Linked(saved,saved.Map!,stage)&&Read(saved).Policy==3,"序列化保持本层确认");
        s.Target=future.id;OK(!ToggleBattle(r,board,future),"不套用下层首领");
        s.Target=stage.id;s.AffectedBattle="";
        var normal=Diagnose(r,stage);
        foreach(var (grade,period) in new[]{(-1,0),(0,0),(1,0),(2,1),(5,1),(6,2),(11,2),(12,3),(16,3),(17,0)})
            OK(Period(grade)==period,"保密等级 "+grade);
        foreach(var (grade,phase) in new[]{(2,1),(6,2),(12,3)}){
            r.Difficulty=grade;
            for(int id=1;id<=10;id++){
                SetDistrict(r,board,id,3);
                string hint=DomainHint(id,grade);
                OK(hint.StartsWith(Ideas[id])&&hint.Contains(Season(grade))&&!Linked(r,board,stage),"等级 "+grade+" · "+Ideas[id]);
                bool affected=id is not (5 or 9);
                OK(CanLink(r,board,stage)==affected&&ToggleBattle(r,board,stage)==affected,"作用范围 "+grade+"/"+id);
                var view=Diagnose(r,stage);
                OK(view.Tactics.Any(t=>t.Contains(hint))==affected,"备战 "+grade+"/"+id);
                if(id==7)OK(view.Fit.Needs.Single(x=>x.Role==Role.Income).Weight==28+6*phase,"回费随阶段调整 "+grade);
                if(id==6)OK(view.Fit.Needs.Single(x=>x.Role==Role.Heal).Weight>=33+6*phase,"落地失血 "+grade);
                if(id==4)OK(view.Fit.Needs.Single(x=>x.Role==Role.Guard).Weight>=25+5*phase,"物理承伤 "+grade);
                if(id==5)OK(Snap().MissingShopSlots==phase,"减栏 "+grade);
                if(id==1)OK(view.Fit.Needs.Single(x=>x.Role==Role.Control).Weight>=29+3*phase,"猎犬控制 "+grade);
                if(id==9)OK(Snap().Cells[3].Type==Place.Shortcut,"虚雾不改已确认格 "+grade);
                if(grade<6)OK(Snap().Charge==Toll.None,"低难不扣 "+id);
            }
        }
        r.Difficulty=15;SetDistrict(r,board,7,1);ToggleBattle(r,board,stage);
        var slowed=Diagnose(r,stage);
        OK(slowed.Fit.Needs.Single(n=>n.Role==Role.Income).Weight>normal.Fit.Needs.Single(n=>n.Role==Role.Income).Weight,
            "确认停止点才抬高回费需求");
        OK(Compare(r,slowed,"桃金娘=0").Options[0].Result.Slot!=null,"本局可带低费回费人选");
        OK(ToggleBattle(r,board,stage)&&!Linked(r,board,stage),"撤回生效");
        ToggleBattle(r,board,stage);SetDistrict(r,board,cleared:true);
        OK(!Linked(r,board,stage)&&Snap().Charge==Toll.None&&Go().Steps[^1] is {Coins:13,Energy:0},"手动清源不再续用战斗加权");
        SetDistrict(r,board,cleared:false);
        s.Source="";board.nodes[1].type="羽瞰点";s.Occupied.Add(Position(board.nodes[1]));
        var first=Go().Steps[0];OK(first is {Restore:0,Kind:Place.UnknownFight}&&RouteName(Snap(),board,first)=="流窜居民","占领替代原收益与名称");
        board.nodes[1].type="“居民”据点";OK(!Snap().Cells[1].Occupied,"旧标记不覆盖新据点");
        s.Squad="团结阵线";
        var hire=Compare(r,Diagnose(r,stage),"砾",Voucher.Emergency);
        OK(hire.Hint.Contains("免费刷新")&&hire.Options.Single().Price==4,"免费刷新不免雇佣");
        s.Squad="突击战术";
        var pair=Compare(r,Diagnose(r,stage),"伊内丝",Voucher.Normal);
        OK(pair.Hint.Contains("直升")&&pair.Options.Single().Grade==1,"首招直升按券面，不预设");
        ToggleBattle(r,board,stage);OK(Linked(r,board,stage),"换位置前已关联");
        var later=Map();later.nodes[0].current=false;later.nodes[1].current=true;r.Take(later);
        OK(!Linked(r,later,stage)&&s.AffectedBattle==""&&s.Stale&&s.Idea==7&&s.Policy==1&&s.Occupied.Count==0,"位置变化清掉战斗和占领，不抹本层");
        var other=Map();other.floor=3;r.Take(other);
        OK(s.Source==""&&s.Idea==0&&s.Policy==-1&&s.Affected.Count==0&&!SetDistrict(r,board,1),"换层、拒绝旧面板");
        other.source="构型预览";OK(!SetDistrict(r,other,1),"模板不得登记实况");
    }
}
