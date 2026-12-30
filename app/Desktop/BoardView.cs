using System.Globalization;
namespace Tide;

public sealed class BoardView : FrameworkElement
{
    public Board Data;
    public string Filter="";
    public int Selected=-1;
    internal HashSet<int> ScoutMarks=new(),ScoutSeeds=new(),ScoutKnown=new();
    internal int? ScoutBest;
    public bool Project,Compact;
    internal Bento.Strategy.Move[]? Suggested;
    public Action<int>? Chosen;
    readonly List<Point> centers=new();
    int hover=-1;
    public Action<int>? Highlight;
    public bool DetailCards=true;
    public BoardView(Board data){
        Data=data;ClipToBounds=true;
        ExpeditionCursor.Bind(this,data,()=>Selected,i=>{hover=i;if(i<0||IsKeyboardFocused&&!IsMouseOver)Highlight?.Invoke(i);},
            i=>{if(Chosen!=null)Chosen(i);else Highlight?.Invoke(i);},
            ()=>!Project&&!Compact&&(Highlight!=null||Chosen!=null));
        MouseMove+=(_,e)=>{
            int k=Find(e.GetPosition(this)); if(k==hover)return;
            hover=k;Cursor=k<0?Cursors.Arrow:Cursors.Hand;Highlight?.Invoke(k);
            if(!DetailCards)ToolTip=k<0?null:Explain(Data.nodes[k]);InvalidateVisual();
        };
        MouseLeave+=(_,e)=>{hover=-1;Highlight?.Invoke(-1);InvalidateVisual();};
        MouseLeftButtonUp+=(_,e)=>{int k=Find(e.GetPosition(this));if(k>=0)Chosen?.Invoke(k);};
    }
    public static string Explain(Spot n)=>$"{n.row+1} 行 {n.col+1} 列 · {n.type}"+(n.current?" · 当前位置":"")+(n.manual?" · 校正":"");
    public Point Position(int i)=>i>=0&&i<centers.Count?centers[i]:new Point();
    int Find(Point p)=>centers.FindIndex(a=>(a-p).Length<Math.Clamp(ActualWidth*.026,12,29));
    static Pen P(string c,double w=1)=>new(C(c),w);
    static readonly Dictionary<int,ImageSource> skies=new();
    static ImageSource Sky(int floor){
        if(skies.TryGetValue(floor,out var bitmap))return bitmap;
        const int w=960,h=416;byte[] p=new byte[w*h*4];
        var rnd=new Random(floor*71+8);var noise=new double[64,64];
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)noise[x,y]=rnd.NextDouble();
        double N(double x,double y){
            int i=(int)x,j=(int)y;double a=x-i,b=y-j;
            a=a*a*(3-2*a);b=b*b*(3-2*b);i&=63;j&=63;int u=(i+1)&63,v=(j+1)&63;
            return (noise[i,j]*(1-a)+noise[u,j]*a)*(1-b)+(noise[i,v]*(1-a)+noise[u,v]*a)*b;
        }
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            double u=(double)x/w,v=(double)y/h;
            double z=N(4*u,3*v)*.42+N(9*u,7*v)*.27+N(23*u,16*v)*.18+N(51*u,29*v)*.09+N(110*u,75*v)*.04;
            double fog=Math.Max(0,z-.32)*2.8, speck=rnd.NextDouble()*4;
            double cloud=fog*Math.Exp(-7*(u-.31)*(u-.31)-7*(v-.18)*(v-.18));
            double red=floor>1?cloud*121:cloud*4, green=floor>1?cloud*67:cloud*25;
            double sea=fog*Math.Exp(-8*(u-.68)*(u-.68)-6*(v-.61)*(v-.61));
            int i=(y*w+x)*4;
            p[i]=(byte)(10+speck+sea*31+cloud*9);p[i+1]=(byte)(9+speck+green+sea*26);p[i+2]=(byte)(8+speck+red+sea*4);p[i+3]=255;
        }
        var bmp=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,p,4*w);bmp.Freeze();return skies[floor]=bmp;
    }
    public static bool Relevant(Board map,int i,string filter){
        if(string.IsNullOrEmpty(filter))return false;
        var n=map.nodes[i];
        if(n.type.Contains(filter))return true;
        if(!n.type.StartsWith("未知"))return false;
        return Clues.Candidates(map,i).Any(x=>x.Contains(filter));
    }
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;centers.Clear();
        if(w<30||h<30||Data.nodes.Count==0)return;
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var face=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        void Caption(string s,Point at,string color,double size,bool plaque=false,bool accent=false){
            var ft=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,size,C(color),dpi);
            double x=Math.Clamp(at.X-ft.Width/2,2,Math.Max(2,w-ft.Width-4)),y=at.Y;
            if(!Project&&plaque){
                double y0=Math.Min(y+2,h-ft.Height-3);
                double box=Math.Min(w-2,ft.Width+10);
                double x0=Math.Clamp(x-5,1,Math.Max(1,w-box-1));
                dc.DrawGeometry(C(accent?"#FFEDB4":"#EB081A18"),null,AtlasPlate.Polygon(
                    new(x0,y0-1),new(x0+box,y0-1),new(x0+box,y0+ft.Height-2),new(x0+box-3,y0+ft.Height+1),new(x0,y0+ft.Height+1)));
                dc.DrawText(ft,new Point(x0+5,y0));return;
            }
            var shadow=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,size,C("#040505"),dpi);
            dc.DrawText(shadow,new Point(x+1,y+1));dc.DrawText(ft,new Point(x,y));
        }
        if(!Project){
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            if(ExpeditionSkin.Artwork("blackflow")!=null)ExpeditionSkin.For("blackflow").Chart(dc,new Rect(0,0,w,h));
            else dc.DrawImage(Sky(Data.floor),new Rect(0,0,w,h));
            dc.DrawRectangle(ExpeditionSkin.Gradient("#510A201A","#8C031612",91),null,new Rect(0,0,w,h));
            var random=new Random(4);for(int i=0;i<w*h/1360;i++){
                double rr=random.NextDouble()*1.3;dc.DrawEllipse(C(i%3==0?"#446BA7A9":"#338C9179"),null,new Point(random.NextDouble()*w,random.NextDouble()*h),rr,rr);
            }
        }
        int minX=Data.nodes.Min(n=>n.col),minY=Data.nodes.Min(n=>n.row);
        int cols=Math.Max(1,Data.nodes.Max(n=>n.col)-minX),rows=Math.Max(1,Data.nodes.Max(n=>n.row)-minY);
        double step=Math.Min(w/(cols+1.8),h/(rows+1.55));
        // The desk may be short and wide. Space out adjacent captions
        // without moving even one pixel in the game-aligned projection.
        double pitch=Compact?step:Math.Min(w/(cols+1.8),step*(step<48?1.87:1.48));
        double x0=(w-cols*pitch)/2,y0=(h-rows*step)/2-5;
        double rad=Math.Clamp(step*.249,Compact?7:10,Compact?18:25);
        foreach(var n in Data.nodes) centers.Add(Project?new Point(n.x*w,n.y*h):new Point(x0+(n.col-minX)*pitch,y0+(n.row-minY)*step));
        if(Project)rad=w*.021;
        if(!Project)foreach(var e in Data.edges){
            if(e.Length<2||e.Any(k=>k<0||k>=centers.Count))continue;
            Point a=centers[e[0]],b=centers[e[1]];var vec=b-a;var ortho=new Vector(-vec.Y,vec.X);bool near=e.Contains(Selected)||e.Contains(hover);
            var s=new StreamGeometry();
            using(var c=s.Open()){
                c.BeginFigure(a,false,false);c.BezierTo(a+vec*.4+ortho*.044,a+vec*.68-ortho*.046,b,true,true);
            }
            dc.DrawGeometry(null,P("#CE061511",5.1),s);
            dc.DrawGeometry(null,P(near?"#F8EDC2":"#A7C8B6",near?3:2.1),s);
            if(near)dc.DrawGeometry(null,P("#FFFEDE",.85),s);
        }
        if(!Project&&Suggested is {Length:>0})DrawPath(dc,rad,false);
        for(int i=0;i<Data.nodes.Count;i++){
            var n=Data.nodes[i];var p=centers[i];bool match=Relevant(Data,i,Filter),selected=Selected==i||hover==i;
            var label=n.type;bool guess=match&&label.StartsWith("未知")&&Filter!="未知"&&!ScoutMarks.Contains(i);
            bool green=Clues.TraderHint(Data,i);
            if(guess&&!green)label=Clues.Candidates(Data,i).FirstOrDefault(k=>k.Contains(Filter))??label;
            if(Project&&!match&&!selected)continue;
            if(!Project&&Filter!=""&&!match&&!n.current&&!selected)dc.PushOpacity(.39);
            bool stop=!Project&&Suggested!=null&&Suggested.Any(move=>move.To==i||move.Land==i);
            var icon=V2.NodeBitmap(label);
            if(!Project&&(n.current||stop||selected||match)){
                string tint=n.current?"#FFE5A5":selected?"#FFFFE2":match?"#F7C670":"#7DF8DB";
                double radius=rad+(n.current?4:3);
                dc.DrawEllipse(C("#CD102321"),P(tint,selected||n.current?1.6:1.05),p,radius,radius);
                if(n.current||selected){
                    for(int k=0;k<4;k++){
                        double angle=k*Math.PI/2+.26;
                        AtlasPlate.Ring(dc,p,radius+3.4,tint,n.current?2:1.3,angle,.96);
                    }
                    double top=p.Y-radius-5;
                    dc.DrawGeometry(C(tint),P("#17302A",1),AtlasPlate.Polygon(new(p.X,top),new(p.X+5,top-7),new(p.X-5,top-7)));
                }
            }
            if(selected||match||n.current){
                var glow=new RadialGradientBrush(C(match?"#AAFBCC65":"#C3FFFFFF").Color,Colors.Transparent);
                dc.DrawEllipse(glow,null,p,rad*1.72,rad*1.72);
            }
            if(n.type is "空节点" or ""&& !n.current){
                dc.DrawEllipse(C("#0A0D12"),P("#A1998C",1),p,rad*.3,rad*.3);dc.DrawEllipse(C("#5C585C"),null,p,rad*.115,rad*.115);
            }else if(label=="未知"&&!n.current){
                dc.DrawEllipse(C("#0A1317"),P("#75A9AB",1.1),p,rad*.8,rad*.8);
                Cartography.Symbol(dc,"未知",p,rad*1.12,"#B3DEDB","#E9C791");
            }else{
                if(n.current)icon=V2.NodeBitmap("起点");
                var disk=new EllipseGeometry(p,rad,rad);
                dc.DrawGeometry(C("#0A1214"),P(selected||match?"#F7F6ED":"#42414A",1),disk);
                if(icon!=null){
                    dc.PushClip(disk);dc.DrawImage(icon,new Rect(p.X-rad*1.25,p.Y-rad,rad*2.5,rad*2));dc.Pop();
                }
                if(!Project){
                    bool highlight=n.current||selected||match||stop;
                    string rim=n.current?"#FFE098":selected?"#FFFCE3":match?"#FFC978":stop?"#78FFDC":RouteMetal.Hue(label);
                    if(icon==null)Cartography.Symbol(dc,label,p,rad*1.46,rim,"#FFE2B2");
                    RouteMetal.Grove(dc,p,rad,rim,highlight);
                }
                if(n.current&&Project)for(int k=0;k<4;k++){
                    double dx=(k%2==1?1:-1),dy=(k<2?1:-1);
                    dc.DrawLine(P("#FFFBD4",1.4),new Point(p.X+dx*rad,p.Y+dy*rad),new Point(p.X+dx*rad*1.38,p.Y+dy*rad*1.38));
                }
                string text=n.current?"当前位置":green?"? 绿商":guess?"? "+label:label;
                double size=Math.Clamp(Math.Min(pitch*.17,step*.21),9,14);
                if(!Project&&text.StartsWith("未知的")&&text.Length*size+10>pitch)text="？"+text.Substring(3);
                if(!Compact||step>=43)Caption(text,new Point(p.X,p.Y+rad+(n.current?4:2)),
                    n.current&&!Project?"#10201D":guess?"#FFE7AB":stop?"#9CFCE5":"#FBFAF7",size,true,n.current);
            }
            if(!Project&&Filter!=""&&!match&&!n.current&&!selected)dc.Pop();
        }
        if(!Project&&Suggested is {Length:>0})DrawPath(dc,rad,true);
        if(!Project){
            foreach(int k in ScoutMarks.Concat(ScoutSeeds).Concat(ScoutKnown)){
                if(k<0||k>=centers.Count)continue;
                string tone=ScoutKnown.Contains(k)?"#67FFBA":ScoutSeeds.Contains(k)?"#65E8FF":"#FFCF52";
                var pos=centers[k];double r=rad+4;
                dc.DrawEllipse(null,P("#DD081820",4.4),pos,r,r);
                dc.DrawEllipse(null,P(tone,2.5),pos,r,r);
                if(ScoutBest==k)dc.DrawEllipse(null,P("#FFF1C7",1.3),pos,r+3,r+3);
            }
            dc.Pop();
        }
    }

    void DrawPath(DrawingContext dc,double radius,bool labels)
    {
        if(Suggested==null)return;
        var paint=ExpeditionSkin.Now;var done=new HashSet<int>();
        for(int i=0;i<Suggested.Length;i++){
            var v=Suggested[i];
            if(new[]{v.From,v.To,v.Land}.Any(k=>k<0||k>=centers.Count))continue;
            void Leg(Point a,Point b,bool jump){
                Vector axis=b-a;if(axis.Length<=radius*1.9)return;
                axis.Normalize();Vector wing=new(-axis.Y,axis.X);
                var col=jump?paint.Second:paint.Accent;
                var edge=P(col,i==0?3.8:2.7);
                if(jump)edge.DashStyle=DashStyles.Dash;
                var stop=b-axis*(radius+4);var begin=a+axis*(radius+3);
                dc.DrawLine(P("#C80B1E1A",7),begin,stop);
                if(!jump)dc.DrawLine(P("#4277FDE0",10),begin,stop);
                dc.DrawLine(edge,begin,stop);
                foreach(var sign in new[]{1,-1})
                    dc.DrawLine(P(col,2.5),stop-axis*7+wing*sign*4,stop);
            }
            if(!labels){
                Leg(centers[v.From],centers[v.To],v.Via!=Bento.Strategy.Gear.Walk);
                if(v.Land!=v.To)Leg(centers[v.To],centers[v.Land],true);
                continue;
            }
            if(!done.Add(v.To))continue;
            var pt=centers[v.To]+(radius<13?new Vector(radius+7,-radius*.37):new Vector(radius*1.06,-radius*.98));
            var ink=v.Via!=Bento.Strategy.Gear.Walk?paint.Second:paint.Accent;
            double badge=Math.Clamp(radius*.7,8,11);
            dc.DrawEllipse(C(ink),P(paint.Deep,1.6),pt,badge,badge);
            var num=new FormattedText((i+1).ToString(),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),
                badge+2,C(paint.InkOnAccent),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(num,pt-new Vector(num.Width/2,num.Height/2));
        }
    }
}
