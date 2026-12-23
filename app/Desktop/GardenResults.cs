using static Tide.V2;
namespace Tide;

internal static class GardenResults
{
    internal sealed record Squad(string Rule,int Rows,int Uploads,int First,int Three,int Base,int BaseThree){
        internal string Name=>Rule switch{
            "stage"=>"关卡记录","context"=>"关卡和队友","party"=>"同队记录",_=>"编队频次"
        };
        internal bool Valid=>Rule is "base" or "party" or "stage" or "context"
            &&Uploads>=0&&Rows>=Uploads&&First>=0&&Three>=First&&Three<=Rows
            &&Base>=0&&BaseThree>=Base&&BaseThree<=Rows;
    }
    internal sealed record Sample(int Zone,int Train,int Boards,bool Live,int[]? Kinds,int Correct,int Rated,
        int Skipped,int Uploads,int Visible,int AtSame,int Budget,int BudgetRated,int Total){
        internal bool Valid=>Zone is 9 or 10&&Train>=0&&Boards>=0&&Rated>=0&&Skipped>=0&&Correct>=0&&Uploads>=0
            &&Correct<=Rated&&Rated<=Visible&&AtSame>=0&&AtSame<=Rated&&Budget>=0&&Budget<=BudgetRated
            &&BudgetRated<=Visible&&BudgetRated<=Total&&Total==Rated+Skipped
            &&(!Live||Rated>=15&&Correct>AtSame&&Correct>Budget&&Uploads>=4
                &&Kinds is {Length:>0}&&Kinds.All(k=>k is >=1 and <=9));
        internal string Scope=>Live&&Valid?"只提示"+string.Join("、",Kinds!.Select(k=>GardenData.Inner[k-1])):"只看实读";
        internal static string Fraction(int a,int b)=>b>0?$"{a} / {b}":"—";
    }
    internal sealed record Sheet(int Edition,bool Complete,string Author,int Fit,int Select,int Test,int Parts,
        int Seconds,Sample[] Zones,Squad? Team){
        internal bool Valid=>Edition==1&&Fit>0&&Select>0&&Test>0&&Parts>=Fit+Select+Test&&Seconds>0
            &&Zones is {Length:2}&&Zones[0].Zone==9&&Zones[1].Zone==10
            &&Zones.All(v=>v.Valid&&v.Boards<=Fit&&v.Uploads<=Test)
            &&(Complete?Team is {Valid:true}&&Team.Uploads<=Test:Team==null&&Zones.All(z=>!z.Live));
    }
    internal sealed record Stat(int Area,int Type,int Count,int Hit,int Miss,int Unseen,int Sources){
        internal bool Valid=>Area is 9 or 10&&Type is >=1 and <=9&&Hit>=0&&Hit<=Count&&Count<=2000&&Sources>=0&&Sources<=Count&&Sources<=10&&Miss is >=0 and <=2000&&Unseen is >=0 and <=2000;
        internal string Name=>GardenData.Inner[Type-1];
        internal bool Safe=>Count>=5&&Sources>=3&&Hit*100>=45*Count;
        internal string Text=>$"{Name}   {Hit}/{Count}    ·    误报 {Count-Hit}    漏报 {Miss}    未核 {Unseen}    ·    {Sources} 稿";
    }
    static readonly Lazy<Stat[]> breakdown=new(()=>{
        try{return GardenData.Read<Stat[]>("classes")??Array.Empty<Stat>();}
        catch(Exception e)when(e is IOException or System.Text.Json.JsonException or ArgumentException){return Array.Empty<Stat>();}
    });
    internal static Stat[] Details(Sample q,Stat[]? source=null){
        var rows=(source??breakdown.Value).Where(v=>v?.Area==q.Zone).ToArray();
        if(!q.Valid||rows.Length is 0 or >9||!rows.All(v=>v.Valid)||
            rows.Select(v=>v.Type).Distinct().Count()!=rows.Length||
            rows.Sum(v=>v.Count)!=q.Rated||rows.Sum(v=>v.Hit)!=q.Correct||rows.Sum(v=>v.Unseen)!=q.Skipped||
            rows.Sum(v=>v.Miss+v.Hit)>q.Visible||rows.Any(v=>v.Sources>q.Uploads)||
            q.Live&&(!rows.All(v=>v.Safe)||!rows.Select(v=>v.Type).SequenceEqual(q.Kinds!)))return Array.Empty<Stat>();
        return rows;
    }
    static Sheet? Read(){
        try{
            var s=GardenData.Read<Sheet>("fieldnotes");
            return s.Valid&&(!s.Complete||s.Team!.Rule==GardenStudy.Model.Rule)?s:null;
        }
        catch(Exception e) when(e is IOException or System.Text.Json.JsonException or ArgumentException or NullReferenceException){
            return null;
        }
    }
    static readonly Lazy<Sheet?> data=new(Read);
    internal static Sheet? Evidence=>data.Value;
}
public sealed partial class Shell
{
    UIElement GardenReport(bool game){
        if(GardenResults.Evidence is not {} s)return WrapText("当前资料缺少可核验结果。",14,Sub);
        var view=V();
        string total=s.Fit+s.Select+s.Test+" 稿    /    "+s.Parts+" 段";
        view.Children.Add(Pair(GardenTitle("开图提示","N18"),T(total,14,Skin.Ghost,true)));
        view.Children.Add(WrapText(s.Author+"的界园通关录像按整稿拆分。"+s.Fit+" 稿学习，"+s.Select+" 稿选方法，"+s.Test+" 稿单独检验。",13,Sub,M(0,7)));
        if(GardenFieldbook.Read()!=null){
            var show=Pill("拾遗复盘    ›",()=>ChangeField(1,game),true,true,32,11);
            var fare=Pill("纵移票价    ›",()=>ChangeField(2,game),false,true,32,11);
            show.Name="OpenField";fare.Name="OpenFare";
            var hint=WrapText("另看凉笙づ的实战    /    8 张是非境开局图和一次票券结算",13,Skin.Second,M(0,7,9,5));
            view.Children.Add(MarginOf(Pair(hint,H(show,MarginOf(fare,M(6,0,0,0)))),M(0,4,0,6)));
        }
        foreach(var q in s.Zones){
            var title=Pair(T(GardenData.Area(q.Zone)+"    "+(s.Complete?q.Scope:"待检验"),16,q.Live?Skin.Accent:Ink,true),
                T($"训练   {q.Boards} 局  ·  {q.Train} 格",13,Skin.Ghost));
            var part=V(title);
            if(s.Complete){
                const string unit="   /   ";
                var score=q.Total==0?"没有符合提示条件的格子":$"提示 {q.Total} 格    ·    揭晓 {q.Rated} 格    ·    命中 {q.Correct} 格    ·    未核 {q.Skipped} 格";
                part.Children.Add(WrapText($"检验可核对 {q.Visible} 格  ·  "+score,14,q.Live?Skin.Second:Sub,M(0,7)));
                if(q.Rated>0){
                    part.Children.Add(WrapText($"提示命中    {GardenResults.Sample.Fraction(q.Correct,q.Rated)}"+unit+
                         $"按常见程度猜同一批格    {GardenResults.Sample.Fraction(q.AtSame,q.Rated)}"+unit+
                         $"同样次数另选格    {GardenResults.Sample.Fraction(q.Budget,q.BudgetRated)}",13,Sub,M(0,5)));
                }
                var details=GardenResults.Details(q);
                if(details.Length>0){
                    var more=V();
                    foreach(var stat in details)
                        more.Children.Add(WrapText(stat.Text,13,stat.Safe?Skin.Second:Amber,M(0,5)));
                    more.Children.Add(WrapText("命中数 / 已揭晓提示数。漏报只计确认揭晓的格子，未核另列。同一稿可能有多种提示。",12,Muted,M(0,6,6,4)));
                    more.Visibility=Visibility.Collapsed;
                    var toggle=Pill("分类明细",()=>more.Visibility=more.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible,false,true,25,8);
                    toggle.Name="DetailArea"+q.Zone;
                    string detail=details.FirstOrDefault(a=>!a.Safe) is {} bad?$"{bad.Name}仅中 {bad.Hit}/{bad.Count}，这组不在局内显示。":"整组未通过，局内不显示。";
                    if(q.Live){
                        var weak=details.OrderBy(s=>s.Hit/(double)s.Count).First();
                        detail=$"{weak.Name}提示有 {weak.Count-weak.Hit} 次误报，别据此耗尽烛火。";
                    }
                    part.Children.Add(Pair(WrapText(detail,13,q.Live?Sub:Amber,M(0,6)),toggle));
                    part.Children.Add(more);
                }else if(!q.Live&&q.Total>0)part.Children.Add(WrapText("这组预估未通过检验，局内不显示。",13,Sub,M(0,6)));
            }
            view.Children.Add(MarginOf(Boxed(part,Skin.Surface,0,12),M(0,8,6,0)));
        }
        view.Children.Add(WrapText("只在 N18 初进内境、连续两次读图一致时保留提示。弱读和未揭晓格不算命中。可在个人数据里核对本局。",13,Sub,M(0,10)));
        if(s.Team is {} m){
            view.Children.Add(Rule(9));view.Children.Add(GardenTitle("编队参考","SQUAD"));
            view.Children.Add(WrapText($"检验 {m.Uploads} 稿的 {m.Rows} 个位置。隐藏一名六星，在同职业里试着找回这名队员。",13,Sub,M(0,8)));
            view.Children.Add(WrapText($"{m.Name}    首位 {m.First}    前三 {m.Three}"+(m.Rule=="base"?"":$"      /      编队频次    首位 {m.Base}    前三 {m.BaseThree}"),15,Skin.Second,M(0,7)));
            view.Children.Add(WrapText("这里只检查阵容排序。实战看本局券面、希望、精英和当前缺口，不能由此推算胜率。",13,Sub,M(0,7,0,10)));
        }
        return Scroll(view);
    }
}
