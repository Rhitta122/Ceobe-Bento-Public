using System.Globalization;
namespace Tide;

// Optional route corrections are a separate, transient drawing layer.
public sealed partial class IceBoard:FrameworkElement {
    internal double RecallSpan=1;
    readonly Board? data;
    readonly BitmapSource? frame;
    public Action<Spot>? SelectSpot;
    internal int[] Badges=Array.Empty<int>();
    internal Dictionary<int,string> Highlights=new();
    internal Func<int,string>? Caption;
    int selected=-1;
    internal void Mark(int index){selected=index;InvalidateVisual();}
    int[] route=Array.Empty<int>();
    internal (int At,string Label)? WhatIf;
    internal void ShowRoute(params int[] ids){WhatIf=null;route=ids;InvalidateVisual();}
    internal RouteChanges? TrialLines;
    int hover=-1;
    public IceBoard(Board? board,BitmapSource? original=null){
        data=board;frame=original;ClipToBounds=true;
        if(board!=null)ExpeditionCursor.Bind(this,board,()=>selected,i=>hover=i,
            i=>SelectSpot?.Invoke(board.nodes[i]),()=>SelectSpot!=null);
        MouseMove+=(_,e)=>{
            if(data==null)return;
            int n=Locate(e.GetPosition(this));
            if(hover==n)return;hover=n;
            Cursor=n<0||SelectSpot==null?Cursors.Arrow:Cursors.Hand;
            ToolTip=n<0?null:data.nodes[n].type+"\n"+(Caption?.Invoke(n)??IceData.Hint(data.nodes[n].type));
            InvalidateVisual();
        };
        MouseLeave+=(_,_)=>{hover=-1;InvalidateVisual();};
        MouseLeftButtonUp+=(_,e)=>{int n=Locate(e.GetPosition(this));if(n>=0&&data!=null)SelectSpot?.Invoke(data.nodes[n]);};
    }
    internal int Locate(Point p){
        if(data==null||ActualWidth<1||ActualHeight<1)return -1;
        Rect rect=Region(ActualWidth,ActualHeight);
        double dx=Math.Min(74,rect.Width*.077),dy=Math.Min(32,rect.Height*.081);
        int best=-1;double score=double.PositiveInfinity;
        for(int i=0;i<data.nodes.Count;i++){
            var s=data.nodes[i];
            double x=Math.Abs(rect.X+rect.Width*s.x-p.X)/dx,y=Math.Abs(rect.Y+rect.Height*s.y-p.Y)/dy;
            if(x<=1&&y<=1&&x*x+y*y<score){score=x*x+y*y;best=i;}
        }
        return best;
    }
    Rect Region(double w,double h){
        if(frame==null)return new Rect(0,0,w,h);
        double scale=Math.Min(w/frame.PixelWidth,h/frame.PixelHeight);
        double dx=frame.PixelWidth*scale,dy=frame.PixelHeight*scale;
        return new Rect((w-dx)*.5,(h-dy)*.5,dx,dy);
    }
    // Paint a single, reusable winter landscape. No game capture is cached here.
    static readonly Lazy<DrawingBrush> winter=new(BuildWinter);
    internal static void Snow(DrawingContext dc,double w,double h){
        if(w>0&&h>0)dc.DrawRectangle(winter.Value,null,new Rect(0,0,w,h));
    }
    static DrawingBrush BuildWinter(){
        var art=new DrawingGroup();
        var box=new Rect(0,0,1280,720);
        using(var dc=art.Open()){
            var random=new Random(357);
            double R()=>random.NextDouble();
            var sky=new LinearGradientBrush(C("#465D74").Color,C("#D2E4EC").Color,82);
            sky.GradientStops.Add(new GradientStop(C("#A3BDCD").Color,.49));
            dc.DrawRectangle(sky,null,box);
            void Mist(double x,double y,double rx,double ry,string center){
                var haze=new RadialGradientBrush(C(center).Color,C("#00D1E5F4").Color);
                dc.DrawEllipse(haze,null,new Point(x,y),rx,ry);
            }
            Mist(510,114,560,330,"#B7E0F1F7");
            // Receding ridges on both sides of a glacial valley.
            var pine=new StreamGeometry();
            using(var pen=pine.Open()){
                pen.BeginFigure(new Point(0,-1),true,true);
                for(int side=0;side<2;side++){
                    for(int j=0;j<22;j++){
                        double t=(side==0?j+1:22-j)/22d;
                        double dx=(1-2*side)*(.014+t*.161);
                        pen.LineTo(new Point(dx*(.71+.32*R()),t-1),true,false);
                        pen.LineTo(new Point(dx*(.37+.31*R()),t-1-.063),true,false);
                    }
                    if(side==0)pen.LineTo(new Point(0,-.028),true,false);
                }
            }
            pine.Freeze();
            string[] tones={"#7F94A8","#617B91","#4D6B84","#344D68","#263E55"};
            for(int layer=0;layer<tones.Length;layer++){
                double Ridge(double x)=>95+layer*148+(1-Math.Pow(Math.Abs(x/640-1),1.5))*208+
                    Math.Sin(x*.014+layer*4.1)*30+Math.Sin(x*.031+layer)*11+Math.Cos(x*.002+layer*2)*46;
                var mountain=new StreamGeometry();
                using(var path=mountain.Open()){
                    path.BeginFigure(new Point(0,720),true,true);
                    for(int i=0;i<=256;i++)path.LineTo(new Point(i*5,Ridge(i*5)-R()*12),true,false);
                    path.LineTo(new Point(1280,720),true,false);
                }
                var fill=C(tones[layer]);dc.DrawGeometry(fill,null,mountain);
                for(double x=0;x<=1280;x+=4+layer*2){
                    double h=(35+13*layer+9*layer*layer)*(.22+R()*.81);
                    double y=Ridge(x)+18;
                    if(y-h>720)continue;
                    dc.PushTransform(new MatrixTransform(.78*h,0,(R()-.35)*h*.19,h,x,y));
                    dc.DrawGeometry(fill,null,pine);
                    dc.Pop();
                }
                Mist(625,300+layer*91,1170,313,"#CBD8E6EB");
                Mist(112,240+layer*127,670,125,"#74BECEDC");
            }
            for(int i=0;i<80;i++)Mist(R()*1440-40,110+R()*624,185+R()*315,36+R()*106,"#24E2F4FF");
            var edge=new RadialGradientBrush(C("#00A8BED0").Color,C("#BF0E1E32").Color);
            edge.RadiusX=.67;edge.RadiusY=.77;
            edge.GradientStops.Add(new GradientStop(C("#0F809CB6").Color,.52));
            dc.DrawRectangle(edge,null,box);
            var streaks=new StreamGeometry();
            using(var pen=streaks.Open()){
                for(int i=0;i<1200;i++){
                    var p=new Point(R()*1280,R()*720);
                    double d=R()*R()*19+1;
                    pen.BeginFigure(p,false,false);
                    pen.LineTo(p+new Vector(d,d*(.34+.16*R())),true,false);
                }
            }
            dc.DrawGeometry(null,new Pen(C("#42E2F6FF"),1.15),streaks);
            for(int i=0;i<60;i++){
                double x=R()*1300,y=R()*720;
                dc.PushTransform(new RotateTransform(23,x,y));
                Mist(x,y,14+R()*85,1+R()*5,"#48DAEEFF");dc.Pop();
            }
        }
        art.ClipGeometry=new RectangleGeometry(box);
        art.Freeze();
        var brush=new DrawingBrush(art){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=box,Stretch=Stretch.Fill};
        RenderOptions.SetCachingHint(brush,CachingHint.Cache);
        brush.Freeze();
        return brush;
    }

