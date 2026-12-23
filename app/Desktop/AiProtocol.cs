using System.Net.Http;
using System.Net.Http.Headers;
using System.Security;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
namespace Tide;

// Only these fields are serialized. Secrets never enter a profile, URL or cache key.
internal sealed record AiProfile(int Provider,int Protocol,string Base,string Model,string Effort,int Limit){
    internal static readonly string[] Providers={"OpenAI","自定义网关","Ollama","LM Studio","DeepSeek","Qwen 百炼","Gemini"};
    internal static readonly string[] Protocols={"Responses","Chat · max_tokens","Chat · max_completion_tokens"};
    internal static readonly string[] Efforts={"","minimal","low","medium","high","xhigh","max"};
    internal static AiProfile Default(int i)=>i switch{
        0=>new(0,0,"https://api.openai.com/v1","gpt-6.3-astra","max",12500),
        1=>new(1,1,"","","",2048),
        2=>new(2,1,"http://127.0.0.1:11434/v1","","",2048),
        3=>new(3,1,"http://127.0.0.1:1234/v1","","",2048),
        4=>new(4,1,"https://api.deepseek.com","","",2048),
        5=>new(5,1,"https://dashscope.aliyuncs.com/compatible-mode/v1","","",2048),
        6=>new(6,1,"https://generativelanguage.googleapis.com/v1beta/openai","","",2048),
        _=>throw new ArgumentOutOfRangeException()
    };
    internal Uri Endpoint=>new(Base+(Protocol==0?"/responses":"/chat/completions"));
    static bool Loop(Uri u)=>u.Host=="localhost"||System.Net.IPAddress.TryParse(u.DnsSafeHost,out var ip)&&System.Net.IPAddress.IsLoopback(ip);
    internal bool Unconfigured=>string.IsNullOrWhiteSpace(Base);
    internal bool ServerDefault=>Provider==1&&Model=="";
    internal bool Local=>!Unconfigured&&Uri.TryCreate(Base,UriKind.Absolute,out var u)&&Loop(u);
    internal string Target=>Unconfigured?"未连接":Endpoint.AbsoluteUri;
    internal string Summary=>Unconfigured?"尚未指定 API 地址，不会发送。":
        (ServerDefault?"使用服务端默认配置":"使用已保存的配置")+"  ·  输出上限 "+Limit+" tokens";
    internal string Fingerprint(string prompt)=>"ai-review-v2-"+Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new object[]{Provider,Protocol,Base,Model,Effort,Limit,prompt}))));
    internal string Error(){
        if(Provider<0||Provider>=Providers.Length)return "请选择服务。";
        if(Unconfigured)return "请先填写 API 地址。";
        if(Protocol is <0 or >2||Provider>=4&&Protocol!=1)return "请选择兼容的接口。";
        if(!Efforts.Contains(Effort))return "请重新选择推理强度。";
        if(Provider==0&&Model=="gpt-6.3-astra"){
            if(Effort=="minimal")return "GPT-6.3 Astra 的固定推理强度从 low 开始，也可选「模型默认」。";
            if(Limit>128000)return "GPT-6.3 Astra 的最大输出为 128000 tokens。";
        }
        if(Limit is <16 or >131072)return "输出上限应为 16 至 131072 的整数。";
        if(!ServerDefault&&(string.IsNullOrEmpty(Model)||Model.Length>180||!Regex.IsMatch(Model,@"\A[A-Za-z0-9_\u4e00-\u9fff.][A-Za-z0-9_+@:/\u4e00-\u9fff.-]*\z")||
           Model.StartsWith("sk-",StringComparison.OrdinalIgnoreCase)))return "请填写有效的模型名称，勿填写密钥。";
        if(string.IsNullOrWhiteSpace(Base)||Base.Length>384||Base.EndsWith('/')||Base.Contains("..")||
           !Regex.IsMatch(Base,@"\Ahttps?://[a-zA-Z0-9.\[\]:-]+(?:/[a-zA-Z0-9._~-]+)*\z")||
           !Uri.TryCreate(Base,UriKind.Absolute,out var uri)||uri.Port<=0||uri.HostNameType==UriHostNameType.Unknown||
           uri.AbsolutePath.Split('/').Any(s=>s.StartsWith("sk-",StringComparison.OrdinalIgnoreCase)||s.Length>=64)||
           Base.EndsWith("/responses",StringComparison.OrdinalIgnoreCase)||Base.EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase))
            return "Base URL 请填接口根目录，不含密钥、参数或协议后缀。";
        if(uri.Scheme!="https"&&!Loop(uri))return "远程服务必须使用 HTTPS。HTTP 仅允许本机回环地址。";
        if(Provider is 2 or 3&&!Loop(uri))return "本地预设只允许回环地址。远程服务请选择自定义网关。";
        if(Provider is 0 or 4 or 6&&Base!=Default(Provider).Base)return "官方地址不能改写。其他地址请选择自定义网关。";
        if(Provider==5&&(!(uri.Host=="dashscope.aliyuncs.com"||uri.Host=="dashscope-intl.aliyuncs.com"||
            uri.Host.EndsWith(".maas.aliyuncs.com",StringComparison.Ordinal))||!uri.IsDefaultPort||uri.AbsolutePath!="/compatible-mode/v1"))
            return "请使用百炼提供的兼容地址，其他地址请选择自定义网关。";
        return "";
    }
    internal static AiProfile? Read(string value){
        if(value.Length is 0 or >3000)return null;
        try{
            using var doc=JsonDocument.Parse(value);
            var r=doc.RootElement;
            var p=new AiProfile(r.GetProperty("provider").GetInt32(),r.GetProperty("protocol").GetInt32(),
                r.GetProperty("address").GetString()??"",r.GetProperty("model").GetString()??"",r.GetProperty("effort").GetString()??"",
                r.GetProperty("limit").GetInt32());
            if(p.ServerDefault&&(!r.TryGetProperty("serverDefault",out var flag)||flag.ValueKind!=JsonValueKind.True))return null;
            return p.Error()==""?p:null;
        }catch(Exception e)when(e is InvalidOperationException or FormatException or KeyNotFoundException or JsonException){return null;}
    }
    internal string Save()=>JsonSerializer.Serialize(new{provider=Provider,protocol=Protocol,address=Base,model=Model,effort=Effort,limit=Limit,serverDefault=ServerDefault});
}

