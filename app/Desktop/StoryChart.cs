using System.Globalization;
using System.Windows.Automation;
namespace Tide;

// All geometry is drawn locally. Hit testing uses displayed grid positions,
// never the stitched-offscreen coordinates returned by the screen reader.
internal sealed class StoryChart:FrameworkElement
{
    readonly Board board;
    internal bool GeometryOnly {get;init;}
    readonly SarkazPath? route;
    readonly SarkazEffects env;
    readonly int link,cols;
    int selection;
    internal void Mark(int index){selection=index;InvalidateVisual();}
    internal void Inspect(int index){if(index>=0&&index<board.nodes.Count)change?.Invoke(index,board.nodes[index].col,board.nodes[index].row);}
    readonly bool edit;
    readonly Action<int,int,int>? change;
    int hot=-1;
    static Typeface normal=new("Microsoft YaHei UI");
    static Typeface strong=new(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
    static Typeface cond=new(new FontFamily("Bahnschrift SemiCondensed, Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    public StoryChart(Board b,SarkazPath? best,SarkazEffects effects,int selected=-1,int from=-1,bool editing=false,Action<int,int,int>? onPick=null){
        board=b;route=best;env=effects;selection=selected;link=from;edit=editing;change=onPick;
        cols=Math.Max(1,b.nodes.Select(q=>q.col+1).DefaultIfEmpty().Max()+(editing?1:0));
        MinWidth=cols*130+24;MinHeight=editing?324:224;
        ClipToBounds=true;Focusable=true;ToolTipService.SetInitialShowDelay(this,200);
        AutomationProperties.SetName(this,"萨卡兹路线图，"+b.nodes.Count+" 格，"+b.edges.Count+" 条连接");
        MouseLeave+=(_,_)=>{hot=-1;InvalidateVisual();};
        MouseMove+=(_,e)=>{
            var (i,_,_)=Locate(e.GetPosition(this));
            if(hot!=i){
                hot=i;ToolTip=null;
                if(i>=0){var n=board.nodes[i];ToolTip=$"{n.col+1} 列 {n.row+1} 行　{n.type}"+(n.current?" · 所在格":"")+(board.MindMap!.Unclear.Contains(i)?" · 图标待核":"");}
                InvalidateVisual();
            }
            Cursor=change!=null&&(edit||i>=0)?Cursors.Hand:Cursors.Arrow;
        };
        ExpeditionCursor.Bind(this,b,()=>selection,i=>{
            hot=i;if(i>=0)BringIntoView(new Rect(At(i)-new Vector(W/2+8,29),new Size(W+16,58)));
        },Inspect,()=>change!=null&&!edit);
        Point? pressed=null;
        MouseLeftButtonDown+=(_,e)=>pressed=e.GetPosition(this);
        MouseLeave+=(_,_)=>pressed=null;
        MouseLeftButtonUp+=(_,e)=>{
            var p=e.GetPosition(this);
            var from=pressed;pressed=null;
            if(from==null||!ExpeditionCursor.Tap(from.Value,p))return;
            var (i,x,y)=Locate(p);
            if((i>=0||edit)&&Locate(from.Value)==(i,x,y)){change?.Invoke(i,x,y);e.Handled=true;}
        };
    }
    public ScrollViewer Scroller(){
        var box=new ScrollViewer{Content=this,PanningMode=PanningMode.Both,HorizontalContentAlignment=HorizontalAlignment.Stretch,
            VerticalContentAlignment=VerticalAlignment.Stretch,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false};
        Point? origin=null;double startX=0,startY=0;
        box.PreviewMouseLeftButtonDown+=(_,e)=>{
            if((box.ScrollableWidth<=0&&box.ScrollableHeight<=0)||e.StylusDevice!=null||!IsMouseOver)return;
            origin=e.GetPosition(box);startX=box.HorizontalOffset;startY=box.VerticalOffset;
        };
        box.PreviewMouseMove+=(_,e)=>{
            if(origin==null||e.LeftButton!=MouseButtonState.Pressed)return;
            var p=e.GetPosition(box);
            if(!box.IsMouseCaptured){
                if(ExpeditionCursor.Tap(origin.Value,p)||!box.CaptureMouse())return;
                box.Cursor=Cursors.ScrollAll;
            }
            var shift=p-origin.Value;
            box.ScrollToHorizontalOffset(startX-shift.X);
            box.ScrollToVerticalOffset(startY-shift.Y);
            e.Handled=true;
        };
        box.PreviewMouseLeftButtonUp+=(_,e)=>{
            if(origin!=null&&box.IsMouseCaptured){box.ReleaseMouseCapture();e.Handled=true;}
            origin=null;
        };
        box.LostMouseCapture+=(_,_)=>{origin=null;box.ClearValue(CursorProperty);};
        box.MouseLeave+=(_,_)=>{if(!box.IsMouseCaptured)origin=null;};
        box.PreviewMouseWheel+=(_,e)=>{
            if(box.ScrollableWidth<1||box.ScrollableHeight>1&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))return;
            var next=Math.Clamp(box.HorizontalOffset-e.Delta*.82,0,box.ScrollableWidth);
            if(Math.Abs(next-box.HorizontalOffset)<.01)return;
            box.ScrollToHorizontalOffset(next);e.Handled=true;
        };
        // Stitched columns may extend beyond the available space. Keep the
        // selected square visible without fighting later manual scrolling.
        box.ScrollChanged+=(_,args)=>{
            if((args.ExtentWidthChange==0&&args.ViewportWidthChange==0)||box.ScrollableWidth==0)return;
            int here=board.nodes.FindIndex(n=>n.current);
            int target=selection>=0&&selection<board.nodes.Count?selection:here;
            if(target<0)return;
            double width=box.ViewportWidth;
            double offset=At(target).X-width*(selection>=0?.58:.3);
            if(here>=0&&Math.Abs(At(target).X-At(here).X)+W+22<width)
                offset=(At(here).X+At(target).X-width)*.5;
            box.ScrollToHorizontalOffset(Math.Clamp(offset,0,box.ScrollableWidth));
        };
        return box;
    }
    double D=>((ActualWidth-24)/cols);
    double R=>Math.Max(24,(ActualHeight-82)/6);
    double W=>Math.Clamp(D*.74,104,148);
    double Banner=>R>=46?Math.Min(55,R*1.08):Math.Min(39,R*1.08);
    Point Pos(int x,int y)=>new(12+D*(x+.5),ActualHeight*.5+7+R*(y-3));
    Point At(int i)=>Pos(board.nodes[i].col,board.nodes[i].row);
    (int slot,int col,int row) Locate(Point p){
        int col=Math.Clamp((int)((p.X-12)/D),0,cols-1);
        int row=Math.Clamp(3+(int)Math.Round((p.Y-ActualHeight*.5-7)/R),0,6);
        int idx=board.nodes.FindIndex(t=>t.row==row&&t.col==col);
        Point q=Pos(col,row);
        if(Math.Abs(p.X-q.X)>W*.5+6||Math.Abs(p.Y-q.Y)>Banner*.5+4)idx=-1;
        return (idx,col,row);
    }
    void Label(DrawingContext g,string label,double x,double y,double size,string ink,bool bold=false,bool latin=false,bool centered=true){
        var f=new FormattedText(label,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,latin?cond:bold?strong:normal,size,C(ink),VisualTreeHelper.GetDpi(this).PixelsPerDip);
        g.DrawText(f,new Point(Math.Round(centered?x-f.Width/2:x),Math.Round(y-f.Height/2)));
    }
    static StreamGeometry Shape(params Point[] pts){
        var result=new StreamGeometry();
        using(var c=result.Open()){c.BeginFigure(pts[0],true,true);c.PolyLineTo(pts.Skip(1).ToArray(),true,true);}
        result.Freeze();return result;
    }
    static Geometry ClipBox(double l,double t,double w,double h,double cut=8)=>
        Shape(new(l+cut,t),new(l+w,t),new(l+w,t+h-cut),new(l+w-cut,t+h),new(l,t+h),new(l,t+cut));
    internal static void Silhouette(DrawingContext g,double w,double h){
        if(ExpeditionSkin.Artwork("sarkaz")!=null){
            ExpeditionSkin.For("sarkaz").Chart(g,new Rect(0,0,w,h));
            var centerAt=new Point(w*.54,h*.5);double orbit=Math.Min(w*.32,h*.46);
            foreach(var r in new[]{orbit*.67,orbit*.93,orbit})
                g.DrawEllipse(null,new Pen(C("#20FFCEA2"),1),centerAt,r,r);
            for(int n=0;n<20;n++){
                double angle=Math.PI*n*.1;
                var v=new Vector(Math.Cos(angle),Math.Sin(angle));
                g.DrawLine(new(C("#33FFB881"),1),centerAt+v*orbit*.93,centerAt+v*orbit);
            }
            return;
        }
        var grad=new LinearGradientBrush(C("#1E1925").Color,C("#262835").Color,96);
        grad.GradientStops.Add(new(C("#443139").Color,.64));
        g.DrawRectangle(grad,null,new(0,0,w,h));
        for(int t=0;t<2;t++){
            var rng=new Random(449+t);
            for(double x=-7;x<w;x+=24){
                double width=rng.Next(16,42),y=h*(.68+rng.NextDouble()*.19+.1*t);
                if(x<w*.16||x>w*.82)y-=h*.12;
                string ink=t==0?"#5F191924":"#DA161722";
                g.DrawRectangle(C(ink),null,new Rect(x,y,width,h-y));
                if(rng.Next(3)==0)g.DrawGeometry(C(ink),null,Shape(new(x,y),new(x+width*.53,y-rng.Next(12,63)),new(x+width,y)));
                for(double u=x+5;u<x+width-4;u+=6)for(double v=y+6;v<h;v+=10)
                    if(rng.Next(6)==0)g.DrawRectangle(C("#2FE9B772"),null,new Rect(u,v,2,5));
            }
        }
        var pen=new Pen(C("#22FFDBA4"),1);
        var center=new Point(w*.5,h*.52);var radius=Math.Min(w,h)*.43;
        for(int i=0;i<3;i++)g.DrawEllipse(null,pen,center,radius+i*5,radius+i*5);
        for(int j=0;j<28;j++){
            double angle=Math.PI*j/14;
            Vector v=new(Math.Cos(angle),Math.Sin(angle));
            g.DrawLine(pen,center+v*(radius+10),center+v*(radius+(j%7==0?38:16)));
        }
        g.DrawRectangle(C("#39090D19"),null,new(0,0,w,h));
    }
    public static string Tint(string type)=>type switch{
        "紧急作战" or "险路恶敌"=>"#FF8B87","作战" or "狭路相逢"=>"#BDABFC","失与得" or "得偿所愿"=>"#FFDA84",
        "诡意行商" or "先行一步"=>"#66E1C7","思维边界" or "命运所指"=>"#ECB5F6","安全的角落"=>"#94BFFF",_=>"#C0D9E1"
    };
    void Node(DrawingContext g,int index,bool via,bool pending,string? reason){
        var p=board.nodes[index];var c=At(index);var s=board.MindMap!;
        bool weak=s.Unclear.Contains(index),used=s.Visited.Contains(index),pick=index==selection||link==index;
        bool fog=weak||SarkazData.Key(p.type)==0;
        string accent=used?Muted:fog?Amber:Tint(p.type);
        bool current=p.current,hover=hot==index;
        double a=Banner,x=c.X-W/2,y=c.Y-a/2;
        int step=route==null?-1:Array.FindIndex(route.Steps,t=>t.Index==index);
        bool refresh=step>=0&&route!.Steps[step].Roll!=null;
        var ink=pick?Amber:hover?"#FFF7DE":pending||fog?Amber:current||via?"#FFAD82":"#B98C7C";
        if(used&&!hover&&!pick)g.PushOpacity(.62);
        bool lit=current||pick||hover||via;
        if(lit){
            var aura=new RadialGradientBrush(C(current?"#B5F1563D":"#90DE7E4E").Color,Colors.Transparent);
            g.DrawEllipse(aura,null,c,W*.81,a);
        }
        // Keep the observed type inside the plate. A proposed roll is a tag,
        // never a replacement for that type.
        double baseY=y+a-18;
        if(a>=47){
            var top=baseY-y-2;
            var center=new Point(c.X,y+top/2);
            string field=current?"#923D32":pick?"#68312A":hover?"#623F3B":via?"#632D28":"#F51F171D";
            RouteMetal.Crest(g,center,W,top,ink,field,accent,p.type,fog,lit);
            string bar=current?"#F6D8B4":via&&!pending&&!fog?"#FD9469":hover?"#543335":"#FB1C151B";
            string fore=current||via&&!pending&&!fog?"#2A1517":fog?Amber:"#FFF3E3";
            g.DrawGeometry(ExpeditionSkin.Gradient(bar,current?"#FFEBCC":via&&!pending&&!fog?"#FFBE91":"#331F27",0),null,ClipBox(x,baseY,W,18,4.5));
            g.DrawRectangle(C(current?"#87332C":via&&!pending&&!fog?"#652326":accent),null,new Rect(x,baseY+4,3,11));
            Label(g,p.type,c.X,baseY+8.5,W<112?12:13.25,fore,true);
            if(pick||hover||current){
                g.DrawLine(new(C(ink),1.4),new Point(x+5,y-3),new Point(x+W-5,y-3));
                g.DrawLine(new(C(ink),1.4),new Point(x+5,y+a+3),new Point(x+W-5,y+a+3));
            }
        }else{
            var edge=new Pen(C(ink),lit?1.8:1);
            if(fog&&!pick)edge.DashStyle=DashStyles.Dash;
            g.DrawGeometry(C(current?"#81392F":via||pick?"#532422":"#F51E171D"),edge,ClipBox(x,y,W,a));
            Cartography.Symbol(g,fog?"未知":p.type,new(x+15,c.Y),Math.Min(22,a-3),accent,"#FCD6A4");
            Label(g,p.type,c.X+11,c.Y,W<114?12:13,fog?Amber:Ink,true);
        }
        string tag=link==index?"连接起点":current?"当前位置":fog?"待核":used?"已到达":
            reason!=null&&!edit?reason:refresh?"建议刷新":step>=0?"第 "+(step+1)+" 步":"";
        if(tag!=""){
            double len=tag.Length*11.5+11;
            // Reserve the right half above each tile for the vertical price.
            double left=c.X-W/2,top=y-18;
            bool above=top>=2&&(p.row>0||top>19||D>162);
            if(!above){left=x+3;top=y+4;}
            if(above||a>=49&&W>132&&tag.Length<=2){
                g.DrawGeometry(C(current?"#FFD7AE":fog||pending?"#F9C574":step>=0?"#FD9875":"#36252A"),null,ClipBox(left,top,len,15,3));
                Label(g,tag,left+len/2,top+7.5,10.75,current||fog||pending||step>=0?"#2A1317":Ink,true);
            }
        }
        if(used&&!hover&&!pick)g.Pop();
    }
    protected override void OnRender(DrawingContext g){
        double w=ActualWidth,h=ActualHeight;
        if(w<=0||h<=0)return;
        Silhouette(g,w,h);
        for(int i=0;i<cols;i++){
            double x=Pos(i,0).X;
            g.DrawLine(new(C("#28E9E5F8"),1){DashStyle=DashStyles.Dot},new(x,24),new(x,h-12));
            if(!GeometryOnly)Label(g,$"{i+1:00}",x,12,12,"#A9ADB7",true,true);
            if(edit)for(int row=0;row<=6;row++){
                var p=Pos(i,row);Label(g,"＋",p.X,p.Y,16,"#BD97B2BB",true);
            }
        }
        var chain=new[]{board.nodes.FindIndex(t=>t.current)}.Concat(route?.Steps.Select(t=>t.Index)??Enumerable.Empty<int>()).ToArray();
        var path=chain.Zip(chain.Skip(1)).Select(t=>(Math.Min(t.First,t.Second),Math.Max(t.First,t.Second))).ToHashSet();
        var s=board.MindMap!;
        int from=route?.PendingFrom(board)??-1;
        var pending=from>=0?chain.Skip(from+1).ToHashSet():new HashSet<int>();
        int alert=from>=0?chain[from+1]:-1;
        foreach(var e in board.edges.OrderBy(t=>path.Contains((Math.Min(t[0],t[1]),Math.Max(t[0],t[1]))))){
            int i=e[0],j=e[1];
            if(board.nodes[i].col>board.nodes[j].col)(i,j)=(j,i);
            bool primary=path.Contains((Math.Min(i,j),Math.Max(i,j)));
            var p=At(i);var q=At(j);
            bool same=Math.Abs(p.X-q.X)<1;
            bool disabled=s.Visited.Contains(i)||s.Visited.Contains(j);
            bool provisional=primary&&(pending.Contains(i)||pending.Contains(j));
            string shade=provisional?Amber:primary?Mint:disabled?"#77696B":same?Amber:"#D2BBB0";
            var pen=new Pen(C(shade),primary?3.25:1.9);
            if(provisional)pen.DashStyle=new DashStyle(new[]{2.7,1.4},0);
            if(same){
                if(!primary)pen.DashStyle=DashStyles.Dash;
                g.DrawLine(pen,p,q);
                if(GeometryOnly)continue; // No costs from an unconfirmed fragment.
                var z=new Point(p.X+25,(p.Y+q.Y)/2);
                g.DrawGeometry(C("#251F29"),new(C(shade),1),ClipBox(z.X-17,z.Y-9,34,18,4));
                int dest=board.nodes[i].current?j:board.nodes[j].current?i:-1;
                bool missing=dest>=0&&!s.HasToll(board,dest);
                string tag=missing?"待核":env.Vertical is int toll?(dest<0&&s.FromImage(board)?"约":"−")+toll:"?";
                Label(g,tag,z.X,z.Y,missing?11:12,shade,true);
            }else{
                var cur=new StreamGeometry();
                using(var k=cur.Open()){
                    k.BeginFigure(new Point(p.X+W*.44,p.Y),false,false);
                    k.BezierTo(new(p.X+D*.56,p.Y),new(q.X-D*.56,q.Y),new(q.X-W*.44,q.Y),true,true);
                }
                g.DrawGeometry(null,new Pen(C("#BC100D12"),primary?7:4),cur);
                if(primary)g.DrawGeometry(null,new Pen(C("#56FF7844"),9),cur);
                g.DrawGeometry(null,pen,cur);
                var mid=new Point((p.X+q.X)/2,(p.Y+q.Y)/2);
                if(q.X-p.X>W+16){
                    var v=new Vector(D*.15,q.Y-p.Y);v.Normalize();
                    var n=new Vector(-v.Y,v.X);
                    g.DrawGeometry(C(shade),null,Shape(mid+v*5,mid-v*3+n*3.5,mid-v*3-n*3.5));
                }
            }
        }
        for(int i=0;i<board.nodes.Count;i++)
            Node(g,i,chain.Contains(i),pending.Contains(i),i==alert?(s.NeedsBalance(board)?"核对构想":"核对价签"):null);
    }
}
