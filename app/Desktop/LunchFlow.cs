using Bento.Strategy;
using System.Security.Cryptography;
using System.Text;
namespace Tide;

internal static partial class LunchCoach
{
    internal record Part(int Index,string Name,Gear Gear,int Max,int Remaining);
    internal record FlowInput(Board Map,Expedition? Scenario,Part[] Items,string[] Notes,string Message,bool CheckZone=false);
    internal static string RouteName(Expedition e,Board b,Move step)=>
        e.Cells[step.To].Occupied?(step.First?"流窜居民":"林间空地"):
        e.Cells[step.To].Type==Place.Fog&&b.nodes[step.To].type=="羽瞰点"?"羽瞰点待核":
        step.Kind==Place.Clear&&e.Cells[step.To].Type==Place.Clear&&b.nodes[step.To].type=="险路小径"?"已用小径，按经过试算":
        step.Kind==Place.UnconfirmedExit?"出口候选":step.Via==Gear.Express?"诡意行商":b.nodes[step.To].type;
    internal static string NoStep(Expedition e)=>e.Charge==Toll.Life && !e.PolicyExempt &&
        e.Life is null or <=1 && e.Cells.Any(c=>c.Affected)?"先核生命、激进与连线":"请核对连线和移动条件";
    internal static string Point(Spot n)=>(n.row+1)+"行"+(n.col+1)+"列";
    internal static string Position(Spot n)=>n.row+"/"+n.col;
    internal static readonly string[] PartsNames={"步行","报废轮子","报废假肢","标准引擎","重弹簧","气垫底座","试作外骨骼","小八界",
        "一次性喷气背包","老妈妈的融雪","坎诺特的触须","结构性原理","“简易遥控器”","紧急逃生座椅","力反馈方向盘","鸣笛","坎诺特特快"};
    static string Hash(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    internal static string Shape(Board b)=>Hash(b.floor+"|"+b.template+"|"+
        string.Join(",",b.nodes.Select(Position).OrderBy(v=>v,StringComparer.Ordinal)));
    internal static string Current(Board b)=>Shape(b)+"|"+(b.Here==null?"?":Position(b.Here));
    internal static string Kit(Run r,Board b)=>KitStamp(r.Bag,b);
    static string KitStamp(IEnumerable<Goods> bag,Board b)=>Hash(Current(b)+"|"+string.Join("|",bag.Select((v,i)=>
        v.type=="零件"&&!v.used?i+"."+v.id+"."+v.name:"").Where(v=>v!="")));

    // A different part can occupy the same index with the same name and ID.
    // Compare the actual records during the edit, before saving. Never migrate
    // charges by name or restore an old kit just because its shape reappears.
    internal static void EditWithParts(Run r,Action<Run> update,int appraised=-1)
    {
        if(!Black||r.Lunch is not {Parts.Count:>0} s||s.Topic!=Catalog.Topic){
            update(r);return;
        }
        var prior=r.Bag.ToArray();
        string stamp=s.Stock;
        update(r);
        if(!ReferenceEquals(r.Lunch,s)||s.Stock!=stamp||s.Parts.Count==0||
            prior.SequenceEqual(r.Bag,ReferenceEqualityComparer.Instance))return;
        if(r.Map is not {} b||stamp!=KitStamp(prior,b)){
            s.Parts.Clear();s.Stock="";return;
        }
        foreach(int i in s.Parts.Keys.ToArray()){
            if(i>=0&&i<prior.Length&&i<r.Bag.Count&&prior[i] is {type:"零件",used:false} old){
                var now=r.Bag[i];
                if(ReferenceEquals(old,now)||i==appraised&&(old with{value=now.value})==now)continue;
            }
            s.Parts.Remove(i);
        }
        s.Stock=s.Parts.Count>0?Kit(r,b):"";
    }
    internal static bool Same(LunchSettings s,Board b)=>s.Stamp==Shape(b);

    // A completed choice on the current tile is not evidence about any other exit.
    internal static string TrailKey(Board b)
    {
        string Join(IEnumerable<int[]> links)=>string.Join(";",links.Select(z=>string.Join("/",z)).OrderBy(z=>z,StringComparer.Ordinal));
        return Hash(Current(b)+"|"+string.Join(";",b.nodes.Select(z=>Position(z)+":"+z.type))+"|"+Join(b.edges)+"|"+Join(b.inferred));
    }
    internal static bool Declined(LunchSettings s,Board b)=>s.DeclinedTrail!=null&&b.Here?.type=="险路小径"&&
        Same(s,b)&&s.DeclinedTrail==TrailKey(b);
    internal static bool SameTrail(Run r,Board b)=>!ChainLocked(r)&&LocalMap(r,b)&&b.Here?.type=="险路小径"&&
        r.Map?.Here?.type=="险路小径"&&TrailKey(b)==TrailKey(r.Map);
    internal static bool ToggleTrail(Run r,Board b){
        if(!SameTrail(r,b))return false;
        var s=Edit(r);Stamp(s,b);
        s.DeclinedTrail=Declined(s,b)?null:TrailKey(b);
        return true;
    }
    static bool CanOccupy(Place p)=>!p.CanRevisit()&&!p.IsExit()&&p is not (Place.Stronghold or Place.UnconfirmedExit);
    internal static bool JobSpent(Run r,Board b,Spot target,out bool hostile){
        hostile=false;
        if(!Black||target.current||r.Lunch==null||!LocalMap(r,b))return false;
        var s=Read(r);
        if(!Same(s,b))return false;
        var id=Position(target);var kind=Node(target.type);
        if(!CanOccupy(kind))return false;
        var local=r.Map!.nodes.FirstOrDefault(x=>Position(x)==id);
        if(local==null)return false;
        // A window can retain a scout icon after the player corrected it.
        // Honour an explicit enemy mark, not the disputed thumbnail's reward.
        if(local.type!=target.type&&!(target.type=="羽瞰点"&&s.Occupied.Contains(id)&&
            CanOccupy(Node(local.type))))return false;
        hostile=s.Occupied.Contains(id);
        return hostile||s.Visited.Contains(id);
    }
    // A retained icon cannot confirm another refund after this tile was our position.
    // Read only the continuous history of this board. Never infer victory or write Visited.
    internal static void ConfirmWindowPosition(Run r,Board b)
    {
        if(!Black||r.Map is not {WindowAtManualPosition:false} stored||
           b.source!="窗口识别"||b.Here==null||b.Here.manual||!(stored.source=="手动校正"&&stored.Here is {manual:true}||stored.source=="截图导入")||
           !LocalMap(r,b)||stored.Signature()!=b.Signature())return;
        stored.WindowAtManualPosition=true;
    }
    // A remote leaf can drop out during a scroll. Only use a unique, well-
    // supported layout to WITHHOLD a second scout credit. Never transfer
    // roads, occupations or visits, or infer that a player won a fight.
    static HashSet<string>? StableScoutArea(Board map)
    {
        if(map.inferred.Count!=0||map.nodes.Select(n=>(n.row,n.col)).Distinct().Count()!=map.nodes.Count||
           map.nodes.Any(n=>n.row<0||n.col<0))return null;
        var roads=new HashSet<(int,int,int,int)>();
        static (int,int,int,int) Pair(int a,int b,int c,int d)=>
            a<c||a==c&&b<d?(a,b,c,d):(c,d,a,b);
        foreach(var e in map.edges){
            var a=map.nodes[e[0]];var b=map.nodes[e[1]];
            if(!roads.Add(Pair(a.row,a.col,b.row,b.col)))return null;
        }
        Layout? match=null;
        foreach(var layout in Catalog.Maps){
            if(layout.floor!=map.floor||roads.Count>layout.edges.Length)continue;
            if(layout.edges.Count(e=>roads.Contains(Pair(e[0][0],e[0][1],e[1][0],e[1][1])))!=roads.Count)continue;
            // A larger layout can contain every visible road and still miss the
            // 75 percent cutoff. It remains a competing explanation.
            if(match!=null||4*roads.Count<3*layout.edges.Length)return null;
            match=layout;
        }
        if(match==null||match.id!=map.template)return null;
        // All incident roads of the actual tile must still be visible.
        var stable=new HashSet<string>();var partial=new HashSet<string>();
        foreach(var e in match.edges){
            int ar=e[0][0],ac=e[0][1],br=e[1][0],bc=e[1][1];
            var add=roads.Contains(Pair(ar,ac,br,bc))?stable:partial;
            add.Add(ar+"/"+ac);add.Add(br+"/"+bc);
        }
        stable.ExceptWith(partial);return stable;
    }
    internal static HashSet<string> PriorScoutStops(Run r,Board b)
    {
        var prior=new HashSet<string>(StringComparer.Ordinal);
        // A matching screenshot may display prior window evidence, never create it.
        if(b.source is not ("窗口识别" or "手动校正" or "截图导入")||!b.nodes.Any(p=>!p.current&&p.type=="羽瞰点")||!LocalMap(r,b))
            return prior;
        var pending=b.nodes.Where(p=>!p.current&&p.type=="羽瞰点").Select(Position).ToHashSet();
        var grid=b.nodes.Select(p=>(p.row,p.col)).ToHashSet();
        static (int,int,int,int) Road(Board x,int[] e){
            var a=x.nodes[e[0]];var z=x.nodes[e[1]];
            return a.row<z.row||a.row==z.row&&a.col<z.col?
                (a.row,a.col,z.row,z.col):(z.row,z.col,a.row,a.col);
        }
        HashSet<(int,int,int,int)>? streets=null;
        bool SameRoads(Board x){
            if(ReferenceEquals(x,b))return true;
            if(x.edges.Count!=b.edges.Count)return false;
            streets??=b.edges.Select(e=>Road(b,e)).ToHashSet();
            return streets.Count==b.edges.Count&&streets.SetEquals(x.edges.Select(e=>Road(x,e)));
        }
        Board? newer=null;
        HashSet<string>? stable=null;
        for(int i=r.Steps.Count-1;i>=0&&pending.Count>0;i--){
            var step=r.Steps[i];
            if(step.floor!=b.floor)break;
            if(step.board is not {} past)continue;
            if(past.floor!=b.floor||past.template!=b.template||past.rewrite||past.Garden!=null||past.MindMap!=null||
               !past.Valid())break;
            if(past.nodes.Count!=grid.Count||!grid.SetEquals(past.nodes.Select(p=>(p.row,p.col)))||!SameRoads(past)){
                stable??=StableScoutArea(b);
                if(stable==null||StableScoutArea(past) is not {} previous)break;
                pending.IntersectWith(stable);pending.IntersectWith(previous);
                if(pending.Count==0)break;
            }
            // Neither a screenshot nor an unlocated frame proves a move.
            // Skip it without erasing earlier evidence for this exact grid.
            if((past.source=="截图导入"&&!past.WindowAtManualPosition)||past.nodes.Count(p=>p.current)!=1){newer=null;continue;}
            if(past.source is not ("窗口识别" or "手动校正" or "截图导入"))break;
            var id=Position(past.Here!);
            // An explicit type correction at an unchanged position resets only that tile.
            // A manual position edit alone is neither evidence of travel nor a reset.
            if(newer?.source=="手动校正"&&Position(newer.Here!)==id){
                foreach(var n in newer.nodes.Where(p=>p.manual&&!p.current&&p.type=="羽瞰点")){
                    var before=past.nodes.FirstOrDefault(p=>p.row==n.row&&p.col==n.col);
                    if(before!=null&&(!before.manual||before.type!=n.type))pending.Remove(Position(n));
                }
            }
            newer=past;
            if((past.source=="窗口识别"&&!past.Here!.manual||past.WindowAtManualPosition)&&pending.Remove(id))prior.Add(id);
        }
        return prior;
    }
    // Current(board) identifies positions, not icon changes within the same grid.
    internal static bool ScoutMatches(Board current,Spot tile)=>current.nodes.Any(p=>
        p.row==tile.row&&p.col==tile.col&&p.type=="羽瞰点");
    static void HoldScoutRefunds(Run r,Board b,Cell[] cells,List<string> notes)
    {
        if(!cells.Any(c=>c.Type==Place.Scout&&!c.Done))return;
        var prior=PriorScoutStops(r,b);
        var latest=r.Map;
        for(int i=0;i<cells.Length;i++){
            if(cells[i] is not {Type:Place.Scout,Done:false} cell||b.nodes[i].current)continue;
            var tile=b.nodes[i];
            bool conflict=latest==null||latest!=b&&!ScoutMatches(latest,tile);
            if(!conflict&&!prior.Contains(Position(tile)))continue;
            cells[i]=cell with{Type=Place.Fog};
            notes.Add(Point(tile)+(conflict?" 羽瞰点还未核实，暂不预加行动力。请按 F5 重读。":
                " 曾是当前位置，暂不预加行动力。确认未用时，在地图把该格改为未知，再改回羽瞰点。"));
        }
    }
    internal static void Moved(Run r,Board? last,Board b)
    {
        Crossed(r,last,b);
        bool moved=last!=null&&Current(last)!=Current(b);
        if(r.Lunch?.DeclinedTrail!=null&&(moved||!b.Valid()||!Declined(r.Lunch,b))){
            r.Lunch.DeclinedTrail=null;
        }
        if(!moved){
            if(MeterChanged(r,last,b)){var changed=Edit(r);changed.Stale=true;changed.AffectedBattle="";}
            return;
        }
        if(r.Lunch==null&&r.GoldOverride==null&&!r.HudStats.Keys.Any(k=>k is "目标生命值" or "希望" or "行动力" or "护盾"))return;
        var s=Edit(r);
        s.Stale=true;
        s.AffectedBattle="";
        s.Parts.Clear();s.Stock="";
        s.Occupied.Clear();
        if(Shape(last!)!=Shape(b))
        {
            ClearDistrict(s);
        }
    }
    internal static Part[] Parts(Run r,Board b)
    {
        var s=Read(r);bool fresh=s.Stock==Kit(r,b);
        var list=new List<Part>();
        for(int i=0;i<r.Bag.Count;i++)
        {
            var x=r.Bag[i];if(x.used||x.type!="零件")continue;
            int key=Array.FindIndex(PartsNames,n=>n.Trim('“','”')==x.name.Trim('“','”'));
            if(key<=0)continue;
            var gear=(Gear)key;
            int max=Travel.Capacity(gear);
            int n=fresh?s.Parts.GetValueOrDefault(i,0):0;
            list.Add(new(i,x.name,gear,max,n>=0&&n<=max?n:0));
        }
        return list.ToArray();
    }
    internal static bool ConfirmPart(Run r,Board b,int index,int charges)
    {
        if(!Black||r.Done||b.floor!=r.Floor||b.source=="构型预览"||r.Map==null||Current(r.Map)!=Current(b))return false;
        var part=Parts(r,b).FirstOrDefault(x=>x.Index==index);
        if(part==null||charges<0||charges>part.Max)return false;
        var s=Edit(r);string key=Kit(r,b);
        if(s.Stock!=key)s.Parts.Clear();
        s.Stock=key;
        if(charges==0)s.Parts.Remove(index);else s.Parts[index]=charges;
        return true;
    }
    internal static int GoldReserve(Run r)
    {
        int reserve=Math.Clamp(Read(r).ReserveGold,0,999)+MarkerReserve(r);
        return Black && r.Floor is 1 or 2 && EndingRoute.Pending(r,r.Floor,false)
            .Any(j=>j.Key=="4.0"&&EndingRoute.Block(r,j.Story)=="")?Math.Max(10,reserve):reserve;
    }
    internal static Place Node(string type)=>type switch {
        "作战"=>Place.Fight,"紧急作战"=>Place.Elite,"“居民”据点" or "据点" or "居民据点"=>Place.Stronghold,
        "狭路相逢"=>Place.Duel,"失与得"=>Place.Trade,"得偿所愿"=>Place.Wish,"诡意行商"=>Place.Merchant,
        "秘境行商"=>Place.Parts,"安全的角落"=>Place.Rest,"羽瞰点"=>Place.Scout,"命运所指"=>Place.Destiny,
        "不期而遇"=>Place.Encounter,"曲折密道"=>Place.Tunnel,"应急助力"=>Place.Hire,"先行一步"=>Place.Dispatch,
        "误入奇境"=>Place.Portal,"未知的凶戾"=>Place.UnknownFight,"未知的诡秘"=>Place.UnknownEvent,
        "空节点" or "起点" or "林间空地"=>Place.Clear,"险路恶敌"=>Place.Guardian,"险路尽头"=>Place.Exit,
        "险路小径"=>Place.Shortcut,"终点"=>Place.UnconfirmedExit,_=>Place.Fog
    };

    // A live zero at a non-exit can end free exploration. Don't infer
    // a stage, a chase result or the next region's actual energy from it.
    internal static bool PursuitHere(Run r,Board? b){
        if(!Black||r.Done||r.PoolHold||ChainLocked(r)||Stat(r,"行动力",false,99)!=0||
           VerifyFirst(r)||b==null||!LocalMap(r,b)||b.Here is not {} at||
           r.Map?.Here?.type!=at.type)return false;
        if(at.type=="险路小径")return Declined(Read(r),b)&&SameTrail(r,b);
        return at.type is not ("险路尽头" or "险路恶敌" or "终点");
    }
    internal const string PursuitNotice="行动力为 0。先核对当前事件、追猎或离场提示，不再安排移动。";
    internal static FlowInput Snapshot(Run r,Board b,Field field){
        var view=Snapshot(r,b,field.Risk);
        if(view.Scenario is not {} scene||view.CheckZone||r.MerchantGone||!Seeking(r,field)||
            r.Map==null||r.Map.Signature()!=b.Signature())return view;
        return view with{Scenario=scene with{Preparing=true}};
    }
    internal static FlowInput Snapshot(Run r,Board b,int risk)
    {
        var notes=new List<string>();
        var items=Parts(r,b);
        FlowInput Hold(string s)=>new(b,null,items,notes.ToArray(),s);
        if(Black&&!r.Done&&r.PoolHold)return Hold(LiveWallet.PoolHint);
        if(!Black||r.Done||!b.Valid()||b.rewrite||b.Garden!=null||b.MindMap!=null||
           b.template is "sami" or "sarkaz" or "sui" ||b.floor!=r.Floor||b.source=="构型预览")
            return Hold("请先读取本局黑流地图，构型预览和历史楼层不参与规划。");
        if(b.nodes.Count(x=>x.current)!=1)return Hold("请在地图上标出唯一的当前位置。");
        if(b.nodes.Any(x=>x.row<0||x.col<0||x.row>120||x.col>120)||b.nodes.Select(Position).Distinct().Count()!=b.nodes.Count)
            return Hold("格位有重叠或超界。请展开地图重读。");
        var s=Read(r);
        if(ChainLocked(r))return Hold("已保护证据，本战不能离开。先完成战斗，转层后重核资源。");
        if(MarkerReserve(r)>0)notes.Add("已另留 50 锭用于定位。实际付款后核实标记与余额。");
        if(VerifyFirst(r))return Hold("位置或余额已变，请核对资源和加工品余次。");
        if(r.Map!=null&&Current(b)!=Current(r.Map))return Hold("现场位置与记录不一致，确认新图和余额后再算。");
        var jobs=EndingRoute.Pending(r,b.floor,false).Where(x=>x.Now.Here(b.floor)&&
            EndingRoute.Block(r,x.Story)=="" && (x.Key=="4.0"||EndingRoute.Delay(r,x,b.floor)=="")).ToArray();
        bool rescuing=jobs.Any(x=>x.Key=="4.0");
        bool cross=jobs.Any(x=>x.Key=="4.1");
        var exits=EndingRoute.ExitHints(b,true);
        if(exits.Count>0)notes.Add("构型提示 "+string.Join("、",exits.Select(Point))+" 可能是出口，先看清图标。");
        bool pinned=Same(s,b);
        bool stay=Declined(s,b)&&SameTrail(r,b);
        if(stay)notes.Add("已选自寻出路。只从当前小径续算，不保留跨层行动力。");
        bool cleared=pinned&&Gone(s);
        int idea=cleared?0:Idea(s,b),rule=Policy(s,b);
        bool eligible=r.Difficulty<0 || r.Difficulty>=6;
        bool protectedSquad=s.Squad=="文明开化·强化";
        int priority=jobs.Aggregate(0,(f,j)=>f|1<<j.Story.Id);
        var cells=b.nodes.Select(t=>{
            string id=Position(t);var p=Node(t.type);
            if(stay&&t.current)p=Place.Clear;
            if(p is Place.Fog or Place.UnknownEvent && exits.Contains(t))p=Place.UnconfirmedExit;
            int aim=0;
            foreach(var j in jobs)
            {
                if(!j.Now.Accept(t.type))continue;
                if(j.Key=="2.0"&&(t.type=="诡意行商"&&(b.floor>3||r.MerchantGone||Gold(r)==0)||t.type=="不期而遇"&&b.floor<2))continue;
                if(j.Key=="4.1"&&(!pinned||s.Crossing!=id))continue;
                aim|=1<<j.Story.Id;
            }
            bool occupied=pinned&&s.Occupied.Contains(id)&&!t.current&&CanOccupy(p);
            bool source=pinned&&s.Source==id&&p==Place.Elite;
            bool done=stay&&t.current||pinned&&(s.Visited.Contains(id)||cleared&&source)&&!occupied;
            return new Cell(t.row,t.col,p,done,occupied,
                pinned&&!cleared&&s.Affected.Contains(id),source&&!cleared,aim);
        }).ToArray();
        HoldScoutRefunds(r,b,cells,notes);
        var marks=b.inferred.Where(x=>x.Length==2).Select(x=>(Math.Min(x[0],x[1]),Math.Max(x[0],x[1]))).ToHashSet();
        var edges=b.edges.Where(x=>!marks.Contains((Math.Min(x[0],x[1]),Math.Max(x[0],x[1]))))
            .Where(x=>Math.Abs(cells[x[0]].Row-cells[x[1]].Row)+Math.Abs(cells[x[0]].Column-cells[x[1]].Column)==1)
            .Select(x=>new Road(x[0],x[1])).ToArray();
        if(edges.Length<b.edges.Count)notes.Add("跳过 "+(b.edges.Count-edges.Length)+" 条推测或跨格连线。");
        bool has(string n)=>Has(r,n);
        bool active=cells.Any(c=>c.Affected);
        if(eligible && active && rule<0 && !protectedSquad)
            return Hold("影响格已标。请在本局设置核对本层方针，没有时选「无方针」。");
        var charge=!cleared && eligible && rule>0?(Toll)rule:Toll.None;
        if(!cleared && rule<0 && eligible && !protectedSquad && (has("激进")||has("改良")||has("修正")||has("增益")))
            notes.Add("记录里有方针。请核对本层和影响格，旧层记录不参与扣费。");
        if(cleared)notes.Add("理想源已清除，本层后续不再扣方针费用。");
        else if(idea>0)notes.Add(DomainHint(idea,r.Difficulty));
        if(idea==5&&active&&Period(r.Difficulty)>0)notes.Add("受影响商店的选货优先级略降，不改变余额。");
        if(s.Squad is "文明开化" or "文明开化·强化" or "团结阵线")notes.Add(BandHelp(s));
        if(pinned&&!cleared&&s.Source!=""&&!cells.Any(c=>c.Source))notes.Add("理想源位置已变，先确认紧急作战格。");
        var usable=items.Where(z=>z.Remaining>0&&z.Gear!=Gear.Randomizer).ToArray();
        if(usable.Length>32)return Hold("确认的加工品超过 32 件，请核对零件箱。");
        if(items.Any(z=>z.Remaining==0))notes.Add("未填余次的加工品不计入路线，出售估价不等于使用次数。");
        if(items.Any(z=>z.Gear==Gear.Randomizer))notes.Add("小八界落点随机，不当作定向跳跃。");
        if(rescuing)notes.Add("一、二层走险路尽头救人，预留 10 锭。到点后再确认信物。");
        if(cross)notes.Add("熄日余径要跨区。请先在图上标明正确的命运所指，核对返程工具。");
        if(r.Difficulty>=14)notes.Add("猎犬漏进目标点还扣行动力。当前按不漏怪计算。");
        if(cellWith(Place.Stronghold)||cells.Any(c=>c.Occupied))notes.Add("流窜居民会移动。每步核对新占领位置。");
        bool cellWith(Place k)=>cells.Any(c=>c.Type==k);
        if(charge!=Toll.None&&!protectedSquad)notes.Add(charge==Toll.Appraisal?
            "增益只提高自然物估价，不直接增加可用锭。":active?"按已标影响格逐次扣费。清除理想源后停止。":"还没标影响格，方针费用未计。");
        if(has("“全知者盲区”"))notes.Add("全知者盲区会重置未经过的节点，只看眼前一步。");
        var box=ForestExchange.Read(r);
        if(box.Mismatch)return Hold("零件箱件数与记录不一致。核对新增和已用的零件，再更新本局的当前件数和总容量。");
        int? capacity=box.Limit;
        var e=new Expedition{
            Cells=cells, Roads=edges, Floor=b.floor, Here=b.nodes.FindIndex(v=>v.current), Energy=Stat(r,"行动力",false,99),
            Hope=Stat(r,"希望"),HopeCap=Stat(r,"希望",true),Life=Life(r),Shield=Shield(r),Coins=Gold(r),
            Difficulty=r.Difficulty,Reserve=GoldReserve(r),SaveHope=Math.Clamp(s.ReserveHope,0,999),
            Risk=risk,Priority=priority,Rescue=rescuing,NeedCrossing=rescuing||cross,
            Stored=Math.Clamp(s.Saved,0,99),Vessels=s.Vessels,Civilization=protectedSquad||s.Squad=="文明开化",PolicyExempt=protectedSquad,
            MissingShopSlots=idea==5?Period(r.Difficulty):0,
            Parts=usable.Select(x=>new Stock(x.Gear,x.Remaining)).ToArray(),
            LastFree=has("果腹"),Breaks=has("祭日之契"),Reroll=has("“全知者盲区”"),
            Drain=r.Bag.Count(t=>!t.used&&t.name=="生逝"),Charge=charge,
            BonusTrade=has("涂装阿戈尔"),BonusWish=has("涂装佩洛"),BonusRest=has("涂装坎诺特"),
            BonusCombat=has("涂装黎博利"),BonusScout=has("洛伦茨之眼"),BonusCoin=has("“换心联结”"),
            Overloaded=r.Bag.Count(t=>t.type=="零件"&&!t.used)>capacity,Mode=s.Style
        };
        bool checkZone=!cleared&&eligible&&!protectedSquad&&
            (rule<0&&(idea>0||has("激进")||has("改良")||has("修正")||has("增益"))||rule>0&&!active);
        return new(b,e,items,notes.ToArray(),"",checkZone);
    }
}