    static (string caption,string fill) Kind(string name)=>name switch {
        "凶戾的预感" or "诡秘的预感" or "未知"=>("UNKNOWN FOG","#E318212B"),
        "紧急作战"=>("EMERGENCY OPS.","#F68F3034"),
        "险路恶敌" or "命运所指"=>("CONFRONTATION","#EA72232C"),
        "不期而遇"=>("ENCOUNTER","#F01A646C"),
        "诡意行商"=>("TRADER","#FF825320"),
        "安全的角落"=>("SAFE HOUSE","#EF287973"),
        "先行一步"=>("EXPEDITION","#EF306D75"),
        "树篱之途"=>("BOSKY PASSAGE","#E935666F"),
        "得偿所愿"=>("WISH FULFILLED","#E9337379"),
        "失与得"=>("SACRIFICE","#EF38627F"),
        "兴致盎然" or "迷雾重重" or "木裂前兆" or "文化比较"=>("EVENT","#EF276877"),
        _=>("COMBAT OPS.","#E52A323A")
    };

    static readonly Typeface CN=new(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    static readonly Typeface Narrow=new(new FontFamily("Bahnschrift Condensed, Impact, Arial Narrow"),FontStyles.Normal,FontWeights.Bold,FontStretches.Condensed);
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<10||h<10)return;
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
        var rect=Region(w,h);
        if(frame==null){
            if(ExpeditionSkin.Artwork("sami")!=null)ExpeditionSkin.For("sami").Chart(dc,new Rect(0,0,w,h));
            else Snow(dc,w,h);
            dc.DrawRectangle(ExpeditionSkin.Gradient("#2114283B","#55203952",92),null,new Rect(0,0,w,h));
            SurveyFrame(dc,w,h);
        }
        else{
            dc.DrawRectangle(C("#17232E"),null,new Rect(0,0,w,h));
            dc.DrawImage(frame,rect);
        }
        if(data==null){dc.Pop();return;}
        var pts=data.nodes.Select(n=>new Point(rect.X+n.x*rect.Width,rect.Y+n.y*rect.Height)).ToArray();
        double width=Math.Clamp(rect.Width*.164,65,200);
        double baseHeight=Math.Clamp(rect.Height*.082,19,54);
        double fontSize=Math.Clamp(rect.Width*.0138,11.75,16);
        double ribbon=Math.Ceiling(fontSize*1.45);
        bool Vertical(int[] e)=>RecallSpan==1?SamiLinks.IsVertical(data,e):Math.Abs(data.nodes[e[0]].x-data.nodes[e[1]].x)*RecallSpan<.07;
        var lines=TrialLines!=null&&TrialLines.For(data)?TrialLines.Lines():data.edges;
        var linkedRows=lines.Where(Vertical).SelectMany(e=>e).ToHashSet();
        // Reserve clear space for the two arrowheads between vertically adjacent ribbons.
        var sizes=pts.Select((p,i)=>{
            double spacing=pts.Where((q,k)=>i!=k&&Math.Abs(q.X-p.X)<width)
                .Select(q=>Math.Abs(q.Y-p.Y)).DefaultIfEmpty(h).Min();
            return Math.Clamp(spacing-ribbon-(linkedRows.Contains(i)?18:8),9,baseHeight);
        }).ToArray();
        Point Center(int i)=>frame==null?pts[i]-new Vector(0,ribbon*.46):pts[i];
        double HalfPlate(int i)=>frame==null?Math.Min(width*.655,sizes[i]*3.36)*.5:rect.Width*.052;
        double badgeSide=Math.Clamp(rect.Width*.024,15,22);
        double BadgeLeft(int i)=>Center(i).X-(frame==null?width*.35:rect.Width*.052)-badgeSide;
        int focusNode=hover>=0?hover:selected;
        // Draw connecting routes last so a weaker branch cannot obscure the selected route.
        int Direction(int[] edge){
            for(int j=1;j<route.Length;j++){
                if(route[j-1]==edge[0]&&route[j]==edge[1])return 1;
                if(route[j-1]==edge[1]&&route[j]==edge[0])return -1;
            }
            return 0;
        }
        foreach(var e in lines.OrderBy(edge=>Direction(edge)!=0?2:edge.Contains(focusNode)?1:0)){
            bool vertical=Vertical(e),active=e.Contains(focusNode);
            int arrow=Direction(e);
            bool guided=arrow!=0,muted=!guided&&(route.Length>1||focusNode>=0&&!active);
            int from=e[0],to=e[1];
            if(vertical ? pts[from].Y>pts[to].Y : pts[from].X>pts[to].X){(from,to)=(to,from);arrow=-arrow;}
            var a=Center(from);var b=Center(to);
            double scale=Math.Clamp(rect.Width/980,.72,1.55);
            double stroke=(guided?4.4:active?3.2:vertical?2.6:1.8)*scale;
            var ink=C(guided?"#FFE080":active?"#AAFFFF":vertical?"#43F9FA":"#40D9E9");
            bool added=TrialLines?.Added(from,to)==true;
            var outline=C(added?"#943D9B":"#D10B2330");
            void Arrow(Point tip,Vector direction,double length){
                var tail=tip-direction*length;
                var wing=new Vector(-direction.Y,direction.X)*length*.73;
                var arrow=new StreamGeometry();
                using(var c=arrow.Open()){
                    c.BeginFigure(tip,true,true);
                    c.LineTo(tail+wing,true,false);
                    c.LineTo(tail-wing,true,false);
                }
                dc.DrawGeometry(ink,new Pen(outline,Math.Max(.75,scale)){LineJoin=PenLineJoin.Round},arrow);
            }
            if(vertical){
                // The live frame's OCR anchor is the glyph center. Its caption ends ~57/720 below it.
                double x=(a.X+b.X)*.5;
                double top=a.Y+(frame==null?sizes[from]*.5+2.5+ribbon:rect.Height*.08)+1;
                double bottom=b.Y-(frame==null?sizes[to]*.5:rect.Height*.037)-1;
                if(bottom<=top)continue;
                a=new Point(x,top);b=new Point(x,bottom);
            }else{
                a.X+=HalfPlate(from);
                b.X=Badges.Contains(to)?BadgeLeft(to)-1:b.X-HalfPlate(to);
                if(b.X<=a.X)continue;
            }
            var path=new StreamGeometry();
            using(var c=path.Open()){
                c.BeginFigure(a,false,false);
                if(vertical)c.LineTo(b,true,false);
                else c.BezierTo(new Point(a.X+(b.X-a.X)*.61,a.Y),new Point(b.X-(b.X-a.X)*.61,b.Y),b,true,true);
            }
            dc.PushOpacity(muted ? (vertical ? .91 : .58) : 1);
            if(guided)dc.DrawGeometry(null,new Pen(C("#60FFF3AF"),stroke+7*scale),path);
            dc.DrawGeometry(null,new Pen(outline,stroke+(added?6:2)*scale),path);
            var link=new Pen(ink,stroke);
            if(vertical&&!guided&&b.Y-a.Y>18){
                link.DashStyle=new DashStyle(new double[]{1.7,1.25},0);
                link.DashCap=PenLineCap.Flat;
            }
            dc.DrawGeometry(null,link,path);
            if(vertical){
                double tip=Math.Min(7*scale,(b.Y-a.Y)*.41);
                if(arrow<=0)Arrow(a,new Vector(0,-1),tip);
                if(arrow>=0)Arrow(b,new Vector(0,1),tip);
                if(data.template=="sami"&&b.Y-a.Y>=12){
                    var cost=new FormattedText("−1",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                        CN,Math.Clamp(13*scale,10,15),C(guided?"#1C1B0E":"#A1FFFF"),dpi);
                    double bx=a.X+10,by=(a.Y+b.Y-cost.Height)*.5;
                    if(bx+cost.Width+4>w)bx=a.X-10-cost.Width;
                    if(bx>=3&&by>=a.Y-1&&by+cost.Height<=b.Y+1){
                        dc.DrawGeometry(C(guided?"#FFE080":"#EF092431"),new Pen(ink,1),AtlasPlate.Polygon(
                            new(bx-4,by),new(bx+cost.Width+7,by),new(bx+cost.Width+3,by+cost.Height),new(bx-4,by+cost.Height)));
                        dc.DrawText(cost,new Point(bx,by));
                    }
                }
            }else Arrow(b,new Vector(1,0),Math.Min(10*scale,(b.X-a.X)*.34));
            dc.Pop();
        }
        for(int k=0;k<route.Length;k++){
            int i=route[k];
            if(i<0||i>=pts.Length||frame==null)continue;
            var pt=Center(i);
            double rx=HalfPlate(i)+2,ry=frame==null?sizes[i]*.5+1:rect.Height*.042;
            bool single=route.Length==1;
            dc.DrawRectangle(null,new Pen(C(!single&&k==0?"#E5FDFE":"#FFDD72"),single||k==1?3:1.7),new Rect(pt.X-rx,pt.Y-ry,2*rx,2*ry));
        }
        for(int i=0;i<pts.Length;i++){
            var p=pts[i];var n=data.nodes[i];
            bool hot=hover==i||selected==i;
            if(frame!=null){
                if(hot)dc.DrawRectangle(C("#19B9FFFF"),new Pen(C("#ADFFFF"),1.6),
                    new Rect(p.X-rect.Width*.072,p.Y-rect.Height*.045,rect.Width*.144,rect.Height*.094));
                continue;
            }
            var (caption,color)=Kind(n.type);
            Point center=Center(i);double size=sizes[i];
            double plateWidth=HalfPlate(i)*2;
            var plate=new Rect(center.X-plateWidth*.5,center.Y-size*.5,plateWidth,size);
            bool mist=Badges.Contains(i);
            int order=Array.IndexOf(route,i);
            RouteMetal.Frost(dc,plate,caption=="COMBAT OPS."?"作战":n.type,n.current,order>=0,hot,mist);
            if(hot||n.current||order>=0){
                var outside=plate;outside.Inflate(2,1.6);
                LockLines(dc,outside,order>0&& !n.current?"#FFE080":"#B2FFFF",hot||n.current);
            }
            if(n.current){
                bool room=!linkedRows.Contains(i)||!lines.Any(e=>e.Contains(i)&&Vertical(e)&&pts[e[0]+e[1]-i].Y<p.Y&&Math.Abs(pts[e[0]+e[1]-i].Y-p.Y)<size+ribbon+42);
                if(room)Pin(dc,plate,"当前位置","#A5FAFF",dpi,true,w,h);
            }
            var band=new Rect(Math.Clamp(p.X-width*.5,0,Math.Max(w-width,0)),plate.Bottom+1.4,width,ribbon);
            RouteMetal.Ribbon(dc,band,color,order>0);
            var title=new FormattedText(n.type,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,CN,fontSize,C("#FFFFFF"),dpi);
            var tag=new FormattedText(caption,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Narrow,
                Math.Max(8,fontSize*.84),C("#E4F9FCFF"),dpi);
            void Label(FormattedText t,double left,double room){
                dc.PushTransform(new TranslateTransform(left,band.Y+(band.Height-t.Height)*.5));
                dc.PushTransform(new ScaleTransform(Math.Min(1,room/t.Width),1));
                dc.DrawText(t,new Point(0,0));dc.Pop();dc.Pop();
            }
            if(width<116){
                double cn=Math.Min(title.Width,width-6);
                Label(title,band.Left+(width-cn)/2,cn);
            }else{
                double tw=Math.Min(title.Width,width*.635);
                Label(title,band.Right-tw-7,tw);
                Label(tag,band.Left+6,width-tw-18);
            }
        }
        // Cover only the icon. Keep the real caption visible for comparison.
        if(WhatIf is var (atIndex,captionTrial)&&atIndex>=0&&atIndex<pts.Length&&route.Contains(atIndex)){
            var pt=frame==null?Center(atIndex):pts[atIndex];
            double widthTrial=Math.Clamp(HalfPlate(atIndex)*2,38,104);
            double heightTrial=Math.Clamp(frame==null?sizes[atIndex]:rect.Height*.071,16,40);
            var brush=C("#FFE080");
            var tag=new FormattedText("试·"+captionTrial,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                CN,Math.Min(heightTrial*.73,widthTrial/(captionTrial.Length+2)),C("#15232C"),dpi);
            dc.DrawRectangle(brush,new Pen(C("#293A4C"),1),
                new Rect(pt.X-widthTrial*.5,pt.Y-heightTrial*.5,widthTrial,heightTrial));
            dc.DrawText(tag,new Point(pt.X-tag.Width*.5,pt.Y-tag.Height*.5));
        }
        if(TrialLines!=null&&TrialLines.For(data)&&TrialLines.Skipped>0){
            for(int i=0;i<pts.Length;i++){
                if(!TrialLines.Passed(i))continue;
                var pt=frame==null?Center(i):pts[i];
                double rx=HalfPlate(i)+1,ry=frame==null?sizes[i]*.5+1:rect.Height*.042;
                dc.DrawRectangle(C("#A318222B"),null,new Rect(pt.X-rx,pt.Y-ry,2*rx,2*ry));
                dc.DrawLine(new Pen(C("#E3E9EF"),2),new Point(pt.X-rx,pt.Y+ry),new Point(pt.X+rx,pt.Y-ry));
            }
        }
        for(int j=0;j<Badges.Length;j++){
            int i=Badges[j];bool focus=selected==i||hover==i;
            var p=frame==null?Center(i):pts[i];
            double side=badgeSide;
            double left=BadgeLeft(i);
            var at=new Point(Math.Clamp(left,1,Math.Max(1,w-side-1)),Math.Max(1,p.Y-side*.5));
            bool starred=Highlights.TryGetValue(i,out string? flag);
            if(starred){
                double size=Math.Clamp(side*.67,11,14);
                var tag=new FormattedText(flag!,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,CN,size,C("#FFE398"),dpi);
                double x=Math.Clamp(at.X-4,1,Math.Max(1,w-tag.Width-12));
                double top=Math.Max(1,at.Y-tag.Height-5);
                var border=new Pen(C(Amber),1);
                if(flag!.StartsWith("推测")||flag.StartsWith("待核"))border.DashStyle=DashStyles.Dash;
                dc.DrawRectangle(C("#F20A2232"),border,new Rect(x,top,tag.Width+10,tag.Height+3));
                dc.DrawText(tag,new Point(x+5,top+1));
            }
            dc.DrawRectangle(C(starred?Amber:focus?"#8FFFFF":"#E0162731"),new Pen(C("#BEF7FA"),1),new Rect(at,new Size(side,side)));
            var text=new FormattedText((j+1).ToString(),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,Narrow,
                side*.77,C(focus||starred?"#0C3339":"#FFFFFF"),dpi);
            dc.DrawText(text,new Point(at.X+(side-text.Width)*.5,at.Y+(side-text.Height)*.5));
        }
        dc.Pop();
    }
}
