using System.Text.Json.Serialization;
namespace Tide;

public sealed record GardenGuess(int Index,string Name,int Score);
public sealed class GardenMap
{
    public int? Life{get;set;} public int? Hope{get;set;} public int? Candle{get;set;}
    public int Mode{get;set;} public int Origin{get;set;}=-1;
    public int[][] Lit{get;set;}=Array.Empty<int[]>(); public int[][] Paid{get;set;}=Array.Empty<int[]>();
    public int[] Prices{get;set;}=Array.Empty<int>(); public int[] Bright{get;set;}=Array.Empty<int>();
    public bool Notice{get;set;}
    public GardenGuess[] Forecast{get;set;}=Array.Empty<GardenGuess>();
    public int[] Weak{get;set;}=Array.Empty<int>();
    public bool DeskFit{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool HudFit{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Framed{get;set;}
    // Consumed once by StoryVision.Parse. A saved board cannot request a crop.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int[]? VerifiedViewport{get;set;}
    [JsonIgnore] internal int[]? HeaderViewport{get;set;}
    // Ephemeral second opinion, never part of a board signature or replay.
    [JsonIgnore] internal (WeakReference<BitmapSource> Frame,int Number)? FrameCounter{get;set;}
    public bool Eligible{get;set;}
    public bool Anchor{get;set;}
    // Detection confidence may reorder whole edges by one pixel. Keep the
    // endpoints in order and retain multiplicity, but ignore enumeration.
    internal static string Paths(IEnumerable<int[]> list)=>string.Join(";",list.Select(e=>string.Join(",",e)).OrderBy(e=>e,StringComparer.Ordinal));
    // A forecast must never cause a new observation or validate another frame.
    internal string Signature()=>(Framed?"inner/":HudFit?"hud/":"")+(DeskFit?"fit/":"")+string.Join("/",Mode,Origin,Life,Hope,Candle,Notice,Eligible,string.Join(",",Weak.OrderBy(i=>i)),Paths(Lit),Paths(Paid),string.Join(",",Prices.OrderBy(x=>x)),string.Join(",",Bright.OrderBy(x=>x)));
    internal static bool Has(IEnumerable<int[]> pairs,int a,int b)=>pairs.Any(e=>e[0]==a&&e[1]==b||e[0]==b&&e[1]==a);
}
public sealed class GardenRun
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<ArborPage>? Arbor{get;set;}
    public List<string> Away{get;set;}=new();
    public List<string> InScroll{get;set;}=new();
    public List<string> Guests{get;set;}=new();
    public Dictionary<string,string> Notes{get;set;}=new();
    public int? TossFee{get;set;}
    public string[] Locked{get;set;}=Array.Empty<string>();
    public bool Flower{get;set;}
    public int Exchanges{get;set;}
    public int Gilded{get;set;}
    public bool GoldChecked{get;set;}
    public bool ShieldChecked{get;set;}
    public int Redeemed{get;set;}
    public int? LifeCap{get;set;}
    public bool ThirdChosen{get;set;}
    public bool Bound{get;set;}
    public int? Reserve{get;set;}
    public int? Candles{get;set;}
    public int? OverHope{get;set;}
    public int? OverLife{get;set;}
    public string Aim{get;set;}="均衡";
    public string Focus{get;set;}="";
}
internal sealed record GardenCoin(string id,string name,string grade,string group,string[] gild);
internal sealed record GardenExtra(string Branch,string Detail,string Note,int Total,int Min,int Max,string Source);
internal static class GardenData
{
    internal static readonly string[] Areas={"未定位","洪陆楼","山水阁","云瓦亭","汝吾门","见字祠","始末陵","明灭顶","来去处","是非境","今昔境"};
    internal static readonly string[] Field={"未知","作战","紧急作战","不期而遇","失与得","诡意行商","先行一步","指点迷津","狭路相逢","安全的角落","得偿所愿","兴致盎然","去伪存真","命运所指","险路恶敌","迷雾重重","误入奇境"};
    internal static readonly string[] Inner={"祸乱","杂疑","传说","拾遗","易与","筹谋","常乐","故肆","抉择","未明","起点"};
    internal static readonly string[] Nodes=Field.Concat(Inner).ToArray();
    internal static string Area(int i)=>i>0&&i<Areas.Length?Areas[i]:Areas[0];
    internal static readonly Lazy<Stage[]> Stages=new(()=>Read<Stage[]>("stages"));
    internal static readonly Lazy<Item[]> Items=new(()=>Read<Item[]>("items"));
    internal static readonly Lazy<GardenCoin[]> Coins=new(()=>Read<GardenCoin[]>("coins"));
    internal static readonly Lazy<Dictionary<string,GardenExtra>> N18=new(()=>Read<Dictionary<string,GardenExtra>>("n18"));
    internal static T Read<T>(string key)=>Catalog.Read<T>("data/sui/"+key+".json");
    internal static string Tag(string id)=>N18.Value.GetValueOrDefault(id)?.Branch??"";
    internal static string BaseCount(Stage s){
        var ranges=s.countOptions is {Length:>0}?string.Join(" / ",s.countOptions)+" 名":"构成可变";
        return s.enemies.Length==0?"未确认基础出怪":"基础 "+s.enemies.Length+" 种敌人 · "+ranges;
    }
    internal static bool Valid(Board b){
        if(!b.ok||b.template!="sui"||b.floor is <1 or >10||b.Garden is not {} g||b.MindMap!=null||
           b.nodes is not {Count:>=2 and <=35}||b.edges is not {Count:>0 and <=90}||b.inferred is not {Count:0}||
           g.Mode is not (90 or 820 or 854)||g.Candle is <0 or >99||g.Hope is <0 or >999||g.Life is <0 or >999||
           g.Forecast==null||g.Weak==null||g.Prices==null||g.Bright==null||g.Lit==null||g.Paid==null)return false;
        if(g.Framed&&!g.HudFit)return false;
        if(g.HudFit&&(g.DeskFit||g.Hope!=null||g.Life!=null||g.Candle!=null||g.Anchor||g.Eligible||g.Forecast.Length>0))return false;
        if(g.DeskFit&&(g.Mode!=820||g.Hope!=null||g.Life!=null||g.Anchor||g.Eligible||g.Forecast.Length>0))return false;
        var sky=b.floor>8;int n=b.nodes.Count;
        bool Idx(int j)=>j>=0&&j<n;
        bool Pair(int[] e)=>e!=null&&e.Length==2&&e.All(Idx)&&e[0]!=e[1];
        bool Distinct(int[] arr)=>arr.All(Idx)&&arr.Distinct().Count()==arr.Length;
        if(b.nodes.Any(x=>x==null||!(x.x is >=0 and <=1&&x.y is >=0 and <=1)||x.row<0||x.col<0||
           x.row>(sky?4:6)||x.col>(sky?6:2)||!(sky?Inner:Field).Contains(x.type))||
           b.nodes.Select(x=>(x.row,x.col)).Distinct().Count()!=n||b.nodes.Count(x=>x.current)>1||
           b.edges.Any(e=>!Pair(e))||b.edges.Select(e=>(e.Min(),e.Max())).Distinct().Count()!=b.edges.Count||
           !Distinct(g.Weak)||!Distinct(g.Prices)||!Distinct(g.Bright))return false;
        foreach(var e in b.edges){
            var x=b.nodes[e[0]];var y=b.nodes[e[1]];
            if(sky?Math.Abs(x.row-y.row)+Math.Abs(x.col-y.col)!=1:
               x.col==y.col?Math.Abs(x.row-y.row)!=2:y.col!=x.col+1)return false;
        }
        if(sky){
            if(n<12||b.edges.Count<6||b.Here!=null||!Idx(g.Origin)||b.nodes[g.Origin].type!="起点"||
               b.nodes.Count(x=>x.type=="起点")!=1||g.Paid.Length!=0||g.Prices.Length!=0)return false;
            var o=b.nodes[g.Origin];
            if(o.row!=2||!(b.floor==9?o.col==3:o.col is 1 or 3 or 5))return false;
            return g.Lit.All(e=>Pair(e)&&GardenMap.Has(b.edges,e[0],e[1]))&&
                g.Bright.All(j=>b.nodes[j].type is not ("未明" or "起点"))&&
                g.Forecast.All(p=>p!=null&&Idx(p.Index)&&!g.Weak.Contains(p.Index)&&b.nodes[p.Index].type=="未明"&&Inner.Take(9).Contains(p.Name)&&p.Score is >0 and <=100)&&
                g.Forecast.Select(p=>p.Index).Distinct().Count()==g.Forecast.Length;
        }
        return !g.Anchor&&!g.Eligible&&g.Weak.Length==0&&g.Origin==-1&&g.Candle==null&&g.Lit.Length==0&&g.Bright.Length==0&&g.Forecast.Length==0&&
           b.nodes.Select(x=>x.col).Distinct().Count()>=2&&b.nodes.Count(x=>x.type!="未知")>=2&&
           g.Paid.All(e=>Pair(e)&&b.nodes[e[0]].col==b.nodes[e[1]].col&&GardenMap.Has(b.edges,e[0],e[1])&&
             ((b.nodes[e[0]].current&&g.Prices.Contains(e[1]))||(b.nodes[e[1]].current&&g.Prices.Contains(e[0]))));
    }
    internal static GardenRun Info(Run r)=>r.Garden??=new();
    internal static int? Stat(Run r,string key)=>int.TryParse(r.Balance(key)?.Split('/')[0],out int n)&&n>=0?n:null;
    internal static int? Ticket(Run r)=>r.Garden?.Bound==true?Stat(r,"票券"):r.AutoNumber("票券");
    internal static int? Candle(Run r,Board b)=>r.Floor==b.floor&&r.Map?.Signature()==b.Signature()?r.Garden?.Candles??(r.WindowOwns("烛火")?r.AutoNumber("烛火"):b.Garden?.Candle):b.Garden?.Candle;
    internal static int? Life(Run r)=>r.Garden?.OverLife??Stat(r,"目标生命值");
    internal static int? Hope(Run r)=>r.Garden?.OverHope??Stat(r,"希望");
    internal static void Record(Run r,Board b){
        var g=b.Garden!;var f=Info(r);
        // An entered balance expires on a new map reading. Neither a price
        // badge nor a change of floor tells us how many tickets were spent.
        if(r.Floor!=b.floor){f.TossFee=null;for(int i=0;i<r.Bag.Count;i++)if(r.Bag[i].type=="通宝"&&r.Bag[i].used)r.Bag[i]=r.Bag[i] with{used=false};}
        f.GoldChecked=f.ShieldChecked=false;f.LifeCap=null;
        f.Bound=false;f.Candles=null;f.OverLife=null;f.OverHope=null;
        void Update(string key,int? value){if(value==null)r.HudStats.Remove(key);else r.HudStats[key]=value.ToString()!;}
        Update("希望",g.Hope);Update("目标生命值",g.Life);Update("烛火",g.Candle);
        if(r.Floor!=b.floor){f.Exchanges=f.Gilded=0;f.ThirdChosen=false;}
    }
    internal static int? Exchange(int completed,bool flower,bool chosen){
        if(completed<0||completed>999)return null;
        if(completed<2||flower&&chosen)return 1;
        return completed<4?2:3;
    }
    internal static string Pos(Spot n)=>string.Concat((char)('A'+n.col),n.row+1);
    internal static string At(Board b,int i)=>Pos(b.nodes[i])+"  "+b.nodes[i].type;
    internal static string? Guess(Run r,Board b,int i)=>r.Difficulty==18&&b.observed&&b.auto&&!b.rewrite&&b.source=="窗口识别"&&
        b.Garden?.Forecast.FirstOrDefault(x=>x.Index==i) is {} q?$"推测 {q.Name} · 评分 {q.Score}":null;
}
