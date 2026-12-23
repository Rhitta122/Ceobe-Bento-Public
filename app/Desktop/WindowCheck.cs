using WL=Tide.WindowsList;
namespace Tide;
// Test only. No foreground request, external target, or keyboard injection.
public sealed partial class Shell{
    // WGC stops drawing a fully off-screen layered window on some drivers.
    // Only its two transparent rightmost pixels intersect the virtual desktop.
    [DllImport("user32.dll",EntryPoint="GetSystemMetrics")]static extern int TestMetric(int metric);
    static int FixtureLeft=>TestMetric(76)-1280+2;
    static Image TestSurface(string file)=>TestSurface(LocalVision.Load(file));
    static Image TestSurface(BitmapSource image){
        var brush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
        brush.GradientStops.Add(new GradientStop(Colors.White,0));
        brush.GradientStops.Add(new GradientStop(Colors.White,.994));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent,.996));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent,1));
        return new Image{Source=image,Stretch=Stretch.Fill,OpacityMask=brush};
    }
    internal async Task WindowCheck(string folder,string file){
        var result=new List<string>();
        void Verify(bool ok,string why){if(!ok)throw new InvalidOperationException(why);result.Add("通过  "+why);File.WriteAllLines(Path.Combine(folder,"window-test.txt"),result);}
        ShowActivated=false;ShowInTaskbar=false;Opacity=0;WindowStartupLocation=WindowStartupLocation.Manual;
        Left=-6000;Top=-6000;
        IntPtr prev=WL.GetForegroundWindow();
        Show();await Task.Delay(110);
        Verify(IsLoaded&&WL.GetForegroundWindow()==prev,"实际 WPF 外壳无焦点启动");
        var init=new HwndSourceParameters("潮迹独立验证窗口",1280,720){
            WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080|0x80000,PositionX=-5000,PositionY=-5000,UsesPerPixelOpacity=true
        };
        using var fixture=new HwndSource(init);
        fixture.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
        var img=TestSurface(file);
        fixture.RootVisual=img;
        WL.SetWindowPos(fixture.Handle,new IntPtr(1),FixtureLeft,15,1280,720,0x50);
        img.UpdateLayout();
        await Task.Delay(240);
        var t=new WL.Target(fixture.Handle,(uint)Environment.ProcessId,"自建测试窗口");
        Bind(t);
        Verify(WL.GetForegroundWindow()==prev&&WL.Alive(t),"独立测试客户区有效，未切换前台");
        await Capture(true);
        Verify(run.Map?.floor==3&&run.Map?.Here is {col:1,row:1},"WGC 后台窗口经 OCR 与神经网络返回正确楼层和人物位置，实际结果 "+status.Text);
        await Capture(true);
        Verify(run.Steps.Count==1,"同一窗口重复读取不重复记步");
        HotkeyEdge(true,false);
        Verify(floating&&panel!=null&&projection!=null,"软件内部按键状态触发悬浮栏和地图标注层");
        var p=new WindowInteropHelper(panel!).Handle;var g=new WindowInteropHelper(projection!).Handle;
        Verify((WL.GetStyle(p,-20).ToInt64()&0x08000000)!=0&&(WL.GetStyle(g,-20).ToInt64()&0x08000020L)==0x08000020L,"浮栏不取焦点、标注层鼠标穿透");
        Verify(bounds.w==1280&&bounds.h==720&&bounds.x==FixtureLeft&&bounds.y==15,"悬浮层按实际客户区定位");
        panel!.UpdateLayout();
        Verify(panel.Content is Viewbox view&&view.ActualWidth>200&&view.ActualHeight>100&&view.Child is Canvas{ActualWidth:1600},"快捷栏可视区域已经按窗口比例展开");
        TogglePanel("藏品");Verify(mode=="藏品"&&projection==null&&panel?.Content is Viewbox,"打开背包后隐藏实时地图标注");
        TogglePanel("备忘录");Verify((WL.GetStyle(p,-20).ToInt64()&0x08000000)==0&&WL.GetForegroundWindow()==prev,"备忘录允许主动点击输入，打开时不切换前台");
        TogglePanel("备忘录");Verify(projection!=null&&(WL.GetStyle(p,-20).ToInt64()&0x08000000)!=0,"关闭面板恢复标注和免激活状态");
        HotkeyEdge(true,false);Verify(floating,"长按去重");
        HotkeyEdge(false,false);HotkeyEdge(true,false);Verify(!floating,"再次按键收起");
        HotkeyEdge(false,false);HotkeyEdge(true,true);Verify(!floating,"组合键不触发");
        WL.SetWindowPos(fixture.Handle,new IntPtr(1),FixtureLeft-160,35,1440,810,0x50);
        await Task.Delay(240);await Capture(true);
        Verify(live!=null&&live.floor==3,"窗口变更尺寸后重新识别");
        HotkeyEdge(false,false);HotkeyEdge(true,false);focused=true;Tick();
        Verify(!floating&&live==null&&run.Map!=null,"失焦撤掉实时图层并保留历史");
        Bind(null);Verify(target==null&&WL.GetForegroundWindow()==prev,"断开后保留原前台窗口");
        Close();
    }
}
