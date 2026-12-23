using System.Windows.Media.Animation;
namespace Tide;

// The current catalogue is the single source of truth. Currency, damage,
// warnings and map confidence keep their own semantics across expeditions.
internal sealed record ExpeditionSkin(
    string Id,string Name,string Index,string Subtitle,string Caption,string Accent,string Second,
    string InkOnAccent,string Deep,string Canvas,string Tile,string Stroke,string Active,
    string Light,string Dim,string Ghost,string Banner,string Tab,string Occlusion,string Seal)
{
    static readonly ExpeditionSkin North=new("sami","萨米","04","SAMI   /   EXPEDITION","银凇",
        "#63EBFF","#A9DFFC","#071823","#0A1521","#101E2B","#223748","#476174","#10596E",
        "#F3FAFF","#CEDEEB","#A4C1D2","#E6F7FE","#44E5FD","#9E0C1A27",
        "M0,28 L20,5 L40,28 L20,51Z M8,28 L20,14 L32,28 L20,42Z M-4,28H44 M20,0V56 M6,9L34,47 M34,9L6,47 M13,6L20,13L27,6 M13,50L20,43L27,50");
    static readonly ExpeditionSkin Furnace=new("sarkaz","萨卡兹","05","SARKAZ   /   FURNACESIDE FABLES","奇语",
        "#FFA98C","#FFDBAE","#26100F","#170F13","#251B20","#392932","#735253","#76322E",
        "#FFF6EB","#E9D8D5","#C8AFAC","#F8E5CF","#FF7858","#AD1C1016",
        "M20,1 L12,13 L16,23 L20,5 L24,23 L28,13Z M1,12 L7,30 L20,45 L33,30 L39,12 L27,24 L20,36 L13,24Z M5,36 L20,54 L35,36 M20,26L24,31L20,36L16,31Z M0,28H8 M32,28H40");
    static readonly ExpeditionSkin Delta=new("blackflow","黑流树海","07","BLACKFLOW","树海",
        "#80ECD3","#FFDA8F","#091C18","#101713","#17241F","#2C3930","#575E49","#1B554F",
        "#F8F7E9","#DAE4DA","#B5C8BB","#FAE7BA","#F5C06D","#A710170E",
        "M20,2 C5,8 0,17 1,28 Q5,46 21,47 Q39,44 38,28 Q37,14 20,11 Q6,17 12,30 Q18,40 26,29 Q29,19 20,22 L18,27 M20,56 V35 Q17,15 2,10 M20,39 Q25,20 40,16 M8,46 Q21,39 31,52");
    static readonly ExpeditionSkin Garden=new("sui","界园","06","JIE GARDEN   /   SUI","界园",
        "#FFCE80","#9BE4D6","#291B0E","#101D20","#17282B","#24383A","#536C67","#73512B",
        "#FFF9E9","#DFE8DE","#AFC6C2","#FBE8BC","#EC8956","#AD091F20",
        "M20,1 C26,13 37,13 39,25 Q43,44 20,49 Q-3,44 1,25 C3,13 14,13 20,1Z M10,28 A10,10 0 1 1 30,28 A10,10 0 1 1 10,28 M16,24 H24 V32 H16 Z M4,16 Q20,22 36,16 M20,1 V18 M20,38 V55 M9,52 Q20,45 31,52");
    internal static ExpeditionSkin For(string id)=>id=="sui"?Garden:id=="sami"?North:id=="sarkaz"?Furnace:Delta;
    internal static ExpeditionSkin Now=>For(Catalog.Topic);
    internal static readonly string[] Keys={"sami","sarkaz","blackflow","sui"};
    internal string Title=>Id=="sui"?"岁的界园志异":Id=="sami"?"探索者的银凇止境":Id=="sarkaz"?"萨卡兹的无终奇语":"沉沦者的黑流树海";
    internal string KeyResource=>Id=="sui"?"票券":Id=="sami"?"抗干扰":Id=="sarkaz"?"构想":"行动力";
    internal string Header=>Alpha(Deep,"F1");
    internal string Paper=>Alpha(Canvas,"E8");
    internal string Surface=>Alpha(Deep,"E9");
    internal string Overlay=>Alpha(Deep,"F6");
    internal string Ribbon=>Alpha(Active,"F6");
    internal string GlyphColor=>Id=="sami"?Accent:Second;
    internal static string Alpha(string c,string a)=>"#"+a+c.Substring(c.Length-6);
    internal string Map(string value)=>value switch{
        Mint or V2.Leaf=>Accent, Slate=>Active, Ink or V2.Snow=>Light, Sub or V2.Gray=>Dim, Muted=>Ghost,
        Bg=>Deep, StyleKit.Panel=>Canvas, Lift or V2.Fog=>Tile, Line=>Stroke, V2.Coal=>Overlay,
        "#E50D141A" or "#EC0B1115" or "#ED10171C" or "#E910171C" or "#ED131B24"=>Header,
        "#E410171D" or "#DC10171D" or "#EE131D23" or "#DA10171C" or "#EB10191E"=>Paper,
        "#222B30" or "#283842" or "#263039" or "#28343B" or "#25343B" or "#303B42"=>Tile,
        "#F3153C40" or "#F422564D" or "#1B393F" or "#135761" or "#113F48" or "#147B82"=>Active,
        "#F6121D24" or "#F4141922" or "#F510181E"=>Overlay,
        "#AB111B22"=>Alpha(Deep,"BD"),
        "#A2C2C9" or "#B6C3C8" or "#C7E2E9" or "#ABC0C6" or "#BEDDD8"=>Dim,
        "#B6FFFF" or "#C4FFFF" or "#DAFFFF" or "#EBFFFF"=>Banner,
        "#15A6B8" or "#38765F"=>Active,
        "#ED1D282F"=>Alpha(Canvas,"DB"),
        "#0E171F" or "#101722" or "#0E161B" or "#10171C" or "#10191E" or "#11191F" or "#121C22"=>Deep,
        "#16212A" or "#15232B" or "#17242A" or "#1A252D" or "#15202A" or "#182128" or "#151D25"=>Canvas,
        "#607580" or "#415155" or "#52636A" or "#34434C"=>Stroke, _=>value
    };

    internal FrameworkElement Emblem(double size,string? ink=null){
        var shape=new System.Windows.Shapes.Path{Data=Geometry.Parse(Seal),Height=size,Width=size*.85,
            Stretch=Stretch.Uniform,StrokeThickness=Math.Clamp(size*.045,1,2.5),Stroke=C(ink??Accent),
            StrokeLineJoin=PenLineJoin.Miter,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        return shape;
    }
    static readonly Dictionary<string,BitmapSource?> frames=new(StringComparer.Ordinal);
    static readonly Dictionary<string,Brush> faces=new(StringComparer.Ordinal);
    internal static BitmapSource? Artwork(string key){
        if(frames.TryGetValue(key,out var cached))return cached;
        if(!KnownArt(key))return null;
        return frames[key]=Decode(key);
    }
    static bool KnownArt(string key)=>key is "bento/pigeon" or "bento/mark" or "bento/feast" or "bento/empty" or "sami-night"
        ||Keys.Any(x=>x==key||"guide-"+x==key)||CeobeFace.Find(key)!=null;
    internal static string[] Needed(string topic)=>new[]{topic,"guide-"+topic}.Where(k=>!frames.ContainsKey(k)).ToArray();
    internal static void Attach(string name,BitmapSource? image){
        if(image?.IsFrozen==true)frames.TryAdd(name,image);
    }
    internal static BitmapSource? Decode(string key){
        var face=CeobeFace.Find(key);
        if(!KnownArt(key))return null;
        try{
            string file=System.IO.Path.Combine(Catalog.Base,"data","themes",key+".png");
            if(!File.Exists(file))return null;
            var bmp=new BitmapImage();
            using(var input=File.OpenRead(file)){
                bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
                bmp.StreamSource=input;bmp.EndInit();bmp.Freeze();
            }
            return face?.Frame(bmp)??bmp;
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or FormatException or NotSupportedException or ArgumentException){return null;}
    }
    internal Brush Art(string variant=""){
        string key=Id+variant;
        if(faces.TryGetValue(key,out var hit))return hit;
        if(Artwork(key) is not BitmapSource image)return C(Canvas);
        var bg=new ImageBrush(image){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Center,AlignmentX=AlignmentX.Center};
        bg.Freeze();return faces[key]=bg;
    }
    internal static LinearGradientBrush Gradient(string a,string b,double angle){
        var grad=new LinearGradientBrush(C(a).Color,C(b).Color,angle);grad.Freeze();return grad;
    }
    internal void Chart(DrawingContext dc,Rect box){
        dc.DrawRectangle(Art(),null,box);
        var cover=Id=="sami"?Gradient("#69B9D2E3","#8A769BB4",80):
            Id=="sui"?Gradient("#50101B1D","#C809181C",81):Id=="sarkaz"?Gradient("#981B131A","#DC100E13",75):Gradient("#5A0F100A","#BE090D0B",88);
        dc.DrawRectangle(cover,null,box);
    }
    internal static void SetResources(Application? app){
        if(app==null)return;
        var s=Now;
        app.Resources["ThemeAccent"]=C(s.Accent);
        app.Resources["ThemeHover"]=C(Alpha(s.Accent,"20"));
        app.Resources["ThemeEdge"]=C(Alpha(s.Accent,"B3"));
        app.Resources["ThemeFocus"]=C(s.Banner);
        app.Resources["ThemeScroll"]=C(Alpha(s.Dim,"9E"));
        app.Resources["ThemePaper"]=C(s.Overlay);
        app.Resources["ThemeLight"]=C(s.Light);
    }
}
internal static class Transit
{
    internal static bool Enabled=true;
    internal static bool Animate=>Enabled&&SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;
    internal static void From(IAnimatable owner,DependencyProperty prop,double start,double end,int ms,int wait=0){
        if(!Animate||ms<=0){owner.BeginAnimation(prop,null);return;}
        // Keyframes keep the initial, already visible state during short stagger delays.
        var curve=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        curve.KeyFrames.Add(new DiscreteDoubleKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if(wait>0)curve.KeyFrames.Add(new DiscreteDoubleKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait))));
        curve.KeyFrames.Add(new EasingDoubleKeyFrame(end,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms+wait)),
            new CubicEase{EasingMode=EasingMode.EaseOut}));
        Play(owner,prop,curve);
    }
    [ThreadStatic] internal static Action<IAnimatable,DependencyProperty,AnimationTimeline>? TimelineSample;
    static void Play(IAnimatable owner,DependencyProperty prop,AnimationTimeline curve){
        if(TimelineSample!=null)TimelineSample(owner,prop,curve);
        else owner.BeginAnimation(prop,curve,HandoffBehavior.SnapshotAndReplace);
    }
    internal static void Linear(IAnimatable owner,DependencyProperty prop,double start,double end,int ms){
        if(!Animate||ms<=0){owner.BeginAnimation(prop,null);return;}
        Play(owner,prop,new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(ms)){FillBehavior=FillBehavior.Stop});
    }
    internal static void Fade(UIElement target,double goal,int ms){
        var before=target.Opacity;
        target.BeginAnimation(UIElement.OpacityProperty,null);
        target.Opacity=goal;
        if(ms>0&&Math.Abs(before-goal)>.001)From(target,UIElement.OpacityProperty,before,goal,ms);
    }
    internal static void Toward(Animatable target,DependencyProperty p,double goal,int ms){
        var before=(double)target.GetValue(p);
        target.BeginAnimation(p,null);
        target.SetValue(p,goal);
        if(Math.Abs(before-goal)>.001&&ms>0)From(target,p,before,goal,ms);
    }
    internal static void Accent(TranslateTransform target,double goal,int ms){
        var start=target.X;
        target.BeginAnimation(TranslateTransform.XProperty,null);
        target.X=goal;
        if(!Animate||ms<=0||Math.Abs(goal-start)<.01)return;
        if(goal==0){From(target,TranslateTransform.XProperty,start,goal,ms);return;}
        var curve=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        curve.KeyFrames.Add(new DiscreteDoubleKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        curve.KeyFrames.Add(new SplineDoubleKeyFrame(goal+(goal-start)*.135,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms*.65)),new KeySpline(.23,.62,.23,1)));
        curve.KeyFrames.Add(new SplineDoubleKeyFrame(goal,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)),new KeySpline(.25,.1,.28,1)));
        Play(target,TranslateTransform.XProperty,curve);
    }
    // Keep actionable panels in their final hit rectangles from the first frame.
    internal static void Reveal(FrameworkElement item,bool run,int ms,int delay=0){
        if(run&&Animate)From(item,UIElement.OpacityProperty,item.Opacity*.84,item.Opacity,ms,delay);
    }
    internal static void Enter(FrameworkElement item,bool run,double distance=10,int time=174,bool vertical=false,int delay=0){
        if(!run||!Animate)return;
        var drift=new TranslateTransform();
        item.RenderTransform=drift;
        From(drift,vertical?TranslateTransform.YProperty:TranslateTransform.XProperty,distance,0,time,delay);
        From(item,UIElement.OpacityProperty,item.Opacity*.65,item.Opacity,time,delay);
    }
}
