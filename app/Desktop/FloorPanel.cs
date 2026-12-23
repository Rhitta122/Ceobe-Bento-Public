using static Tide.V2;
using static Tide.AnnualStudy;
namespace Tide;
public sealed partial class Shell {
    UIElement FloorPanel(){
        var body=V();
        body.Children.Add(CoachLabel("同一组线索，揭晓可以不同",Mint,17));
        body.Children.Add(WrapText("本局曾看清的格子可以回查。只凭历史相似度时，优先保留能改道的走法，问号不算已拿到的目标。",13,Ink,M(0,5,0,10)));
        if(Data==null)return Scroll(body);
        if(TrainedCoach.Ready){
            body.Children.Add(CoachLabel("N15  ·  指定目标探路",Mint,15));
            body.Children.Add(WrapText("在路线里设起点，选失与得、诡意行商、树篱之途或先行一步。有两条问号岔路时比较能顺路探到哪些格。单条路请点问号看提示。",13,Ink,M(0,4)));
            body.Children.Add(WrapText("44 稿回放中，行商弱线索覆盖了 45 格，只有 7 格揭晓为行商。金线按原路线计算，问号不作保底。",12,Amber,M(0,4,0,9)));
        }
        var train=Rows.Where(x=>!Data.holdout.Contains(x.Source.bv)&&x.Cell.@checked&&x.Cell.col.HasValue&&
            !(x.Cell.left+x.Cell.right+x.Cell.vertical).Contains('?'));
        var pairs=train.GroupBy(x=>new{x.Cell.area,x.Cell.col,x.Cell.row,x.Cell.shape,x.Cell.left,x.Cell.right,x.Cell.vertical})
            .SelectMany(g=>g.SelectMany(x=>g.Where(y=>string.CompareOrdinal(x.Source.bv,y.Source.bv)<0&&x.Cell.label!=y.Cell.label)
            .Select(y=>(a:x,b:y)))).Where(p=>Earlier(p.a).SetEquals(Earlier(p.b)))
            .OrderByDescending(p=>p.a.Source.bv=="BV148N765EZv"&&p.b.Source.bv=="BV1rgE76NE6Q"&&p.a.Cell.before==460.5)
            .ThenByDescending(p=>KeyNodes.Important(p.a.Cell.label)&&KeyNodes.Important(p.b.Cell.label))
            .ThenBy(p=>p.a.Source.bv,StringComparer.Ordinal).Take(2);
        HashSet<string> Earlier(Example x)=>x.Source.seen.Where(s=>s.area==x.Cell.area&&s.time<=x.Cell.before-1)
            .Select(s=>s.label).ToHashSet();
        foreach(var (a,b) in pairs){
            var cell=a.Cell;
            string segment=$"{cell.area} 层  ·  第 {cell.col} 列  ·  自上第 {cell.row} 格    /    本列 {cell.shape.Length} 格";
            string previous=CoachJoin(Earlier(a),"未见重点格");
            var list=V(CoachLabel(segment,Mint,14),
                WrapText($"都是 {cell.left[cell.row-1]} 入 {cell.right[cell.row-1]} 出，{Direction(cell)}。本列形状与连接记录相同。抽样前同层{(previous=="未见重点格"?"未记到重点格":"记到"+previous)}。",12,Sub,M(0,4,0,5)));
            foreach(var row in new[]{a,b}){
                var result=WrapText(row.Cell.label+"    "+row.Source.Location,13,Ink);
                result.ToolTip=GeometryNote(row.Cell);
                list.Children.Add(MarginOf(Pair(result,StudyLinks(row)),M(0,2)));
            }
            if(a.Source.bv=="BV148N765EZv"&&b.Source.bv=="BV1rgE76NE6Q"&&cell.before==460.5&&
                cell is {area:2,col:3,row:1,shape:"?战",left:"21",right:"11",vertical:"1"}&&
                FieldNotes.Current?.notes.FirstOrDefault(v=>v.source.bv=="BV1RE1dYTErQ"&&v.source.part==1&&
                    v.source.cid==26151946326&&v.source.sha=="B786E8E41228C6DBF4D34E29175ABFDBB5F3B11E25B9AD8FEEACF52034E399D7") is {} old){
                var historical=old.source;
                var pair=H(Stamp(historical,369.5,"隐藏","二层第三列上格"),Stamp(historical,688,"揭晓","不期而遇"));
                list.Children.Add(MarginOf(Pair(WrapText("不期而遇    "+historical.Location+" · 补充",13,Ink),pair),M(0,2)));
                list.Children.Add(WrapText("顶格有两条进路，下方接一场作战。三种揭晓都出现过。先走能保留岔路的入口，有 1 点也等看清后再决定要不要上行。",12,Amber,M(0,5)));
            }
            body.Children.Add(CoachStrip(list,true,9));
        }
        var doubleTree=Parts.FirstOrDefault(p=>p.bv=="BV11qAuzfEij"&&p.part==1&&!Data.holdout.Contains(p.bv));
        if(doubleTree!=null&&doubleTree.seen.Any(s=>s.area==5&&s.label==KeyNodes.Tree&&s.time<2346)&&
            doubleTree.rows.Any(r=>r.@checked&&r.area==5&&r.col==4&&r.row==1&&r.label==KeyNodes.Tree&&r.after==2365)){
            var row=new WrapPanel();
            foreach(var (t,label) in new[]{(2309d,"前一处"),(2346.5,"后方问号"),(2365d,"再见树篱")})
                row.Children.Add(Stamp(doubleTree,t,label,"第五层，先看第二列第三格，再看第四列顶格。"));
            body.Children.Add(CoachStrip(V(CoachLabel("同一层还会再遇到树篱",Mint),
                WrapText("第五层第二列已见树篱，第四列最上面的问号后来也显示树篱图案。第二处已经变暗，能看见并不等于走得到。",13,Ink,M(0,5)),row)));
        }
        var rewritten=Parts.FirstOrDefault(p=>p.bv=="BV1pTZcBSEFc"&&p.part==1);
        if(rewritten!=null&&rewritten.rows.Any(r=>r.@checked&&r.area==3&&r.row==2&&r.label=="安全的角落"&&r.after==861)){
            var line=new WrapPanel();
            foreach(var (t,label) in new[]{(667d,"隐藏"),(861d,"原揭晓"),(878d,"选密文"),(883.5,"改写后")})
                line.Children.Add(Stamp(rewritten,t,label,"三层第三列自上第二格，改写后的商店不记成原答案。"));
            body.Children.Add(CoachStrip(V(CoachLabel("先看帐篷，再看密文",Amber),
                WrapText("三层第三列自上第二格先显示安全的角落。密文生效后才变成诡意行商。学习时只收原揭晓，改写后的商店不再投票。",13,Ink,M(0,5)),line)));
        }
        if(FloorStudy.Current is {} m){
            var v=m.Locked??m.Dev;
            var ctx=v.Context;
            string kind=m.Locked==null?"开发稿逐稿验证":"独立留出的稿件";
            body.Children.Add(CoachStrip(V(CoachLabel("同层参考   /   "+(m.Enabled?"已启用":"未用于实战"),m.Enabled?Mint:Amber),
                WrapText($"{kind}共 {ctx.Bv} 稿、{ctx.N} 格。四类重点实际有 {ctx.Targets} 格。只看楼层，前两项包含正确类型 {v.Baseline.TopTwo} 格。加入更早的同层记录后 {ctx.TopTwo} 格，首选命中 {ctx.TopOne} 格。",13,Ink,M(0,5)),
                WrapText("四类以外合为一项参与排名。每稿分开验证，去掉二、四层固定末列。这里衡量候选排序，不计入你的命中率。",12,Sub))));
        }
        if(FieldNotes.Current is {} extra){
            var summary=V(CoachLabel("早期录像复核   /   未参与训练",Mint));
            foreach(var g in extra.groups){
                string group=g.group=="focus"?"按标题选的专题":"事先抽定";
                summary.Children.Add(WrapText($"{group} {g.parts} 稿，{g.bv} 稿有可比问号。共 {g.n} 格，其中重点 {g.targets} 格。只看楼层前两项命中 {g.@base} 格，加入同层记录后 {g.pairs} 格。",13,Ink,M(0,5)));
            }
            summary.Children.Add(WrapText("这 15 稿可比较的 5 个隐藏行商都没进前两项。想买设备时优先走已见的商店。",12,Amber,M(0,4)));
            summary.Children.Add(WrapText("两批分开看。早期录像版本、分队和选路都有差异，不能当作本局概率。",12,Sub));
            body.Children.Add(CoachStrip(summary));
        }
        return Scroll(body);
    }
}
