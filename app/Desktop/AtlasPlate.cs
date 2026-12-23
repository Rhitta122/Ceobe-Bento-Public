using System.Globalization;
namespace Tide;

// Vector ornament belongs to the panel itself. It never changes the clickable
// bounds of a route / button and never runs a timer on top of the game.
internal sealed class AtlasPlate:FrameworkElement
{
    readonly ExpeditionSkin skin;
    readonly bool emblemOnly;
    readonly Geometry stamp;
    internal AtlasPlate(ExpeditionSkin theme,bool small=false){
        skin=theme;emblemOnly=small;
        IsHitTestVisible=false;ClipToBounds=true;
        stamp=Geometry.Parse(theme.Seal);stamp.Freeze();
    }
    internal static string Alpha(string ink,string a)=>ExpeditionSkin.Alpha(ink,a);
    internal static StreamGeometry Polygon(params Point[] points){
        var g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(points[0],true,true);
            c.PolyLineTo(points.Skip(1).ToArray(),true,false);
        }
        g.Freeze();return g;
    }
    internal static void Ring(DrawingContext dc,Point at,double radius,string ink,double line,double from,double angle){
        if(radius<=0)return;
        Point At(double t)=>at+new Vector(Math.Cos(t),Math.Sin(t))*radius;
        var g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(At(from),false,false);
            c.ArcTo(At(from+angle),new Size(radius,radius),0,angle>Math.PI,SweepDirection.Clockwise,true,false);
        }
        g.Freeze();dc.DrawGeometry(null,new Pen(C(ink),line),g);
    }
    static void Print(DrawingContext dc,string value,Point at,double size,string ink){
        var ft=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Bahnschrift, Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Condensed),size,C(ink),1);
        dc.DrawText(ft,new Point(at.X-ft.Width*.5,at.Y-ft.Height*.5));
    }
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<2||h<2)return;
        string key=skin.Id,ink=skin.Accent;
        string plain=Alpha(ink,emblemOnly?"95":"53");
        if(!emblemOnly){
            dc.DrawRectangle(ExpeditionSkin.Gradient(Alpha(skin.Active,"BC"),Alpha(skin.Tile,"B0"),2),null,new(0,0,w,h));
            dc.DrawRectangle(C(ink),null,new(0,0,3,h));
            dc.DrawRectangle(C(Alpha(ink,"52")),null,new(0,h-1,w,1));
            dc.DrawGeometry(C(ink),null,Polygon(new(w-27,0),new(w,0),new(w,7),new(w-34,7)));
        }
        if(SystemParameters.HighContrast)return;
        double u=emblemOnly?h:Math.Min(130,h+16);
        var center=new Point(emblemOnly?w*.5:w-u*.38,h*.53);
        dc.PushTransform(new TranslateTransform(center.X,center.Y));
        dc.PushTransform(new ScaleTransform(u/100,u/100));
        if(!emblemOnly)dc.PushOpacity(.53);
        void L(double x,double y,double z,double t,double weight=1)=>dc.DrawLine(new(C(plain),weight),new(x,y),new(z,t));
        void Box(double r,double weight)=>dc.DrawRectangle(null,new(C(plain),weight),new Rect(-r,-r,2*r,2*r));
        if(key=="sami"){
            dc.PushTransform(new RotateTransform(45));
            Box(27,1.4);Box(32,.6);
            for(int i=0;i<4;i++){
                L(27,22,27,27,3);L(27,27,22,27,3);
                L(-20,32,20,32,.7);
                dc.PushTransform(new RotateTransform(90));
            }
            for(int i=0;i<5;i++)dc.Pop();
            L(-57,0,-19,0);L(19,0,57,0);L(0,-52,0,-26);L(0,26,0,52);
        }else if(key=="sui"){
            foreach(double r in new[]{27d,30d,42d})
                dc.DrawEllipse(null,new(C(plain),r==30?2:1),new Point(),r,r);
            for(int k=0;k<4;k++){
                L(-7,-42,-7,-35);L(-7,-35,7,-35);L(7,-35,7,-42);
                L(-20,-34,-34,-20,2);dc.PushTransform(new RotateTransform(90));
            }
            for(int i=0;i<4;i++)dc.Pop();
        }else if(key=="sarkaz"){
            for(int s=-1;s<=1;s+=2){
                for(int i=0;i<3;i++){
                    double d=i*6;L(0,d+31,s*(34+d),-9,1.25);L(s*(34+d),-9,s*(40+d),-39,1.25);
                }
                L(0,-48,s*18,-24);L(s*18,-24,s*32,-31);
                L(s*11,-21,s*8,-31,3);
            }
        }else{
            for(int i=0;i<3;i++){
                Ring(dc,new Point(),30+i*5,plain,i==0?2:1,i*1.6,4.9);
                Ring(dc,new Point(),43,plain,2,i*2.1,.65);
            }
            for(int i=0;i<36;i++){
                L(0,45,0,i%3==0?49:46.5,i%3==0?1.4:.7);
                dc.PushTransform(new RotateTransform(10));
            }
            for(int i=0;i<36;i++)dc.Pop();
        }
        if(emblemOnly)Print(dc,skin.Index,new Point(0,0),35,ink);
        else{
            dc.PushTransform(new ScaleTransform(.8,.8));
            dc.PushTransform(new TranslateTransform(-20,-28));
            dc.DrawGeometry(null,new Pen(C(Alpha(ink,"81")),2.25),stamp);
            dc.Pop();dc.Pop();dc.Pop();
        }
        dc.Pop();dc.Pop();
    }
}

