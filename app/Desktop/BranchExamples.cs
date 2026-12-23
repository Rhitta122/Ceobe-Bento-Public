using static Tide.V2;
namespace Tide;

// A separate, user-initiated lookup. These rows never reach Infer, FogAudit or
// the journal. Keep ordinary nodes visible alongside interesting outcomes.
internal static class BranchExamples{
    public static AnnualStudy.Example[] Find(IEnumerable<AnnualStudy.Example> rows,
            FilmStudy.Pattern layout,int row,PublicRoutes.Prior routes){
        int n=layout.Shape.Length;
        if(layout.Floor is <2 or >5||n is <2 or >4||row<0||row>=n||layout.Left.Length!=n||
            layout.Right.Length!=n||layout.Vertical.Length!=n-1||layout.Shape[row]!='?'||
            layout.Left[row] is not (>= '1' and <= '4')||layout.Right[row] is not (>= '1' and <= '4')||
            routes.Unique!="")return Array.Empty<AnnualStudy.Example>();
        bool Fits(AnnualStudy.Cell c){
            if(!c.@checked||c.area!=layout.Floor||c.shape.Length!=n||c.row!=row+1||
               c.left[row]!=layout.Left[row]||c.right[row]!=layout.Right[row])return false;
            for(int i=Math.Max(0,row-1);i<=Math.Min(row,n-2);i++)
                if(layout.Vertical[i]=='1'&&c.vertical[i]!='1')return false;
            return true;
        }
        var result=rows.Where(x=>Fits(x.Cell)).OrderByDescending(x=>x.Cell.shape==layout.Shape)
            .ThenByDescending(x=>x.Source.date).ThenBy(x=>x.Source.bv,StringComparer.Ordinal)
            .ThenBy(x=>x.Source.part).ThenBy(x=>x.Cell.before).ToArray();
        if(result.Select(x=>x.Source.bv).Distinct().Take(2).Count()<2||
           result.Any(x=>!routes.Permits(x.Cell.label)))return Array.Empty<AnnualStudy.Example>();
        return result;
    }
}

public sealed partial class Shell{
    UIElement? BranchLookup(Board b,int index){
        if(!AnnualStudy.Ready||run.Difficulty!=15||example||!b.observed)return null;
        var observed=FilmStudy.Observed(b,index,run.Difficulty,out int row);
        if(observed==null)return null;
        var rows=BranchExamples.Find(AnnualStudy.Rows,observed,row,PublicRoutes.Infer(b,index));
        if(rows.Length==0)return null;
        int count=rows.Select(x=>x.Source.bv).Distinct().Count();
        var panel=V();
        var extra=V();
        bool visible=false;
        void Toggle(){
            visible=!visible;
            extra.Children.Clear();
            if(visible){
                string criteria=$"第 {b.floor} 层   自上第 {row+1} / {observed.Shape.Length} 格   "+
                    $"来路 {observed.Left[row]}   去路 {observed.Right[row]}";
                extra.Children.Add(T(criteria,12,Sub,false,M(0,4)));
                extra.Children.Add(WrapText("本格已见连线相同，其他格可能不同。",12,Sub,M(0,0,0,4)));
                var groups=new WrapPanel();
                foreach(var g in rows.GroupBy(x=>x.Cell.label).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal))
                    groups.Children.Add(T(g.Key+" "+g.Count()+" 格",12,Ink,false,M(0,0,8,4)));
                extra.Children.Add(groups);
                var item=V();
                void Show(int pos){
                    item.Children.Clear();
                    var e=rows[pos];
                    var prev=Pill("上一格",()=>Show(pos-1),false,false,24,7);prev.IsEnabled=pos>0;
                    var next=Pill("下一格",()=>Show(pos+1),false,false,24,7);next.IsEnabled=pos+1<rows.Length;
                    item.Children.Add(H(prev,T($"{pos+1} / {rows.Length}",12,Ink,false,M(4,0,9)),next));
                    var title=WrapText($"{e.Cell.label}   ·   {e.Source.date}   P{e.Source.part}",12,Mint,M(0,5));
                    title.ToolTip=GeometryNote(e.Cell)+"\n"+e.Source.Location+"   "+e.Source.title;
                    item.Children.Add(title);item.Children.Add(StudyLinks(e));
                }
                Show(0);extra.Children.Add(item);
                panel.UpdateLayout();
                panel.BringIntoView();
            }
        }
        var btn=Pill($"连线对照  ·  {count} 稿  {rows.Length} 格",Toggle,false,false,25,8);
        btn.ToolTip="点击展开或收起。按本格连线查已核录像，包含普通节点。不会改变地图推测。";
        btn.HorizontalAlignment=HorizontalAlignment.Left;
        panel.Children.Add(btn);panel.Children.Add(extra);
        return panel;
    }
}
