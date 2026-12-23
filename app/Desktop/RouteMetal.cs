namespace Tide;

internal static class RouteMetal
{
    static Pen P(string ink,double width=1)=>Cartography.N(ink,width);
    static Geometry Plank(Rect box,double cut){
        double x=box.X,y=box.Y,r=box.Right,b=box.Bottom;
        return AtlasPlate.Polygon(new(x,y+cut),new(x+cut,y),new(r,y),new(r,b-cut),new(r-cut,b),new(x,b));
    }
    internal static void Frost(DrawingContext g,Rect plate,string name,bool current,bool via,bool hot,bool unconfirmed){
        bool bright=hot||current;
        string category=name switch{
            "紧急作战" or "险路恶敌" or "命运所指"=>"#FF9787",
            "先行一步" or "得偿所愿" or "诡意行商"=>"#FFD888",
            "不期而遇" or "安全的角落" or "树篱之途"=>"#95F9D6",
            "凶戾的预感" or "诡秘的预感" or "未知"=>"#CDD4F4",_=>"#98D9F2"};
        string metal=bright?"#AEFFFF":via?"#FFDC7E":category;
        double h=plate.Height,w=plate.Width;
        var p=new Point(plate.X+w*.5,plate.Y+h*.5);
        var field=Plank(plate,Math.Min(8,h*.23));
        if(bright||via)g.DrawEllipse(new RadialGradientBrush(C(AtlasPlate.Alpha(metal,"84")).Color,Colors.Transparent),null,p,w*.85,h*1.18);
        g.DrawGeometry(ExpeditionSkin.Gradient(bright?"#126275":unconfirmed?"#403A39":"#213B4F",bright?"#063444":"#061625",75),P(metal,bright?1.9:1.1),field);
        g.PushClip(field);
        g.PushTransform(new TranslateTransform(p.X,p.Y));
        double k=Math.Min(h/36,w/80);
        g.PushTransform(new ScaleTransform(k,k));
        var face=C(AtlasPlate.Alpha(metal,"25"));
        var edge=P(AtlasPlate.Alpha(metal,"AB"),1);
        g.DrawGeometry(face,edge,Cartography.PathOf("M-24,0 L0,-23 24,0 0,23Z"));
        g.DrawGeometry(null,P(AtlasPlate.Alpha(metal,"66"),.85),Cartography.PathOf("M-31,0 L0,-29 31,0 0,29Z"));
        for(int i=0;i<2;i++){
            g.PushTransform(new ScaleTransform(i==0?1:-1,1));
            double a=Math.Min(52,w/(2*k)-3);
            g.DrawLine(edge,new(24,0),new(a,0));
            g.DrawGeometry(C(metal),null,Cartography.PathOf("M27,0 L30,-3 33,0 30,3Z"));
            for(int j=0;j<3;j++)g.DrawLine(P(AtlasPlate.Alpha(metal,j==0?"CA":"68"),1.1),new(a-j*3-1,-8),new(a-j*3+1,-12));
            g.Pop();
        }
        g.Pop();g.Pop();
        Cartography.Symbol(g,name,p,Math.Min(h*.87,w*.42),"#F4FCFF",category);
        g.Pop();
    }
    internal static void Ribbon(DrawingContext g,Rect band,string color,bool via){
        var rect=Plank(band,3.8);
        g.DrawGeometry(ExpeditionSkin.Gradient("#F1091E30",color,0),P("#8F9FC6D8",.7),rect);
        if(via)g.DrawLine(P("#FFDE78",1.8),new(band.Left+2,band.Bottom-1),new(band.Right-5,band.Bottom-1));
    }
    internal static void Crest(DrawingContext g,Point p,double width,double height,string ink,string baseColor,
        string accent,string kind,bool fog,bool lit){
        g.PushTransform(new TranslateTransform(p.X,p.Y));
        double dx=width*.5-5,dy=height*.5;
        string gild=lit?"#FFE2A5":"#CEA280";
        var rim=P(ink,lit?1.65:1);
        if(fog)rim.DashStyle=DashStyles.Dash;
        var board=AtlasPlate.Polygon(new(-dx,0),new(-dx+11,-dy),new(-dx*.48,-dy+2),new(0,-dy),
            new(dx*.48,-dy+2),new(dx-11,-dy),new(dx,0),new(dx-11,dy),new(dx*.48,dy-2),
            new(0,dy),new(-dx*.48,dy-2),new(-dx+11,dy));
        g.DrawGeometry(ExpeditionSkin.Gradient(baseColor,lit?"#3F1D24":"#130F17",86),rim,board);
        for(int i=0;i<2;i++){
            g.PushTransform(new ScaleTransform(i==0?1:-1,1));
            double u=dx-5;
            var wing=AtlasPlate.Polygon(new(14,0),new(u*.64,-3),new(u-4,-dy*.65),new(u,0),new(u-4,dy*.65),new(u*.64,3));
            g.DrawGeometry(C(AtlasPlate.Alpha(ink,"48")),null,wing);
            g.DrawGeometry(C(gild),null,AtlasPlate.Polygon(new(u-7,-7),new(u+1,0),new(u-7,7),new(u-4,0)));
            g.DrawLine(P(gild,.85),new(17,0),new(u-9,0));
            g.DrawGeometry(C(accent),P("#21151C",.85),AtlasPlate.Polygon(new(22,0),new(26,-4),new(30,0),new(26,4)));
            g.DrawLine(P(AtlasPlate.Alpha(gild,"94"),.85),new(20,-dy+5),new(u-10,-dy+3));
            g.Pop();
        }
        double k=Math.Min(1,dy/15);
        g.PushTransform(new ScaleTransform(k,k));
        g.DrawGeometry(C("#21141F"),P(gild,1),Cartography.PathOf("M-21,0 L-11,-14 0,-17 11,-14 21,0 11,14 0,17 -11,14Z"));
        foreach(int j in new[]{0,1})AtlasPlate.Ring(g,new(),14,AtlasPlate.Alpha(accent,"A0"),.85,j*Math.PI+.38,2.38);
        Cartography.Symbol(g,fog?"未知":kind,new(),25,accent,"#FFE6B4");
        g.Pop();g.Pop();
    }

