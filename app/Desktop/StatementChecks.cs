// SPDX-License-Identifier: AGPL-3.0-only
using System.Windows.Automation;
namespace Tide;

public sealed partial class Shell {
    // Exercise the first native WPF handle before any catalogue, journal or Shell.
    // No Show/Activate, foreground changes, game probes or server calls.
    static void CheckEarlyStatement(string dest,Action<bool,string> check){
        var pristine=Directory.CreateDirectory(Path.Combine(dest,"clean-install")).FullName;
        var app=Application.Current;
        var previous=app.MainWindow;
        string[] args=Array.Empty<string>();
        var start=UseStatement.Enter(pristine,"sami",ref args,w=>{
            w.ShowActivated=false;w.ShowInTaskbar=false;
            check(new WindowInteropHelper(w).EnsureHandle()!=IntPtr.Zero&&!w.IsVisible&&
                app.ShutdownMode==ShutdownMode.OnExplicitShutdown&&SupportTrail.Live==null,"初始化首窗句柄，未显示、未接管焦点");
            w.Close();
        });
        check(!start&&app.MainWindow==previous&&!Directory.EnumerateFileSystemEntries(pristine).Any(),
            "首次窗口取消后无档案和确认文件");
    }
    void CheckStatement(string folder,Action<bool,string> check,Action<FrameworkElement,int,int,string,int> paint,
                        Action<string,int,int> pageShot,Action<string> tap){
        if(!testing||!example||IsLoaded||SupportTrail.Live!=null)throw new InvalidOperationException();
        string runBefore=JsonSerializer.Serialize(run);
        var root=Directory.CreateDirectory(Path.Combine(folder,"first-run")).FullName;
        string receipt=Path.Combine(root,UseStatement.Receipt);
        string[] flags=Array.Empty<string>();
        Button ActionOf(FrameworkElement view,string key)=>ThemeElements<Button>(view).Single(b=>AutomationProperties.GetName(b)==key);
        void Click(FrameworkElement view,string key)=>ActionOf(view,key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        FrameworkElement Draw(UseStatement dialog,string name,int w=984,int h=636,int dpi=96){
            var view=(FrameworkElement)dialog.Content;
            paint(view,w,h,name,dpi);
            check(ThemeElements<TextBlock>(view).Count(x=>x.Text is "非官方声明" or "使用与风险提示" or "隐私与数据安全" or "辅助决策声明" or "素材与版权声明")==5,
                name+" 五条声明均出现");
            foreach(var b in ThemeElements<Button>(view)){
                var corner=b.TranslatePoint(new Point(b.ActualWidth,b.ActualHeight),view);
                check(b.ActualWidth>50&&b.ActualHeight>=30&&corner.X<=w+.1&&corner.Y<=h+.1,name+" 按钮可见 "+AutomationProperties.GetName(b));
            }
            return view;
        }
        check(!UseStatement.Accepted(root),"全新目录尚未确认");
        var previous=Application.Current.MainWindow;
        bool go=UseStatement.Enter(root,Skin.Id,ref flags,d=>{
            var view=Draw(d,"first");
            check(ThemeElements<ScrollViewer>(view).First().ScrollableHeight<1,"普通尺寸五段无需滚动");
            var ack=ThemeElements<CheckBox>(view).Single();
            check(ack.IsChecked==false&&!ActionOf(view,"确认并继续").IsEnabled&&!ActionOf(view,"严格离线启动").IsEnabled,"不预勾选，两个启动入口默认不可用");
            Click(view,"确认并继续");Click(view,"严格离线启动");
            check(!File.Exists(receipt),"即便触发按钮事件也不能绕过勾选");
            ack.IsChecked=true;ack.IsChecked=false;check(!ActionOf(view,"确认并继续").IsEnabled,"取消勾选恢复限制");
            Draw(d,"small",708,434,144);
            check(ThemeElements<ScrollViewer>(view).First().ScrollableHeight>0,"小窗口正文可滚动，固定操作栏");
            ack.IsChecked=true;Click(view,"退出软件");
        });
        check(!go&&!Directory.EnumerateFileSystemEntries(root).Any()&&Application.Current.MainWindow==previous,"勾选后选择退出不入账，不留主窗口");
        go=UseStatement.Enter(root,Skin.Id,ref flags,d=>d.Close());
        check(!go&&!UseStatement.Accepted(root),"窗口关闭不算确认");
        go=UseStatement.Enter(root,Skin.Id,ref flags,d=>{
            var view=Draw(d,"normal-before");
            ThemeElements<CheckBox>(view).Single().IsChecked=true;
            Draw(d,"confirmed");
            check(ActionOf(view,"确认并继续").IsEnabled&&ActionOf(view,"严格离线启动").IsEnabled,"勾选启用两个入口");
            Click(view,"确认并继续");
        });
        check(go&&flags.Length==0&&File.ReadAllText(receipt)==UseStatement.Revision,"常规启动仅存声明修订号");
        foreach(var id in ExpeditionSkin.Keys)
            check(UseStatement.Enter(root,id,ref flags,_=>throw new InvalidOperationException("重复提示")),"切换或重启 "+id+" 不重复要求确认");
        File.WriteAllText(receipt,"0");flags=new[]{"--arm","--map"};
        go=UseStatement.Enter(root,Skin.Id,ref flags,d=>{
            check(!d.ShowActivated,"后台启动未确认时不主动抢焦点");
            var view=Draw(d,"changed");
            ThemeElements<CheckBox>(view).Single().IsChecked=true;Click(view,"严格离线启动");
        });
        check(go&&flags.SequenceEqual(new[]{"--arm","--map","--offline"})&&AssetStartup.Offline(flags),
              "声明变化须重读，离线在素材阶段生效，保留原启动参数");
        using(var fresh=new Journal(Path.Combine(folder,"session"))){
            var local=new Shell(fresh,test:true,sessionOffline:flags.Contains("--offline"));
            check(local.forceOffline&&local.offline&&!local.CanUpdate(0)&&!local.ResourceOnline&&fresh.Setting("offline")!="1",
                "主界面继承本次离线，未改长期配置");
            local.Close();
        }
        flags=Array.Empty<string>();
        check(UseStatement.Enter(root,Skin.Id,ref flags,_=>throw new InvalidOperationException())&&!flags.Contains("--offline"),"下次启动不强制联网或离线");
        File.WriteAllText(receipt,new string('7',80));flags=new[]{"--offline"};
        go=UseStatement.Enter(root,Skin.Id,ref flags,d=>{
            var view=Draw(d,"locked");
            check(!ThemeElements<Button>(view).Any(b=>AutomationProperties.GetName(b)=="确认并继续"),"命令行离线没有普通启动入口");
            ThemeElements<CheckBox>(view).Single().IsChecked=true;Click(view,"严格离线启动");
        });
        check(go&&flags.Count(x=>x=="--offline")==1,"损坏记录恢复、离线参数不重复");
        var blocked=Path.Combine(root,"unwritable");
        Directory.CreateDirectory(Path.Combine(blocked,UseStatement.Receipt));
        go=UseStatement.Enter(blocked,Skin.Id,ref flags,d=>{
            var view=Draw(d,"unwritable");
            ThemeElements<CheckBox>(view).Single().IsChecked=true;
            Click(view,"严格离线启动");
            check(ThemeElements<TextBlock>(view).Any(t=>t.Text.Contains("无法保存")),"写入失败明确提示本次有效");
            Click(view,"严格离线启动");
        });
        check(go&&!UseStatement.Accepted(blocked),"写入失败不伪造持久确认");
        var before=File.GetLastWriteTimeUtc(receipt);
        var reader=new UseStatement(Skin.Id,null,false);
        var readView=Draw(reader,"review");
        check(!ThemeElements<CheckBox>(readView).Any(),"重读无强制勾选");Click(readView,"返回设置");
        tap("打开公告");tap("公告分类 · 使用声明");pageShot("board",950,580);
        check(ThemeElements<TextBlock>(noticeLayer).Any(t=>t.Text=="素材与版权声明"),"公告可重读同一份内容");tap("关闭公告");
        optionsSection=3;Nav(5);pageShot("privacy",950,580);
        check(ActionOf(page,"设置 · 查看使用声明").ActualWidth>0&&before==File.GetLastWriteTimeUtc(receipt)&&JsonSerializer.Serialize(run)==runBefore,
            "隐私页保留重读入口，不改确认状态和存档");
        var slots=new UpdateSlots(root);
        var store=Directory.CreateDirectory(Path.Combine(root,UpdateSlots.Store)).FullName;
        var active=new UpdateSlots.Slot(new Version(99,0,1),new string('a',64));
        var old=new UpdateSlots.Slot(new Version(99,0,0),new string('b',64),true);
        var trial=new UpdateSlots.State(active,old,Trial:true);
        File.WriteAllText(Path.Combine(store,"版本状态.json"),JsonSerializer.Serialize(trial));
        slots.DeferUnconfirmedLaunch(slots.Dir(active));
        check(slots.Read() is {Scheduled:true,Trial:false} resumed&&resumed.Active==old&&resumed.Pending==active,
            "升级试启动退出时保留原版与待启用版，不虚报已启动");
    }
}