public sealed partial class Shell
{
    static TextBlock AtlasType(string text,int size,string ink,bool bold=true){
        var label=T(text,size,ink,bold);
        if(!text.Any(c=>c>255))label.FontFamily=new FontFamily("Bahnschrift, Segoe UI");
        return label;
    }
    static TextBlock AtlasText(string text,double size,string ink,bool strong=false){
        var label=WrapText(text,size,ink);label.LineHeight=Math.Ceiling(size*1.52);
        if(strong)label.FontWeight=FontWeights.Bold;
        return label;
    }
    UIElement AtlasHero(string section,string verb,string? reason=null,string? detail=null){
        var body=V(T(section,12,Skin.Accent,true),Gap(4));
        int arrow=verb.IndexOf('→');
        if(arrow>0&&verb.Length>10&&verb.Length<=25){
            // Keep the destination together on compact route sheets.
            var destination=new WrapPanel();
            destination.Children.Add(AtlasText(verb[..arrow].TrimEnd()+" →  ",20,Skin.Light,true));
            destination.Children.Add(AtlasText(verb[(arrow+1)..].TrimStart(),20,Skin.Light,true));
            body.Children.Add(destination);
        }else body.Children.Add(AtlasText(verb,21,Skin.Light,true));
        if(!string.IsNullOrWhiteSpace(reason)){body.Children.Add(Gap(3));body.Children.Add(AtlasText(reason,13,Skin.Dim));}
        if(!string.IsNullOrWhiteSpace(detail)){body.Children.Add(Gap(6));body.Children.Add(AtlasText(detail,14,Skin.Second,true));}
        body.Margin=M(16,10,26,11);
        var panel=new Grid{Children={new AtlasPlate(Skin),body}};
        return panel;
    }
    UIElement AtlasLabel(string name,string sub){
        var mark=new Border{Background=C(Skin.Tab),Width=3,Height=14,VerticalAlignment=VerticalAlignment.Center,Margin=M(0,0,8)};
        return Left(H(mark,T(name,15,Skin.Light,true)),MarginOf(AtlasType(sub,11,Skin.Ghost),M(11,2,0,0)));
    }
    Button AtlasWidthSwitch(){
        var button=Named(B("",()=>{},Skin.Tile,Skin.Light,29,null,3),"路线大图");button.Width=70;
        button.Margin=M(10,0,12,0);
        return button;
    }
    UIElement AtlasColumns(UIElement chart,UIElement ledger,Button widen,int percent=63,Action<bool>? wideChanged=null){
        var frame=new Grid();
        frame.ColumnDefinitions.Add(new(){Width=new GridLength(percent,GridUnitType.Star)});
        frame.ColumnDefinitions.Add(new(){Width=new GridLength(10)});
        frame.ColumnDefinitions.Add(new(){Width=new GridLength(100-percent,GridUnitType.Star)});
        var left=Boxed(chart,Skin.Header,0,0);
        var right=Boxed(ledger,Skin.Overlay,0,0);
        Grid.SetColumn(right,2);frame.Children.Add(left);frame.Children.Add(right);
        bool full=false;
        void Resize(bool on){
            full=on;
            right.Visibility=on?Visibility.Collapsed:Visibility.Visible;
            Grid.SetColumnSpan(left,on?3:1);
            string ink=on?Skin.Accent:Skin.Light;
            widen.Content=H(I(on?"\uE73F":"\uE740",12,ink),T(on?"对照":"大图",13,ink,true,M(5)));
            widen.ToolTip=on?"恢复地图和路线对照":"展开地图，保留当前路线和选中格";
            System.Windows.Automation.AutomationProperties.SetName(widen,on?"恢复路线对照":"路线大图");
            wideChanged?.Invoke(full);
        }
        Resize(false);
        widen.Click+=(_,_)=>{
            Resize(!full);
            if(!full)Transit.Enter(right,!testing,5,123);
        };
        return frame;
    }
}
