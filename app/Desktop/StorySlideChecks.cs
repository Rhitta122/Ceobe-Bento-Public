using System.Windows.Automation;
namespace Tide;

public sealed partial class Shell {
    // Invoked only from --check-ui in a fresh fixture directory. No native
    // handle is opened. The target is an identity token, never sent to WL.
    void CheckStorySlide(Action<bool,string> check,Action<FrameworkElement,int,int,string,int> paint,
            Action<string,int,int> pageShot){
        if(!testing||!offline||target!=null||panel!=null||floating||!Catalog.Sarkaz||example)
            throw new InvalidOperationException("需要萨卡兹隔离测试档");
        var a=new WindowsList.Target(new IntPtr(-11),101,"离屏 A");
        var b=new WindowsList.Target(new IntPtr(-12),102,"离屏 B");
        var clock=new DateTime(2026,1,10);
        // Geometry from the opened development sequence, frames 7746/7747.
        // Further motions and all failures below are controlled perturbations.
        Board Shot(bool second,int area=4){
            clock=clock.AddMilliseconds(250);
            var xs=second?new[]{.052439,.404878,.754878}:new[]{.207317,.558537,.909756};
            var ys=new[]{.28125,.447917,.614583};
            var names=new[]{3,3,3,4,6,5,1,1,1};
            var m=new Board{ok=true,auto=true,time=clock,template="sarkaz",floor=area,source="窗口识别",
                message="或然歧域  ·  9 格  ·  8 条线  ·  需定位",
                MindMap=new(){Captured=true,UiMode=820,Meter=new(5,43,41)},
                edges=new(){new[]{4,5},new[]{6,7},new[]{0,3},new[]{1,4},new[]{2,5},new[]{3,6},new[]{4,7},new[]{5,8}}};
            for(int i=0;i<names.Length;i++)m.nodes.Add(new Spot{col=i/3,row=i%3*2+1,
                x=xs[i/3],y=ys[i%3],type=SarkazData.Name(names[i])});
            return m;
        }
        Board At7750(){
            var m=Shot(false);m.time=clock=clock.AddMilliseconds(750);
            m.message="或然歧域  ·  6 格  ·  5 条线  ·  需定位";
            m.nodes.RemoveRange(0,3);
            foreach(var n in m.nodes){n.col--;n.x=n.col==0?.329268:.680488;}
            m.edges=new(){new[]{1,2},new[]{3,4},new[]{0,3},new[]{1,4},new[]{2,5}};
            return m;
        }
        Reading Read(Board? m)=>new(m,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),m?.floor??0,1280,720);
        void Push(Reading frame,bool manual=false,bool file=false,int age=0){
            System.Threading.Thread.Sleep(78);
            ApplyObserved(frame,manual,file,Environment.TickCount64-age);
        }
        void Reset(){
            target=null;focused=false;epoch++;ClearStorySlide();atlasSweep.Reset();ResetStory();
            db.NewRun();run.Difficulty=18;reading=null;live=null;autoScan=true;disconnected=false;
            Nav(0);target=a;focused=true;
        }
        string State()=>JsonSerializer.Serialize(run);
        void Pair(){
            Push(Read(Shot(false)));Push(Read(Shot(true)));
            if(slidePicture is not {nodes.Count:9,edges.Count:8})
                throw new InvalidOperationException($"没有投影 / {slideBasis!=null} / {storyTrace.AwaitingPicture} / {run.Steps.Count} / {run.Map!=null} / {reading?.Message}");
        }
        bool Hidden()=>slidePicture==null&&!ThemeElements<StoryChart>(page).Any(x=>x.GeometryOnly)&&
            !ThemeElements<TextBlock>(page).Any(x=>x.Text==SlideTitle);
        void Visible(FrameworkElement host,string label){
            var title=ThemeElements<TextBlock>(host).SingleOrDefault(t=>t.Text==SlideTitle);
            var map=ThemeElements<StoryChart>(host).SingleOrDefault(c=>c.GeometryOnly);
            bool Inside(FrameworkElement child){
                var r=child.TransformToAncestor(host).TransformBounds(new Rect(child.RenderSize));
                return r.X>=-1&&r.Y>=-1&&r.Right<=host.ActualWidth+1&&r.Bottom<=host.ActualHeight+1;
            }
            check(title is {ActualWidth:>80,ActualHeight:>10}&&Inside(title)&&
                  map is {ActualWidth:>=414,ActualHeight:>=224,Focusable:false,IsHitTestVisible:false}&&Inside(map)&&
                  AutomationProperties.GetName(map).Contains("9 格，8 条连接")&&
                  ThemeElements<Button>(host).Any(t=>(t.Content as TextBlock)?.Text=="手动画图"&&t.ActualHeight>0),label);
        }
        try{
            Reset();
            pageShot("slide-before",1366,768);
            var snapshot=State();
            var one=Shot(false);var input=JsonSerializer.Serialize(one);
            Push(Read(one));
            check(Hidden()&&input==JsonSerializer.Serialize(one)&&snapshot==State(),"首帧只等待，未改地图或读数");
            Push(Read(Shot(true)));
            check(slidePicture is {auto:false,observed:false,Here:null,nodes.Count:9,edges.Count:8,MindMap.Meter.Complete:false}&&
                  snapshot==State()&&live==null&&run.Map==null&&run.Steps.Count==0,"移动双证只读，不进入账本、当前位置或学习");
            pageShot("slide-desk",1366,768);
            Visible(page,"主窗口可见明确的只读图、标注与手画入口");
            pageShot("slide-small",950,580);
            Visible(page,"最小窗口仍可用");
            // Mount the same body used by the real floating route panel.
            Pair();
            var hud=(FrameworkElement)StoryDesk(true);
            paint(hud,1360,580,"slide-hud",96);
            Visible(hud,"浮栏路线页可见只读图");
            check(snapshot==State()&&live==null,"绘制和重新挂载不改账本");
            long at=slideBasis!.At;
            ExpireStorySlide(at+1100);
            check(slidePicture!=null,"有效期边界保留");
            ExpireStorySlide(at+1101);
            check(Hidden()&&!ThemeElements<StoryChart>(hud).Any(x=>x.GeometryOnly)&&slideBasis==null,"超时撤回两处片段");
            pageShot("slide-cleared",1366,768);
            Push(Read(Shot(false)));check(Hidden(),"超时后旧帧不计票");
            Reset();Pair();Push(Read(Shot(true)));
            check(Hidden()&&run.Map is {observed:true,nodes.Count:9}&&run.Steps.Count(s=>s.board!=null)==1,
                "停稳后原确认图接管，只有原正常入账");
            pageShot("slide-confirmed",1366,768);
            string adopted=State();Push(Read(Shot(false)));Push(Read(Shot(true)));
            check(Hidden()&&adopted==State(),"已确认路线不被拖动覆盖");
            Reset();
            var initial=State();
            var first=Shot(false);var next=At7750();
            Push(Read(first));System.Threading.Thread.Sleep(900);Push(Read(next));
            check((next.time-first.time).TotalMilliseconds==1000&&
                slidePicture is {nodes.Count:6,edges.Count:5} rest&&
                rest.nodes.Select(p=>p.type).SequenceEqual(next.nodes.Select(p=>p.type))&&
                initial==State()&&run.Map==null&&live==null,"7746 到 7750 的 1 Hz 投影只留两帧共同看见的 6 格 5 线");
            pageShot("slide-1hz",1366,768);
            check(ThemeElements<StoryChart>(page).Any(x=>x.GeometryOnly&&x.ActualHeight>0&&
                AutomationProperties.GetName(x).Contains("6 格，5 条连接")),"1 Hz 主窗呈现 6 格 5 线");
            Reset();Pair();
            var repeat=Read(slideBasis!.Raw);
            var memory=new SarkazMemory();
            memory.Observe(repeat.Map!,run,250);
            var normal=memory.Observe(repeat.Map!,run,500);
            Push(repeat);
            check(Hidden()&&run.Map?.Signature()==normal.Map?.Signature()&&
                run.Steps.All(s=>s.board?.source!="拖动片段"&&s.glimpse?.source!="拖动片段"),
                "原始输入重复时只读图撤回，常规确认逻辑与原读图路径一致");
            foreach(var kind in new[]{"切窗","进程","代次","切层","切局","挂起","手画","停用","战斗","回看","冲突","关窗"}){
                Reset();Pair();
                switch(kind){
                    case "切窗":target=b;break;
                    case "进程":target=a with{Pid=103};break;
                    case "代次":epoch++;break;
                    case "切层":run.Floor=5;break;
                    case "切局":db.NewRun();break;
                    case "挂起":focused=false;break;
                    case "手画":storyEditing=true;break;
                    case "停用":autoScan=false;break;
                    case "战斗":run.StageId="stage";break;
                    case "回看":run.Steps.Add(new(clock,"回看",4,""){glimpse=Shot(false)});break;
                    case "冲突":run.Log("已有确认路线",Shot(false));break;
                    case "关窗":target=null;break;
                }
                string prior=State();ExpireStorySlide(Environment.TickCount64);
                check(Hidden()&&slideBasis==null&&prior==State(),kind+" 立即撤回只读图");
            }
            foreach(var kind in new[]{"切窗直达","换层直达","尺寸","事件","遮挡","面板","歧义","刷新","刷新完成","资源变化","无图","旧消息","时戳重放","重复列"}){
                Reset();Pair();
                var raw=Shot(false);var frame=Read(raw);int age=0;
                switch(kind){
                    case "切窗直达":target=b;break;
                    case "换层直达":frame=Read(Shot(false,5));break;
                    case "尺寸":frame=frame with{Width=1920,Height=1080};break;
                    case "事件":frame=frame with{Event="事件"};break;
                    case "遮挡":frame=frame with{CoveredTitle=true};break;
                    case "面板":frame=frame with{MovementPanel=true};break;
                    case "歧义":frame=frame with{Ambiguous=true};break;
                    case "刷新":frame=Read(null) with{Prompt="paid"};break;
                    case "刷新完成":raw.MindMap!.Changed=true;break;
                    case "资源变化":raw.MindMap!.Meter=new(4,42,41);break;
                    case "无图":frame=Read(null);break;
                    case "旧消息":age=1150;break;
                    case "时戳重放":raw.time=slideBasis!.Raw.time;break;
                    case "重复列":foreach(var n in raw.nodes.Where(s=>s.col==2))n.type="不期而遇";break;
                }
                Push(frame,age:age);
                check(Hidden()&&run.Map==null,kind+" 无只读片段残留");
                if(kind is "事件" or "遮挡" or "面板" or "歧义" or "刷新" or "无图"){
                    Push(Read(Shot(true)));
                    check(Hidden()&&run.Map==null,kind+" 前图及无效帧不能为新片段作证");
                }
            }
            foreach(bool file in new[]{false,true}){
                Reset();Pair();
                Push(Read(Shot(false)),true,file);
                check(Hidden()&&run.Map!=null&&run.Steps.Count(s=>s.board!=null)==1,
                    (file?"导入":"手动读取")+" 只走原有确认流程");
            }
            Reset();autoScan=false;Push(Read(Shot(false)));Push(Read(Shot(true)));
            check(Hidden(),"停用自动读取时没有片段");
            Reset();Pair();WindowProblem("尺寸变化");
            check(Hidden()&&run.Map==null,"尺寸错误不续用旧图");
        }finally{
            ClearStorySlide();target=null;focused=false;
        }
    }
}
