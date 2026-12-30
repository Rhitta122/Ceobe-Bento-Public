using Microsoft.Data.Sqlite;
using System.Text.Json.Serialization;
namespace Tide;

public sealed record Enemy(string name,string id,int? count,int? min,int? max)
{
    public string Count => count?.ToString() ?? (min.HasValue&&max.HasValue ? $"{min}–{max}" : "可变");
}
public sealed record Stage(string id,string name,string code,string kind,string tomimi,Enemy[] enemies,string note,int[] floors,int[] countOptions)
{
    public string Label => Catalog.Sui&&GardenData.Tag(id) is {Length:>0} t?name+" · "+t:name+" · "+kind;
    public string Quantity => Catalog.Sui?GardenData.BaseCount(this):Catalog.Sami&&IceIntel.Find(id) is {} z?IceTotals.Brief(this,z):(Catalog.Sami||Catalog.Sarkaz)&&countOptions is {Length:>0}&&enemies.Length>0
    ? enemies.Length+" 种敌人   ·   合计 "+string.Join(" / ",countOptions)+" 名"+(enemies.Any(e=>e.count==null)?"  ·  构成可变":"")
    :enemies.Length==0?"暂无敌人数据":enemies.All(x=>x.count!=null) ? $"{enemies.Length} 种敌人   ·   固定 {enemies.Sum(x=>x.count)} 名" : $"{enemies.Length} 种敌人   ·   数量可变";
}
public sealed record Item(string name,string type,string rarity,string desc,string id="");
public sealed record Layout(string id,int floor,int rows,int columns,int[] start,int[][] terminals,int[][][] edges);
public sealed record Layouts(Layout[] templates);
public sealed class Spot
{
    public int row{get;set;} public int col{get;set;} public double x{get;set;} public double y{get;set;}
    public string type{get;set;}="未知"; public bool current{get;set;} public bool manual{get;set;}
}
public sealed class Board
{
    // Extra geometry from two or more independent rolling observations. Not a new journal step.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PanStrip? sweep{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public AtlasTrail? atlas{get;set;}
    // Replay boundary only. A refresh banner does not prove a successful
    // purchase, a price, a new position or a training label.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool storyBreak{get;set;}
    // Transient numeric observations from this exact map only.
    [JsonIgnore] internal NodeSight.Icon[]? ScoutSight{get;set;}
    // A real window can confirm a hand-placed or imported position without creating a
    // second journal step. Never serialize that transient agreement.
    [JsonIgnore] string? windowArrival;
    [JsonIgnore] internal bool WindowAtManualPosition{
        get=>windowArrival!=null&&windowArrival==Signature();
        set=>windowArrival=value?Signature():null;
    }
    // Only a stable pair of window observations may serve as a local training sample.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool observed{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool rewrite{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int auditVersion{get;set;}
    public bool ok{get;set;} public bool auto{get;set;} public int floor{get;set;}
    public string template{get;set;}=""; public string message{get;set;}="";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public GardenMap? Garden{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public SarkazMap? MindMap{get;set;}
    public List<Spot> nodes{get;set;}=new(); public List<int[]> edges{get;set;}=new();
    public int? gold{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public MapMeters? meters{get;set;}
    public int? savedGold{get;set;}
    public Dictionary<string,string> resources{get;set;}=new();
    public string source{get;set;}="识别"; public DateTime time{get;set;}=DateTime.Now;
    public List<int[]> inferred{get;set;}=new();
    [JsonIgnore] public Spot? Here => nodes.FirstOrDefault(x=>x.current);
    public bool Valid() => template=="sui"?GardenData.Valid(this):Garden==null&&(template=="sarkaz"?SarkazTravel.Valid(this):ok && (floor is >=1 and <=5||template=="sami"&&floor is >=1 and <=8) && nodes is {Count:>0 and <140}&&(nodes.Count>=2||template=="sami") && edges!=null && nodes.All(n=>n.x>=0&&n.y>=0&&n.x<=1&&n.y<=1&&n.type!=null) && edges.All(e=>e.Length==2&&e.All(i=>i>=0&&i<nodes.Count)));
    public int? Distance(int index){
        int src=nodes.FindIndex(n=>n.current);if(src<0)return null;
        var queue=new Queue<int>();var distances=Enumerable.Repeat(-1,nodes.Count).ToArray();
        distances[src]=0;queue.Enqueue(src);
        while(queue.Count>0){
            int n=queue.Dequeue();if(n==index)return distances[n];
            foreach(var e in edges.Where(e=>e.Contains(n))){var other=e[0]==n?e[1]:e[0];if(distances[other]<0){distances[other]=distances[n]+1;queue.Enqueue(other);}}
        }return null;
    }
    public string Signature()=>(MapMeters.For(this)?.Key??"")+(Garden==null?"":Garden.Signature()+"|")+(MindMap==null?"":MindMap.Signature()+"|")+gold+"|"+floor+"|"+template+"|"+string.Join(";",nodes.Select(n=>$"{n.row},{n.col},{n.type},{n.current}"))+"|"+(Garden!=null?GardenMap.Paths(edges):PathKey());
    string PathKey(){
        // Scores may reorder the same visible roads between two captures.
        // Only the list order is immaterial. Keep direction and multiplicity.
        var paths=edges.Select(e=>string.Join(",",e));
        return string.Join(";",MindMap==null?paths:paths.OrderBy(k=>k,StringComparer.Ordinal));
    }
    public static Board Preview(Layout l) {
        var b=new Board{ok=true,source="构型预览",floor=l.floor,template=l.id};
        int Index(int[] pt) {
            var idx=b.nodes.FindIndex(n=>n.row==pt[0]&&n.col==pt[1]); if(idx>=0)return idx;
            var n=new Spot{row=pt[0],col=pt[1],x=(pt[1]+1d)/(l.columns+1),y=(pt[0]+1d)/(l.rows+1),type=l.terminals.Any(t=>t.SequenceEqual(pt))?"终点":pt.SequenceEqual(l.start)?"起点":"未知"};
            b.nodes.Add(n);return b.nodes.Count-1;
        }
        foreach(var edge in l.edges)b.edges.Add(new[]{Index(edge[0]),Index(edge[1])});
        return b;
    }
}
public record Goods(string name,string type,int? value=null,string memo="",string id="",bool used=false)
{
    // Old journals and the other expeditions keep their original JSON shape.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? Layers {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Recipients {get;init;}
    private TossRecord? stamp;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public TossRecord? Toss{get=>used&&type=="通宝"?stamp:null;init=>stamp=value;}
}
public record Step(DateTime time,string text,int floor,string stage,Board? board=null){
    // A zoomed fragment must never become Run.Map or feed the planner.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Board? glimpse{get;init;}
}
public sealed class Run
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Bento.Strategy.Locker? Cabinet {get;set;}
    public long Id{get;set;} public DateTime At{get;set;}=DateTime.Now;
    internal LiveWallet? Wallet;
    // A contradictory layer is a reason to re-read, not permission to spend
    // the last map balance. As with Wallet, this flag never enters the journal.
    internal bool UnclearLayer;
    // The pool is not a numbered floor. Keep the previous map for recall, but
    // do not spend the new area's actions on that map. Never persist this flag.
    internal bool PoolHold;
    internal bool WindowOwns(string key)=>UnclearLayer||Wallet?.Known(this,key)==true;
    internal string? Auto(string key)=>PoolHold&&key=="行动力"?null:Wallet?.Seen(this,key);
    internal int? AutoNumber(string key)=>int.TryParse(Auto(key)?.Split('/')[0],out int n)?n:null;
    internal string? Balance(string key){
        if(PoolHold&&key=="行动力")return null;
        if(!WindowOwns(key))return HudStats.GetValueOrDefault(key);
        return LiveWallet.Manual(this,key)??Auto(key);
    }
    public int? GoldOverride{get;set;}
    [JsonIgnore]public int? Gold=>GoldOverride??(WindowOwns("源石锭")?AutoNumber("源石锭"):Map?.floor==Floor?Map?.gold:null);
    public int Floor{get;set;} public int Difficulty{get;set;}=-1; public string StageId{get;set;}="";
    public List<Goods> Bag{get;set;}=new(); public List<Step> Steps{get;set;}=new();
    public List<FogTrial> Forecasts{get;set;}=new();
    // A user may know a declaration happened even when the capture missed both
    // the original reveal and the banner. Keep the raw observations reversible.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public HashSet<int>? IgnoredAreas{get;set;}
    public bool Ignores(int area)=>IgnoredAreas?.Contains(area)==true;
    [JsonIgnore]public IEnumerable<FogTrial> ActiveForecasts=>Forecasts.Where(q=>!Ignores(q.Area));
    public void SetIgnored(int area,bool ignore){
        if(area is <1 or >7)throw new ArgumentOutOfRangeException(nameof(area));
        if(ignore)(IgnoredAreas??=new()).Add(area);
        else if(IgnoredAreas!=null){IgnoredAreas.Remove(area);if(IgnoredAreas.Count==0)IgnoredAreas=null;}
        LocalReview=FogAudit.Review(ActiveForecasts);
    }
    public string LocalReview{get;set;}="";
    public List<string> ActiveChaos{get;set;}=new();
    public string StoreNote{get;set;}=""; public int? Score{get;set;} public bool Done{get;set;}
    // Missing on old saves and on score-only runs. Never infer a result from points.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public bool? Cleared{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool MerchantGone{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int SamiTeam{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int ThirdBonus{get;set;}
    public List<string> Roster{get;set;}=new(); public Dictionary<string,string> HudStats{get;set;}=new();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public HashSet<string>? SamiScouts{get;set;}
    public List<string> Team{get;set;}=new();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SarkazRun? Sarkaz{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public GardenRun? Garden{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public StoredSlips? Stash{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public string? GardenBandId{get;set;}
    public string BossGoal{get;set;}="";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public LunchSettings? Lunch{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public EndingJournal? Ending{get;set;}
    public Dictionary<string,int> Elite{get;set;}=new();
    public string CoachTicket{get;set;}="";
    public int CoachPrice{get;set;}
    public int DeploymentLimit{get;set;}
    public bool SentinelPressure{get;set;}
    [JsonIgnore]public Board? Map=>Steps.LastOrDefault(s=>s.board!=null)?.board;
    [JsonIgnore]public Stage? Stage=>Catalog.Stages.FirstOrDefault(s=>s.id==StageId);
    public void Log(string msg,Board? board=null)=>Steps.Add(new(DateTime.Now,msg,Floor,StageId,board));
    public void Take(Board b){
        // A previous view is never a source for archived board fields.
        var active=Wallet;bool held=UnclearLayer;
        Wallet=null;UnclearLayer=false;
        try { TakeBoard(b); }
        catch { UnclearLayer=held;throw; }
        finally { Wallet=active?.Matches(this)==true?active:null; }
    }
    void TakeBoard(Board b){
        if(Catalog.Topic=="blackflow" && b.Garden==null && b.MindMap==null && b.template is not ("sami" or "sarkaz" or "sui"))
            LunchCoach.Moved(this,Map,b);
        if(Floor!=b.floor)StageId="";
        if(b.Garden!=null)GardenData.Record(this,b);
        b.savedGold=b.Garden==null?GoldOverride??b.gold:GardenMarket.Ingots(this);b.resources=new(HudStats);
        if(b.Garden!=null){
            if(GardenData.Ticket(this)==null)b.resources.Remove("票券");
            if(GardenMarket.Shields(this)==null)b.resources.Remove("护盾");
        }
        Floor=b.floor;
        var at=b.Here;
        Log($"{Catalog.AreaName(b.floor)} · {b.source}  {b.nodes.Count} 格"+(at==null?"":$"  位置 {at.row+1} 行 {at.col+1} 列"),b);
    }
}
public static class Catalog{
    public static string Base=AppContext.BaseDirectory;
    static volatile string active="blackflow";
    // A prepared journal and its example data use the requested catalogue
    // on just one worker. No global switch before a successful commit.
    [ThreadStatic] static string? preparing;
    public static string Topic=>preparing??active;
    public static bool Sami=>Topic=="sami";
    public static bool Sarkaz=>Topic=="sarkaz";
    public static bool Sui=>Topic=="sui";
    public static string Theme=>Sui?"岁的界园志异":Sarkaz?"萨卡兹的无终奇语":Sami?"探索者的银凇止境":"沉沦者的黑流树海";
    public static string Secondary=>Sui?"通宝":Sarkaz?"思绪":Sami?"密文板":"零件";
    public static string Wiki=>Sami||Sarkaz||Sui?"https://prts.wiki/w/"+Uri.EscapeDataString(Theme):"https://www.lubiao.wiki/mechanisms/rogue_6";
    public static string AreaName(int floor)=>Sui?GardenData.Area(floor):Sarkaz?SarkazData.Area(floor):floor<1||floor>=Names.Length?"未定区域":Sami&&floor>=6?Names[floor]:"第 "+floor+" 层";
    public static readonly string[] IceAreas={"自动","初霜湖泽","密静林地","昧明冻土","积冰岩骸","无瑕花园","远见之构","永恒之尘","深埋迷境"};
    public static readonly string[] IceNodes={"未知","作战","紧急作战","险路恶敌","安全的角落","不期而遇","兴致盎然","迷雾重重","得偿所愿","失与得","先行一步","诡意行商","树篱之途","命运所指","诡秘的预感","凶戾的预感","木裂前兆","文化比较"};
    public static string[] Names=>Sui?GardenData.Areas:Sarkaz?SarkazData.Areas:Sami?IceAreas:BlackNames;
    public static string[] Types=>Sui?GardenData.Nodes:Sarkaz?SarkazData.Names:Sami?IceNodes:BlackTypes;
    internal static readonly string[] BlackNames={"自动","玻利瓦尔肤层","甜美的伤口","血色空脉","受害者腐殖","卡德霍之颅","源流交汇处"};
    internal static readonly string[] BlackTypes={"未知","作战","紧急作战","不期而遇","秘境行商","诡意行商","安全的角落","羽瞰点","险路恶敌","曲折密道","未知的诡秘","未知的凶戾","得偿所愿","失与得","命运所指","“居民”据点","误入奇境","起点","终点","先行一步","险路尽头","险路小径","应急助力","空节点","狭路相逢"};
    public static T Read<T>(string file)=>JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Base,file)))!;
    static readonly Stage[] BlackStages=Read<Stage[]>("data/stages.json");
    public static readonly Layout[] Maps=Read<Layouts>("vision/maps.json").templates;
    static readonly Item[] BlackItems=File.Exists(Path.Combine(Base,"data/items.json"))?Read<Item[]>("data/items.json"):Array.Empty<Item>();
    static readonly Lazy<Stage[]> IceStages=new(()=>IceIntel.Correct(Read<Stage[]>("data/sami/stages.json")));
    static readonly Lazy<Item[]> IceItems=new(()=>Read<Item[]>("data/sami/items.json"));
    public static Stage[] Stages=>Sui?GardenData.Stages.Value:Sarkaz?SarkazData.Stages.Value:Sami?IceStages.Value:BlackStages;
    public static Item[] Items=>Sui?GardenData.Items.Value:Sarkaz?SarkazData.Items.Value:Sami?IceItems.Value:BlackItems;
    public static void Set(bool sami)=>Set(sami?"sami":"blackflow");
    public static void Set(string topic){Validate(topic);active=topic;}
    internal static Journal Prepare(string topic,string folder,bool demo){
        if(preparing!=null)throw new InvalidOperationException("重复准备主题");
        try{
            preparing=topic;Validate(topic);
            return new Journal(folder,demo?Shell.SeedExample:null);
        }finally{preparing=null;}
    }
    static void Validate(string topic){
        if(topic is not ("sui" or "sarkaz" or "sami" or "blackflow"))throw new ArgumentException("未知主题");
        bool sami=topic=="sami",story=topic=="sarkaz";
        if(story&&(SarkazData.Stages.Value.Length==0||SarkazData.Items.Value.Length==0))throw new InvalidDataException("萨卡兹资料缺失。");
        if(sami&&(IceStages.Value.Length==0||IceItems.Value.Length==0))throw new InvalidDataException("萨米资料缺失。");
        if(topic=="sui"&&(GardenData.Stages.Value.Length==0||GardenData.Items.Value.Length==0))throw new InvalidDataException("界园资料缺失。");

    }
    public static Stage? Match(Box[] boxes,out bool ambiguous){
        string clean(string s)=>string.Concat(s.Where(c=>char.IsLetterOrDigit(c)||c=='·'));
        var words=boxes.Select(k=>clean(k.text)).ToHashSet();
        var choices=Stages.Where(x=>words.Contains(clean(x.name))).ToArray();
        ambiguous=choices.Length>0;
        if(choices.Length==1){ ambiguous=false;return choices[0]; }
        if(choices.Select(t=>t.name).Distinct().Count()!=1)return null;
        var variant=words.Contains("紧急作战")||words.Contains("紧急")?"紧急":words.Contains("作战")||words.Contains("普通作战")?"普通":"";
        if(words.Contains("紧急作战")&&words.Contains("作战"))return null;
        var matches=choices.Where(x=>x.kind==variant).ToArray();
        if(matches.Length==1){ambiguous=false;return matches[0];}return null;
    }
}
public sealed partial class Journal:IDisposable
{
    public string Root{get;}
    readonly SqliteConnection db;
    public Run Current{get;private set;}=new();
    public string NotePath(string key)=>Path.Combine(Root,"笔记",string.Concat(key.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'＿':c))+".md");
    SqliteTransaction? creating;
    SqliteCommand Command(){
        var command=db.CreateCommand();
        if(creating!=null)command.Transaction=creating;
        return command;
    }
    public Journal(string root):this(root,null){}
    // Set up a brand-new journal and any demo contents in one commit. Do
    // not relax durability or keep a transaction open during normal play.
    internal Journal(string root,Action<Journal>? initial){
        Root=root;Directory.CreateDirectory(Path.Combine(root,"笔记"));
        db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(root,"探索.db"),Pooling=false}.ToString());
        try{
            db.Open();
            using var setup=db.BeginTransaction(deferred:true);
            creating=setup;
            using var c=Command();
            c.CommandText="CREATE TABLE IF NOT EXISTS runs(id INTEGER PRIMARY KEY,body TEXT NOT NULL);CREATE TABLE IF NOT EXISTS settings(k TEXT PRIMARY KEY,v TEXT NOT NULL);";
            c.ExecuteNonQuery();
            c.CommandText="SELECT body FROM runs ORDER BY id DESC LIMIT 1";
            if(c.ExecuteScalar() is string last)Current=JsonSerializer.Deserialize<Run>(last)!;else NewRun();
            if(Catalog.Sarkaz)Current.Sarkaz??=new();
            initial?.Invoke(this);
            setup.Commit();
        }catch{db.Dispose();throw;}
        finally{creating=null;}
    }
    public void NewRun(){
        if(Catalog.Sami&&Current.Id>0&&Current.Forecasts.Count>0){Current.LocalReview=FogAudit.Review(Current.ActiveForecasts);Save();}
        using var c=Command();c.CommandText="SELECT IFNULL(max(id),0)+1 FROM runs";
        Current=new Run{Id=(long)c.ExecuteScalar()!,Sarkaz=Catalog.Sarkaz?new():null}; Save();
    }
    public List<Run> Recent(int limit=100){
        using var c=Command();c.CommandText="SELECT body FROM runs WHERE id<>$id ORDER BY id DESC LIMIT $limit";c.Parameters.AddWithValue("$id",Current.Id);c.Parameters.AddWithValue("$limit",limit);
        using var rdr=c.ExecuteReader();var rows=new List<Run>(); while(rdr.Read())rows.Add(JsonSerializer.Deserialize<Run>(rdr.GetString(0))!);return rows;
    }
    public void Save(){
        using var c=Command();c.CommandText="INSERT OR REPLACE INTO runs VALUES($id,$b)";c.Parameters.AddWithValue("$id",Current.Id);c.Parameters.AddWithValue("$b",JsonSerializer.Serialize(Current));c.ExecuteNonQuery();
    }
    internal bool CorrectArchivedArea(long id,int area,bool ignored){
        if(!Catalog.Sami||id<=0||id>=Current.Id)return false;
        using var c=Command();
        c.CommandText="SELECT body FROM runs WHERE id=$id";c.Parameters.AddWithValue("$id",id);
        if(c.ExecuteScalar() is not string old||JsonSerializer.Deserialize<Run>(old) is not Run r||r.Id!=id)return false;
        if(r.Ignores(area)==ignored)return true;
        r.SetIgnored(area,ignored);
        c.CommandText="UPDATE runs SET body=$body WHERE id=$id AND body=$old";
        c.Parameters.AddWithValue("$old",old);c.Parameters.AddWithValue("$body",JsonSerializer.Serialize(r));
        return c.ExecuteNonQuery()==1;
    }
    public void Restore(string json){var r=JsonSerializer.Deserialize<Run>(json)!;if(r.Id!=Current.Id)return;Current=r;Save();}
    public string Setting(string key,string def=""){
        using var c=Command();c.CommandText="SELECT v FROM settings WHERE k=$k";c.Parameters.AddWithValue("$k",key);return c.ExecuteScalar() as string??def;
    }
    public void Set(string key,string value){
        using var c=Command();c.CommandText="INSERT OR REPLACE INTO settings VALUES($k,$v)";c.Parameters.AddWithValue("$k",key);c.Parameters.AddWithValue("$v",value);c.ExecuteNonQuery();
    }
    public void Dispose()=>db.Dispose();
}
