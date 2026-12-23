using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading;
using static Tide.Pantry;
namespace Tide;
public sealed partial class Shell {
    void VerifyFood(string folder,Action<bool,string> check){
        if(!testing||!example||target!=null)throw new InvalidOperationException();
        var baseline=JsonSerializer.Serialize(run);
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pub=key.ExportSubjectPublicKeyInfo();
        var source=new Pref("example/demo",Sum(pub),true);
        var store=Path.Combine(folder,"dry-run");
        int calls=0;
        bool offlineTest=false,corrupt=false,broken=false;
        var hosts=new HashSet<string>();
        var files=new Dictionary<string,byte[]>();
        Task<byte[]> Fetch(Uri uri,int max,CancellationToken token){
            calls++;hosts.Add(uri.Host);
            if(uri.Scheme!="https"||uri.Host!="raw.githubusercontent.com"||
                !uri.AbsolutePath.StartsWith("/example/demo/main/bento/v1/")||!string.IsNullOrEmpty(uri.Query))
                throw new Exception("unexpected network destination");
            if(broken)throw new System.Net.Http.HttpRequestException();
            var bytes=files[uri.Segments[^1]].ToArray();if(corrupt)bytes[0]^=42;
            return Task.FromResult(bytes);
        }
        Pantry OpenStore()=>new(store,BentoReleases.Current,()=>!offlineTest,Fetch);
        pantry=OpenStore();pantry.Configure(source);
        var stage=Catalog.Stages.First(s=>s.enemies.Length>0);
        var relic=Catalog.Items.First(s=>s.type=="收藏品"&&s.id.Length>0);
        bool RelicVisible(){
            string restoreType=itemType,restoreQuery=itemQuery;
            try{
                itemType="收藏品";itemQuery=relic.name;
                var element=Catalog.Sarkaz?StoryBag(false):Catalog.Sui?GardenItem(relic,false):BagCatalog(()=>{});
                element.Measure(new Size(1048,686));element.Arrange(new Rect(0,0,1048,686));element.UpdateLayout();
                return ThemeElements<TextBlock>(element).Any(x=>x.Text.Contains("资料补充　资源校验relic1"));
            }finally{itemType=restoreType;itemQuery=restoreQuery;}
        }
        byte[] JsonOf<T>(T data)=>JsonSerializer.SerializeToUtf8Bytes(data,Pantry.Json);
        void Publish(int release,int format=1,string min="0.19.1",string origin="example/demo"){
            files.Clear();var packs=new List<Part>();
            foreach(string kind in Kinds){
                string id=kind switch{"operator"=>"演示干员","relic"=>relic.id,"enemy"=>stage.enemies[0].id,_=>stage.id};
                if(string.IsNullOrWhiteSpace(id))id="empty";
                var entry=new Pantry.Entry(id,"资源校验"+kind+(kind=="guide"?release:1),kind=="model"?new[]{1,0,0}:null);
                var packet=JsonOf(new Pack(kind,Catalog.Topic,new[]{entry}));
                string digest=Sum(packet);files[digest+".json"]=packet;
                packs.Add(new(kind,Catalog.Topic,digest,packet.Length));
            }
            var body=JsonOf(new Pantry.Index(format,origin,release+".0.0",min,"99.0.0","独立演示",packs.ToArray()));
            files["manifest.json"]=JsonOf(new Envelope(Convert.ToBase64String(body),Convert.ToBase64String(pub),
                Convert.ToBase64String(key.SignData(body,HashAlgorithmName.SHA256))));
        }
        string Bundle(string suffix,bool extra=false){
            string path=Path.Combine(folder,suffix+".zip");
            using var z=ZipFile.Open(path,ZipArchiveMode.Create);
            foreach(var e in files){using var s=z.CreateEntry(e.Key).Open();s.Write(e.Value);}
            if(extra)z.CreateEntry("../outside.exe");
            return path;
        }
        Plan Query()=>pantry.Query(default).GetAwaiter().GetResult();
        void Stage(Plan p)=>pantry.Stage(p,default).GetAwaiter().GetResult();
        void Reject(Action attempt,string message){
            bool caught=false;
            try{attempt();}catch(Exception e)when(e is not OutOfMemoryException){caught=true;}
            check(caught,message);
        }
        bool Shows(string hint){
            var ui=Details(stage);
            ui.Measure(new Size(928,648));ui.Arrange(new Rect(0,0,928,648));ui.UpdateLayout();
            return ThemeElements<TextBlock>(ui).Any(t=>t.Text.Contains(hint));
        }
        check(!RelicVisible(),"未启用资源时藏品不插入补充文本");
        Publish(1);
        var first=Query();
        check(calls==1&&first.Changed.Length==6&&pantry.Current==null,"仅查清单");
        Stage(first);
        check(calls==7&&pantry.Pending&&!pantry.Activate(true)&&pantry.Current==null,"识别时只暂存");
        bool previousBusy=busy;busy=true;ReadyFood();busy=previousBusy;
        check(pantry.Pending&&pantry.Current==null,"繁忙时实际切换入口保持排队");
        if(Playing){ReadyFood();check(pantry.Current==null&&pantry.Pending,"已有对局保持排队");}
        check(pantry.Activate(false)&&Shows("资源校验guide1")&&Shows("资源校验map1")&&Shows("资源校验model1"),"关卡实际控件刷新");
        check(ResourceLine("operator","演示干员")=="资源校验operator1"&&ResourceLine("relic",relic.id)=="资源校验relic1","干员藏品按主题读取");
        check(pantry.Text(Themes.First(t=>t!=Catalog.Topic),"relic",relic.id)=="","主题无串用");
        check(RelicVisible()&&Shows("资源校验enemy1"),"四主题实际藏品页和敌人条目显示签名资料");
        var same=Query();Stage(same);
        check(calls==8&&same.Changed.Length==0&&!pantry.Pending,"同版只查清单不取包");
        Publish(2);
        var next=Query();
        check(next.Changed.Length==1&&next.Changed[0].Kind=="guide","单个攻略变更");
        broken=true;Reject(()=>Stage(next),"断网保持旧版");broken=false;
        corrupt=true;Reject(()=>Stage(next),"校验失败拒绝");corrupt=false;
        using var canceled=new CancellationTokenSource();canceled.Cancel();
        Reject(()=>pantry.Stage(next,canceled.Token).GetAwaiter().GetResult(),"中断保留旧版");
        check(!pantry.Pending&&Shows("资源校验guide1"),"中断后可用");
        int before=calls;Stage(next);
        check(calls==before+1&&pantry.Activate(false)&&Shows("资源校验guide2")&&!Shows("资源校验guide1"),"仅传一个变化包并刷新文字");
        pantry=OpenStore();
        check(Shows("资源校验guide2")&&pantry.Activate(false,true)&&Shows("资源校验guide1")&&pantry.Paused,"重开和回滚均生效");
        Publish(3,2);Reject(()=>Query(),"格式不兼容");
        Publish(3,1,"98.0.0");Reject(()=>Query(),"客户端版本不兼容");
        Publish(3,1,"0.19.1","example/other");Reject(()=>Query(),"签名相同但仓库不符");
        Publish(3);files["manifest.json"][10]^=2;Reject(()=>Query(),"清单篡改");
        Publish(3);
        Reject(()=>Pantry.Verify(files["manifest.json"],source with{Pin=new string('0',64)},BentoReleases.Current),"签名公钥不符");
        offlineTest=true;before=calls;Reject(()=>Query(),"离线禁网络");
        Reject(()=>pantry.Import(Bundle("escape",true)),"拒绝越界和程序附件");
        var good=Bundle("offline");pantry.Import(good);
        check(calls==before&&pantry.Pending&&pantry.Activate(false)&&Shows("资源校验guide3"),"严格离线导入零请求");
        pantry.Import(good);check(!pantry.Pending,"重复离线包跳过");
        Reject(()=>pantry.Configure(source with{Repo="example/other"}),"使用中禁止直接换来源");
        Reject(()=>pantry.Configure(source with{Pin=new string('0',64)}),"使用中禁止直接换指纹");
        var path=Path.Combine(store,pantry.Current!.Meta.Packs.Single(p=>p.Kind=="guide").Hash+".json");
        File.WriteAllText(path,"损坏");
        pantry=OpenStore();check(pantry.Recovered&&Shows("资源校验guide1"),"损坏后恢复上个可用版本");
        check(pantry.Paused&&calls==before,"恢复后暂停资源自动更新，不发请求");
        Publish(2);
        var down=Bundle("older");Reject(()=>pantry.Import(down),"故障回退后仍拒绝手动降级");
        Publish(3);var newSignature=Bundle("different");Reject(()=>pantry.Import(newSignature),"拒绝同版本的另一份签名清单");
        File.WriteAllBytes(path,new byte[3*1024*1024]);
        pantry.Import(good);
        check(pantry.Pending&&Shows("资源校验guide1")&&!pantry.Activate(true),"超长缓存重建，忙碌时保留回退版");
        pantry=OpenStore();check(pantry.Pending&&pantry.Activate(false)&&Shows("资源校验guide3"),"重开后复验待生效包，原签名离线修复");
        pantry=OpenStore();
        check(pantry.Current?.Meta.Version=="3.0.0"&&!pantry.Recovered&&calls==before,"修复版重读一致且离线零请求");
        var junk=Path.Combine(folder,"incomplete");
        Directory.CreateDirectory(junk);File.WriteAllText(Path.Combine(junk,"source.json"),"{\"Repo\":null,\"Pin\":null,\"Auto\":true}");
        var invalidSource=new Pantry(junk,BentoReleases.Current,()=>false,Fetch);
        check(invalidSource.Recovered&&!invalidSource.Source.Auto&&invalidSource.Source.Pin==""&&invalidSource.Paused,"损坏的来源不能开启资源连接");
        check(RelicVisible(),"恢复后重新打开藏品显示已生效内容");
        check(hosts.SetEquals(new[]{"raw.githubusercontent.com"}),"只访问 GitHub 模拟传输，无 Mirror 请求");
        var view=ReleaseSettings();view.Measure(new Size(760,1500));view.Arrange(new Rect(0,0,760,1500));view.UpdateLayout();
        check(ThemeElements<TextBlock>(view).Any(v=>v.Text=="资源更新"),"版本更新页含资源入口");
        check(JsonSerializer.Serialize(run)==baseline,"测试存档无更改");
    }
}
