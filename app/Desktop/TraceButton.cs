using System.Windows.Media.Animation;
namespace Tide;

// All input goes through ButtonBase. Leave the hit rectangle (including the
// non-activating overlay) alone: only template children are transformed.
internal partial class TraceButton:Button
{
    Border? sweep,confirmation,shine;
    Canvas? track;
    TranslateTransform? prism,edge;
    Brush? paleRay,colorRay;
    void UpdateTint(){
        if(shine==null)return;
        paleRay??=shine.Background;
        if(OnLight&&colorRay==null){
            var skin=ExpeditionSkin.Now;
            Color Dye(string tone,string alpha)=>C(ExpeditionSkin.Alpha(tone,alpha)).Color;
            var prismTint=new LinearGradientBrush{
                StartPoint=new Point(0,0),EndPoint=new Point(1,0),
                GradientStops={
                    new GradientStop(Dye(skin.Tab,"00"),0),new GradientStop(Dye(skin.Tab,"47"),.62),
                    new GradientStop(Dye(skin.Light,"B8"),.63),new GradientStop(Dye(skin.Light,"68"),.71),
                    new GradientStop(Dye(skin.Tab,"00"),.72),new GradientStop(Dye(skin.Tab,"00"),.83),
                    new GradientStop(Dye(skin.Active,"40"),.84),new GradientStop(Dye(skin.Active,"40"),.88),
                    new GradientStop(Dye(skin.Tab,"00"),.89)
                }
            };
            prismTint.Freeze();colorRay=prismTint;
        }
        shine.Background=OnLight?colorRay:paleRay;
    }
    double reach;
    internal void BindEdge(FrameworkElement panel,double span){
        reach=span;edge=new TranslateTransform();
        panel.RenderTransform=new TransformGroup{Children={edge}};
    }
    void Illuminate(){
        if(!Transit.Animate||!IsEnabled||prism==null||shine==null||ActualWidth<32)return;
        if(track==null)return;
        bool hero=reach>=30&&ActualWidth>=380;
        double w=ActualWidth,h=ActualHeight;
        double width=hero?76:Math.Clamp(w*.29,28,115);
        // Prism follows only the diagonal cyan wing or the hairline above a label.
        double x=hero?w-157:0;
        if(hero){
            var wing=new StreamGeometry();
            using(var ctx=wing.Open()){
                ctx.BeginFigure(new Point(w-61,0),true,true);
                ctx.LineTo(new Point(w,0),true,false);
                ctx.LineTo(new Point(w,h),true,false);
                ctx.LineTo(new Point(x,h),true,false);
            }
            wing.Freeze();track.Clip=wing;
        }else track.Clip=new RectangleGeometry(new Rect(0,0,w,2));
        shine.Width=width;shine.Height=hero?h:2;
        Transit.Linear(prism,TranslateTransform.XProperty,x-width,w+(hero?h*.56:3),hero?282:167);
    }
    ContentPresenter? presenter;
    TranslateTransform? travel;
    ScaleTransform? beam;
    bool over,keyboardFocus;
    bool light;
    internal bool OnLight {
        get=>light;
        set{
            if(value==light)return;
            light=value;UpdateTint();
            if(sweep!=null)sweep.Background=C(light?ExpeditionSkin.Now.InkOnAccent:ExpeditionSkin.Now.Tab);
        }
    }
    TranslateTransform? emblem;
    ScaleTransform? relief;
    // Only the ornament takes this motion. Keep the focus and click bounds steady.
    internal void BindRelief(FrameworkElement decoration){
        decoration.RenderTransformOrigin=new Point(.5,.5);
        decoration.RenderTransform=relief=new ScaleTransform(1,1);
    }
    double offset;
    internal void BindSymbol(FrameworkElement element,double shift){
        element.RenderTransform=emblem=new TranslateTransform();offset=shift;
    }
    public override void OnApplyTemplate(){
        base.OnApplyTemplate();
        sweep=GetTemplateChild("sweep") as Border;
        confirmation=GetTemplateChild("confirm") as Border;
        shine=GetTemplateChild("shine") as Border;
        track=GetTemplateChild("glossTrack") as Canvas;
        if(shine!=null){
            paleRay=colorRay=null;UpdateTint();
            prism=new TranslateTransform(-180,0);
            shine.RenderTransform=new TransformGroup{Children={new SkewTransform(-26,0),prism}};
        }
        presenter=GetTemplateChild("face") as ContentPresenter;
        if(sweep!=null){
            sweep.Background=C(OnLight?ExpeditionSkin.Now.InkOnAccent:ExpeditionSkin.Now.Tab);
            sweep.RenderTransform=beam=new ScaleTransform(0,1);
        }
        if(presenter!=null)presenter.RenderTransform=travel=new TranslateTransform();
        over=IsMouseOver;
        Refresh(false);
    }
    public TraceButton(){
        MouseEnter+=(_,_)=>{keyboardFocus=false;over=true;
            if(beam!=null&&beam.ScaleX<.01)beam.CenterX=IsMouseOver?Math.Clamp(Mouse.GetPosition(this).X,0,ActualWidth):ActualWidth*.5;
            Refresh(true);Illuminate();};
        GotKeyboardFocus+=(_,_)=>{keyboardFocus=!over;if(keyboardFocus){Refresh(true);Illuminate();}};
        LostKeyboardFocus+=(_,_)=>{keyboardFocus=false;Refresh(true);};
        MouseLeave+=(_,_)=>{over=false;Refresh(true);};
        IsEnabledChanged+=(_,_)=>Refresh(false);
        Unloaded+=(_,_)=>{over=keyboardFocus=false;Refresh(false);};
    }
    protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e){
        base.OnIsPressedChanged(e);Refresh(true);
    }
    internal void Signal(){
        if(!Transit.Animate||!IsEnabled||confirmation==null)return;
        confirmation.BorderBrush=C(OnLight?ExpeditionSkin.Now.Active:ExpeditionSkin.Now.Banner);
        Transit.From(confirmation,OpacityProperty,.92,0,490);
        Illuminate();
    }
    protected override void OnClick(){
        if(Transit.Animate&&IsEnabled&&confirmation!=null){
            confirmation.BorderBrush=C(OnLight?ExpeditionSkin.Now.Active:ExpeditionSkin.Now.Banner);
            Transit.From(confirmation,OpacityProperty,.87,0,172);
            if(Window.GetWindow(this) is Shell shell)
                shell.TouchCue(this,IsMouseOver?Mouse.GetPosition(this):new Point(ActualWidth*.5,ActualHeight*.5));
        }
        base.OnClick();
    }
    void Refresh(bool change){
        if(beam==null||travel==null)return;
        bool down=IsPressed&&IsEnabled;
        bool motion=change&&Transit.Animate;
        bool active=IsEnabled&&(down||over||keyboardFocus);
        Transit.Toward(beam,ScaleTransform.ScaleXProperty,active?1:0,motion?active?140:94:0);
        Transit.Toward(travel,TranslateTransform.YProperty,down&&motion?1.6:0,motion?down?54:120:0);
        if(emblem!=null)Transit.Accent(emblem,motion&&active&&!down?offset:0,motion?down?53:active?204:119:0);
        if(relief!=null){
            double target=motion && active?(down ? .962 : 1.055):1;
            int period=motion?(down?66:active?179:135):0;
            Transit.Toward(relief,ScaleTransform.ScaleXProperty,target,period);
            Transit.Toward(relief,ScaleTransform.ScaleYProperty,target,period);
        }
        if(edge!=null)Transit.Toward(edge,TranslateTransform.XProperty,motion&&active?down?-reach*.25:-reach:0,motion?down?61:active?178:131:0);
        if(!motion||!active||down){
            prism?.BeginAnimation(TranslateTransform.XProperty,null);
            if(track!=null)track.Clip=null;
        }
        if(!motion)confirmation?.BeginAnimation(OpacityProperty,null);
    }
}
