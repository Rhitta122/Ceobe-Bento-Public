using static Tide.V2;
namespace Tide;
public sealed partial class Shell {
    Board? iceSingle;
    // Every index in the original view is kept at the front of the union.
    // Only that original observation owns the meter, audit and journal.
    UIElement WholeIcePage(bool game,Board saved,RecallMaps.View whole){
        var chart=whole.Map;
        var canvas=new IceBoard(chart){RecallSpan=whole.Span};
        FloorHints(canvas,whole,saved);
        EnableRecallDrag(canvas,game,saved);
        var log=V();
        var report=MemoryFor(saved);
        var select=RouteInspector(chart,report,canvas,log,saved);
        canvas.SelectSpot=n=>{
            int i=chart.nodes.IndexOf(n);
            if(i<0)return;
            canvas.Mark(i);select(i);
        };
        string title=$"本层合图   ·   {chart.nodes.Select(n=>n.col).Distinct().Count()} 列";
        var side=MapSide(Scroll(V(T(title,15,Mint,true),Gap(6),
            WrapText("仅按已看清的路试算。未扫到的区域请缓慢拉回补读。",12,Sub),Rule(9),log)),12);
        side.Margin=M(12);side.Width=game?339:324;
        var single=RecallPill("原视野",()=>{iceSingle=saved;ShowIcePanel(game,0);},false,true,28,7);
        single.ToolTip="回到最新一帧，查阅原始线索、校正或记录足迹。";
        var zoom=RecallPill("放大回看",()=>SetRecall(game,new RecallCursor(run,saved)),true,true,28,7);
        var text=T($"{chart.nodes.Count} 格  /  {chart.edges.Count} 线",12,Sub);
        var bottom=Pair(text,H(single,zoom,Pill("查看本区关卡",()=>ShowIcePanel(game,1))));
        bottom.Margin=M(2,7);
        return Pair(Area(new Border(),MarginOf(canvas,M(14,0,14,0)),bottom),side);
    }
}
