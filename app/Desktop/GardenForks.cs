using static Tide.V2;
using GS=Tide.GardenStudy;
namespace Tide;

// Separate, read-only cases. A title and an aligned destination support a
// comparison of visible alternatives, not the player's reasoning or ticket delta.
internal static class GardenForks
{
    internal sealed record Clip(int Part,int No,string Bv,string Stage,string Title,int Chosen,bool Side,int Matched,int Edges,
        Board Entry,Board Exit,double From,double Intro,double To,string[] Squad,string Note,int[] Options){
        internal string Key=>Bv+"-"+Part+"-"+(int)From;
        internal Spot Destination=>Entry.nodes[Chosen];
        internal string Prefix=>Side?"纵移":"前进";
        internal string Link(double t)=>"https://www.bilibili.com/video/"+Bv+"/?p="+Part+"&t="+(int)t;
        internal string Position=>GardenData.Pos(Entry.Here!)+" → "+GardenData.Pos(Destination);
        internal bool Valid{
            get{
                if(!Entry.Valid()||!Exit.Valid()||Entry.floor!=Exit.floor||Entry.floor>=9||Entry.Here==null||Exit.Here==null
                  ||Entry.Garden!.Notice||Exit.Garden!.Notice||Entry.auto||Exit.auto||Chosen<0||Chosen>=Entry.nodes.Count
                  ||Matched<3||Edges<1||!Options.Contains(Chosen)||Options.Length!=Options.Distinct().Count()
                  ||Part is <1 or >2||No is <1 or >33||!(0<From&&From<Intro&&Intro<To&&To-From<=460)
                  ||!System.Text.RegularExpressions.Regex.IsMatch(Bv,@"^BV[0-9A-Za-z]{10}$"))return false;
                int at=Entry.nodes.IndexOf(Entry.Here);
                bool Linked(int i)=>i>=0&&i<Entry.nodes.Count&&i!=at&&GardenMap.Has(Entry.edges,i,at)
                    &&(GardenPlan.Side(Entry,i,at)?GardenMap.Has(Entry.Garden.Paid,i,at):Entry.nodes[i].col==Entry.Here.col+1);
                if(!Options.All(Linked)||Side!=GardenPlan.Side(Entry,Chosen,at)||
                    Destination.type!=Exit.Here.type||Destination.row!=Exit.Here.row)return false;
                var kind=Destination.type switch{"紧急作战"=>"紧急","作战"=>"普通",_=>""};
                return kind!=""&&GardenData.Stages.Value.Any(t=>t.id==Stage&&t.name==Title&&t.kind==kind&&t.floors.Contains(Entry.floor));
            }
        }
        internal bool Similar(Board b,int i)=>b.floor==Entry.floor&&b.Here?.type==Entry.Here!.type
            &&i>=0&&i<b.nodes.Count&&b.nodes[i].type==Destination.type
            &&Side==(b.Here.col==b.nodes[i].col)&&Math.Sign(Destination.row-Entry.Here.row)==Math.Sign(b.nodes[i].row-b.Here.row);
    }
    static readonly Lazy<Clip[]> data=new(()=>GardenData.Read<Clip[]>("paths").Where(x=>x.Valid).ToArray());
    internal static Clip[] All=>data.Value;
    internal static Clip? Find(Run r,Board b,int i){
        if(r.Done||r.Difficulty!=18||b.floor>=9||b.Here==null||b.rewrite||b.Garden?.Notice!=false
            ||r.Map?.Signature()!=b.Signature()||!GardenPlan.Best(r,b).Any(q=>q.First==i))return null;
        return All.FirstOrDefault(p=>p.Similar(b,i));
    }
    internal static string Trade(Run r,Board b,int i){
        // Compare exactly the visible forward outlets. Do not assume another
        // side move, a future deposit or an unobserved edge will rescue a detour.
        if(!b.Valid()||b.floor>8||b.Garden!.Notice||b.rewrite||r.Done||i<0||i>=b.nodes.Count||b.Here==null
            ||r.Floor!=b.floor||r.Map?.Signature()!=b.Signature())return "";
        int at=b.nodes.IndexOf(b.Here);
        if(!GardenPlan.Side(b,i,at)||!GardenMap.Has(b.Garden.Paid,i,at)||!GardenPlan.Best(r,b).Any(q=>q.First==i))return "";
        int[] Forward(int k)=>b.edges.Where(t=>t[0]==k&&!GardenPlan.Side(b,k,t[1])&&b.nodes[t[1]].type!="未知")
            .Select(t=>t[1]).OrderBy(x=>b.nodes[x].row).ToArray();
        var direct=Forward(at);var side=Forward(i);
        string Listed(IEnumerable<int> rows)=>string.Join("、",rows.Select(q=>GardenData.At(b,q)));
        var common=direct.Intersect(side).ToArray();var opened=side.Except(direct).ToArray();var lost=direct.Except(side).ToArray();
        if(side.Length==0)return "尚未看清纵移后的出口，先向右查看连线。";
        string commonText=common.Length==0?"":"仍能接 "+Listed(common)+"。";
        string add=opened.Length==0?"":"可接 "+Listed(opened)+"。";
        string loss=lost.Length==0?"":"原路的 "+Listed(lost)+" 未见直连。";
        return commonText+add+loss;
    }
    internal static string Clock(double t)=>TimeSpan.FromSeconds(t).ToString(@"hh\:mm\:ss");
}
public sealed partial class Shell
{
    string gardenPathKey="";
    bool gardenAfter;
    void OpenGardenPath(GardenForks.Clip q,bool game){
        gardenPathKey=q.Key;gardenJourney=false;gardenAfter=false;gardenFilter=7;GardenGo(game,5);
    }
    UIElement GardenPaths(bool game){
        if(gardenJourney&&GardenJourneys.All.Length>0)return TripViewer(game);
        var clips=GardenForks.All;if(clips.Length==0)return WrapText("当前没有能核对的岔路记录。",14,Sub);
        var x=clips.FirstOrDefault(p=>p.Key==gardenPathKey)??clips[0];
        var list=V(T($"纵移 {clips.Count(p=>p.Side)}    /    前进 {clips.Count(p=>!p.Side)}",13,Skin.Second,true,M(4,0,0,7)));
        foreach(var q in clips){
            var on=q.Key==x.Key;
            var row=V(WrapText(q.Prefix+"    "+q.Title,14,on?Skin.Accent:Ink),
                T($"{GardenData.Area(q.Entry.floor)}   {GardenForks.Clock(q.From)}",12,Sub,false,M(0,2)));
            var b=Flat(row,()=>OpenGardenPath(q,game),q.Prefix+" / "+q.Title,on?Skin.Tile:"Transparent",9);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            if(on)b.Loaded+=(_,_)=>b.BringIntoView();
            list.Children.Add(MarginOf(b,M(0,0,4,3)));
        }
        var heading=WrapText($"N18    {x.Title}    /    {x.Prefix}"+(x.Side?"  票券 ×3":""),16,Skin.Light);
        var button=Pill("关卡打法",()=>{gardenTarget=x.Stage;gardenTeam=false;GardenGo(game,3);},false,true,29,7);
        var before=Pill("移动前",()=>{gardenAfter=false;GardenDraw(game);},!gardenAfter,true,29,8);
        var after=Pill("移动后",()=>{gardenAfter=true;GardenDraw(game);},gardenAfter,true,29,8);
        before.Name="ShowBefore";after.Name="ShowAfter";
        var body=V(Pair(heading,H(before,after,MarginOf(button,M(6)))),Gap(6));
        var chart=new Border{Height=game?272:292,Child=GardenChart(gardenAfter?x.Exit:x.Entry,game,false,gardenAfter?-1:x.Chosen,true)};
        body.Children.Add(chart);
        void Note(string t,string hue,int p=13)=>body.Children.Add(WrapText(t,p,hue,M(0,6,6)));
        string branch=string.Join("、",x.Options.Where(i=>i!=x.Chosen).Select(i=>GardenData.At(x.Entry,i)));
        Note(gardenAfter?"移动后    当前 "+GardenData.At(x.Exit,x.Exit.nodes.IndexOf(x.Exit.Here!))+"。卷动后列号从左侧重排。":
            x.Position+"    "+x.Entry.Here!.type+" → "+x.Destination.type+(branch==""?"":"    /    另见 "+branch),Skin.Accent,14);
        var times=H();
        foreach(var t in new[]{("起点",x.From),("战斗",x.Intro),("回图",x.To)}){
            var jump=Pill(t.Item1+" "+GardenForks.Clock(t.Item2)+" ↗",()=>Link(x.Link(t.Item2)),false,true,28,7);
            times.Children.Add(MarginOf(jump,M(0,6,3)));
        }
        body.Children.Add(times);
        Note(x.Note!=""?x.Note.Replace("7 → 4","7\u00A0→\u00A04"):x.Side?"图上有纵移 ×3 标记。实际余券另核，过关奖励会影响差额。":"前进走实线。图中只留两次都读清的格子与方向。",Skin.Second);
        if(x.Squad.Length>0)Note("战前编队可辨    "+string.Join("、",x.Squad)+"。不代表实际部署。",Sub);
        Note($"丶明久   {x.Bv}   P{x.Part}    /    两处各连续读图，重叠 {x.Matched} 格、{x.Edges} 条前向连线。只核路径，不推断选择原因。",Muted,12);
        return GardenSplit(Scroll(body),TripSwitch(game,false,list),196,true);
    }
}
