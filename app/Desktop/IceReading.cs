namespace Tide;

public static class IceData{
    public record Vision(int value,string status,string desc);
    public record Chaos(string id,string group,string name,string desc,int level);
    public record Choice(string name,string desc,string? gate=null,int minimum=0);
    public record EventInfo(string name,Choice[] choices);
    public record Draft(string ticket,string t0,string t1,string t2);
    public record Data(Vision[] vision,Chaos[] chaos,int[][] tiers,string[] rules,EventInfo[] events);
    public static readonly Data Info=Catalog.Read<Data>("data/sami/rules.json");
    public static readonly Draft[] Picks=Catalog.Read<Draft[]>("data/sami/draft.json");
    public static int Level(int difficulty,int value)=>difficulty<0||value<0?-1:Array.FindLastIndex(Info.tiers[difficulty==0?0:1],n=>value>=n);
    public static string Status(Run r){
        var parts=new List<string>();
        if(int.TryParse(r.Balance("抗干扰指数"),out int sight)&&sight is >=0 and <=6)
            parts.Add(Info.vision[sight].status);
        if(int.TryParse(r.Balance("坍缩值"),out int value)&&Level(r.Difficulty,value) is int lv&&lv>=0){
            parts.Add("坍缩 "+lv+" 级"+(lv<8?"  ·  距升级 "+(Info.tiers[r.Difficulty==0?0:1][lv+1]-value):"  ·  已满"));
        }
        return string.Join("    ",parts);
    }
    public static string Hint(string type)=>type switch{
        "凶戾的预感"=>"战斗类节点。具体关卡和是否紧急尚未揭示。",
        "诡秘的预感"=>"非战斗类节点。具体内容尚未揭示。",
        "树篱之途"=>"可离开或再付 1 点进入深埋迷境。若从旁边纵移过来，纵移也要预留 1 点。",
        "先行一步"=>"探寻前路。三结局找凛视拿路网，派人时要看下一战谁能接班。",
        "险路恶敌" or "命运所指"=>"此类节点不能被密文板变更。",
        "紧急作战"=>"战前请核对紧急变体，敌人配置与普通作战可能不同。",
        "作战"=>"展开战前详情后可识别关名，查看敌人名单。",
        "不期而遇"=>"在地图的「事件」中查可选分支与效果。",
        "诡意行商"=>"可在藏品页的「行商记录」记下商品。",
        _ when Catalog.Sami&&Catalog.Stages.Any(s=>s.name==type)=>"地图已显示关名。展开战前信息核对具体变体。",
        _=>"可记录到本局足迹。以游戏内的可选分支为准。"
    };
}
public static class IceReading{
    public static Reading Detect(BitmapSource image,Box[] words,string warning="",Box[]? anchors=null,bool icons=false){
        int w=image.PixelWidth,h=image.PixelHeight;
        double X(Box b)=>(b.x+b.w*.5)/w;
        double Y(Box b)=>(b.y+b.h*.5)/h;
        var names=words.Select(b=>b.text.Trim()).ToHashSet();
        bool header(Box b)=>Y(b) is >.04 and <.12&&X(b) is >.45 and <.62;
        bool hud=words.Any(b=>Y(b)>.88&&b.text.Contains("密文板"))&&
            words.Any(b=>Y(b)>.88&&b.text.Contains("编队")||Y(b)<.09&&b.text.Contains("指挥等级"));
        var titles=words.Concat(anchors??Array.Empty<Box>()).Where(header).Select(b=>b.text).Distinct().ToArray();
        var regions=Enumerable.Range(1,8).Where(i=>titles.Any(t=>t.Contains(Catalog.IceAreas[i]))).ToArray();
        int area=regions.Length==1?regions[0]:0;
        bool verified=area>0&&(anchors??words).Any(b=>header(b)&&b.text.Contains(Catalog.IceAreas[area]));
        // A title found only by the full-frame pass needs both map controls and two spatially distinct captions.
        if(!verified&&!hud)area=0;
        var items=RelicBridge.Names(names);
        var allStages=Catalog.Stages.Select(s=>s.name).ToHashSet();
        var stageNames=words.Select(b=>SamiVision.Caption(b.text)).Where(allStages.Contains).Distinct().ToArray();
        var matches=new List<Spot>();
        var rejected=new List<Spot>();
        NodeSight.Icon[]? sameFrame=null;
        if(area>0){
            var allowed=Catalog.Stages.Where(s=>area==8||SamiMemory.InRegion(s,area)).Select(s=>s.name).ToHashSet();
            foreach(var b in words.OrderBy(k=>k.x)){
                if(Y(b) is <.14 or >.87||X(b) is <.035 or >.976)continue;
                var name=SamiVision.Caption(b.text);
                if(!Catalog.IceNodes.Skip(1).Contains(name)&&!allowed.Contains(name))continue;
                if(b.h/h>.046||b.w/w>.13)continue; // Exclude large stage-detail headings.
                // The Chinese label is right-aligned below its node. Leave unsupported or cropped nodes unconnected.
                double x=Math.Clamp(b.x/w+b.w/w-.079,.025,.975),y=Math.Clamp(Y(b)-.063,.07,.9);
                // A stage panel repeats its title near the top edge. It is not
                // another playable node. The standard map spans y=142..505 at 720p.
                if(icons&&area is >=1 and <=5&&y is (<.17 or >.752))continue;
                bool near(Spot p)=>Math.Abs(p.x-x)<.064&&Math.Abs(p.y-y)<.058;
                if(rejected.Any(near))continue;
                if(matches.FirstOrDefault(near) is Spot other){
                    if(name==other.type)continue;
                    // Overlapping OCR passes can yield a type and an explicit title. Keep
                    // the title only, never infer its variant. Discard contradictory labels.
                    if(allowed.Contains(name)&&other.type is ("作战" or "紧急作战"))other.type=name;
                    else if(!(allowed.Contains(other.type)&&name is ("作战" or "紧急作战"))){
                        matches.Remove(other);rejected.Add(other);
                    }
                    continue;
                }
                matches.Add(new Spot{x=Math.Round(x,4),y=Math.Round(y,4),type=name});
            }
            if(!verified&&matches.Count<2){area=0;matches.Clear();}
            if(icons&&verified&&area is >=1 and <=5)
                sameFrame=SamiLattice.Supplement(image,matches,allowed);
        }
        int col=-1;double last=-1;foreach(var point in matches.OrderBy(p=>p.x)){
            if(point.x-last>.103){col++;last=point.x;}point.col=col;
        }
        foreach(var group in matches.GroupBy(p=>p.col)){int row=0;foreach(var p in group.OrderBy(p=>p.y))p.row=row++;}
        matches=matches.OrderBy(p=>p.col).ThenBy(p=>p.row).ToList();
        var board=matches.Count>=1&&matches.Count<=60
            ?new Board{floor=area,ok=true,auto=true,template="sami",nodes=matches,source="可见节点"}:null;
        if(board!=null){
            board.ScoutSight=sameFrame;
            board.rewrite=string.Concat(words.Select(k=>k.text.Replace(" ",""))).Contains("密文在此生效");
            board.edges=SamiLinks.Detect(image,board,icons);
            if(icons&&area==6&&board.edges.Count==0&&rejected.Count==0)
                SamiLattice.RecoverConfluence(image,board,words);
            var values=(anchors??words).Where(b=>Y(b) is >.012 and <.074&&X(b) is >.905 and <.991&&b.text.Trim().All(char.IsDigit))
                .Select(b=>b.text.Trim()).Distinct().ToList();
            if(values.Count==1&&int.TryParse(values[0],out int n)&&n<=9999)board.gold=n;
        }
        bool ambiguous=false;
        bool mapScene=regions.Length>0||stageNames.Length>1||
            hud&&(stageNames.Length>0||words.Any(b=>SamiVision.Caption(b.text) is "诡秘的预感" or "凶戾的预感"));
        var stage=!mapScene?Catalog.Match(words,out ambiguous):null;
        var evt=!mapScene&&stage==null?IceData.Info.events.FirstOrDefault(e=>e.name.Length>1&&names.Contains(e.name))?.name??"":"";
        string msg=board!=null?$"{Catalog.IceAreas[area]}   ·   {board.nodes.Count} 处可见节点   ·   "+SamiLinks.Report(board):
           mapScene?(area>0?Catalog.IceAreas[area]+"   ·   节点信息不足，保留上次地图":"地图区域待确认，保留上次地图"):
           stage!=null?"已读到 "+stage.Label:ambiguous?"关卡存在多个变体，请核对普通或紧急":evt!=""?"不期而遇或事件 · "+evt:
           items.Length>0?$"识别到 {items.Length} 个物品名称，需确认获得":"尚未确认萨米地图或关名";
        BitmapSource? frame=null;
        if(board!=null){
            if(w>1440){frame=new TransformedBitmap(image,new ScaleTransform(1440d/w,1440d/w));frame.Freeze();}
            else frame=image;
        }
        int spot=0;
        return new Reading(board,stage,ambiguous,warning+msg,words,items,area,w,h){Frame=frame,Event=evt,
            Tempo=board==null&&stage==null&&evt.Length==0&&!mapScene&&!ambiguous?IcePulse.Read(image,out spot):IceTempo.None,OrbitSpot=spot};
    }
}

