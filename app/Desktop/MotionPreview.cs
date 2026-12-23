using System.Windows.Automation;
using System.Windows.Media.Animation;
namespace Tide;

// The preview driver works exclusively on off-screen sample controls.
// Timelines and easing are the production ones, stepped at a fixed interval.
internal partial class TraceButton
{
    internal void SamplePress(bool down)=>IsPressed=down;
    internal void SampleClick()=>OnClick();
}

public sealed partial class Shell
{
    static IEnumerable<T> DescendantsForFilm<T>(DependencyObject root) where T:DependencyObject{
        if(root is T node)yield return node;
        for(int j=0;j<VisualTreeHelper.GetChildrenCount(root);j++)
            foreach(var child in DescendantsForFilm<T>(VisualTreeHelper.GetChild(root,j)))yield return child;
    }
    static void RenderMotionDemo(string dest){
        const int w=1280,h=720,rate=30;
        if(!Console.IsOutputRedirected||!Transit.Animate)
            throw new InvalidOperationException("请将标准输出送到视频编码器，并启用系统动画。");
        using var output=Console.OpenStandardOutput();
        byte[] buf=new byte[4*w*h];
        foreach(string theme in ExpeditionSkin.Keys){
            Catalog.Set(theme);ExpeditionSkin.SetResources(Application.Current);
            using var db=new Journal(Path.Combine(dest,theme),SeedExample);
            int n=0;
            List<(AnimationClock clock,int start)> samples=new();
            static void Seek(AnimationClock clock,int frame){
                clock.Controller!.SeekAlignedToLastTick(TimeSpan.FromSeconds(frame/(double)rate),TimeSeekOrigin.BeginTime);
            }
            Transit.TimelineSample=(owner,prop,timeline)=>{
                var clock=(AnimationClock)timeline.CreateClock(true);
                owner.ApplyAnimationClock(prop,clock,HandoffBehavior.SnapshotAndReplace);
                clock.Controller!.Pause();Seek(clock,0);
                samples.Add((clock,n));
            };
            try{
                var win=new Shell(db,false,true,true){ShowActivated=false,ShowInTaskbar=false};
                var root=(FrameworkElement)win.Content;
                void Layout(){
                    root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
                }
                Layout();
                TraceButton? key=null;
                void Over(string name,bool rail=false){
                    key?.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseLeaveEvent});
                    key=DescendantsForFilm<TraceButton>(rail?win.rail:win.page)
                        .FirstOrDefault(b=>AutomationProperties.GetName(b)==name&&b.IsEnabled&&b.ActualWidth>0)
                        ??throw new InvalidOperationException("预览中缺少入口 "+name);
                    key.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseEnterEvent});
                }
                void Down()=>key!.SamplePress(true);
                void Tap(){
                    var k=key!;
                    k.SamplePress(false);
                    win.trace.Ping(k.TranslatePoint(new Point(k.ActualWidth*.78,k.ActualHeight*.54),win.trace));
                    k.SampleClick();key=null;Layout();
                }
                int frames=theme=="sami"?201:51;
                for(n=0;n<frames;n++){
                    foreach(var pair in samples)Seek(pair.clock,n-pair.start);
                    samples.RemoveAll(pair=>n-pair.start>22);
                    switch(n){
                        case 15: Over("进入关卡");break;
                        case 29: Over("进入探索地图");break;
                    }
                    if(theme=="sami")switch(n){
                        case 44: Down();break;
                        case 47: Tap();break;
                        case 70: Over("设置",true);break;
                        case 80: Down();break;
                        case 83: Tap();break;
                        case 98: Over("地图",true);break;
                        case 105: Down();break;
                        case 108: Tap();break;
                        case 120: win.OpenHome();break;
                        case 137: Over("预览浮栏");break;
                        case 148: Down();break;
                        case 151: Tap();break;
                        case 158: Over("藏品");break;
                        case 165: Over("地图");break;
                        case 172: Down();break;
                        case 175: Tap();break;
                    }
                    Layout();
                    DescendantsForFilm<WeatherPlate>(root).FirstOrDefault()?.At(n/(double)rate);
                    var frame=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                    frame.Render(root);
                    if(n==1||n==34||n==49||n==84||n==167||n==177)
                        LocalVision.Save(frame,Path.Combine(dest,theme+"-"+n+".png"));
                    frame.CopyPixels(buf,w*4,0);
                    output.Write(buf,0,buf.Length);
                }
                if(win.target!=null||win.floating||win.panel!=null)throw new InvalidOperationException("预览不应连接游戏。");
                win.testing=true;win.Close();
            }finally{Transit.TimelineSample=null;}
        }
        output.Flush();
    }
}
