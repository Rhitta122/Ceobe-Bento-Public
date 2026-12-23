using BG=Tide.BossGuide;
using I=Tide.IceIntel;
namespace Tide;

// Ranges represent the operator's grid footprint, not a promise that a given skill
// can hit or control a particular target. Summons and secondary areas are independent.
internal static class IceReach {
    internal record Skill(string id,string name,int slot,int rank,int unlock,string type,string sp,bool ammo,JsonElement[] levels,string note,int[]? forward=null,int[]? stocks=null,IceEconomy? economy=null) {
        public int Stocks(int level)=>stocks?.Length==levels.Length?stocks[Math.Clamp(level-1,0,levels.Length-1)]:1;
        public int Extension(int level)=>forward?.Length==levels.Length?forward[Math.Clamp(level-1,0,levels.Length-1)]:0;
        public Data At(int i){
            var z=levels[Math.Clamp(i-1,0,levels.Length-1)];
            return new(z[0].GetInt32(),z[1].GetInt32(),z[2].ValueKind==JsonValueKind.Number?z[2].GetDouble():null,z[3].GetString());
        }
        public bool Natural=>sp=="INCREASE_WITH_TIME"&&type!="PASSIVE";
        public string Charge=>sp switch{"INCREASE_WITH_TIME"=>"自动回复","INCREASE_WHEN_ATTACK"=>"攻击回复","INCREASE_WHEN_TAKEN_DAMAGE"=>"受击回复",_=>"特殊触发"};
        public string Use=>type=="PASSIVE"?"被动":type=="MANUAL"?"手动":"自动";
    }
    internal record Data(int initial,int need,double? duration,string? range);
    internal record Actor(string id,string name,string tile,string profession,string[] attack,Skill[] skills,string branch="",int[]? blocks=null){
        public int? BasicBlock(int rank)=>tile=="MELEE"&&branch!="librator"&&blocks?.Length==attack.Length&&rank>=0&&rank<blocks.Length?blocks[rank]:null;
        public string Basic(int rank)=>attack[Math.Clamp(rank,0,attack.Length-1)];
        public Skill[] Allowed(int rank)=>skills.Where(x=>x.rank<=rank).ToArray();
        public int Cap(int rank,Skill? s)=>Math.Min(s?.levels.Length??1,rank>=2?10:rank>=1?7:4);
        public string Title=>name+" · "+(tile=="RANGED"?"高台":"地面");
    }
    internal record Stabilizer(int[] cell,int rank,int sp,int full,double seconds,double charged,string skill,string source){
        public string At=>I.Cell(cell);
        public bool Matches(I.StageData stage){
            if(skill!="sktok_smpow"||source?.Length!=40||cell?.Length!=2||cell[0]!=4||cell[1]!=6||
                stage.Terrain.devices?.Any(p=>p.SequenceEqual(cell))!=true)return false;
            // Reject inconsistent data from a mixed installation. Never fall back to the other variant.
            return (stage.id,stage.layout,rank,sp,full,seconds,charged) switch {
                (I.Sentinel,"level_rogue3_b-6-b",2,20,40,2.5,5)=>true,
                ("ro3_b_6","level_rogue3_b-6",1,40,80,5,10)=>true,
                _=>false};
        }
    }
    internal static Stabilizer? DeviceAt(I.StageData stage){
        var p=Info?.stabilizers?.GetValueOrDefault(stage.layout);
        return p?.Matches(stage)==true?p:null;
    }
    internal record Book(int schema,string version,Dictionary<string,Actor> actors,Dictionary<string,int[][]> ranges,Dictionary<string,Stabilizer>? stabilizers);
    static readonly Lazy<Book?> source=new(()=>{
        try{
            var db=Catalog.Read<Book>("data/sami/footprints.json");
            return db.schema==1&&db.actors.Count>0&&db.ranges.Count>0?db:null;
        }catch(Exception e)when(e is IOException or JsonException or NullReferenceException or InvalidOperationException){return null;}
    });
    public static Book? Info=>source.Value;
    public static string[] Members(Run r,bool team)=>BG.Available(r,team).Where(n=>Info?.actors.ContainsKey(n)==true).ToArray();
    public static bool CanStand(I.StageData z,Actor a,int[] at)=>OpenTile(z,a,at,false);
    static bool OpenTile(I.StageData z,Actor a,int[] at,bool cleared){
        var m=z.Terrain;
        if(at.Length!=2||at[0]<0||at[1]<0||at[0]>=m.grid.Length||at[1]>=m.grid[0].Length||z.Banned(at))return false;
        if(m.devices?.Any(x=>x.SequenceEqual(at))==true&&!(cleared&&m.Tree(at)))return false;
        return a.tile=="RANGED"?m.Tile(at) is 'H' or 'h':m.Tile(at) is '+' or 'g';
    }
    public static (int r,int c) Turn(int[] q,int dir)=>dir switch{
        1=>(q[1],-q[0]),2=>(-q[0],-q[1]),3=>(-q[1],q[0]),_=>(q[0],q[1])};
    public static string[] Faces={"右 →","上 ↑","左 ←","下 ↓"};
    public enum Device { Unknown,Charging,Ready,Charged,Active,Boosted }
    public static readonly string[] DeviceOptions={"设施待核","未就绪","普通就绪","蓄力就绪","已开普通","已开蓄力"};
    // Volatile, per-hand facts. Never use the squad size, the maximum simultaneous count
    // or a first-deployment cost as a substitute for the three current numbers.
    public sealed class Drop {
        public int? Money,Price,Free;
        public bool Exempt;
        public bool Numbers=>Money is >=0 and <=999&&Price is >=0 and <=999&&(Exempt||Free is >=0 and <=99);
        public bool Fits=>Numbers&&Money>=Price&&(Exempt||Free>0);
        public string Summary(){
            if(!Numbers)return "填当前费用、手牌标价和剩余部署位。再部署看本次价格。";
            int rest=Money!.Value-Price!.Value;
            string fee=rest<0?$"还差 {-rest} 费":$"放下后余 {rest} 费";
            string slots=Exempt?"按已核对的不占位处理":Free==0?"还缺 1 个部署位":$"余 {Free-1} 个部署位";
            if(!Fits)return (rest<0?fee:"费用够")+"，"+(!Exempt&&Free==0?slots:"部署位够")+"。先看结算，未计回费或撤回。";
            return fee+"，"+slots+"。还要确认手牌冷却和落点。";
        }
    }
    public sealed class Study {
        public readonly I.StageData Stage;
        public readonly IceMotion Motion;
        public Actor? Unit;
        public int Rank,Level=7;
        int facing;
        public int Direction{get=>facing;set{if(value!=facing){Second.Clear();Lead=Remaining=null;Here=null;}facing=value;}}
        public readonly IceSecondary Second;
        public Skill? Action;
        int[]? cell;
        public int[]? Tile{
            get=>cell;
            set{Here=null;if(value==null||cell==null||!value.SequenceEqual(cell))Lead=Remaining=null;cell=value;}
        }
        public IcePlacement.Slot? Here{get;private set;}
        public double? Current,Lead,Remaining,Rate;
        public void ClearClock()=>Current=Lead=Remaining=Rate=null;
        public bool Attacking,UnknownRank,Team;
        public IceEconomy.Hand? Next;
        public Drop? Hand;
        public void ToggleHand(){
            Next=null;Second.Clear();Hand=Hand==null&&!Motion.Playing&&Unit!=null?new Drop():null;
            ClearClock();
        }
        public Device Facility;
        public Stabilizer? Power=>Motion.Foe.id=="enemy_2056_smedzi"?DeviceAt(Stage):null;
        public bool Open=>Power!=null&&Facility is Device.Active or Device.Boosted;
        public double? Window=>Facility switch{Device.Active=>Power?.seconds,Device.Boosted=>Power?.charged,_=>null};
        public string DeviceText=>Power is not Stabilizer p?"此关的设施参数待核，不估计时间。":Facility switch{
            Device.Charging=>$"未就绪。{p.sp-1}/{p.sp} 也要等按钮变为就绪。",
            Device.Ready=>$"普通已就绪。{p.sp} 点可开 {p.seconds:0.##} 秒，还未破无敌。",
            Device.Charged=>$"满蓄已就绪。{p.full} 点可开 {p.charged:0.##} 秒并清范围内苗圃。",
            Device.Active=>$"已手动标记普通启动。有效时间最多 {p.seconds:0.##} 秒。",
            Device.Boosted=>$"已手动标记蓄力启动。有效时间最多 {p.charged:0.##} 秒。",
            _=>$"{p.At} 设施 · {p.sp} 点开 {p.seconds:0.##} 秒，满蓄 {p.full} 点开 {p.charged:0.##} 秒。"};
        public int? WoodPhase;
        public int? SentinelPhase;
        int order;
        double time;
        bool playing;
        public Study(I.StageData z,IceMotion m){Stage=z;Motion=m;Second=new(this);order=m.Order;time=m.Time;}
        // Manually observed combat state belongs to one visit only. Do not carry it to a replay or a second visit to the same tile.
        public bool Realign(){
            bool reset=Motion.Order!=order||Motion.Playing&&!playing||Motion.Time!=time&&!Motion.Playing;
            bool stale=Next!=null||Here!=null||Second.Picking||Hand!=null||Current!=null||Lead!=null||Rate!=null||Remaining!=null||WoodPhase!=null||SentinelPhase!=null||Facility!=Device.Unknown||Attacking;
            playing=Motion.Playing;order=Motion.Order;time=Motion.Time;
            if(!reset||!stale)return false;
            Next=null;Here=null;Second.Picking=false;Hand=null;ClearClock();WoodPhase=SentinelPhase=null;Facility=Device.Unknown;Attacking=false;
            return true;
        }
        public string[] Choices(Run r)=>Members(r,Team);
        public void Select(Run r,string? who,int preferred=0){
            Next=null;Hand=null;Second.Clear();
            Unit=who==null||!Choices(r).Contains(who)?null:Info?.actors.GetValueOrDefault(who);
            ClearClock();Tile=null;Action=null;Direction=0;Rank=0;UnknownRank=false;
            if(Unit==null)return;
            UnknownRank=BG.Rank(r,Unit.name)<0&&Unit.attack.Length>1;
            Rank=Math.Min(Unit.attack.Length-1,Math.Max(0,BG.Rank(r,Unit.name)));
            // Unknown promotion cannot claim the availability of a promotion-only skill.
            var choices=Unit.Allowed(Rank);
            Pick(preferred>0?choices.FirstOrDefault(x=>x.slot==preferred):null);
        }
        public void Pick(Skill? skill){
            Next=null;Here=null;Second.Clear();Action=skill!=null&&Unit?.Allowed(Rank).Contains(skill)==true?skill:null;
            Level=Math.Min(7,Unit?.Cap(Rank,Action)??1);ClearClock();
        }
        public Data? Data=>Action?.At(Level);
        public bool FieldDrone=>Action?.id=="skchr_gdglow_3";
        public bool Utility=>Unit?.branch=="bearer"&&Action!=null||Action?.id is "skchr_lisa_3" or "skchr_demkni_3" or
            "skchr_cello_3" or "skchr_talr_2" or "skchr_skgoat_2";
        public string UtilityNote=>Action?.id switch{
            "skchr_elysm_2"=>"核对范围内需要反隐、减速或减防的敌人。开技时不阻挡，先安排接手。",
            "skchr_sleach_3"=>"投旗另看地面目标。留意旗帜落点与附近队友，不按普攻试算。",
            "skchr_lisa_3"=>"配合主力覆盖停顿区域。开技停止攻击，另核天赋与主力技能是否接得上。",
            "skchr_demkni_3"=>"核对友方回血与敌人法伤增幅的重叠范围，等法伤主力能打到再交。",
            _=>Unit?.branch=="bearer"?"开技时停止攻击，不阻挡。提前安排后续接敌位。":"技能影响范围只作参考。按实际效果和阶段判断。"
        };
        public bool FieldHeal=>Action?.id=="skchr_agoat2_3";
        public bool Redirect=>Action?.id is "skchr_monstr_3" or "skchr_kalts2_3";
        public bool Healing=>Unit?.profession=="MEDIC"&&Unit.branch!="incantationmedic"&&Action?.id is not ("skchr_folnic_2" or "skchr_kalts2_2" or "skchr_monstr_3");
        public string TargetLimitation=>Action?.id switch{
            "skchr_shu_2" or "skchr_demkni_1" or "skchr_demkni_2" or "skchr_shu_1" or "skchr_nearl_2" or
            "skchr_hmau_2" or "skchr_spot_1" or "skchr_sunbr_2" or "skchr_baslin_2"=>"核对治疗覆盖与我方接敌位，不能用治疗范围推算敌方首击。",
            "skcom_assist_cost[3]" or "skcom_assist_cost[2]" or "skchr_wanqin_2" or "skchr_myrtle_2" or "skchr_sleach_2" or "skchr_jcinta_2"=>UtilityNote,
            "skchr_agoat2_3"=>"全场治疗仅在三技能期间生效。先核对两路友方血量和回转，再决定何时开。",
            "skchr_monstr_3"=>"三技能移到重构体位置。请按实际重构体与阻挡目标判断，不从原高台计算伤害范围。",
            "skchr_kalts2_3"=>"三技能会移到战术锚点。先核对锚点和友方位置，不能沿用原部署格。",
            "skchr_reed2_2"=>"火球跟随选中的友方，优先地面干员。蓝格只供选择载体，须另核载体和敌人的距离。",
            _=>Healing?"治疗范围先对齐我方接敌位。敌人落点只作空间参考。":""
        };
        public string MedicInfo=>Action?.id switch{
            "skchr_kalts2_2" or "skchr_folnic_2"=>"开技优先选择敌人。命中后的范围另计。",
            "skchr_reed2_3"=>"本体最多同时攻击两名敌人。灼痕与连锁爆炸另计。",
            _=>Unit?.branch=="incantationmedic"?"咒愈师的普攻需有敌方目标。核对范围内的友方与治疗条件。":""
        };
        readonly HashSet<(int r,int c)> cleared=new();
        public int ClearedCount=>cleared.Count;
        public bool Cleared(int[] cell)=>cell.Length==2&&cleared.Contains((cell[0],cell[1]));
        public bool ConfirmTree(int[] cell){
            if(Motion.Playing||cell.Length!=2||!Stage.Terrain.Tree(cell)||Stage.Banned(cell))return false;
            return cleared.Add((cell[0],cell[1]));
        }
        public void ResetTrees(){
            if(Tile!=null&&Cleared(Tile))Tile=null;
            Second.Clear();cleared.Clear();
        }
        public bool CanPlace(int[] cell)=>Unit!=null&&OpenTile(Stage,Unit,cell,Cleared(cell));
        public bool Pin(IcePlacement.Slot option){
            if(IcePlacement.Blocked(this)!=""||SelectedCell is not {} pt||option.Face is <0 or >3||
                !CanPlace(option.Tile)||!Coverage(option.Tile,option.Face).Contains((pt[0],pt[1])))return false;
            if(!Place(option.Tile))return false;
            Direction=option.Face;Here=option;return true;
        }
        public void Unpin()=>Here=null;
        public bool Place(int[] cell){
            if(!CanPlace(cell))return false;
            Second.Clear();Tile=(int[])cell.Clone();return true;
        }
        public int Forward=>Data?.range==null?Action?.Extension(Level)??0:0;
        // A forward-extension modifier changes the leading edge per row. Keep the
        // rear cells in place, then rotate around the operator, never the map.
        internal static IEnumerable<int[]> Extend(int[][] range,int distance){
            if(distance==0)return range;
            return range.GroupBy(p=>p[0]).SelectMany(line=>{
                int edge=line.Max(p=>p[1]);
                if(distance<0)return line.Where(p=>p[1]<=edge+distance);
                return line.Concat(Enumerable.Range(1,distance).Select(i=>new[]{line.Key,edge+i}));
            });
        }
        public HashSet<(int r,int c)> Coverage(int[]? tile=null,int? dir=null){
            tile??=Tile;
            if(Unit==null||tile==null||Info==null||Redirect)return new();
            if(FieldHeal||FieldDrone){
                var map=Stage.Terrain.grid;
                return Enumerable.Range(0,map.Length).SelectMany(r=>Enumerable.Range(0,map[0].Length).Select(c=>(r,c))).ToHashSet();
            }
            var id=Data?.range??Unit.Basic(Rank);
            if(!Info.ranges.TryGetValue(id,out var range))return new();
            return Extend(range,Forward).Select(p=>Turn(p,dir??Direction)).Select(t=>(t.r+tile[0],t.c+tile[1])).ToHashSet();
        }
        public bool Covers(int[] p)=>Coverage().Contains((p[0],p[1]));
        public IEnumerable<int[]> Anchors(){
            var waits=Motion.Stops.Where(s=>!s.hidden&&!s.absolute&&s.op>=Motion.Order).Take(3).Select(s=>s.tile);
            if(Motion.Giant)return Enumerable.Range(5,3).SelectMany(r=>Enumerable.Range(5,3).Select(c=>new[]{r,c}));
            if(Motion.Foe.Immobile)return new[]{Motion.Route.start};
            if(Motion.End)return Array.Empty<int[]>();
            if(waits.Any())return waits;
            var points=Motion.Route.Steps.Skip(Math.Max(0,Motion.Order)).Where(s=>s.at!=null&&s.cmd!="DISAPPEAR").Select(s=>s.at!).Take(6).ToArray();
            if(points.Length>0||Motion.Foe.Blink)return points;
            return Motion.Order<0?new[]{Motion.Route.start,Motion.Route.end}.DistinctBy(I.Cell):new[]{Motion.Route.end};
        }
        public bool Suggest(){
            if(Unit==null||TargetLimitation.Length>0||Motion.Foe.Immobile&&!Motion.Giant)return false;
            var goals=Anchors().ToArray();if(goals.Length==0)return false;
            var budgets=Motion.Stops.Where(a=>!a.hidden&&!a.absolute&&a.op>=Motion.Order).Take(goals.Length)
                .Select(a=>Math.Clamp((int)Math.Round(Math.Min(a.seconds,Data?.duration??20)),1,20)).ToArray();
            var map=Stage.Terrain;int best=0,u=0;int[]? tile=null;
            for(int r=0;r<map.grid.Length;r++)for(int c=0;c<map.grid[r].Length;c++){
                int[] xy={r,c};if(!OpenTile(Stage,Unit,xy,Cleared(xy)))continue;
                for(int d=0;d<4;d++){
                    var zone=Coverage(xy,d);
                    int score=goals.Select((k,i)=>zone.Contains((k[0],k[1]))?(i<budgets.Length?budgets[i]:10)+goals.Length-i:0).Sum();
                    if(Motion.Giant)score=goals.Count(k=>zone.Contains((k[0],k[1])));
                    if(score>best){best=score;tile=xy;u=d;}
                }
            }
            if(tile==null)return false;
            Second.Clear();Tile=tile;Direction=u;return true;
        }
        public int MaxSp=>Data!=null&&Action!=null?Data.need*Action.Stocks(Level):0;
        public bool OverCap=>Current is double sp&&double.IsFinite(sp)&&MaxSp>0&&sp>MaxSp;
        public bool RateAllowed=>Action is {type:"MANUAL",Natural:true};
        public double? ToReady{
            get{
                var data=Data;
                if(Action==null||data==null||!Current.HasValue||!double.IsFinite(Current.Value)||Current<0||Current>999||OverCap||data.need<=0)return null;
                if(Current>=data.need)return 0;
                return Action.Natural?data.need-Current.Value:null;
            }
        }
        public string SkillLabel {
            get{
                if(Unit==null)return "本局未选干员";
                if(Action==null||Data is not Data d)return FirstContact.Before(Unit.name,Unit.branch) is {Length:>0} tip?
                    "基础范围。"+tip:"基础格位范围，未套用技能";
                string dur=Action.id=="skchr_phatm2_2"?"启动后无限":Action.ammo?"弹药":
                    SkillReserve.Span(Action,Level,Current) is double t?$"持续 {t:0.##} 秒":"持续时间另核";
                string gap=Action.Natural&&d.need>d.initial?$" · 初始差 {d.need-d.initial}":"";
                string front=Forward==0?"":Forward>0?$"生效时向前加 {Forward} 格 · ":$"切换后向前减 {-Forward} 格 · ";
                string stocks=Action.Stocks(Level)>1?SkillReserve.Boost(Action.id)?$" · 蓄力 {MaxSp}":$" · {Action.Stocks(Level)} 次上限 {MaxSp}":"";
                return $"{front}{Action.Use} · {Action.Charge} · {d.initial}/{d.need} 技力{gap}{stocks} · {dur}";
            }
        }
        public string PhaseNote{
            get{
                if(FieldHeal){
                    string state=ToReady switch{0=>"已够技力。",double gap=>$"还差 {gap:0.##} 技力。",_=>"核对当前技力。"};
                    return state+"开技后全场治疗 50 秒，五连发优先不同目标。结束后回到平时范围。";
                }
                if(FieldDrone)return "三技能期间浮游单元可全场索敌。本体停止攻击，留意锁敌、飞行时间和自爆。";
                if(Action?.economy is {} flow)return flow.Hint(Level,Data?.duration)+(Action.id switch{
                    "skchr_ines_2"=>"精二再核影哨的反隐范围。","skchr_elysm_2"=>$"最多锁定 {(Level>=7?4:3)} 个目标。",
                    "skchr_mlyss_1" or "skchr_mlyss_2" or "skchr_mlyss_3"=>"流形的落点和复制对象另看。",_=>""});
                if(Action?.id=="skchr_ray_3")return "开技先停火装满子弹。蓝格按三技能生效时画，结束后回到平时射程。若期间击倒敌人，结束时另回 10 技力。";
                if(Action?.id=="skchr_reed2_2")return $"优先最近部署的地面干员，最多 {(Level>=7?2:1)} 人。每颗火球命中后间隔 1.5 秒。本体或载体退场时对应火球消失。";
                if(Action?.id=="skchr_texas2_2")return "蓝格只看落地范围。命中后短时降低法抗，二连击按本体近战范围。优先核对敌人的下一格与落地承伤。";
                if(Action?.id=="skchr_mantra_2")return $"先看第一个法伤目标，最多另跳 {(Level>=7?3:2)} 名。蓝格只画初始范围，跳跃另看目标间距。";
                if(Action?.id=="skchr_mantra_3")return "技能期间范围内反隐，麻痹上限变为两层。区内干员开技可施加两层，含自身至多三次。溢出伤害另核算。";
                if(Action?.id=="skchr_mlynar_3")return "未开技时不阻挡，先安排接防。核对蓄力、技能状态和攻击范围，留意击倒后伤害变化。";
                if(Action?.id=="skchr_ela_3"){
                    var trap=Level switch{7=>"7 级脆弱 25%，持续 6 秒。",10=>"专三脆弱 35%，持续 7 秒。",_=>""};
                    return "雷鸣地雷触发时施加脆弱。"+trap+"开技优先受地雷影响的敌人。40 发可提前停，结束补两枚。蓝格只画本人射程。";
                }
                if(Action?.id=="skchr_hsgma2_2")return "攻击回复，自动触发。三连击要有阻挡，盾牌绕行另算。蓝格仅是本体普攻范围。";
                if(Action?.id=="skchr_logos_3")return "只核对开技时的扩大范围。区内敌方子弹减速，技能结束时清除。先核对敌人的攻击形式。";
                if(Action?.id=="skchr_archet_3")return "开技后每次可打两名敌人，三连击。攻击回复另核天赋，不能把连击次数当成回技次数。";
                if(Action?.id=="skchr_cerber_2")return "开技优先防御力最高的目标，另核范围内重甲兵。";
                if(Action?.id=="skchr_gnosis_3")return "优先攻击未冻结敌人，冻结延长与结束伤害需目标已冻结。"+
                    (Motion.Foe.immune?.Contains("冻结")==true?"当前目标免疫冻结。":"另核对目标免疫和技能范围。");
                if(Action?.id=="skchr_sbell2_3")return "开技时检查范围和可达性，蓝格不能证明诱导生效。"+
                    (Motion.Foe.immune?.Contains("诱导")==true?"当前目标免疫诱导。":"留意可达地面和实际状态。");
                if(Action?.id=="skchr_gnosis_2"&&Data is Data a){
                    string status=Current switch{
                        null=>$"普通 {a.need}，蓄力 {a.need*2}。",
                        double value when !double.IsFinite(value)||value<0||value>2*a.need=>"核对技力和所选等级。",
                        double value when value<a.need=>$"普通还差 {a.need-value:0.##} 技力。",
                        double value when value<2*a.need=>$"普通可开，距蓄力差 {2*a.need-value:0.##} 技力。",
                        _=>"已满蓄力，额外施加一层寒冷。"
                    };
                    return status+(Motion.Foe.immune?.Contains("冻结")==true?"目标免疫冻结，不能用来截停。":"看目标抗性和免疫，开技会消耗全部技力。");
                }
                if(Action!=null&&SkillReserve.Battle(Action,Level,Current) is {Length:>0} charge)return charge;
                if(Action?.id=="skchr_phatm2_2")
                    return "二技能自动启动，召唤物单独部署。只对入范围的可达目标尝试诱导，蓝格未计溅射和诱导区域。";
                return "";
            }
        }
        public IceMotion.Leg[] Passage=>Motion.Playing||TargetLimitation!=""||Action?.note.StartsWith("位移")==true||
            Unit?.name=="麒麟R夜刀"&&Action?.slot==3?Array.Empty<IceMotion.Leg>():Motion.Passage(Coverage());
        public string PassText{
            get{
                var pass=Passage;
                if(pass.Length==0)return "";
                string first=I.Cell(pass[0].to);
                return first+(pass.Length>1?" → "+I.Cell(pass[^1].to):"");
            }
        }
        public string CoverageText{
            get{
                if(Unit==null)return "仅按本局已确认的名单试放。";
                if(Redirect)return "技能作用位置待核，已隐藏固定范围。";
                if(Tile!=null&&FieldDrone)return I.Cell(Tile)+"   /   三技能可全场索敌。实际攻击目标由浮游单元锁定。";
                if(Tile!=null&&FieldHeal)return I.Cell(Tile)+"   /   技能生效时覆盖全场友方。关闭技能后重看常态治疗范围。";
                if(Tile==null&&TargetLimitation.Length>0)return "点图中可部署格，核对友方位置。";
                if(Tile==null)return "点图中可部署格，或选「试找位置」。";
                var pts=Anchors().ToArray();
                if(TargetLimitation.Length>0)return I.Cell(Tile)+"  "+Faces[Direction]+(Utility?"   /   另核辅助效果与接防。":"   /   仅核对友方覆盖。");
                if(Motion.Giant)return I.Cell(Tile)+"  "+Faces[Direction]+"   /   与受击区重合 "+pts.Count(Covers)+"/9 格。按一个目标核对，不累加伤害。";
                string match=pts.Length>0?$"覆盖后续 {pts.Count(Covers)}/{pts.Length} 个参考点":"没有后续参考点";
                return I.Cell(Tile)+"  "+Faces[Direction]+"   /   "+match+"。"+
                    (PassText is {Length:>0} path?"另有途经 "+path+"。范围内仍要核对索敌和状态。":"仅核对格位，另查占用、朝向、目标和状态。");
            }
        }
        // Only compare a hit at this selected position. Future stops remain
        // visible in CoverageText but cannot establish present range.
        public int[]? SelectedCell{
            get{
                if(Motion.Playing||Motion.End||Motion.Position is not Point p)return null;
                if(Motion.Foe.Blink&&Motion.StopNumber==0)return null;
                if(Motion.Order<0&&Motion.Route.spread.Any(x=>x!=0))return null;
                var before=Motion.Route.Steps.Take(Motion.Order+1).LastOrDefault(x=>x.at!=null);
                if(before is {random:true}||before?.distance>0||before==null&&Motion.Route.spread.Any(x=>x!=0))return null;
                if(Math.Abs(Math.Round(p.X)-p.X)>1e-6||Math.Abs(Math.Round(p.Y)-p.Y)>1e-6)return null;
                return new[]{(int)Math.Round(p.Y),(int)Math.Round(p.X)};
            }
        }
        public string Advice {
            get{
                bool wood=Motion.Foe.id=="enemy_2055_smlead";
                if(Motion.Playing)return "先暂停在要核对的位置。移动时间和实战余量分开计算。";
                if(Hand!=null){
                    if(!Hand.Fits)return Hand.Summary();
                    string place=Tile==null?"先确认部署格和朝向。":"确认落地后再读技能状态。";
                    return Hand.Summary()+place+(Motion.Foe.Blink?"主力还在手中，暂不据此开设施。":"");
                }
                if(wood&&WoodPhase is >0)
                    return $"已标记跨 {WoodPhase} 档血线。每档追加 3 秒，期间不可阻挡，物法减伤 80%。先留爆发，恢复常速并确认能阻挡后再开。";
                if(Motion.Foe.Blink&&SentinelPhase==1)return "正在重生或未重新出现，先处理转波。等克雷松重新停稳，再确认设施和技能。";
                if(Motion.Foe.Blink&&Attacking)return "攻击动作可能影响下一次闪现。先看实际位置，再手动对齐停留。";
                if(TargetLimitation.Length>0)return TargetLimitation;
                if(Unit==null||Tile==null)return "选择本局干员和位置后可核对射程。";
                if(Motion.End)return "已到预览末尾。重新定位后再核对射程。";
                if(Motion.Order>=0&&Motion.At(Motion.Time)?.hidden==true)return "消失期间不推算受击。重现后再看实际状态。";
                if(Unit.name=="麒麟R夜刀"&&Action?.slot==3)return "空中回旋乱舞沿方向突进，静态格位无法判断命中。先确认落点与穿过路径。";
                var points=Anchors().ToArray();
                bool timing=Here!=null||Remaining!=null||Lead!=null||Rate!=null||Open;
                if(!Motion.Giant&&timing){
                    if(SelectedCell is not {} here)return Motion.Foe.Blink?
                        "先定位克雷松的实际停留格。闪现途中的位置不用于开技试算。":
                        "当前位置在格间或有偏移。先定位格心，再按实战确认射程。";
                    points=new[]{here}.Concat(points.Where(p=>!p.SequenceEqual(here))).ToArray();
                }
                if(points.Length==0)return "缺少可见的后续位置，按实战核对。";
                if(Motion.Giant&&!points.Any(Covers))return "格位没有碰到 F6–H8 受击区，先换部署格或朝向。";
                if(!Motion.Giant&&!Covers(points[0])){
                    if(Second.Ray&&Second.Near(points[0]))
                        return $"本体够不到 {I.Cell(points[0])}。沙地兽只在实际在场时补索敌。另查视野、弹药和技能起手。";
                    if(PassText is {Length:>0} path){
                        string caution=wood?"先核冲刺和减伤。":"只作路径参考，不能按配置等待推算输出。";
                        return $"当前范围未覆盖 {I.Cell(points[0])}。预览路线会经过 {path}。"+caution;
                    }
                    var later=points.Skip(1).FirstOrDefault(Covers);
                    string choice=later==null?"先换部署格或朝向。":$"可等到 {I.Cell(later)} 再核对。";
                    return $"当前范围未覆盖 {I.Cell(points[0])}。"+choice;
                }
                if(Utility)return UtilityNote;
                if(wood&&WoodPhase!=0)return "木裂在 70%、40%、10% 生命线可能加速。先核对状态，冲刺期间不要依赖阻挡。";
                if(Motion.Foe.Blink&&Power==null)return "当前关卡缺少已核实的设施参数。请先确认设施和无敌状态。";
                if(Motion.Foe.Blink&&!Open){
                    string phase=SentinelPhase==2?"重生后攻击提高 50%，先核承伤。":"";
                    if(Facility==Device.Charging)return phase+"设施还未就绪，暂留短爆发。";
                    if(Facility is Device.Ready or Device.Charged){
                        if(Motion.Order<0||Motion.StopNumber==0)return phase+"先核对实际停留格，等克雷松在火力内停稳。";
                        if(OverCap)return phase+"技力超过所选技能等级的上限，先核对读数。";
                        if(Action==null||Action.type!="MANUAL"||ToReady==null)return phase+"先核主力技能与实际就绪状态，再决定是否点设施。";
                        if(ToReady>0)return phase+"主力技能未好。确认下一次停留，再决定是否保留设施。";
                        if(IceTiming.CheckTrigger(this) is {Length:>0} hold)return phase+hold;
                        if(ToReady==0&&Lead is double lead&&lead>=(Facility==Device.Ready?Power!.seconds:Power!.charged))
                            return phase+"先开设施再起手会错过首击。考虑预开技能，等伤害将到时再点设施。";
                        return phase+$"先核主力起手和实际位置。需要时点 {Power!.At} 设施，确认破无敌再打。";
                    }
                    return phase+"先看设施是否就绪。配置停留期间仍可能无敌，未确认破除无敌前保留爆发。";
                }
                if(Action==null)return "当前只对照基础范围。选择技能再核对技力和持续时间。";
                if(Action.note.StartsWith("位移"))return "此技能会发生位移，按实际路径核对作用范围。";
                if(Action.type=="PASSIVE")return "被动或部署触发，按实际触发条件操作。";
                if(Action.id=="skchr_sbell2_2"&&Data is Data warm){
                    string gap=ToReady is >0?$"按已填读数还差 {ToReady:0.##} 技力。":ToReady==0?"已达所需技力，核对技能是否已启动。":$"从初始状态还需 {warm.need-warm.initial} 技力。";
                    return gap+"二技能自动暖机，期间先安排阻挡或清线。实际回复受本局效果影响。";
                }
                if(Action.type!="MANUAL")return "由游戏自动触发。核对目标出现时机与技力，无法手动留技。";
                return IceTiming.Show(this);
            }
        }
    }
}
