using WL=Tide.WindowsList;
namespace Tide;
public sealed partial class Shell {
    readonly IceCadence iceCadence=new();
    bool QuestionFrame=>MayCheckMap&&!testing&&run.Difficulty==15&&lastFrameIsGame&&!iceMonitor.Held&&
        target!=null&&reading?.Map is {} first&&first.Signature()==autoPrev;

    // A second independent capture must agree with the first map. Keep the
    // regular clock, the replacement patrol, inventory and recruitment apart.
    async Task ConfirmQuestion(IceCadence.Window slot){
        var t=target;
        if(busy||!QuestionFrame||t==null||WL.GetForegroundWindow()!=t.Handle||WL.IsIconic(t.Handle))return;
        long began=Environment.TickCount64;
        busy=true;
        try{
            bool Current()=>slot.Run==run.Id&&slot.Epoch==epoch&&QuestionFrame&&slot.First==reading?.Map&&t==target&&
                WL.Alive(t)&&!WL.IsIconic(t.Handle)&&WL.GetForegroundWindow()==t.Handle;
            var image=await GrabGame(t);
            if(image==null||!Current())return;
            int floor=floorHint;
            var match=await Task.Run(()=>SamiScale.ReadAsync(image,floor,false));
            if(!Current()||match.Map==null||match.Frame==null||
                !IceCadence.Accept(slot,run,epoch,reading?.Map,match.Map,began,Environment.TickCount64,nextCapture))return;
            VerifyWindow(t);
            WindowAvailable();
            CommitQuestion(match);
        }catch(Exception e)when(e is not OutOfMemoryException){
            if(e is GameCapture.FrameSizeException&&slot.Epoch==epoch&&slot.Run==run.Id&&t==target&&!closed)
                WindowProblem("取图失败 · "+e.Message);
            // The additional image is optional. Preserve the normal retry time.
            Debug.WriteLine("N15 map confirmation: "+e.GetType().Name);
        }finally{
            busy=false;
            if(slot.Epoch==epoch&&slot.Run==run.Id&&t==target&&!closed&&(!autoScan||!focused))capture?.Reset();
        }
    }
    void CommitQuestion(Reading match){
        if(match.Map is not {} b)return;
        var previous=reading;var prevLive=live;
        try{
            reading=match;
            hudMessage=CommitIceMap(match,b,match.Message,false,false,true,false,previous?.ScoutPanel!=match.ScoutPanel);
        }catch{
            if(run.Map!=b){reading=previous;live=prevLive;}
            throw;
        }
        Say(hudMessage);
        if(floating&&mode=="")RefreshHud();
    }
}
