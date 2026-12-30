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
        // Ordinary occupied tiles lose the underlying event. Test this separately
        // from the scout exception, using the same position and occupation mark.
        board.nodes[1].type="安全的角落";
        var ordinary=Go().Steps[0];OK(ordinary is {Restore:0,Kind:Place.UnknownFight,Uncertain:true}&&RouteName(Snap(),board,ordinary)=="流窜居民","占领替代原收益与名称");
        board.nodes[1].type="羽瞰点";
        var first=Go().Steps[0];OK(first is {Restore:1,Kind:Place.UnknownFight,Uncertain:true}&&RouteName(Snap(),board,first)=="流窜居民","被占羽瞰点首访回 1，仍需战斗");
        {
            var scout=Start();var site=Map();site.edges.RemoveAt(2);site.nodes[1].type="羽瞰点";
            scout.Take(site);EndingRoute.Set(scout,new[]{4});
            var state=Edit(scout);Stamp(state,site);var mark=Position(site.nodes[1]);
            state.Occupied.Add(mark);scout.HudStats["行动力"]="1";
            string Hint()=>EndingRoute.Flow(scout,site);
            Expedition Next()=>Snapshot(scout,site,0).Scenario!;
            var p=RoutePlanner.Plan(Next()).Best;
            OK(p.ReachesExit&&p.Fights==1&&p.Fog==1&&p.EndEnergy==0&&p.Steps[0].Energy==1&&
               Hint().Contains("首访羽瞰点")&&Hint().Contains("流窜居民")&&!Hint().Contains("可能缺"),"占据时可走两格，结局页同步核账");
            scout.HudStats["行动力"]="0";
            OK(RoutePlanner.Plan(Next()).Best.Steps.Length==0&&Hint().Contains("可能缺"),"羽瞰点不能预支行动力");
            scout.HudStats["行动力"]="1";state.Occupied.Clear();state.Visited.Add(mark);
            OK(!RoutePlanner.Plan(Next()).Best.ReachesExit&&Hint().Contains("可能缺"),"已完成羽瞰点不再回行动力");
            state.Visited.Clear();
            var obsolete=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(site))!;
            site.nodes[1].type="安全的角落";
            OK(!EndingRoute.Flow(scout,obsolete).Contains("首访羽瞰点")&&
               Snapshot(scout,obsolete,0).Scenario!.Cells[1].Type==Place.Fog,"同位旧图标不得预支");
            state.Occupied.Add(mark);
            OK(RoutePlanner.Plan(Next()).Best.Steps[0] is {Restore:0,Kind:Place.UnknownFight}&&
               Hint().Contains("可能缺"),"普通占据点无额外收益");
        }
        {
            var r2=Start();
            Board Frame(int here){
                var m=Map();m.edges.RemoveAt(2);m.nodes[1].type="羽瞰点";m.source="窗口识别";m.auto=true;
                foreach(var n in m.nodes)n.current=false;m.nodes[here].current=true;
                return m;
            }
            r2.Take(Frame(1));var m=Frame(0);r2.Take(m);Balance(r2,"行动力","1");
            EndingRoute.Set(r2,new[]{4});
            bool Credit(Board b)=>RoutePlanner.Plan(Snapshot(r2,b,0).Scenario!).Best.ReachesExit;
            string scoutStateBefore=JsonSerializer.Serialize(r2);
            OK(!Credit(m)&&EndingRoute.Flow(r2,m).Contains("可能缺")&&JsonSerializer.Serialize(r2)==scoutStateBefore,
               "连续窗口折返不重复返还、不改探索记录");
            var screen=Frame(0);screen.source="截图导入";screen.auto=false;
            screen.nodes[3].type="作战";r2.Take(screen);Balance(r2,"行动力","1");
            OK(!Credit(screen)&&EndingRoute.Flow(r2,screen).Contains("可能缺"),"同图导入后桌面与窗口保持同一防重复预算");
            var freshFrame=Frame(0);freshFrame.nodes[3].type="作战";ConfirmWindowPosition(r2,freshFrame);
            OK(!Credit(freshFrame)&&!Credit(screen),"同签名复读不让两处预算分叉");
            var separate=Start();var oldImage=Frame(1);oldImage.source="截图导入";oldImage.auto=false;
            separate.Take(oldImage);separate.Take(screen);
            OK(!PriorScoutStops(separate,screen).Contains("0/1"),"单独导入图片不能证明走过");
            var confirmed=Start();var at=Frame(1);at.source="截图导入";at.auto=false;confirmed.Take(at);
            string imgState=JsonSerializer.Serialize(confirmed);
            ConfirmWindowPosition(confirmed,Frame(0));
            OK(!at.WindowAtManualPosition,"其他位置的窗口不能给导入图背书");
            ConfirmWindowPosition(confirmed,Frame(1));
            OK(at.WindowAtManualPosition&&JsonSerializer.Serialize(confirmed)==imgState,"窗口复核导入位置不落盘");
            var after=Frame(0);confirmed.Take(after);
            OK(PriorScoutStops(confirmed,after).Contains("0/1"),"先导入同位图、后确认真实窗口，折返不重加");
            at.nodes[3].type="作战";
            OK(!at.WindowAtManualPosition,"存图签名更换后不套用旧实证");
            var reset=Frame(0);r2.Take(reset);
            var fixedMap=Frame(0);fixedMap.source="手动校正";fixedMap.nodes[1].manual=true;
            r2.Take(fixedMap);Balance(r2,"行动力","1");
            OK(Credit(fixedMap)&&EndingRoute.Flow(r2,fixedMap).Contains("首访羽瞰点"),"改类型可单格重核");
            var orphan=Start();EndingRoute.Set(orphan,new[]{4});orphan.HudStats["行动力"]="1";
            OK(!RoutePlanner.Plan(Snapshot(orphan,m,0).Scenario!).Best.ReachesExit&&
               EndingRoute.Flow(orphan,m).Contains("可能缺"),"已撤销时，浮栏未入图不能先算返还");
            var manual=Start();var placed=Frame(1);placed.source="手动校正";placed.nodes[1].manual=true;
            manual.Take(placed);
            string priorJson=JsonSerializer.Serialize(manual);
            ConfirmWindowPosition(manual,Frame(0));OK(!placed.WindowAtManualPosition,"不同位置不确认手工点");
            ConfirmWindowPosition(manual,Frame(1));
            OK(placed.WindowAtManualPosition&&JsonSerializer.Serialize(manual)==priorJson,"同位窗口实证只在内存中保留");
            manual.Take(m);Balance(manual,"行动力","1");
            OK(PriorScoutStops(manual,m).Contains("0/1"),"手工位置获窗口确认后再折返不重复返还");
        }
        {
            var overlap=Board.Preview(Catalog.Maps.Single(x=>x.id=="floor-2-08"));
            var similar=Catalog.Maps.Single(x=>x.id=="floor-2-06");
            overlap.source="窗口识别";overlap.auto=true;
            PositionLink(overlap,similar);
            static void PositionLink(Board grid,Layout second){
                grid.edges.RemoveAll(e=>{
                    var a=grid.nodes[e[0]];var b=grid.nodes[e[1]];
                    bool Match(int[] pt,Spot p)=>pt[0]==p.row&&pt[1]==p.col;
                    return !second.edges.Any(z=>Match(z[0],a)&&Match(z[1],b)||Match(z[1],a)&&Match(z[0],b));
                });
            }
            var whole=Board.Preview(Catalog.Maps.Single(x=>x.id=="floor-2-08"));
            whole.source="窗口识别";whole.auto=true;
            var overlapJournal=Start();int checkSpot=whole.nodes.FindIndex(p=>p.type=="未知");
            whole.nodes[checkSpot].current=true;
            overlap.nodes[checkSpot].type=whole.nodes[checkSpot].type="羽瞰点";
            overlap.nodes.First(p=>p.type=="起点").current=true;
            overlapJournal.Take(whole);overlapJournal.Take(overlap);
            OK(overlap.edges.Count==14&&PriorScoutStops(overlapJournal,overlap).Count==0,"十四段相同路也可属于较大的二层构型，不搬用旧位置");
            var r3=Start();
            Board Branch(int row,bool crop){
                var g=Board.Preview(Catalog.Maps.Single(x=>x.id=="floor-2-07"));
                g.source="窗口识别";g.auto=true;
                foreach(var x in g.nodes){
                    x.current=x.row==row&&x.col==0;
                    if(x.row==1&&x.col==0)x.type="羽瞰点";
                }
                if(crop){
                    int drop=g.nodes.FindIndex(x=>x.row==3&&x.col==0);
                    g.nodes.RemoveAt(drop);g.edges.RemoveAll(e=>e.Contains(drop));
                    foreach(var e in g.edges)for(int i=0;i<2;i++)if(e[i]>drop)e[i]--;
                }
                return g;
            }
            r3.Take(Branch(1,false));var small=Branch(0,true);r3.Take(small);
            OK(PriorScoutStops(r3,small).Contains("1/0"),"远端一格消失，仍防止本格重复返还");
            var back=Branch(0,false);r3.Take(back);
            OK(PriorScoutStops(r3,back).Contains("1/0"),"远端复现也不重复返还");
            small.inferred.Add(small.edges[0]);
            OK(!PriorScoutStops(r3,back).Contains("1/0"),"不跨推测线路转移旧格信息");
        }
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
