using BG=Tide.BossGuide;
namespace Tide;

// All maps use the bottom-left as (0,0). Spawn indices are scoped to either routes or extras.
internal static class IceIntel {
    internal const string Captain="enemy_1327_cbrokt_2", Wood="ro3_b_5", Hollow="ro3_b_5_b", Sentinel="ro3_b_6_b", Sand="ro3_b_7", Eternal="ro3_b_7_b", Will="ro3_b_4", Statue="ro3_b_4_b";
    internal record Stats(double hp,double atk,double defense,double resistance,double weight,double speed,double? aspd,double? radius);
    internal record Normal(string mode,string damage,bool? ground,bool? air,string? priority,double period,int? hits,int? targets);
    internal record Skill(string name,string trigger,string detail,string? damage,double? radius,bool? ground,bool? air,string? priority,double? duration,double? period,int? phase);
    internal record Movement(string method,string style,double speed);
    internal record Order(string cmd,int[]? at,double? time,double[]? offset,bool random,double? distance);
    internal record Section(int op,int[][] points);
    internal record Route(string motion,int[] start,int[] end,double[] spread,double[] offset,Order[]? commands,int[][]? walk,Section[]? sections=null) {
        public Order[] Steps=>commands??Array.Empty<Order>();
        public int Waits=>Steps.Count(q=>q.cmd.StartsWith("WAIT"));
        public int Transfers=>Steps.Count(q=>q.cmd=="APPEAR_AT_POS");
        public bool Offset=>spread.Any(v=>v!=0)||offset.Any(v=>v!=0)||Steps.Any(v=>v.random||v.offset!=null||v.distance>0);
    }
    internal record Spawn(int wave,int fragment,int index,int route,int count,double delay,double interval,double? fromWave,
        string? branch,string? hidden,string? group,string? pack,bool specialCount,bool dontBlock,bool blankOption=false,bool anchor=false) {
        internal int Instance{get;init;}=-1;
        public bool Road=>branch==null&&hidden=="bossrelic";
        public bool Extra=>branch!=null;
        public double Lag=>Math.Max(Instance,0)*interval;
        public double? Start=>fromWave+Lag;
        public string Member=>count>1&&Instance>=0?$"第 {Instance+1}/{count} 只":$"× {count}";
        public IEnumerable<Spawn> Unroll(){
            if(count==1){yield return this;yield break;}
            for(int n=0;n<count;n++)yield return this with{Instance=n};
        }
        public bool Optional=>Extra||hidden!=null||group!=null||pack!=null;
        public string Number=> (Extra?"B":"R")+route;
        public string Scope=>Road?"路网额外":Extra?"触发分支":hidden!=null?"隐藏组":group!=null||pack!=null?"随机候选":"主波固定";
        public string Source=>Extra?$"分支 {branch} · 阶段 {fragment+1}":$"波 {wave+1} · 段 {fragment+1}";
        public string Head=>Source+"   /   "+Number+" "+Member;
        public string Timing {
            get {
                string s=Extra?$"触发后，该阶段内延迟 {delay+Lag:0.##} 秒":
                    Start.HasValue?$"相对波内起点 {Start:0.##} 秒":$"本段延迟 {delay+Lag:0.##} 秒";
                return s+(count>1?$"  ·  间隔 {interval:0.##} 秒":"")+
                    (Road?"  ·  需路网":hidden!=null?"  ·  条件 "+hidden:"")+(group!=null?"  ·  随机组 "+group:"")+(pack!=null?"  ·  包 "+pack:"")+
                    (blankOption?"  ·  该组也可不出敌人":"")+(specialCount?"  ·  特殊计数":"")+(dontBlock?"  ·  不阻塞下一波":"");
            }
        }
    }
    internal record Foe(string id,string name,string rank,string source,int level,Stats baseStats,Stats local,Normal? normal,Movement move,int life,
        Skill[]? skills,string[]? immune,string[]? comments,string[]? modeChange,string? @ref,int revision,int? blockCost,
        int? min,int? max,Spawn[] schedule,bool skipCounter,bool extra,bool disputed) {
        public Skill[] Known=>skills??Array.Empty<Skill>();
        public bool Air=>move.method=="FLY";
        public bool CanFly=>Air||id.StartsWith("enemy_1327_")||id.StartsWith("enemy_1172_")||id.StartsWith("enemy_2004_");
        public bool Blink=>move.style=="闪现";
        public bool Immobile=>move.style.StartsWith("自缚");
        public string DisplayCount=>(!extra&&schedule.Any(q=>q.Road)?"基础 ":"")+Count;
        public string Count=>extra?(schedule.Any(q=>q.Extra)?"分支":schedule.All(q=>q.hidden!=null)?"条件":"可选"):
            (disputed?"参考 ":"")+"× "+(min==max?min.ToString():min+"–"+max);
        public string Role=>rank=="BOSS"?"领袖":rank=="ELITE"?"精英":"普通";
        public IEnumerable<string> Notes=>(modeChange??Array.Empty<string>()).Concat(comments??Array.Empty<string>());
        public string Basic {
            get {
                if(normal==null)return "无普攻";
                string range=local.radius.HasValue?$" · 射程 {local.radius:0.###} 格":normal.mode=="MELEE"?" · 近战":"";
                string air=normal.air==false?" · 不对空":normal.air==true?" · 可对空":"";
                string n=normal.targets is >1?$" · 至多 {normal.targets} 个目标":"";
                return normal.damage+range+air+n;
            }
        }
    }
    internal record Area(string[] grid,int[][]? devices,int limit,double initial,Route[] routes,Route[]? extras,int[][]? trees=null) {
        public bool Tree(int[] pt)=>trees?.Any(x=>x.SequenceEqual(pt))==true&&devices?.Any(x=>x.SequenceEqual(pt))==true;
        public Route Path(Spawn q)=>q.Extra?extras![q.route]:routes[q.route];
        public char Tile(int[] at)=>grid[grid.Length-1-at[0]][at[1]];
    }
    internal record StageData(string id,string layout,string name,string kind,bool emergency,string? bonus,int[] open,int[][]? banned,string[]? warnings,Foe[] entries) {
        public Area Terrain=>All.layouts[layout];
        public Foe Primary=>entries.FirstOrDefault(p=>!p.extra&&p.rank=="BOSS")??entries.First(p=>!p.extra);
        public bool Banned(int[] pt)=>banned?.Any(p=>p.SequenceEqual(pt))==true;
        public int Floor(int current)=>open.Contains(current)?current:0;
        public Foe[] Main=>entries.Where(p=>!p.extra).ToArray();
    }
    internal record Shelf(int schema,int[] grades,Dictionary<string,StageData> stages,Dictionary<string,Area> layouts);
    static readonly Lazy<Shelf?> content=new(()=>{
        try{
            var db=Catalog.Read<Shelf>("data/sami/intel.json");
            if(db.schema!=1||db.grades.Length!=16||db.layouts.Count!=63||db.stages.Count!=99)return null;
            foreach(var (id,row) in db.stages){
                if(row.id!=id||!db.layouts.TryGetValue(row.layout,out var layout)||!row.entries.Any(p=>!p.extra))return null;
                foreach(var p in row.entries)foreach(var a in p.schedule){
                    if(a.route<0||a.route>=(a.Extra?layout.extras?.Length??0:layout.routes.Length))return null;
                }
            }
            return db;
        }catch(Exception e) when(e is JsonException or IOException or InvalidOperationException or ArgumentException or NullReferenceException or UnauthorizedAccessException){
            return null;
        }
    });
    internal static Shelf All=>content.Value??throw new InvalidDataException("萨米敌情资料缺失或版本不符。");
    internal static StageData? Find(string id)=>Catalog.Sami?content.Value?.stages.GetValueOrDefault(id):null;
    internal static Stage[] Correct(Stage[] input)=>input.Select(s=>s.id=="ro3_e_2_2"
        ?s with{enemies=s.enemies.Select(e=>e.id=="enemy_1327_cbrokt"?e with{id=Captain,name="弧光突击队队长"}:e).ToArray()}:s).ToArray();
    internal static double? Growth(int difficulty,int floors)=>difficulty is >=0 and <=15&&floors is >=1 and <=7?
        Math.Pow(1+All.grades[difficulty]/100d,floors):null;
    internal static string[] Modifiers(int n,Foe q){
        var a=new List<string>();
        if(n<0||n>15)return a.ToArray();
        if(n>=4&&q.rank=="ELITE")a.Add("精英攻击 +10%");
        if(n>=5)a.Add("攻、生 +5%");
        if(n>=7)a.Add("防 +10%");
        if(n>=8)a.Add("物法减伤 5%");
        if(n>=9)a.Add("部署上限 −1");
        if(n>=10)a.Add("攻 +10%");
        if(n>=11&&q.rank=="BOSS")a.Add("领袖物法减伤 5%");
        if(n>=13&&q.rank is "ELITE" or "BOSS")a.Add("精英及领袖物法减伤 5%");
        if(n>=14)a.Add("防、生 +5%");
        if(n>=15)a.Add("攻、防、生 +10%");
        return a.ToArray();
    }
    internal static string Cell(int[] p)=>((char)('A'+p[0])).ToString()+(p[1]+1);
    internal static string Coord(int[] p)=>Cell(p);
    internal static string Describe(Order op)=>op.cmd switch{
        "WAIT_FOR_SECONDS"=>$"原地等待 {op.time:0.##} 秒",
        "WAIT_CURRENT_FRAGMENT_TIME"=>$"等到本段 {op.time:0.##} 秒",
        "DISAPPEAR"=>"离场",
        "APPEAR_AT_POS"=>"再出现 "+Coord(op.at!),
        "MOVE"=>"移至 "+Coord(op.at!)+(op.random?"  ·  随机偏移":IceMotion.Displacement(IceMotion.Place(op.at!,op.offset),op.at!)),
        _=>"特殊指令"
    };
    internal static string Hint(StageData z,Foe p){
        if(z.id==Sentinel){
            if(p.Blink)return "先护右门和中路。确认克雷松停在火力内，再点中央设施破无敌。首次击倒会放行当前波，另一侧保留清杂技能。";
            if(p.id.StartsWith("enemy_1175_"))return "右侧与中上方都能来影刃。右门外留反隐或能扛法伤的阻挡，漏一名扣 2。";
            if(p.id.StartsWith("enemy_1070_"))return "第二波从上方进场。用非核心单位先接第一发，主力和治疗避开周围八格。";
            if(p.Air)return "检查上下两路对空。物理主力先看御4，法术主力先看护障·P。留意已污染的高台。";
        }
        if(z.id==Wood){
            if(p.rank=="BOSS")return "先布后段接力。血线 70% / 40% / 10% 各触发 3 秒，连续跨线会延长。等冲刺结束再阻挡、开爆发。";
            if(p.id=="enemy_1042_frostd")return "左侧空中入口有两批寒霜。用前置对空截下，主力和治疗尽量别同时落进光环。";
            if(p.id.StartsWith("enemy_1067_"))return "提前在阻挡位外清虫，爆点离主力和奶位至少两格。破冰者到达前检查冻结。";
        }
        if(z.id==Hollow){
            if(p.rank=="BOSS")return "木裂从右上 G12 出发，先下行再折回中路，最后绕向左上。观察 70%、40%、10% 血线，冲刺时不要靠阻挡或冻结留住它。";
            if(p.id=="enemy_1112_emppnt_2")return "左侧还有空中先兆者。炮击锁定后约 3 秒落在原处，半径 1.2 格。撤掉诱饵后也别马上补同格。";
            if(p.id=="enemy_1091_mdhmmr_2")return "右上入口也出践行者组长。先看法术屏障，别把右侧受击或最后一人直接判成木裂。";
        }
        if(z.id is Sand or Eternal){
            if(p.id=="enemy_2057_smkght")return "左侧的大地之鞭交替停在 E2 和 D2，各 5 次，每次参数 3 秒。末段在上路 G5 重现，走到 G6 后脚本等 10 秒，再进 G7。高防且会叠攻，先看法伤和能否断开接战。";
            if(p.id=="enemy_2058_smlion")return "右侧的历法之王受阻能瞬移。D12 和 E12 各有 5 次 3 秒停留。末段在上路 G9 重现，走到 G8 后脚本等 10 秒，再进 G7。高法抗，选能覆盖 G8 的物理输出，后方留接力。";
        }
        return p.Notes.FirstOrDefault()??(p.CanFly?"确认对空覆盖整段。只靠地面阻挡有漏怪风险。":
            p.blockCost>1?$"至少留出 {p.blockCost} 点空闲阻挡。":p.blockCost==0?"无法阻挡，提前看路径与目标。":
            p.normal?.damage=="法术"?"接敌先看法抗与治疗。":p.normal?.mode=="MELEE"?"核对阻挡位与治疗覆盖。":"先看技能的目标和触发条件。");
    }
}

