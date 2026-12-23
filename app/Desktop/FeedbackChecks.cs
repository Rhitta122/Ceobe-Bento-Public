using System.IO.Compression;
namespace Tide;
public sealed partial class Shell {
    void CheckFeedback(Action<bool,string> ok,Action<string,int,int> draw,Action<FrameworkElement,int,int,string,int> paint,
        Action<string> tap,Func<string,Button> control,string folder){
        if(!testing||!example||!offline||SupportTrail.Live!=null)throw new InvalidOperationException("test only");
        static IEnumerable<T> All<T>(DependencyObject o)where T:DependencyObject{
            if(o is T obj)yield return obj;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)
                foreach(var kid in All<T>(VisualTreeHelper.GetChild(o,i)))yield return kid;
        }
        string before=JsonSerializer.Serialize(run);
        var trace=sandboxTrail=new SupportTrail(db.Root);
        string note=db.NotePath("模拟笔记");
        const string secret="private-example-ZZ";
        File.WriteAllText(note,secret);
        File.WriteAllText(Path.Combine(db.Root,"最近错误.txt"),secret);
        File.WriteAllText(Path.Combine(db.Root,"private.png"),secret);
        trace.Mark(Signal.Started,Skin.Id);
        Track(Signal.AttachedPC);
        Track(Signal.Opened);
        try{throw new IOException(secret+@" C:\Users\Secret\private\file.txt");}catch(IOException e){Track(Signal.CaptureFailed,e);Track(Signal.CaptureFailed,e);}
        trace.Flush();
        var first=trace.Snapshot();
        ok(first.Length==4&&first[^1].Frame!=0&&first[^1].Kind==4,"相同错误限频且记录项目方法编号");
        ok(!File.ReadAllText(Path.Combine(db.Root,SupportTrail.Log)).Contains(secret),"日志不写异常正文");
        ok(new SupportTrail(db.Root).Snapshot().SequenceEqual(first),"关闭再打开仍能回看");
        Nav(5);tap("设置 · 问题反馈");draw("empty",950,580);
        ok(optionsSection==8,"第九组设置可达");
        var selected=control("设置 · 问题反馈");
        var list=All<ScrollViewer>(page).First(s=>All<Button>(s).Contains(selected));
        var corner=selected.TranslatePoint(new Point(0,selected.ActualHeight),list);
        ok(corner.Y<=list.ActualHeight+1&&corner.Y>=selected.ActualHeight-1,"小窗口选择第九组后整行可见");
        var fields=All<TextBox>(page).Where(x=>!x.IsReadOnly).ToArray();
        fields.Single(x=>x.MaxLength==100).Text="浮栏打开后未显示本关笔记";
        fields.Single(x=>x.MaxLength==2200).Text="1. 进入作战准备页，等待关名显示。\r\n2. 按 Tab 打开浮栏。\r\n预期看到上次记录的笔记，实际没有出现入口。";
        CheckBox Attachment()=>All<CheckBox>(page).Single(q=>q.Content?.ToString()?.StartsWith("附上诊断日志",StringComparison.Ordinal)==true);
        void Include(bool selected){
            var check=Attachment();
            check.IsChecked=selected;
            check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        SupportReport Shown()=>(SupportReport)All<TextBox>(page).Single(x=>x.IsReadOnly).Tag;
        ok(Attachment().IsEnabled&&Attachment().IsChecked==false&&!includeTrace,"手动决定是否附日志，默认不勾选");
        tap("预览反馈");
        ok(Shown().LogText==""&&!Shown().Text.Contains("CaptureFailed"),"未勾选时就算存在失败事件也只预览反馈说明");
        tap("返回反馈编辑");
        string other=Catalog.Sami?"sui":"sami";
        trace.Mark(Signal.TabHelperFailed,other);
        trace.Mark(Signal.ThemeChanged);
        ok(trace.Snapshot(Skin.Id).Length==5&&trace.Snapshot().Length==6,"本主题与通用事件可见，其他主题单独保留");
        Include(true);
        draw("write",1366,768);
        tap("预览反馈");draw("preview",1366,768);
        var snapshot=Shown();
        var preview=All<TextBox>(page).Single(x=>x.IsReadOnly).Text;
        ok(preview==snapshot.Text&&snapshot.LogText.Contains("ThemeChanged")&&!snapshot.LogText.Contains("TabHelperFailed"),"导出快照与预览逐字相同，排除跨主题事件");
        ok(preview.Contains("作战准备页")&&preview.Contains("CaptureFailed")&&!preview.Contains(secret),"预览含复现步骤、错误码，无私人文件内容");
        ok(control("复制反馈报告").IsEnabled&&control("导出反馈 ZIP").IsEnabled,"报告复制和导出可用");
        ok(!control("提交渠道 · GitHub Issues").IsEnabled&&!control("提交渠道 · 国内反馈").IsEnabled,"演示预览不打开反馈网站");
        const string expectedPage="https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues/new";
        ok(SupportContact.Page(true,false,false,false)?.AbsoluteUri==expectedPage&&SupportContact.Page(false,false,false,false)==null,
            "正式模式仅启用指定仓库的 GitHub 新建 Issue 页面");
        int confirmations=0;var launches=new List<string>();
        bool Accept(Uri url){confirmations++;return url.AbsoluteUri==expectedPage;}
        SupportContact.Visit(true,true,false,false,Accept,launches.Add);
        SupportContact.Visit(true,false,true,false,Accept,launches.Add);
        SupportContact.Visit(true,false,false,true,Accept,launches.Add);
        SupportContact.Visit(false,false,false,false,Accept,launches.Add);
        ok(confirmations==0&&launches.Count==0,"严格离线、演示、测试及未配置的国内入口都不触发确认或跳转");
        SupportContact.Visit(true,false,false,false,u=>{confirmations++;return false;},launches.Add);
        ok(confirmations==1&&launches.Count==0,"取消确认不打开浏览器");
        SupportContact.Visit(true,false,false,false,Accept,launches.Add);
        ok(confirmations==2&&launches.SequenceEqual(new[]{expectedPage})&&!launches[0].Contains('?')&&!launches[0].Contains('#')
            &&!launches[0].Contains(secret)&&!launches[0].Contains(issueTitle),"确认后只传固定地址一次，未附标题、正文或诊断参数");
        ok(BentoReleases.Repository=="Rhitta122/Ceobe-Bento-Public"&&BentoReleases.MirrorResource==""&&BentoReleases.DomesticManifest=="",
            "反馈与更新入口相互独立，仅指定的 GitHub 更新源启用");
        Track(Signal.MapRead);
        string zip=Path.Combine(folder,"demo-feedback.zip");snapshot.WriteZip(zip);
        using(var archive=ZipFile.OpenRead(zip)){
            string Body(string name){using var r=new StreamReader(archive.GetEntry(name)!.Open());return r.ReadToEnd();}
            var a=Body("反馈说明.txt");var b=Body("诊断日志.txt");
            ok(archive.Entries.Count==2&&new SupportReport(a,b).Text==snapshot.Text&&!b.Contains("MapRead")&&!a.Contains(secret)
                &&!b.Contains(secret)&&!b.Contains("Users")&&!b.Contains(db.Root),"导出仅预览快照，不带其他文件或后来事件");
        }
        bool collision=false;try{snapshot.WriteZip(zip);}catch(IOException){collision=true;}
        ok(collision&&!Directory.EnumerateFiles(folder,".bento-*.tmp").Any(),"拒绝覆盖同名 ZIP 并清理临时包");
        tap("返回反馈编辑");draw("edit",1024,620);
        ok(issueTitle.Contains("浮栏")&&issueSteps.Contains("预期"),"返回后草稿保留");
        Include(false);
        tap("预览反馈");draw("plain",950,580);
        var plain=Shown();plain.WriteZip(Path.Combine(folder,"plain.zip"));
        using(var archive=ZipFile.OpenRead(Path.Combine(folder,"plain.zip")))
            ok(plain.LogText==""&&archive.Entries.Count==1&&archive.GetEntry("反馈说明.txt")!=null,"不附日志时只保留说明文件");
        tap("返回反馈编辑");tap("记录诊断日志，已开启");draw("paused",1120,640);
        Track(Signal.ReviewFailed);trace.Flush();
        var reopened=new SupportTrail(db.Root);
        ok(!trace.Enabled&&!reopened.Enabled&&reopened.Snapshot().All(e=>e.Code!=Signal.ReviewFailed),"暂停记录持久生效");
        Include(true);
        tap("清空诊断日志");trace.Flush();draw("cleared",1100,670);
        ok(!Attachment().IsEnabled&&Attachment().IsChecked==false&&!includeTrace,"清空日志同时取消本次附件选择");
        ok(trace.Snapshot().Length==0&&!File.Exists(Path.Combine(db.Root,SupportTrail.Log))&&File.ReadAllText(note)==secret&&
            File.Exists(zip)&&JsonSerializer.Serialize(run)==before,"清空只影响日志，保留笔记、战绩和已导出的文件");
        tap("记录诊断日志，已关闭");Track(Signal.Uncertain);trace.Flush();
        ok(trace.Enabled&&trace.Snapshot().Length==1,"可恢复记录");
        tap("预览反馈");
        ok(Shown().LogText==""&&!Shown().Text.Contains("Uncertain"),"开页时没有日志，稍后产生的事件不能隐式附加");
        tap("返回反馈编辑");
        deskWindow=new Window();FillDesk();paint(deskBody,940,584,"detached",96);deskWindow.Close();deskWindow=null;
        // Render the production controls offline in an unshown window with an isolated journal.
        // Never invoke a live browser, read a real clipboard, attach to a game or show the window.
        using(var fresh=new Journal(Path.Combine(folder,"issue-ui"))){
            fresh.Set("offline","0");
            var normal=new Shell(fresh,false,false,true){ShowActivated=false,ShowInTaskbar=false,
                optionsSection=8,issueTitle="示例 · 浮栏中的关卡笔记",issueSteps="已在本地预览。请在粘贴前检查所有公开内容。"};
            try{
                normal.Nav(5);
                var surface=(FrameworkElement)normal.Content;
                Button Find(string label)=>All<Button>(surface).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)==label);
                void ShowPreview(string key){
                    paint(surface,1366,768,key+"-form",96);
                    Find("预览反馈").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    paint(surface,1366,768,key,96);
                }
                ShowPreview("github");
                var gh=Find("提交渠道 · GitHub Issues");
                ok(!normal.IsLoaded&&gh.IsEnabled&&gh.ActualWidth>0&&gh.ToolTip?.ToString()==expectedPage&&
                    !Find("提交渠道 · 国内反馈").IsEnabled,"正式界面可见并启用指定 Issues 入口，国内入口保持关闭");
                normal.offline=true;normal.Nav(5);ShowPreview("github-offline");
                ok(!normal.IsLoaded&&!Find("提交渠道 · GitHub Issues").IsEnabled&&Find("复制反馈报告").IsEnabled&&
                    Find("导出反馈 ZIP").IsEnabled,"正式界面严格离线时禁用 GitHub 并保留本地导出");
            }finally{normal.Close();}
        }
        CheckIssueCenter(ok,draw,tap,control,folder);
        if(!Catalog.Sami)return;
        string filtered=SupportReport.Clean("CDK: test-secret-123\r\napi_key=xyz\r\nmail@test.invalid\r\nsk-dummy1234567\r\nhttps://example.invalid/?k=key\r\nC:\\Users\\Guest\\demo\r\n需要帮助");
        ok(!filtered.Contains("secret")&&!filtered.Contains("invalid")&&!filtered.Contains("xyz")&&!filtered.Contains("Users")
            &&!filtered.Contains("dummy")&&filtered.Contains("需要帮助"),"手写文字中过滤常见密钥、完整链接、邮箱和 Windows 路径");
        string pasted=SupportReport.Clean("我的UID：123456789\n{\"api_key\":\"small\"}\nA\u200bPI-key：private\n账号：word\n手机号13812345678\n路径 /Users/test\nBearer\tshort\n邮箱：人@example.test\n测试 4 层，行动力 0\n㐀🙂");
        ok(new[]{"12345678","small","private","word","138","Users","short","example"}.All(x=>!pasted.Contains(x))
            &&pasted.Contains("测试 4 层，行动力 0")&&pasted.Contains("㐀🙂"),"过滤中文标识、粘贴的字段、隐藏分隔符与个人目录，保留层数、余额和表情");
        ok(SupportReport.Clean("\u202e密码：a\u2028正常\nC:\\Users\\a")=="[敏感字段已隐藏]\r\n正常\r\n[已隐藏]","双向控制符和非标准换行先处理后过滤");
        ok(SupportContact.Github("owner/project")?.Host=="github.com"&&SupportContact.Github("../x")==null&&SupportContact.Github("owner/a?x")==null
            &&SupportContact.Domestic("https://example.invalid/form")!=null&&SupportContact.Domestic("http://example.invalid/")==null&&SupportContact.Domestic("https://a@b.test/")==null
            &&SupportContact.Domestic("https://a.test/?key=secret")==null,"反馈地址限定 HTTPS，禁用凭据和动态参数");
        string lab=Path.Combine(folder,"lab");Directory.CreateDirectory(lab);
        string file=Path.Combine(lab,SupportTrail.Log);
        File.WriteAllText(file,"{ damaged");
        var events=new SupportTrail(lab);
        ok(events.Unsaved&&events.Snapshot().Length==0,"损坏日志不会阻塞启动");
        int size=SupportTrail.Limit;
        for(int i=0;i<32;i++){
            events.Mark(i%2==0?Signal.StageRead:Signal.MapRead);events.Flush();
            ok(new SupportTrail(lab).Snapshot().Length==i+1,"连续写入立即读回 "+(i+1));
        }
        for(int i=0;i<size+9;i++)events.Mark(i%2==0?Signal.Opened:Signal.Hidden);
        events.Flush();
        ok(events.Snapshot().Length==size&&new SupportTrail(lab).Snapshot().Length==size,"超过上限自动轮换");
        var old=events.Snapshot()[0] with {At=DateTimeOffset.UtcNow.AddDays(-8).ToUnixTimeSeconds()};
        File.WriteAllText(file,JsonSerializer.Serialize(new[]{old,old with{At=DateTimeOffset.UtcNow.ToUnixTimeSeconds(),Code=(Signal)9000}}));
        ok(new SupportTrail(lab).Snapshot().Length==0,"过期及无效事件隔离");
        var unwritable=new SupportTrail(Path.Combine(lab,"missing","directory"));
        unwritable.Mark(Signal.StartupError);unwritable.Flush();
        ok(unwritable.Unsaved&&unwritable.Snapshot().Length==1&&!unwritable.SetEnabled(false),"目录不可写时内存预览仍可用");
        unwritable.Mark(Signal.AttachedWindow);unwritable.Flush();
        ok(!unwritable.Enabled&&unwritable.Snapshot().Length==1,"无法写入偏好时本次会话先暂停");
        var live=new SupportTrail(lab);
        Parallel.For(0,48,k=>live.Mark(Signal.Opened, k%2==0?"sami":"sui"));
        live.Flush();
        ok(live.Snapshot().Length>0&&new SupportTrail(lab).Snapshot().SequenceEqual(live.Snapshot()),"多线程并发写入后文件与事件快照一致");
        live.Clear();live.Flush();
        ok(live.Snapshot().Length==0&&!File.Exists(file),"清空后未完成的落盘任务不会恢复旧事件");
        events.SetEnabled(false);
        var data=Path.Combine(lab,"萨米-我的记录","笔记");Directory.CreateDirectory(data);
        foreach(string name in new[]{"反馈说明.txt","最近错误.txt",SupportTrail.Log,"feedback.zip"})File.WriteAllText(Path.Combine(data,name),secret);
        File.WriteAllText(Path.Combine(data,"应该保留.md"),"模拟笔记");
        string migrated=Path.Combine(folder,"newversion");Directory.CreateDirectory(migrated);
        BentoReleases.CopyRecords(lab,migrated);
        ok(!new SupportTrail(migrated).Enabled&&!File.Exists(Path.Combine(migrated,SupportTrail.Log)),"新版本保留关闭偏好，不迁移事件");
        var kept=Directory.GetFiles(Path.Combine(migrated,"萨米-我的记录","笔记"));
        ok(kept.Length==1&&Path.GetFileName(kept[0])=="应该保留.md"&&File.ReadAllText(kept[0])=="模拟笔记","笔记内夹带的旧错误、报告、压缩包和日志不进入新版");
        File.WriteAllText(Path.Combine(lab,SupportTrail.Pref),"true\n"+secret);
        string malformed=Path.Combine(folder,"malformed");Directory.CreateDirectory(malformed);
        BentoReleases.CopyRecords(lab,malformed);
        ok(File.ReadAllText(Path.Combine(malformed,SupportTrail.Pref)).Trim()=="false","跨版本仅传递布尔偏好，损坏偏好保守关闭");
    }
}