internal static partial class DirectReview {
    internal const string Probe="Connection check. Reply with OK.";
    static object Body(AiProfile profile,string prompt){
        var payload=new Dictionary<string,object>();
        if(!profile.ServerDefault)payload["model"]=profile.Model;
        if(profile.Provider==0)payload["store"]=false;
        if(profile.Protocol==0){
            payload["input"]=prompt;
            payload["max_output_tokens"]=profile.Limit;
            if(profile.Effort!="")payload["reasoning"]=new{effort=profile.Effort};
        }else{
            payload["messages"]=new[]{new{role="user",content=prompt}};
            payload[profile.Protocol==1?"max_tokens":"max_completion_tokens"]=profile.Limit;
            if(profile.Effort!="")payload["reasoning_effort"]=profile.Effort;
        }
        return payload;
    }
    internal static async Task<PlayerReview.Reply> Send(AiProfile profile,SecureString? secret,string prompt,CancellationToken cancel,HttpMessageHandler? test=null){
        cancel.ThrowIfCancellationRequested();
        if(profile.Error()!=""||string.IsNullOrWhiteSpace(prompt))return new("配置无效，未发送。");
        if(secret==null&&!profile.Local)return new("请先在 AI 接入中心输入本次会话密钥。");
        using var http=new HttpClient(test??new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseProxy=!profile.Local});
        http.MaxResponseContentBufferSize=2_000_000;
        using var message=new HttpRequestMessage(HttpMethod.Post,profile.Endpoint);
        if(secret!=null){
            var pointer=Marshal.SecureStringToBSTR(secret);
            try{
                var key=Marshal.PtrToStringBSTR(pointer);
                if(key.Length is <1 or >1024||key.Any(c=>c<'!'||c>'~'))return new("密钥格式不正确，未发送。");
                message.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
            }finally{Marshal.ZeroFreeBSTR(pointer);}
        }
        message.Content=new StringContent(JsonSerializer.Serialize(Body(profile,prompt)),Encoding.UTF8,"application/json");
        using var response=await http.SendAsync(message,cancel).ConfigureAwait(false);
        if(!response.IsSuccessStatusCode)return new((int)response.StatusCode switch{
            >=300 and <400=>"已拒绝重定向，请核对最终接口地址。",
            400 or 404 or 422 when profile.ServerDefault=>"请在高级设置中核对接口协议。若服务没有默认模型，请填写服务商要求的模型 ID。未重试。",
            400 or 422=>"服务拒绝参数。请核对模型、输出上限和协议，或将推理强度设为默认。",
            401 or 403=>"认证失败或模型无权限。请检查 API Key 和服务地址。",
            404=>"接口或模型不存在。请核对 Base URL 和模型名称。",
            429=>"服务限流或额度不足，请稍后手动再试。",
            _=>"服务请求失败，HTTP "+(int)response.StatusCode+"。未自动重试。"
        });
        var reply=Parse(profile,await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false));
        if(reply.Success&&message.Headers.Authorization?.Parameter is string token&&reply.Text.Contains(token,StringComparison.Ordinal))
            return new("响应包含敏感内容，已丢弃。");
        return reply;
    }
    internal static PlayerReview.Reply Parse(AiProfile p,string raw){
        var fail=new PlayerReview.Reply("没有收到完整助手正文，请核对协议和输出长度。");
        string Str(JsonElement x,string k)=>x.ValueKind==JsonValueKind.Object&&x.TryGetProperty(k,out var field)&&
            field.ValueKind==JsonValueKind.String?field.GetString()!:"";
        try{
            using var doc=JsonDocument.Parse(raw);
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object||root.TryGetProperty("error",out var error)&&error.ValueKind!=JsonValueKind.Null)return fail;
            var text=new StringBuilder();
            if(p.Protocol==0){
                if(Str(root,"status")!="completed")return fail;
                if(root.TryGetProperty("output",out var result)&&result.ValueKind==JsonValueKind.Array){
                    foreach(var msg in result.EnumerateArray()){
                        if(Str(msg,"type")!="message"||Str(msg,"role")!="assistant")continue;
                        if(Str(msg,"status") is "incomplete" or "failed")return fail;
                        foreach(var seg in msg.GetProperty("content").EnumerateArray()){
                            if(Str(seg,"type")=="refusal")return fail;
                            if(Str(seg,"type")=="output_text")text.AppendLine(Str(seg,"text"));
                        }
                    }
                }else text.Append(Str(root,"output_text"));
            }else{
                var pick=root.GetProperty("choices")[0];
                if(Str(pick,"finish_reason")!="stop")return fail;
                var msg=pick.GetProperty("message");
                if(Str(msg,"role")!="assistant"||Str(msg,"refusal")!="")return fail;
                text.Append(Str(msg,"content"));
            }
            string answer=text.ToString().Trim();
            return answer.Length is >0 and <=4096?new(answer,true):fail;
        }catch(Exception e)when(e is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException){return fail;}
    }
}
