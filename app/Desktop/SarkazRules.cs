using System.Text.Json.Serialization;
namespace Tide;

// Resources belong to an observation. A missing value must never turn into
// a last-known balance from an earlier floor or a hypothetical payment.
public readonly record struct Mind(int? Ideas,int? Weight,int? Capacity)
{
    [JsonIgnore] public int? Limit => Capacity*3/2;
    [JsonIgnore] public bool Complete => Ideas>=0&&Weight>=0&&Capacity>0;
    [JsonIgnore] public bool Valid => (Ideas is null or >=0 and <=999)&&(Weight is null or >=0 and <=999)&&(Capacity is null or >0 and <=999);
    [JsonIgnore] public string Status => Weight==null||Capacity==null?"未读全":Weight>Limit?"阻滞":Weight>Capacity?"混乱":"清晰";
    [JsonIgnore] public string Label => $"{Ideas?.ToString()??"?"} 缕  ·  {Weight?.ToString()??"?"}/{Capacity?.ToString()??"?"}  {Status}";
}

public sealed class SarkazMap
{
    public Mind Meter{get;set;}
    public List<int> Prices{get;set;}=new();  // destinations with an active price by the current position
    public List<int> Visited{get;set;}=new();
    public List<int> Truths{get;set;}=new(); // observed horn refresh or explicitly confirmed by the player
    public List<int> Unclear{get;set;}=new();
    public Dictionary<int,int> Refreshes{get;set;}=new();
    // User confirmation applies only to one observed board, never to a new draw.
    public Dictionary<int,string> ConfirmedBattles{get;set;}=new();
    public int Selected{get;set;}=-1;
    public bool Changed{get;set;}
    public string Caption{get;set;}="";
    public string Prompt{get;set;}="";
    public int UiMode{get;set;}
    public List<int>? Onscreen{get;set;}
    public bool FirstUsed{get;set;}
    public bool FirstKnown{get;set;}
    public bool ManualMeter{get;set;}
    // Correcting one label, a stage or a link does not make the entire
    // captured board a manual drawing. Prices apply only from the current tile.
    public bool Captured{get;set;}
    public List<int> CheckedPrices{get;set;}=new();
    public bool FromImage(Board b)=>b.auto||Captured;
    public bool HasToll(Board b,int to)=>!FromImage(b)||Prices.Contains(to)||CheckedPrices.Contains(to);
    public bool NeedsBalance(Board b)=>FromImage(b)&&!ManualMeter;
    public void ClearTolls(){Prices.Clear();CheckedPrices.Clear();}
    public bool Adjacent(Board b,int i){
        int j=b.nodes.FindIndex(p=>p.current);
        return j>=0&&j!=i&&i>=0&&i<b.nodes.Count&&b.nodes[i].col==b.nodes[j].col&&
            Math.Abs(b.nodes[i].row-b.nodes[j].row)==2&&b.edges.Any(e=>e.Contains(j)&&e.Contains(i));
    }
    public string Signature()=>string.Join("/",Meter.Label,Selected,string.Join(",",Truths.OrderBy(i=>i)),Onscreen==null?"*":string.Join(",",Onscreen),FirstKnown,FirstUsed,ManualMeter,Captured,string.Join(",",CheckedPrices.OrderBy(i=>i)),
        string.Join(",",Prices.OrderBy(i=>i)),string.Join(",",Visited.OrderBy(i=>i)),string.Join(",",Unclear.OrderBy(i=>i)),
        string.Join(",",Refreshes.OrderBy(kv=>kv.Key).Select(kv=>$"{kv.Key}-{kv.Value}")),
        string.Join(",",ConfirmedBattles.OrderBy(kv=>kv.Key).Select(kv=>$"{kv.Key}-{kv.Value}")));
}

public sealed class SarkazRun
{
    internal SarkazRun WithPanel(Run r){
        if(r.Wallet==null)return this;
        var copy=(SarkazRun)MemberwiseClone();
        copy.Life??=r.AutoNumber("目标生命值");copy.Shields??=r.AutoNumber("护盾");
        return copy;
    }
    public const string Generic="未指定";
    public string BandId{get;set;}="";
    public string Era{get;set;}="";
    public int CustomWeight{get;set;}
    public int? Life{get;set;}
    public int? Shields{get;set;}
    public int? Durability(int? life)=>life is >=1 and <=999&&Shields is >=0 and <=999?life+Shields:null;
    public int Reserve{get;set;}
    public string Plan{get;set;}="稳健";
    public string Priority{get;set;}="";
    public bool Second{get;set;}
    public bool Third{get;set;}
    public bool Fourth{get;set;}
    public bool Fifth{get;set;}
    public List<string> Away{get;set;}=new();
    public List<string> Bearers{get;set;}=new();
    public bool Foresight{get;set;}
    public bool EmergencyChannel{get;set;}
    public bool WarPoetry{get;set;}
    public bool ScoutHope{get;set;}
    public bool ScoutIdea{get;set;}
    public bool PreserveInspiration{get;set;}
    public string LimitAt{get;set;}="";
    public bool Desensitized{get;set;}
    public bool TinThree{get;set;}
    public string ConfirmedBearers{get;set;}="";
    public List<string> Temporary{get;set;}=new();
    public Dictionary<string,int> Boosts{get;set;}=new();
    public List<SarkazObservation> History{get;set;}=new();
}

