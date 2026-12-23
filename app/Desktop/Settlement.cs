using WL=Tide.WindowsList;
using Hit=Tide.SettlementVision.Hit;
namespace Tide;

// Exactly one observation per fresh window grab. Never pass an imported
// frame, a preview, an OCR retry or a cached map through this latch.
internal sealed class SettlementGate
{
    Hit? prior;
    long priorAt,priorRun,blankAt=-1;
    bool blocked;
    internal bool Pending=>prior.HasValue;
    internal void Reset(){prior=null;blankAt=-1;}
    internal void WaitForDeparture(){Reset();blocked=true;}
    internal bool Observe(Hit? hit,long at,long id){
        if(blocked){
            if(hit.HasValue)blankAt=-1;
            else if(blankAt<0||at<blankAt||at-blankAt>5000)blankAt=at;
            else if(at-blankAt>=300){blocked=false;Reset();}
            return false;
        }
        if(hit is not Hit now){Reset();return false;}
        if(prior is not Hit old||priorRun!=id||at<priorAt||at-priorAt>2600||
            old.Topic!=now.Topic||old.Clear!=now.Clear||Math.Abs(old.X-now.X)>10||
            Math.Abs(old.Y-now.Y)>10||Math.Abs(old.Scale-now.Scale)>4){
            prior=now;priorAt=at;priorRun=id;return false;
        }
        if(at-priorAt<300)return false;
        WaitForDeparture();return true;
    }
}

public sealed partial class Shell
{
    readonly SettlementGate settlement=new();
    bool automaticResults;
    long nextResultCheck;
    int resultGeneration;
    void ToggleSettlement(){
        db.Set("bento-auto",automaticResults?"0":"1");
        automaticResults=!automaticResults;InterruptSettlement();Nav(5);
    }
    void InterruptSettlement(){
        resultGeneration++;settlement.Reset();followGate.Reset();nextResultCheck=0;
    }
    bool ResultAllowed=>automaticResults&&autoScan&&!previewHud&&!closed&&!ThemeLoading
        &&currentPage!=BentoIndex&&storyTrial==null&&!storyEditing&&!storyHold&&memoDrafts.Count==0
        &&IsEnabled&&(mode==""||mode=="地图");
    bool CanReadResult(WL.Target t)=>ResultAllowed&&!example&&!testing&&focused&&target==t
        &&WL.Alive(t)&&!WL.IsIconic(t.Handle)&&WL.GetForegroundWindow()==t.Handle&&GameInput(t);

    // Never let lookalike frames or a theme change mutate this journal.
    // The existing theme-follow preference owns all cross-theme switches.
    bool ObserveResult(Hit? hit,long at,long id,WL.Target? game){
        if(!ResultAllowed||id!=run.Id){settlement.Reset();return false;}
        if(hit.HasValue){iceCadence.Drop();iceProbe.Clear();gardenCadence.Reset();}
        if(hit is Hit foreign&&foreign.Topic!=Skin.Id){
            settlement.Reset();
            if(game!=null&&followGame)
                FollowReading(new ExpeditionFollow.Marker(foreign.Topic,"探索结算"),game,false);
            else if(!run.Done)Say("这是"+ExpeditionSkin.For(foreign.Topic).Name+"的结算。当前主题的记录已保留。");
            return true;
        }
        if(hit!=null)followGate.Reset();
        if(run.Done)return hit.HasValue;
        bool ready=settlement.Observe(hit,at,id);
        if(hit is not Hit result)return false;
        // A matched title must never fall through to the map/roster scanner.
        autoPrev="";
        if(!ready)return true;
        live=null;reading=null;lastFrameIsGame=false;hudMap=null;ResetItem();
        ResetEndingHit();hideBento=false;
        bool home=OnHome||currentPage==0;
        // Preserve the input on other pages. A completed run is visible
        // on its next visit and in the dock without activating the window.
        FinishBento(run.Score,result.Clear,home,true);
        return true;
    }

    FrameworkElement SettlementBadge(){
        var picture=new Image{Source=BentoArt(run.Cleared),Width=92,Height=92,Stretch=Stretch.Uniform};
        RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
        System.Windows.Automation.AutomationProperties.SetName(picture,run.Cleared==true?"通关烤火鸡":"失败空饭盒");
        var words=V(T(Outcome(run),17,Skin.Accent,true),T(run.Cleared==true?"博士，开饭啦！":"下次一起找回来！",13,Skin.Light,false,M(0,4)));
        words.VerticalAlignment=VerticalAlignment.Center;
        var card=Boxed(H(picture,MarginOf(words,M(8,0,10))),Skin.Surface,0,7);
        card.BorderThickness=M(3,0,0,0);card.BorderBrush=C(Skin.Tab);
        card.IsHitTestVisible=false;
        return card;
    }
}
