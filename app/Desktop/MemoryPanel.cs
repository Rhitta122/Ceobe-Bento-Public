using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    bool learnMaps;
    List<Run>? learnedRuns;
    (Board? map,int steps,int difficulty,MemoryReport? report) memoryCache;
    void ForgetReport(){learnedRuns=null;memoryCache=default;}
    List<Run> LearningHistory()=>learnedRuns??=db.Recent(100).Concat(ReplayHistory()).ToList();
    MemoryReport MemoryFor(Board? board){
        if(!learnMaps||board==null)return new();
        if(board==live&&run.Map is Board saved&&SamiMemory.SameView(saved,board))board=saved;
        if(memoryCache.map==board&&memoryCache.steps==run.Steps.Count&&memoryCache.difficulty==run.Difficulty)
            return memoryCache.report!;
        var report=example&&board.source=="路线示例"?ExampleMemory(board):
            SamiMemory.Analyze(run,board,LearningHistory(),focus:true);
        memoryCache=(board,run.Steps.Count,run.Difficulty,report);
        return report;
    }

    // Only the isolated example has synthetic history. No sample is written to a journal.
    static MemoryReport ExampleMemory(Board board){
        var history=new List<Run>();
        foreach(string name in new[]{"大迁徙","大迁徙","禁区"}){
            var old=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(board))!;
            old.source="窗口 · 可见节点";old.auto=old.observed=true;
            if(old.nodes.FirstOrDefault(n=>n.type=="凶戾的预感") is Spot risk)risk.type=name;
            if(old.nodes.FirstOrDefault(n=>n.type==KeyNodes.Mystery) is Spot mystery)
                mystery.type=history.Count<2?KeyNodes.Tree:KeyNodes.Lost;
            var game=new Run{Id=history.Count+1};game.Take(old);history.Add(game);
        }
        // Take stamps resources and gold onto its argument. This observation already
        // belongs to the demo journal, so building a view must leave it untouched.
        var current=new Run{Id=4,Floor=board.floor};current.Log("示例观测",board);
        return SamiMemory.Analyze(current,board,history);
    }

    static string MemoryText(Spot n,MemoryHint? hint){
        string info=IceData.Hint(n.type);
        if(hint==null||n.type!=KeyNodes.Mystery)return info;
        return hint.Summary+"\n"+hint.Detail+"\n"+info;
    }
    static int[] Targets(Board b,MemoryReport report)=>report.Hints.Keys
        .Where(i=>b.nodes[i].type==KeyNodes.Mystery)
        .OrderBy(i=>KeyNodes.Rank(report.Hints[i])).ThenBy(i=>i).ToArray();

    // Reuse the map inspector and keep the actual observation separate from suggestions.
    StackPanel MemoryInspector(Board? b,IceBoard view,int floor,Button add,Action<string> setType,bool game){
        var detail=V();
        var report=MemoryFor(b);
        var routeSlot=V();
        if(b!=null&&b.edges.Count>0)detail.Children.Add(routeSlot);
        var targets=b==null?Array.Empty<int>():Targets(b,report);
        var slots=new WrapPanel();
        var content=V();
        var sight=new Border{Margin=M(0,0,0,8),Visibility=Visibility.Collapsed};
        detail.Children.Insert(0,sight);
        void LocateHint(MemoryHint? h,int position){
            sight.Child=null;sight.Visibility=Visibility.Collapsed;
            if(!learnMaps||h==null||position<0)return;
            var group=V();
            var text=T("看线索  ›",12,Skin.Accent,true);
            var proof=IceEvidence(h,"尚未揭晓",true);
            proof.Visibility=Visibility.Collapsed;
            string id=(position+1).ToString("00");
            var key=Named(B("",()=>{
                bool open=proof.Visibility!=Visibility.Visible;
                proof.Visibility=open?Visibility.Visible:Visibility.Collapsed;
                text.Text=open?"收起  ‹":"看线索  ›";
                if(open)Transit.Enter(proof,!testing,4,142);
            },Skin.Tile,Skin.Light,35,null,0),"萨米 · 地图线索",h.Detail);
            key.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            key.VerticalContentAlignment=VerticalAlignment.Stretch;
            var rank=Boxed(V2.Center(id,14,Skin.InkOnAccent,true),h.Recall!=""?Skin.Accent:Amber,0,0,M(0,0,9));
            rank.Width=34;
            key.Content=Left(rank,Pair(T(h.Summary,13,Skin.Light,true),MarginOf(text,M(6,0,8,0))));
            group.Children.Add(key);group.Children.Add(proof);
            sight.Child=group;sight.Visibility=Visibility.Visible;
        }
        if(learnMaps){
            var title=T(example?"地图记忆 · 模拟":"地图记忆",15,Ink,true);
            var count=T(b==null?"等待地图":$"本局 {report.Views} 图 · 历史 {report.Runs} 局",11,Sub);
            count.ToolTip="本区已复核画面，以及最近 100 局和确认导入的录像中同区、难度相容的局数。";
            detail.Children.Add(Pair(title,count));detail.Children.Add(Gap(7));
            if(AnnualStudy.Ready&&floor is >=2 and <=5&&!example){
                var lookup=new WrapPanel();
                var cells=AnnualStudy.Rows.Where(t=>t.Cell.area==floor).ToArray();
                for(int k=0;k<AnnualStudy.Priority.Length;k++){
                    int choice=k;
                    string key=AnnualStudy.Priority[choice];
                    int pairs=cells.Count(t=>t.Cell.label==key);
                    int seen=AnnualStudy.Parts.Count(p=>p.seen.Any(t=>t.area==floor&&t.label==key));
                    var jump=Flat(T(key,12,Amber,true,M(2,3)),()=>{
                        sampleFloor=floor-1;sampleChoice=choice;samplePage=0;
                        sampleSightings=pairs==0&&seen>0;learnTab=4;ShowIcePanel(game,5);
                    },$"查看年度样本 · 第 {floor} 层 · {key}\n问号揭晓 {pairs} 格，同层出现 {seen} 个分 P。",Lift,1);
                    jump.Margin=M(0,0,3,3);
                    lookup.Children.Add(jump);
                }
                detail.Children.Add(lookup);
                string status=run.Difficulty==15?$"第 {floor} 层 · N15 年度样本 {cells.Length} 格":
                    run.Difficulty<0?"难度未设，年度样本仅供查阅。":$"当前 N{run.Difficulty}，年度样本仅供查阅。";
                detail.Children.Add(T(status,11,Sub,false,M(0,0,0,5)));
            }else detail.Children.Add(T("失与得   诡意行商   树篱之途   先行一步",12,Amber,true,M(0,1,0,6)));
            var visible=new WrapPanel();
            if(b!=null)foreach(int idx in Enumerable.Range(0,b.nodes.Count).Where(k=>KeyNodes.Important(b.nodes[k].type))){
                var n=b.nodes[idx];
                var go=Pill("已见 "+KeyNodes.Brief(n.type),()=>Inspect(n.type,idx),false,false,24,6);
                go.ToolTip=n.type+" · 可见节点，点击定位";
                visible.Children.Add(MarginOf(go,M(0,0,4,5)));
            }
            if(visible.Children.Count>0)detail.Children.Add(visible);
            if(targets.Length>0)detail.Children.Add(slots);
            if(report.Watch!="")detail.Children.Add(WrapText(report.Watch,12,Sub,M(0,0,0,4)));
            if(run.Ignores(floor)&&!example)detail.Children.Add(WrapText("已手动排除本层，仅使用明牌。可从「预测核对」恢复。",12,Amber));
            else if(report.Altered)detail.Children.Add(WrapText("可能受密文影响，本区暂停跨局推测。",12,Amber));
            else if(floor==8)detail.Children.Add(WrapText("深埋迷境可能重复进入，暂停位置推测。",12,Sub));
            else if(b!=null&&!b.observed&&!example)detail.Children.Add(WrapText("单次读取或导入图仅供查询，不作样本。",12,Sub));
        }
        if(IceScouting.Visible(reading,b) is {} panel&&lastFrameIsGame)detail.Children.Add(PanelNotice(panel));
        detail.Children.Add(content);
        void Inspect(string name,int index=-1){
            setType(name);add.IsEnabled=true;
            content.Children.Clear();slots.Children.Clear();
            view.Mark(index);
            for(int j=0;j<targets.Length;j++){
                var idx=targets[j];var point=b!.nodes[idx];
                var pickHint=report.Hints[idx];string label=KeyNodes.Best(pickHint);
                string badge=(j+1).ToString()+(KeyNodes.Important(label)?(pickHint.Recall!=""?" 曾见":" 推测")+KeyNodes.Brief(label):"");
                if(pickHint.Trace!="")badge+=" 待核"+KeyNodes.Brief(pickHint.Trace);
                if(pickHint.Film!="")badge+=" 参考"+(KeyNodes.Important(pickHint.Film)?KeyNodes.Brief(pickHint.Film):"组合");
                var btn=Pill(badge,()=>Inspect(point.type,idx),idx==index,false,25,8);
                btn.MinWidth=26;btn.Margin=M(0,0,5,5);
                btn.ToolTip=point.type+" · "+report.Hints[idx].Summary;
                slots.Children.Add(btn);
            }
            var hint=learnMaps&&name==KeyNodes.Mystery?report.Hints.GetValueOrDefault(index):null;
            LocateHint(hint,Array.IndexOf(targets,index));
            content.Children.Add(T(name,14,Ink,true,M(0,3)));
            if(b!=null&&SamiEnvironment.Directions(b,index,view.TrialLines) is {Length:>0} paths)
                content.Children.Add(WrapText(paths,12,Mint,M(0,4)));
            if(hint!=null){
                bool local=hint.Recall!="";
                var lines=V(T(hint.Summary,14,local?Mint:Amber,true));
                if(hint.Total>0||local||hint.Line!="")lines.Children.Add(WrapText(hint.Detail,12,Sub,M(0,3)));
                if(hint.Total==0&&hint.Line==""&&!local&&!report.Altered&&floor!=8)
                    lines.Children.Add(WrapText("留意后续揭晓，尚无同位置样本。",12,Sub,M(0,3)));
                if(!local&&hint.Reference is {} hit){
                    lines.Children.Add(Gap(5));
                    lines.Children.Add(StudyLinks(hit));
                }
                content.Children.Add(Boxed(lines,local?Slate:"#362F25",7,9,M(0,7)));
                if(!local&&!report.Altered&&hint.Lead==""&&b!=null&&BranchLookup(b,index) is {} lookup)
                    content.Children.Add(lookup);
            }
            content.Children.Add(WrapText(IceData.Hint(name),12,Sub,M(0,6)));
            if(ScoutLookup(name,game) is {} guide)content.Children.Add(guide);
            if(name==KeyNodes.Shop)content.Children.Add(ShopDesk(game,example||b is {observed:false}));
            var lookups=new[]{name,hint?.Recall??""}.Concat(hint?.Votes.Keys.AsEnumerable()??Enumerable.Empty<string>())
                .Where(t=>Catalog.Stages.Any(s=>s.name==t)).Distinct().Take(3).ToList();
            if(lookups.Count>0){
                var links=new WrapPanel{Margin=M(0,6)};
                foreach(var stage in lookups){
                    var link=Pill("查 "+stage,()=>{
                        query=stage;kind="";selectedStage=Catalog.Stages.First(s=>s.name==stage);OpenPage(1);
                    },false,false,26,8);
                    link.Margin=M(0,0,4,4);link.ToolTip="查看关卡资料，不设为当前关卡";
                    links.Children.Add(link);
                }
                content.Children.Add(links);
            }
        }
        Action<int>? point=null;
        if(b!=null&&(b.edges.Count>0||b.Valid()&&b.nodes.Count(n=>!n.manual)>=2))point=RouteInspector(b,report,view,routeSlot);
        view.SelectSpot=n=>{
            int index=b!.nodes.IndexOf(n);
            point?.Invoke(index);
            Inspect(n.type,index);
        };
        if(targets.Length>0){
            var first=targets[0];
            Inspect(b!.nodes[first].type,first);
        }else{
            content.Children.Add(WrapText(b==null?
                (learnMaps?"游戏停在萨米地图，连续识别两帧后自动学习。新开探索时请点「新一局」。":"地图画面按 F5 读取，或导入截图。"):
                (learnMaps?"点选重点节点可查看来路、去向与纵向通路。":"点节点查看详情。地图记忆已关闭。"),13));
        }
        var pick=Pick("手动选择",Catalog.IceNodes.Skip(1),i=>Inspect(Catalog.IceNodes[i+1]),112);
        detail.Children.Add(Gap(9));detail.Children.Add(H(pick,MarginOf(add,M(7))));
        return detail;
    }
}
