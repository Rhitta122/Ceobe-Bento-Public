using System.Text.RegularExpressions;
using static Tide.V2;
namespace Tide;

// Commentary is not an action. This shelf is deliberately separate from
// formation counts, visible hiring choices and the two map predictors.
internal static class GardenVisits
{
    internal static readonly string[] Shelves={"全部","入境","通宝","路线","招募","编队","资源","仙术杯"};
    internal sealed record Clip(int No,string Bv,string Kind,string Title,int? Level,bool Cup,int Duration,
        double[] Times,string Seen,string Use,string Limit,string Proof){
        internal bool Valid=>No is >=1 and <=8&&Bv!=null&&Regex.IsMatch(Bv,@"\ABV[A-Za-z0-9]{10}\z")
          &&Shelves[1..^1].Contains(Kind)&&Title is {Length:>0 and <=48}&&Level is null or >=0 and <=18
          &&Duration is >=1 and <=50000&&Times is {Length:>=2 and <=6}&&Times.SequenceEqual(Times.Distinct().OrderBy(t=>t))
          &&Times.All(t=>double.IsFinite(t)&&t>=0&&t<Duration)&&Proof is {Length:64}&&Proof.All(Uri.IsHexDigit)
          &&new[]{Seen,Use,Limit}.All(t=>t is {Length:>1 and <=300});
        internal string Grade=>Level.HasValue?"N"+Level.Value:"难度待核";
        internal string Link(int index)=>Valid&&index>=0&&index<Times.Length?
            $"https://www.bilibili.com/video/{Bv}/?p=1&t={(int)Times[index]}":"";
        internal string Clock(int index){
            double t=Times[index];
            return TimeSpan.FromSeconds(t).ToString(t>=3600?@"h\:mm\:ss":@"mm\:ss")+(t%1==.5?".5":"");
        }
        internal bool Fits(string category,string[] words){
            if(category=="仙术杯"?!Cup:category!=Shelves[0]&&category!=Kind)return false;
            string all=string.Join(" ",Title,Kind,Grade,Seen,Use,Limit,Bv,Cup?"仙术杯":"");
            return words.All(w=>all.Contains(w,StringComparison.OrdinalIgnoreCase));
        }
    }
    internal sealed record Collection(int Edition,string Author,int Uid,string Source,Clip[] Clips){
        internal bool Valid=>Edition==11&&Uid==402319748&&Author=="凉笙づ"&&Source is {Length:64}&&Source.All(Uri.IsHexDigit)
            &&Clips is {Length:>=8 and <=100}&&Clips.All(e=>e?.Valid==true)&&Clips.Select(e=>e.Bv).Distinct().Count()==8
            &&Clips.Select(e=>(e.Bv,e.Times[0])).Distinct().Count()==Clips.Length
            &&Clips.GroupBy(x=>x.No).Count()==8&&Clips.GroupBy(x=>x.No).All(g=>g.Select(x=>(x.Bv,x.Level,x.Cup,x.Duration)).Distinct().Count()==1);
    }
    static readonly Lazy<Collection?> Data=new(()=>{
        try{
            var x=GardenData.Read<Collection>("visits");
            return x?.Valid==true?x:null;
        }catch(Exception e)when(e is System.IO.IOException or JsonException or UnauthorizedAccessException or ArgumentException){return null;}
    });
    internal static Collection? All=>Data.Value;

    internal static string Context(Run r,Clip sample){
        if(r.Done)return "本局已结束，样例仅供回看。";
        int squad=GardenBand.Selected(r);
        string match=r.Difficulty<0||sample.Level==null?"先核实难度。":r.Difficulty!=sample.Level?"与本局难度不同。":"";
        string current=squad<2?"本局未选天师府，安全的角落和分类奖励条件另核。":GardenBand.Profiles[squad]+"。";
        string n(int? value)=>value?.ToString()??"待核";
        return match+current+(sample.Kind switch{
            "通宝"=>$"现有 {r.Bag.Count(x=>x.type=="通宝")} 枚通宝，{GardenData.Life(r)?.ToString()??"待核"} 生命。先看哪一枚已经投出。",
            "路线"=>$"票券 {n(GardenData.Ticket(r))}，预留 {r.Garden?.Reserve??0}。回到地图按本格价签核对。",
            "资源"=>$"源石锭 {n(GardenMarket.Ingots(r))}，目标生命 {n(GardenData.Life(r))}。",
            "编队"=>$"已登记可用 {GardenPlan.Active(r,false).Length} 人，其中伺烛客 {GardenPlan.Active(r,true).Length} 人。按关卡核对能上场的名单。",
            "招募"=>$"希望 {n(GardenData.Hope(r))}，留存券 {GardenStash.Current(r).Length} 张。实际可招范围取决于新券面。",
            _=>$"已登记可用伺烛客 {GardenPlan.Active(r,true).Length} 人。燃烛与普通招募分开核对。"
        });
    }
}
