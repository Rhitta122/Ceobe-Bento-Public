using System.Windows.Automation;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    // All seals are local vectors. Resources never change their values or
    // meaning when a colour scheme changes.
    static readonly Dictionary<string,Geometry> seals=new();
    static FrameworkElement ResourceSeal(string name,string ink,double size=18){
        if(!seals.TryGetValue(name,out var figure)){
            string outline=name switch{
                "目标生命值"=>"M1,11L11,1L21,11L11,21Z M6,11H16M11,6V16",
                "护盾"=>"M11,1L20,5V12L17,17L11,21L5,17L2,12V5Z M11,5V17L16,12V8Z",
                "指挥等级"=>"M2,9L11,3L20,9 M2,15L11,9L20,15M2,21L11,15L20,21",
                "希望"=>"M11,0L13,8L21,11L13,14L11,22L9,14L1,11L9,8Z M2,3L6,6 M16,16L20,19",
                "源石锭"=>"M1,14L6,6L17,3L21,8L15,17L4,20Z M1,14L14,11L20,6 M14,11L15,17",
                "钥匙"=>"M8,13A6,6 0 1,1 11,16L5,22L0,17L3,14L5,16Z M12,7L15,4L18,7L15,10Z",
                "抗干扰指数"=>"M1,11A10,10 0 0,1 20,7 M21,11A10,10 0 0,1 2,15 M5,11A6,6 0 1,0 17,11 M11,1V11L15,7 M9,11H13",
                "坍缩值"=>"M1,20L11,2L21,20Z M6,13H16L11,20Z M11,2V13",
                "构想"=>"M1,18Q2,6 11,6L21,6 M4,21Q5,10 11,10L19,10 M9,21Q9,14 14,14H18 M15,1L21,6L18,14",
                "票券"=>"M1,5H21V9A2,2 0 0,0 21,13V17H1V13A2,2 0 0,0 1,9Z M8,5V8M8,10V12M8,14V17",
                "烛火"=>"M11,1Q3,10 11,11Q18,10 11,1Z M7,13H15V20H7Z M4,21H18",
                "负荷"=>"M7,6A4,4 0 1,1 15,6Z M5,7H17L21,20H1Z M11,10V17 M8,14L11,17L14,14",
                _=>"M10,1H18L13,9H20L6,22L9,13H2Z"
            };
            figure=Geometry.Parse(outline);figure.Freeze();seals[name]=figure;
        }
        return new System.Windows.Shapes.Path{Data=figure,Stroke=C(ink),StrokeThickness=1.4,
            StrokeLineJoin=PenLineJoin.Round,Width=size,Height=size,Stretch=Stretch.Uniform,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    }
    FrameworkElement ResourceField(string label,string value,string tint,bool imageReading,bool compact,string mode=""){
        bool major=label==Skin.KeyResource||label=="抗干扰指数";
        string caption=imageReading?"抗干扰·图":label=="抗干扰指数"?"抗干扰":label=="目标生命值"?"生命值":label;
        string fg=value=="—"?Muted:tint;
        if(!imageReading&&mode.Length>0)caption+="·"+mode;
        if(mode=="待核")fg=Sub;
        double width=label=="指挥等级"?108:label.Length>=3||major?99:84;
        var number=Latin(value,compact?16:18,fg);
        var title=new Viewbox{Child=T(caption,11,major?Ink:Sub,false),Height=15,
            HorizontalAlignment=HorizontalAlignment.Left,StretchDirection=StretchDirection.DownOnly};
        var text=V(title,
            new Viewbox{Child=number,Height=compact?17:19,StretchDirection=StretchDirection.DownOnly,
                HorizontalAlignment=HorizontalAlignment.Left});
        text.VerticalAlignment=VerticalAlignment.Center;
        var icon=MarginOf(ResourceSeal(label,fg,major?20:16),M(0,0,6));
        var cell=Boxed(StyleKit.Left(icon,text),major?Skin.Active:Skin.Header,0,0,M(2));
        cell.Padding=M(5,1,2,0);cell.Height=compact?37:40;cell.Width=width-(compact?5:0);
        cell.Background=ExpeditionSkin.Gradient(major?Skin.Active:Skin.Canvas,Skin.Deep,70);
        cell.BorderThickness=major?M(0,1,0,1):M(0,0,1,0);
        cell.BorderBrush=C(ExpeditionSkin.Alpha(major?tint:Alloy,major?"9E":"4C"));
        cell.ToolTip=mode=="待核"?"上次读数 "+value+"，等待画面复核，暂不用于推荐。":
            mode=="图"&&!imageReading?"游戏画面连续两次一致，未写入手记。":
            mode=="手"?"沿用本局手记。清空手填值可恢复自动读取。":imageReading?"本图两帧读数，手记保留 "+Stock(label):label+"  "+value;
        AutomationProperties.SetName(cell,label+" "+value+(imageReading?" 图示":""));return cell;
    }

    static string MindInk(Mind value)=>value.Status switch{"清晰"=>Mint,"混乱"=>Amber,"阻滞"=>Red,_=>Sub};
    FrameworkElement MindBar(Mind value){
        string a=value.Ideas?.ToString()??"—";
        string b=(value.Weight?.ToString()??"—")+"/"+(value.Capacity?.ToString()??"—");
        string ink=MindInk(value);
        var idea=H(ResourceSeal("构想",Skin.Second,16),T("构想",12,Sub,false,M(5)),T(a,15,Skin.Second,true,M(5)));
        var load=H(T("负荷",12,Sub),T(b,14,Ink,true,M(5)),T(value.Status,12,ink,true,M(9)));
        var group=H(idea,new Border{Width=1,Height=15,Background=C(Line),Margin=M(10,0,10)},load);
        var outer=Boxed(group,Skin.Header,0,0);
        outer.Padding=M(8,1,8,1);outer.Height=30;outer.BorderBrush=C(ink);outer.BorderThickness=M(0,0,0,2);
        AutomationProperties.SetName(outer,"思维负荷 "+value.Label);outer.ToolTip=value.Label;
        return outer;
    }
}
