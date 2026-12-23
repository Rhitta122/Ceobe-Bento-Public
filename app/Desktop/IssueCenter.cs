using Microsoft.Win32;
using System.Threading;

namespace Tide;
public sealed partial class Shell {
    string scriptExcerpt="";
    IssuePhoto? feedbackImage;
    string reportId=IssueDraft.NewId();
    CancellationTokenSource? feedbackStop;
    bool PostingAllowed=>!closed&&!offline&&!forceOffline&&!testing&&!example;
    IssueTransport.Ticket? feedbackReceipt;
    bool uncertainPost;
    void FeedbackHome(){
        if(currentPage==5&&optionsSection==8)return;
        optionsSection=8;
        Nav(5);
    }
    void ClearAttachments(){
        scriptExcerpt="";feedbackImage=null;includeTrace=false;
    }
    void NewFeedback(){
        issueTitle="";issueSteps="";issueArea=0;ClearAttachments();
        reportId=IssueDraft.NewId();feedbackReceipt=null;uncertainPost=false;RememberIssue();
    }
    void OpenFeedbackPage(string url,TextBlock status){
        if(!PostingAllowed)return;
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(Exception){status.Text="请在浏览器手动打开 "+url;}
    }
    void PhotoWindow(IssuePhoto photo){
        if(testing)return;
        var image=new Image{Source=photo.Preview,Stretch=Stretch.Uniform,StretchDirection=System.Windows.Controls.StretchDirection.DownOnly};
        var win=new Window{Owner=deskWindow??this,Title=$"公开截图预览   ·   {photo.Width} × {photo.Height}",
            Content=image,Width=Math.Min(photo.Width+44,SystemParameters.WorkArea.Width-80),MinWidth=360,
            Height=Math.Min(photo.Height+62,SystemParameters.WorkArea.Height-80),MinHeight=240,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=C(Bg),ShowInTaskbar=false};
        win.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)win.Close();};win.ShowDialog();
    }
    FrameworkElement AttachmentEditor(TextBlock message){
        var photo=new Border();var script=new Border();
        void Choose(bool screenshot){
            if(testing)return;
            var dialog=new OpenFileDialog{Title=screenshot?"选择已遮挡私人信息的截图":"选择复现脚本 · 仅提取文字",
                Filter=screenshot?"PNG / JPEG|*.png;*.jpg;*.jpeg":"UTF-8 文本|*.txt;*.json;*.py;*.lua;*.ps1;*.js;*.cs;*.yaml;*.yml",
                Multiselect=false,CheckFileExists=true};
            if(dialog.ShowDialog(deskWindow??this)!=true)return;
            try{
                var bytes=IssueDraft.PickedFile(dialog.FileName,screenshot);
                if(screenshot)feedbackImage=IssuePhoto.Compress(bytes);
                else scriptExcerpt=IssueDraft.ScriptText(bytes);
                message.Text=screenshot?"已压缩并移除图片元数据。画面中的账号、UID 和聊天内容需自行遮挡。":"仅附脱敏后的脚本文字。请在预览中检查业务数据和未识别的密钥。";
                Refresh();
            }catch(Exception){
                message.Text=screenshot?"未添加。请选本机 PNG 或 JPEG，最大 12 MB、3600 万像素。":"未添加。请选 6000 字以内的本机 UTF-8 文本，勿含私钥或二进制内容。";
            }
        }
        void Refresh(){
            script!.Child=scriptExcerpt.Length==0?Named(B("＋ 脚本",()=>Choose(false),Slate,Ink,30,null,9),"添加复现脚本"):
                Named(B($"脚本 {scriptExcerpt.Length} 字   ×",()=>{scriptExcerpt="";Refresh();message.Text="已移除脚本。";},Lift,Amber,30,null,9),"移除复现脚本");
            photo!.Child=feedbackImage==null?Named(B("＋ 截图",()=>Choose(true),Slate,Ink,30,null,9),"添加反馈截图"):
                Named(B($"截图 {feedbackImage.Width}×{feedbackImage.Height}   ×",()=>{feedbackImage=null;Refresh();message.Text="已移除截图。";},Lift,Amber,30,null,9),"移除反馈截图");
        }
        Refresh();
        var read=Named(B("查看工单截图",()=>{
            if(testing)return;
            try{PhotoWindow(IssuePhoto.Unpack(Clipboard.GetText()));}
            catch(Exception){message.Text="请先在 GitHub 工单中展开截图，复制以 BENTO-JPG-1 开头的整段代码。只在本机读取。";}
        },"Transparent",Sub,30,null,5),"查看工单截图");
        read.ToolTip="仅在点击时读取剪贴板中的截图代码，离线解码。";
        return Pair(H(script,MarginOf(photo,M(8))),read);
    }
    void DirectFeedback(StackPanel host,SupportReport report,Action back,TextBlock hint,Button edit){
        var box=new StackPanel{Margin=M(0,6,0,4)};
        var note=WrapText("",13,Sub,M(0,0,0,5));
        var strip=new WrapPanel();
        IssueTransport.Session? account=null;
        bool live=true;
        bool busy=false;
        var stop=new CancellationTokenSource();
        IssueDraft? draft=null;
        try{draft=IssueDraft.Freeze(report,reportId);}catch(InvalidDataException){}
        void Leave(){
            if(!live)return;
            live=false;account=null;stop.Cancel();
            if(feedbackStop==stop)feedbackStop=null;
            if(!busy)stop.Dispose();
        }
        box.Unloaded+=(_,_)=>Leave();
        // Settings may reattach the very same viewer after the user changes tabs.
        box.Loaded+=(_,_)=>{if(!live)back();};
        var ready=draft!=null&&PostingAllowed&&IssueTransport.Configured&&issueTitle.Trim().Length>0&&issueSteps.Trim().Length>0;
        Button ActionButton(string name,Action action,bool primary=false){
            var b=Named(B(name,action,primary?Skin.Banner:Slate,primary?Skin.InkOnAccent:Ink,34,null,11),name);
            b.Margin=M(0,0,8,2);strip.Children.Add(b);return b;
        }
        bool Current()=>live&&PostingAllowed&&!stop.IsCancellationRequested&&box.IsLoaded&&optionsSection==8;
        void Draw(string msg=""){
            strip.Children.Clear();
            if(feedbackReceipt!=null||uncertainPost){back();return;}
            if(account==null){
                note.Foreground=C(msg==""?Sub:Amber);
                note.Text=msg!=""?msg:!PostingAllowed?"当前模式仅可在本机预览和导出。":!IssueTransport.Configured?"应用登录尚未启用，请使用下方网页入口。":
                    draft==null?"公开报告过长，请缩短脚本或取消截图。":!ready?"请填写标题和复现步骤，再使用 GitHub 提交。":"确认后将在 GitHub 公开用户名、反馈正文和所选附件。登录不会发送报告。成功后显示工单号。";
                var login=ActionButton("登录 GitHub",()=>_ = Go(false),true);
                login.IsEnabled=ready&&!busy;
            }else{
                note.Text="将以 @"+account.Login+" 的身份公开提交到 "+IssueTransport.Repo+"。";
                ActionButton("确认公开提交",()=>_ = Go(true),true);
                ActionButton("退出本次登录",()=>{account=null;Draw();});
            }
        }
        async Task Go(bool submit){
            if(busy||draft==null||!Current()||!ready||feedbackReceipt!=null||uncertainPost||feedbackStop!=null)return;
            var actor=account;
            if(submit&&actor==null)return;
            if(submit){
                string parts="反馈正文"+(report.LogText!=""?"、脱敏日志":"")+(report.Script!=""?"、脚本文字":"")+(report.Photo!=null?"、压缩截图":"");
                if(MessageBox.Show(deskWindow??this,"将以 @"+actor!.Login+" 提交到 "+IssueTransport.Repo+"。\n\n公开内容包括"+parts+"。任何人都可查看或复制。确认已检查并同意公开？",
                    "公开提交反馈",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK||!Current())return;
            }
            bool sent=false;string status="";
            busy=true;feedbackStop=stop;edit.IsEnabled=!submit;
            strip.Children.Clear();
            note.Text=submit?"正在提交，关闭页面不会撤回已发出的请求。":"正在向 GitHub 申请一次性设备码，尚未发送报告。";
            if(!submit)ActionButton("取消登录",()=>stop.Cancel());
            try{
                using var api=new IssueTransport(Current);
                if(!submit){
                    var result=await api.Login(code=>{
                        if(!Current())return;
                        note.Text="设备码   "+code+"    ·    仅在 github.com/login/device 输入，核对应用名称后授权。请勿把代码发给他人。";
                        strip.Children.Clear();
                        ActionButton("前往 GitHub 授权",()=>OpenFeedbackPage(IssueTransport.VerifyPage,hint),true);
                        ActionButton("取消登录",()=>stop.Cancel());
                    },stop.Token);
                    if(Current())account=result;
                }else{
                    var receipt=await api.Submit(actor!,draft,()=>{sent=true;MarkIssued(draft.Id,null,true);},stop.Token);
                    MarkIssued(draft.Id,receipt,false);
                    account=null;
                }
            }catch(IssueTransport.Problem error){
                if(sent)MarkIssued(draft.Id,null,false);
                status=(submit?"提交未成功。":"")+error.Message;account=null;
            }catch(OperationCanceledException){
                status=sent?"提交结果待确认。":stop.IsCancellationRequested?"登录已取消，未发送报告。":"请求超时，请稍后再试。";account=null;
            }catch(Exception){
                status=sent?"未确认结果。":"请求未完成，请检查网络或缩短附件。";account=null;
            }finally{
                busy=false;edit.IsEnabled=true;if(feedbackStop==stop)feedbackStop=null;
                if(live&&(feedbackReceipt!=null||uncertainPost))back();
                else if(live&&stop.IsCancellationRequested){strip.Children.Clear();note.Text=status;ActionButton("重新登录",()=>{stop.Dispose();stop=new CancellationTokenSource();Draw();});}
                else if(live)Draw(status);
                else stop.Dispose();
            }
        }
        Draw();box.Children.Add(note);box.Children.Add(strip);host.Children.Add(box);
    }
}
