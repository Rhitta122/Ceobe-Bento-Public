using static Tide.V2;
using ShapePath=System.Windows.Shapes.Path;
using System.Windows.Shapes;
namespace Tide;
public sealed partial class Shell
{
    // Original line illustrations for the local charts. They carry no screen
    // state: observed, unconfirmed and modelled cells have different borders.
    static string GardenMark(string name)=>name switch{
        "起点"=>"M16,0 V32 M0,16 H32 M5,16 L16,5 L27,16 L16,27 Z M12,16 L16,12 L20,16 L16,20 Z",
        "未知" or "未明"=>"M9,9 C9,1 23,1 23,10 C23,16 16,15 16,21 M16,26 V29",
        "作战" or "紧急作战" or "祸乱"=>"M4,3 L23,22 M3,4 L6,11 L20,24 M4,29 L27,5 L25,11 L9,26 M20,26 L26,20 M6,20 L12,26 M22,22 L29,29 M16,3 V9",
        "诡意行商" or "易与" or "故肆"=>"M2,12 L6,4 H26 L30,12 M4,13 Q9,20 12,13 Q16,20 20,13 Q24,20 28,13 M6,16 V28 H26 V16 M12,28 V21 H20 V28 M13,5 L12,11 M19,5 L20,11",
        "抉择" or "命运所指"=>"M16,30 V23 L5,13 V3 M5,3 L1,8 M5,3 L10,8 M16,23 L27,13 V3 M27,3 L22,8 M27,3 L31,8 M16,3 V11",
        "杂疑"=>"M3,7 H29 V26 H3 Z M8,7 V3 H24 V7 M4,15 H13 V20 H19 V15 H28 M14,13 H18",
        "拾遗" or "失与得" or "得偿所愿"=>"M2,11 H30 M4,11 V28 H28 V11 M4,18 H28 M16,11 V28 M16,10 C0,9 7,-4 16,10 C25,-4 32,9 16,10",
        "指点迷津" or "误入奇境"=>"M16,1 C15,10 5,10 6,20 Q6,29 16,30 Q27,29 27,19 Q25,11 16,1 M16,15 Q9,23 16,29 Q23,23 16,15",
        "筹谋"=>"M27,18 A11,11 0 1,1 5,18 A11,11 0 1,1 27,18 M12,14 H20 V22 H12 Z M7,3 H25",
        "传说" or "不期而遇"=>"M16,28 Q10,22 3,24 V6 Q10,4 16,10 Q22,4 29,6 V24 Q22,22 16,28 V10 M7,12 L12,14 M25,12 L20,14",
        "先行一步"=>"M3,6 L14,16 L3,26 M15,6 L26,16 L15,26 M4,16 H26",
        "安全的角落"=>"M16,2 L29,7 V15 Q25,25 16,30 Q7,25 3,15 V7 Z M16,9 V22 M10,15 H22",
        "险路恶敌" or "狭路相逢"=>"M3,3 L12,10 H20 L29,3 L25,19 L16,30 L7,19Z M7,14 L13,18 M25,14 L19,18 M16,21 V25",
        _=>"M16,28 C0,23 1,9 16,18 C31,9 32,23 16,28 C0,12 16,2 16,2 C16,2 32,12 16,28 M16,28 V13"
    };
    FrameworkElement GardenGlyph(string name,double size,string color){
        var p=new ShapePath{Data=Geometry.Parse(GardenMark(name)),Stroke=C(color),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        return new Viewbox{Width=size,Height=size,Child=new Grid{Width=32,Height=32,Children={p}}};
    }
    string GardenColor(string type)=>type switch{
        "祸乱" or "紧急作战" or "险路恶敌"=>"#FF9F89",
        "传说" or "不期而遇" or "先行一步"=>"#E5D2FC",
        "易与" or "诡意行商" or "失与得" or "筹谋"=>Skin.Accent,
        "抉择" or "命运所指"=>"#FCB18C",
        "未明" or "未知"=>Skin.Ghost,
        _=>Skin.Second
    };
    UIElement GardenChart(Board b,bool game,bool interactive,int pick=-1,bool strip=false,Run? owner=null,Dictionary<int,Border>? stops=null,
        GardenPlan.Option? advice=null,Action<int>? inspect=null){
        bool sky=b.floor>8;
        int chosen=interactive?gardenNode:pick;
        int cols=sky?7:b.nodes.Max(n=>n.col)+1;
        strip&=!sky&&!interactive;
        var canvas=new Canvas{Width=812+(!sky&&!interactive?Math.Max(0,cols-3)*286:0),Height=strip?300:498,IsHitTestVisible=interactive||inspect!=null};
        double X(int c)=>sky?82+108*c:cols<3?240+332*c:135+286*c;
        double Y(int r)=>sky?62+94*r:strip?42+39*r:58+62*r;
        Point SpotAt(int k)=>new(X(b.nodes[k].col),Y(b.nodes[k].row));
        var tone=Skin.Banner;var g=b.Garden!;
        bool focus=interactive&&!sky&&chosen>=0&&chosen<b.nodes.Count&&!b.nodes[chosen].current;
        var targets=focus?GardenReach.Find(run,b,chosen):null;
        var directed=targets==null?null:targets.At(RouteIndex(b,chosen,targets));
        bool probing=interactive&&sky&&chosen>=0&&chosen<b.nodes.Count&&b.nodes[chosen].type=="未明";
        var plan=probing?LightLine(b,chosen,GardenLight.Find(run,b,chosen)):null;
        var best=advice??(interactive&&!focus&&!probing?GardenPlan.Best(run,b,LunchCoach.ForMap(run,b)).FirstOrDefault():null);
        var trail=inspect==null&&!probing&&chosen>=0&&chosen<b.nodes.Count?GardenPlan.Trail(b,chosen):Array.Empty<int>();
        void Stroke(Point a,Point z,string ink,double w=1,bool dash=false){
            if(!sky&&Math.Abs(a.X-z.X)>190&&Math.Abs(a.Y-z.Y)>12){
                double dx=(z.X-a.X)*.52;
                var curve=new StreamGeometry();
                using(var pen=curve.Open()){
                    pen.BeginFigure(a,false,false);
                    pen.BezierTo(a+new Vector(dx,0),z-new Vector(dx,0),z,true,true);
                }
                curve.Freeze();canvas.Children.Add(new ShapePath{Data=curve,Stroke=C(ink),StrokeThickness=w,IsHitTestVisible=false});return;
            }
            var line=new Line{X1=a.X,Y1=a.Y,X2=z.X,Y2=z.Y,Stroke=C(ink),StrokeThickness=w,IsHitTestVisible=false};
            if(dash)line.StrokeDashArray=new DoubleCollection{2.4,2.3};canvas.Children.Add(line);
        }
        for(int i=0;i<cols;i++){
            var a=Latin(((char)(65+i)).ToString(),14,"#254540",true);
            a.TextAlignment=TextAlignment.Center;a.Width=18;
            Put(canvas,a,X(i)-9,-1);
            Stroke(new(X(i),22),new(X(i),strip?294:477),"#14627970");
        }
        for(int i=0;i<(sky?5:7);i++){
            var coord=Boxed(Center((i+1).ToString(),13,"#FCF3CF",true),"#E4194741",0,0,null,"#C8AE78");
            coord.Width=19;coord.Height=21;coord.IsHitTestVisible=false;
            Put(canvas,coord,1,Y(i)-10.5);
            Stroke(new(24,Y(i)),new(canvas.Width-19,Y(i)),"#14627970");
        }
        foreach(var edge in b.edges){
            int i=edge[0],j=edge[1];
            Point p=SpotAt(i),q=SpotAt(j);var mid=p+(q-p)*.5;
            bool side=GardenPlan.Side(b,i,j),lit=GardenMap.Has(g.Lit,i,j),paid=GardenMap.Has(g.Paid,i,j);
            int at=Array.IndexOf(trail,i);
            bool lead=sky?at>=0&&(at+1<trail.Length&&trail[at+1]==j||at>0&&trail[at-1]==j):
                (directed?.Includes(i,j)==true)||(!interactive&&inspect==null&&chosen>=0&&((i==chosen&&b.nodes[j].current)||(j==chosen&&b.nodes[i].current)))||
                best!=null&&(b.nodes[i].current&&best.First==j||b.nodes[j].current&&best.First==i||best.Follows(i,j));
            // Only confirmed light can be drawn as a solid red road.
            string ink=sky?(lit?"#B42137":"#92446460"):lead?"#B3294E":paid?"#963C55":side?"#4A6968":"#355F60";
            bool preview=plan?.Has(i,j)==true;
            if((lead&&(!sky||lit))||lit)Stroke(p,q,"#DEFFF8D7",8);
            if(preview)Stroke(p,q,"#AAF9F6DA",9);
            Stroke(p,q,ink,lead&&(!sky||lit)?4:lit||paid?3:sky?2.8:2.65,side&&!paid);
            if(preview)Stroke(p,q,"#955400",3.4,true);
            if(sky&&lit&&!preview){
                var pearl=new Border{Width=6,Height=6,Background=C("#FFDE92"),BorderBrush=C(ink),BorderThickness=new Thickness(1.3),IsHitTestVisible=false,
                    RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(45)};
                Put(canvas,pearl,mid.X-3,mid.Y-3);
            }
            if(!sky&&!side){
                var u=q-p;if(u.X<0)u=-u;u.X*=.48;u.Normalize();var left=new Vector(u.Y,-u.X)*5;
                Stroke(mid-u*6+left,mid+u*4,ink,2.5);Stroke(mid-u*6-left,mid+u*4,ink,2.5);
            }
            if(side){
                bool due=targets?.Estimate is {} later&&
                    ((later.Path[later.VerifyAt-1]==i&&later.Path[later.VerifyAt]==j)||(later.Path[later.VerifyAt-1]==j&&later.Path[later.VerifyAt]==i));
                var label=T(paid?"×3":due?"待核":"?",due?13:16,paid?Skin.Deep:due?Amber:Skin.Ghost,true);
                var plaque=Boxed(label,paid?Skin.Tab:Skin.Deep,0,0);plaque.Padding=M(6,0,6,0);
                if(due){plaque.Name="CheckNextPrice";plaque.IsHitTestVisible=false;}
                Put(canvas,plaque,mid.X-(due?19:15),mid.Y-11);
            }
        }
        for(int k=0;k<b.nodes.Count;k++){
            int i=k;var n=b.nodes[i];var p=SpotAt(i);
            bool mark=i==chosen,now=n.current,fog=n.type is "未知" or "未明";
            bool enabled=!sky||i==g.Origin||!g.Weak.Contains(i)&&g.Bright.Contains(i);
            bool suggest=(best?.First==i||directed?.First==i||plan?.First==i)&&(interactive||inspect!=null);
            const string face="#00000000",text="#172B2D";
            string? guess=GardenData.Guess(owner??run,b,i);
            int w=sky?88:176,h=sky?66:strip?34:47;
            void Click(){if(inspect!=null)inspect(i);else if(interactive)SelectGardenNode(mark?-1:i,game);}
            var btn=Named(B("",Click,face,text,h,null,0),GardenData.At(b,i),GardenData.At(b,i)+"    "+(guess??(interactive?GardenPlan.Explain(run,b,i).Why:"")));
            btn.Name="GardenTile"+i;
            btn.Width=w;btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.VerticalContentAlignment=VerticalAlignment.Stretch;
            string name=g.Weak.Contains(i)?"待核":guess==null?n.type:"? "+g.Forecast.First(q=>q.Index==i).Name;
            var inside=GardenSeal(n.type,name,h,sky,strip,mark,suggest,now,g.Weak.Contains(i),fog,enabled);
            if(now){
                var pin=new Border{Height=13,Width=13,Background=C("#FFF5A2"),BorderBrush=C("#422A20"),
                    BorderThickness=new Thickness(1.5),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
                    Margin=M(2),RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(45)};
                inside.Children.Add(pin);
            }
            btn.Content=inside;
            if(!enabled&&!fog&&!mark)btn.Opacity=.87;
            Put(canvas,btn,p.X-w/2,p.Y-h/2);
            if(plan!=null&&Array.IndexOf(plan.Steps,i) is int ordinal&&ordinal>=0){
                bool end=i==chosen;
                var tag=Boxed(Center(end?"揭":(ordinal+1).ToString(),15,"#FFFFED",true),end?"#12554D":"#824200",0,0,null,"#FFF5D4");
                tag.Name="LightStep"+ordinal;tag.Width=24;tag.Height=22;tag.IsHitTestVisible=false;
                Put(canvas,tag,p.X+w/2-17,p.Y-h/2-8);System.Windows.Controls.Panel.SetZIndex(tag,3);
            }
            if(directed!=null&&Array.IndexOf(directed.Nodes,i) is int step&&step>0){
                var number=Boxed(Center(step.ToString(),15,"#FFFCEE",true),"#9E1F3D",0,0,null,"#FFF1D8");
                number.Name="ReachStep"+step;number.Width=25;number.Height=22;number.IsHitTestVisible=false;
                Put(canvas,number,p.X+w/2-15,p.Y-h/2-8);System.Windows.Controls.Panel.SetZIndex(number,3);
            }
            if(stops!=null&&sky&&n.type is "故肆" or "易与"){
                var badge=new Border{Name="PurchasePin"+i,Background=C(Skin.Second),
                    BorderBrush=C(Skin.Deep),BorderThickness=M(1.5),Width=29,Height=25,
                    IsHitTestVisible=false,Visibility=Visibility.Collapsed};
                Put(canvas,badge,p.X+w/2-22,p.Y-h/2-8);
                System.Windows.Controls.Panel.SetZIndex(badge,2);stops[i]=badge;
            }
        }
        var bg=new Grid{ClipToBounds=true,Background=Skin.Art(),Margin=M(0,8,0,4)};
        bg.Children.Add(new GardenPaper(sky));
        bg.Children.Add(new GardenViewport(canvas,sky));return bg;
    }
    FrameworkElement GardenBackdrop(){
        var bg=new Grid{Width=1600,Height=900,Background=Skin.Art(),IsHitTestVisible=false};
        bg.Children.Add(new Border{Background=C("#8507181C")});
        if(GardenBoard() is {} b){
            var map=GardenChart(b,false,false);
            bg.Children.Add(new Border{Child=map,Margin=M(188,85,168,53),Opacity=.96});
        }else{
            var title=V(Center("岁的界园志异",50,Skin.Banner,true),Gap(12),Center("浮栏预览    /    尚未读取本局地图",18,Skin.Light));
            title.VerticalAlignment=VerticalAlignment.Center;bg.Children.Add(title);
        }
        return bg;
    }
    void GardenShortcuts(Canvas canvas,Board? map){
        if(previewHud)Put(canvas,GardenBackdrop(),0,0);
        var list=V();
        void One(string name,string icon,int i){
            var x=ThemedShortcut(I(icon,17,Skin.Light),name,()=>GardenGo(true,i),i==0);list.Children.Add(x);
        }
        One("路线","\uE8B2",0);One("筹谋","\uE7C1",1);One("队伍","\uE716",4);One("抓位","\uE8FA",2);One("打法","\uE8B3",3);
        int y=new[]{270,172,475,538}.OrderBy(k=>map?.nodes.Count(n=>n.x<.145&&n.y*900>k-48&&n.y*900<k+240)??0).First();
        Put(canvas,list,17,y);
    }
    void HoverGarden(Board b,double x,double y,Canvas layer){
        long now=Environment.TickCount64;
        int idx=b.nodes.FindIndex(n=>Math.Pow(x-1600*n.x,2)+Math.Pow(y-900*n.y,2)<41*41);
        if(idx<0){if(now>hideAfter){lastPoint=-1;layer.Children.Clear();}return;}
        hideAfter=now+250;if(lastPoint==idx)return;lastPoint=idx;layer.Children.Clear();
        var n=b.nodes[idx];string title=GardenData.At(b,idx);
        var body=V(T(title,16,GardenColor(n.type),true));
        if(GardenData.Guess(run,b,idx) is {} guess)body.Children.Add(WrapText(guess+"  ·  未揭晓",13,Amber,M(0,5)));
        body.Children.Add(WrapText(GardenPlan.Explain(run,b,idx).Why,14,Ink,M(0,5)));
        if(b.floor>8){
            if(GardenLight.Find(run,b,idx).Lines.FirstOrDefault() is {} candle)
                body.Children.Add(WrapText(candle.Brief(b)+" 每格一次通过才成立。",13,Skin.Accent,M(0,5)));
            body.Children.Add(WrapText("烛火 "+Num(GardenData.Candle(run,b))+"  ·  伺烛客 "+GardenPlan.Active(run,true).Length,13,Skin.Second,M(0,5)));
        }
        else if(b.Here!=null&&n!=b.Here){
            var menu=GardenReach.Find(run,b,idx);
            var pick=menu.At(RouteIndex(b,idx,menu));
            if(menu.Estimate is {} later)body.Children.Add(GardenEstimate(b,later));
            else body.Children.Add(WrapText(pick==null?menu.Why:pick.Codes(b)+"  ·  "+pick.Cost(run),13,pick==null?Amber:Skin.Second,M(0,5)));
        }
        var card=GardenFrame(body,14,Skin.Overlay);card.Width=294;card.IsHitTestVisible=false;
        FloatAt(layer,card,new Point(n.x*1600,n.y*900),1600,835);
    }
}

