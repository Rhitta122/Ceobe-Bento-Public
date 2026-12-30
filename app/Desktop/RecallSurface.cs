using System.Windows.Automation;
using static Tide.V2;
namespace Tide;

// Independent per-window camera. Rendering or moving it cannot change a live board.
internal sealed class RecallCursor {
    internal readonly Run Owner;
    internal readonly string Topic=Catalog.Topic;
    internal Board Selected;
    internal int SelectedStep;
    internal double Zoom=1, X=.5, Y=.5;
    internal bool Joined=true,Initial=true,Trace,Follow,HeldOverview;
    internal WeakReference<RecallSurface>? Current;
    internal RecallCursor(Run owner,Board selected){
        Owner=owner;Selected=selected;
        SelectedStep=owner.Steps.FindLastIndex(s=>ReferenceEquals(s.board??s.glimpse,selected));
        Follow=SelectedStep>=0&&SelectedStep==owner.Steps.FindLastIndex(s=>s.board!=null||s.glimpse!=null);
    }
    internal void Reset(){Zoom=1;X=Y=.5;Initial=true;HeldOverview=false;}
}
internal sealed class RecallSurface:Canvas {
    readonly RecallCursor lens;
    readonly FrameworkElement drawing;
    readonly Action<int> step;
    readonly TextBlock scale;
    readonly double span;
    readonly TextBlock help;
    readonly bool previous,next;
    readonly bool panorama;
    string Instructions=>panorama?"拖动展开 · 滚轮缩放 · 双击全图　｜　切换时点请点序号":"左键拖动 · 滚轮缩放 · 双击全图　｜　未放大时在边缘右拖看上一张，左拖看下一张";
    readonly MatrixTransform transform=new();
    Point? down;
    double startX,startY,overshoot;
    internal double WidthOfMap=>Math.Max(1,ActualWidth*span);
    internal double HeightOfMap=>Math.Max(1,ActualHeight);
    internal RecallSurface(RecallCursor lens,FrameworkElement drawing,double span,double focus,Action<int> step,TextBlock scale,TextBlock help,bool previous,bool next,bool joined=false){
        panorama=joined;
        this.help=help;help.Text=Instructions;this.previous=previous;this.next=next;
        lens.Current=new WeakReference<RecallSurface>(this);
        this.lens=lens;this.drawing=drawing;this.span=span;this.step=step;this.scale=scale;
        Background=C(Bg);ClipToBounds=true;Cursor=Cursors.Hand;
        AutomationProperties.SetName(this,"本局地图回看，拖动平移，滚轮缩放");
        if(panorama&&drawing is IceBoard ice){
            ToolTipService.SetInitialShowDelay(this,180);
            MouseMove+=(_,e)=>{
                if(down!=null){ToolTip=null;return;}
                int n=ice.Locate(e.GetPosition(drawing));
                ToolTip=n<0?null:ice.Caption?.Invoke(n);
            };
        }
        drawing.IsHitTestVisible=false;drawing.Focusable=false;drawing.RenderTransform=transform;
        Children.Add(drawing);
        if(lens.Initial){lens.X=focus;lens.Initial=false;}
        lens.Zoom=Math.Clamp(lens.Zoom,1/span,4);
        SizeChanged+=(_,_)=>Resize();
        MouseLeftButtonDown+=(_,e)=>{
            if(e.ClickCount==2){Fit();e.Handled=true;return;}
            if(CaptureMouse()){Begin(e.GetPosition(this));e.Handled=true;}
        };
        MouseMove+=(_,e)=>{
            if(down==null)return;
            if(e.LeftButton!=MouseButtonState.Pressed){Cancel();return;}
            MoveTo(e.GetPosition(this));e.Handled=true;
        };
        MouseLeftButtonUp+=(_,e)=>{if(down!=null){End(e.GetPosition(this));e.Handled=true;}};
        LostMouseCapture+=(_,_)=>{if(down!=null)Cancel();};
        Unloaded+=(_,_)=>Cancel();
        PreviewMouseWheel+=(_,e)=>{
            if(down==null&&e.Delta!=0)ZoomAt(e.GetPosition(this),Math.Pow(1.25,e.Delta/120d));
            e.Handled=true;
        };
    }
    void Resize(){
        drawing.Width=WidthOfMap;drawing.Height=HeightOfMap;
        Paint();
    }
    // A multi-window strip needs to fit horizontally. Lay out its rows in the
    // spare height rather than squeezing vertical branches into the captions.
    // Keep a uniform transform for the glyphs. Bound the virtual canvas on long strips.
    double RowScale(double z)=>panorama?Math.Clamp(1d,z,3*z):z;
    void Paint(){
        var z=lens.Zoom;
        double w=WidthOfMap*z,h=HeightOfMap*RowScale(z);
        if(panorama)drawing.Height=h/z;
        double a=Math.Min(.5,ActualWidth/(2*w)),b=Math.Min(.5,ActualHeight/(2*h));
        lens.X=Math.Clamp(lens.X,a,1-a);lens.Y=Math.Clamp(lens.Y,b,1-b);
        transform.Matrix=new Matrix(z,0,0,z,ActualWidth*.5-lens.X*w,ActualHeight*.5-lens.Y*h);
        scale.Text=z.ToString("P0");
    }
    internal Action? Paused;
    void Pause(){
        if(!lens.Follow)return;
        lens.Follow=false;
        Paused?.Invoke();
    }
    internal void ZoomAt(Point p,double factor){
        Pause();
        double before=lens.Zoom;
        lens.Zoom=Math.Clamp(before*factor,1/span,4);
        lens.X+=(p.X-ActualWidth*.5)/WidthOfMap*(1/before-1/lens.Zoom);
        lens.Y+=(p.Y-ActualHeight*.5)/HeightOfMap*(1/RowScale(before)-1/RowScale(lens.Zoom));
        Paint();
    }
    internal void Zoom(double factor)=>ZoomAt(new Point(ActualWidth/2,ActualHeight/2),factor);
    internal void Fit(){lens.Zoom=1/span;lens.X=lens.Y=.5;Paint();}
    internal void Begin(Point p){Pause();down=p;startX=lens.X;startY=lens.Y;overshoot=0;Cursor=Cursors.SizeAll;}
    internal void MoveTo(Point p){
        if(down is not Point origin)return;
        var delta=p-origin;
        if(panorama&&lens.Zoom<=1/span+.0001&&(Math.Abs(delta.X)>7||Math.Abs(delta.Y)>7)){
            ZoomAt(origin,Math.Abs(delta.Y)>Math.Abs(delta.X)?span*1.35:Math.Max(1.35,span));
            startX=lens.X;startY=lens.Y;
        }
        var x=startX-delta.X/(WidthOfMap*lens.Zoom);
        lens.X=x;lens.Y=startY-delta.Y/(HeightOfMap*RowScale(lens.Zoom));
        Paint();
        overshoot=(x-lens.X)*WidthOfMap*lens.Zoom;
        help.Text=Instructions;
        if(!panorama&&lens.Zoom<=1.0001&&Math.Abs(overshoot)>6&&Math.Abs(delta.X)>Math.Abs(delta.Y)*1.35){
            bool back=overshoot<0,possible=back?previous:next;
            var m=transform.Matrix;
            m.OffsetX-=Math.Clamp(overshoot*(possible ? .54 : .16),-ActualWidth*.13,ActualWidth*.13);
            transform.Matrix=m;
            help.Text=possible?(Math.Abs(overshoot)>Threshold?"松开查看":"继续拖动查看")+(back?"上一张":"下一张"):
                back?"已到本局第一张":"已到本局最新一张";
        }
    }
    double Threshold=>Math.Max(65,ActualWidth*.095);
    internal void End(Point p){
        if(down is not Point origin)return;
        MoveTo(p);
        int direction=!panorama&&lens.Zoom<=1.0001&&Math.Abs(overshoot)>Threshold
            &&Math.Abs(p.X-origin.X)>Math.Abs(p.Y-origin.Y)*1.35?Math.Sign(overshoot):0;
        Cancel();
        if(direction<0&&previous||direction>0&&next)step(direction);
    }
    void Cancel(){
        if(down==null)return;
        down=null;Cursor=Cursors.Hand;help.Text=Instructions;Paint();
        if(IsMouseCaptured)ReleaseMouseCapture();
    }
}
