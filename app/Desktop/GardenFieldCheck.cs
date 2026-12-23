using System.IO;
using System.Text.Json;
using GF=Tide.GardenFieldbook;
namespace Tide;

public sealed partial class Shell
{
    static void CheckFieldbook(Action<bool,string> check){
        var book=GF.Read()??throw new InvalidDataException("拾遗复盘未载入");
        check(book.Valid&&book.Card.Sum(r=>r.Hidden)==183&&book.Card.Sum(r=>r.Hit)==34&&
            book.Card.Sum(r=>r.Missed.Length)==7&&book.Card.Sum(r=>r.Compare)==9,"另一个作者的开局卡和后续观察次数相符");
        foreach(var r in book.Card){
            check(r.Valid&&r.Tiles.Where(t=>t[2]>0).All(t=>(t[3]>0)==GF.Edge(t[0])&&r.Link(t[2]).Contains(r.Bv)),
                "覆盖全部开局边列问号，时码只指回本稿 "+r.No);
            check(r.Link(0)==""&&r.Link(r.At-1)==""&&r.Link(r.Duration*2+1)==""&&
                r.Link(r.At).EndsWith("&t="+(r.At-1)/2),"拒绝拼接不在清单内的时间 "+r.No);
            check(!(r with {Bv=r.Bv+"?"}).Valid&&!(r with {Tiles=r.Tiles.Append(r.Tiles[0]).ToArray()}).Valid&&
                !(r with {Lines=r.Lines.Append(new[]{0,34,1}).ToArray()}).Valid,"拒绝错误稿号、重叠格与跨图线 "+r.No);
        }
        var first=book.Card.First();
        var altered=first.Tiles.Select(t=>t.ToArray()).ToArray();
        altered.First(t=>t[3]>0)[2]=first.At;
        check(!(first with {Tiles=altered}).Valid&&!(book with {Card=book.Card.Reverse().ToArray()}).Valid,"不许用开局当揭晓或换序");
        var data=File.ReadAllBytes(Path.Combine(Catalog.Base,"data","sui","fieldbook11.json"));data[^1]^=1;
        check(GF.Decode(data)==null&&GF.Decode(Array.Empty<byte>())==null,"损坏的复盘页不显示");
        var fare=book.Payment;
        check(fare.Link(1)=="https://www.bilibili.com/video/BV1CnVP6HEn5/?p=1&t=7345"&&fare.Time(1)=="2:02:25"&&
            fare.Link(-1)==""&&fare.Link(8)==""&&!(fare with {Price=2}).Valid&&!(fare with {After=17}).Valid,"确认扣三张，回图净少两张");
        var b=GardenExample(3);
        string Why(int i)=>GardenBoundary.Explain(b,i);
        string frozen=JsonSerializer.Serialize(b);
        check(Why(14).Contains("拾遗")&&Why(20).Contains("拾遗")&&JsonSerializer.Serialize(b)==frozen,"左右侧位置说明不改图、不写预测");
        check(Why(b.Garden!.Origin)==""&&Why(-1)==""&&Why(35)==""&&
            Why(b.nodes.FindIndex(n=>n.col is >0 and <6&&n.type=="未明"))=="","中间五列、起点及无效位置不提示");
        b.Garden.Weak=new[]{14};check(Why(14).Contains("待核")&&!Why(14).Contains("拾遗"),"轮廓不确定先核对位置");
        b.Garden.Weak=new[]{b.Garden.Origin};check(!Why(20).Contains("拾遗"),"起点不明时不套位置规则");
        b.Garden.Weak=Array.Empty<int>();b.nodes[20].type="祸乱";check(Why(14).Contains("待核")&&Why(20)=="","另一侧矛盾先核对");
        b.nodes[20].type="未明";b.Garden.Notice=true;check(Why(14)=="","有遮挡时不套用");
        b.Garden.Notice=false;b.rewrite=true;check(Why(14)=="","改写时不套用");
        b.rewrite=false;b.floor=10;check(b.Valid()&&Why(14)=="","今昔境同位置禁用");
        b=GardenExample(4);check(Why(0)=="","已经揭晓的格子不重复说明");
        b=GardenExample(0);check(Why(0)=="","外境不套用");
    }
}
