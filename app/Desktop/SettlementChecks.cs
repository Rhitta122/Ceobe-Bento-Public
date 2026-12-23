namespace Tide;
public sealed partial class Shell
{
    void CheckResultFlow(string folder,SettlementVision.Hit won,SettlementVision.Hit lost,Action<bool,string> check){
        var root=(FrameworkElement)Content;
        static IEnumerable<T> All<T>(DependencyObject p)where T:DependencyObject{
            if(p is T hit)yield return hit;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(p);i++)
                foreach(var child in All<T>(VisualTreeHelper.GetChild(p,i)))yield return child;
        }
        void Draw(string label,FrameworkElement? view=null,int w=1366,int h=768){
            view??=root;
            view.Measure(new Size(w,h));view.Arrange(new Rect(0,0,w,h));view.UpdateLayout();
            var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            img.Render(view);LocalVision.Save(img,Path.Combine(folder,label+".png"));
        }
        bool Has(FrameworkElement view,bool result)=>All<Image>(view).Any(i=>i.Source==BentoArt(result)&&i.ActualHeight>0);
        var latch=new SettlementGate();
        check(!latch.Observe(won,0,1)&&!latch.Observe(won,25,1)&&!latch.Observe(lost,470,1)
            &&!latch.Observe(lost,4600,1)&&!latch.Observe(lost,5100,2)
            &&!latch.Observe(lost with{Y=lost.Y+28},5650,2),"过快、冲突、过时、换局和位置突变不确认");
        check(!latch.Observe(null,5900,2)&&!latch.Observe(won,6600,2)&&latch.Observe(won,7050,2),"空帧中断，连续两帧重新确认");
        check(!latch.Observe(won,7600,3)&&!latch.Observe(won,8200,3),"残留旧结算不会写入新一局");
        long stamp=10000;
        bool Frame(SettlementVision.Hit? hit)=>ObserveResult(hit,stamp+=500,run.Id,null);
        var original=JsonSerializer.Serialize(run);
        check(testing&&!example&&target==null&&automaticResults&&autoScan,"隔离档，官服模式默认开启，未挂接窗口");
        Nav(5);optionsSection=1;Nav(5);Draw("settings",null,950,580);
        check(All<TextBlock>(root).Any(t=>t.Text=="自动识别结算"),"小窗口可见设置项");
        ToggleSettlement();
        check(!Frame(won)&&!Frame(won)&&!run.Done&&db.Setting("bento-auto")=="0","关闭自动结算不写入");
        ToggleSettlement();
        autoScan=false;check(!Frame(won)&&!Frame(won)&&!run.Done,"关闭自动读取不写入");autoScan=true;
        Nav(BentoIndex);
        check(!Frame(won)&&!Frame(won)&&!run.Done,"手动结算页优先");
        Nav(HomeIndex);
        Frame(won);InterruptSettlement();Frame(won);
        check(!run.Done,"切走游戏中断连续计数");
        var other=won with{Topic=Skin.Id=="sami"?"sui":"sami"};
        Frame(other);Frame(other);Frame(null);
        check(JsonSerializer.Serialize(run)==original,"异主题不写本局");
        MainRoute();
        foreach(bool victory in new[]{true,false}){
            string tag=victory?"win":"loss";
            var hit=victory?won:lost;
            Frame(null);Frame(null);
            check(Frame(hit)&&!run.Done&&Frame(hit)&&run.Done&&run.Cleared==victory&&run.Score==null,
                tag+" 自动确认、未推断分数");
            Draw(tag);
            check(OnHome&&Has(root,victory)&&run.Steps.Last().text.StartsWith("自动结算"),tag+" 切换首页表情并记录来源");
            var hud=Hud();Draw(tag+"-hud",hud,1600,900);
            check(Has(hud,victory),tag+" 浮栏表情");
            check(Sightline().Contains(Outcome(run)),tag+" 浮栏同步显示结果");
            using(var saved=new Journal(db.Root))
                check(saved.Current.Done&&saved.Current.Cleared==victory,tag+" 落盘复读");
            int steps=run.Steps.Count;
            Frame(hit);Frame(hit);Frame(victory?lost:won);Frame(victory?lost:won);
            check(run.Steps.Count==steps&&run.Cleared==victory,tag+" 不重复记录或覆盖");
            Undo();Frame(hit);Frame(hit);
            check(JsonSerializer.Serialize(run)==original,tag+" 撤销后持续停留不会重新触发");
        }
        FinishBento(7,false,true);Frame(null);Frame(null);Frame(won);Frame(won);
        check(run.Cleared==false&&run.Score==7,"手动结算优先");
        check(target==null&&panel==null&&!floating,"隔离测试未连接实战");
    }
    static void CheckSettlement(string dest,string[] args,Action<bool,string> check,List<string> log){
        string? samples=args.Length>=4?args[3]:null;
        var errors=new List<string>();
        void Expect(bool ok,string note){if(ok)check(true,note);else errors.Add(note);}
        var times=new List<double>();
        SettlementVision.Hit? Read(BitmapSource x,string label){
            var watch=Stopwatch.StartNew();var match=SettlementVision.Detect(x);
            times.Add(watch.Elapsed.TotalMilliseconds);
            log.Add($"{label} {match} {times.Last():0.0}ms");return match;
        }
        // Render at several PC client sizes in memory. These are component
        // fixtures built from references, not independent gameplay samples.
        static BitmapSource Sample(BitmapSource tile,int width,int height,double zoom,double center,double y,
                BitmapSource? other=null,double opacity=1){
            var visual=new DrawingVisual();
            double k=Math.Min(width/1280d,height/720d);
            using(var dc=visual.RenderOpen()){
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(79,43,51),Color.FromRgb(13,25,46),61),null,new Rect(0,0,width,height));
                void Draw(BitmapSource a,double top){
                    double sw=a.PixelWidth*zoom*k;
                    dc.DrawImage(a,new Rect(width*.5+center*k-sw*.5,(height-720*k)*.5+top*k,sw,a.PixelHeight*zoom*k));
                }
                dc.PushOpacity(opacity);Draw(tile,y);dc.Pop();
                if(other!=null)Draw(other,150);
            }
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(visual);bmp.Freeze();return bmp;
        }
        BitmapSource Ref(string t,bool won)=>LocalVision.Load(Path.Combine(Catalog.Base,"vision","settlement",t+(won?"-clear.png":"-loss.png")));
        foreach(string topic in ExpeditionSkin.Keys){
            Catalog.Set(topic);
            var archive=Path.Combine(dest,topic);
            Directory.CreateDirectory(archive);
            using var journal=new Journal(Path.Combine(archive,"isolated"),SeedExample);
            var app=new Shell(journal,true,false,true){ShowActivated=false,ShowInTaskbar=false};
            var matched=new Dictionary<bool,SettlementVision.Hit>();
            foreach(bool won in new[]{true,false}){
                var tile=Ref(topic,won);
                foreach(var (width,height,zoom,dx,y) in new[]{(1280,720,1d,0,33),(1366,768,1d,9,40),(1920,1080,1d,-21,20),
                    (1920,1080,.9,17,15),(1600,900,.95,4,28),(2560,1080,1d,-8,23),(1024,768,1d,0,30),
                    (960,540,1d,0,20),(1280,720,1.1,32,21),(640,360,1d,0,31)}){
                    string name=$"{topic} {won} {width}x{height} {zoom}";
                    var f=Sample(tile,width,height,zoom,dx,y,null,.92);
                    var hit=Read(f,name);
                    Expect(hit.HasValue&&hit.Value.Topic==topic&&hit.Value.Clear==won,name);
                    if(hit.HasValue&&width==1280&&zoom==1)matched[won]=hit.Value;
                }
                Expect(Read(Sample(tile,1280,720,1,0,334),"center")==null,topic+" 画面中段标题不判 "+won);
                Expect(Read(Sample(tile,1280,720,1,0,30,null,.14),"faded")==null,topic+" 淡入不判 "+won);
            }
            Expect(Read(Sample(Ref(topic,false),1280,720,1,0,8,Ref(topic,true)),"conflict")==null,topic+" 冲突标题不判");
            if(samples!=null){
                var battle=LocalVision.Load(Path.Combine(samples,"negatives",topic+"-battle.png"));
                Expect(Read(Sample(battle,1280,720,1,0,40),"battle")==null,topic+" 战斗中断图案不判");
            }
            if(matched.Count==2)app.CheckResultFlow(archive,matched[true],matched[false],check);
            app.Close();
        }
        if(samples!=null){
            foreach(string file in new[]{"ref-15977.png","ref-16192.png"})
                Expect(Read(LocalVision.Load(Path.Combine(samples,file)),file)==null,file+" 单关及升级页不判");
            var debug=LocalVision.Load(Path.Combine(samples,"ref-17519.png"));
            var game=new CroppedBitmap(debug,new Int32Rect(70,295,1706,960));game.Freeze();
            Expect(Read(game,"public-17519") is {Topic:"sarkaz",Clear:true},"萨卡兹实拍「憧憬未来」与调查目标分别判断");
            string dir=Path.Combine(samples,"field");
            if(Directory.Exists(dir))foreach(string file in Directory.GetFiles(dir,"*.png")){
                var label=Path.GetFileName(file);
                Expect(Read(LocalVision.Load(file),label)==null,label+" 非结算");
            }
        }
        log.Add($"count {times.Count} median {times.OrderBy(x=>x).ElementAt(times.Count/2):0.0} ms");
        File.WriteAllLines(Path.Combine(dest,"matches.txt"),log);
        if(errors.Count>0)throw new Exception(string.Join(" | ",errors));
    }
}
