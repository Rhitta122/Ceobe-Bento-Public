using static Tide.V2;
namespace Tide;
public sealed partial class Shell {
    static Button RecallPill(string label,Action click,bool active=false,bool dark=false,int height=28,int pad=11){
        var b=Pill(label,click,active,dark,height,pad);
        System.Windows.Automation.AutomationProperties.SetName(b,label);
        return b;
    }
    RecallCursor? deskRecall,hudRecall;
    void SetRecall(bool game,RecallCursor? state){
        if(game){hudRecall=state;RefreshHud();}
        else{deskRecall=state;Nav(0);}
    }
    static Viewbox FitMapTabs(UIElement nav)=>new(){
        Child=nav,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
        HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=M(0,0,5)
    };
    FrameworkElement MapTools(bool game,int floor)=>H(RecallEntry(game,floor),MarginOf(HopeEntry(game),M(4)));
    Button RecallEntry(bool game,int floor){
        var entry=RecallPill("地图回看",()=>{
            var frames=RecallMaps.Frames(run);
            if(frames.Length==0){Say("本局还没有地图。成功识别后会自动保留节点和连线。");return;}
            var f=frames[^1].Map.source=="局部回看"?frames[^1]:frames.LastOrDefault(x=>x.Map.floor==floor)??frames[^1];
            SetRecall(game,new RecallCursor(run,f.Map));
        },false,true,30,10);
        entry.Background=Brushes.Transparent;
        entry.BorderBrush=C(ExpeditionSkin.Alpha(Alloy,"75"));
        entry.BorderThickness=new Thickness(1);
        entry.Content=H(MarginOf(I("\uE81C",13,Alloy),M(0,0,6)),T("地图回看",13,Alloy,true));
        entry.ToolTip=Catalog.Sami?"从起点慢慢拖到最右端，停到读图完成。本层重叠路段会自动合并，可拖动和缩放。":"开启自动识别，沿地图缓慢拖动，末端停稳。同层重叠路段会合并，证据不足时保留单张。";
        if(!RecallMaps.Available(run)){
            entry.IsEnabled=false;
            ToolTipService.SetShowOnDisabled(entry,true);
            entry.ToolTip="识别到第一张地图后就能回看。";
        }
        return entry;
    }
    // A short press still reaches IceBoard (route start, inspecting a node).
    // A deliberate drag enters a read-only view before mouse-up.
    void EnableRecallDrag(IceBoard view,bool game,Board b){
        Point? press=null;
        view.PreviewMouseLeftButtonDown+=(_,e)=>press=e.GetPosition(view);
        view.PreviewMouseLeftButtonUp+=(_,_)=>press=null;
        view.MouseLeave+=(_,_)=>press=null;
        view.PreviewMouseMove+=(_,e)=>{
            if(press is not Point p||e.LeftButton!=MouseButtonState.Pressed)return;
            var delta=e.GetPosition(view)-p;
            if(delta.Length<9)return;
            press=null;e.Handled=true;
            var state=new RecallCursor(run,b);
            SetRecall(game,state);
            var root=game&&!previewHud?panel?.Content as UIElement:page.Child;
            if(root==null)return;
            root.UpdateLayout();
            if(state.Current!=null&&state.Current.TryGetTarget(out var canvas)&&canvas.CaptureMouse()){
                var here=e.GetPosition(canvas);
                canvas.Begin(here-delta);canvas.MoveTo(here);
            }
        };
    }
    UIElement? RecallPage(bool game){
        if(ForecastPage(game) is {} forecast)return forecast;
        var cursor=game?hudRecall:deskRecall;
        if(cursor==null)return null;
        void Clear(){if(game)hudRecall=null;else deskRecall=null;}
        if(cursor.Owner!=run||cursor.Topic!=Catalog.Topic){Clear();return null;}
        var frames=RecallMaps.Frames(run);
        int index=Array.FindLastIndex(frames,f=>f.StepIndex==cursor.SelectedStep&&ReferenceEquals(f.Map,cursor.Selected));
        if(index<0){Clear();return null;}
        var b=cursor.Selected;
        var joined=RecallMaps.Project(run,frames,index);
        var visual=cursor.Joined?joined:new RecallMaps.View(AtlasUnion.Single(b));
        var chart=visual.Map;
        if(cursor.Trace&&visual.Count>1)return TraceFloor(game,cursor,chart);
        double span=visual.Span;
        FrameworkElement scene;
        if(Catalog.Sami){
            var snow=new IceBoard(chart){RecallSpan=span};
            FloorHints(snow,visual,b);scene=snow;

        }
        // Show the observed garden grid without enabling forecast labels from current settings.
        else if(Catalog.Sui)scene=(FrameworkElement)GardenChart(chart,false,false,owner:new Run{Difficulty=-1});
        else if(Catalog.Sarkaz){
            var story=new StoryChart(chart,null,new SarkazEffects(run,chart.floor));
            span=Math.Max(span,story.MinWidth/(game?1200:930));
            story.MinWidth=story.MinHeight=0;scene=story;
        }else scene=new BoardView(chart){DetailCards=false};
        void Jump(int n){
            if(n<0||n>=frames.Length)return;
            cursor.Selected=frames[n].Map;cursor.SelectedStep=frames[n].StepIndex;cursor.Reset();SetRecall(game,cursor);
        }
        var percent=T("",13,Mint,true,M(4,0,8));percent.Width=49;percent.TextAlignment=TextAlignment.Center;
        var help=T("",12,Sub);
        if(cursor.Initial&&visual.Count>1)cursor.Zoom=1/span;
        var surface=new RecallSurface(cursor,scene,span,visual.Focus,k=>Jump(index+k),percent,help,index>0,index<frames.Length-1,visual.Count>1);
        var before=RecallPill("上一张",()=>Jump(index-1));
        var after=RecallPill("下一张",()=>Jump(index+1));
        before.IsEnabled=index>0;after.IsEnabled=index<frames.Length-1;
        var latest=RecallPill("最新",()=>Jump(frames.Length-1),false,true);latest.IsEnabled=after.IsEnabled;
        var floors=frames.Select(f=>f.Map.floor).Distinct().OrderBy(n=>n).ToArray();
        string Region(int f)=>f==0&&Catalog.Topic=="blackflow"?"楼层待确认":Catalog.Sami&&f>0&&f<Catalog.IceAreas.Length?Catalog.IceAreas[f]:Catalog.AreaName(f);
        var areas=Pick(Region(b.floor),floors.Select(Region),j=>Jump(RecallMaps.Latest(frames,floors[j])),135);
        var top=H(T("地图回看",19,Ink,true,M(0,0,17)),areas,
            T($"{index+1:D2} / {frames.Length:D2}",15,Mint,true,M(17,0,10)),before,after,latest);
        var actions=H(RecallPill("－",()=>surface.Zoom(.8)),percent,RecallPill("＋",()=>surface.Zoom(1.25)),
            RecallPill("全图",surface.Fit),RecallPill("返回地图",()=>SetRecall(game,null),true,true,31));
        var heading=V(Pair(top,actions),Gap(10));
        var tabs=H();
        int start=Math.Clamp(index-4,0,Math.Max(0,frames.Length-9));
        for(int j=start;j<Math.Min(frames.Length,start+9);j++){
            int k=j;var saved=frames[j].Map;
            var mark=RecallPill((j+1).ToString("D2"),()=>Jump(k),j==index,true,26,8);
            mark.ToolTip=$"{Region(saved.floor)}  ·  {saved.time:HH:mm:ss}  ·  {saved.nodes.Count} 个节点";
            tabs.Children.Add(mark);
        }
        string label=visual.Count>1?"本层合图":b.source=="局部回看"?"局部 · 请缩小全图规划路线":"单张";
        var facts=T($"{b.time:HH:mm:ss}   ·   {b.source}   ·   {label}   ·   {chart.nodes.Count} 个节点   /   {chart.edges.Count} 条线",12,Sub);
        var tools=H();
        if(joined.Count>1)tools.Children.Add(RecallPill(cursor.Joined?"查看单张":"拼接视野",()=>{
            cursor.Joined=!cursor.Joined;cursor.Reset();SetRecall(game,cursor);
        },false,true,26));
        if(joined.Count==1&&RecallMaps.PriorSweep(run,frames,index) is int prior&&prior>=0){
            var previous=RecallPill("上次合图",()=>{cursor.Joined=true;Jump(prior);},false,true,26);
            previous.ToolTip="本张重叠不足，未强行相连。跳到本层 "+frames[prior].Map.time.ToString("HH:mm:ss")+" 的合图。";
            tools.Children.Add(previous);
        }
        if(visual.Count>1)tools.Children.Add(RecallPill("整层路线",()=>{
            cursor.Trace=true;SetRecall(game,cursor);
        },true,true,26,7));
        tools.Children.Add(tabs);
        var note=visual.Count>1?(Catalog.Sami?"已扫区域  /  问号仍待揭晓":"已扫区域  /  位置与资源以所选时点为准"):Catalog.Sarkaz?"本局只读  /  位置按当时 · 纵移费按当前难度":
            Catalog.Sui?"本局只读  /  隐格保留当时的未知状态":"本局只读  /  位置以当时为准";
        var bottom=V(Gap(9),Pair(facts,FitMapTabs(tools)),Gap(6),Pair(help,T(note,12,Mint,true)));
        var wrap=Area(heading,Boxed(surface,Bg,0,0,null,Line),bottom);
        return Boxed(wrap,"#FA0D1822",0,game?16:12);
    }
}
