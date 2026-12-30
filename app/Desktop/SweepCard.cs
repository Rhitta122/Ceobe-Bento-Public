using System.Windows.Shapes;
using System.Windows.Media.Animation;
using System.Windows.Automation;
using ShapePath=System.Windows.Shapes.Path;
namespace Tide;

public sealed partial class Shell {
    // The miniature has a column per observed column. There is no denominator
    // for a partially visible floor, so there is no simulated progress bar.
    Canvas SweepSketch(Board? b,bool hand,bool animate,string tone,int[] focus){
        var g=new Canvas{Width=124,Height=54,ClipToBounds=true,IsHitTestVisible=false};
        void Path(string data,string ink,double w=1.4){
            g.Children.Add(new ShapePath{Data=Geometry.Parse(data),Stroke=C(ink),StrokeThickness=w,
                StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        }
        Path("M1,10V1H10 M114,1H123V10 M1,44V53H10 M114,53H123V44",ExpeditionSkin.Alpha(tone,"95"),1);
        if(hand){
            Path("M16,19 H108 M23,13 L16,19 23,25 M101,13 L108,19 101,25",tone,1.7);
            for(int i=27;i<=97;i+=7)Path($"M{i},33 v3",Skin.Stroke,1);
            var finger=new ShapePath{Data=Geometry.Parse("M9,24 L3,16 Q2,12 6,13 L9,16 V3 A2.5,2.5 0 0 1 14,3 V10 Q17,8 19,11 Q22,10 23,13 Q28,12 27,17 L25,27 H11 Z"),
                Fill=C(Skin.Deep),Stroke=C(Skin.Light),StrokeThickness=1.75,StrokeLineJoin=PenLineJoin.Round};
            V2.Put(g,finger,50,17);
            if(animate&&Transit.Animate){
                var move=new TranslateTransform();finger.RenderTransform=move;
                move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(28,-28,TimeSpan.FromMilliseconds(1240)){
                    AutoReverse=true,RepeatBehavior=new RepeatBehavior(3),FillBehavior=FillBehavior.Stop,
                    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}});
            }
        }else if(b!=null&&b.nodes.Count>0){
            int a=b.nodes.Min(p=>p.col),z=b.nodes.Max(p=>p.col);
            double Y(Spot n)=>Catalog.Sami?n.y:n.row;
            double t=b.nodes.Min(Y),d=b.nodes.Max(Y);
            var points=b.nodes.Select(p=>new Point(a==z?62:11+102d*(p.col-a)/(z-a),
                d==t?27:9+36*(Y(p)-t)/(d-t))).ToArray();
            bool dense=points.Length>30;
            foreach(var link in b.edges){
                Point l=points[link[0]],r=points[link[1]];
                var line=new LineGeometry(l,r);
                g.Children.Add(new ShapePath{Data=line,Stroke=C(ExpeditionSkin.Alpha(tone,"AD")),StrokeThickness=dense?.85:1.35});
            }
            for(int i=0;i<points.Length;i++){
                var point=points[i];double size=dense?3.4:5.4;
                var dot=new Rectangle{Width=size,Height=size,RenderTransformOrigin=new Point(.5,.5),
                    RenderTransform=new RotateTransform(45),Fill=C(b.nodes[i].type.StartsWith("未知")?Skin.Deep:tone),
                    Stroke=C(Skin.Light),StrokeThickness=.8};
                V2.Put(g,dot,point.X-size/2,point.Y-size/2);
                if(focus.Contains(i)){
                    // Keep the two outlines apart even in a dense view. Never draw a speculative connector.
                    var ring=new Ellipse{Width=7.5,Height=7.5,Stroke=C("#FFD189"),StrokeThickness=1.25,
                        Tag="sweep-recheck",IsHitTestVisible=false,UseLayoutRounding=false,SnapsToDevicePixels=false};
                    V2.Put(g,ring,point.X-3.75,point.Y-3.75);
                }
            }
            if(animate&&Transit.Animate){
                var beam=new Rectangle{Width=16,Height=48,
                    Fill=new LinearGradientBrush(Colors.Transparent,C(ExpeditionSkin.Alpha(tone,"87")).Color,0d),
                    RenderTransform=new TranslateTransform()};
                V2.Put(g,beam,-16,3);
                beam.RenderTransform.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,144,TimeSpan.FromMilliseconds(1200)){
                    RepeatBehavior=new RepeatBehavior(2),FillBehavior=FillBehavior.Stop});
            }
        }
        return g;
    }

    static bool GuideControls(SweepPhase phase,bool dock)=>dock&&phase is SweepPhase.Intro or SweepPhase.Joined or SweepPhase.Visible or SweepPhase.Quiet;
    FrameworkElement SweepCard(SweepGuide.Picture view,bool dock,bool animate=true){
        var phase=view.Phase;
        var b=view.Map;
        bool intro=phase==SweepPhase.Intro,small=phase==SweepPhase.Quiet;
        bool alert=view.RoadsPending||phase is SweepPhase.Slow or SweepPhase.Gap or SweepPhase.Covered;
        bool buttons=GuideControls(phase,dock);
        string tone=alert?"#FFCD89":Catalog.Topic=="blackflow"?Skin.Second:Skin.Accent;
        int width=small?222:408,height=small?32:buttons?119:83;
        var box=new Canvas{Width=width,Height=height,ClipToBounds=true,UseLayoutRounding=true};
        string face=$"M0,0 H{width} V{height-12} L{width-12},{height} H0 Z";
        box.Clip=Geometry.Parse(face);
        box.Background=new LinearGradientBrush(C(ExpeditionSkin.Alpha(Skin.Deep,"FB")).Color,C(ExpeditionSkin.Alpha(Skin.Canvas,"F4")).Color,4);
        V2.Put(box,new Border{Background=C(tone),Width=3,Height=height},0,0);
        V2.Put(box,new Border{Background=C(ExpeditionSkin.Alpha(tone,"60")),Width=width,Height=1},0,0);
        void Label(string label,double x,double y,double size,string color,bool bold=false){
            V2.Put(box,T(label,size,color,bold),x,y);
        }
        if(small){
            V2.Put(box,Skin.Emblem(19,tone),12,6);
            Label(view.RoadsPending?"待补读":view.Complete?"整层已确认":view.Merged?"已合图":"已记录",35,6,13,tone,true);
            if(b!=null)Label(b.nodes.Count+" 节点",105,7,12,Skin.Dim);
            if(dock){
                var key=B(view.Merged?"合图 ›":"回看 ›",()=>OpenSweep(false),Skin.Tile,Skin.Light,26,null,3);
                key.Width=53;key.Focusable=false;
                AutomationProperties.SetName(key,view.Merged?"查看合图":"地图回看");
                V2.Put(box,key,158,3);
            }
            return box;
        }
        // A cut edge and the expedition's own seal tie the prompt to the game bar.
        var seal=Skin.Emblem(103,tone);seal.Opacity=.068;V2.Put(box,seal,-16,-15);
        V2.Put(box,Skin.Emblem(23,tone),16,13);
        string title=phase switch {
            SweepPhase.Intro=>"整层地图扫描",SweepPhase.Drawing=>"正在绘制地图",
            SweepPhase.Slow=>"暂时没跟上",SweepPhase.Gap=>"路线还没接上",SweepPhase.Covered=>"地图被遮挡",
            _ when view.RoadsPending=>"主区连线待核",
            _=>view.Complete?"已确认整层地图":view.Merged?"已拼接可见区域":"已记录可见区域"
        };
        Label(title,45,11,18,tone,true);
        Label(Skin.Name,196,15,12,Skin.Dim);
        var focus=view.RoadsPending&&!view.Merged?AtlasSweep.RecheckPoints(b):Array.Empty<int>();
        var hint=phase switch {
            SweepPhase.Intro=>"缓慢拖动地图，看到右端后稍停",
            SweepPhase.Slow=>"请放慢一点，在原处稍停",
            SweepPhase.Gap=>"往回拖一点，露出上一列节点",
            SweepPhase.Covered=>"收起遮挡地图的面板，稍停一下",
            _ when focus.Length==2=>"让圈出的两点同时入画，稍停一下",
            _ when view.RoadsPending=>"慢慢回拖，让缺口两侧同时入画",
            _ when b==null=>"保持慢拖，等待路线确认",
            _=>$"{b.nodes.Count} 个节点   ·   {b.edges.Count} 条连线"
        };
        Label(hint,16,41,15,Skin.Light,true);
        bool drawing=phase==SweepPhase.Drawing;
        Label(intro?(dock?"小刻会自动拼图，无需点按钮":$"自动拼图  ·  按 {hotkey} 展开提示"):focus.Length==2?"圆圈只标位置，连线还没看清":view.RoadsPending?"已看清的部分可在地图回看中查看":alert?"已记录的部分会保留":
            drawing?"只统计已确认的节点和连线":!dock?$"按 {hotkey} 展开查看":view.Complete?"已核对地图结构":"仅显示已看过的部分",16,63,12,Skin.Dim);
        V2.Put(box,SweepSketch(b,intro,animate&&(intro||drawing),tone,focus),266,14);
        if(buttons){
            Button KeyAt(string name,int x,int w,bool primary,Action callback){
                var button=B(name,callback,primary?tone:Skin.Tile,primary?Skin.InkOnAccent:Skin.Light,27,null,5);
                button.Width=w;button.Focusable=false;AutomationProperties.SetName(button,name);
                return V2.Put(box,button,x,85);
            }
            if(intro){
                KeyAt("知道了",16,100,true,()=>DismissGuide(false));
                KeyAt("不再提示",123,100,false,()=>DismissGuide(true)).ToolTip="本主题不再显示首次教学，仍会自动拼图";
            }else{
                KeyAt(view.Merged?"查看合图":"地图回看",16,104,true,()=>OpenSweep(false));
                if(view.Merged)KeyAt("查路线",127,88,false,()=>OpenSweep(true));
                if(view.CanAdvise)KeyAt("推荐路线",view.Merged?222:127,104,false,OpenSweepAdvice).ToolTip="用本局参谋比较当前地图的可走路线";
            }
        }
        if(animate)Transit.Enter(box,true,-6,176);
        return box;
    }
}
