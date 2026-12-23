// SPDX-License-Identifier: AGPL-3.0-only
using System.Threading;

namespace Tide;

// Runs before Catalog, the per-run journal, OCR helpers or the game overlay.
// A process redirected to a different slot must check the destination's own plan.
internal static class AssetStartup
{
    internal const int Incomplete=24;
    internal static bool IsCheck(string[] args) => args.Length>0 && args[0] is
        "--check-ui" or "--replay-batch" or "--test" or "--test-sami" or "--test-intel-sami"
        or "--test-sarkaz" or "--test-sui" or "--window-test" or "--window-sami"
        or "--window-sui" or "--window-sarkaz";
    internal static bool Offline(string[] args) => IsCheck(args)||args.Contains("--offline")||args.Contains("--demo");
    internal static bool Complete(AssetResult result) => result.Ready&&result.Missing==0;

    internal static bool LocalCheck(string root)
    {
        try {
            if(!FirstAssets.Needed(root))return true;
            // A check must detect missing files, even if the interactive importer
            // could reconstruct them from a different PNG with the same digest.
            BentoReleases.CheckInventory(root);
            return true;
        } catch(Exception){Console.Error.WriteLine("无法核对本机素材，检查中止。");}
        return false;
    }

    internal static bool Prepare(Application app,string root,string theme,string[] args,Action<AssetWindow> present)
    {
        if(!FirstAssets.Needed(root))return true;
        // Application.Run belongs to the real shell. Do not let the short-lived
        // preparation window terminate this application's dispatcher.
        var frame=new DispatcherFrame();
        var window=new AssetWindow(root,theme,Offline(args),args.Contains("--demo"),present);
        window.Closed+=(_,_)=>frame.Continue=false;
        app.Dispatcher.BeginInvoke(new Action(()=>window.Begin()));
        Dispatcher.PushFrame(frame);
        if(ReferenceEquals(app.MainWindow,window))app.MainWindow=null;
        return window.Ready;
    }
}

internal sealed partial class AssetWindow : Window
{
    readonly string root;
    readonly Action<AssetWindow> present;
    readonly bool offline;
    readonly DispatcherTimer reveal;
    CancellationTokenSource? pending;
    string? lastLocal;
    bool picking, closing;
    internal bool Ready {get;private set;}

    internal AssetWindow(string directory,string theme,bool localOnly,bool demo,Action<AssetWindow> present)
    {
        this.present=present;root=directory;offline=localOnly;
        Compose(theme,demo);
        reveal=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
        reveal.Tick+=(_,_)=>Reveal();
        retry.Click+=(_,_)=>Begin(lastLocal);
        browse.Click+=async (_,_)=>await Pick();
        cancel.Click+=(_,_)=>Cancel();
        close.Click+=(_,_)=>Close();
        Closing+=(_,e)=>{
            if(pending!=null||picking){
                e.Cancel=true;
                closing=true;
                Cancel();
            }
        };
        Closed+=(_,_)=>reveal.Stop();
        PreviewKeyDown+=(_,e)=>{
            if(e.Key!=System.Windows.Input.Key.Escape)return;
            e.Handled=true;
            if(pending!=null)Cancel();else Close();
        };
    }

    void Reveal()
    {
        reveal.Stop();
        if(!closing&&!Ready&&!IsVisible)present(this);
    }

    void Cancel()
    {
        if(pending==null||pending.IsCancellationRequested)return;
        pending.Cancel();
        cancel.IsEnabled=false;
        title.Text="正在安全停止";
        detail.Text="正在收尾，完成前请保留当前文件夹。";
    }

    async Task Pick()
    {
        if(pending!=null||picking||closing||Ready)return;
        picking=true;
        retry.IsEnabled=browse.IsEnabled=false;
        string? path=null;
        try {
            var picker=new Windows.Storage.Pickers.FolderPicker();
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker,new WindowInteropHelper(this).Handle);
            var selected=await picker.PickSingleFolderAsync();
            if(selected!=null){
                if(string.IsNullOrWhiteSpace(selected.Path))throw new IOException();
                path=selected.Path;
            }
        } catch(Exception){
            detail.Text="系统无法打开这个文件夹。请将完整目录放在本机磁盘，再选择包含 data 和 vision 的上一级。";
        } finally {
            picking=false;
            retry.IsEnabled=browse.IsEnabled=true;
        }
        if(closing)Close();
        else if(path!=null)Begin(path);
    }

    internal async void Begin(string? local=null)
    {
        if(pending!=null||picking||Ready||closing)return;
        using var op=new CancellationTokenSource();
        pending=op;
        lastLocal=local;
        Busy(local!=null);
        if(!IsVisible)reveal.Start();
        var report=new Progress<AssetProgress>(value=>{
            if(ReferenceEquals(pending,op)&&!op.IsCancellationRequested)UpdateProgress(value);
        });
        AssetResult result;
        try {
            // Import is an explicitly local operation, even in a connected session.
            bool readers=await Task.Run(()=>{
                try {BentoReleases.CheckReaders(root);return true;}
                catch(Exception){return false;}
            },op.Token);
            result=readers?await FirstAssets.PrepareAsync(root,offline||local!=null,local,report,op.Token):
                new(false,0,"模型或程序资料不完整。请从同一版本的程序包恢复识图脚本。");
        } catch(OperationCanceledException)when(op.IsCancellationRequested){
            result=new(false,0,"已停止准备。");
        } catch(Exception) {
            result=new(false,0,"校验没有完成。请检查目录权限和可用空间，再试一次。");
        }
        pending=null;
        reveal.Stop();
        Ready=!closing&&!op.IsCancellationRequested&&AssetStartup.Complete(result);
        if(Ready||closing){Close();return;}
        Failed(result,op.IsCancellationRequested);
        Reveal();
    }
}
