using System.Security;
using System.Threading;

namespace Tide;
public sealed partial class Shell{
    Window? deskWindow;
    readonly Border deskBody=new();
    SecureString? apiSession;
    CancellationTokenSource? activeRelease;
    CancellationTokenSource? activeReview;
    void StopExternal(){
        feedbackStop?.Cancel();
        foodStop?.Cancel();offer=null;activeRelease?.Cancel();activeReview?.Cancel();transferStop?.Cancel();gitRead="";knownBuild=null;
        ForgetAi();
        forgetMirror?.Invoke();
    }
    Action? forgetMirror;
    void FillDesk(){
        var content=Settings();
        var bar=Pair(H(Skin.Emblem(26),T("系统设置",18,Ink,true,M(10)),T("SYSTEM",11,Skin.Accent,true,M(12,3))),
            T(Catalog.Theme+"    /    "+(example?"独立演示":offline?"严格离线":"本机"),13,Sub));
        deskBody.Child=Boxed(Area(MarginOf(bar,M(3,0,4,12)),content),Bg,0,14);
    }
    void OpenDesk(){
        if(deskWindow!=null){deskWindow.Activate();return;}
        if(previewHud||floating)OpenPage(5);
        var popup=deskWindow=new Window{Owner=this,Title="小刻的肉鸽便当  ·  设置",Background=C(Bg),
            MinWidth=860,MinHeight=532,Width=Math.Min(1090,SystemParameters.WorkArea.Width-30),
            Height=Math.Min(732,SystemParameters.WorkArea.Height-30),ShowInTaskbar=false,
            FontFamily=FontFamily,Foreground=C(Ink),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            UseLayoutRounding=true,Content=deskBody};
        RegisterPackageDrop(popup,false);
        popup.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;popup.Close();}};
        popup.Closed+=(_,_)=>{deskWindow=null;deskBody.Child=null;popup.Content=null;
            if(!closed&&currentPage==5)Nav(5);
        };
        FillDesk();popup.ShowDialog();
    }
}
