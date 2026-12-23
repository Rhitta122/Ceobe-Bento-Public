using System.IO.Compression;
using System.Net.Http;
using System.Net;
using System.Threading;
namespace Tide;

public sealed partial class Shell {
    void CheckIssueCenter(Action<bool,string> ok,Action<string,int,int> draw,Action<string> tap,Func<string,Button> button,string folder){
        if(!testing||!offline||!example)throw new InvalidOperationException();
        void Refuse(Action a,string reason){
            bool refused=false;
            try{a();}catch(Exception){refused=true;}
            ok(refused,reason);
        }
        ok(SupportContact.IssuesRepository==IssueTransport.Repo&&IssueTransport.Repo!=BentoReleases.Repository,"反馈与程序更新使用各自仓库");
        NewFeedback();Nav(0);draw("home-feedback",950,580);tap("打开问题反馈中心");
        ok(optionsSection==8,"标题栏直达反馈中心");
        var demo=new DrawingVisual();
        using(var gfx=demo.RenderOpen()){
            gfx.DrawRectangle(Brushes.DarkSlateGray,null,new Rect(0,0,480,180));
            gfx.DrawEllipse(Brushes.Aquamarine,null,new Point(64,90),32,32);
            gfx.DrawRectangle(Brushes.WhiteSmoke,null,new Rect(135,68,288,12));
            gfx.DrawRectangle(Brushes.Aquamarine,null,new Rect(135,104,164,12));
        }
        var screen=new RenderTargetBitmap(480,180,96,96,PixelFormats.Pbgra32);screen.Render(demo);
        using var buf=new MemoryStream();
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(screen));png.Save(buf);
        var extra=Encoding.UTF8.GetBytes("private-file-marker");
        var photo=IssuePhoto.Compress(buf.ToArray().Concat(extra).ToArray());
        ok(photo.Width==480&&photo.Height==180&&photo.Bytes.Length<=19500&&!Encoding.ASCII.GetString(photo.Bytes).Contains("private-file-marker"),"仅渲染图像，剥离尾随数据");
        ok(IssuePhoto.Unpack(photo.Packet).Bytes.SequenceEqual(photo.Bytes),"截图由本机还原到预览的同一张图");
        Refuse(()=>IssuePhoto.Unpack("https://example.invalid/image.png"),"截图查看器拒绝外链");
        Refuse(()=>IssuePhoto.Compress(Encoding.UTF8.GetBytes("not-an-image-1")),"拒绝伪装图片");
        Refuse(()=>IssueDraft.ScriptText(new byte[]{1,0,0,3}),"拒绝二进制脚本");
        Refuse(()=>IssueDraft.ScriptText(Encoding.UTF8.GetBytes(new string(System.Security.Cryptography.PemEncoding.Write("RSA PRIVATE KEY",Array.Empty<byte>())))),"拒绝私钥");
        Refuse(()=>IssueDraft.ScriptText(Encoding.UTF8.GetBytes(new string('x',6001))),"过长脚本不截断发送");
        Refuse(()=>IssueDraft.PickedFile(Path.Combine(folder,"bad.exe"),false),"拒绝可执行附件");
        var sample=Path.Combine(folder,"test-only.lua");
        File.WriteAllText(sample,"-- DEMO\napi_key='Secret-One'\nclient_secret='Secret-Two'\nprint(42)\n-- 10.4.5.6 @team\n~~~\n<img src=x>");
        var script=IssueDraft.ScriptText(IssueDraft.PickedFile(sample,false));
        ok(script.Contains("print(42)")&&!script.Contains("Secret-")&&!script.Contains("10.4.5.6")&&!script.Contains("@team"),"脚本脱敏及提及过滤");
        issueTitle="示例 · 战后奖励未更新";issueSteps="在战后画面打开浮栏，列表仍显示上一局的奖励。";includeTrace=true;
        scriptExcerpt=script;feedbackImage=photo;Nav(5);draw("with-files",950,580);
        var snapshot=MakeReport(true);
        var draft=IssueDraft.Freeze(snapshot,reportId);
        ok(draft.Body.Contains("\n    <img src=x>")&&draft.Body.Contains(photo.Packet)&&draft.Body.Contains("print(42)")&&!draft.Body.Contains(sample),"代码作为文本显示，附件不泄漏路径");
        tap("预览反馈");draw("with-files-preview",1366,768);draw("preview-compact",950,580);
        var loginButton=button("登录 GitHub");
        var centerLogin=loginButton.TranslatePoint(new Point(0,loginButton.ActualHeight),page);
        ok(centerLogin.Y<=page.ActualHeight&&centerLogin.Y>0,"小窗预览可见登录操作");
        ok(!loginButton.IsEnabled&&button("放大反馈截图").IsEnabled,"本机预览保留图片，演示禁止登录");
        var path=Path.Combine(folder,"with-files.zip");snapshot.WriteZip(path);
        using(var archive=ZipFile.OpenRead(path)){
            ok(archive.Entries.Count==4&&archive.GetEntry("复现脚本.txt")!=null&&archive.GetEntry("截图.jpg")?.Length==photo.Bytes.Length,"ZIP 按选择添加两份附件，脚本为文本");
        }
        tap("返回反馈编辑");tap("移除复现脚本");tap("移除反馈截图");
        var plain=IssueDraft.Freeze(MakeReport(false),reportId);
        ok(!plain.Body.Contains("print(42)")&&!plain.Body.Contains("BENTO-JPG-1")&&!plain.Body.Contains("诊断日志"),"撤销附件后提交内容不残留");
        NewFeedback();
        string original=JsonSerializer.Serialize(run);
        string id=reportId;
        MarkIssued(id,null,true);
        receiptLoaded=false;uncertainPost=false;ReadIssue();
        ok(uncertainPost&&reportId==id&&db.Setting(ReceiptKey)==id+"/0","重进时保留待核编号，不保存附件或账号");
        Nav(0);Nav(5);draw("receipt-unknown",950,580);
        ok(!button("核对回执").IsEnabled&&!button("去 GitHub 核对").IsEnabled&&button("复制反馈编号").IsEnabled,"未核实不当成功，离线不查网");
        MarkIssued(IssueDraft.NewId(),new(88),false);
        ok(uncertainPost&&feedbackReceipt==null,"旧回执不覆盖新草稿");
        MarkIssued(id,new(37),false);
        using(var second=new Journal(db.Root)){
            ok(second.Setting(ReceiptKey)==id+"/37","独立重新打开同一档案只得到两项编号");
        }
        receiptLoaded=false;feedbackReceipt=null;ReadIssue();Nav(0);Nav(5);draw("receipt-created",950,580);
        ok(feedbackReceipt?.Number==37&&!uncertainPost&&db.Setting(ReceiptKey)==id+"/37"&&!button("查看工单 #37").IsEnabled&&button("复制工单链接").IsEnabled,"独立回执可回看，离线可复制");
        tap("写新反馈");draw("receipt-fresh",950,580);
        ok(db.Setting(ReceiptKey)==""&&reportId!=id&&feedbackReceipt==null&&button("预览反馈").IsEnabled&&original==JsonSerializer.Serialize(run),"新建反馈清编号且不改局");
        if(!Catalog.Sami)return;
        var checks=Task.Run(()=>MockTickets(draft)).GetAwaiter().GetResult();
        foreach(var test in checks)ok(test.Item1,test.Item2);
    }

    sealed class FakeIssues:HttpMessageHandler {
        internal List<(string Url,string Auth,string Body)> Calls=new();
        internal Queue<(int Code,string Body)> Responses=new();
        internal void Reply(int code,object value)=>Responses.Enqueue((code,JsonSerializer.Serialize(value)));
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct){
            ct.ThrowIfCancellationRequested();
            Calls.Add((r.RequestUri!.AbsoluteUri,r.Headers.Authorization?.ToString()??"",r.Content==null?"":await r.Content.ReadAsStringAsync(ct)));
            var item=Responses.Dequeue();
            if(item.Code==0)throw new HttpRequestException();
            return new HttpResponseMessage((HttpStatusCode)item.Code){Content=new StringContent(item.Body)};
        }
    }
    static async Task<List<(bool,string)>> MockTickets(IssueDraft draft){
        var arr=new List<(bool,string)>();
        void Need(bool v,string name)=>arr.Add((v,name));
        var fake=new FakeIssues();
        bool online=false;int attempts=0;var times=new List<int>();
        Task Wait(TimeSpan t,CancellationToken ct){times.Add((int)t.TotalSeconds);return Task.CompletedTask;}
        using var api=new IssueTransport(()=>online,fake,Wait,"synthetic-app");
        var ct=CancellationToken.None;
        async Task Reject(Func<Task> action,string msg){
            bool failed=false;
            try{await action();}catch(Exception){failed=true;}
            Need(failed,msg);
        }
        var start=new{user_code="AAAA-BBBB",device_code="test-device-only",verification_uri=IssueTransport.VerifyPage,interval=5,expires_in=900};
        await Reject(()=>api.Login(_=>{},ct),"离线不能登录");
        Need(fake.Calls.Count==0,"离线零传输");
        online=true;
        fake.Reply(200,start);fake.Reply(200,new{error="authorization_pending"});fake.Reply(200,new{error="slow_down"});
        fake.Reply(200,new{access_token="SyntheticTicket-123",token_type="bearer"});
        fake.Reply(200,new{login="demo"});
        string code="";var login=await api.Login(x=>code=x,ct);
        Need(code=="AAAA-BBBB"&&times.SequenceEqual(new[]{5,5,10})&&login.Login=="demo","设备登录按要求等待与退避，回读账号");
        Need(!JsonSerializer.Serialize(login).Contains("Synthetic")&&!login.ToString().Contains("Synthetic")&&fake.Calls.Take(4).All(c=>c.Auth=="")&&fake.Calls.All(c=>!c.Body.Contains(draft.Title)&&!c.Body.Contains("BENTO-JPG")),"登录阶段不含报告，验证码请求不携带用户令牌");
        Task<IssueTransport.Ticket> Post()=>api.Submit(login,draft,()=>attempts++,ct);
        online=false;await Reject(Post,"提交前切换离线会中止");Need(attempts==0&&fake.Calls.Count==5,"切换离线不发工单");
        online=true;
        fake.Reply(201,new{number=12,html_url=IssueTransport.Issues+"/12",body=draft.Body});
        var posted=await Post();var call=fake.Calls.Last();
        using var data=JsonDocument.Parse(call.Body);
        Need(posted.Number==12&&call.Auth=="Bearer SyntheticTicket-123"&&call.Url==IssueTransport.Create&&attempts==1,"仅一次发送到固定反馈仓库");
        Need(data.RootElement.GetProperty("body").GetString()==draft.Body&&data.RootElement.GetProperty("title").GetString()==draft.Title&&data.RootElement.EnumerateObject().Count()==2,"只发冻结预览的正文与标题");
        fake.Reply(201,new{number=7,html_url="https://example.invalid/7",body=draft.Body});
        await Reject(Post,"拒绝回执中的其他站点");
        var issued=new{number=12,html_url=IssueTransport.Issues+"/12",body=draft.Body};
        fake.Reply(201,issued with{body="wrong report"});
        await Reject(Post,"错单不得显示成功");
        fake.Reply(200,issued);await Reject(Post,"200 不能伪装已创建");
        int count=fake.Calls.Count;
        online=false;await Reject(()=>api.Find(draft.Id,ct),"离线不查回执");online=true;
        await Reject(()=>api.Find("../private",ct),"不允许非法查询编号");
        Need(fake.Calls.Count==count,"离线和非法编号均零请求");
        async Task<int?> Find(object hit,int total=1,bool partial=false){
            fake.Reply(200,new{total_count=total,incomplete_results=partial,items=new[]{hit}});
            var found=await api.Find(draft.Id,ct);var sent=fake.Calls.Last();
            Need(sent.Auth==""&&sent.Body==""&&sent.Url.StartsWith("https://api.github.com/search/issues?")&&sent.Url.EndsWith(draft.Id),"只公开查编号，不带授权和草稿");
            return found?.Number;
        }
        Need(await Find(issued)==12,"唯一工单核对成功");
        Need(await Find(issued,2)==null&&await Find(issued,1,true)==null&&await Find(issued,0)==null,"多个、空或不完整结果维持待核");
        Need(await Find(issued with{html_url=IssueTransport.Issues+"/13"})==null&&await Find(issued with{body="note "+draft.Body})==null,"编号和首行都需吻合");
        Need(await Find(new{issued.number,issued.html_url,issued.body,pull_request=new{}})==null,"排除拉取请求");
        foreach(int status in new[]{0,301,401,403,404,422,429,500}){
            int prior=fake.Calls.Count;
            fake.Reply(status,new{message="private"});
            await Reject(Post,"拒绝异常响应 "+status);Need(fake.Calls.Count==prior+1,"不重放失败工单 "+status);
        }
        fake.Reply(200,start);fake.Reply(200,new{error="access_denied"});
        await Reject(()=>api.Login(_=>{},ct),"授权取消时不发工单");
        using var stop=new CancellationTokenSource();fake.Reply(200,start);
        int n=fake.Calls.Count;
        await Reject(()=>api.Login(_=>stop.Cancel(),stop.Token),"可中止登录");
        Need(fake.Calls.Count==n+1,"取消后不再轮询");
        return arr;
    }
}
