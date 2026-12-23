using static Tide.V2;
namespace Tide;

// Read-only, derived from existing local steps. No write-back into training.
internal static class GardenRevisit
{
    internal sealed record Pairing(Run Owner,int Zone,GardenAudit.Mark Mark,Board Open,int From,Board? Shown,int To);
    internal static Pairing[] Across(IEnumerable<Run> runs){
        var pairs=new List<Pairing>();
        foreach(var r in runs.DistinctBy(x=>x.Id)){
            if(r.Difficulty!=18||!r.Steps.Any(t=>t.board?.Garden is {Anchor:true,Forecast.Length:>0}))continue;
            var groups=GardenAudit.Review(r).ToArray();
            if(groups.Length==0)continue;
            foreach(var group in groups){
                var views=r.Steps.Select(e=>e.board).OfType<Board>()
                    .Where(b=>b.floor==group.Zone&&GardenAudit.Trust(b)).ToArray();
                int start=Array.FindIndex(views,b=>b.Garden!.Anchor&&b.time==group.Started);
                if(start<0)continue;
                var first=views[start];
                var resolved=group.Rows.Where(x=>x.Resolved).ToDictionary(x=>x.Tile,x=>x.Actual!);
                var latest=new Dictionary<string,(Board map,int index)>();
                foreach(var view in views.Skip(start+1)){
                    if(latest.Count==resolved.Count)break;
                    for(int k=0;k<view.nodes.Count;k++){
                        var n=view.nodes[k];string cell=GardenData.Pos(n);
                        if(!view.Garden!.Weak.Contains(k)&&resolved.GetValueOrDefault(cell)==n.type)latest.TryAdd(cell,(view,k));
                    }
                }
                foreach(var mark in group.Rows){
                    int i=first.nodes.FindIndex(n=>GardenData.Pos(n)==mark.Tile);
                    if(i<0)continue;
                    var ok=latest.TryGetValue(mark.Tile,out var both);
                    pairs.Add(new(r,group.Zone,mark,first,i,ok?both.map:null,ok?both.index:-1));
                }
            }
        }
        return pairs.ToArray();
    }
    internal static IEnumerable<Pairing> Errors(IEnumerable<Pairing> all)=>all.Where(x=>x.Mark.Resolved&&!x.Mark.Right&&x.Shown!=null);
}
public sealed partial class Shell
{
    UIElement GardenRecap(Run[] runs,bool fixture=false){
        var all=GardenRevisit.Across(runs);
        var confirmed=all.Where(x=>x.Mark.Resolved).ToArray();
        var errors=GardenRevisit.Errors(all).ToArray();
        var count=all.Select(x=>x.Owner.Id).Distinct().Count();
        var heading=GardenTitle(fixture?"开图对照 · 测试样例":"开图对照","REVIEW");
        var control=H(Pill("返回探索",()=>{gardenRecap=false;Nav(4);},false,true,30,10));
        var top=V(Pair(heading,control),Rule(8));
        if(all.Length==0){
            var note=V(T("暂时没有可复核的开图提示",17,Skin.Light,true,M(0,16)),
                WrapText("检查本局难度是否已设为 N18。只有实际读到的首张开图提示，才会和之后揭晓的同一格配对。导入图片和手动读取不计。",14,Sub,M(0,10)),
                WrapText("能否发出提示，还取决于区域是否通过检验、起点和已读到的节点。可在「研习 → 检验结果」查看。",14,Sub,M(0,8)),
                MarginOf(Pill("看检验结果",()=>{gardenFilter=5;fieldPage=0;gardenRecap=false;GardenGo(false,5);},true,true,32),M(0,14)));
            return GardenFrame(Area(top,Scroll(note)),16);
        }
        var totals=V(WrapText($"载入 {runs.Length} 局    ·    有提示 {count} 局    ·    命中 {confirmed.Count(p=>p.Mark.Right)} / {confirmed.Length}    ·    待核 {all.Count(p=>!p.Mark.Resolved&&!p.Mark.Disputed)}    ·    冲突 {all.Count(p=>p.Mark.Disputed)}",14,Skin.Light,M(0,0,0,6)));
        var menu=V();var navigation=H();var main=new Border();var list=Scroll(menu);
        bool only=errors.Length>0;int index=0;var current=only?errors:all;
        void Show(){
            var z=current[index];var mark=z.Mark;
            var nav=H();
            void Go(int j){index=Math.Clamp(j,0,current.Length-1);Show();}
            var previous=Pill("上一格",()=>Go(index-1),false,true,28,7);previous.IsEnabled=index>0;
            var next=Pill("下一格",()=>Go(index+1),false,true,28,7);next.IsEnabled=index+1<current.Length;
            nav.Children.Add(previous);nav.Children.Add(MarginOf(next,M(5)));
            var summary=Pair(WrapText($"#{z.Owner.Id}    {GardenData.Area(z.Zone)}    {mark.Tile}    /    {index+1} · {current.Length}",14,Skin.Light),nav);
            var slot=new Grid();
            slot.ColumnDefinitions.Add(new ColumnDefinition());slot.ColumnDefinitions.Add(new ColumnDefinition());
            void Add(Board? board,int pick,string title,int col){
                var panel=V(WrapText(title,14,col==0?Skin.Accent:Skin.Second,M(0,6)));
                if(board!=null){
                    panel.Children.Add(new Border{Height=192,Child=GardenChart(board,false,false,pick,owner:z.Owner)});
                    panel.Children.Add(T(board.time.ToString("HH:mm:ss")+"   ·   "+GardenData.Area(z.Zone),12,Sub));
                }else panel.Children.Add(WrapText(mark.Disputed?"多次读数不一致，这格不判对错。":"尚未在后续窗口读到清晰的揭晓。",13,Sub,M(0,22)));
                var side=MarginOf(panel,col==0?M(0,0,5):M(5));Grid.SetColumn(side,col);slot.Children.Add(side);
            }
            Add(z.Open,z.From,$"首次提示    {mark.Suggestion}    ·    评分 {mark.Score}",0);
            Add(z.Shown,z.To,mark.Resolved?$"首次揭晓    {mark.Actual}   ·   "+(mark.Right?"吻合":"误报"):mark.Result,1);
            var foot=WrapText("图中为本机读数重绘。只统计每局、每区、每格的首次提示，未揭晓和冲突另列。不会改变模型或本局路线。",12,Sub,M(0,10));
            main.Child=Scroll(V(summary,slot,foot));BuildList();
        }
        void BuildList(){
            menu.Children.Clear();navigation.Children.Clear();
            var toggle=Pill("只看误报   "+errors.Length,()=>{only=!only;current=only?errors:all;index=0;Show();},only,true,28,7);
            toggle.IsEnabled=errors.Length>0;toggle.Name="RevisitWrong";
            navigation.Children.Add(toggle);
            navigation.Children.Add(MarginOf(T("共 "+all.Length+" 格",12,Sub),M(8)));
            int first=index/32*32;
            if(first>0)menu.Children.Add(Pill("前 32 格",()=>{index=first-1;Show();},false,true,25));
            for(int k=first;k<Math.Min(first+32,current.Length);k++){
                var v=current[k];int at=k;bool on=index==k;
                string name=$"#{v.Owner.Id}  {GardenData.Area(v.Zone)}  {v.Mark.Tile}";
                var row=V(T(name,13,on?Skin.Accent:Ink,true),T(v.Mark.Suggestion+"   /   "+v.Mark.Result,12,v.Mark.Right?Skin.Second:Sub,false,M(0,3)));
                var btn=Flat(row,()=>{index=at;Show();},name,on?Skin.Tile:"Transparent",8);
                if(on)btn.Loaded+=(_,_)=>btn.BringIntoView();menu.Children.Add(MarginOf(btn,M(0,0,5,3)));
            }
            if(first+32<current.Length)menu.Children.Add(Pill("后 32 格",()=>{index=first+32;Show();},false,true,25));
        }
        var cells=all.GroupBy(x=>(x.Zone,x.Mark.Suggestion)).OrderBy(g=>g.Key.Zone).ThenBy(g=>g.Key.Suggestion);
        var grouped=string.Join("     ·     ",cells.Select(g=>GardenData.Area(g.Key.Zone)+" "+g.Key.Suggestion+"  "+g.Count(x=>x.Mark.Right)+" / "+g.Count(x=>x.Mark.Resolved)));
        totals.Children.Add(WrapText(grouped,12,Sub,M(0,0,0,9)));
        Show();
        return GardenFrame(Area(V(top,totals),GardenSplit(main,Area(V(navigation,Gap(7)),list),198,true)),16);
    }
}
