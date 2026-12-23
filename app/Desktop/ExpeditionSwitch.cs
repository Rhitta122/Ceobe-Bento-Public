using WL=Tide.WindowsList;
namespace Tide;
public sealed partial class Shell
{
    // Latest request wins. No two writers open a new theme together. The
    // current view, input and journal stay live until a verified hand-off.
    sealed record ThemeChoice(string Id,bool Follow);
    ThemeChoice? wanted;
    bool cancelled;
    internal Task ThemeTask{get;private set;}=Task.CompletedTask;
    bool ThemeLoading=>!ThemeTask.IsCompleted;
    void CancelTheme(){
        if(!ThemeLoading)return;
        cancelled=true;wanted=null;Say("留在"+Skin.Name+"。");
    }
    internal void SwitchTo(string id,Func<string,string> folder,Action<string,Journal,bool> launch){
        if(closed||!ExpeditionSkin.Keys.Contains(id))return;
        if(id==Skin.Id){CancelTheme();return;}
        if(following&&ThemeLoading)return;
        cancelled=false;wanted=new(id,following);
        if(!following)Say("正在打开"+ExpeditionSkin.For(id).Name+"的记录…");
        if(!ThemeLoading)ThemeTask=OpenTopic(folder,launch);
    }
    async Task OpenTopic(Func<string,string> folder,Action<string,Journal,bool> launch){
        // Let the click and any same-frame override finish before opening a file.
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Loaded);
        while(wanted is {} item&&!closed){
            wanted=null;
            var topic=item.Id;
            Journal? staged=null;
            try{
                string root=folder(topic);
                var missing=ExpeditionSkin.Needed(topic);
                // Only frozen pictures and an idle connection cross threads.
                var stagedData=await Task.Run(()=>{
                    var images=missing.Select(ExpeditionSkin.Decode).ToArray();
                    var db=Catalog.Prepare(topic,root,example);
                    return (images,db);
                });
                staged=stagedData.db;
                if(closed)return;
                for(int i=0;i<missing.Length;i++)ExpeditionSkin.Attach(missing[i],stagedData.images[i]);
                if(wanted is {} latest){
                    if(latest.Id!=topic||latest.Follow!=item.Follow)continue;
                    wanted=null;
                }
                if(cancelled||!MayComplete(item.Follow)){
                    if(!closed&&!cancelled)Say("当前操作已保留，稍后可重新切换。");
                    return;
                }
                launch(topic,staged,item.Follow);staged=null;
                return;
            }catch(Exception e)when(e is not OutOfMemoryException){
                if(closed)return;
                Track(Signal.ThemeFailed,e);
                if(!cancelled&&wanted==null){
                    holdFollow=Environment.TickCount64+30000;
                    Say("未切换，保留本局。"+e.Message);
                }
            }finally{staged?.Dispose();}
        }
    }
    bool MayComplete(bool automatic){
        if(closed||busy||Skin.Id!=Catalog.Topic||memoDrafts.Count!=0||!IsEnabled)return false;
        if(!automatic)return true;
        return followGame&&autoScan&&focused&&!previewHud&&mode==""&&storyTrial==null&&!storyEditing&&!storyHold&&
            (OnHome||currentPage==0)&&target is {} game&&WL.Alive(game)&&GameInput(game)&&WL.GetForegroundWindow()==game.Handle;
    }
}
