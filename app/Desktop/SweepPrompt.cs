using WL=Tide.WindowsList;
namespace Tide;

public sealed partial class Shell {
    readonly SweepGuide sweepGuide=new();
    bool guideEnabled,guideLearned;
    long guideMuteUntil;
    long guidePositionAt;
    Window? guideWindow,guideKeys;
    (SweepGuide.Picture? picture,bool dock) paintedGuide;
    (int x,int y,int w,int h) guideBounds,guideOrigin;
    void DismissGuide(bool permanent){
        sweepGuide.Dismiss();
        if(permanent){guideLearned=true;db.Set("sweep-learned","1");}
        HideSweep();
    }
    void SetupGuide(bool on,bool restore=false){
        guideEnabled=on;db.Set("sweep-tips",on?"1":"0");
        if(restore){guideLearned=false;db.Set("sweep-learned","0");sweepGuide.TeachAgain();}
        sweepGuide.Stop();guideMuteUntil=0;HideSweep();
    }
    void HideSweep(){
        guideKeys?.Close();guideKeys=null;
        guideWindow?.Close();guideWindow=null;guideBounds=default;paintedGuide=default;
    }
    void StopGuide(){sweepGuide.Stop();HideSweep();}
    bool GuideAllowed=>guideEnabled&&autoScan&&!run.Done&&focused&&!closed&&!previewHud&&!example&&
        !SuspendGameInput&&!(Catalog.Sui&&gardenHold||Catalog.Sarkaz&&(storyHold||storyEditing||storyTrial!=null));
    void ObserveSweep(Reading result,int start){
        if(!GuideAllowed){StopGuide();return;}
        sweepGuide.Observe(run,epoch,Environment.TickCount64,result,start,!guideLearned,live);
    }
    long SweepActionTime()=>testing&&example&&target==null&&sweepCheckAt is long t ? t : Environment.TickCount64;
    void OpenSweep(bool trace){
        if(sweepGuide.Selected is not {} b||!sweepGuide.IsCurrent(run,epoch)||
           sweepGuide.Show(SweepActionTime()).Phase is not (SweepPhase.Quiet or SweepPhase.Visible or SweepPhase.Joined)||
           !ReferenceEquals(b,RecallMaps.Frames(run).LastOrDefault()?.Map))return;
        HideSweep();
        if(Catalog.Sui)gardenTab=0;
        if(Catalog.Sami)iceTab=0;
        if(Catalog.Sarkaz)storyTab=0;
        mode="地图";hudMap=null;
        SetRecall(true,new RecallCursor(run,b){Trace=trace,Follow=!trace});
    }
    void OpenSweepAdvice(){
        if(!sweepGuide.IsCurrent(run,epoch)||run.Map!=sweepGuide.Selected||
           !sweepGuide.Show(SweepActionTime()).CanAdvise)return;
        HideSweep();lunchTab=0;lunchSecond=false;lunchSpot=-1;OpenLunch(true);
    }
    // A hint never raises the game HUD, activates a window, or receives mouse
    // input during a sweep. Buttons exist only on a deliberately opened bar.
    static Canvas? SplitKeys(Canvas body){
        var controls=body.Children.OfType<Button>().ToArray();
        if(controls.Length==0)return null;
        double x=controls.Min(Canvas.GetLeft),y=controls.Min(Canvas.GetTop);
        var keys=new Canvas{Height=controls.Max(b=>b.Height),Width=controls.Max(b=>Canvas.GetLeft(b)+b.Width)-x};
        Canvas.SetLeft(keys,x);Canvas.SetTop(keys,y);
        foreach(var key in controls){
            double left=Canvas.GetLeft(key);
            body.Children.Remove(key);
            V2.Put(keys,key,left-x,0);
        }
        return keys;
    }
    static (int x,int y) GuidePosition(Board? observed,bool dock,int width,int height,int w,int h){
        // Prefer the same gap between rows for a theme. Never put the card on
        // a known player marker when there is another free region.
        double start=Catalog.Sami?.127:.365;
        double top=dock?.151:.115;
        double band=h<=height*.065?top:Catalog.Sarkaz?.266:Catalog.Topic=="blackflow"?.298:top;
        // Leave the middle of the map free for the horizontal drag and the
        // selected node. Game coordinates and the demo layout need not agree.
        var slots=from y in new[]{band,top,.308,.61}
                  from x in new[]{start,.127,.365,.63}
                  select (x:Math.Clamp((int)Math.Round(x*width),8,width-w-8),
                          y:Math.Clamp((int)Math.Round(y*height),8,height-h-8));
        int Cover((int x,int y) p){
            if(observed==null)return 0;
            int cost=0;
            foreach(var n in observed.nodes){
                double x=n.x*width-p.x,y=n.y*height-p.y;
                if(x>=-width*.063&&x<=w+width*.063&&y>=-height*.065&&y<=h+height*.055)
                    cost+=n.current?100:1;
            }
            return cost;
        }
        return slots.MinBy(Cover);
    }
    void PlaceSweep(long now){
        if(!GuideAllowed||testing||target is not {} t||now<guideMuteUntil||mode!=""||
           endingToast!=null||!sweepGuide.IsCurrent(run,epoch)){
            HideSweep();return;
        }
        var state=sweepGuide.Show(now);
        if(state.Phase==SweepPhase.Hidden||state.Phase==SweepPhase.Quiet&&!floating){HideSweep();return;}
        bool changed=paintedGuide!=(state,floating);
        if(!changed&&now<guidePositionAt)return;
        guidePositionAt=now+140;
        var pt=new WL.Pt();
        if(!WL.GetClientRect(t.Handle,out var rect)||!WL.ClientToScreen(t.Handle,ref pt)){HideSweep();return;}
        int width=rect.r,height=rect.b;
        if(emulator is {} trim){
            try{var v=trim.Rect(width,height);pt.x+=v.X;pt.y+=v.Y;width=v.Width;height=v.Height;}
            catch(InvalidDataException){HideSweep();return;}
        }
        if(width<640||height<360){HideSweep();return;}
        if(changed){
            var card=(Canvas)SweepCard(state,floating,paintedGuide.picture?.Phase!=state.Phase);
            var keys=SplitKeys(card);
            // Only the small button row has a mouse surface. A drag can start
            // even on top of the instruction, the counts or the miniature.
            guideWindow??=Floating(true);
            guideWindow.Content=new Viewbox{Child=card,Stretch=Stretch.Uniform};
            if(keys==null){guideKeys?.Close();guideKeys=null;}
            else{
                guideKeys??=Floating(false);
                guideKeys.Content=new Viewbox{Child=keys,Stretch=Stretch.Uniform};
            }
            paintedGuide=(state,floating);
            guideBounds=default;
        }
        if(guideWindow?.Content is not Viewbox {Child:FrameworkElement art})return;
        double scale=Math.Clamp(Math.Min(width/1600d,height/900d),.84,2.25);
        int w=(int)Math.Ceiling(art.Width*scale),h=(int)Math.Ceiling(art.Height*scale);
        if(!changed&&guideOrigin==(pt.x,pt.y,width,height))return;
        var (dx,dy)=GuidePosition(sweepGuide.Selected,floating,width,height,w,h);
        guideOrigin=(pt.x,pt.y,width,height);
        var wanted=(pt.x+dx,pt.y+dy,w,h);
        if(wanted==guideBounds)return;
        bool PlaceWindow(Window win,int x,int y,int ww,int hh)=>WL.SetWindowPos(
            new WindowInteropHelper(win).Handle,new IntPtr(-1),x,y,ww,hh,0x50);
        if(!PlaceWindow(guideWindow,wanted.Item1,wanted.Item2,w,h)){HideSweep();return;}
        if(guideKeys?.Content is Viewbox {Child:FrameworkElement row}&&
           !PlaceWindow(guideKeys,wanted.Item1+(int)Math.Round(Canvas.GetLeft(row)*scale),wanted.Item2+(int)Math.Round(Canvas.GetTop(row)*scale),
               (int)Math.Ceiling(row.Width*scale),(int)Math.Ceiling(row.Height*scale))){HideSweep();return;}
        guideBounds=wanted;
    }
}
