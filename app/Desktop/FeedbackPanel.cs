using Microsoft.Win32;
using System.Text.RegularExpressions;
using WL=Tide.WindowsList;
namespace Tide;

internal static class SupportContact {
    // Set only after the publisher has confirmed each endpoint, separate from the update feeds.
    internal static readonly string IssuesRepository=IssueTransport.Repo;
    internal static readonly string DomesticUrl="";
    // Feedback opens a fixed page. Never place the report or diagnostics in a URL.
    internal static Uri? Page(bool github,bool offline,bool demo,bool testing){
        if(offline||demo||testing)return null;
        return github?Github(IssuesRepository):Domestic(DomesticUrl);
    }
    internal static void Visit(bool github,bool offline,bool demo,bool testing,Func<Uri,bool> confirm,Action<string> launch){
        var page=Page(github,offline,demo,testing);
        if(page!=null&&confirm(page))launch(page.AbsoluteUri);
    }
    internal static Uri? Github(string repo)=>Regex.IsMatch(repo,@"\A[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_][A-Za-z0-9_.-]*\z")&&!repo.EndsWith('.')
        ?new Uri($"https://github.com/{repo}/issues/new"):null;
    internal static Uri? Domestic(string path)=>Uri.TryCreate(path,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&
        uri.HostNameType==UriHostNameType.Dns&&uri.Host.Contains('.')&&uri.IsDefaultPort&&!uri.IsLoopback&&uri.UserInfo==""&&uri.Query==""&&uri.Fragment==""?uri:null;
}

public sealed partial class Shell {
    SupportTrail? sandboxTrail;
    SupportTrail? TraceLog=>testing||example?sandboxTrail:SupportTrail.Live;
    void Track(Signal code,Exception? error=null)=>TraceLog?.Mark(code,Skin.Id,error);
    string issueTitle="",issueSteps="";
    int issueArea;
    bool includeTrace;
    static readonly string[] Areas={"识图与地图","路线与攻略","招募推荐","浮栏与快捷键","笔记与存档","版本更新","API 复盘","界面与性能","其他"};
    SupportReport MakeReport(bool attach=false){
        string input=example?"独立演示":"未连接";
        if(!example&&target is {} w&&WL.Alive(w)){
            input=emulator!=null?"模拟器":WL.Official(w)?"官服 PC":"手选窗口";
            if(WL.GetClientRect(w.Handle,out var r))input+=$"  {r.r} × {r.b}";
            if(emulator is {} cut)input+=$"  顶部 {cut.Top}  右侧 {cut.Right}  居中 16:9 {(cut.Fit?"开":"关")}";
        }
        string steps=SupportReport.Clean(issueSteps),title=SupportReport.Clean(issueTitle);
        string body=string.Join("\r\n",new[]{
            $"【{Areas[issueArea]}】"+(title.Length==0?"问题反馈":title),
            $"小刻的肉鸽便当  v{BentoReleases.Current}  ·  {Catalog.Theme}  ·  构建 {typeof(Shell).Module.ModuleVersionId.ToString("N")[..10]}",
            $"Windows {Environment.OSVersion.Version}  ·  {RuntimeInformation.ProcessArchitecture}  ·  .NET {Environment.Version}",
            $"画面来源  {input}  ·  自动读取 {(autoScan?"开":"关")}  ·  严格离线 {(offline?"开":"关")}",
            $"报告时间  {DateTime.Now:yyyy-MM-dd HH:mm:ss}  ·  本机时间",
            "","【问题与复现步骤】",steps.Length==0?"未填写":steps
        });
        return new(body,attach&&TraceLog!=null?SupportTrail.Render(TraceLog.Snapshot(Skin.Id)):"",scriptExcerpt,feedbackImage);
    }
    StackPanel FeedbackSettings(){
        StackPanel host=new();
        var trail=TraceLog;
        if(trail==null&&(testing||example))trail=sandboxTrail=new SupportTrail(db.Root);
        void Reset(){
            NewFeedback();Compose();
        }
        void Compose(){
            host.Children.Clear();
            bool result=ShowIssueResult(host,Compose);
            var title=Input(issueTitle,"一句话概括遇到的问题");title.MaxLength=100;
            var field=new Grid();field.Children.Add(title);
            var sample=T("例如「按 Tab 后没看到关卡笔记」",13,Sub,false,M(11,0));
            sample.VerticalAlignment=VerticalAlignment.Center;sample.IsHitTestVisible=false;field.Children.Add(sample);
            void Hint()=>sample.Visibility=title.Text.Length==0&&!title.IsKeyboardFocusWithin?Visibility.Visible:Visibility.Collapsed;
            title.IsKeyboardFocusWithinChanged+=(_,_)=>Hint();title.TextChanged+=(_,_)=>Hint();Hint();
            title.TextChanged+=(_,_)=>issueTitle=title.Text;
            var detail=Input(issueSteps,"写下操作顺序、预期表现和实际结果。",true);detail.Height=84;detail.MaxLength=2200;
            detail.TextChanged+=(_,_)=>issueSteps=detail.Text;
            var select=new Border();
            void Category()=>select.Child=Pick(Areas[issueArea],Areas,i=>{issueArea=i;Category();},148);
            Category();
            var line=WrapText("仅提交后公开。脚本只读文字，截图需自行遮挡账号和 UID。",12,Sub,M(0,5,0,7));
            var attach=new CheckBox{Content="附上诊断日志",Foreground=C(Ink),IsChecked=includeTrace,VerticalAlignment=VerticalAlignment.Center,
                ToolTip="仅加入本主题与应用级事件，预览之后的新事件不会加入本次报告。"};
            attach.Click+=(_,_)=>includeTrace=attach.IsChecked==true;
            var show=Named(B("预览反馈  ›",()=>Preview(MakeReport(attach.IsEnabled&&attach.IsChecked==true)),Skin.Banner,Skin.InkOnAccent,36),"预览反馈");
            var tool=Pair(H(attach,MarginOf(B("清空草稿",Reset,Lift,Sub,32),M(16))),show);
            if(!result){
            host.Children.Add(Pair(T("问题反馈中心",16,Ink,true),select));
            host.Children.Add(MarginOf(field,M(0,7,0,9)));
            host.Children.Add(T("复现步骤、预期表现与实际结果",13,Sub,false,M(0,0,0,6)));
            host.Children.Add(detail);host.Children.Add(MarginOf(AttachmentEditor(line),M(0,7,0,0)));host.Children.Add(line);host.Children.Add(tool);
            }
            host.Children.Add(Rule(12));
            var status=WrapText("",12,Sub,M(0,6,0,4));
            var controls=new Border();
            void Refresh(string hint=""){
                bool on=trail?.Enabled==true;
                int count=trail?.Snapshot().Length??0;
                var toggle=StateSwitch("记录诊断日志",on,()=>{
                    if(trail!=null&&trail.SetEnabled(!on))Refresh(on?"已暂停记录。已有日志可以单独清空。":"已恢复记录。");
                    else Refresh(on&&trail?.Enabled==false?"本次已暂停，无法保存偏好。下次启动请重新检查。":"无法写入诊断偏好，请检查程序目录。");
                });
                var erase=Named(B("清空日志",()=>{
                    if(trail==null)return;
                    if(!testing&&MessageBox.Show(deskWindow??this,"清空本机的诊断事件？笔记、战绩、草稿和已导出的文件会保留。","清空诊断日志",
                        MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
                    Refresh(trail.Clear()?"诊断日志已清空。":"日志清理未完成，请检查目录权限。");
                },Lift,Sub,32),"清空诊断日志");
                erase.IsEnabled=trail!=null&&(count>0||trail.Unsaved);
                controls.Child=Pair(V(T("本机诊断日志",15,Ink,true),T($"最近 7 天  ·  {count} / {SupportTrail.Limit} 条",12,Sub,false,M(0,4))),H(erase,MarginOf(toggle,M(8))));
                status.Text=hint!=""?hint:trail?.Unsaved==true?"日志文件不可用。已记录的本次事件仍可预览。":
                    "只记事件、错误码和时间。截图、窗口标题、笔记、密钥和复盘正文不进日志。";
                int relevant=trail?.Snapshot(Skin.Id).Length??0;
                if(relevant==0)includeTrace=false;
                attach.IsEnabled=relevant>0;
                attach.IsChecked=includeTrace;
                attach.Content=relevant>0?"附上诊断日志（本主题及应用）":"附上诊断日志（暂无记录）";
            }
            Refresh();host.Children.Add(controls);host.Children.Add(status);
            void Fit()=>detail.Height=host.Parent is FrameworkElement p&&p.ActualHeight is >0 and <360?60:84;
            host.SizeChanged+=FitChanged;
            void FitChanged(object sender,SizeChangedEventArgs args){
                if(host.Children.Contains(detail))Fit();else host.SizeChanged-=FitChanged;
            }
        }
        void Preview(SupportReport report){
            host.Children.Clear();
            var text=Input(report.Text,"导出前请核对所有文字",true);
            text.IsReadOnly=true;text.MinHeight=102;text.MaxHeight=report.Photo==null?165:114;text.UndoLimit=0;
            text.Tag=report;
            var hint=WrapText("复制或导出不会提交。应用内提交成功后会显示 GitHub 工单号。",12,Sub,M(0,8,0,5));
            var back=Named(B("返回编辑",Compose,Lift,Ink,35),"返回反馈编辑");
            back.HorizontalAlignment=HorizontalAlignment.Left;
            var copy=Named(B("复制报告",()=>{
                if(testing)return;
                try{Clipboard.SetText(report.Text);hint.Text="已复制。请在反馈页面自行粘贴。";}
                catch(Exception){hint.Text="剪贴板忙，请稍后重试或手动选择文字复制。";}
            },Slate,Mint,35),"复制反馈报告");
            var save=Named(B("导出 ZIP",()=>{
                if(testing)return;
                try{
                    var dialog=new SaveFileDialog{Title="保存问题反馈",Filter="ZIP 压缩包|*.zip",DefaultExt=".zip",AddExtension=true,OverwritePrompt=false,
                        FileName=$"小刻的肉鸽便当-反馈-{DateTime.Now:yyyyMMdd-HHmmss}.zip"};
                    if(dialog.ShowDialog(deskWindow??this)!=true)return;
                    if(File.Exists(dialog.FileName)){hint.Text="同名文件已存在，请换个文件名。";return;}
                    report.WriteZip(dialog.FileName);
                    hint.Text="已保存到所选位置，请手动附上 ZIP。没有上传任何内容。";
                }catch(Exception e){Track(Signal.ExportFailed,e);hint.Text="导出未完成。请检查保存位置、剩余空间或换个文件名。";}
            },Skin.Banner,Skin.InkOnAccent,35),"导出反馈 ZIP");
            host.Children.Add(Pair(T("核对报告",16,Ink,true),T("正文"+(report.LogText==""?"":" · 日志")+(report.Script==""?"":" · 脚本")+(report.Photo==null?"":" · 截图"),13,Skin.Accent,true)));
            host.Children.Add(MarginOf(text,M(0,8,0,0)));
            if(report.Photo is {} img){
                var photo=new Image{Source=img.Preview,Height=58,MaxWidth=144,HorizontalAlignment=HorizontalAlignment.Left};
                var zoom=Named(B("放大截图",()=>PhotoWindow(img),Slate,Mint,32),"放大反馈截图");
                var warn=WrapText($"将公开 {img.Width} × {img.Height} 压缩图。请确认已遮挡隐私。",12,Amber,M(10,4));
                warn.VerticalAlignment=VerticalAlignment.Center;
                host.Children.Add(MarginOf(Pair(StyleKit.Left(photo,warn),zoom),M(0,6,0,0)));
            }
            DirectFeedback(host,report,Compose,hint,back);
            host.Children.Add(Pair(back,H(copy,MarginOf(save,M(9)))));
            host.Children.Add(hint);host.Children.Add(Rule(9));
            Button Contact(string name,bool github){
                var enabled=SupportContact.Page(github,offline,example,testing);
                var b=Named(B(name+"  ↗",()=>{
                    bool Confirm(Uri dest){
                        string question=github?"将在浏览器打开 "+SupportContact.IssuesRepository+" 的新建 Issue 页面。\n\n提交后内容会公开。请检查要粘贴的文字，避免附上账号、存档或密钥。":
                            "将在浏览器打开 "+dest.IdnHost+"。请先检查要提交的文字。";
                        return MessageBox.Show(deskWindow??this,question+"\n\n只打开网页，不会自动填写或上传报告。","前往反馈页面",
                            MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)==MessageBoxResult.OK;
                    }
                    void Launch(string url){
                        try{
                            Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
                            hint.Text="只打开了网页，尚未提交。请在浏览器中提交，看到 GitHub 工单号后再关闭。";
                        }catch(Exception){hint.Text="无法打开浏览器。可先复制或导出，再手动打开 "+url;}
                    }
                    SupportContact.Visit(github,offline,example,testing,Confirm,Launch);
                },Skin.Tile,Ink,34),"提交渠道 · "+name);
                b.IsEnabled=enabled!=null;
                b.ToolTip=enabled?.AbsoluteUri??(!github?"国内反馈地址尚未配置。":offline?"严格离线已开启。":"演示和测试模式不访问外站。");
                ToolTipService.SetShowOnDisabled(b,true);return b;
            }
            host.Children.Add(Pair(T("其他渠道",15,Ink,true),H(Contact("GitHub Issues",true),MarginOf(Contact("国内反馈",false),M(9)))));
            string help=example||testing?"演示和测试模式只提供复制和导出，外部链接已关闭。":
                offline?"严格离线已开启。可复制或导出报告，关闭严格离线后可前往 GitHub。":
                "也可复制文字到 GitHub 网页提交，截图或 ZIP 需手动附加。";
            host.Children.Add(WrapText(help,12,Sub,M(0,8,0,0)));
        }
        Compose();
        return host;
    }
}
