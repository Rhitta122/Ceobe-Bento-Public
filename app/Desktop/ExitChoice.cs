using static Tide.V2;
namespace Tide;
public sealed partial class Shell {
    Border? exitChoice;
    IInputElement? beforeExit;
    bool beforeExitEnabled;
    bool ExitKey(System.Windows.Input.KeyEventArgs e){
        if(exitChoice==null)return false;
        if(e.Key==System.Windows.Input.Key.Escape){DismissExit();e.Handled=true;}
        return true;
    }
    void DismissExit(){
        if(exitChoice==null||Content is not Grid host)return;
        host.Children.Remove(exitChoice);exitChoice=null;
        if(host.Children.Count>0)host.Children[0].IsEnabled=beforeExitEnabled;
        if(beforeExit is UIElement {IsVisible:true} prev)prev.Focus();
        beforeExit=null;
    }
    void AskToExit(){
        if(exitChoice!=null||Content is not Grid host||closed)return;
        beforeExit=Keyboard.FocusedElement;
        var stay=Named(B("取消",DismissExit,Lift,Ink,36),"取消关闭");
        var minimize=Named(B("最小化到任务栏",()=>{DismissExit();WindowState=WindowState.Minimized;},Skin.Accent,Bg,36),"最小化到任务栏");
        var exit=Named(B("退出程序",()=>{DismissExit();Close();},"#7D292C",Ink,36),"确认退出小刻");
        stay.Focusable=minimize.Focusable=exit.Focusable=true;
        var content=V(T("小刻的肉鸽便当     /     窗口",12,Skin.Accent,true),Gap(9),
            T("要把小刻收起来吗？",21,Ink,true),Gap(10),
            WrapText("最小化后，小刻会留在任务栏，识图和浮栏保持原有设置。退出后将停止识图和快捷键服务。",13,Sub),
            Gap(20),H(minimize,MarginOf(stay,M(9,0,9)),exit));
        var box=Boxed(content,"#FF10202E",0,22,null,Skin.Accent);
        box.Width=450;box.VerticalAlignment=VerticalAlignment.Center;box.HorizontalAlignment=HorizontalAlignment.Center;
        exitChoice=new Border{Background=C("#BA040C16"),Child=box};
        KeyboardNavigation.SetTabNavigation(exitChoice,KeyboardNavigationMode.Cycle);
        System.Windows.Controls.Panel.SetZIndex(exitChoice,10000);
        beforeExitEnabled=host.Children[0].IsEnabled;
        host.Children[0].IsEnabled=false;host.Children.Add(exitChoice);
        stay.Focus();Transit.Enter(box,true,7,110,true);
    }
}
