using Microsoft.Win32;
using System.Threading;
namespace Tide;

public sealed partial class Shell {
    Pantry pantry=null!;
    Pantry.Plan? offer;
    CancellationTokenSource? foodStop;
    bool retryLater,automaticFood,onlineTransfer;
    string foodNote="";
    string ResourceLine(string kind,string id)=>pantry.Text(Catalog.Topic,kind,id);
    void AddResourceRelic(StackPanel panel,string? itemId){
        if(!string.IsNullOrEmpty(itemId)&&ResourceLine("relic",itemId) is {Length:>0} text)
            panel.Children.Add(WrapText("资料补充　"+text,12,Mint,M(0,4,0,4)));
    }
    string ResourcePrediction(string id)=>pantry.Prediction(Catalog.Topic,id,run.Floor,run.Roster.Count);
    bool Playing=>!run.Done&&(run.Map!=null||run.Floor>0||run.Bag.Count>0||run.Roster.Count>0||run.Steps.Count>0||run.StageId!="");
    bool ResourceBusy=>Occupied||installingBuild||Playing||autoScan&&target!=null&&!disconnected;
    bool ResourceOnline=>!testing&&!example&&!closed&&!offline&&!forceOffline;
    void InitFood(){
        pantry=new Pantry(Path.Combine(testing||example?db.Root:UpdateSlots.Home,"便当资源"),BentoReleases.Current,()=>ResourceOnline);
        if(pantry.Recovered)foodNote="上次资源不可用，已恢复可用资料。请重新核对来源。";
    }
    void RefreshFood(){
        if(!closed&&optionsSection==7&&showResources&&(currentPage==5||deskWindow!=null))Nav(5);
    }
    void ReadyFood(){
        if(!pantry.Pending||closed||retryLater||ResourceBusy||foodStop!=null)return;
        try{
            if(pantry.Activate(false)){foodNote="已启用资源 "+pantry.Current!.Meta.Version;offer=null;RefreshFood();}
        }catch(Exception ex)when(ex is not OutOfMemoryException){
            retryLater=true;foodNote="暂存资源重新校验失败，保留当前版本。";RefreshFood();
        }
    }
    async Task CheckFood(bool install=false,bool automatic=false,string? local=null){
        if(foodStop!=null||closed||installingBuild)return;
        if(local==null&&(!ResourceOnline||pantry.Source.Pin==""))return;
        if(automatic&&(!Choice().Notify||!pantry.Source.Auto||pantry.Paused||pantry.Pending))return;
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(80));foodStop=stop;automaticFood=automatic;onlineTransfer=local==null;
        foodNote=local!=null?"核验本地包…":install?"下载变更包…":"正在检查 GitHub 资源清单…";
        if(!automatic)RefreshFood();
        try{
            if(local!=null){
                offer=null;await Task.Run(()=>pantry.Import(local));
            }else{
                var plan=install?offer:await pantry.Query(stop.Token);
                if(plan==null||stop.IsCancellationRequested||closed||offline)return;
                offer=plan;
                if(plan.Changed.Length==0&&pantry.Current?.Meta.Version==plan.Meta.Version){
                    offer=null;foodNote="当前资源已是最新版。";return;
                }
                foodNote="已检查，按需下载变更包。";
                if(!install&&!automatic)return;
                if(automatic&&(!Choice().Notify||!pantry.Source.Auto))return;
                await pantry.Stage(plan,stop.Token);
            }
            offer=null;retryLater=false;
            foodNote=pantry.Pending?"已校验。结束对局并暂停识别后自动生效。":"资源未变化。";
        }catch(OperationCanceledException){foodNote="下载已取消或超时，当前资源保留。";}
        catch(System.Net.Http.HttpRequestException){foodNote="GitHub 资源暂不可用，请检查网络、公开读取权限和仓库地址。";}
        catch(Exception ex)when(ex is not OutOfMemoryException){foodNote="资源未通过来源、版本或文件校验，当前资源保留。";}
        finally{
            foodStop=null;automaticFood=false;
            if(!closed){ReadyFood();if(!automatic||offer!=null||pantry.Pending)RefreshFood();}
        }
    }
    StackPanel FoodPanel(){
        var pref=pantry.Source;
        var active=pantry.Current?.Meta.Version??"随程序附带";
        var flag=pantry.Pending?"  ·  等待空闲":pantry.Paused?"  ·  自动更新暂停":"";
        var panel=V(Pair(T("资源更新",16,Ink,true),T(active+flag,13,Amber,true)),
            WrapText("按需更新干员、藏品、关卡、敌人、攻略和条件提示。只读取指定的 GitHub 公开资源仓库。",13,Sub,M(0,4)),
            WrapText(pref.Pin==""?"未绑定，默认关闭。等发布方提供资源仓库和签名公钥 SHA-256 指纹后再填写。请勿填入程序私库或令牌。":"首次暂存后锁定来源。导入本地 ZIP 也须匹配这里的仓库和签名公钥指纹。",12,pref.Pin==""?Amber:Sub,M(0,3,0,6)));
        var repo=Input(pref.Repo,"GitHub 所有者/仓库名");repo.MaxLength=140;
        var pin=Input(pref.Pin,"公钥指纹，64 位十六进制");pin.MaxLength=64;
        panel.Children.Add(Pair(T("资源仓库",13),repo));panel.Children.Add(Gap(4));
        panel.Children.Add(Pair(T("公钥指纹",13),pin));panel.Children.Add(Gap(7));
        bool free=foodStop==null&&!installingBuild,ready=pref.Pin!=""&&ResourceOnline;
        pin.Width=repo.Width=280;pin.IsReadOnly=repo.IsReadOnly=!free||pantry.Current!=null||pantry.Pending;
        var actions=new WrapPanel();
        var hint=WrapText(foodNote,12,Amber,M(0,6,0,0));
        void KeyButton(string title,Action action,bool enabled){
            var button=B(title,action,Slate,Mint,34);button.IsEnabled=enabled;actions.Children.Add(MarginOf(button,M(0,0,6,5)));
        }
        void Save(bool auto){
            try{
                pantry.Configure(new(repo.Text.Trim(),pin.Text.Trim().ToLowerInvariant(),auto));
                offer=null;foodNote="资源来源已保存。";RefreshFood();
            }catch(Exception ex)when(ex is not OutOfMemoryException){hint.Text="仓库或指纹无效，原设置保留。";}
        }
        KeyButton("保存来源",()=>Save(pref.Auto),free&&pantry.Current==null&&!pantry.Pending);
        KeyButton("检查资源",()=>_ = CheckFood(),free&&ready);
        KeyButton("下载变更",()=>_ = CheckFood(true),free&&ready&&offer!=null);
        KeyButton("导入资源包",()=>{
            var open=new OpenFileDialog{Filter="小刻签名资源包|*.zip",Multiselect=false};
            if(open.ShowDialog()==true)_=CheckFood(local:open.FileName);
        },free&&pref.Pin!="");
        KeyButton("自动更新 · "+(pref.Auto?"开":"关"),()=>Save(!pref.Auto),free&&pref.Pin!="");
        if(foodStop!=null&&onlineTransfer)KeyButton("取消下载",()=>foodStop?.Cancel(),true);
        if(pantry.Previous)KeyButton("切回上一版",()=>{
            try{
                if(!pantry.Activate(ResourceBusy,true)){hint.Text="对局或识别期间暂不切换。";return;}
                foodNote="已切换。自动更新暂停，可手动检查新版。";offer=null;RefreshFood();
            }catch(Exception ex)when(ex is not OutOfMemoryException){hint.Text="旧版资源校验失败，当前资料保留。";}
        },free&&!pantry.Pending);
        panel.Children.Add(actions);
        if(offer is {} next)panel.Children.Add(WrapText(next.Meta.Version+" · "+next.Changed.Length+" 包 / "+
            ((next.Changed.Sum(p=>p.Size)+1023)/1024)+" KB   "+next.Meta.Changes,13,Mint,M(0,4)));
        panel.Children.Add(WrapText(offline||forceOffline?"严格离线，仅可导入签名资源包。":pref.Pin==""?"等待可信来源，当前不会联网检查资源。":"关闭程序启动检查时，也会暂停自动检查资源。",12,Sub));
        panel.Children.Add(hint);return panel;
    }
}
