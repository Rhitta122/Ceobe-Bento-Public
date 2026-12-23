using System.Windows.Automation;
using PathShape=System.Windows.Shapes.Path;
namespace Tide;

public sealed partial class Shell{
    static readonly string[] SectionMarks={"MAP","STAGE","RELICS","NOTES","RECORDS","SYSTEM"};
    static readonly string[] FieldIcons={
        "M1 4 L9 1 17 4 25 1 25 21 17 24 9 21 1 24Z M9 1 V21 M17 4 V24 M4 12 L7 10 M12 10 L14 12 M20 13 L22 11",
        "M1 2 L7 4 19 17 16 20 3 8Z M14 22 L21 15 M19 20 L23 24 M23 2 L17 4 13 9 M21 8 L17 12 M8 15 L2 22 M5 16 L10 21",
        "M2 8 L7 3 19 3 24 8 V22 H2Z M2 9 H24 M9 3 L7 9 V22 M17 3 L19 9 V22 M13 10 V15",
        "M4 1 H22 V23 H4Z M8 1 V23 M1 5 H6 M1 12 H6 M1 19 H6 M12 7 H19 M12 11 H18 M12 15 H17",
        "M1 1 V23 H25 M6 20 V13 H9 V20 M13 20 V7 H16 V20 M20 20 V2 H23 V20",
        "M2 5 H8 M13 5 H24 M2 12 H14 M19 12 H24 M2 19 H6 M11 19 H24 M8 2 H13 V8 H8Z M14 9 H19 V15 H14Z M6 16 H11 V22 H6Z"
    };
    static TextBlock Latin(string name,double size,string color,bool bold=true){
        var t=T(name,size,color,bold);
        t.FontFamily=new FontFamily("Bahnschrift SemiCondensed, Bahnschrift, Segoe UI");
        return t;
    }
    static FrameworkElement FieldTitle(string title,string english){
        var bar=MarginOf(ExpeditionSkin.Now.Emblem(22),M(0,2,9,1));
        return H(bar,T(title,17,Ink,true),MarginOf(Latin(english,11,"#A2C2C9"),M(9,5)));
    }
    static FrameworkElement FieldIcon(int i,double size,string color){
        return new PathShape{Data=Geometry.Parse(FieldIcons[i]),Width=size,Height=size,Stretch=Stretch.Uniform,
            Stroke=C(color),StrokeThickness=1.65,StrokeLineJoin=PenLineJoin.Miter,VerticalAlignment=VerticalAlignment.Center};
    }
    static Brush FieldBackground()=>ExpeditionSkin.Now.Art();
    int priorRail=-1;
    TranslateTransform? railTracker;
    Button? selectedRail;
    static double RailWidth(int i)=>i==4?106:i==3?94:85;
    Button SectionTab(int i){
        bool selected=!previewHud&&i==currentPage;
        string color=selected?Skin.Banner:Skin.Dim;
        Button? prior=null;
        var b=B("",()=>{
            bool restore=prior?.IsKeyboardFocusWithin==true&&IsActive&&!testing;
            if(i==3)noteKey=Scene();
            Nav(i);
            if(restore&&selectedRail!=null)selectedRail.Focus();
        },selected?Skin.Canvas:"Transparent",color,50,null,0);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Margin=M(0,0,2);b.Width=RailWidth(i);prior=b;if(selected)selectedRail=b;
        AutomationProperties.SetName(b,titles[i]);
        var canvas=new Grid{ClipToBounds=true,Height=50};
        if(selected){
            canvas.Background=ExpeditionSkin.Gradient(ExpeditionSkin.Alpha(Skin.Accent,"39"),ExpeditionSkin.Alpha(Skin.Accent,"04"),90);
            canvas.Children.Add(new Border{BorderBrush=C(ExpeditionSkin.Alpha(Skin.Accent,"2A")),BorderThickness=M(1,0,1,0)});
        }else canvas.Children.Add(new Border{BorderThickness=M(0,0,1),Margin=M(0,12,0,12),BorderBrush=C(ExpeditionSkin.Alpha(Skin.Dim,"36"))});
        var text=V(T(titles[i],13.5,color,true),Latin(SectionMarks[i],10.5,selected?Skin.Accent:Skin.Ghost,false));
        var inner=H(MarginOf(FieldIcon(i,19,selected?Skin.Accent:Alloy),M(0,0,6)),text);
        inner.VerticalAlignment=VerticalAlignment.Center;inner.HorizontalAlignment=HorizontalAlignment.Center;canvas.Children.Add(inner);b.Content=canvas;
        return b;
    }
    void DrawFieldBar(){
        selectedRail=null;
        rail.Visibility=(OnHome||currentPage==BentoIndex)&&!previewHud?Visibility.Collapsed:Visibility.Visible;
        if(rail.Visibility==Visibility.Collapsed){rail.Child=null;priorRail=-1;railTracker=null;return;}
        var row=H();for(int i=0;i<titles.Length;i++)row.Children.Add(SectionTab(i));
        var nav=new Grid{ClipToBounds=true};nav.Children.Add(row);
        if(!previewHud&&currentPage>=0&&currentPage<titles.Length){
            static double Start(int k)=>Enumerable.Range(0,k).Sum(j=>RailWidth(j)+2);
            var marker=Slab(RailWidth(currentPage),2,Skin.Accent);
            marker.Name="SelectedSectionRule";
            marker.IsHitTestVisible=false;
            marker.HorizontalAlignment=HorizontalAlignment.Left;marker.VerticalAlignment=VerticalAlignment.Top;
            marker.Margin=M(Start(currentPage));nav.Children.Add(marker);
            // Carry over the on-screen position, even if a previous transition is unfinished.
            var delta=priorRail>=0?Start(priorRail)+(railTracker?.X??0)-Start(currentPage):0;
            railTracker=null;
            if(!testing&&Transit.Animate&&Math.Abs(delta)>.1){
                marker.RenderTransform=railTracker=new TranslateTransform();
                int span=146+(int)Math.Min(66,Math.Abs(delta)*.18);
                Transit.From(railTracker,TranslateTransform.XProperty,delta,0,span);
                // Visually bridge the previous and current tabs. This is a paint-only
                // tail; the target itself and the keyboard focus never move.
                var trail=new Border{Background=C(Skin.Tab),Opacity=.46,IsHitTestVisible=false};
                var length=new ScaleTransform(1,1,delta<0?RailWidth(currentPage):0,0);
                trail.RenderTransform=length;
                marker.Child=trail;
                Transit.From(length,ScaleTransform.ScaleXProperty,1+Math.Min(.84,Math.Abs(delta)/375),1,span+25);
                Transit.From(trail,UIElement.OpacityProperty,.62,.46,span);
            }
            priorRail=currentPage;
        }else{priorRail=-1;railTracker=null;}
        var actions=H();actions.VerticalAlignment=VerticalAlignment.Center;
        void ActionKey(string label,Action cb,string tip,bool active=false){
            var b=B(label,cb,active?Skin.Tab:Skin.Tile,active?Skin.InkOnAccent:Ink,35,null,8);b.ToolTip=tip;b.Margin=M(4);
            Inlay(b,active);
            if(!active){
                b.BorderThickness=M(1,0,0,0);b.Background=Brushes.Transparent;
                b.BorderBrush=C(ExpeditionSkin.Alpha(Alloy,"4C"));
            }
            actions.Children.Add(b);
        }
        ActionKey(previewHud?"退出预览":"预览 Tab",Demo,"在本窗口试用快捷栏和浮窗");
        ActionKey("新一局",NewRun,"保存当前探索，开始新一局");ActionKey("撤销",Undo,"撤销最近一次数据变动");
        ActionKey("导入截图",Import,"也可以拖入游戏截图");ActionKey("读取窗口",()=>_=Capture(true),"F5 主动读取",true);
        rail.Child=Pair(nav,actions);rail.Padding=M(12,0,14);rail.Background=ExpeditionSkin.Gradient(Skin.Deep,Skin.Header,90);rail.BorderBrush=C(ExpeditionSkin.Alpha(Skin.Second,"48"));rail.BorderThickness=M(0,1);
    }
}
