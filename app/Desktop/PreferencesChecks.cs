using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
namespace Tide;

public sealed partial class Shell {
    sealed class DummyReview : HttpMessageHandler {
        internal bool Safe;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m,CancellationToken ct){
            string body=await m.Content!.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc=JsonDocument.Parse(body);
            Safe=m.RequestUri?.AbsoluteUri=="https://api.openai.com/v1/responses"&&m.Method==HttpMethod.Post&&
                m.Headers.Authorization?.Parameter=="unused-local-test-key"&&
                doc.RootElement.GetProperty("input").GetString()=="test"&&!doc.RootElement.GetProperty("store").GetBoolean()&&
                !body.Contains("unused-local-test-key");
            return new(System.Net.HttpStatusCode.OK){Content=new StringContent("{\"status\":\"completed\",\"model\":\"gpt-6.3-astra\",\"output\":[{\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"output_text\",\"text\":\"ok\"}]}]}")};
        }
    }
    void CheckDesk(Action<bool,string> check,Action<string,int,int> draw,Action<FrameworkElement,int,int,string,int> paint,string folder){
        if(!testing||!example||!offline)throw new InvalidOperationException("demo only");
        static IEnumerable<E> FindUI<E>(DependencyObject node)where E:DependencyObject{
            if(node is E e)yield return e;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                foreach(var v in FindUI<E>(VisualTreeHelper.GetChild(node,i)))yield return v;
        }
        void Press(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var st=Catalog.Stages.FirstOrDefault(s=>s.kind=="普通"&&Catalog.Stages.Any(u=>u.name==s.name&&u.kind=="紧急"))??Catalog.Stages[0];
        Reading SceneOf(Stage? s,bool ambiguous=false)=>new(null,s,ambiguous,"",Array.Empty<Box>(),Array.Empty<Item>(),0,1280,720);
        var frame=SceneOf(st);
        Apply(frame,false,false);check(MemoOnScreen()==null,"单帧不冒出笔记");
        Apply(frame,false,false);
        check(MemoOnScreen()==st,"自动两帧识别关卡 "+st.Label+" / "+autoPrev+" / "+run.StageId);
        paint(QuickDock(),1450,128,"dock",96);
        Apply(SceneOf(null,true),false,false);check(MemoOnScreen()==null,"模糊帧去除旧关卡");
        Apply(frame,true,true);
        check(autoPrev==""&&MemoOnScreen()==null,"导入截图不作为实战笔记凭证");
        Apply(frame,false,false);check(MemoOnScreen()==null,"导入后单次实战读图不能沿用旧帧");
        Apply(frame,false,false);check(MemoOnScreen()==st,"导入后两次独立关卡读数才能恢复实战笔记");
        if(Catalog.Topic=="blackflow"){
            check(BlackFrames.Provisional(frame,"")&&!BlackFrames.Provisional(frame,st.id)&&
                !BlackFrames.Provisional(SceneOf(st,true),"")&&!BlackFrames.Provisional(SceneOf(null),""),
                "首帧关名只申请复核，不复制输入，歧义和已有结果不加速");
        }
        Apply(frame,true,false);
        draw("stage",1366,768);
        string tag="开荒笔记 · "+st.Label;
        Button Cue(DependencyObject v)=>FindUI<Button>(v).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)==tag);
        Press(Cue(page));draw("editor",1366,768);
        TextBox Edit()=>FindUI<TextBox>(page).Single(b=>b.AcceptsTab);
        string sample="第一波先开技能\r\n留一次控制给最后一波。";
        Edit().Text=sample;
        check(MemoLine(st)=="第一波先开技能"&&ReadNote(MemoStage(st))==sample&&memoDrafts.Count==0,"手写后立即保存两行 Markdown");
        var elite=Catalog.Stages.FirstOrDefault(s=>s.name==st.name&&s.kind!=st.kind);
        if(elite!=null)check(db.NotePath(MemoStage(elite))!=db.NotePath(MemoStage(st))&&MemoLine(elite)!="第一波先开技能","同名不同难度不串笔记");
        Apply(SceneOf(null),false,false);Apply(frame,false,false);Apply(frame,false,false);
        var dock=QuickDock();paint(dock,1450,128,"recall",96);check(Cue(dock).IsEnabled,"再次识别浮栏可回看");
        Demo();Press(Cue(dock));draw("hud-note",1366,768);
        check(mode=="备忘录"&&Edit().Text==sample,"点击浮栏跳到当前关卡正文");
        sample+="\r\n留费。";Edit().Text=sample;Demo();
        check(ReadNote(MemoStage(st))==sample,"浮栏编辑后重新读取第三行");
        db.Set("notecue","0");var hidden=QuickDock();paint(hidden,1450,128,"hidden",96);
        check(!FindUI<Button>(hidden).Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)==tag),"可关闭浮栏入口");
        db.Set("notecue","1");
        optionsSection=5;Nav(5);draw("journal",1366,768);
        var entry=FindUI<Button>(page).Single(b=>FindUI<TextBlock>(b).Any(t=>t.Text==st.Label));
        Press(entry);draw("reopen",1100,660);check(Edit().Text==sample,"从历史回到原关并还原正文");
        for(int i=0;i<3;i++){
            SaveSource(i,false);sourceChoice=null;optionsSection=7;Nav(5);
            deskWindow=new Window();FillDesk();paint(deskBody,960,585,"source"+i,96);deskWindow.Close();deskWindow=null;
            check(!CanUpdate(i)&&ReleaseChannel==i,"不联网并能记住来源 "+i);
            check(FindUI<Button>(deskBody).Any(b=>!b.IsEnabled&&FindUI<TextBlock>(b).Any(t=>t.Text=="检查更新")),"未配置时禁止检查");
        }
        optionsSection=6;Nav(5);draw("api-start",1024,620);
        Button AiControl(string label)=>FindUI<Button>(page).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)==label);
        check(!FindUI<PasswordBox>(page).Single().IsEnabled&&!AiControl("测试 AI 连接").IsEnabled,"严格离线精简页不收密钥、不允许测试");
        Press(AiControl("AI 高级设置"));draw("api-advanced",1024,620);
        var aiButtons=FindUI<Button>(page).Select(b=>System.Windows.Automation.AutomationProperties.GetName(b)).Where(name=>name.StartsWith("AI 服务 · ",StringComparison.Ordinal)).ToArray();
        check(aiButtons.Length==AiProfile.Providers.Length&&AiProfile.Providers.All(name=>aiButtons.Contains("AI 服务 · "+name)),"选项只含玩家接入服务");
        Press(AiControl("AI 服务 · LM Studio"));draw("api-local",1024,620);
        check(!FindUI<PasswordBox>(page).Single().IsEnabled&&!AiControl("测试 AI 连接").IsEnabled,"严格离线时本地模型也不能测试");
        Press(AiControl("AI 服务 · OpenAI"));draw("api",1024,620);
        check(!FindUI<PasswordBox>(page).Single().IsEnabled,"离线不收密钥");
        optionsSection=1;Nav(5);draw("display",1366,768);
        check(new Emulation(32,48,true).Rect(1968,1112)==new Int32Rect(0,32,1920,1080)&&
              new Emulation(0,0,true).Rect(2560,1600)==new Int32Rect(0,80,2560,1440),"顶部/侧边工具条与上下黑边对齐");
        check(Emulation.WithinBudget(7680,4320)&&!Emulation.WithinBudget(7680,4400),"整窗像素上限");
        if(!Catalog.Sami)return;
        using var key=new System.Security.SecureString();
        foreach(char c in "unused-local-test-key")key.AppendChar(c);
        var mock=new DummyReview();
        check(DirectReview.Send(AiProfile.Default(0),key,"test",default,mock).GetAwaiter().GetResult().Success&&mock.Safe,"模拟复盘仅发确认正文");
        var next=new Version(99,1,2);
        string file="小刻的肉鸽便当-v"+next+"-Windows-x64.zip";
        string meta=JsonSerializer.Serialize(new {prerelease=false,draft=false,tag_name="v"+next,assets=new[]{new{name=file,size=304,state="uploaded",digest="sha256:"+new string('b',64),browser_download_url="https://github.com/example/repo/releases/download/v"+next+"/"+file}}});
        var github=BentoReleases.Parse(meta,0,"example/repo")!;
        check(github.Version==next&&github.Bytes==304,"GitHub 正式包限定版本和发布者");
        check(BentoReleases.Parse("{\"code\":0,\"data\":{\"version_name\":\"99.1.2\",\"url\":null}}",1,"") is {Url:null},"Mirror酱不提供下载时仅提示版本");
        bool Blocked(Action f){try{f();return false;}catch(InvalidDataException){return true;}}
        check(Blocked(()=>BentoReleases.Parse(meta.Replace("github.com","other.invalid"),0,"example/repo")),"拒绝错误的下载源");
        check(Blocked(()=>BentoReleases.Parse(meta.Replace("sha256","none"),0,"example/repo")),"拒绝没有摘要的版本");
        check(Blocked(()=>BentoReleases.Parse("{\"version_name\":\"99.1.2\",\"url\":\"https://other.invalid/example.zip\"}",2,"")),"拒绝未登记的国内下载域名");
        void Unpack(string name,bool tamper=false,string? extra=null,string? omit=null){
            using var stream=new MemoryStream();
            using(var pack=new ZipArchive(stream,ZipArchiveMode.Create,true)){
                foreach(var f in new[]{"小刻的肉鸽便当.exe","Tide.exe","Tide.dll","Tide.runtimeconfig.json","data/stages.json","data/sami/stages.json","data/sarkaz/stages.json","data/sui/stages.json",extra}.Concat(BentoReleases.RequiredPlayerFiles())){
                    if(f==null||f==omit)continue;
                    using var dst=pack.CreateEntry("小刻的肉鸽便当-v"+next+"/"+f).Open();dst.WriteByte(8);
                }
            }
            var build=github with{Bytes=stream.Length,Digest=tamper?"bad":Convert.ToHexString(SHA256.HashData(stream.ToArray()))};
            BentoReleases.Extract(build,stream,Path.Combine(folder,name),default);
        }
        Unpack("valid");
        check(Blocked(()=>Unpack("legacy",extra:"Bento.Public"))&&Blocked(()=>Unpack("partial",omit:"data/themes/ceobe/sui.png")),
              "挡住旧精简版和缺失小刻的升级包");
        check(File.Exists(Path.Combine(folder,"valid","Tide.dll")),"完整包可离线校验及解压");
        check(Blocked(()=>Unpack("tampered",true))&&Blocked(()=>Unpack("escaped",false,"../outside"))&&
              Blocked(()=>Unpack("collision",false,"tIDE.dll"))&&Blocked(()=>Unpack("records",false,"我的记录/探索.db")),"拒绝损坏、越界、重复项及夹带存档");
        var homes=new[]{"我的记录","界园-我的记录","萨米-我的记录","萨卡兹-我的记录"};
        foreach(var d in homes){
            using var seed=new Journal(Path.Combine(folder,"previous",d));
            File.WriteAllText(seed.NotePath("test"),d);seed.Set("release-channel","2");
        }
        File.WriteAllText(Path.Combine(folder,"previous","跟随游戏地图.txt"),"1");
        BentoReleases.CopyRecords(Path.Combine(folder,"previous"),Path.Combine(folder,"valid"));
        check(File.ReadAllText(Path.Combine(folder,"valid","跟随游戏地图.txt"))=="1","主题跟随设置随新版保留");
        foreach(var d in homes){
            using var copy=new Journal(Path.Combine(folder,"valid",d));
            check(File.ReadAllText(copy.NotePath("test"))==d&&copy.Setting("release-channel")=="2"&&File.Exists(Path.Combine(folder,"previous",d,"探索.db")),"保留原文件并迁移 "+d);
        }
        foreach(int w in new[]{1920,2560,3840,7680}){
            int height=w*9/16;
            var source=new DrawingVisual();
            using(var dc=source.RenderOpen()){
                dc.DrawRectangle(Brushes.DarkSlateGray,null,new Rect(0,0,w,height));
                var label=new FormattedText("探索者的银淞止境  12345",System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei UI"),w/28d,Brushes.White,1);
                dc.DrawText(label,new Point(w/5,height/3));
            }
            var rendered=new RenderTargetBitmap(w,height,96,96,PixelFormats.Pbgra32);
            rendered.Render(source);rendered.Freeze();
            var clean=new Emulation(0,0,true).Apply(rendered);
            var words=Task.Run(()=>LocalVision.Read(clean)).GetAwaiter().GetResult();
            check(string.Concat(words.Select(b=>b.text)).Contains("12345")&&words.Any(b=>b.text.Contains("探")),"合成中文数字 OCR "+w+" × "+height);
        }
    }
}
