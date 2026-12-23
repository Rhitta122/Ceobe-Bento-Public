using System.Security.Cryptography;
namespace Tide;

internal static partial class BentoReleases {
    // Optional plain text in the installed desktop tag. No second request, HTML, links or commands.
    internal static string? InstalledBulletin(string json){
        const string start="<!-- bento:notice -->", end="<!-- /bento:notice -->";
        try{
            using var doc=JsonDocument.Parse(json);
            foreach(var item in doc.RootElement.EnumerateArray()){
                if(Str(item,"tag_name")!="v"+Current||item.GetProperty("draft").GetBoolean()||
                   item.GetProperty("prerelease").GetBoolean())continue;
                var file=item.GetProperty("assets").EnumerateArray().FirstOrDefault(x=>DesktopName(Str(x,"name"),Current));
                if(file.ValueKind!=JsonValueKind.Object||Str(file,"state")!="uploaded"||
                   Str(file,"browser_download_url")!=$"https://github.com/{Repository}/releases/download/v{Current}/{Str(file,"name")}")continue;
                string body=Str(item,"body");
                int a=body.IndexOf(start,StringComparison.Ordinal);
                if(a<0)return "";
                a+=start.Length;
                int b=body.IndexOf(end,a,StringComparison.Ordinal);
                if(b<0||b-a>1400)return null;
                var text=body[a..b].Replace("\r","").Trim();
                if(text.Any(c=>char.IsControl(c)&&c!='\n'||c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069'))return null;
                return text;
            }
        }catch(Exception e)when(e is JsonException or InvalidOperationException or KeyNotFoundException){}
        return null;
    }
}

public sealed partial class Shell {
    // One local preference shared across the four themes. It never mutes update prompts.
    sealed record NoticePref(string Version,string Message,string Muted);
    string NoticeFile=>Path.Combine(testing||example?db.Root:UpdateSlots.Home,"公告偏好.json");
    string NoticeEdition=>"1/"+BentoReleases.Current;
    NoticePref? noticePref;
    NoticePref Notices {
        get{
            if(noticePref!=null)return noticePref;
            try{
                if(new FileInfo(NoticeFile) is {Exists:true,Length:<16000}&&
                   JsonSerializer.Deserialize<NoticePref>(File.ReadAllBytes(NoticeFile)) is
                   {Message.Length:<=1400,Muted.Length:<=64} p&&p.Version==NoticeEdition)return noticePref=p;
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){}
            return noticePref=new(NoticeEdition,"","");
        }
    }
    string NoticeStamp=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NoticeEdition+"\n"+Notices.Message)));
    void SaveNotices(NoticePref next){
        if(next==Notices)return;
        string? tmp=null;
        try{
            tmp=NoticeFile+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))JsonSerializer.Serialize(file,next);
            File.Move(tmp,NoticeFile,true);tmp=null;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){
            Say("无法写入公告偏好，本次设置只在当前窗口生效。");
        }finally{
            if(tmp!=null)try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        noticePref=next;
    }

    // Theme changes recreate Shell. Keep an in-flight notification across that handoff.
    sealed class NoticeSession {
        internal string Seen="",Later="";
        internal bool Inspected,Scheduled;
        internal UpdateSlots.Slot? Pending;
        internal BentoReleases.Build? Offer;
    }
    static readonly NoticeSession sharedNews=new();
    NoticeSession news=new();
    readonly Border noticeLayer=new(){Visibility=Visibility.Collapsed,Background=C("#AE030A11")};
    readonly Border noticeDot=new(){Width=6,Height=6,CornerRadius=new(3),Background=C(Red),
        Margin=M(0,3,3),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
        IsHitTestVisible=false,Visibility=Visibility.Collapsed};
    FrameworkElement? noticeUnder;
    IInputElement? noticePrior;
    bool noticeWork,wasDrop;
    bool Reading=>noticeLayer.Child!=null;
    CheckBox? muteBox;
    string openStamp="";
    bool IsBoard=>Reading&&muteBox!=null;
    string OfferId=>news.Pending is {} slot?"ready/"+slot.Number+"/"+slot.Sum:
                    news.Offer is {} offer?"found/"+offer.Version:"";
    bool BoardDue=>Notices.Muted!=NoticeStamp&&news.Seen!=NoticeStamp;

    UIElement NoticeButton(){
        var b=Named(B("公告",()=>OpenBoard(),Slate,Mint,30,null,7),"打开公告","公告、使用指南与版本更新");
        var g=new Grid{Margin=M(6,0,0,0)};
        g.Children.Add(b);g.Children.Add(noticeDot);
        return g;
    }
    void InstallNotices(Grid stack,FrameworkElement body){
        noticeUnder=body;
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(noticeLayer,true);
        KeyboardNavigation.SetTabNavigation(noticeLayer,KeyboardNavigationMode.Cycle);
        stack.Children.Add(noticeLayer);
        if(testing||example)return;
        news=sharedNews;
        Loaded+=(_,_)=>{
            if(!news.Inspected){
                news.Inspected=true;
                news.Pending=PreparedSlot();
            }
            if(news.Offer is {} old&&!CanUseNotice(old))news.Offer=null;
            noticeWork=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(TryNotices));
        };
        Activated+=(_,_)=>{if(IsLoaded&&noticeWork)TryNotices();};
        timer.Tick+=(_,_)=>{if(noticeWork)TryNotices();};
    }
    static UpdateSlots.Slot? PreparedSlot(bool scheduled=false){
        try{
            return UpdateSlots.Player.Read() is {Trial:false,Pending:{} p} state&&
                   state.Scheduled==scheduled&&p.Number>BentoReleases.Current?p:null;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ArgumentException){return null;}
    }
    bool CanUseNotice(BentoReleases.Build file)=>CanUpdate(ReleaseChannel)&&Choice().Notify&&
        file.Version>BentoReleases.Current&&file.Source==BentoReleases.Names[ReleaseChannel];
    void OfferReleaseNotice(){
        if(closed||knownBuild is not {} next||!CanUseNotice(next))return;
        news.Offer=next;noticeWork=true;
    }
    void QueuePrepared(UpdateSlots.Slot slot,bool scheduled=false){
        if(closed||slot.Number<=BentoReleases.Current)return;
        news.Pending=slot;news.Scheduled=scheduled;news.Offer=null;noticeWork=true;
    }
    void ReceiveBulletin(string text){
        if(text==Notices.Message)return;
        bool keepQuiet=text.Length==0&&Notices.Muted==NoticeStamp;
        SaveNotices(new(NoticeEdition,text,""));
        if(text.Length==0){
            // Withdrawing a remote message is not a new announcement.
            news.Seen=NoticeStamp;
            if(keepQuiet)SaveNotices(Notices with{Muted=NoticeStamp});
            if(IsBoard)OpenBoard(0);
            return;
        }
        if(IsBoard)OpenBoard(0);
        noticeWork=true;
    }
    bool CanPrompt(bool active)=>active&&!closed&&!floating&&!previewHud&&deskWindow==null&&
        !ThemeLoading&&!astraBusy&&memoDrafts.Count==0&&Keyboard.FocusedElement is not (TextBox or PasswordBox);
    void TryNotices(){
        if(!noticeWork||!IsLoaded||Reading||!CanPrompt(IsActive&&IsVisible&&WindowState!=WindowState.Minimized))return;
        if(BoardDue){PresentNotice();return;}
        if(news.Offer is {} candidate&&!CanUseNotice(candidate))news.Offer=null;
        if(news.Pending!=null){
            if(activeRelease!=null||transferStop!=null)return;
            news.Pending=PreparedSlot(news.Scheduled);
        }
        PresentNotice();
    }
    void PresentNotice(){
        noticeWork=false;
        if(Reading){noticeWork=true;return;}
        if(BoardDue){OpenBoard();return;}
        if(OfferId!=""&&news.Later!=OfferId){OpenUpdate();return;}
        noticeDot.Visibility=OfferId==""?Visibility.Collapsed:Visibility.Visible;
    }
    void Present(UIElement panel,Button focus){
        if(!Reading){
            noticePrior=Keyboard.FocusedElement;wasDrop=AllowDrop;AllowDrop=false;
            if(noticeUnder!=null)noticeUnder.IsHitTestVisible=false;
        }
        noticeLayer.Child=panel;noticeLayer.Visibility=Visibility.Visible;
        if(IsActive)focus.Focus();
    }
    bool NoticeKey(KeyEventArgs e){
        if(!Reading)return false;
        if(e.Key==System.Windows.Input.Key.Escape){
            e.Handled=true;if(!e.IsRepeat)DismissNotice();
        }else if(!noticeLayer.IsKeyboardFocusWithin&&e.Key!=System.Windows.Input.Key.System)e.Handled=true;
        return true;
    }
    void DismissNotice(){
        if(IsBoard){
            if(openStamp==NoticeStamp)SaveNotices(Notices with{Muted=muteBox!.IsChecked==true?openStamp:""});
            news.Seen=openStamp;
        }else news.Later=OfferId;
        muteBox=null;noticeLayer.Child=null;noticeLayer.Visibility=Visibility.Collapsed;
        if(noticeUnder!=null)noticeUnder.IsHitTestVisible=true;
        AllowDrop=wasDrop;
        if(IsActive&&noticePrior is UIElement {IsVisible:true,IsEnabled:true} prior)prior.Focus();
        noticePrior=null;noticeWork=true;
        noticeDot.Visibility=OfferId==""?Visibility.Collapsed:Visibility.Visible;
    }
    void NoticeUpdates(bool resources=false){
        DismissNotice();news.Later=OfferId;
        if(news.Offer is {} b&&CanUseNotice(b))knownBuild=b;
        optionsSection=7;showResources=resources;Nav(5);
    }
    void NoticeActivate(UpdateSlots.Slot expected,bool restart){
        if(!MayInstall)return;
        if(activeRelease!=null||transferStop!=null||PreparedSlot(news.Scheduled)!=expected||restart&&Occupied){
            news.Scheduled=false;
            news.Pending=PreparedSlot();
            NoticeUpdates();
            ReleaseStatus("更新状态已变化或仍有任务进行中，请在这里核对后再启用。");
            return;
        }
        DismissNotice();news.Pending=null;news.Offer=null;
        ConfigureNext(true,restart);
    }
}
