using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;

namespace Tide;

// The app is installed only on the feedback repository. No client secret, cookies,
// account tokens from the host, or updater credentials are used for feedback.
internal sealed class IssueTransport : IDisposable {
    internal const string Repo="Rhitta122/Ceobe-Bento-Feedback";
    internal const string Base="https://github.com/"+Repo;
    internal const string VerifyPage="https://github.com/login/device";
    internal const string Issues=Base+"/issues";
    internal const string Create="https://api.github.com/repos/"+Repo+"/issues";
    internal const string ClientId="Iv23li0l9mCV2saDE6wq";
    internal static bool Configured=>ClientId.Length>0;
    internal sealed class Problem:Exception {
        internal Problem(string safe):base(safe){}
    }
    internal sealed record Session(string Login,[property:System.Text.Json.Serialization.JsonIgnore]string Secret) {
        public override string ToString()=>Login;
    }
    internal sealed record Ticket(int Number) {
        internal string Url=>Issues+"/"+Number;
    }
    readonly HttpClient http;
    readonly Func<bool> online;
    readonly Func<TimeSpan,CancellationToken,Task> delay;
    readonly string clientId;

    internal IssueTransport(Func<bool> online):this(online,new HttpClientHandler {
        AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false
    },Task.Delay,ClientId) {}
    internal IssueTransport(Func<bool> online,HttpMessageHandler handler,Func<TimeSpan,CancellationToken,Task> delay,string clientId){
        this.online=online;this.delay=delay;this.clientId=clientId;
        http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(25),MaxResponseContentBufferSize=640*1024};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Ceobe-Bento-Feedback/1.0");
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }
    public void Dispose()=>http.Dispose();
    void Check(CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        if(!online())throw new Problem("当前不允许联网。");
        if(clientId.Length==0)throw new Problem("应用登录尚未配置。可使用网页反馈。");
    }
    static string Field(JsonElement obj,string key)=>obj.TryGetProperty(key,out var e)&&e.ValueKind==JsonValueKind.String?e.GetString()!:"";
    static int Integer(JsonElement obj,string key)=>obj.TryGetProperty(key,out var e)&&e.ValueKind==JsonValueKind.Number&&e.TryGetInt32(out var i)?i:0;
    async Task<JsonElement> Request(string url,HttpContent? body, CancellationToken ct,string token="",Action? sending=null){
        using var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,url){Content=body};
        if(token.Length!=0){
            if(url!=Create&&url!="https://api.github.com/user")throw new InvalidOperationException();
            req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
        }
        Check(ct);
        sending?.Invoke();
        using var res=await http.SendAsync(req,ct).ConfigureAwait(false);
        if(res.StatusCode!=(url==Create?HttpStatusCode.Created:HttpStatusCode.OK)){
            var why=(int)res.StatusCode switch{
                401=>"登录已失效，请重新授权。",403=>"权限不足或已达到请求限制，请检查 GitHub 授权。",
                404 or 410=>"反馈仓库或 Issues 暂不可用。",422=>"GitHub 未接受这份报告，请检查内容或稍后再试。",
                429=>"GitHub 限流，请稍后再试。",_=>""};
            if(why.Length!=0)throw new Problem(why);
            throw new HttpRequestException();
        }
        using var json=JsonDocument.Parse(await res.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
        return json.RootElement.Clone();
    }
    internal async Task<Session> Login(Action<string> showCode,CancellationToken ct){
        var start=await Request("https://github.com/login/device/code",
            new FormUrlEncodedContent(new Dictionary<string,string>{{"client_id",clientId}}),ct);
        string user=Field(start,"user_code"),device=Field(start,"device_code");
        int ttl=Integer(start,"expires_in"),interval=Integer(start,"interval");
        if(!Regex.IsMatch(user,@"\A[A-Za-z0-9]{4}-[A-Za-z0-9]{4}\z")||device.Length is <8 or >256||
            Field(start,"verification_uri").TrimEnd('/')!=VerifyPage||ttl<=0||interval<0||interval>120)
            throw new Problem("无法取得 GitHub 设备码，请改用网页反馈。");
        Check(ct);
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(ct);
        stop.CancelAfter(TimeSpan.FromSeconds(Math.Min(ttl,900)));
        var timer=Stopwatch.StartNew();
        showCode(user);
        interval=Math.Max(5,interval);
        try {
            while(timer.Elapsed.TotalSeconds<ttl){
                await delay(TimeSpan.FromSeconds(interval),stop.Token);
                var result=await Request("https://github.com/login/oauth/access_token",
                    new FormUrlEncodedContent(new Dictionary<string,string>{{"client_id",clientId},
                        {"device_code",device},{"grant_type","urn:ietf:params:oauth:grant-type:device_code"}}),stop.Token);
                switch(Field(result,"error")){
                    case "authorization_pending":continue;
                    case "slow_down":interval=Math.Max(interval+5,Math.Clamp(Integer(result,"interval"),0,120));continue;
                    case "access_denied":throw new Problem("GitHub 授权已取消，未提交。");
                    case "expired_token":throw new Problem("验证码已过期，请重新登录。");
                    case "":break;
                    default:throw new Problem("GitHub 拒绝了设备登录，可改用网页反馈。");
                }
                string token=Field(result,"access_token");
                if(!Regex.IsMatch(token,@"\A[A-Za-z0-9_.-]{12,512}\z")||!Field(result,"token_type").Equals("bearer",StringComparison.OrdinalIgnoreCase))
                    throw new Problem("登录信息无效，请重新授权。");
                var identity=await Request("https://api.github.com/user",null,stop.Token,token);
                var name=Field(identity,"login");
                if(!Regex.IsMatch(name,@"\A[A-Za-z0-9_-]{1,100}\z"))throw new Problem("无法确认 GitHub 账号。");
                Check(stop.Token);
                return new Session(name,token);
            }
        }catch(OperationCanceledException)when(!ct.IsCancellationRequested&&stop.IsCancellationRequested){}
        throw new Problem("设备登录已超时，请重新获取验证码。");
    }
    static bool Matches(JsonElement item,string id){
        if(item.ValueKind!=JsonValueKind.Object||item.TryGetProperty("pull_request",out _))return false;
        int n=Integer(item,"number");
        if(n<=0||!string.Equals(new Ticket(n).Url,Field(item,"html_url"),StringComparison.OrdinalIgnoreCase))return false;
        string head=Field(item,"body").Replace("\r\n","\n").Split('\n',2)[0];
        return head=="**小刻的肉鸽便当** · 反馈编号 "+id;
    }
    // User-triggered public lookup only, no login token and no draft in this request.
    internal async Task<Ticket?> Find(string id,CancellationToken ct){
        if(!Regex.IsMatch(id,@"\A[a-f0-9]{12}\z"))throw new InvalidDataException();
        string url="https://api.github.com/search/issues?per_page=2&q="+Uri.EscapeDataString("repo:"+Repo+" is:issue in:body "+id);
        var r=await Request(url,null,ct);
        Check(ct);
        if(Integer(r,"total_count")!=1||!r.TryGetProperty("incomplete_results",out var partial)||partial.ValueKind!=JsonValueKind.False||
           !r.TryGetProperty("items",out var hits)||hits.ValueKind!=JsonValueKind.Array||hits.GetArrayLength()!=1||!Matches(hits[0],id))return null;
        return new Ticket(Integer(hits[0],"number"));
    }
    internal async Task<Ticket> Submit(Session actor,IssueDraft draft,Action sending,CancellationToken ct){
        if(string.IsNullOrWhiteSpace(draft.Title)||string.IsNullOrWhiteSpace(draft.Body)||draft.Body.Length>62000)
            throw new Problem("请检查标题和正文长度。");
        var content=new StringContent(JsonSerializer.Serialize(new{title=draft.Title,body=draft.Body}),Encoding.UTF8,"application/json");
        var result=await Request(Create,content,ct,actor.Secret,sending);
        var ticket=new Ticket(Integer(result,"number"));
        if(!Matches(result,draft.Id))
            throw new InvalidDataException();
        return ticket;
    }
}