public sealed partial class Shell{
    readonly Dictionary<int,(Board map,BitmapSource frame)> iceFrames=new();
    readonly IceChange.Live iceMonitor=new();
    readonly IceChange.Probe iceProbe=new();
    void ResetIceWindow(){ClearLevelReadings();atlasSweep.Reset();iceSweep.Reset();iceCadence.Reset();iceProbe.Clear();iceMonitor.Clear();}
    int iceTab,iceArea;
    string iceEvent="",lastEvent="";
    void ResetSami(){
        ClearHeld();
        ClearIcePins();ClearCoach();ClearVariants();
        ResetIceWindow();iceFrames.Clear();iceArea=iceTab=0;iceEvent=lastEvent="";ResetTotems();ForgetReport();reviewId=0;learnTab=0;
    }
    string CommitIceMap(Reading read,Board b,string msg,bool manual,bool fromFile,bool stable,bool hold,bool noticeChanged){
        b.source=fromFile?"导入 · 可见节点":"窗口 · 可见节点";
        b.observed=stable&&learnMaps&&!example;
        if(!fromFile&&target!=null)live=b;
        bool barrier=hold&&IceChange.Live.Pending(run,b);
        if(stable&&!hold&&!fromFile&&!example&&!run.Done)b.sweep=iceSweep.Finish(run,b,Environment.TickCount64);
        else iceSweep.Reset();
        bool changed=b.sweep!=null||barrier||!SamiMemory.SameView(run.Map,b)||run.Floor!=b.floor||run.Map?.source!=b.source||
            b.observed&&(run.Map?.observed!=true||run.Map.auditVersion<6);
        if(changed){
            Change(r=>{
                if(barrier)IceChange.Live.Mark(r,b);
                if(b.observed){FogAudit.Observe(r,b,LearningHistory());r.LocalReview="";}
                r.Take(b);
            },false);
            iceArea=0;
        }
        var saved=run.Map??b;
        if(b.observed)msg=Catalog.IceAreas[b.floor]+"   ·   "+b.nodes.Count+" 处可见节点   ·   "+SamiLinks.Report(b)+
            (run.Ignores(b.floor)?"   ·   已排除本层，仅保留原图":
            b.rewrite||IceChange.Cut(run,b.floor,run.Steps.Count)>=0?"   ·   疑似改写，暂停本层学习":"   ·   已纳入地图记忆");
        if(FloorSnapshot(saved) is {Count:>1} merged)
            msg+=$"   ·   本层已合并 {merged.Map.nodes.Count} 格 / {merged.Map.edges.Count} 线";
        bool fresh=!iceFrames.ContainsKey(b.floor);
        if(read.Frame!=null)iceFrames[b.floor]=(saved,read.Frame);
        if(changed&&floating&&mode=="地图"&&!previewHud)RefreshHud();
        sceneKey=Catalog.AreaName(b.floor);lastEvent="";
        if(manual){iceArea=0;iceTab=0;Nav(0);}
        else if((changed||fresh||iceTab==0&&noticeChanged)&&currentPage==0&&iceTab is 0 or 5 or 6&&!previewHud)Nav(0);
        return msg;
    }
    void ApplyIce(Reading read,bool manual,bool fromFile){
        bool roster=ObserveCoach(read,manual);
        string prior=live?.Signature()??"";var oldStage=ShownStage()?.id;
        var previous=reading?.Map;
        bool noticeChanged=reading?.ScoutPanel!=read.ScoutPanel;
        reading=read;lastFrameIsGame=!fromFile;live=null;
        string msg=read.Message;
        var b=read.Map;
        if(example||fromFile)ResetIceWindow();
        else if(!learnMaps){iceCadence.Reset();iceProbe.Clear();iceMonitor.Clear();}
        bool hold=learnMaps&&!fromFile&&!example&&iceMonitor.Observe(run.Id,b,Environment.TickCount64);
        var id=b?.Signature()??read.Match?.id??(read.Event!=""?"event/"+read.Event:"");
        bool stable=!fromFile&&id!=""&&id==autoPrev&&(b==null||FloorSweep.Settled(previous,b));
        if(!fromFile&&!manual&&!example&&!hold)iceSweep.Track(run,b,Environment.TickCount64,stable);
        else iceSweep.Reset();
        if(iceSweep.Length>1)msg="扫图中 · 已对齐 "+iceSweep.Length+" 帧，到边缘请稍停";
        bool confirmed=manual||stable;
        autoPrev=fromFile?"":id;
        var oldMark=iceMark;string? oldSignal=iceMark?.Signal;int? oldSpot=iceMark?.Suggestion;
        ObserveIceHUD(read,confirmed,fromFile);
        if(confirmed&&!fromFile)TrackVariantStage(read);
        if(!confirmed&&id!="")msg="等待下一帧复核 · "+msg;
        if(confirmed&&b!=null&&b.Valid()){
            msg=CommitIceMap(read,b,msg,manual,fromFile,stable,hold,noticeChanged);
        }else if(confirmed&&read.Match is Stage st){
            if(run.StageId!=st.id)UseStage(st,true);
            selectedStage=st;AcceptStageNote(st,read);lastEvent="";
            if(manual){query=st.name;kind="";Nav(1);}
            else if(currentPage==0&&iceTab is 0 or 6&&!previewHud&&oldStage!=st.id)Nav(0);
        }else if(confirmed&&read.Event!=""){
            iceEvent=read.Event;sceneKey="事件 · "+iceEvent;
            if(iceEvent!=lastEvent)Change(r=>r.Log(sceneKey),false);
            lastEvent=iceEvent;
            if(manual){iceTab=2;Nav(0);}
        }else if(manual&&read.Ambiguous){
            var first=Catalog.Stages.FirstOrDefault(s=>read.Words.Any(w=>w.text.Trim()==s.name));
            if(first!=null){query=first.name;kind="";selectedStage=first;Nav(1);}
        }else if(manual&&roster){
            msg=coachNote;iceTab=6;Nav(0);
        }else if(manual&&PreviewFamily(read)){msg="核对藏品品级 · 未记入背包";}
        else if(manual&&iceTab==6&&currentPage==0&&read.Goods.Length==0){Nav(0);}
        else if(manual&&read.Goods.Length>0){itemQuery=itemType="";bagPending="catalog";Nav(2);}
        if(confirmed&&IceScouting.Visible(read,b) is {} cue)msg+="   ·   勘察 "+cue.name+"  "+cue.Label;
        if(!manual&&noticeChanged&&b==null&&currentPage==0&&iceTab==0&&!previewHud)Nav(0);
        hudMessage=msg;Say(msg);
        if(floating&&mode==""&&(oldMark!=iceMark||oldSignal!=iceMark?.Signal||oldSpot!=iceMark?.Suggestion||prior!=(live?.Signature()??"")||oldStage!=ShownStage()?.id))RefreshHud();
    }
}
