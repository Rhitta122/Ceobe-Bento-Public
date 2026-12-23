using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    // Every ornament lives below the controls, outside the input and reading order.
    static string InkAt(string color,string opacity)=>ExpeditionSkin.Alpha(color,opacity);
    static Border Lacquer(UIElement content,double padding,bool dark=false){
        var s=ExpeditionSkin.Now;
        var pane=Boxed(content,s.Deep,0,padding);
        pane.Background=ExpeditionSkin.Gradient(InkAt(dark?s.Deep:s.Canvas,"FB"),InkAt(s.Deep,dark?"F4":"EA"),76);
        pane.BorderBrush=ExpeditionSkin.Gradient(InkAt(Alloy,"96"),InkAt(s.Stroke,"77"),38);
        pane.BorderThickness=new Thickness(1);
        return pane;
    }
    // Small original line drawings. The double-cut bezel matches the route seals.
    static FrameworkElement FolioMark(int part,double size,string tint,string inlay){
        var data=part switch{
            1=>"M10 31L23 13 30 23 35 18 43 31Z M18 21L22 22 25 19 28 21 M16 36H36 M27 11L32 11",
            2=>"M11 19L26 12 41 19 41 34 26 41 11 34Z M11 19L26 26 41 19 M26 26V41 M19 16L34 23V28 M16 27L21 29",
            3=>"M13 39L34 18 M17 35L19 24 30 13Q35 10 41 10L38 21 32 23 35 24 26 33Z M23 39H39",
            4=>"M11 37H41 M15 32V26H19V32 M24 32V21H28V32 M33 32V16H37V32 M12 21L24 13 28 15 35 10",
            _=>"M11 17H19 M25 17H41 M11 26H29 M35 26H41 M11 35H16 M22 35H41 M19 14H25V20H19Z M29 23H35V29H29Z M16 32H22V38H16Z"
        };
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open()){
            void Draw(string path,string color,double width){
                var pen=new Pen(C(color),width){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                dc.DrawGeometry(null,pen,Geometry.Parse(path));
            }
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,52,52));
            Draw("M1 17V8L8 1H18 M34 1H44L51 8V17 M51 35V44L44 51H34 M18 51H8L1 44V35",inlay,1.6);
            Draw(data,tint,2.55);
        }
        drawing.Freeze();
        return new Image{Source=new DrawingImage(drawing),Width=size,Height=size,IsHitTestVisible=false};
    }
    FrameworkElement FolioHeading(int section,string title,string label,bool small=false){
        var mark=FolioMark(section,small?30:38,Alloy,Skin.Stroke);
        var titles=V(Latin(label,small?10.5:11.5,Alloy),T(title,small?16:20,Skin.Light,true));
        titles.VerticalAlignment=VerticalAlignment.Center;
        return H(mark,MarginOf(titles,M(small?8:12)));
    }
    static FrameworkElement LeafLine(string color){
        var s=ExpeditionSkin.Now;
        var rail=new Grid{Height=6,IsHitTestVisible=false};
        rail.Children.Add(new Border{Height=1,Background=ExpeditionSkin.Gradient(InkAt(color,"AB"),InkAt(s.Stroke,"55"),0)});
        rail.Children.Add(new Border{Height=5,Width=5,Background=C(color),RenderTransformOrigin=new(.5,.5),RenderTransform=new RotateTransform(45),HorizontalAlignment=HorizontalAlignment.Left,Margin=M(2)});
        return rail;
    }
    // Scale only the ink. Labels stay readable throughout and the hit rectangles never move.
    internal static void InkReveal(FrameworkElement line,bool animate,double origin=0){
        if(!animate||!Transit.Animate)return;
        var transform=new ScaleTransform(1,1);
        line.RenderTransformOrigin=new Point(origin,.5);
        line.RenderTransform=transform;
        Transit.From(transform,ScaleTransform.ScaleXProperty,.14,1,245);
    }
    FrameworkElement FolioBanner(int part,string title,string latin,UIElement action,bool compact=false,Action<FrameworkElement>? captureLine=null){
        var g=new Grid{Height=compact?52:66,ClipToBounds=true,Background=Skin.Art(Catalog.Sami&&night?"-night":"")};
        g.Children.Add(new Border{Background=ExpeditionSkin.Gradient(Skin.Deep,InkAt(Skin.Canvas,"BD"),3),IsHitTestVisible=false});
        var shadow=Skin.Emblem(114,Alloy);
        shadow.Opacity=.14;shadow.Margin=M(0,0,146,0);shadow.HorizontalAlignment=HorizontalAlignment.Right;shadow.IsHitTestVisible=false;
        g.Children.Add(shadow);
        var body=Pair(FolioHeading(part,title,latin,compact),action);
        body.VerticalAlignment=VerticalAlignment.Center;body.Margin=M(15,0,13,3);
        g.Children.Add(body);
        var line=LeafLine(Alloy);line.VerticalAlignment=VerticalAlignment.Bottom;
        g.Children.Add(line);
        if(captureLine==null)InkReveal(line,!testing);
        else captureLine(line);
        return g;
    }
    static void LeafRow(Button row,bool chosen,string tone){
        var skin=ExpeditionSkin.Now;
        row.Tag=new CornerRadius(0);
        row.Background=ExpeditionSkin.Gradient(InkAt(chosen?skin.Active:skin.Tile,chosen?"F6":"B0"),InkAt(skin.Canvas,chosen?"EE":"B0"),6);
        row.BorderBrush=C(chosen?tone:InkAt(skin.Stroke,"85"));
        row.BorderThickness=M(chosen?3:1,0,0,1);
        if(row is TraceButton trace)trace.OnLight=false;
    }
    static FrameworkElement Medal(UIElement image,double size,string tint){
        var s=ExpeditionSkin.Now;
        var g=new Grid{Width=size,Height=size,IsHitTestVisible=false};
        var face=new Border{CornerRadius=new CornerRadius(size/2),Margin=new Thickness(1),
            Background=ExpeditionSkin.Gradient(InkAt(tint,"32"),InkAt(s.Deep,"BC"),60),
            BorderThickness=new Thickness(1),BorderBrush=C(InkAt(tint,"87"))};
        g.Children.Add(face);g.Children.Add(image);
        return g;
    }
    static FrameworkElement LedgerBackdrop(UIElement live,double side,bool note=false){
        var s=ExpeditionSkin.Now;
        var page=new Grid{ClipToBounds=true,Background=ExpeditionSkin.Gradient(InkAt(s.Deep,"E8"),InkAt(s.Canvas,"D6"),36)};
        var floor=new Grid{HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
            Width=side,Height=side,Margin=M(0,0,18,15),Opacity=SystemParameters.HighContrast?0:note?.078:.115,IsHitTestVisible=false};
        // Viewbox prevents this decorative compass from imposing a minimum editor size.
        var seal=new Canvas{Width=240,Height=240,IsHitTestVisible=false};
        for(int i=0;i<2;i++)Put(seal,new System.Windows.Shapes.Ellipse{Width=210-i*26,Height=210-i*26,Stroke=C(Alloy),StrokeThickness=i==0?1.3:.8},15+i*13,15+i*13);
        for(int i=0;i<48;i++){
            var mark=Slab(i%6==0?2:1,i%6==0?14:5,Alloy);
            mark.RenderTransform=new RotateTransform(i*7.5,.5,106);Put(seal,mark,119.5,14);
        }
        var insignia=s.Emblem(122,Alloy);insignia.Width=122;insignia.Height=122;
        Put(seal,insignia,59,59);
        floor.Children.Add(new Viewbox{Child=seal});
        page.Children.Add(new Viewbox{Child=floor,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,StretchDirection=StretchDirection.DownOnly,IsHitTestVisible=false});
        page.Children.Add(live);
        return page;
    }
    static void AccentInput(TextBox field){
        var s=ExpeditionSkin.Now;
        field.Background=C(s.Deep);field.CaretBrush=C(s.Accent);
        field.BorderThickness=M(1,1,1,2);field.BorderBrush=C(s.Stroke);
        field.IsKeyboardFocusWithinChanged+=(_,_)=>field.BorderBrush=C(field.IsKeyboardFocusWithin?Alloy:s.Stroke);
    }
}
