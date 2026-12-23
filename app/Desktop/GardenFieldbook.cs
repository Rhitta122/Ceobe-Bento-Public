using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Tide;

// Published observations only. This type deliberately has no Run, Board,
// training, currency, navigation or user-save conversion.
internal static class GardenFieldbook
{
    const string Hash="5E09EABC857FDFDAEDA64D11961D82232E5C3618CC94F2085CBC0FE20F8BF8D4";
    internal static bool Edge(int i)=>i is >=0 and <35&&i%7 is 0 or 6;
    internal static string Pos(int i)=>string.Concat((char)('A'+i%7),i/7+1);
    internal static string Name(int label)=>GardenData.Inner[label-1];
    static bool Id(string id)=>id!=null&&Regex.IsMatch(id,@"\ABV[A-Za-z0-9]{10}\z");
    static string Jump(string bv,int tick)=>Id(bv)&&tick>0?$"https://www.bilibili.com/video/{bv}/?p=1&t={(tick-1)/2}":"";
    static string Stamp(int tick){
        int n=tick-1;
        return TimeSpan.FromSeconds(n/2).ToString(n>=7200?@"h\:mm\:ss":@"mm\:ss")+(n%2!=0?".5":"");
    }
    internal sealed record Entry(int No,string Bv,int Duration,int At,int[][] Tiles,int[][] Lines){
        // Each row holds index, observed kind, observation tick (0 at start),
        // original outer-column forecast, and the same-budget control.
        internal int Hit=>Tiles.Count(x=>x[3]==1&&x[1]==4);
        internal int[] Missed=>Tiles.Where(x=>x[2]>0&&x[1]==4&&x[3]==0).Select(x=>x[0]).ToArray();
        internal int Compare=>Tiles.Count(x=>x[4]==1&&x[1]==4);
        internal int Hidden=>Tiles.Count(x=>x[2]>0);
        internal bool Valid{
            get{
                if(No is <1 or >8||!Id(Bv)||Duration is <1 or >50000||At<1||At>Duration*2||
                    Tiles is not {Length:>=18 and <=32}||Lines is not {Length:>=6 and <=58})return false;
                var set=new HashSet<int>();
                foreach(var x in Tiles){
                    if(x is not {Length:5}||x[0] is <0 or >34||!set.Add(x[0])||x[1] is <1 or >11 or 10||
                        (x[0]==17)!=(x[1]==11)||Edge(x[0])&&x[1]!=4||x[4] is <0 or >1)return false;
                    if(x[2]==0){if(x[3]!=0||x[4]!=0)return false;}
                    else if(x[2]<=At||x[2]>Duration*2||x[3]!=(Edge(x[0])?1:0)||x[0]==17)return false;
                }
                if(!set.Contains(17)||Tiles.Sum(t=>t[4])!=Hit)return false;
                var edges=new HashSet<(int,int)>();
                foreach(var e in Lines){
                    if(e is not {Length:3}||e[2] is <0 or >1||!set.Contains(e[0])||!set.Contains(e[1])||e[0]>=e[1]||
                        Math.Abs(e[0]%7-e[1]%7)+Math.Abs(e[0]/7-e[1]/7)!=1||!edges.Add((e[0],e[1])))return false;
                    if(e[2]==1&&Tiles.Any(t=>t[2]!=0&&(t[0]==e[0]||t[0]==e[1])))return false;
                }
                return true;
            }
        }
        internal string Link(int tick)=>Valid&&(tick==At||tick>At&&Tiles.Any(t=>t[2]==tick))?Jump(Bv,tick):"";
        internal string Time(int tick)=>Stamp(tick);
        internal string Label=>$"第 {No:00} 稿";
    }
    internal sealed record Fare(string Bv,int[] Clock,int Before,int Price,int After,int Return){
        internal bool Valid=>Bv=="BV1CnVP6HEn5"&&Before==19&&Price==3&&After==Before-Price&&Return==17&&
            Clock!=null&&Clock.SequenceEqual(new[]{7334,7345,7352,7538,7540,7544,7564,7569});
        internal string Link(int i)=>Valid&&i>=0&&i<Clock.Length?Jump(Bv,Clock[i]*2+1):"";
        internal string Time(int i)=>Stamp(Clock[i]*2+1);
    }
    internal sealed record Book(int Edition,Entry[] Card,Fare Payment){
        internal bool Valid=>Edition==11&&Payment?.Valid==true&&Card is {Length:8}&&Card.All(x=>x?.Valid==true)
            &&Card.Select(x=>x.Bv).Append(Payment.Bv).Distinct().Count()==9
            &&Card.Select(x=>x.No).SequenceEqual(Enumerable.Range(1,8))&&Card.Sum(x=>x.Hidden)==183&&
            Card.Sum(x=>x.Hit)==34&&Card.Count(x=>x.Hit>0)==7&&Card.Sum(x=>x.Missed.Length)==7&&Card.Sum(x=>x.Compare)==9;
    }
    internal static Book? Decode(byte[] raw){
        if(raw==null||raw.Length>100000||Convert.ToHexString(SHA256.HashData(raw))!=Hash)return null;
        var book=JsonSerializer.Deserialize<Book>(raw);
        return book?.Valid==true?book:null;
    }
    static readonly Lazy<Book?> Data=new(()=>{
        try{return Decode(File.ReadAllBytes(Path.Combine(Catalog.Base,"data","sui","fieldbook11.json")));}
        catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException or ArgumentException){return null;}
    });
    internal static Book? Read()=>Data.Value;
}

// PRTS, 岁的界园志异 → 是非境. A manually selected reference, independent
// of the experiment above. Visible types, paths and forecasts stay untouched.
internal static class GardenBoundary
{
    internal static string Explain(Board b,int index){
        if(b.floor!=9||!b.Valid()||b.rewrite||b.Garden is not {Notice:false} g||index<0||index>=b.nodes.Count||
            b.nodes[index].type!="未明"||b.nodes[index].col is not (0 or 6))return "";
        if(g.Weak.Contains(index)||g.Weak.Contains(g.Origin)||b.nodes.Count>32||
            b.nodes.Any(t=>t.col is 0 or 6&&t.type is not ("未明" or "拾遗")))
            return "边列位置待核。先看起点和两侧列是否对齐。";
        return "是非境规则    中心五列以外的节点是拾遗。此格尚未揭晓，能否进入看亮线，具体奖励看详情。";
    }
}
