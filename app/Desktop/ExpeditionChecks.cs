using System.Windows.Automation;
using System.Windows.Controls.Primitives;
namespace Tide;
public sealed partial class Shell
{
    // Regression check for the shipped illustrations. Coordinates refer to the
    // source PNG, not the display size. Also inspect the pose in the UI proof.
    static void CheckGuideOutline(CeobeFace face,Action<bool,string> check){
        var crop=face.Art as CroppedBitmap??throw new InvalidDataException("缺少小刻主题图");
        var src=new FormatConvertedBitmap(crop.Source,PixelFormats.Bgra32,null,0);
        int stride=src.PixelWidth*4;
        var pixels=new byte[stride*src.PixelHeight];
        src.CopyPixels(pixels,stride,0);
        var box=crop.SourceRect;
        bool clear=true;
        for(int y=0;y<src.PixelHeight;y++)for(int x=0;x<src.PixelWidth;x++){
            if(x>=box.X+2&&x<box.X+box.Width-2&&y>=box.Y+2&&y<box.Y+box.Height-2)continue;
            if(pixels[y*stride+4*x+3]>=32)clear=false;
        }
        if(!face.Id.StartsWith("alt-",StringComparison.Ordinal)){
            check(clear&&src.PixelWidth==627&&src.PixelHeight==627,"四宫格分图完整，裁框留白 "+face.Name);
            return;
        }

        // Trace the outer edge across the tongue. An inward step in the old
        // art was fully opaque, so testing the alpha channel alone missed it.
        var (left,top,width,height)=face.Id switch{
            "alt-sami"=>(495,721,65,80),"alt-sui"=>(490,683,70,80),
            "alt-sarkaz"=>(524,688,70,80),"alt-blackflow"=>(546,739,32,36),
            _=>throw new InvalidDataException("未定义嘴部检查范围")
        };
        check(src.PixelWidth==1254&&src.PixelHeight==1254,"主题立绘与检查坐标一致");
        int[] edge=new int[height];
        for(int y=0;y<height;y++){
            int x=0;
            for(;x<width;x++){
                int p=(top+y)*stride+4*(left+x);
                if(pixels[p+3]>=240&&pixels[p+2]<120&&pixels[p+1]<78&&pixels[p]<74)break;
            }
            edge[y]=x;
        }
        check(edge.All(x=>x<width)&&Enumerable.Range(8,height-16)
            .All(y=>2*edge[y]-edge[y-8]-edge[y+8]<=2),"嘴角左缘连续，舌头交界无内凹折口");
        check(clear,"星光款的可见边缘在裁框内留有余量");
    }
    static IEnumerable<E> ThemeElements<E>(DependencyObject o)where E:DependencyObject{
        if(o is E matched)yield return matched;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++){
            foreach(var obj in ThemeElements<E>(VisualTreeHelper.GetChild(o,i)))yield return obj;
        }
    }
    // Noninteractive, isolated visual checks. Never connect to a game, send a
    // global key, or reuse a real journal when building a gallery.
    internal static int ReviewThemes(string[] args){
        string dest=Path.GetFullPath(args[1]);
        if(Directory.Exists(dest)||File.Exists(dest))return 3;
        Directory.CreateDirectory(dest);
        var report=new List<string>();
        var timings=new List<string>();
        var watch=Stopwatch.StartNew();
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        UseTheme(app);
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        void Check(bool pass,string text){
            if(!pass)throw new InvalidOperationException(Catalog.Topic+"   "+text);
            report.Add("通过  "+Catalog.Topic+"   "+text);
        }
        static IEnumerable<E> All<E>(DependencyObject o)where E:DependencyObject=>ThemeElements<E>(o);
        try{
            if(args.Contains("lunch")||args.Contains("relic")){
                if(args.Contains("relic"))RelicAudit.RunAll(Check,dest);
                else LunchChecks.Verify(Check);
                File.WriteAllLines(Path.Combine(dest,"ui-tests.txt"),report);
                timings.Add($"四主题规则 {watch.ElapsedMilliseconds} ms");
                File.WriteAllLines(Path.Combine(dest,"timings.txt"),timings);
                return 0;
            }
            if(args.Contains("settlement")){
                CheckSettlement(dest,args,Check,timings);
                File.WriteAllLines(Path.Combine(dest,"ui-tests.txt"),report);
                File.WriteAllLines(Path.Combine(dest,"timings.txt"),timings);
                return 0;
            }
            if(args.Contains("handoff")){
                ReviewSwitches(dest,Check,timings);
                File.WriteAllLines(Path.Combine(dest,"ui-tests.txt"),report);
                File.WriteAllLines(Path.Combine(dest,"timings.txt"),timings);
                return 0;
            }
            if(args.Contains("film")){RenderMotionDemo(dest);return 0;}
            bool brief=args.Contains("quick");
            if(args.Contains("motion")){
                ReviewInteraction(dest,Check);
                File.WriteAllLines(Path.Combine(dest,"ui-tests.txt"),report);
                return 0;
            }
            static Reading Probe(params string[] words)=>new(null,null,false,"",
                words.Select((s,i)=>new Box(s, i==0?619:125+(i-1)*204,i==0?38:220+i*43,80,21)).ToArray(),Array.Empty<Item>(),0,1280,720);
            var proof=new[]{
                ("sami",Probe("积冰岩骸","紧急作战","凶戾的预感")),
                ("sarkaz",Probe("灰铸迷城","思维边界","不期而遇")),
                ("blackflow",Probe("血色空脉","曲折密道","得偿所愿"))};
            foreach(var (expected,test) in proof){
                var marker=ExpeditionFollow.Detect(test);
                var watchMap=new ExpeditionFollow();
                Check(marker?.Topic==expected,"区域和节点共同定位 "+expected);
                Check(!watchMap.Push(marker,100)&&!watchMap.Push(marker,150)&&watchMap.Push(marker,2010),"独立读图间隔与两次一致 "+expected);
                Check(!watchMap.Push(marker,3000)&&!watchMap.Push(null,3400)&&!watchMap.Push(marker,5500)&&!watchMap.Push(marker,19000),"缺读和超时清空候选 "+expected);
                Check(ExpeditionFollow.Detect(test with{Ambiguous=true})==null&&ExpeditionFollow.Detect(test with{Prompt="结算"})==null,"歧义和事件不触发 "+expected);
            }
            var a=ExpeditionFollow.Detect(proof[0].Item2);
            var b0=ExpeditionFollow.Detect(proof[1].Item2);
            var seq=new ExpeditionFollow();
            Check(!seq.Push(a,500)&&!seq.Push(b0,3500)&&!seq.Push(a,6400),"交替主题不切换");
            Check(ExpeditionFollow.Detect(Probe("初霜湖泽","先行一步","作战"))==null,"通用节点不足以判定");
            Check(ExpeditionFollow.Detect(Probe("积冰岩骸","思维边界","凶戾的预感"))==null,"跨主题证据冲突时弃权");
            Check(ExpeditionFollow.Detect(Probe("积冰岩骸","紧急作战","凶戾的预感","选择窗口"))==null,"助手界面的完整标题不触发联动");
            Check(ExpeditionFollow.Detect(proof[0].Item2 with{Words=proof[0].Item2.Words.Append(new Box("血色空脉",534,30,94,24)).ToArray()})==null,"多区域标题弃权");
            var startMap=new Board{ok=true,auto=true,template="sarkaz",floor=9,
                MindMap=new SarkazMap{Meter=new Mind(0,4,19),Captured=true},
                nodes=new(){new(){col=0,row=3,x=.3,y=.45,type="安全的角落"},
                    new(){col=1,row=2,x=.65,y=.36,type="诡意行商"},new(){col=1,row=4,x=.65,y=.53,type="诡意行商"}},
                edges=new(){new[]{0,1},new[]{0,2}}};
            var startWords=new Box[]{new("0诡谲断章",594,17,116,23),new("思绪",615,683,41,20),new("思维负荷",728,683,68,16)};
            var openingRead=Probe() with{Words=startWords};
            bool Seen(Reading r)=>ExpeditionFollow.StoryIdentity(r,startMap) is {Topic:"sarkaz",Region:"诡谲断章"};
            Check(Seen(openingRead)&&startMap.Here==null&&startMap.Distance(1)==null,"萨卡兹未落位时只认主题，不推定玩家所在格");
            Check(Seen(openingRead with{Words=new Box[]{new("Ω诡谲断章",595,17,116,23),startWords[1],startWords[2]}}),"Ω 标题保留原义");
            Check(!Seen(openingRead with{Words=startWords.Skip(1).ToArray()}),"无区域不以页脚猜主题");
            Check(!Seen(openingRead with{Words=startWords.Take(2).ToArray()}),"缺思维负荷不切换未定位地图");
            Check(!Seen(openingRead with{Words=startWords.Append(new Box("积冰岩骸",550,25,110,25)).ToArray()}),"萨卡兹定位前拒绝冲突标题");
            Check(!Seen(openingRead with{Words=startWords.Append(new Box("预览浮栏",111,301,60,18)).ToArray()}),"跟随拒绝助手读数");
            Check(!Seen(openingRead with{Prompt="确认"})&&!Seen(openingRead with{Ambiguous=true}),"切换确认框或歧义不认图");
            startMap.MindMap.Meter=new Mind(null,4,19);
            Check(!Seen(openingRead),"未定位时构想缺读不切换");
            startMap.MindMap.Meter=new Mind(0,4,19);
            startMap.inferred.Add(new[]{0,2});
            Check(!Seen(openingRead),"未定位时推断连线不作主题凭证");
            startMap.inferred.Clear();startMap.edges.RemoveAt(1);
            Check(!Seen(openingRead),"连线不足不推定区段");
            if(args.Contains("signals")){
                foreach(string file in args.Skip(Array.IndexOf(args,"signals")+1)){
                    var (note,result)=Task.Run(async()=>{
                        var image=LocalVision.Load(file);
                        var words=await LocalVision.Read(image);
                        var raw=new Reading(null,null,false,"",words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight);
                        var clue=await ExpeditionFollow.Probe(image,raw,"blackflow");
                        return(raw,clue);
                    }).GetAwaiter().GetResult();
                    string label=Path.GetFileNameWithoutExtension(file);
                    var record=$"{Path.GetFileName(Path.GetDirectoryName(file))}/{label}  {result?.Topic??"弃权"}  {result?.Region??"—"}  {note.Words.Length}";
                    report.Add(record);
                    if(label=="sarkaz-synthetic"){
                        Check(result?.Topic=="sarkaz"&&result.Value.Region=="灰铸迷城","合成图萨卡兹区域与完整地图");
                    }else if(label is "16591-0" or "18405-0" or "l3" or "sarkaz-map13526"){
                        string to=label switch{"l3"=>"blackflow","sarkaz-map13526"=>"sarkaz",_=>"sami"};
                        string region=to switch{"blackflow"=>"血色空脉","sarkaz"=>"诡谲断章",_=>"积冰岩骸"};
                        Check(result?.Topic==to&&result.Value.Region==region,"实图主题与区域 "+label);
                        string previous=Catalog.Topic;
                        try{
                            foreach(var from in ExpeditionSkin.Keys.Where(k=>k!=to)){
                                Catalog.Set(from);
                                var (hint,primary)=Task.Run(async()=>{
                                    var image=LocalVision.Load(file);
                                    var first=await SamiScale.ReadAsync(image,0,false);
                                    return(await ExpeditionFollow.Probe(image,first,from),first);
                                }).GetAwaiter().GetResult();
                                report.Add($"读图 {from} → {label}  {hint?.Topic??"弃权"}  {hint?.Region??"—"}  字段 {primary.Words.Length}  地图 {primary.Map?.template??"—"}  关名 {primary.Match?.name??"—"}  事件 {primary.Event}  歧义 {primary.Ambiguous}");
                                Check(hint?.Topic==to&&hint.Value.Region==region,"按当前主题的完整读图流程复核 "+label);
                            }
                            if(to=="sarkaz"){
                                Catalog.Set("sarkaz");
                                var reread=Task.Run(()=>SamiScale.ReadAsync(LocalVision.Load(file),0,false)).GetAwaiter().GetResult();
                                Check(reread.Map is {floor:9,Here:null,edges.Count:2,nodes.Count:3,MindMap.Meter:{Ideas:0,Weight:4,Capacity:19}}
                                    &&reread.Map.nodes.Count(n=>n.type=="诡意行商")==2&&reread.Map.Distance(1)==null,"切回萨卡兹后重读三格两线和负荷，位置依然留空");
                            }
                        }finally{Catalog.Set(previous);}
                    }else Check(result==null,"助手截图不切换 "+label);
                }
                StoryVision.Close().GetAwaiter().GetResult();
                File.WriteAllLines(Path.Combine(dest,"ui-tests.txt"),report);File.WriteAllLines(Path.Combine(dest,"timings.txt"),timings);return 0;
            }
            if(args.Contains("statement"))CheckEarlyStatement(dest,Check);
            var sample=args.Where(ExpeditionSkin.Keys.Contains).ToArray();
            foreach(var topic in sample.Length==0?ExpeditionSkin.Keys:sample){
                Catalog.Set(topic);
                string folder=Path.Combine(dest,topic);
                Directory.CreateDirectory(folder);
                using var db=new Journal(Path.Combine(folder,"example"),SeedExample);
                bool detached=args.Contains("tab-aid")||args.Contains("story-slide");
                var win=new Shell(db,true,!detached,true,detached){ShowActivated=false,ShowInTaskbar=false};
                var root=(FrameworkElement)win.Content;
                string original=JsonSerializer.Serialize(win.run);
                var skin=win.Skin;
                void Paint(FrameworkElement ui,int w,int h,string label,int density=96){
                    var tick=watch.ElapsedMilliseconds;
                    if(ui!=root)System.Windows.Documents.TextElement.SetFontFamily(ui,win.FontFamily);
                    ui.Measure(new Size(w,h));ui.Arrange(new Rect(0,0,w,h));ui.UpdateLayout();
                    var bmp=new RenderTargetBitmap((int)(w*density/96d),(int)(h*density/96d),density,density,PixelFormats.Pbgra32);
                    bmp.Render(ui);
                    // A non-empty TextBlock can still render blank in a scaled Viewbox.
                    if(label is "home" or "cute-home" or "starlight" && w==1366&&h==768&&density==96){
                        int InkCount(Int32Rect rect,bool light){
                            int stride=rect.Width*4;
                            var rgba=new byte[stride*rect.Height];
                            bmp.CopyPixels(rect,rgba,stride,0);int count=0;
                            for(int p=0;p<rgba.Length;p+=4){
                                if(light?rgba[p]>230&&rgba[p+1]>230&&rgba[p+2]>230:
                                         rgba[p]<85&&rgba[p+1]<85&&rgba[p+2]<85)count++;
                            }
                            return count;
                        }
                        Check(InkCount(new Int32Rect(713,214,495,54),true)>900&&
                              InkCount(new Int32Rect(717,350,76,54),false)>100,"首页标题与区域数字可见 "+label);
                    }
                    timings.Add($"{topic} {label} {w}x{h} {density} dpi {watch.ElapsedMilliseconds-tick} ms");
                    LocalVision.Save(bmp,Path.Combine(folder,label+".png"));
                }
                void Page(string key,int width=1366,int height=768)=>Paint(root,width,height,key);
                Button Control(string key)=>All<Button>(root).FirstOrDefault(b=>AutomationProperties.GetName(b)==key)??throw new InvalidOperationException("找不到按钮 "+key);
                void Tap(string key){root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();var b=Control(key);Check(b.IsEnabled&&b.ActualWidth>0&&b.ActualHeight>0,"可用入口 "+key);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
                Check(skin.Id==topic&&win.OnHome,"启动入口");
                if(args.Contains("decisions13")){
                    RouteDecisionChecks13.Check(Check);
                    ShopFixChecks13.Run(Check);
                    win.CheckShopFix13(Check);
                    win.CheckMarketSwitch13(Check);
                    PickDecision13Checks.Run(Check);
                    DecisionChecks13.Run(Check);
                    win.Close();continue;
                }
                if(args.Contains("story-slide")){if(Catalog.Sarkaz)win.CheckStorySlide(Check,Paint,Page);win.Close();continue;}
                if(args.Contains("statement")){win.CheckStatement(folder,Check,Paint,Page,Tap);win.Close();continue;}
                if(args.Contains("notices")){win.CheckNotices(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("folio")){
                    foreach(var (i,key) in new[]{(HomeIndex,"home"),(1,"stage"),(2,"bag"),(3,"memo"),(4,"records"),(5,"settings")}){
                        win.Nav(i);
                        Page(key);
                        foreach(var (w,h,scale) in new[]{(950,580,96),(1280,720,144)}){
                            Paint(root,w,h,key+(scale==96?"-small":"-150"),scale);
                            Check(win.page.ActualWidth>0 && win.page.ActualHeight>0 &&
                                (i==HomeIndex?win.OnHome:win.selectedRail?.ActualWidth>0),$"{key} 可见，导航同步 {w}×{h} {scale}dpi");
                            if(i==3){
                                var edit=All<TextBox>(win.page).Single(x=>x.AcceptsReturn);
                                Check(edit.ActualWidth>w*.6&&edit.ActualHeight>70&&!edit.IsReadOnly,"笔记可写，编辑区未被标题挤掉");
                            }
                            if(i==1){
                                var field=All<TextBox>(win.page).First();
                                Check(field.ActualWidth>150,"搜索栏有足够输入空间");
                            }
                            if(i==4){
                                var turn=Control("转折复盘 · 打开");
                                var rect=turn.TransformToAncestor(root).TransformBounds(new Rect(turn.RenderSize));
                                Check(turn.IsEnabled&&rect.Width>60&&rect.Right<=w&&rect.Left>=0,"转折复盘在窗口内");
                                turn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
                                var back=Control("转折复盘 · 返回");
                                Check(back.IsEnabled&&back.ActualWidth>0,"可以退出转折复盘");
                                back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                Check(win.currentPage==4&&win.turns==null&&original==JsonSerializer.Serialize(win.run),"返回个人数据，本局未变化");
                            }
                        }
                    }
                    foreach(string tab in new[]{"识图与浮栏","本局参数","数据与隐私","学习与检验","开荒笔记","AI 接入中心","版本更新","问题反馈","主题与外观"}){
                        Tap("设置 · "+tab);
                        root.Measure(new Size(950,580));root.Arrange(new Rect(0,0,950,580));root.UpdateLayout();
                        var idx=win.optionsSection;
                        Check(idx>=0&&idx<9&&All<TextBlock>(win.page).Count(t=>t.Text==tab)>=2,"设置分栏与标题一致 "+tab);
                        if(idx>=7)Page("option-"+idx,950,580);
                    }
                    Check(original==JsonSerializer.Serialize(win.run)&&win.target==null,"六页浏览未改变演示局或连接游戏");
                    win.Close();continue;
                }
                if(args.Contains("shuffle")){
                    Page("random");
                    var first=win.CurrentFace;
                    var picks=win.FaceChoices.ToArray();
                    Check(win.CuteMode&&win.RandomFaces&&picks.Length==25&&picks.Contains(first)&&first.Art!=null,"默认随机选取本主题 25 款");
                    var cycle=new HashSet<string>{first.Id};
                    for(int n=1;n<picks.Length;n++){
                        win.NextFace();var next=win.CurrentFace;
                        Check(next.Art!=null&&picks.Contains(next)&&cycle.Add(next.Id)&&win.RandomFaces,"一轮不重样 "+n);
                    }
                    Check(cycle.SetEquals(picks.Select(p=>p.Id)),"遍历两张专属形象和二十三张漫画");
                    var previous=win.CurrentFace;
                    Tap("小刻换一张");Page("next");
                    Check(win.CurrentFace!=previous&&win.RandomFaces,"跨轮不连抽相同形象");
                    var daily=win.CurrentFace;
                    win.Nav(5);Page("settings");Page("settings-small",950,580);
                    win.OpenHome();win.OpenHome();Check(daily==win.CurrentFace,"往返设置和刷新保持稳定");
                    Tap("切换向导");Tap("切换向导");Check(win.CurrentFace==daily,"隐藏再显示不消耗序列");
                    db.NewRun();win.OpenHome();Check(win.CurrentFace!=daily,"新一局重新抽取");
                    var last=win.CurrentFace;
                    using(var other=new Journal(db.Root)){
                        var fresh=new Shell(other,true,true,true){ShowActivated=false,ShowInTaskbar=false};
                        Check(fresh.RandomFaces&&fresh.CurrentFace!=last,"重进主题延续未展示队列");
                        fresh.Close();
                    }
                    win.Nav(5);Tap("随机展示，已开启");
                    Check(!win.RandomFaces&&win.CurrentFace==last,"关闭随机时固定眼前这张");
                    Tap("随机展示，已关闭");
                    var resumed=win.CurrentFace;
                    Check(win.RandomFaces&&resumed!=last,"重新开启随机后换一张");
                    Tap("小刻表情 · "+resumed.Label);
                    Check(!win.RandomFaces&&win.CurrentFace==resumed,"点选高亮形象也能固定");
                    Tap("小刻表情 · 打盹");
                    var saved=db.Setting("ceobe-shuffle");
                    db.NewRun();win.OpenHome();Check(!win.RandomFaces&&win.CurrentFace.Id=="6313-2-4"&&db.Setting("ceobe-shuffle")==saved,"固定漫画不会被新局替换");
                    win.Nav(5);Tap("向导形象 · 经典立绘");win.OpenHome();
                    using(var other=new Journal(db.Root)){
                        var known=new Shell(other,true,true,true){ShowActivated=false,ShowInTaskbar=false};
                        Check(!known.CuteMode&&!known.RandomFaces&&known.CurrentFace.Id=="6313-2-4","保留已有经典与固定漫画偏好");
                        known.Close();
                    }
                    db.Set("ceobe-style","cute");db.Set("ceobe-face","");db.Set("ceobe-shuffle","../bad|invalid");
                    win.rolled=null;win.OpenHome();
                    Check(picks.Contains(win.CurrentFace)&&!db.Setting("ceobe-shuffle").Contains("bad"),"异常序列只从本主题白名单重新选取");
                    win.Close();continue;
                }
                if(args.Contains("ai")){win.CheckAi(folder,Check,Page,Paint,args.Contains("loopback"));win.Close();continue;}
                if(args.Contains("resource-feed")){
                    win.optionsSection=7;win.Nav(5);Page("updates-choice",950,580);
                    Tap("版本更新 · 资源更新");Page("updates-resource",950,580);
                    Check(win.showResources&&!win.ResourceOnline&&win.pantry.Source.Pin==""&&!win.pantry.Source.Auto,"默认未绑定，不启动资源下载");
                    Tap("版本更新 · 程序更新");Page("updates-program",950,580);
                    Check(!win.showResources&&win.localPackage==null,"切回程序更新未预置任何 ZIP");
                    win.VerifyFood(folder,Check);
                    Paint(win.FoodPanel(),546,452,"resource-panel");
                    win.Close();continue;
                }
                if(args.Contains("portable")){win.CheckPortable(folder,Check,Page,Paint);win.Close();continue;}
                if(args.Contains("feedback")){
                    win.CheckFeedback(Check,Page,Paint,Tap,Control,folder);win.Close();continue;
                }
                if(args.Contains("desk")){win.CheckDesk(Check,Page,Paint,folder);win.Close();continue;}
                if(args.Contains("basket")){win.CheckBasket(Check,Page,Tap);win.Close();continue;}
                TextBox FieldBox(string key){
                    root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();
                    return All<TextBox>(root).FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetName(b)==key)??throw new InvalidOperationException("缺少输入 "+key);
                }
                if(args.Contains("relic-ui")||args.Contains("pantry-budget")||args.Contains("margin")){
                    if(args.Contains("margin"))win.VerifyMargin(Check,Page,Tap,FieldBox);
                    else if(args.Contains("pantry-budget"))win.VerifyBudget(Check,Page,Tap,FieldBox);
                    else win.VerifyRelicDesk(Check,Page,Tap,FieldBox);
                    win.Close();continue;
                }
                if(args.Contains("tab-aid")){
                    win.CheckTabAid(Check,(id,w,h)=>Paint(root,w,h,id,id.EndsWith("-150")?144:96),Tap,Control,(u,w,h,id)=>Paint(u,w,h,id));
                    win.Close();continue;
                }
                if(args.Contains("spending")){
                    win.CheckDecisions(Check,(id,w,h)=>Paint(root,w,h,id,id.EndsWith("-150")?144:96),Tap);
                    win.Close();continue;
                }
                if(args.Contains("links")){
                    win.CheckLinks(Check,(id,w,h)=>Paint(root,w,h,id),Tap);
                    win.Close();continue;
                }
                if(args.Contains("receipts")){
                    win.CheckReceipts(Check,(id,w,h)=>Paint(root,w,h,id),Tap);
                    win.Close();continue;
                }
                if(args.Contains("glyph")){
                    win.CheckGlyphs(Check,(id,w,h)=>Paint(root,w,h,id),Tap);
                    win.Close();continue;
                }
                if(args.Contains("chain")){
                    win.CheckChain(Check,(id,w,h)=>Paint(root,w,h,id,id.EndsWith("-150")?144:96),Tap);
                    win.Close();continue;
                }
                if(args.Contains("border")){
                    win.CheckBorderOption(Check,Page,Tap,Control);
                    win.Close();continue;
                }
                if(args.Contains("counter")){
                    win.CheckCounter(Check,Page,Tap);
                    win.Close();continue;
                }
                if(args.Contains("counter-probe")){
                    win.ProbeShop(folder,args.Last(),Check,Page);
                    win.Close();continue;
                }
                if(args.Contains("held")||args.Contains("held-sample")){
                    win.CheckHeld(Check,Page,Tap,args.Contains("held-sample")?args[^2]:null,args.Contains("held-sample")?args.Last():null);
                    win.Close();continue;
                }
                if(args.Contains("xp-branch")){
                    win.CheckBattleEstimate(Check,Page,Tap,folder);
                    win.Close();continue;
                }
                if(args.Contains("live-hud")){win.CheckWallet(Check,Page);win.Close();continue;}
                if(args.Contains("hud-replay")){win.ReplayHud(folder,args.Last(),Check);win.Close();continue;}
                if(args.Contains("expansion-primer")){win.CheckOpeningWindow(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("forest-return")){win.CheckForestReturn(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("field-triggers")){FieldTriggerChecks.Run(Check);win.Close();continue;}
                if(args.Contains("arbor")){if(Catalog.Sui)win.CheckArbor(Check,Page,Tap,folder);win.Close();continue;}
                if(args.Contains("sweep-guide")){win.CheckSweepGuide(Check,Paint,Page,Tap);win.Close();continue;}
                if(args.Contains("recall-sweep")){win.CheckRecallSweep(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("duo-window")){win.CheckDuoWindow(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("chase-window")){win.CheckChaseWindow(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("sale-window")){win.CheckSaleWindow(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("ticket-grid")){win.CheckTicketGrid(Check);win.Close();continue;}
                if(args.Contains("snow-route")){win.CheckSnowRoute(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("spent-ticket")){win.CheckSpentTicket(Check,Page,Tap);win.Close();continue;}
                if(args.Contains("first-store")){
                    if(args.Contains("store-trace"))win.CheckStoreTrace(Check,folder,args.Last());
                    else win.CheckFirstStore(Check,(u,w,h,id)=>Paint(u,w,h,id));
                    win.Close();continue;
                }
                if(args.Contains("sea-shift")){
                if(args.Contains("shift-trace"))win.TraceSeaShift(Check,folder,args.Last());
                else win.CheckSeaShift(Check);
                win.Close();continue;
            }
            if(args.Contains("grid-sweep")){
                    win.CheckAtlas(Check,Page,Tap,folder,args);
                    win.Close();continue;
                }
                if(args.Contains("panorama")){
                    win.CheckPanorama(Check,Page,Tap,folder,args);
                    continue;
                }
                if(args.Contains("recall")){
                    win.CheckRecall(Check,Page,Tap);
                    win.Close();continue;
                }
                if(args.Contains("formation")){
                    win.CheckFormationPage(Check,(id,w,h)=>Paint(root,w,h,id,id.EndsWith("-150")?144:96),Tap);
                    win.Close();continue;
                }
                if(args.Contains("horizon")){
                    win.CheckHorizon(Check,(id,w,h)=>Paint(root,w,h,id,id.EndsWith("-150")?144:96),Tap);
                    win.Close();continue;
                }
                if(args.Contains("atlas")){
                    win.CheckAtlasUi(Check,(id,w,h)=>Paint(root,w,h,id,id.EndsWith("-150")?144:96),Tap,name=>All<Button>(root).Any(b=>AutomationProperties.GetName(b)==name),
                        key=>Paint(win.DemoHud(),1600,900,key),args.Contains("fast"));
                    win.Close();continue;
                }
                if(args.Contains("relay")){
                    win.CheckRelay(Check,Page,Tap);
                    win.Close();continue;
                }
                if(args.Contains("swap-seats")){
                    win.CheckSeats(Check,Page,Tap);
                    win.Close();continue;
                }
                if(args.Contains("drop-plan")){
                    win.CheckLanding(Check,Page,Tap);
                    win.Close();continue;
                }
                if(args.Contains("boss-prep")){
                    win.CheckCounters(Check,Page,Tap);
                    win.Close();continue;
                }
                if(args.Contains("turns")){
                    win.CheckTurns(Check,Page,Tap,name=>All<Button>(root).Any(b=>AutomationProperties.GetName(b)==name));
                    win.Close();continue;
                }
                if(args.Contains("crosspaths")){
                    win.CheckCrosspaths(Check,Page,Tap,FieldBox);win.Close();continue;
                }
                if(args.Contains("hedges")){
                    win.CheckHedges(Check,Page,Tap);win.Close();continue;
                }
                if(args.Contains("fork")){
                    win.CheckFork(Check,Page,Tap,name=>All<Button>(root).Any(b=>AutomationProperties.GetName(b)==name));
                    win.Close();continue;
                }
                if(args.Contains("waves")){
                    win.CheckWaves(Check,Page,Tap,name=>All<Button>(root).Any(b=>AutomationProperties.GetName(b)==name));
                    win.Close();continue;
                }
                if(args.Contains("contact")){
                    win.CheckContact(Check,Page,Tap,name=>All<Button>(root).Any(b=>AutomationProperties.GetName(b)==name));
                    win.Close();continue;
                }
                if(args.Contains("hope-plan")){
                    win.CheckHope(Check,Page,Tap,name=>All<Button>(root).Any(b=>AutomationProperties.GetName(b)==name));
                    win.Close();continue;
                }
                if(args.Contains("lunch-ui")){
                    win.CheckLunchUi(Check,Page,Tap,name=>All<Button>(root).Any(b=>AutomationProperties.GetName(b)==name));
                    win.Close();continue;
                }
                if(args.Contains("variants")){
                    if(Catalog.Sami){
                        win.CheckVariants(Check,Page,Tap);
                        if(args.Contains("samples"))win.CheckSamples(Check,Page,Path.Combine(dest,"..","review"));
                        if(args.Contains("field"))win.CheckField(Check,Page,dest);
                        if(args.Contains("support"))win.CheckSupport(Check,Page,dest);
                        if(args.Contains("trace"))win.CheckBranchTrace(Check,Page,dest);
                    }
                    else Check(win.LiveVariant()=="","非萨米不提示萨米变体");
                    win.Close();continue;
                }
                if(args.Contains("endings")){
                    win.CheckEndings(Check,Page,Tap);
                    win.Close();
                    continue;
                }
                if(args.Contains("bento")){
                    win.CheckBento(folder,Check,Page,Tap);
                    win.Close();
                    continue;
                }
                Check(ExpeditionSkin.Artwork(topic)!=null&&ExpeditionSkin.Artwork("guide-"+topic)!=null,"独立场景与向导");
                Check(C(Mint)==C(skin.Accent)&&Equals(app.Resources["ThemeAccent"],C(Mint)),"主题强调色和交互资源一致");
                Page("home");
                bool HasGuide()=>All<Image>(root).Any(i=>AutomationProperties.GetName(i)=="小刻（刻俄柏）"&&
                    ReferenceEquals(i.Source,ExpeditionSkin.Artwork("guide-"+topic))&&!i.IsHitTestVisible&&i.ActualHeight>0);
                bool HasName()=>All<TextBlock>(root).Any(t=>t.Text=="小刻");
                var initialFace=win.CurrentFace;
                Check(win.CuteMode&&win.RandomFaces&&initialFace.Art!=null&&HasName()&&
                    All<Image>(root).Any(i=>i.Source==initialFace.Art),"新档案首页默认随机可爱小刻");
                win.OpenHome();Check(win.CurrentFace==initialFace,"首页重绘不换表情");
                win.Nav(5);Page("random-settings");Tap("向导形象 · 经典立绘");win.OpenHome();Page("classic-home");
                Check(HasGuide()&&HasName(),"小刻立绘、主题与名牌");
                void CheckPortrait(){
                    var g=All<Image>(root).Single(i=>AutomationProperties.GetName(i)=="小刻（刻俄柏）");
                    var source=(BitmapSource)g.Source;
                    var pos=g.TransformToAncestor((Canvas)g.Parent).TransformBounds(new Rect(g.RenderSize));
                    Check(source.PixelWidth>=950&&source.PixelHeight>=1300&&g.Stretch==Stretch.Uniform
                        &&Math.Abs(g.ActualWidth/g.ActualHeight-(double)source.PixelWidth/source.PixelHeight)<.002
                        &&pos.Left>=0&&pos.Right<=660&&pos.Top>=0&&pos.Bottom>=725,
                        "首页竖版原比例，避开导航并延展至画面底部");
                }
                CheckPortrait();
                Tap("进入探索地图");Page("map");
                Check(!win.OnHome&&win.currentPage==0,"进入主题地图");
                win.Demo();Paint(win.DemoHud(),1600,900,"hud");
                Check(win.previewHud,"Tab 预览开启");
                win.TogglePanel("地图");Paint(win.DemoHud(),1600,900,"hud-map");
                win.Demo();Check(!win.previewHud&&win.currentPage==0,"退出浮层保持页面");
                if(!brief){
                    void Layout(FrameworkElement element,double w=1366,double h=768){
                        element.Measure(new Size(w,h));element.Arrange(new Rect(0,0,w,h));element.UpdateLayout();
                    }
                    Layout(root);
                    var map=win.run.Map!;
                    if(Catalog.Sui){
                        var expected=map.floor>8?"烛火   "+Num(GardenData.Candle(win.run,map))+"     伺烛客   "+GardenPlan.Active(win.run,true).Length:
                            "票券手记   "+Num(GardenData.Ticket(win.run))+"     预留   "+(win.Garden.Reserve??0);
                        Check(All<TextBlock>(root).Any(t=>t.Text==expected),"界园按常规和残识地图显示对应的当前资源");
                    }else Check(All<TextBlock>(root).Any(t=>t.Text==skin.KeyResource||t.Text.StartsWith(skin.KeyResource+"·")),"本主题的关键资源可见");
                    var start=map.nodes.FindIndex(q=>q.current);
                    // A residual map can have a gate and no live player location. Probe
                    // the grid from that gate, without inferring or setting a position.
                    if(Catalog.Sui&&map.floor>8&&start<0){
                        start=map.nodes.FindIndex(n=>n.type=="起点");
                        Check(start>=0&&map.Here==null&&Control(GardenData.At(map,start)).ActualWidth>0,"残识起点可见，未标作玩家当前位置");
                    }
                    int right=ExpeditionCursor.Step(map,start,System.Windows.Input.Key.Right);
                    Check(start>=0&&right>=0&&map.nodes[right].col>map.nodes[start].col,"键盘向右浏览下一列");
                    if(Catalog.Sami){
                        int down=ExpeditionCursor.Step(map,start,System.Windows.Input.Key.Down);
                        int up=ExpeditionCursor.Step(map,down,System.Windows.Input.Key.Up);
                        Check(up==start&&down!=start&&map.edges.Count(e=>SamiLinks.IsVertical(map,e))==2,"示例有两条竖路，查看后仍在原格");
                    }
                    if(Catalog.Sarkaz){
                        Check(MindInk(new Mind(3,12,15))==Mint&&MindInk(new Mind(4,16,15))==Amber&&MindInk(new Mind(3,24,15))==Red&&MindInk(default)==Sub,"负荷状态含缺读，不补猜数");
                        var chart=All<StoryChart>(root).First();
                        var sc=new StoryChart(map,null,win.StoryEnv).Scroller();Layout(sc,312,230);
                        var bars=All<ScrollBar>(sc).Where(q=>q.ActualWidth>0&&q.ActualHeight>0).ToArray();
                        var track=bars.Single(x=>x.Orientation==Orientation.Horizontal);
                        var tall=bars.Single(x=>x.Orientation==Orientation.Vertical);
                        Check(chart.Focusable&&track.Track.Orientation==Orientation.Horizontal&&!track.Track.IsDirectionReversed&&track.ActualWidth>200&&track.Track.Thumb.ActualWidth>18&&tall.Track.IsDirectionReversed&&tall.ActualHeight>100,"滚动条方向、拖块尺寸及焦点");
                        sc.ScrollToHorizontalOffset(69);Layout(sc,312,230);
                        Check(sc.ScrollableWidth>70&&Math.Abs(sc.HorizontalOffset-69)<1&&ExpeditionCursor.Tap(new Point(),new Point(1,1))&&!ExpeditionCursor.Tap(new Point(),new Point(70,0)),"长图可横移，拖动不算点击");
                    }
                    var motionBox=new Border();
                    Transit.Enabled=false;Transit.Enter(motionBox,true);
                    Check(!motionBox.HasAnimatedProperties,"关闭动效时直接响应");
                    win.RestoreTransitions();
                    if(Transit.Animate){Transit.Enter(motionBox,true);Check(motionBox.HasAnimatedProperties,"启用动效时播放切换");}
                    win.Demo();
                    var dock=win.QuickDock();Layout(dock,1450,120);
                    var actions=All<Button>(dock).Where(b=>dockOrder.Contains(AutomationProperties.GetName(b))).ToArray();
                    Check(actions.Length==7&&actions.All(b=>b.ActualWidth>=40&&b.ActualHeight>=34),"浮栏七个固定图标");
                    double[] Pos()=>actions.Select(b=>b.TransformToAncestor(dock).Transform(new Point()).X).ToArray();
                    var xs=Pos();
                    string Text()=>string.Join("|",All<TextBlock>(dock).Select(t=>t.Text));
                    var saved=Text();
                    bool safe=true;
                    foreach(var action in actions){
                        action.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseEnterEvent});
                        Layout(dock,1450,120);
                        safe &= saved!=Text()&&Pos().SequenceEqual(xs);
                        action.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseLeaveEvent});
                        Layout(dock,1450,120);
                        safe &= saved==Text()&&Pos().SequenceEqual(xs);
                    }
                    Check(safe,"七次悬停提示切换、复原，图标不跳位");
                    win.TogglePanel("地图");win.BackFromPreview();
                    Check(win.previewHud&&win.mode=="","第一层返回只收面板");
                    win.BackFromPreview();Check(!win.previewHud&&win.currentPage==0,"第二层返回原页");
                    Page("small-map",950,580);
                    win.OpenHome();Page("small-home",950,580);
                    Check(HasGuide()&&HasName(),"紧凑首页小刻向导");
                    CheckPortrait();
                    Tap("切换向导");Page("scenery");
                    Check(!win.showNavigator&&!HasGuide()&&!HasName(),"隐藏向导");
                    win.GuideSwitch();Page("restored");
                    Check(win.showNavigator&&HasGuide()&&HasName(),"恢复向导");
                    if(Catalog.Sami){win.SwitchSky();Page("night");win.SwitchSky();}
                    Tap("进入关卡");Page("stage");
                    Check(win.currentPage==1,"专属关卡");
                    foreach(int i in new[]{2,3,4,5}){win.Nav(i);Page(new[]{"bag","memo","records","settings"}[i-2]);}
                    Tap("设置 · 识图与浮栏");Page("settings-overlay",950,580);
                    Tap("设置 · 本局参数");Tap("设置 · 数据与隐私");Tap("设置 · 学习与检验");
                    var review=TopicReview.Read(topic);
                    Check(win.optionsSection==4&&review?.Valid(topic)==true&&TopicReview.Read("../")==null,"核验记录只读当前主题");
                    Check(!review!.Valid(topic=="sami"?"sui":"sami")&&!(review with{Proof="缺失"}).Valid(topic),"核验记录拒绝串题和残缺来源");
                    Page("topic-review",950,580);Tap("设置 · 主题与外观");
                    Check(win.optionsSection==0,"所有设置分组可往返");
                    Tap("界面动效，已开启");Check(!Transit.Enabled&&db.Setting("motion")=="0","减少动效设置可保存");
                    Tap("界面动效，已关闭");Check(Transit.Enabled&&db.Setting("motion")=="1","恢复动效");
                    Check(!win.CuteMode&&CeobeFace.Resolve(topic,"../sami")==CeobeFace.For(topic)&&
                        ExpeditionSkin.Artwork("ceobe/../sami")==null,"切换经典后保留，未知表情回退主题且拒绝路径");
                    Tap("向导形象 · 可爱小刻");
                    Check(win.RandomFaces&&win.CurrentFace==initialFace,"切换经典后可返回同一张随机形象");
                    Tap("随机展示，已开启");Check(!win.RandomFaces&&win.CurrentFace==initialFace,"关闭随机可固定当前形象");
                    Tap("随机展示，已关闭");Check(win.RandomFaces&&win.CurrentFace!=initialFace,"重开随机时换一张");
                    Tap("小刻表情 · "+win.CurrentFace.Label);
                    Check(!win.RandomFaces,"点选同一张也可固定");
                    Tap("小刻表情 · 主题款");Page("cute-settings");Page("cute-settings-small",950,580);
                    var picks=win.FaceChoices.ToArray();
                    foreach(var f in picks)CheckGuideOutline(f,Check);
                    Check(win.CuteMode&&win.CurrentFace.Id==topic&&picks.Length==25&&picks.Select(f=>f.Id).Distinct().Count()==25&&picks.All(f=>
                        Control("小刻表情 · "+f.Label).ActualWidth>=46),"紧凑设置可选两款主题和二十三张漫画重绘");
                    bool IsCute(CeobeFace f)=>All<Image>(root).Any(i=>AutomationProperties.GetName(i)=="小刻（刻俄柏）"&&
                        ReferenceEquals(i.Source,f.Art)&&i.ActualHeight>0&&i.Stretch==Stretch.Uniform&&!i.IsHitTestVisible);
                    win.OpenHome();Page("cute-home");Page("cute-small",950,580);
                    Check(IsCute(picks[0])&&HasName()&&!HasGuide(),"首页显示专属小刻");
                    if(Catalog.Sami){win.SwitchSky();Page("cute-night");win.SwitchSky();}
                    Tap("切换向导");Page("cute-off");
                    Check(!win.showNavigator&&!IsCute(picks[0])&&!HasName()&&
                        !All<Button>(root).Any(b=>AutomationProperties.GetName(b)=="小刻换一张"),"隐藏时同步收起表情入口");
                    Tap("切换向导");Layout(root);Check(IsCute(picks[0]),"恢复可爱小刻");
                    for(int n=1;n<=picks.Length;n++){
                        Tap("小刻换一张");Layout(root);
                        var pick=picks[n%picks.Length];
                        Check(IsCute(pick)&&pick.Art?.IsFrozen==true&&db.Setting("ceobe-face")==pick.Id,"轮换及记住 "+pick.Name);
                        if(n==1)Page("starlight");
                        if(Catalog.Sami&&n>=2&&n<picks.Length)Page("face-"+pick.Id,950,580);
                    }
                    win.Nav(5);Tap("小刻表情 · 星光款");Check(win.CurrentFace==picks[1],"切换星光款");
                    Tap("小刻表情 · 接住啦");Check(win.CurrentFace==picks.Last(),"可直接选择第三排最后一张");
                    Tap("小刻表情 · 打盹");Page("cute-picked");
                    using(var reopened=new Journal(db.Root)){
                        Check(reopened.Setting("ceobe-style")=="cute"&&reopened.Setting("ceobe-face")=="6313-2-4",
                            "从本主题记录重新读取形象和表情");
                    }
                    Tap("向导形象 · 经典立绘");win.OpenHome();Layout(root);
                    Check(HasGuide()&&!win.CuteMode,"经典立绘可恢复");
                    win.Nav(5);Tap("向导形象 · 可爱小刻");win.OpenHome();Layout(root);
                    Check(win.CurrentFace.Id=="6313-2-4"&&IsCute(win.CurrentFace),"记住上次选择的漫画表情");
                    win.Nav(5);Tap("小刻表情 · 主题款");Tap("向导形象 · 经典立绘");
                    Check(!win.CuteMode&&win.CurrentFace.Id==topic,"可恢复主题款和经典模式");
                    win.MainDraft();Page("draft");
                    if(Catalog.Sui)Check(win.currentPage==0&&win.gardenTab==2,"界园专属抓位");
                    else if(Catalog.Sami||Catalog.Sarkaz)Check(win.currentPage==0&&(Catalog.Sami?win.iceTab==4:win.storyTab==3),"主题专属抓位");
                    else Check(win.currentPage==2&&win.bagTab==1,"零件箱");
                    win.MainRoute();win.Demo();win.TogglePanel("藏品");Paint(win.DemoHud(),1600,900,"hud-bag");
                    win.TogglePanel("计算器");Paint(win.DemoHud(),1280,720,"hud-calc");
                    win.Demo();win.OpenHome();Paint(root,1140,732,"highdpi",144);
                    var cycles=new List<double>();
                    for(int j=0;j<9;j++){
                        long startTime=Stopwatch.GetTimestamp();
                        win.Demo();Layout(root);
                        cycles.Add(1000.0*(Stopwatch.GetTimestamp()-startTime)/Stopwatch.Frequency);
                        win.Demo();Layout(root);
                    }
                    cycles.Sort();
                    timings.Add($"{topic} warm-preview-layout n=9 median {cycles[4]:F1} ms max {cycles[8]:F1} ms");
                    win.OpenHome();Tap("预览浮栏");
                    Check(win.previewHud&&win.OnHome,"直接从首页预览");
                    win.Demo();
                    using var empty=new Journal(Path.Combine(folder,"empty"));
                    var clean=new Shell(empty,true,false,true){ShowActivated=false,ShowInTaskbar=false};
                    var blank=(FrameworkElement)clean.Content;
                    Paint(blank,1366,768,"new");Paint(blank,950,580,"new-small");
                    clean.MainRoute();Paint(blank,950,580,"new-map");
                    Check(clean.run.Map==null&&clean.run.Steps.Count==0,"新档案无示例地图或对局");
                    clean.OpenHome();clean.Demo();Paint(clean.DemoHud(),1600,900,"new-hud");
                    clean.Demo();clean.Close();
                    win.RestoreTransitions();
                }
                Check(win.target==null&&win.panel==null&&!win.floating,"测试没有连接游戏或启动真实浮栏");
                var after=JsonSerializer.Serialize(win.run);
                if(after!=original){
                    File.WriteAllText(Path.Combine(folder,"before.json"),original);File.WriteAllText(Path.Combine(folder,"after.json"),after);
                    File.AppendAllText(Path.Combine(dest,"changed.log"),topic+Environment.NewLine);
                }else Check(true,"纯导航不改本局");
                win.Close();
            }
            if(!brief&&sample.Length==0&&!args.Contains("bento")){
                string cross=Path.Combine(dest,"cross");
                var visits=new Dictionary<string,string>();
                Shell? old=null;Journal? prior=null;
                foreach(var topic in new[]{"sami","sarkaz","blackflow","sui","sami","blackflow","sarkaz","sui","sami"}){
                    var watchSwitch=Stopwatch.StartNew();
                    Catalog.Set(topic);
                    var db=new Journal(Path.Combine(cross,topic),SeedExample);
                    if(!visits.ContainsKey(topic))visits.Add(topic,JsonSerializer.Serialize(db.Current));
                    var next=new Shell(db,true,true,old?.OnHome??true){ShowActivated=false,ShowInTaskbar=false};
                    if(old!=null){
                        next.RestoreSection(old);
                        old.Close();prior!.Dispose();
                        Check(next.previewHud&&next.mode=="地图"&&next.OnHome,"切换保留首页的地图预览");
                        var layer=(FrameworkElement)next.Content;
                        layer.Measure(new Size(1280,720));layer.Arrange(new Rect(0,0,1280,720));layer.UpdateLayout();
                        var names=All<Border>(layer).Select(x=>AutomationProperties.GetName(x)).ToArray();
                        Check(names.Contains(next.Skin.Name+" · 地图")&&next.Skin.Id==topic&&Equals(app.Resources["ThemeAccent"],C(next.Skin.Accent)),"浮栏与主题资源同步更换");
                        timings.Add($"switch {old.Skin.Id}-{topic} preview+map {watchSwitch.ElapsedMilliseconds} ms");
                        next.BackFromPreview();next.BackFromPreview();
                    }
                    Check(visits[topic]==JsonSerializer.Serialize(next.run)&&next.target==null,"复用同主题独立记录，不串档");
                    next.Demo();next.TogglePanel("地图");
                    old=next;prior=db;
                }
                old!.Close();prior!.Dispose();
                var interrupted=Path.Combine(cross,"interrupted");
                bool threw=false;
                try{
                    using var broken=new Journal(interrupted,z=>{
                        z.Set("landing","0");z.Current.Floor=4;z.Save();throw new InvalidOperationException("cancel");
                    });
                }catch(InvalidOperationException e)when(e.Message=="cancel"){threw=true;}
                using var check=new Journal(interrupted);
                Check(threw&&check.Setting("landing","1")=="1"&&check.Current.Floor==0&&check.Current.Id==1,"建档中断后回滚，重开无半份设置或地图");
            }
            File.WriteAllLines(Path.Combine(dest,"ui-tests.txt"),report);File.WriteAllLines(Path.Combine(dest,"timings.txt"),timings);
            return File.Exists(Path.Combine(dest,"changed.log"))?2:0;
        }catch(Exception e){
            File.WriteAllLines(Path.Combine(dest,"ui-tests.partial.txt"),report);File.WriteAllText(Path.Combine(dest,"ui-error.txt"),e.ToString());return 1;
        }
    }
}
