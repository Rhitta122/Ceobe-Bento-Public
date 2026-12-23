using System.Windows.Media.Effects;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
namespace Tide;
public static class V2{
    public const string Coal="#ED0E161B",Fog="#28343C",Paper="#19232A",Snow="#F7F8FA",Gray="#C8D5DA",Leaf="#62E6D8";
    static readonly Dictionary<string,BitmapSource?> cache=new();
    public static BitmapSource? ImageFor(string name){
        if(Catalog.Sami&&name.StartsWith("icons/")&&File.Exists(System.IO.Path.Combine(Catalog.Base,"data","sami",name+".png")))name="sami/"+name;
        if(cache.TryGetValue(name,out var existing))return existing;
        if(name.Contains("..")||name.Contains(':'))return null;
        try{
            var path=System.IO.Path.Combine(Catalog.Base,"data",name+".png");
            if(!File.Exists(path)){
                if(!Catalog.Sami||name!="icons/"+IceIntel.Captain)return cache[name]=null;
                // Neutral rank insignia for the elite replacement missing from the local archive.
                var rank=new DrawingVisual();
                using(var d=rank.RenderOpen()){
                    d.DrawRectangle(C("#32242A"),null,new Rect(0,0,80,80));
                    d.DrawGeometry(C("#F9A065"),null,Geometry.Parse("M10,30 L40,10 L70,30 V42 L40,23 L10,42Z M10,52 L40,32 L70,52 V64 L40,45 L10,64Z"));
                }
                var icon=new RenderTargetBitmap(80,80,96,96,PixelFormats.Pbgra32);
                icon.Render(rank);icon.Freeze();return cache[name]=icon;
            }
            var img=new BitmapImage();img.BeginInit();img.StreamSource=new MemoryStream(File.ReadAllBytes(path));img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=128;img.EndInit();img.Freeze();
            return cache[name]=img;
        }catch{return cache[name]=null;}
    }
    public static FrameworkElement Picture(string id,string label,double size){
        var img=ImageFor("icons/"+id);
        if(img!=null){
            var pic=new Image{Source=img,Stretch=Stretch.Uniform,Width=size,Height=size,ToolTip=label};
            RenderOptions.SetBitmapScalingMode(pic,BitmapScalingMode.HighQuality);return pic;
        }
        var item=T(string.IsNullOrEmpty(label)?"?":label.Trim('“','”','《','》').FirstOrDefault().ToString(),Math.Min(size*.47,20),Snow,true);item.HorizontalAlignment=HorizontalAlignment.Center;
        var badge=Boxed(item,"#444950",size*.19);badge.ToolTip=label;badge.Width=badge.Height=size;return badge;
    }
    static readonly Dictionary<string,string> kinds = new(){
        ["作战"]="battle_normal",["紧急作战"]="battle_elite",["险路恶敌"]="battle_mid_boss_shsgzd",["得偿所愿"]="wish",["“居民”据点"]="battle_savage",["据点"]="battle_savage",["狭路相逢"]="duel",["曲折密道"]="door",["应急助力"]="employ",["先行一步"]="expedition",["未知的凶戾"]="hide_battle",["未知的诡秘"]="hide_invisible",["不期而遇"]="incident",["羽瞰点"]="light",["误入奇境"]="portal",["安全的角落"]="rest",["失与得"]="sacrifice",["秘境行商"]="scrap_shop",["诡意行商"]="shop",["终点"]="final",["险路尽头"]="final",["险路小径"]="evacuate",["起点"]="current_marker",["命运所指"]="final",["线人"]="informant",["空节点"]="empty"
    };
    public static BitmapSource? NodeBitmap(string label)=>kinds.TryGetValue(label,out var id)?ImageFor("nodes/"+id):null;
    public static FrameworkElement Node(string label,double size){
        var g=new Grid{Width=size,Height=size,ToolTip=label};
        if(NodeBitmap(label) is BitmapSource source){
            var face=new ImageBrush(source){Stretch=Stretch.UniformToFill};g.Children.Add(new Ellipse{Fill=face,Width=size,Height=size});
        }else{var t=T(label.Length==0?"?":label[0].ToString(),size*.5,Leaf,true);t.HorizontalAlignment=HorizontalAlignment.Center;g.Children.Add(t);}
        return g;
    }
    public static Button Pill(string s,Action click,bool active=false,bool dark=false,int h=28,int pad=11){
        var b=B(s,click,active?(dark?Mint:Ink):(dark?Fog:Lift),active?Bg:(dark?Gray:Ink),h,null,pad);
        if(active){b.BorderBrush=C(dark?ExpeditionSkin.Now.Tab:Mint);b.BorderThickness=M(0,0,0,2);}
        b.Margin=M(0,0,5);b.Focusable=false;return b;
    }
    public static Button Flat(UIElement value,Action click,string label="",string fill="Transparent",int pad=1){
        var b=B("",click,fill,Ink,28,null,pad);b.Content=value;b.Height=double.NaN;b.Padding=new Thickness(pad);b.Tag=new CornerRadius(6);b.Focusable=false;
        if(label.Length>0){b.ToolTip=label;System.Windows.Automation.AutomationProperties.SetName(b,label);}return b;
    }
    public static TNode Put<TNode>(Canvas can,TNode el,double x,double y) where TNode:FrameworkElement{Canvas.SetLeft(el,x);Canvas.SetTop(el,y);can.Children.Add(el);return el;}
    public static TextBlock Center(string text,double size,string color,bool bold=false){var t=T(text,size,color,bold);t.HorizontalAlignment=HorizontalAlignment.Center;t.TextAlignment=TextAlignment.Center;return t;}
    public static DropShadowEffect Shade(double blur=18,double depth=5,double opacity=.25)=>new(){BlurRadius=blur,ShadowDepth=depth,Opacity=opacity,Direction=270,Color=Colors.Black,RenderingBias=RenderingBias.Performance};
    public static FrameworkElement Glyph(string type,bool hover=false,double size=20){
        var color=hover?Bg:Snow;if(type=="TOMIMI")return new Image{Source=ImageFor("tomimi"),Width=size+3,Height=size+3};
        if(type=="路标 Wiki"){
            var g=new Grid{Width=size+2,Height=size+2};g.Children.Add(new Ellipse{Fill=new LinearGradientBrush(C("#67EFFF").Color,C("#149DEF").Color,55)});
            g.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M 5,10 L 9,4 13,10 H 11 V 13 H 17 V 16 H 8 V 10 Z"),Fill=Brushes.White,Stretch=Stretch.Uniform,Margin=new Thickness(4)});return g;
        }
        string path=type switch{
            "藏品"=>"M3,9 L6,5 H18 L21,9 V19 H3 Z M3,10 H21 M9,5 V19 M15,5 V19 M12,10 V14",
            "地图"=>"M2,6 L8,3 16,6 22,3 V18 L16,21 8,18 2,21 Z M8,3 V18 M16,6 V21",
            "备忘录"=>"M4,3 H20 V21 H4 Z M8,3 V21 M11,8 H17 M11,12 H16",
            "计算器"=>"M5,2 H19 V22 H5 Z M8,6 H16 V9 H8 Z M8,13 H9 M12,13 H13 M16,13 H16.5 M8,17 H9 M12,17 H13 M16,17 H16.5",
            _=>"M8,2 L9,5 6,7 3,6 1,11 4,13 4,15 2,17 6,21 9,19 11,20 12,23 17,22 17,19 20,17 22,18 24,13 21,11 21,9 23,7 19,3 16,5 14,4 13,1 Z M16,12 A4,4 0 1 1 8,12 A4,4 0 1 1 16,12"
        };
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Width=size*.85,Height=size*.85,Stroke=C(color),StrokeThickness=type=="设置"?2.7:1.9,Stretch=Stretch.Uniform,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    }
    public static string ItemKey(Goods item)=>!string.IsNullOrEmpty(item.id)?item.id:Catalog.Items.FirstOrDefault(x=>x.name==item.name&&x.type==item.type)?.id??"";
    public static Item? Info(Goods item)=>Catalog.Items.FirstOrDefault(x=>x.id==ItemKey(item));
}