    internal static void Grove(DrawingContext g,Point p,double r,string tone,bool strong){
        string faint=AtlasPlate.Alpha(tone,strong?"FB":"91");
        g.DrawEllipse(null,P("#E415201D",2.6),p,r+.6,r+.6);
        g.DrawEllipse(null,P(faint,1.2),p,r+.45,r+.45);
        if(r<10)return;
        g.PushTransform(new MatrixTransform(r/16,0,0,r/16,p.X,p.Y));
        var twig=Cartography.PathOf("M-18,1 C-15,-6 -22,-10 -25,-11 Q-25,-3 -18,1Z M-16,-8 Q-20,-13 -13,-18 Q-12,-11 -16,-8Z");
        for(int i=0;i<2;i++){
            g.PushTransform(new ScaleTransform(i==0?1:-1,1));
            g.DrawGeometry(C(faint),P("#BA122822",.75),twig);
            AtlasPlate.Ring(g,new(),18.45,faint,.95,2.52,1.68);
            g.Pop();
        }
        g.DrawGeometry(C(tone),null,Cartography.PathOf("M-2,-15 L0,-18 2,-15 0,-12Z"));
        g.Pop();
    }
    internal static string Hue(string kind)=>kind switch{
        "未知的凶戾" or "命运所指" or "险路恶敌"=>"#DCACF4",
        "紧急作战"=>"#FF9687","作战"=>"#F0D1BB",
        "未知" or "未知的诡秘"=>"#89C6C2","羽瞰点" or "曲折密道" or "诡意行商"=>"#E5C278",
        _=>"#6DE8D3"};
}
