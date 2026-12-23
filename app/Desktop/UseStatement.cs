// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;

// The first interactive window uses bundled artwork only. No journal, capture,
// update check or network-bound asset preparation runs before this decision.
internal sealed class UseStatement:Window {
    // Advance only when the meaning of the statement changes, independently of app releases.
    internal const string Revision="1";
    internal const string Receipt="使用声明已读.txt";
    internal static bool Accepted(string root){
        try{
            var path=Path.Combine(root,Receipt);
            return new FileInfo(path) is {Exists:true,Length:>0 and <=64}&&File.ReadAllText(path)==Revision;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
    }
    static bool Save(string root){
        string file=Path.Combine(root,Receipt);
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write(Encoding.UTF8.GetBytes(Revision));f.Flush(true);
            }
            File.Move(tmp,file,true);
            return true;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
        finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    enum Decision { Quit, Continue, Offline }
    Decision decision;
    internal static bool Enter(string root,string topic,ref string[] args,Action<UseStatement>? display=null){
        if(Accepted(root))return true;
        var app=Application.Current;
        var prior=app.MainWindow;
        var w=new UseStatement(topic,root,args.Contains("--offline")){
            ShowActivated=!args.Contains("--background")&&!args.Contains("--arm")
        };
        try{
            if(display==null)w.ShowDialog();else display(w);
        }finally{
            if(app.MainWindow==w)app.MainWindow=prior;
        }
        if(w.decision==Decision.Quit)return false;
        if(w.decision==Decision.Offline&&!args.Contains("--offline"))args=args.Append("--offline").ToArray();
        return true;
    }
    internal static void Review(Window owner,string topic){
        var reader=new UseStatement(topic,null,false){Owner=owner,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        reader.ShowDialog();
    }
    internal static StackPanel Articles(ExpeditionSkin skin){
        var list=V();
        void Topic(string title,string copy){
            int n=list.Children.Count+1;
            var number=T(n.ToString("00"),15,skin.Accent,true);
            number.FontFamily=new FontFamily("Bahnschrift, Segoe UI");number.Width=32;
            var heading=H(number,T(title,16,skin.Light,true));
            var text=WrapText(copy,15,skin.Dim,M(32,4,7,0));text.LineHeight=24;
            var item=V(heading,text);
            if(n>1)item.Margin=M(0,16);
            list.Children.Add(item);
        }
        Topic("非官方声明","小刻是由玩家独立维护的免费开源助手。\n本项目与鹰角网络及《明日方舟》运营方无隶属关系，未获官方背书。");
        Topic("使用与风险提示","小刻识别游戏窗口画面，不读写游戏内存、不注入、不代打。\n请遵守游戏规则。使用第三方工具存在风险，小刻无法保证账号安全。");
        Topic("隐私与数据安全","识图和策略推理在本机完成。普通启动会按设置联网检查更新。\nAI 复盘默认未连接。发送复盘正文或公开提交反馈，都需要你另行确认。");
        Topic("辅助决策声明","隐藏节点预测、招募和路线建议可能出错，不能保证通关。\n请核对游戏画面。最终选择和操作都由博士自己完成。");
        Topic("素材与版权声明","《明日方舟》角色、图像、文字和商标归相应权利人所有。\n素材来源及使用范围见程序目录中的 PROVENANCE.md。");
        return list;
    }
    internal UseStatement(string topic,string? root,bool offlineOnly){
        var s=ExpeditionSkin.For(topic);
        bool reading=root==null;
        Title="小刻的肉鸽便当  ·  使用声明";
        FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei");FontSize=14;
        Background=C(s.Canvas);Foreground=C(s.Light);UseLayoutRounding=true;SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var screen=SystemParameters.WorkArea;
        Width=Math.Min(992,screen.Width);Height=Math.Min(673,screen.Height);
        MinWidth=Math.Min(724,screen.Width);MinHeight=Math.Min(474,screen.Height);
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;Close();}};

        var mark=H(s.Emblem(21),T("小刻的肉鸽便当",15,s.Light,true,M(9)));
        var top=V(mark,Gap(6),T("CEOBE'S   BENTO",11,s.Accent,true));
        var aside=V(T("博士，在出发之前，",17,s.Light,true),T("小刻要先叠个甲！",21,s.Accent,true,M(0,4)));
        var picture=new Grid{Margin=M(7,15,7,0),ClipToBounds=true};
        if(ExpeditionSkin.Artwork("ceobe/7494-2-4") is {} art)
            picture.Children.Add(new Image{Source=art,Stretch=Stretch.Uniform,MaxHeight=305,VerticalAlignment=VerticalAlignment.Bottom});
        else picture.Children.Add(s.Emblem(70));
        var left=Boxed(Area(MarginOf(V(top,Gap(42),aside),M(22,22,0,0)),picture,
            MarginOf(T("IS  /  "+s.Index+"     "+s.Name,12,s.Dim,true),M(22,17,0,18))),s.Deep,0);
        left.Background=ExpeditionSkin.Gradient(s.Deep,s.Active,82);left.Width=233;

        var heading=Pair(T("使用声明",24,s.Light,true),T(reading?"随时查阅":"请先阅读，再选择启动方式",13,s.Dim));
        var paper=Area(V(heading,Rule(13)),Scroll(Articles(s)));
        var main=StyleKit.Left(left,MarginOf(paper,M(25,18,16,12)));
        Button ActionButton(string name,Action act,string bg,string fg){
            var b=B(name,act,bg,fg,38,null,17);
            System.Windows.Automation.AutomationProperties.SetName(b,name);
            return b;
        }
        var caption=T("",12,s.Dim);
        var buttons=H();
        var footer=Boxed(null,s.Deep,0);footer.Padding=M(18,13,18,13);
        if(reading){
            caption.Text="可从「公告」或「设置 → 数据与隐私」再次查看。";
            buttons.Children.Add(ActionButton("返回设置",Close,s.Accent,s.InkOnAccent));
            footer.Child=Pair(caption,buttons);
        }else{
            var agree=new CheckBox{Content="我已阅读并知悉以上使用说明及风险",Foreground=C(s.Light),Padding=M(6),
                FontSize=14,VerticalContentAlignment=VerticalAlignment.Center,Cursor=Cursors.Hand};
            agree.Resources["ThemeAccent"]=C(s.Accent);agree.Resources["ThemeFocus"]=C(s.Banner);
            caption.Text=offlineOnly?"本次启动已锁定为严格离线。":"严格离线仅本次生效，之后按原设置启动。";
            caption.Margin=M(0,5,0,0);
            var ack=V(agree,caption);
            ack.Margin=M(0,3,12,4);ack.VerticalAlignment=VerticalAlignment.Center;
            footer.Child=Pair(ack,buttons);
            bool saveFailed=false;
            void Choose(Decision choice){
                if(agree.IsChecked!=true||decision!=Decision.Quit)return;
                if(!saveFailed&&!Save(root!)){
                    saveFailed=true;
                    caption.Foreground=C(Amber);
                    caption.Text="无法保存，下一次还会提示。再点一次继续。";
                    return;
                }
                decision=choice;Close();
            }
            var quit=ActionButton("退出软件",Close,"Transparent",s.Dim);
            var local=ActionButton("严格离线启动",()=>Choose(Decision.Offline),offlineOnly?s.Accent:s.Active,offlineOnly?s.InkOnAccent:s.Light);
            var normal=ActionButton("确认并继续",()=>Choose(Decision.Continue),s.Accent,s.InkOnAccent);
            buttons.Children.Add(quit);buttons.Children.Add(MarginOf(local,M(6)));
            if(!offlineOnly)buttons.Children.Add(MarginOf(normal,M(8)));
            void Enable(){
                bool allowed=agree.IsChecked==true;
                local.IsEnabled=allowed;normal.IsEnabled=allowed&&!offlineOnly;
                local.Opacity=normal.Opacity=allowed?1:.50;
            }
            agree.Checked+=(_,_)=>Enable();agree.Unchecked+=(_,_)=>Enable();Enable();
        }
        var stripe=new Border{Height=3,Background=C(s.Accent)};
        var canvas=Area(stripe,main,footer);
        canvas.Background=C(s.Canvas);Content=canvas;
    }
}