public sealed record SarkazObservation(DateTime At,int Area,int Difficulty,int Before,int After,int Squad,
    bool Free,int[] Recent,string Rule,string Context,double[] Forecast);

// Only active effects are applied. Recruiting a bearer or recording a relic does
// not add its permanent capacity a second time to the HUD value.
public sealed class SarkazEffects
{
    public readonly int Difficulty;
    public readonly int Zone;
    public readonly int Weight;
    public readonly int Squad;
    public readonly bool StoreReturn;
    public readonly bool MerchantGone;
    public readonly bool Scale;
    public readonly bool Horn;
    public readonly bool Graft;
    public readonly bool Petal;
    public readonly int DeployExtra;
    public readonly SarkazRun Settings;
    readonly HashSet<string> active;
    public bool Has(string name)=>active.Contains(name);
    public bool Extra(string category,int index){
        var all=SarkazData.World.Value.boosts[category];
        return Settings.Boosts.GetValueOrDefault(category)==all.permItemList.Length&&
               Settings.Temporary.Contains(all.tempItemList[index].upgradeId);
    }
    public SarkazEffects(Run r,int zone){
        Difficulty=r.Difficulty;
        Zone=zone;
        Settings=(r.Sarkaz??new SarkazRun()).WithPanel(r);
        var band=Settings.BandId;
        active=r.Bag.Where(x=>!x.used&&LunchCoach.StoryTicketSource(x)).Select(x=>x.name).ToHashSet();
        Squad=band switch{
            "rogue_4_band_18" or "rogue_4_band_19" or "rogue_4_band_25"=>1,
            "rogue_4_band_20" or "rogue_4_band_26" or "rogue_4_band_27" or "rogue_4_band_22_21"=>2,
            _=>0
        };
        MerchantGone=r.MerchantGone;
        StoreReturn=!MerchantGone&&band=="rogue_4_band_27";
        Scale=Has("贪婪天平")||band is "rogue_4_band_26" or "rogue_4_band_27";
        Horn=Has("先知长角")&&Zone is >=1 and <=8;
        Graft=Has("阿纳萨羯磨");
        Petal=Has("片瓣")&&!Graft;
        DeployExtra=(Has("巴别塔誓言")?3:0)+
            2*new[]{"终结的骨架","终结的躯体","终结的实相"}.Count(Has)+
            (Settings.Era switch{"金融年代 · 成型期"=>2,"金融年代 · 扩张期"=>3,"金融年代 · 鼎盛期"=>5,_=>0});
        Weight=Settings.CustomWeight is >=1 and <=9?Settings.CustomWeight:
            3-(Has("随身画笔")?1:0)+(Has("时与光")?1:0)+(Settings.Era switch{
                "奇观年代 · 成型期" or "奇观年代 · 扩张期"=>1,
                "奇观年代 · 鼎盛期"=>2,_=>0});
    }
    public int? Vertical=>Difficulty is <0 or >18?null:Difficulty>=16?3:2;
    public int MaxRolls=>1+(Squad==1?1:0)+(Has("死魂灵残躯")?1:0);
    public int? ConfusionExtra=>Difficulty<0?null:Difficulty>=11?3:Difficulty>=5?2:0;
    public static int Bearer(int stars,int elite)=>stars switch{
        >=1 and <=3=>2,>=4 and <=6=>stars-2+(elite>=2?2:0),_=>0
    };

    // First free refresh of this floor is different from the first refresh
    // of this node. Do not silently assume either one on a resumed run.
    public RollOffer Refresh(int key,int used,bool? floorUsed){
        if(key is <1 or 7 or >11)return new(null,0,"此处没有常规刷新");
        if(used<0||used>=MaxRolls)return new(null,0,"此格刷新次数已用完");
        if(Squad==2&&floorUsed==null)return new(null,0,"先核对本层点刺首刷");
        bool shop=Squad==2&&floorUsed==false;
        int fee=shop||(Squad==1&&used==0)?0:1;
        if(shop&&Horn)return new(fee,0,"点刺与长角同时触发，结果待核",true);
        if(shop)return new(0,5,"点刺首刷 · 诡意行商");
        if(Horn)return new(fee,13,"先知长角 · 命运所指");
        return new(fee,0,"随机刷新");
    }
}
public sealed record RollOffer(int? Fee,int Fixed,string Note,bool Conflict=false);
