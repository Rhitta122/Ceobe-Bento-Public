namespace Tide;

public sealed partial class Shell {
    static readonly string[] NoticeTopics={"全部公告","安全警示","使用指南","版本更新","长期公告","使用声明"};
    static readonly string[] NoticeMarks={"\uE789","\uE7BA","\uE82D","\uE895","\uE840","\uEA18"};
    Border NoticePaper(UIElement child,double width,double height){
        var panel=Boxed(child,Skin.Canvas,0,0,new Thickness(17,14,17,14),Skin.Stroke);
        panel.MaxWidth=width;panel.MaxHeight=height;
        panel.BorderThickness=M(1,3,1,1);
        panel.BorderBrush=ExpeditionSkin.Gradient(Skin.Accent,Skin.Stroke,78);
        return panel;
    }
    Button NoticeExit()=>Named(B("",DismissNotice,"Transparent",Sub,32,"\uE8BB",9),"关闭公告","关闭   Esc");
    void OpenBoard(int selected=0){
        bool muted=IsBoard&&openStamp==NoticeStamp?muteBox!.IsChecked==true:Notices.Muted==NoticeStamp;
        openStamp=NoticeStamp;
        var menu=V();
        var art=new Grid{ClipToBounds=true,Margin=M(14,8,14,14)};
        var face=CeobeFace.For(Skin.Id);
        if(showNavigator&&face.Art is {} png){
            art.Children.Add(new Image{Source=face.Frame(png),Stretch=Stretch.Uniform,
                MaxHeight=166,VerticalAlignment=VerticalAlignment.Bottom});
        }else art.Children.Add(Skin.Emblem(54));
        var brand=V(Latin("CEOBE'S  BENTO",12,Skin.Accent),T("小刻公告",23,Ink,true,M(0,3,0,0)));
        var sidebar=Boxed(Area(V(MarginOf(brand,M(20,20,8,18)),menu),art,
            MarginOf(H(Skin.Emblem(17),T(Skin.Name,12,Sub,true,M(7)),Latin("    /    IS "+Skin.Index,12,Muted)),M(18,3,0,14))),Skin.Deep,0);
        sidebar.Width=190;
        sidebar.Background=ExpeditionSkin.Gradient(Skin.Deep,Skin.Canvas,91);
        var articles=V();
        var scroll=Scroll(articles);
        var heading=T("",21,Ink,true);
        var navs=new List<Button>();
        var close=NoticeExit();
        var confirm=Named(B("知道了",DismissNotice,Skin.Accent,Skin.InkOnAccent,37,null,28),"确认公告");
        var section=M(0,0,9,0);
        var box=muteBox=new CheckBox{Content="下次公告更新前不再显示",Foreground=C(Sub),FontSize=13,IsChecked=muted,
            VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Padding=M(5),Cursor=Cursors.Hand,
            ToolTip="对四个主题一起生效。新公告、发现新版和更新就绪仍会提醒。"};
        void Select(int index){
            heading.Text=NoticeTopics[index];
            for(int i=0;i<navs.Count;i++){
                var on=i==index;
                var color=on?Skin.InkOnAccent:i==1?Amber:Sub;
                var name=H(I(NoticeMarks[i],15,color),T(NoticeTopics[i],14,color,true,M(12)));
                var row=Pair(name,T(on?"›":i==3&&OfferId!=""?"●":"",on?21:10,on?color:Red,true));
                row.Width=137;navs[i].Content=row;
                navs[i].Background=C(on?Skin.Accent:"Transparent");
            }
            articles.Children.Clear();scroll.ScrollToTop();
            void Add(UIElement e)=>articles.Children.Add(e);
            void Topic(string title,string icon,string accent){
                if(articles.Children.Count!=0)Add(Rule(index==0?9:15));
                Add(H(I(icon,17,accent),T(title,17,accent,true,M(9))));
            }
            void Text(string value)=>Add(WrapText(value,14,Sub,M(0,6,5,0)));
            void Buttons(params Button[] buttons){
                var controls=new WrapPanel();
                foreach(var b in buttons)controls.Children.Add(MarginOf(b,M(0,9,8,0)));
                Add(controls);
            }
            if(index==5)Add(UseStatement.Articles(Skin));
            Button Link(string title,Action action)=>Named(B(title,action,Slate,Mint,32,null,12),"公告 · "+title);
            if(index==0){
                if(Notices.Message.Length>0){
                    Topic("本期公告",NoticeMarks[0],Mint);
                    Text(Notices.Message);
                }else{
                    Add(T("博士，出发前先看这里",19,Ink,true));
                    Text("小刻帮你读图、比较路线和招募选择。最后走哪条路、招谁上场，都由你决定。");
                }
            }
            if(index==0||index==1){
                if(index==0)Add(Gap(11));
                var warning=V(H(I(NoticeMarks[1],17,Amber),T("警惕仿冒仓库和收费整合包",16,Amber,true,M(9))),
                    WrapText("小刻免费开源。下载无需付费、关注或私信。请勿向任何人提供游戏密码、验证码或 API 密钥。",14,Ink,M(0,7,0,5)),
                    T("github.com/"+BentoReleases.Repository,14,Amber,true));
                var band=Boxed(warning,"#1CF1AE43",0,12);
                band.BorderThickness=M(3);band.BorderBrush=C(Amber);Add(band);
                if(index==1){
                    Topic("下载前，核对发布者",NoticeMarks[3],Mint);
                    Text("在上方仓库的 Releases 页面选择 win-x64.zip。核对文件名和 SHA-256，避免使用来路不明的整合包。遇到要求关闭防护、远程控制或先付款的下载页，请立即退出。");
                    Topic("反馈前，先检查截图","\uE72E",Mint);
                    Text("工单会公开。请先遮住游戏 UID、账号、通知和密钥，再检查附件与预览内容。已公开的内容可能被他人保存。");
                    Buttons(Link("问题反馈",()=>{DismissNotice();FeedbackHome();}));
                }
            }
            if(index==0||index==2){
                Topic("在游戏里按 Tab",NoticeMarks[2],Mint);
                Text("选好官服 PC 窗口，切回游戏按 Tab。没反应时，点「呼出浮栏」再切回游戏。");
                if(index==2){
                    Topic("先看本局，再做选择","\uE707",Mint);
                    Text("核对主题、已招干员和剩余资源。在「本局参谋」比较路线、招募与藏品。隐藏节点仅供推测，关键选择请以游戏画面为准。");
                    Topic("遇到识别错误时","\uE939",Mint);
                    Text("请写明主题、关卡、实际画面与预期结果。反馈会公开，附图前请遮住游戏 UID 和个人信息。");
                    Buttons(Link("问题反馈",()=>{DismissNotice();FeedbackHome();}));
                }
            }
            if(index==0||index==3){
                Topic("程序与资源分开更新",NoticeMarks[3],Mint);
                Text(offline?"当前为严格离线。可在「设置 → 版本更新」选择本地 ZIP，不会在线检查新版本。":
                    Choice().Notify?"启动时检查已开启。发现新版本会单独提醒，你可以稍后再处理。":"启动时检查已关闭。可在「设置 → 版本更新」手动检查。");
                if(index==3){
                    Text("程序更新包含界面与功能。首次安装请将完整包解压到新文件夹。更新时可以选取或拖入匹配的 ZIP，校验通过后再切换。请勿手动解压增量包覆盖旧目录。");
                    Text("资源更新用于适配当前程序的资料和图片。资源有最低版本要求时，请先更新程序。");
                    if(news.Pending is {} p)Text($"v{p.Number} 已校验，请在程序更新中确认启用方式。");
                    else if(news.Offer is {} b)Text($"发现 v{b.Version}   {b.Notes}");
                }
                if(index==3)Buttons(Link("程序更新",()=>NoticeUpdates()),Link("资源更新",()=>NoticeUpdates(true)));
            }
            if(index==0||index==4){
                Topic("关于小刻",NoticeMarks[4],Mint);
                Text("小刻是非官方助手。软件问题请在项目反馈区讨论，避免打扰游戏官方社区。");
                if(index==4){
                    Text("自动识别依据窗口画面。小刻只提供建议，不替你操作游戏。预测可能出错，反馈请附上能复现问题的步骤。");
                    Text("本地识别和路线比较不需要 API。可选的 AI 复盘请先核对服务地址、费用和待发送的正文。严格离线时不会向 AI 服务发送请求。");
                    Buttons(Link("问题反馈",()=>{DismissNotice();FeedbackHome();}));
                }
            }
        }
        for(int i=0;i<NoticeTopics.Length;i++){
            int n=i;
            var b=Named(B("",()=>Select(n),"Transparent",Ink,41,null,7),"公告分类 · "+NoticeTopics[n]);
            navs.Add(b);menu.Children.Add(MarginOf(b,M(11,0,11,3)));
        }
        Select(selected);
        var title=Pair(heading,H(Latin("v"+VersionLabel,13,Muted),MarginOf(close,M(14))));
        var foot=Pair(box,confirm);
        var paper=Area(V(MarginOf(title,section),Rule(10)),scroll,V(Rule(10),MarginOf(foot,section)));
        var pane=Left(sidebar,MarginOf(paper,M(25,14,16,17)));
        Present(NoticePaper(pane,908,578),confirm);
    }
    void OpenUpdate(){
        var pending=news.Pending;
        var file=news.Offer;
        if(pending==null&&file==null)return;
        var ver=pending?.Number??file!.Version;
        var title=H(Skin.Emblem(24),T(pending==null?"发现新版本":"新版已校验",21,Ink,true,M(11)));
        var content=V(Pair(title,NoticeExit()),Rule(14),
            H(Latin("v"+BentoReleases.Current,17,Sub),T("   →   ",18,Muted),Latin("v"+ver,25,Mint)));
        var later=Named(B("稍后",DismissNotice,Lift,Ink,36,null,20),"更新稍后");
        var actions=H(later);
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        Button ChoiceButton(string label,Action action,bool primary=true){
            var b=Named(B(label,action,primary?Skin.Accent:Slate,primary?Skin.InkOnAccent:Mint,36),label);
            actions.Children.Add(MarginOf(b,M(8)));return b;
        }
        if(pending!=null){
            content.Children.Add(WrapText((news.Scheduled?"已按你的设置安排在下次启动时启用。":"新版已在本机准备好。")+"立即更新会关闭并重新打开小刻，切换前将备份本地存档。游戏会继续运行。",14,Sub,M(0,11,0,0)));
            if(news.Scheduled)ChoiceButton("管理更新",()=>NoticeUpdates(),false);
            else ChoiceButton("下次启动启用",()=>NoticeActivate(pending,false),false);
            var restart=ChoiceButton("立即重启小刻",()=>NoticeActivate(pending,true));
            restart.IsEnabled=!Occupied&&activeRelease==null&&transferStop==null;
            if(!restart.IsEnabled)content.Children.Add(WrapText("仍有任务进行中，请稍后再重启。",13,Amber));
        }else if(file!=null){
            var msg=file.Url==null?"请在版本更新中查看获取方式。":$"{file.Source}    ·    完整包 {file.Bytes/1048576d:0.0} MiB"+
                (file.Patch is {} delta?$"    ·    可用增量 {delta.Bytes/1048576d:0.0} MiB":"");
            content.Children.Add(WrapText(msg,13,Sub,M(0,7,0,6)));
            var notes=Scroll(WrapText(string.IsNullOrWhiteSpace(file.Notes)?"打开版本更新查看下载选项。":file.Notes,14,Ink));
            notes.MaxHeight=158;content.Children.Add(notes);
            ChoiceButton("查看更新",()=>NoticeUpdates());
        }
        content.Children.Add(Rule(16));content.Children.Add(actions);
        var panel=NoticePaper(Boxed(content,"Transparent",0,22),530,474);
        panel.VerticalAlignment=VerticalAlignment.Center;
        Present(panel,later);
    }
}
