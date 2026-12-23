using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace Tide;

// Paint above pages, never above the game. No screenshots, no visual-tree
// snapshots. The last interaction replaces the previous one instead of queuing.
internal sealed class TraceLight:FrameworkElement
{
    static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(TraceLight),
        new FrameworkPropertyMetadata(1d,FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly DependencyProperty WipeProperty=DependencyProperty.Register("Wipe",typeof(double),typeof(TraceLight),
        new FrameworkPropertyMetadata(1d,FrameworkPropertyMetadataOptions.AffectsRender));
    Point origin;
    readonly Pen rim,ink;
    readonly SolidColorBrush color;
    readonly LinearGradientBrush glow;
    int direction=1;
    internal TraceLight(ExpeditionSkin theme){
        IsHitTestVisible=false;ClipToBounds=true;
        color=C(theme.Tab);
        rim=new Pen(C(theme.Light),1.45);rim.Freeze();
        ink=new Pen(color,2);ink.Freeze();
        glow=new LinearGradientBrush(C(ExpeditionSkin.Alpha(theme.Tab,"00")).Color,C(theme.Light).Color,0);
        glow.GradientStops.Insert(1,new GradientStop(color.Color,.78));
        glow.Freeze();
    }
    internal void Ping(Point point){
        if(!Transit.Animate)return;
        origin=point;
        Transit.Linear(this,PhaseProperty,0,1,241);
    }
    internal void Page(int way){
        if(!Transit.Animate)return;
        direction=way;
        Transit.Linear(this,WipeProperty,0,1,234);
    }
    internal void Stop(){
        BeginAnimation(PhaseProperty,null);
        BeginAnimation(WipeProperty,null);
    }
    internal double Phase=>(double)GetValue(PhaseProperty);
    internal double Wipe=>(double)GetValue(WipeProperty);
    protected override void OnRender(DrawingContext dc){
        if(!Transit.Animate)return;
        double w=ActualWidth,h=ActualHeight;
        if(Wipe<1&&w>100&&h>170){
            // A short prismatic edge along the app chrome. Text is never masked.
            double t=Wipe;
            double travel=(1-Math.Pow(1-t,1.64))*(w+165);
            dc.PushClip(new RectangleGeometry(new Rect(0,49,w,6)));
            if(direction<0)dc.PushTransform(new MatrixTransform(-1,0,0,1,w,0));
            dc.PushOpacity(Math.Min(1,t*12)*Math.Min(1,(1-t)*3));
            dc.PushTransform(new TranslateTransform(travel,49));
            dc.DrawRectangle(glow,null,new Rect(-176,0,176,2));
            dc.PushTransform(new SkewTransform(-29,0));
            dc.DrawRectangle(color,null,new Rect(-4,0,4,5));
            dc.DrawRectangle(color,null,new Rect(-12,0,3,4));
            dc.Pop();dc.Pop();dc.Pop();
            if(direction<0)dc.Pop();
            dc.Pop();
        }
        if(Phase>=1)return;
        double p=Phase,q=1-Math.Pow(1-p,3);
        dc.PushTransform(new TranslateTransform(origin.X,origin.Y));
        dc.PushOpacity(Math.Pow(1-p,1.45));
        dc.PushTransform(new RotateTransform(45));
        double r=3+16*q;
        double key=3.4+3.1*q;
        dc.PushOpacity(Math.Max(0,1-p*2.6));
        dc.DrawRectangle(color,null,new Rect(-key,-key,2*key,2*key));dc.Pop();
        for(int i=0;i<4;i++){
            dc.PushTransform(new RotateTransform(i*90));
            double d=r+2,arm=10-7*q;
            dc.DrawLine(ink,new Point(d-arm,d),new Point(d,d));
            dc.DrawLine(ink,new Point(d,d),new Point(d,d-arm));
            dc.DrawLine(rim,new Point(r-arm,r),new Point(r,r));
            dc.DrawLine(rim,new Point(r,r),new Point(r,r-arm));
            dc.Pop();
        }
        dc.Pop();dc.Pop();dc.Pop();
    }
}

// Theme-specific low-frequency motion is confined to the visible foreground
// lobby. A single retained drawing surface replaces dozens of animated controls.
internal sealed class WeatherPlate:FrameworkElement
{
    readonly ExpeditionSkin skin;
    readonly DispatcherTimer timer;
    readonly Stopwatch clock=new();
    readonly SolidColorBrush tint;
    readonly Pen filament;
    readonly Geometry leaf;
    Window? window;
    double seconds;
    internal WeatherPlate(ExpeditionSkin topic){
        skin=topic;IsHitTestVisible=false;ClipToBounds=true;
        tint=C(skin.Id=="sami"?"#E6F9FF":skin.Id=="sarkaz"?"#FFB461":skin.Id=="sui"?"#FFE29D":"#9DFEE6");
        filament=new Pen(tint,1.08);filament.Freeze();
        leaf=Geometry.Parse("M-5,0 Q-1,-4 5,0 Q1,3 -5,0 Z");leaf.Freeze();
        timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(42)};
        timer.Tick+=(_,_)=>{if(!Allowed()){Sync();return;}At(clock.Elapsed.TotalSeconds);};
        Loaded+=(_,_)=>{
            window=Window.GetWindow(this);
            if(window!=null){window.Activated+=Changed;window.Deactivated+=Changed;window.StateChanged+=Changed;}
            Sync();
        };
        Unloaded+=(_,_)=>{
            if(window!=null){window.Activated-=Changed;window.Deactivated-=Changed;window.StateChanged-=Changed;}
            window=null;Sync();
        };
        IsVisibleChanged+=(_,_)=>Sync();
    }
    void Changed(object? sender,EventArgs args)=>Sync();
    bool Allowed()=>Transit.Animate&&IsVisible&&window is {IsActive:true}&&window.WindowState!=WindowState.Minimized;
    void Sync(){
        if(Allowed()){clock.Start();timer.Start();}
        else{timer.Stop();clock.Stop();InvalidateVisual();}
    }
    internal void At(double t){seconds=t;InvalidateVisual();}
    protected override void OnRender(DrawingContext dc){
        if(!Transit.Animate||ActualWidth<=0||ActualHeight<=0)return;
        bool frost=skin.Id=="sami",ash=skin.Id=="sarkaz",autumn=skin.Id=="sui";
        double w=ActualWidth,h=ActualHeight,tm=seconds;
        for(int i=0;i<(frost?47:31);i++){
            double k=i*1.61803399,depth=.2+.8*(i%7)/6.0;
            double x=((i*83+11)%137)/137.0*w+Math.Sin(k+tm*.65)*17;
            double u=(.347*i+tm*(frost?.045:ash?.073:.027)*depth)%1;
            double y=(frost||autumn?u:1-u)*h;
            if(frost)x+=50*(.5-u);
            // Ease into the quiet area reserved for the console, including its edge.
            double quiet=Math.Clamp((x/w-.45)*12,0,1)*Math.Clamp(Math.Min(y/h-.06,.93-y/h)*14,0,1);
            if(quiet>=1)continue;
            double opacity=(.28+.45*depth)*Math.Min(1,Math.Min(u,1-u)*9)*(.8+.2*Math.Sin(tm*2+k));
            double r=(.65+1.2*depth);
            dc.PushOpacity(opacity*(1-quiet));
            var loc=new Point(x,y);
            if(ash){
                double dx=r*(1+.8*Math.Cos(k+tm));
                dc.PushOpacity(.38);dc.DrawLine(filament,loc,new Point(x-dx,y+r*5));dc.Pop();
                dc.DrawEllipse(tint,null,loc,r*.74,r);
            }else if(autumn&&i%3==0){
                dc.PushTransform(new TranslateTransform(x,y));
                dc.PushTransform(new RotateTransform(38+54*Math.Sin(tm*.8+k)));
                dc.DrawGeometry(tint,null,leaf);dc.Pop();dc.Pop();
            }else if(frost&&i%6==0){
                dc.DrawLine(filament,new Point(x-r*1.6,y),new Point(x+r*1.6,y));
                dc.DrawLine(filament,new Point(x,y-r*2.5),new Point(x,y+r*2.5));
            }else{
                if(!frost&&!autumn){
                    double pulse=.5+.5*Math.Sin(tm*1.45+k);
                    dc.PushOpacity(.08+.19*pulse);dc.DrawEllipse(tint,null,loc,r*(2+2*pulse),r*(2+2*pulse));dc.Pop();
                }
                dc.DrawEllipse(tint,null,loc,r,r);
            }
            dc.Pop();
        }
    }
}
