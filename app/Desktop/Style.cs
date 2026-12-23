global using static Tide.StyleKit;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using System.Windows.Markup;

namespace Tide;
public static class StyleKit
{
    public const string Bg="#10171D", Panel="#19232A", Lift="#303E48", Line="#46565F", Ink="#F4F8FA", Sub="#C2CDD2", Muted="#AABCC5", Mint="#58E4E5", Slate="#194951", Amber="#FFCE76", Red="#FF8E89";
    static readonly Dictionary<string,SolidColorBrush> brushes=new();
    public static SolidColorBrush C(string c) {
        c=ExpeditionSkin.Now.Map(c);
        if(!brushes.TryGetValue(c,out var b)){b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));b.Freeze();brushes[c]=b;}return b;
    }
    public static Thickness M(double l=0,double t=0,double r=0,double b=0)=>new Thickness(l,t,r,b);
    public static TextBlock T(string? s,double size=14,string fg=Ink,bool bold=false,Thickness? m=null){
        return new TextBlock{Text=s??"",FontSize=size,Foreground=C(fg),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,Margin=m??M(),TextTrimming=TextTrimming.CharacterEllipsis};
    }
    public static TextBlock WrapText(string s,double size=13,string fg=Sub,Thickness? m=null){
        var t=T(s,size,fg,false,m);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=Math.Ceiling(size*1.65);return t;
    }
    public static TextBlock I(string glyph,int size=16,string fg=Sub){
        var i=T(glyph,size,fg);i.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");i.HorizontalAlignment=HorizontalAlignment.Center;i.TextAlignment=TextAlignment.Center;return i;
    }
    public static StackPanel V(params UIElement[] a)=>Stack(Orientation.Vertical,a);
    public static StackPanel H(params UIElement[] a)=>Stack(Orientation.Horizontal,a);
    public static StackPanel Stack(Orientation o,UIElement[] a){var s=new StackPanel{Orientation=o};foreach(var e in a)s.Children.Add(e);return s;}
    public static Border Boxed(UIElement? child=null,string bg=Panel,double radius=9,double pad=0,Thickness? m=null,string? edge=null){
        return new Border{Child=child,Background=C(bg),Padding=new Thickness(pad),Margin=m??M(),BorderThickness=new Thickness(edge==null?0:1),BorderBrush=C(edge??bg)};
    }
    public static Border Gap(double h=10)=>new Border{Height=h};
    public static Border Rule(double spacing=12)=>new Border{Height=1,Background=C(Line),Margin=M(0,spacing,0,spacing)};
    public static DockPanel Pair(UIElement left,UIElement right){
        var d=new DockPanel();DockPanel.SetDock(right,Dock.Right);d.Children.Add(right);d.Children.Add(left);return d;
    }
    public static DockPanel Left(UIElement left,UIElement main){
        var d=new DockPanel();DockPanel.SetDock(left,Dock.Left);d.Children.Add(left);d.Children.Add(main);return d;
    }
    public static DockPanel Area(UIElement top,UIElement mid,UIElement? bottom=null){
        var d=new DockPanel();DockPanel.SetDock(top,Dock.Top);d.Children.Add(top);if(bottom!=null){DockPanel.SetDock(bottom,Dock.Bottom);d.Children.Add(bottom);}d.Children.Add(mid);return d;
    }
    public static ScrollViewer Scroll(UIElement e)=>new ScrollViewer{Content=e,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
    public static void UseTheme(Application app){
        ExpeditionSkin.SetResources(app);
        var bar=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
        <Setter Property='Width' Value='11'/><Setter Property='Margin' Value='1,0,0,0'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent'><Track Name='PART_Track' IsDirectionReversed='True' Orientation='{TemplateBinding Orientation}' Focusable='False'>
        <Track.DecreaseRepeatButton><RepeatButton x:Name='less' Opacity='0' Command='ScrollBar.PageUpCommand' Focusable='False'/></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
          <Grid Background='Transparent'><Border x:Name='knob' Background='{DynamicResource ThemeScroll}' Margin='2' MaxWidth='5' MinHeight='5'/></Grid>
          <ControlTemplate.Triggers>
            <DataTrigger Binding='{Binding Orientation, RelativeSource={RelativeSource AncestorType=ScrollBar}}' Value='Horizontal'><Setter TargetName='knob' Property='MaxWidth' Value='Infinity'/><Setter TargetName='knob' Property='MaxHeight' Value='5'/></DataTrigger>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='knob' Property='Background' Value='{DynamicResource ThemeAccent}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton x:Name='more' Opacity='0' Command='ScrollBar.PageDownCommand' Focusable='False'/></Track.IncreaseRepeatButton>
        </Track></Grid><ControlTemplate.Triggers>
        <Trigger Property='Orientation' Value='Horizontal'>
          <Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/>
          <Setter TargetName='less' Property='Command' Value='ScrollBar.PageLeftCommand'/>
          <Setter TargetName='more' Property='Command' Value='ScrollBar.PageRightCommand'/>
        </Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
        <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='11'/><Setter Property='Margin' Value='0,2,0,0'/></Trigger></Style.Triggers></Style>");
        app.Resources[typeof(ScrollBar)]=bar;
        app.Resources[typeof(ToolTip)]=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ToolTip'>
          <Setter Property='Background' Value='{DynamicResource ThemePaper}'/><Setter Property='Foreground' Value='{DynamicResource ThemeLight}'/>
          <Setter Property='FontSize' Value='13'/><Setter Property='FontFamily' Value='Microsoft YaHei UI'/>
          <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'>
          <Border Background='{TemplateBinding Background}' Padding='12,9' BorderBrush='{DynamicResource ThemeAccent}' BorderThickness='3,0,0,0'><ContentPresenter/></Border>
          </ControlTemplate></Setter.Value></Setter></Style>");
        app.Resources[typeof(CheckBox)]=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
          <Setter Property='Foreground' Value='{DynamicResource ThemeLight}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value>
          <ControlTemplate TargetType='CheckBox'><StackPanel Orientation='Horizontal' Background='Transparent'>
          <Border x:Name='outline' BorderThickness='1' BorderBrush='#95ACB7' Width='16' Height='16' Padding='3' Margin='0,0,7,0'><Border x:Name='tick'/></Border>
          <ContentPresenter VerticalAlignment='Center'/></StackPanel><ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'><Setter TargetName='tick' Property='Background' Value='{DynamicResource ThemeAccent}'/></Trigger>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='White'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='outline' Property='BorderBrush' Value='{DynamicResource ThemeFocus}'/></Trigger>
          </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
    }
    static ControlTemplate? buttonStyle;
    public static Button B(string s,Action action,string bg=Lift,string fg=Ink,double h=34,string? glyph=null,int pad=13){
        buttonStyle??=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>
        <Grid Background='{TemplateBinding Background}' SnapsToDevicePixels='True' ClipToBounds='True'>
        <Border BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' IsHitTestVisible='False'/>
        <ContentPresenter x:Name='face' Margin='{TemplateBinding Padding}' VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
        <Border x:Name='glow' Background='{DynamicResource ThemeHover}' Opacity='0' IsHitTestVisible='False'/>
        <Canvas x:Name='glossTrack' IsHitTestVisible='False' ClipToBounds='True'>
          <Border x:Name='shine' IsHitTestVisible='False' Width='0'>
            <Border.Background>
              <LinearGradientBrush StartPoint='0,0' EndPoint='1,0'>
                 <GradientStop Offset='0' Color='#00FFFFFF'/><GradientStop Offset='.72' Color='#39FFFFFF'/>
                 <GradientStop Offset='.735' Color='#0FFFFFFF'/><GradientStop Offset='.78' Color='#00FFFFFF'/>
                 <GradientStop Offset='.88' Color='#00FFFFFF'/><GradientStop Offset='.89' Color='#55FFFFFF'/>
                 <GradientStop Offset='.96' Color='#55FFFFFF'/><GradientStop Offset='.97' Color='#00FFFFFF'/>
              </LinearGradientBrush>
            </Border.Background>
          </Border>
        </Canvas>
        <Border x:Name='confirm' Background='Transparent' BorderThickness='3,0,3,2' BorderBrush='{DynamicResource ThemeLight}' Opacity='0' IsHitTestVisible='False'/>
        <Border x:Name='sweep' Height='2' VerticalAlignment='Bottom' IsHitTestVisible='False'/>
        <Border x:Name='ring' BorderThickness='1' IsHitTestVisible='False'/>
        <Border x:Name='inner' Margin='1' BorderThickness='1' IsHitTestVisible='False'/>
        </Grid>
        <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='glow' Property='Opacity' Value='.48'/><Setter TargetName='ring' Property='BorderBrush' Value='{DynamicResource ThemeEdge}'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='BorderBrush' Value='#FF07141B'/><Setter TargetName='inner' Property='BorderBrush' Value='#FFF9FCFF'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='glow' Property='Background' Value='#1800070C'/><Setter TargetName='glow' Property='Opacity' Value='1'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.48'/><Setter TargetName='glow' Property='Opacity' Value='0'/><Setter TargetName='ring' Property='BorderBrush' Value='Transparent'/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate>");
        UIElement content=T(s,13,fg,true);
        if(glyph!=null)content=string.IsNullOrWhiteSpace(s)?I(glyph,16,fg):H(I(glyph,15,fg),T(s,13,fg,true,M(8)));
        var b=new TraceButton{OnLight=C(bg).Color.G>156&&C(bg).Color.A>150,Content=content,Cursor=Cursors.Hand,Foreground=C(fg),Height=h,Padding=new Thickness(pad,0,pad,0),Background=C(bg),
            BorderThickness=new Thickness(0),Tag=new CornerRadius(0),Template=buttonStyle,FocusVisualStyle=null};
        b.Click+=(o,e)=>action();
        return b;
    }
    public static Button Key(string label,Action action,string? glyph=null)=>B(label,action,Mint,Bg,36,glyph);
    public static Button Chip(string s,bool selected,Action cb){var b=B(s,cb,selected?Ink:Lift,selected?Bg:Sub,30,null,10);b.Margin=M(0,0,6,5);return b;}
    public static TextBox Input(string value="",string hint="",bool multi=false){
        var b=new TextBox{Text=value,ToolTip=hint,Background=C(Bg),BorderThickness=new Thickness(1),BorderBrush=C(Line),Foreground=C(Ink),CaretBrush=C(Mint),SelectionBrush=C("#38765F"),Padding=new Thickness(10,7,10,7),FontSize=14,MinHeight=36,AcceptsReturn=multi,TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden,VerticalContentAlignment=multi?VerticalAlignment.Top:VerticalAlignment.Center,UndoLimit=200};
        return b;
    }
    public static TElement MarginOf<TElement>(TElement e,Thickness m) where TElement:FrameworkElement{e.Margin=m;return e;}
    public static Button Pick(string label,IEnumerable<string> options,Action<int> onPick,double width=0){
        var a=options.ToArray();var b=B(label+"   ▾",()=>{},Bg,Ink,32,null,10);
        b.BorderBrush=C("#607580");b.BorderThickness=M(0,0,0,1);
        if(width>0)b.Width=width;
        b.Click+=(o,e)=>{
            var v=V();Button? first=null;var menu=new Popup{PlacementTarget=b,Placement=PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=false,VerticalOffset=4};
            for(int i=0;i<a.Length;i++){int k=i;var item=B(a[i],()=>{menu.IsOpen=false;onPick(k);},label==a[i]?Slate:Panel,label==a[i]?Mint:Ink,32);
                if(first==null||label==a[i])first=item;
                item.MinWidth=Math.Max(98,b.ActualWidth-10);item.HorizontalContentAlignment=HorizontalAlignment.Left;v.Children.Add(item);}
            var sc=Scroll(v);sc.MaxHeight=316;
            menu.Child=Boxed(sc,Panel,7,5,null,Line);
            menu.Opened+=(_,_)=>{if(b.IsKeyboardFocusWithin){first?.Focus();first?.BringIntoView();}Transit.Enter((FrameworkElement)menu.Child,true,-4,105,true);};
            sc.PreviewKeyDown+=(_,k)=>{
                if(k.Key==System.Windows.Input.Key.Escape){menu.IsOpen=false;b.Focus();k.Handled=true;}
                else if(k.Key is System.Windows.Input.Key.Up or System.Windows.Input.Key.Down){
                    if(Keyboard.FocusedElement is UIElement current)current.MoveFocus(new TraversalRequest(k.Key==System.Windows.Input.Key.Up?FocusNavigationDirection.Previous:FocusNavigationDirection.Next));
                    k.Handled=true;
                }
            };
            menu.IsOpen=true;
        };return b;
    }
    public static UIElement Brand(){
        if(ExpeditionSkin.Artwork("bento/mark") is BitmapSource mark){
            var img=new Image{Width=36,Height=36,Source=mark,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
            System.Windows.Automation.AutomationProperties.SetName(img,"小刻与白鸽");
            return img;
        }
        var g=new Grid{Width=36,Height=36};
        var geometry=Geometry.Parse("M1,28 L11,10 15.5,18 13,22 11,18 5.5,28 Z M10,28 L23,4 35,28 30,28 23,13 15,28 Z M17,30 L22,20 27,30 Z M4,31 H32 V33 H4 Z M3,6 L6,3 9,6 6,9 Z");
        g.Children.Add(new System.Windows.Shapes.Path{Data=geometry,Fill=C(Ink)});return g;
    }
}
