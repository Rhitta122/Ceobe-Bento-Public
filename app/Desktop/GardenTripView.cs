using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    bool gardenJourney,gardenTight;
    int gardenWalk,gardenTurn;
    UIElement TripSwitch(bool game,bool show,StackPanel list){
        if(GardenJourneys.All.Length==0)return Scroll(list);
        var toggle=Pill(show?"返回单步岔路":"连续纵移   ›",()=>{
            gardenJourney=!show;gardenTurn=0;GardenDraw(game);
        },!show,true,30,6);
        toggle.Name="TripSwitch";
        return Area(MarginOf(toggle,M(0,0,4,8)),Scroll(list));
    }
    UIElement TripViewer(bool game){
        var all=GardenJourneys.All;
        int ix=Math.Clamp(gardenWalk,0,all.Length-1);
        var trip=all[ix];
        int turn=Math.Clamp(gardenTurn,0,trip.Steps.Length-1);
        var shot=trip.Steps[turn];int used=3*trip.Steps.Take(turn).Count(t=>t.Side);
        var list=V(T("后续价签   /   "+all.Length+" 段",13,Skin.Second,true,M(4,0,0,6)));
        for(int j=0;j<all.Length;j++){
            var q=all[j];int k=j;bool active=ix==k;
            var title=V(WrapText(q.Name+"   "+q.End,14,active?Skin.Accent:Ink),
                T(GardenData.Area(q.Steps[0].Map.floor)+"    "+q.Steps[0].Stamp,12,Sub,false,M(0,3)));
            var pick=Flat(title,()=>{gardenWalk=k;gardenTurn=0;GardenDraw(game);},q.Name+" · "+q.End,active?Skin.Tile:"Transparent",8);
            pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            pick.Name="TripPick"+k;
            if(active)pick.Loaded+=(_,_)=>pick.BringIntoView();
            list.Children.Add(MarginOf(pick,M(0,0,4,3)));
        }
        int have=gardenTight?7:14,hold=gardenTight?2:5;
        var budget=Pill($"试算  {have} 票 · 留 {hold}   ⇄",()=>{gardenTight=!gardenTight;GardenDraw(game);},false,true,28,7);
        budget.Name="TripBudget";
        var heading=Pair(WrapText($"N18   {GardenData.Area(shot.Map.floor)}    /    "+trip.Name,16,Skin.Light),budget);
        var tabs=H();
        for(int j=0;j<trip.Steps.Length;j++){
            var v=trip.Steps[j];int k=j;
            var jump=Pill((j+1)+"   "+v.Map.Here!.type,()=>{gardenTurn=k;GardenDraw(game);},j==turn,true,29,7);
            jump.Name="TripStep"+j;
            tabs.Children.Add(MarginOf(jump,M(0,5,4)));
        }
        var body=V(heading,tabs);
        var chart=new Border{Height=game?226:238,Child=GardenChart(shot.Map,game,false,shot.Next,true)};
        // Keep the pricing consequence above the fold even on the 960 px desk.
        var gate=shot.Next<0?"当前 "+shot.Current+"   ·   本段结束":shot.Current+"  ›  "+GardenData.At(shot.Map,shot.Next)+"     "+shot.Move;
        var read=WrapText(gate,14,Skin.Accent);read.Name="TripNow";
        var source=Pill(shot.Stamp+" ↗",()=>Link(trip.Url(turn)),false,true,28,7);
        source.Name="TripSource";
        body.Children.Add(Pair(read,source));
        int free=have-hold-trip.Fee;
        var spent=WrapText("仅算纵移    到此 "+used+" 票  /  全段 "+trip.Fee+" 票。"+
            (free>=0?$"留 {hold} 后还可用 {free} 票。":$"守住预留还缺 {-free} 票。"),13,free>=0?Skin.Second:Amber,M(0,5));
        spent.Name="TripBalance";
        body.Children.Add(spent);body.Children.Add(chart);
        var contrast=WrapText(GardenJourneys.Compare(trip,turn),13,Sub,M(0,5));contrast.Name="TripCompare";body.Children.Add(contrast);
        body.Children.Add(WrapText($"丶明久   {trip.Bv}   P{trip.Part}    /    根据连续画面重建。列号随画面重排，余额是假设值，不含节点收支。",12,Muted,M(0,6)));
        var page=Scroll(body);
        page.Name="TripPane";chart.Name="TripMap";
        page.SizeChanged+=(_,_)=>{
            // Let short windows show the last map row before the notes.
            double y=chart.TranslatePoint(new Point(0,0),body).Y;
            if(y<=0||page.ActualHeight<=0)return;
            // Layout rounding can turn 163 DIPs into 162 2/3 at 150% scale.
            // Round the minimum up to a whole physical pixel, keeping space for the last row.
            double scale=System.Windows.Media.VisualTreeHelper.GetDpi(page).DpiScaleY;
            double minChart=Math.Ceiling(163*scale)/scale;
            chart.Height=Math.Clamp(page.ActualHeight-y-6,minChart,game?228:308);
        };
        return GardenSplit(page,TripSwitch(game,true,list),190,true);
    }
}
