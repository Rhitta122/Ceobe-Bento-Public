namespace Tide;

// The light field is drawn in device-independent space. Mist, ridges and
// narrow seal borders stay outside the interactive node canvases.
internal sealed class GardenPaper:FrameworkElement
{
    readonly bool inner;
    public GardenPaper(bool inside){
        inner=inside;ClipToBounds=true;IsHitTestVisible=false;
    }
    static Geometry Range(int seed,double w,double h,double margin){
        var g=new StreamGeometry();var rand=new Random(seed);
        using(var c=g.Open()){
            c.BeginFigure(new(-1,h),true,true);
            c.LineTo(new(-1,h*(1-margin)),true,false);
            for(double x=0;x<w;){
                var dx=w*(.08+rand.NextDouble()*.18);
                var y=h*(1-(.42+rand.NextDouble()*.58)*Math.Max(.06,margin*(1.2-x/w)));
                c.BezierTo(new(x+dx*.34,y-.07*h),new(x+dx*.6,y+h*.075),new(x+dx,y),true,false);
                x+=dx;
            }
            c.LineTo(new(w,h+1),true,false);c.LineTo(new(0,h+1),true,false);
        }
        g.Freeze();return g;
    }
    protected override void OnRender(DrawingContext g){
        double w=ActualWidth,h=ActualHeight;if(w<2||h<2)return;
        var paper=ExpeditionSkin.Gradient(inner?"#FBE9DCC6":"#F6E8CEB3",inner?"#F1A0C9B9":"#FB98B9AE",94).Clone();
        paper.GradientStops.Add(new(C("#FAF7F1DB").Color,.51));
        paper.GradientStops.Add(new(C("#F8F8F0DE").Color,.26));
        g.DrawRectangle(paper,null,new(0,0,w,h));
        if(!SystemParameters.HighContrast&&w>48&&h>48){
            var edge=new LinearGradientBrush(C("#85124448").Color,Colors.Transparent,0);
            edge.GradientStops.Add(new(Colors.Transparent,.27));
            for(int i=0;i<2;i++){
                if(i==1){g.PushTransform(new TranslateTransform(w,0));g.PushTransform(new ScaleTransform(-1,1));}
                g.DrawGeometry(C("#2A317268"),null,Range(57+i,w*1.05,h,.36));
                g.DrawGeometry(C("#2D125551"),null,Range(73+i,w*1.05,h,.26));
                g.DrawGeometry(edge,null,Range(35+i,w*.47,h,.18));
                if(i==1){g.Pop();g.Pop();}
            }
            GardenEngraving.Landscape(g,w,h);
        }
        g.DrawRectangle(null,new(C("#79765347"),1),new Rect(.5,.5,w-1,h-1));
    }
}

// Fit the physical lattice before scaling labels. On a short wide chart
// the large gutters can pay for bigger node text without stretching glyphs.
internal sealed class GardenViewport:Decorator
{
    readonly Canvas canvas;
    readonly bool square;
    internal GardenViewport(Canvas layer,bool inner){
        canvas=layer;Child=layer;square=inner;Margin=M(10,5,10,5);ClipToBounds=true;
    }
    protected override Size MeasureOverride(Size available){
        canvas.Measure(new Size(canvas.Width,canvas.Height));
        double width=Math.Min(available.Width,canvas.Width);
        return new Size(width,Math.Min(available.Height,canvas.Height*width/canvas.Width));
    }
    protected override Size ArrangeOverride(Size area){
        double sy=Math.Max(.001,Math.Min(area.Height/canvas.Height,area.Width/canvas.Width));
        double sx=Math.Max(.001,Math.Min(area.Width/canvas.Width,sy*(square?2.02:1.55)));
        canvas.RenderTransform=new ScaleTransform(sx,sy);
        foreach(UIElement child in canvas.Children){
            if(child is System.Windows.Shapes.Shape)continue;
            double ratio=Math.Min(sx/sy,child is Button?(square?(sy<.62?1.28:1.20):1.16):1.4);
            child.RenderTransformOrigin=new Point(.5,.5);
            child.RenderTransform=new ScaleTransform(sy*ratio/sx,ratio);
        }
        canvas.Arrange(new Rect((area.Width-sx*canvas.Width)*.5,(area.Height-sy*canvas.Height)*.5,canvas.Width,canvas.Height));
        return area;
    }
}

public sealed partial class Shell
{
    static string GardenTint(string name)=>name switch{
        "作战" or "狭路相逢"=>"#324353","紧急作战" or "祸乱" or "险路恶敌"=>"#812F43",
        "传说" or "不期而遇" or "先行一步"=>"#484165",
        "故肆" or "筹谋" or "诡意行商" or "易与" or "失与得"=>"#775326",
        "误入奇境" or "命运所指" or "抉择"=>"#96385A",
        "起点"=>"#16484A",_=>"#105B55"
    };
    Grid GardenSeal(string kind,string caption,int h,bool inner,bool strip,bool marked,bool next,bool here,bool weak,bool question,bool active){
        bool waiting=weak||question;
        var track=new Grid{Height=h,Background=Brushes.Transparent};
        track.Children.Add(GardenEngraving.Stamp(weak?"未明":kind,GardenTint(kind),inner,waiting,marked,next,here,active,h));
        bool pale=waiting&&!marked&&(!inner||!next);
        var label=T(caption,inner?(pale?14:16):strip?16:18,pale?"#304F4E":"#FFFFF2",true);
        label.FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
        label.TextAlignment=TextAlignment.Center;label.TextTrimming=TextTrimming.None;
        var box=new Viewbox{Child=label,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
            Margin=inner?M(8,39,8,4):M(55,2,16,2)};
        track.Children.Add(box);
        return track;
    }
}
