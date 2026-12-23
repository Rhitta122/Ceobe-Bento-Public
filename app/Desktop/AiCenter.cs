using System.Security;
using System.Threading;
using System.Windows.Automation;
namespace Tide;

public sealed partial class Shell{
    const string AiCurrent="ai-v1-selected";
    int aiGeneration;
    CancellationTokenSource? probing;
    AiProfile Profile(){
        var raw=db.Setting(AiCurrent);
        return AiProfile.Read(raw)??AiProfile.Default(1);
    }
    AiProfile Remembered(int provider){
        var current=Profile();
        if(current.Provider==provider)return current;
        var p=AiProfile.Read(db.Setting("ai-v1-preset-"+provider));
        return p?.Provider==provider?p:AiProfile.Default(provider);
    }
    void ForgetAi(){
        aiGeneration++;
        activeReview?.Cancel();probing?.Cancel();
        apiSession?.Dispose();apiSession=null;
    }
    bool AiEnabled=>!closed&&!testing&&!offline&&!example;
    bool CanUse(AiProfile p)=>AiEnabled&&p.Error()==""&&
        (p.Local||apiSession!=null);
    static bool KeyOk(SecureString key){
        if(key.Length is <1 or >1024)return false;
        var data=Marshal.SecureStringToBSTR(key);
        try{
            for(int i=0;i<key.Length;i++)if(Marshal.ReadInt16(data,i*2) is <33 or >126)return false;
            return true;
        }finally{Marshal.ZeroFreeBSTR(data);}
    }
    bool ApplyAi(AiProfile p,SecureString secret,out string statusText){
        statusText=p.Error();
        if(statusText!="")return false;
        if(!AiEnabled||astraBusy||installingBuild){statusText="离线、演示或任务进行中，未更改连接。";return false;}
        if(secret.Length!=0&&!KeyOk(secret)){statusText="密钥格式无效，请检查空格。";return false;}
        var keep=p==Profile()&&secret.Length==0;
        if(secret.Length!=0){
            var data=Marshal.SecureStringToBSTR(secret);
            try{
                var value=Marshal.PtrToStringBSTR(data);
                if(value.Length>=6&&(p.Model.Contains(value)||p.Base.Contains(value))){statusText="请从地址和模型名中移除密钥。";return false;}
            }finally{Marshal.ZeroFreeBSTR(data);}
        }
        if(!keep)ForgetAi();
        try{
            db.Set("ai-v1-preset-"+p.Provider,p.Save());
            db.Set(AiCurrent,p.Save());
        }catch(Exception){statusText="未能保存配置，请检查存档目录。";return false;}
        if(secret.Length!=0){apiSession=secret.Copy();apiSession.MakeReadOnly();}
        statusText="已保存到当前主题，密钥仅用于此次会话。";
        return true;
    }
    Task<PlayerReview.Reply> DispatchAi(AiProfile p,int revision,string text,CancellationToken ct){
        if(aiGeneration!=revision||p!=Profile()||!CanUse(p)||ct.IsCancellationRequested)
            return Task.FromResult(new PlayerReview.Reply("连接已改变或当前不可用，未发送。请重新预览。"));
        return DirectReview.Send(p,apiSession,text,ct);
    }
    UIElement AiNotice(AiProfile profile){
        string summary=profile.Provider switch{
            2 or 3=>"确认是你信任的本机服务。若它转发到云端，正文可能外传，调用也可能收费。",
            1=>"网关能读取密钥和正文。请先核对地址，测试与复盘都可能收费。",
            _=>"填密钥前先核对服务地址。服务商可读取发送的正文，测试与复盘都可能收费。"
        };
        var details=V();
        void Line(string heading,string body){
            details.Children.Add(WrapText(heading+"　"+body,13,Ink,M(0,6,0,0)));
        }
        Line("费用","先查服务价格和余额，建议设置消费上限。最大输出长度不能限制总费用。请求发出后，即使取消或超时也可能计费。");
        Line("密钥","请使用独立、限额的密钥，只填在 API Key 栏。不要写进地址、模型名或反馈，也不要发截图给别人。泄露后请立刻到服务商后台撤销。");
        Line("隐私","连接测试只发示例文字。萨米复盘只发确认页展示的文字，不附截图、开荒笔记或存档文件。服务商或网关可能保存请求，请先查看其隐私政策。");
        Line("保存","地址和模型配置随主题保存在本机。输入的密钥只在内存中使用，改配置、换主题、开启严格离线或退出时清除。严格离线也会暂停本机 AI。");
        Line("结果","模型建议可能出错，请对照实际关卡判断。不接入 API 也能使用本地识图、路线和笔记。");
        details.Visibility=Visibility.Collapsed;
        var toggle=Named(B("展开须知",()=>{},Lift,Ink,28,null,9),"API 使用须知");
        toggle.Click+=(_,_)=>{
            bool open=details.Visibility!=Visibility.Visible;
            details.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            toggle.Content=T(open?"收起须知":"展开须知",13,Ink,true);
        };
        var note=Boxed(V(Pair(V(T("API 使用须知",14,Amber,true),WrapText(summary,13,Ink,M(0,3,10,0))),toggle),details),Skin.Tile,0,10);
        note.BorderBrush=C(Amber);note.BorderThickness=M(3,0,0,0);note.Margin=M(0,10,0,1);
        return note;
    }
    StackPanel ConnectionSettings(){
        var draft=Profile();
        bool advanced=false,needAddress=draft.Unconfigured;
        Action toggleDetails=()=>{};
        var details=Named(B("高级设置",()=>toggleDetails(),Lift,Ink,32,null,12),"AI 高级设置");
        var wrap=V();
        var fields=new Border();
        var providers=new WrapPanel();
        var top=T("",13,Skin.Accent,true);
        var notice=WrapText("",12,Sub,M(0,6,0,4));
        wrap.Children.Add(Pair(H(T("API 连接",17,Ink,true),MarginOf(top,M(12,4,0,0))),details));
        wrap.Children.Add(WrapText("可选，用于萨米战后文字复盘。保存不会发送请求。",13,Sub,M(0,3,0,3)));
        wrap.Children.Add(providers);wrap.Children.Add(fields);wrap.Children.Add(notice);
        var password=new PasswordBox{MaxLength=1024,Height=36,Padding=M(8,0,8,0),VerticalContentAlignment=VerticalAlignment.Center,
            Background=C(Bg),Foreground=C(Ink),BorderBrush=C(Line),IsEnabled=AiEnabled};
        AutomationProperties.SetName(password,"会话 API Key");
        bool dirty=false;bool selection=false;
        void Label(){
            top.Text=offline?"严格离线":example||testing?"演示模式":dirty?"待保存":draft.Unconfigured?"未连接":
               apiSession!=null?"本次会话已保存":draft.Local?"本机服务":"未填写密钥";
        }
        void Edited(bool erase=true){
            if(selection)return;
            selection=true;dirty=true;ForgetAi();
            if(erase)password.Clear();
            selection=false;Label();
            notice.Text=erase?"配置已修改，请重新填写密钥。":"点「保存」后仅在本次会话中使用。";
        }
        password.PasswordChanged+=(_,_)=>Edited(false);
        void Render(){
            selection=true;
            fields.Child=null;providers.Children.Clear();
            details.Content=T(advanced?"收起高级设置":"高级设置",13,Ink,true);
            providers.Margin=advanced?M(0,9,0,0):M();
            if(advanced)foreach(int index in new[]{1,2,3,0,4,5,6}){
                var selected=draft.Provider==index;var name=AiProfile.Providers[index];
                var b=Named(B(name,()=>{
                    if(index==draft.Provider)return;
                    Edited();draft=Remembered(index);needAddress=draft.Unconfigured;Render();
                },selected?Skin.Banner:Skin.Tile,selected?Skin.InkOnAccent:Ink,31,null,9),"AI 服务 · "+name);
                providers.Children.Add(MarginOf(b,M(0,0,5,5)));
            }
            var panel=V();fields.Child=panel;
            var address=Input(draft.Base,"接口根目录，如 https://example.org/v1");address.MaxLength=384;
            address.IsReadOnly=draft.Provider is 0 or 4 or 6;
            var model=Input(draft.Model,"服务端提供的模型 ID");model.MaxLength=180;
            var limit=Input(draft.Limit.ToString(),"16 到 131072");limit.MaxLength=6;
            AutomationProperties.SetName(address,"AI Base URL");AutomationProperties.SetName(model,"AI 模型");AutomationProperties.SetName(limit,"AI 输出上限");
            AiProfile Capture()=>draft with{Base=address.Text.Trim().TrimEnd('/'),Model=model.Text.Trim(),
                Limit=int.TryParse(limit.Text,out int number)?number:0};
            toggleDetails=()=>{
                if(advanced||needAddress){
                    var next=Capture();
                    if(advanced&&next!=AiProfile.Default(1)&&next.Error()!=""){notice.Text=next.Error()+" 可选「自定义网关」返回通用接入。";return;}
                    draft=next;needAddress=next.Unconfigured||needAddress&&dirty;
                }
                advanced=!advanced;
                Render();
            };
            void PairFields(FrameworkElement x,FrameworkElement y){
                var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
                row.Children.Add(x);var side=MarginOf(y,M(12,0,0,0));Grid.SetColumn(side,1);row.Children.Add(side);
                panel.Children.Add(row);
            }
            FrameworkElement L(string name,UIElement box)=>V(T(name,13,Sub,false,M(0,7,0,4)),box);
            if(password.Parent is Panel last)last.Children.Remove(password);
            if(!advanced){
                if(needAddress){
                    address.IsEnabled=AiEnabled;
                    address.TextChanged+=(_,_)=>Edited();
                    panel.Children.Add(L("API 地址  ·  填写服务商提供的 Base URL",address));
                    panel.Children.Add(WrapText("使用 Chat 兼容接口和服务端默认模型。如需指定模型或更改协议，请展开「高级设置」。",12,Sub,M(0,5,0,0)));
                }else{
                    var dest=draft.Base;
                    var change=Named(B("更换地址",()=>{
                        Edited();draft=AiProfile.Default(1);needAddress=true;Render();
                    },Lift,Ink,28,null,9),"更换 API 地址");
                    change.IsEnabled=AiEnabled;
                    panel.Children.Add(Pair(WrapText("发送至  "+dest,13,Skin.Accent,M(0,6,10,0)),change));
                }
                panel.Children.Add(AiNotice(draft));
                panel.Children.Add(L(needAddress||draft.Local?"API Key  ·  仅本地服务可留空":"API Key",password));
            }else{
                foreach(var entry in new[]{address,model,limit})entry.TextChanged+=(_,_)=>Edited();
                var protocol=Pick(AiProfile.Protocols[draft.Protocol],AiProfile.Protocols.Take(3),i=>{
                    if(i==draft.Protocol)return;Edited();draft=Capture() with{Protocol=i};Render();
                });
                protocol.IsEnabled=draft.Provider<=3;
                var levels=AiProfile.Efforts.Select(l=>l==""?"模型默认":l).ToArray();
                var effort=Pick(draft.Effort==""?"模型默认":draft.Effort,levels,i=>{
                    if(draft.Effort==AiProfile.Efforts[i])return;Edited();draft=Capture() with{Effort=AiProfile.Efforts[i]};Render();
                });
                PairFields(L("Base URL",address),L("接口协议",protocol));
                PairFields(L(draft.Provider==1?"模型 ID  ·  留空由服务端指定":"模型名称",model),L("推理强度",effort));
                panel.Children.Add(AiNotice(draft));
                PairFields(L("API Key  /  本次会话，限本地服务可留空",password),L("最大输出长度  /  tokens",limit));
                panel.Children.Add(WrapText(draft.Provider==0?"优先使用 Responses。选 Chat 时建议用 max_completion_tokens。强度可选「模型默认」。":
                    "兼容接口，实际可用性取决于服务和模型。「模型默认」不传推理强度。远程地址须用 HTTPS。",12,Sub,M(0,6,0,3)));
            }
            var result=WrapText("",12,Amber,M(0,5,0,0));
            var test=Named(B("测试连接",()=>{},Lift,Ink,36),"测试 AI 连接");
            var save=Named(B("保存",()=>{
                using var entered=password.SecurePassword;
                var p=!advanced&&!needAddress?draft:Capture();
                if(p.Error()!=""){result.Text=p.Error();return;}
                if(!advanced&&!p.Local&&apiSession==null&&entered.Length==0){
                    result.Text="请先输入 API Key。";return;
                }
                if(ApplyAi(p,entered,out string status)){
                    selection=true;password.Clear();selection=false;draft=p;dirty=false;
                    needAddress=false;
                    if(!advanced)Render();else{Label();test.IsEnabled=CanUse(p);}
                }
                notice.Text=status;result.Text="";
            },Skin.Banner,Skin.InkOnAccent,36),"保存 AI 配置");
            save.IsEnabled=AiEnabled;
            test.IsEnabled=AiEnabled&&!draft.Unconfigured;
            var clear=Named(B("清除密钥",()=>{
                ForgetAi();selection=true;password.Clear();selection=false;Label();notice.Text="已清除本次会话密钥。";result.Text="";
            },Lift,Ink,36),"清除 AI 密钥");
            clear.IsEnabled=AiEnabled;
            var stop=B("取消测试",()=>probing?.Cancel(),Skin.Tile,Ink,36);stop.Visibility=Visibility.Collapsed;
            test.Click+=async(_,_)=>{
                var p=Profile();int revision=aiGeneration;
                if(dirty||draft!=p){result.Text="请先保存配置。";return;}
                if(!CanUse(p)||astraBusy||probing!=null){result.Text="请检查密钥、服务或离线设置。";return;}
                if(MessageBox.Show(deskWindow??this,p.Target+"\n"+p.Summary+"\n\n请核对服务地址。只发送以下测试文字，可能计费。即使取消，已发出的请求仍可能产生费用。\n"+DirectReview.Probe,
                    "测试 AI 连接",MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK||
                    !test.IsLoaded||revision!=aiGeneration||!CanUse(p)||astraBusy)return;
                using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(30));
                probing=cts;activeReview=cts;astraBusy=true;test.IsEnabled=false;stop.Visibility=Visibility.Visible;
                result.Text="正在测试，最多等待 30 秒…";
                try{
                    var reply=await DispatchAi(p,revision,DirectReview.Probe,cts.Token);
                    cts.Token.ThrowIfCancellationRequested();
                    if(revision==aiGeneration)result.Text=reply.Success?"已收到完整回复。仅验证本次连接。":reply.Text;
                }catch(OperationCanceledException){result.Text="已取消或超时，未重试。";}
                catch(Exception){result.Text="未能连接，请检查地址和服务状态。未重试。";}
                finally{activeReview=probing=null;astraBusy=false;stop.Visibility=Visibility.Collapsed;test.IsEnabled=AiEnabled;}
            };
            panel.Children.Add(MarginOf(H(save,MarginOf(test,M(7,0,7,0)),clear,MarginOf(stop,M(7))),M(0,9,0,1)));
            panel.Children.Add(result);
            selection=false;Label();
            notice.Text=!AiEnabled?"严格离线、演示和测试模式下不会发送，原有本地统计照常使用。":
                dirty?"请保存改动后再测试。":draft.Unconfigured?"暂未连接任何服务。不填写也能正常使用本地功能。":"密钥仅保留在本次会话。切换主题、更改配置或开启严格离线都会清除。";
        }
        wrap.Unloaded+=(_,_)=>{probing?.Cancel();selection=true;password.Clear();selection=false;};
        Render();return wrap;
    }
}
