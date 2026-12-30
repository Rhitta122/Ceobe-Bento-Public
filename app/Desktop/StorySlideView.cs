using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    // Only the empty-map area can host a transient picture. Keep neither a
    // screenshot nor a reference to a discarded page in the reader.
    sealed record SlideBasis(Run Owner,long Id,int Epoch,WindowsList.Target Window,
        int Floor,int Area,int Width,int Height,long At,Board Raw);
    SlideBasis? slideBasis;
    Board? slidePicture;
    WeakReference<Grid>? slideDesk,slideHud;
    const string SlideTitle="拖动中 · 只读片段";
    const int SlideLifetime=1100;
    bool SlideAllowed=>Catalog.Sarkaz&&!closed&&!example&&autoScan&&focused&&target!=null&&
        !disconnected&&!previewHud&&!SuspendGameInput&&!ThemeLoading&&
        !storyHold&&!storyEditing&&storyTrial==null&&storyTab==0&&
        !run.Done&&!run.PoolHold&&!run.UnclearLayer&&run.StageId==""&&run.Sarkaz!=null&&
        run.Steps.All(p=>p.board==null&&p.glimpse==null);
    static bool QuietSlide(Reading r)=>r is {Map:{auto:true,ok:true,source:"窗口识别",template:"sarkaz"},
        Match:null,Glimpse:null,Ambiguous:false,Event:"",Prompt:"",CoveredTitle:false,
        MovementPanel:false,MovementObscured:false,ScoutPanel:null,Shop:null,Held:null,Hovered:null,
        OrbitSpot:0,BattleBoxes.Length:0,BattleProof.Length:0,
        RosterCandidates:null,Goods.Length:0,Width:>0,Height:>0,Floor:>=1 and <=5}&&r.Floor==r.Map.floor;
    bool SlideCurrent(long now)=>slideBasis is {} b&&now-b.At is >=0 and <=SlideLifetime&&
        b.Epoch==epoch&&b.Window==target&&b.Owner==run&&b.Id==run.Id&&b.Floor==run.Floor&&SlideAllowed;
    void ExpireStorySlide(long now){
        if(slideBasis!=null&&!SlideCurrent(now))ClearStorySlide();
    }
    void ClearStorySlide(){
        if(slideBasis==null)return;
        slideBasis=null;
        atlasSweep.ForgetStorySlide();
        ShowStorySlide(null);
    }
    // Called before the sweep. A rejected frame may still be useful to the
    // normal reader, but can never supply a vote on the next preview.
    void BeginStorySlide(Reading r,bool manual,bool file,long at){
        long now=Environment.TickCount64;
        if(manual||file||!QuietSlide(r)||!SlideAllowed||run.Floor!=0&&run.Floor!=r.Floor||
           now-at is <0 or >SlideLifetime){
            ClearStorySlide();return;
        }
        if(!SlideCurrent(now)||slideBasis is not {} previous||previous.Area!=r.Floor||
            previous.Width!=r.Width||previous.Height!=r.Height||at-previous.At is <60 or >SlideLifetime){
            if(slideBasis!=null)ClearStorySlide();else atlasSweep.ForgetStorySlide();
        }
        slideBasis=new(run,run.Id,epoch,target!,run.Floor,r.Floor,r.Width,r.Height,at,r.Map!);
    }
    void FinishStorySlide(Reading r,SarkazFrame observation){
        if(slideBasis==null)return;
        // This is after the actual two-frame check. Confirmations, pending
        // refreshes and overlays always take precedence over a projection.
        if(observation.Map!=null||observation.Observation!=null||!storyTrace.AwaitingPicture||
           !ReferenceEquals(r.Map,slideBasis.Raw)||!QuietSlide(r)||!SlideCurrent(Environment.TickCount64)){
            ClearStorySlide();return;
        }
        ShowStorySlide(atlasSweep.StoryReview(run,slideBasis.Raw));
    }
    void ShowStorySlide(Board? next){
        if(next==null&&slidePicture==null)return;
        slidePicture=next;
        if(slideDesk?.TryGetTarget(out var desk)==true)PaintStorySlide(desk);
        if(slideHud?.TryGetTarget(out var hud)==true)PaintStorySlide(hud);
    }
    UIElement SlideHost(Grid placeholder,bool game){
        ExpireStorySlide(Environment.TickCount64);
        var slot=new Grid{ClipToBounds=true};
        slot.Children.Add(placeholder);
        if(game)slideHud=new(slot);else slideDesk=new(slot);
        if(slidePicture!=null)PaintStorySlide(slot);
        return slot;
    }
    void PaintStorySlide(Grid slot){
        if(slot.Children.Count>1)slot.Children.RemoveAt(1);
        slot.Children[0].Visibility=slidePicture==null?Visibility.Visible:Visibility.Collapsed;
        if(slidePicture is not {} p)return;
        var chart=new StoryChart(p,null,new SarkazEffects(new Run{Sarkaz=new()},p.floor)){
            GeometryOnly=true,Focusable=false,IsHitTestVisible=false};
        var title=Pair(T(SlideTitle,16,Mint,true),T($"{SarkazData.Area(p.floor)}   {p.nodes.Count} 格 / {p.edges.Count} 条线",13,Sub));
        var picture=Area(V(title,Gap(6)),chart.Scroller(),
            WrapText("请停止拖动，等小刻确认当前位置。右侧是单独的手动画图设置。",13,Sub,M(0,6,0,0)));
        slot.Children.Add(picture);
    }
}
