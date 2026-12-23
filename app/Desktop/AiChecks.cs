using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Automation;

namespace Tide;
public sealed partial class Shell {
    const string TestChat="{\"model\":\"local-alias\",\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"role\":\"assistant\",\"content\":\"OK\",\"reasoning_content\":\"hidden\"}}]}";
    const string TestResponse="{\"status\":\"completed\",\"model\":\"alias\",\"output\":[{\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"output_text\",\"text\":\"OK\"}]}]}";
    sealed class FakeAi:HttpMessageHandler {
        internal int count;internal string path="",body="",auth="",answer=TestChat;
        internal HttpStatusCode code=HttpStatusCode.OK;
        internal bool wait;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m,CancellationToken ct){
            count++;body=await m.Content!.ReadAsStringAsync(ct).ConfigureAwait(false);
            path=m.RequestUri!.AbsoluteUri;auth=m.Headers.Authorization?.Parameter??"";
            if(wait)await Task.Delay(3000,ct).ConfigureAwait(false);
            return new HttpResponseMessage(code){Content=new StringContent(answer)};
        }
    }
    void CheckAi(string folder,Action<bool,string> ok,Action<string,int,int> draw,Action<FrameworkElement,int,int,string,int> paint,bool local){
        if(!testing||!example||SupportTrail.Live!=null)throw new InvalidOperationException();
        optionsSection=6;Nav(5);draw("offline",950,580);
        ok(!AiEnabled&&!CanUse(AiProfile.Default(2) with{Model="fixture"}),"严格离线与演示不发送");
        using var j=new Journal(Path.Combine(folder,"synthetic"));
        j.Set(AiCurrent,"");
        var normal=new Shell(j,false,false,true){ShowActivated=false,ShowInTaskbar=false,optionsSection=6};
        static IEnumerable<E> Elements<E>(DependencyObject node)where E:DependencyObject{
            if(node is E item)yield return item;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                foreach(var child in Elements<E>(VisualTreeHelper.GetChild(node,i)))yield return child;
        }
        const string sample="dummy-ai-only-934833-test";
        using var key=new System.Security.SecureString();
        foreach(var ch in sample)key.AppendChar(ch);
        try{
            normal.Nav(5);
            var root=(FrameworkElement)normal.Content;
            void Draw(string name,int w=1366,int h=768)=>paint(root,w,h,name,96);
            Draw("center");
            T Elem<T>(string name)where T:DependencyObject=>Elements<T>(root).Single(b=>AutomationProperties.GetName(b)==name);
            void Click(string name){
                var b=Elem<Button>(name);if(!b.IsEnabled)throw new InvalidOperationException(name);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
                root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();
            }
            bool VisibleText(string part)=>Elements<TextBlock>(root).Any(t=>t.ActualWidth>0&&t.Text.Contains(part));
            bool Simple()=>!Elements<Button>(root).Any(b=>AutomationProperties.GetName(b).StartsWith("AI 服务 · "))&&
                !Elements<TextBox>(root).Any(b=>AutomationProperties.GetName(b) is "AI 模型" or "AI 输出上限")&&
                Elements<PasswordBox>(root).Count()==1;
            var empty=normal.Profile();
            ok(Simple()&&empty.Unconfigured&&empty.Model==""&&empty.Target=="未连接"&&VisibleText("未连接")&&
               !VisibleText("OpenAI")&&!VisibleText("api.openai.com")&&Elem<TextBox>("AI Base URL").Text==""&&
               !Elem<Button>("测试 AI 连接").IsEnabled&&!normal.CanUse(empty),"新用户不选服务、不预填地址或模型，不自动使用助手");
            ok(!normal.DispatchAi(empty,normal.aiGeneration,DirectReview.Probe,default).Result.Success,"未连接时禁止发送");
            if(Catalog.Sami){
                var first=Boxed(normal.AstraTools(j.Current,"合成样本。"),Bg,0,12);
                paint(first,712,410,"none",96);
                Elements<Button>(first).Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                paint(first,712,410,"none-preview",96);
                ok(Elements<TextBlock>(first).Any(b=>b.Text.Contains("未连接")&&!b.Text.Contains("openai"))&&
                   Elements<Button>(first).Any(b=>!b.IsEnabled),"未配置时能预览，不能提交，也不会回退");
            }
            ok(VisibleText("API 使用须知")&&VisibleText("可能收费"),"填写密钥前可见费用和服务地址提醒");
            Click("API 使用须知");Draw("expanded",1440,900);
            ok(VisibleText("泄露后")&&VisibleText("开荒笔记")&&VisibleText("消费上限")&&VisibleText("本机 AI"),"可展开查看密钥、费用、隐私和离线范围");
            Click("API 使用须知");Draw("notice-small",950,580);
            ok(Elem<Button>("API 使用须知").ActualWidth>0,"小窗可收起和展开须知");
            Elem<PasswordBox>("会话 API Key").Password=sample;Click("保存 AI 配置");
            ok(normal.apiSession==null&&normal.Profile().Unconfigured&&VisibleText("请先填写 API 地址"),"只填密钥不猜服务商，不保存");
            Elem<TextBox>("AI Base URL").Text="https://first.invalid/v1/";
            ok(Elem<PasswordBox>("会话 API Key").Password.Length==0,"补填地址清除先前输入的密钥");
            Click("保存 AI 配置");
            ok(normal.apiSession==null&&VisibleText("请先输入 API Key"),"远端首次保存需要密钥");
            Elem<PasswordBox>("会话 API Key").Password=sample;
            Click("AI 高级设置");ok(Elem<TextBox>("AI 模型").Text=="","展开后不添加模型");
            Click("AI 高级设置");ok(Elem<PasswordBox>("会话 API Key").Password.Length==sample.Length,"展开收起不丢失待保存密钥");
            Click("保存 AI 配置");Draw("saved");
            ok(Simple()&&!Elements<TextBox>(root).Any(b=>AutomationProperties.GetName(b)=="AI Base URL")&&
                VisibleText("first.invalid")&&normal.Profile().ServerDefault&&normal.Profile().Base=="https://first.invalid/v1","保存后只填密钥，仍明确接收地址");
            ok(normal.apiSession!=null&&Elem<PasswordBox>("会话 API Key").Password.Length==0&&!j.Setting(AiCurrent).Contains(sample),"真实控件保存配置，密码框清空，配置不含密钥");
            var firstConfig=normal.Profile();
            int savedRevision=normal.aiGeneration;
            Click("更换 API 地址");
            ok(normal.apiSession==null&&Elem<TextBox>("AI Base URL").Text==""&&!Elem<Button>("测试 AI 连接").IsEnabled&&
               !normal.DispatchAi(firstConfig,savedRevision,DirectReview.Probe,default).Result.Success,"更换地址不带入密钥、旧地址或旧确认");
            Click("AI 高级设置");Draw("advanced");Click("AI 服务 · OpenAI");Click("AI 高级设置");
            Elem<PasswordBox>("会话 API Key").Password=sample;Click("保存 AI 配置");
            ok(Simple()&&normal.Profile()==AiProfile.Default(0)&&VisibleText("api.openai.com")&&!VisibleText(normal.Profile().Model),"只在手动选择后使用官方服务，精简页隐藏模型名");
            normal.Nav(5);Draw("retained",950,580);
            ok(Simple()&&normal.Profile()==AiProfile.Default(0)&&normal.apiSession!=null,"重开设置保留已选服务");
            var previous=normal.Profile();int old=normal.aiGeneration;
            Click("AI 高级设置");
            ok(normal.apiSession!=null&&normal.aiGeneration==old,"查看高级设置不更换服务或清除密钥");
            Click("AI 服务 · 自定义网关");
            ok(normal.apiSession==null&&normal.aiGeneration!=old,"切换服务即时销毁旧密钥");
            ok(VisibleText("网关能读取"),"自定义网关说明密钥和正文可见性");
            ok(!normal.DispatchAi(previous,old,DirectReview.Probe,default).Result.Success,"失效的确认不回退到原服务");
            Elem<TextBox>("AI Base URL").Text="https://ai.example.invalid/v1";
            Elem<TextBox>("AI 模型").Text="local-model";Elem<PasswordBox>("会话 API Key").Password=sample;
            Click("保存 AI 配置");
            ok(normal.Profile().Provider==1&&normal.apiSession!=null,"兼容协议配置落在当前主题");
            Elem<TextBox>("AI Base URL").Text="http://127.0.0.1:1234/v1";
            ok(normal.apiSession==null,"编辑地址后不能沿用旧密钥");
            Click("AI 服务 · Ollama");Elem<TextBox>("AI 模型").Text="example-local:8b";Click("保存 AI 配置");Draw("ollama");
            ok(normal.CanUse(normal.Profile())&&normal.apiSession==null&&normal.Profile().Base=="http://127.0.0.1:11434/v1","本机回环允许无密钥");
            Click("AI 高级设置");Draw("small",950,580);
            ok(Simple()&&VisibleText("127.0.0.1:11434")&&!VisibleText("example-local:8b"),"本机服务简洁页只显示地址和可选密钥");
            ok(VisibleText("转发到云端"),"本地服务说明可能的转发");
            if(Catalog.Sami){
                var card=Boxed(normal.AstraTools(j.Current,"合成样本。失与得预测 1，揭晓 1。"),Bg,0,12);
                paint(card,712,410,"before",96);
                var btn=Elements<Button>(card).Single();
                btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                paint(card,712,410,"preview",96);
                ok(Elements<TextBox>(card).Any(b=>b.IsReadOnly&&b.Text.Contains("合成样本"))&&
                   Elements<TextBlock>(card).Any(b=>b.Text.Contains("127.0.0.1:11434")&&b.Text.Contains("可能计费")&&!b.Text.Contains("example-local:8b")),"萨米预览保留发送目标、费用与只读正文，隐藏模型名称");
            }
            normal.Nav(5);Draw("reopen",950,580);
            ok(normal.Profile().Provider==2&&normal.Remembered(1).Model=="local-model","重开设置保留当前选择及各服务独立模型");
            normal.ApplyAi(AiProfile.Default(0),key,out _);
            normal.offline=true;normal.StopExternal();
            ok(normal.apiSession==null&&!normal.CanUse(previous)&&!normal.DispatchAi(previous,normal.aiGeneration,DirectReview.Probe,default).Result.Success,"开启严格离线清除密钥并禁止请求");
            normal.offline=false;
            ok(!normal.CanUse(previous),"退出离线不恢复密钥");
            if(!Catalog.Sami)return;
            var origin=Path.Combine(folder,"before-update");var migrated=Path.Combine(folder,"after-update");
            using(var journal=new Journal(Path.Combine(origin,"萨米-我的记录"))){
                journal.Set(AiCurrent,j.Setting(AiCurrent));
                journal.Set("ai-v1-preset-1",j.Setting("ai-v1-preset-1"));
            }
            Directory.CreateDirectory(migrated);BentoReleases.CopyRecords(origin,migrated);
            using(var copy=new Journal(Path.Combine(migrated,"萨米-我的记录"))){
                ok(copy.Setting(AiCurrent)==j.Setting(AiCurrent)&&AiProfile.Read(copy.Setting("ai-v1-preset-1"))?.Model=="local-model"&&
                    !copy.Setting(AiCurrent).Contains(sample)&&!copy.Setting("ai-v1-preset-1").Contains(sample),"便携升级保留服务偏好，不携带会话密钥");
            }
            ok(AiProfile.Read("{}")==null&&AiProfile.Read("invalid")==null,"损坏配置禁用");
            j.Set(AiCurrent,"invalid");
            ok(normal.Profile().Unconfigured&&!normal.CanUse(normal.Profile()),"损坏配置不回退到服务商或助手");
            var retired=new AiProfile(7,3,"https://unit.invalid/v1","old","",4096);
        j.Set(AiCurrent,retired.Save());
        var refused=new FakeAi();
        ok(!DirectReview.Send(retired,key,"test",default,refused).GetAwaiter().GetResult().Success&&refused.count==0,"旧连接即使有地址也不能发出请求");
            ok(normal.Profile().Unconfigured&&!normal.CanUse(normal.Profile()),"旧连接断开，不使用其他服务");
            j.Set(AiCurrent,firstConfig.Save());
            foreach(int protocol in new[]{0,1,2}){
                var path=firstConfig with{Protocol=protocol};
                var wire=new FakeAi{answer=protocol==0?TestResponse:TestChat};
                var reply=DirectReview.Send(path,key,DirectReview.Probe,default,wire).GetAwaiter().GetResult();
                using var contents=JsonDocument.Parse(wire.body);
                ok(reply.Success&&wire.count==1&&wire.path==path.Endpoint.AbsoluteUri&&wire.auth==sample&&
                   !contents.RootElement.TryGetProperty("model",out _)&&!wire.body.Contains("gpt-"),"网关仅使用服务端默认配置 "+protocol);
            }
            var unsupported=new FakeAi{code=HttpStatusCode.BadRequest};
            var declined=DirectReview.Send(firstConfig,key,DirectReview.Probe,default,unsupported).GetAwaiter().GetResult();
            ok(!declined.Success&&unsupported.count==1&&declined.Text.Contains("高级设置"),"服务拒绝时引导高级设置，不重试");
            PlayerReview.Check(ok);
            string text=PlayerReview.Prompt("合成样本");var cfg=AiProfile.Default(1) with{Base="https://unit.invalid/v1",Model="case"};
            var profiles=new[]{cfg,cfg with{Protocol=0},cfg with{Model="other"},cfg with{Effort="high"},cfg with{Limit=4096},cfg with{Base="https://other.invalid/v1"}};
            ok(profiles.Select(p=>p.Fingerprint(text)).Distinct().Count()==profiles.Length&&cfg.Fingerprint(text)!=cfg.Fingerprint("other"),"缓存区分服务、协议、模型、推理、输出上限和正文");
            foreach(var bad in new[]{"http://outside.invalid/v1","https://key@unit.invalid/v1","https://unit.invalid/v1?token=a","https://unit.invalid/#x","https://unit.invalid/v1/chat/completions","file:///tmp","https://unit.invalid/../other"}){
                var req=new FakeAi();var answer=DirectReview.Send(cfg with{Base=bad},key,text,default,req).GetAwaiter().GetResult();
                ok(!answer.Success&&req.count==0,"拒绝不安全地址，不发送");
            }
            for(int i=0;i<=6;i++){
                var p=i==1?cfg:AiProfile.Default(i) with{Model="alias"};
                var wire=new FakeAi{answer=p.Protocol==0?TestResponse:TestChat};
                var reply=DirectReview.Send(p,p.Local?null:key,DirectReview.Probe,default,wire).GetAwaiter().GetResult();
                using var json=JsonDocument.Parse(wire.body);
                var body=json.RootElement;
                ok(reply.Success&&reply.Text=="OK"&&wire.count==1&&wire.path==p.Endpoint.AbsoluteUri&&wire.auth==(p.Local?"":sample)&&
                   body.TryGetProperty(p.Protocol==0?"max_output_tokens":"max_tokens",out var lim)&&lim.GetInt32()==p.Limit&&
                   !wire.body.Contains(sample)&&!wire.body.Contains("合成样本")&&!wire.body.Contains("reasoning_effort"),"仅模拟协议 "+AiProfile.Providers[i]);
            }
            var astra=AiProfile.Default(0);
            foreach(var invalid in new[]{astra with{Limit=128001},astra with{Effort="minimal"}}){
                var fake=new FakeAi();
                ok(!DirectReview.Send(invalid,key,text,default,fake).GetAwaiter().GetResult().Success&&fake.count==0,
                    "已知不支持的 Astra 选项在发送前拦截");
            }
            ok((astra with{Limit=128000}).Error()==""&&(cfg with{Effort="minimal",Limit=131072}).Error()=="","官方模型边界不套用到网关");
            foreach(int protocol in new[]{0,1,2}){
                var fake=new FakeAi{answer=protocol==0?TestResponse:TestChat};
                var reply=DirectReview.Send(astra with{Protocol=protocol},key,text,default,fake).GetAwaiter().GetResult();
                using var dto=JsonDocument.Parse(fake.body);
                ok(reply.Success&&dto.RootElement.GetProperty("store").ValueKind==JsonValueKind.False,"OpenAI 请求关闭结果存储 "+protocol);
            }
            var modern=new FakeAi();
            DirectReview.Send(cfg with{Protocol=2,Effort="high"},key,text,default,modern).GetAwaiter().GetResult();
            ok(!modern.body.Contains("\"store\"")&&modern.body.Contains("max_completion_tokens")&&modern.body.Contains("reasoning_effort")&&!modern.body.Contains("max_tokens"),"Chat 独立输出字段与推理配置");
            foreach(var status in new[]{302,400,401,403,404,422,429,500}){
                var wire=new FakeAi{code=(HttpStatusCode)status,answer=sample};
                var reply=DirectReview.Send(cfg,key,DirectReview.Probe,default,wire).GetAwaiter().GetResult();
                ok(!reply.Success&&!reply.Text.Contains(sample)&&wire.count==1,"不转发、不重试、不回显错误体 "+status);
            }
            var reflected=new FakeAi{answer=TestChat.Replace("OK",sample)};
            ok(!DirectReview.Send(cfg,key,text,default,reflected).GetAwaiter().GetResult().Success,"拒绝回显密钥的答复");
            ok(!DirectReview.Parse(cfg,TestChat.Replace("stop","length")).Success&&!DirectReview.Parse(cfg,"{}").Success&&
               !DirectReview.Parse(cfg,"bad").Success&&!DirectReview.Parse(cfg with{Protocol=0},TestResponse.Replace("completed","incomplete")).Success,"拒绝截断及损坏回复");
            using var cutoff=new CancellationTokenSource(140);
            var slow=new FakeAi{wait=true};
            try{DirectReview.Send(cfg,key,text,cutoff.Token,slow).GetAwaiter().GetResult();ok(false,"未取消");}
            catch(OperationCanceledException){ok(slow.count==1,"超时只尝试一次");}
            using var stop=new CancellationTokenSource();stop.Cancel();var done=new FakeAi();
            try{DirectReview.Send(cfg,key,text,stop.Token,done).GetAwaiter().GetResult();ok(false,"未在发送前取消");}
            catch(OperationCanceledException){ok(done.count==0,"发送前取消");}
            if(local){
                foreach(int protocol in new[]{0,1,2})LoopbackAi(normal,protocol,ok);
                LoopbackAi(normal,1,ok,true);
            }
        }finally{
            if(!normal.offline)normal.ApplyAi(AiProfile.Default(0),key,out _);
            normal.Close();
            ok(normal.apiSession==null,"关闭主题窗口清除会话密钥");
        }
    }
    static void LoopbackAi(Shell win,int protocol,Action<bool,string> ok,bool useDefault=false){
        var socket=new TcpListener(IPAddress.Loopback,0);socket.Start();
        try{
            int port=((IPEndPoint)socket.LocalEndpoint).Port;
            var cfg=new AiProfile(1,protocol,"http://127.0.0.1:"+port+"/v1",useDefault?"":"fixture","",250);
            using var blank=new System.Security.SecureString();
            if(!win.ApplyAi(cfg,blank,out _))throw new InvalidOperationException();
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(8));
            string prompt=protocol==0?DirectReview.Probe:PlayerReview.Prompt("合成样本：揭晓 1，命中 1。");
            var one=Task.Run(async()=>{
                using var client=await socket.AcceptTcpClientAsync(stop.Token);
                client.ReceiveTimeout=6000;
                using var stream=client.GetStream();
                using var lines=new StreamReader(stream,Encoding.UTF8,false,4096,true);
                var start=lines.ReadLine();int count=0;bool bearer=false;
                while(lines.ReadLine() is {Length:>0} row){
                    if(row.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))count=int.Parse(row.Split(':')[1]);
                    if(row.StartsWith("Authorization:",StringComparison.OrdinalIgnoreCase))bearer=true;
                }
                if(count<=0||count>65536)throw new InvalidDataException();
                var chars=new char[count];if(lines.ReadBlock(chars,0,count)!=count)throw new InvalidDataException();
                using var payload=JsonDocument.Parse(new string(chars));
                var root=payload.RootElement;
                string? input=protocol==0?root.GetProperty("input").GetString():root.GetProperty("messages")[0].GetProperty("content").GetString();
                var reply=protocol==0?TestResponse:TestChat;
                byte[] answer=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: "+reply.Length+"\r\n\r\n"+reply);
                await stream.WriteAsync(answer,stop.Token);
                bool modelOk=root.TryGetProperty("model",out var model)?!useDefault&&model.GetString()=="fixture":useDefault;
                return modelOk&&!bearer&&input==prompt&&start=="POST "+cfg.Endpoint.AbsolutePath+" HTTP/1.1";
            });
            var result=win.DispatchAi(cfg,win.aiGeneration,prompt,stop.Token).GetAwaiter().GetResult();
            ok(result.Success&&result.Text=="OK"&&one.GetAwaiter().GetResult(),useDefault?"精简接入本机环回实发，不发送模型字段或密钥":"本机环回实发合成文本，协议 "+protocol);
        }finally{socket.Stop();}
    }
}
