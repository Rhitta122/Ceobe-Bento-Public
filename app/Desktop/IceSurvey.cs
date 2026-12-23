using System.Globalization;

namespace Tide;
public sealed partial class IceBoard
{
    static void SurveyFrame(DrawingContext dc,double w,double h){
        if(w<150||h<90)return;
        var frost=new LinearGradientBrush(C("#4B123049").Color,C("#550B3041").Color,90);
        frost.GradientStops.Add(new(C("#141C5670").Color,.52));
        dc.DrawRectangle(frost,null,new Rect(0,0,w,h));
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){
            var p=new Point(i<0?9:w-9,j<0?9:h-9);
            var v=new Vector(-i,0);var u=new Vector(0,-j);
            dc.DrawLine(new(C("#E2EFFFFF"),1.3),p,p+v*26);dc.DrawLine(new(C("#C0E0FFFF"),1.25),p,p+u*18);
            dc.DrawLine(new(C("#A0E0FFFF"),1.3),p+v*31,p+v*35);
        }
        var ticks=new Pen(C("#78DBF6FE"),1);
        int count=(int)(w*.42/9);
        for(int j=-count;j<=count;j++){
            double x=w/2+j*9;
            int notch=j%5==0?8:3;
            dc.DrawLine(ticks,new Point(x,0),new Point(x,notch));
            dc.DrawLine(ticks,new Point(x,h),new Point(x,h-notch));
        }
        if(!SystemParameters.HighContrast){
            var p=new Point(w*.79,h*.48);
            double rr=Math.Min(h*.4,w*.26);
            for(int i=0;i<3;i++)dc.DrawEllipse(null,new Pen(C("#29E8F7FF"),.7),p,rr-i*3,rr-i*3);
            foreach(int j in new[]{-1,1}){
                dc.DrawLine(new(C("#22FFFFFF"),1),p+new Vector(-rr*.87,j*rr*.87),p+new Vector(rr*.87,-j*rr*.87));
            }
        }
    }
    static void LockLines(DrawingContext dc,Rect box,string ink,bool active){
        dc.DrawRectangle(null,new Pen(C("#9309222F"),active?3:1.4),box);
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){
            var p=new Point(i<0?box.Left:box.Right,j<0?box.Top:box.Bottom);
            var v=new Vector(-i,0);var u=new Vector(0,-j);
            var pen=new Pen(C(ink),active?2.6:1.7);
            dc.DrawLine(pen,p,p+v*11);dc.DrawLine(pen,p,p+u*Math.Min(7,box.Height*.4));
        }
    }

    static void Pin(DrawingContext dc,Rect plate,string caption,string ink,double dpi,bool above,double width,double height){
        var text=new FormattedText(caption,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            CN,Math.Clamp(plate.Height*.32,10,13),C("#081D28"),dpi);
        double w=text.Width+18,h=text.Height+3;
        double x=Math.Clamp(plate.Left-2,1,Math.Max(1,width-w-2));
        double y=above?plate.Top-h-4:plate.Bottom+3;
        if(y<1||y+h>height-2)return;
        dc.DrawGeometry(C(ink),new Pen(C("#BF162C3C"),1),AtlasPlate.Polygon(
            new(x,y),new(x+w,y),new(x+w-7,y+h),new(x,y+h)));
        dc.DrawText(text,new Point(x+5,y+1));
    }
}

public sealed partial class Shell
{
    UIElement SurveyDirection(string direction,string destination,SamiRoute.Path route,int? budget){
        var row=Pair(T(direction,12,Skin.InkOnAccent,true),T(route.Uncertain==0?"可见路线":route.Uncertain+" 处待核",11,Skin.InkOnAccent,true));
        var top=Boxed(row,"#FFDB79",0);top.Padding=M(9,4,9,4);
        top.Background=ExpeditionSkin.Gradient("#FFDE95","#FFF0C8",8);
        var name=AtlasText(destination,18,Skin.Light,true);
        var costs=V(AtlasText(route.Bill(budget),13,Skin.Accent,true));
        var data=V(name,Gap(3),costs);
        data.Margin=M(10,6,8,8);
        var result=Boxed(V(top,data),Skin.Deep,0,0,M(0,7,0,4));
        result.BorderThickness=M(1,0,1,1);result.BorderBrush=C("#796B6E5B");return result;
    }
    Border IceEvidence(MemoryHint hint,string code,bool dense){
        bool recall=hint.Recall!="";
        var shade=recall?Skin.Accent:Amber;
        string source=recall?"本层记忆":hint.Trace!=""?"相似位置":hint.Lead!=""?"节点推测":hint.Film!=""?"录像线索":"地图线索";
        var body=V(Pair(T(source,12,shade,true),T(code,12,Skin.Ghost,true)),Gap(4),
            AtlasText(hint.Summary,dense?15:17,Skin.Light,true));
        if(hint.Total>0||recall||hint.Line!=""){
            body.Children.Add(Gap(4));body.Children.Add(AtlasText(hint.Detail,12,Skin.Dim));
        }else body.Children.Add(AtlasText("还没有足够的线索，等本局揭晓。",12,Skin.Dim));
        var box=Boxed(body,Skin.Canvas,0,10,M(0,6));
        box.BorderBrush=C(shade);box.BorderThickness=M(2);
        return box;
    }
}
