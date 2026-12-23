using WL=Tide.WindowsList;
namespace Tide;
public sealed partial class Shell
{
    static BitmapSource GardenInput(){
        using var p=new BinaryReader(Console.OpenStandardInput());
        int w=p.ReadInt32(),h=p.ReadInt32();
        if(w<320||h<180||w>4096||h>2560||w*(long)h>9000000)throw new InvalidDataException("测试图像大小");
        var pixels=p.ReadBytes(3*w*h);
        if(pixels.Length!=w*h*3)throw new InvalidDataException("缺少测试输入");
        var surface=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr24,null,pixels,w*3);
        surface.Freeze();return surface;
    }
    // No external game handle, focus changes, keystrokes or saved pixel data.
    // The same frame is injected into an isolated WPF fixture and read via WGC.
    internal async Task GardenWindowCheck(string root,string[] args){
        void Check(bool valid,string desc){
            if(!valid)throw new InvalidDataException(desc+"  "+status.Text);
            File.AppendAllText(Path.Combine(root,"garden-window.txt"),desc+Environment.NewLine);
        }
        if(!testing||args.Length<2||args[0]!="--pipe")throw new ArgumentException("需独立测试目录与输入");
        var original=WL.GetForegroundWindow();
        int zone=int.Parse(args[1]);
        var surface=GardenInput();var expected=await StoryVision.Parse(surface,true);
        if(zone>0)Check(expected.Valid()&&expected.floor==zone,$"样本 {expected.floor} 区 {expected.nodes.Count} 格 {expected.edges.Count} 条边 {expected.Garden?.Paid.Length} 个价签");
        else Check(!expected.Valid(),"负例屏蔽");
        ShowActivated=false;ShowInTaskbar=false;Opacity=0;WindowStartupLocation=WindowStartupLocation.Manual;
        Left=-6000;Top=-6000;Show();await Task.Delay(135);
        var spec=new HwndSourceParameters("潮迹 · 界园窗口验证",1280,720){
            WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080|0x80000,PositionX=-5000,PositionY=-5000,UsesPerPixelOpacity=true
        };
        using var fixture=new HwndSource(spec);
        fixture.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
        var img=TestSurface(surface);fixture.RootVisual=img;
        WL.SetWindowPos(fixture.Handle,new IntPtr(1),FixtureLeft,15,1280,720,0x50);
        img.UpdateLayout();await Task.Delay(340);
        try{
            RevealOnConnect=true;Bind(new WL.Target(fixture.Handle,(uint)Environment.ProcessId,"自建测试窗口"));
            Check(pendingHud&&!RevealOnConnect,"首次连接等待切回前台");ArmHud(false);
            run.Difficulty=18;
            await Capture(true);
            if(zone>0){
                Check(live?.floor==zone&&live.Garden!=null&&live.Valid(),"WGC 1280×720 识别 "+live?.floor+" 区");
                var actual=live!;
                File.WriteAllText(Path.Combine(root,"read.json"),JsonSerializer.Serialize(new{expected,actual}));
                Check(actual.Here?.row==expected.Here?.row&&actual.Here?.col==expected.Here?.col&&actual.Garden!.Origin==expected.Garden!.Origin,"位置 / 入口一致");
                Check(actual.nodes.Count==expected.nodes.Count&&actual.edges.Count==expected.edges.Count&&actual.Garden!.Paid.Length==expected.Garden!.Paid.Length,
                    $"窗口 {actual.nodes.Count} 格 {actual.edges.Count} 线 {actual.Garden?.Paid.Length} 个价签");
                Check(actual.nodes.Select(z=>(z.col,z.row,z.type,z.current)).SequenceEqual(expected.nodes.Select(z=>(z.col,z.row,z.type,z.current))),"每一格位置及名称相同");
                static string[] CanonEdges(IEnumerable<int[]> lines)=>lines.Select(q=>q[0]+"/"+q[1]).OrderBy(q=>q).ToArray();
                Check(CanonEdges(actual.edges).SequenceEqual(CanonEdges(expected.edges))&&
                    CanonEdges(actual.Garden!.Lit).SequenceEqual(CanonEdges(expected.Garden!.Lit))&&
                    CanonEdges(actual.Garden.Paid).SequenceEqual(CanonEdges(expected.Garden.Paid)),"逐条核对连线、亮线和付费边");
                int cnt=run.Steps.Count;
                await Capture(true);Check(run.Steps.Count==cnt,"重复读取去重");
            }else Check(live==null&&run.Map==null,"负例未记地图");
            HotkeyEdge(true,false);
            Check(panel!=null&&projection==null&&floating,"内部 Tab 事件显示浮栏");
            panel!.UpdateLayout();
            var canvas=(Canvas)((Viewbox)panel.Content).Child;
            Check(canvas.Children.OfType<StackPanel>().Any(x=>x.Children.OfType<Button>().Count()==5),"浮栏五个入口");
            for(int t=0;t<6;t++){
                GardenGo(true,t);panel.UpdateLayout();
                Check(mode=="地图"&&floating&&projection==null&&gardenTab==t,"面板 "+t);
            }
            TogglePanel("地图");HotkeyEdge(false,false);HotkeyEdge(true,false);Check(!floating,"内部事件收起浮栏");
        }finally{
            Bind(null);await StoryVision.Close();Close();
        }
        Check(WL.GetForegroundWindow()==original,"验证前后前台窗口一致");
    }
}
