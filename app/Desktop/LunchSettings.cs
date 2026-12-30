using Bento.Strategy;
using BG=Tide.BossGuide;

namespace Tide;

// Optional per-expedition record. No account BOX, screenshots or cloud identifiers.
public sealed class LunchSettings
{
    public string Topic {get;set;}="";
    public string Target {get;set;}="";
    public int ReserveHope {get;set;}
    public int ReserveGold {get;set;}
    public int Capacity {get;set;}
    public Dictionary<string,int> Skills {get;set;}=new();
    public int Saved {get;set;}
    public string Squad {get;set;}="";
    public bool Vessels {get;set;}
    public Intent Style {get;set;}
    public bool TeamOnly {get;set;}
    public bool UsePlans {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,BattleNote>? Attendance {get;set;}
    public HashSet<string> Out {get;set;}=new();
    public string Stamp {get;set;}="";
    public string Stock {get;set;}="";
    public Dictionary<int,int> Parts {get;set;}=new();
    public HashSet<string> Affected {get;set;}=new();
    public HashSet<string> Occupied {get;set;}=new();
    public HashSet<string> Visited {get;set;}=new();
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? DeclinedTrail {get;set;}
    public string Source {get;set;}="";
    public string Crossing {get;set;}="";
    public int Idea {get;set;}
    public int Policy {get;set;}=-1;
    public string AffectedBattle {get;set;}="";
    public bool DistrictCleared {get;set;}
    public bool Stale {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BlackChainNote? BlackPlan {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int BalanceFloor {get;set;}
}

internal static partial class LunchCoach
{
    internal static LunchSettings Read(Run r)=>r.Lunch is {} s && s.Topic==Catalog.Topic ? s : new(){Topic=Catalog.Topic};
    internal static LunchSettings Edit(Run r)=>r.Lunch=Read(r);
    internal static bool Black=>Catalog.Topic=="blackflow";
    internal static int Theme=>Black?6:Catalog.Sui?5:Catalog.Sarkaz?4:3;
    internal static Stage? Target(Run r){
        string fixedId=Read(r).Target;
        if(fixedId!="")return Catalog.Stages.FirstOrDefault(x=>x.id==fixedId);
        if(r.Stage!=null)return r.Stage;
        if(r.BossGoal!="" && Catalog.Stages.FirstOrDefault(x=>x.id==r.BossGoal) is {} chosen)return chosen;
        return Next(r).FirstOrDefault()?.Preview;
    }
    internal static string[] Ready(Run r,Stage? stage,bool team=false){
        var names=ReadySource(r,stage,team);
        return Read(r).Attendance is {Count:>0}?names.Where(n=>BattleAllowed(r,n)).ToArray():names;
    }
    internal static string[] ReadySource(Run r,Stage? stage,bool team){
        if(Catalog.Sui)return GardenStudy.Roster(r,stage,team);
        if(Catalog.Sarkaz)return StoryCoach.Ready(r,team);
        if(!Black)return BG.Available(r,team);
        var outNow=Read(r).Out;
        return BG.Members(r).Where(n=>!outNow.Contains(BG.Identity(n))&&(!team||r.Team.Select(BG.Canon).Contains(n))).ToArray();
    }
    internal static int? Stat(Run r,string key,bool total=false,int upper=999){
        var p=(r.Balance(key)??"").Replace('／','/').Split('/');
        if(p.Length>2 || !int.TryParse(p[0],out int n) || n<0 || n>upper)return null;
        if(p.Length==1)return total?null:n;
        if(!int.TryParse(p[1],out int m)||m<n||m>upper)return null;
        return total?m:n;
    }
    internal static int? Hope(Run r)=>VerifyFirst(r)?null:Catalog.Sui?r.Garden?.OverHope??Stat(r,"希望"):DraftGuide.Hope(r);
    internal static int? Life(Run r)=>VerifyFirst(r)?null:Catalog.Sui?r.Garden?.OverLife??Stat(r,"目标生命值"):Catalog.Sarkaz?r.Sarkaz?.Life??Stat(r,"目标生命值"):Stat(r,"目标生命值");
    internal static int? Shield(Run r)=>VerifyFirst(r)?null:Catalog.Sui?GardenMarket.Shields(r):Catalog.Sarkaz?r.Sarkaz?.Shields??Stat(r,"护盾"):Stat(r,"护盾");
    internal static int? Gold(Run r)=>VerifyFirst(r)?null:Catalog.Sui?GardenMarket.Ingots(r):r.Gold;
    // Effects and mandatory endings use the full ledger. For optional expenses
    // subtract the player's reserve once, keeping unknown balances unknown.
    internal readonly record struct Wallet(int? Total,int Reserve)
    {
        internal int? Spendable=>Total is int n?Math.Max(0,n-Reserve):null;
        internal string Status=>Total==null?"余额待核，预留 "+Reserve+" 锭。":
            "共 "+Total+" 锭，留 "+Reserve+"，可用 "+Spendable+" 锭。";
        internal bool DipsInto(int cost)=>Total>=cost&&Spendable<cost;
    }
    internal static Wallet Purse(Run r,int? total)=>new(total is >=0 and <=9999?total:null,GoldReserve(r));
    internal static Wallet Purse(Run r)=>Purse(r,Gold(r));
    internal static string Count(int? n)=>n?.ToString()??"待核";
    internal static bool Has(Run r,string name)=>r.Bag.Any(t=>!t.used&&t.name==name);
    internal static string Title(Role role)=>role switch{
        Role.Heal=>"续航",Role.Block=>"接线",Role.Air=>"稳定对空",Role.Income=>"回费",Role.Area=>"清杂",
        Role.Reveal=>"反隐",Role.Relief=>"机动补位",Role.Arts=>"法伤或真伤",Role.Control=>"控场",
        Role.Element=>"元素治疗",Role.Reach=>"远程覆盖",Role.Burst=>"爆发",Role.Guard=>"承伤",
        Role.HoldThree=>"单人挡三",Role.HoldFour=>"单人挡四",Role.Flurry=>"高频或挡四",_=>"待核"
    };
    internal static string Join(IEnumerable<Role> keys,int max=3)=>string.Join("、",keys.Take(max).Select(Title));
    internal static string Phase(int level)=>level switch{0=>"精零",1=>"精一",2=>"精二",_=>"精英待核"};
}
