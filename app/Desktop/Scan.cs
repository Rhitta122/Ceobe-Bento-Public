namespace Tide;
public record Reading(Board? Map,Stage? Match,bool Ambiguous,string Message,Box[] Words,Item[] Goods,int Floor,int Width=0,int Height=0){
#if TIDE_STUDY_PREVIEW
    internal Box[] Anchors {get;init;}=Array.Empty<Box>();
#endif
    [System.Text.Json.Serialization.JsonIgnore] public BitmapSource? Frame {get;init;}
    internal Bento.Kitchen.IconCandidate? Hovered {get;init;}
    internal long IconTime {get;init;}
    public string Event {get;init;}="";
    public string Prompt {get;init;}="";
    internal IceScouting.Cue? ScoutPanel{get;init;}
    internal IceTempo Tempo{get;init;}
    internal Board? Glimpse{get;init;}
    internal HeldSheet? Held {get;init;}
    internal Stall? Shop {get;init;}
    internal int OrbitSpot{get;init;}
    internal CommandForecast.Meter? CommandMeter {get;init;}
    internal Box[] BattleBoxes{get;init;}=Array.Empty<Box>();
    internal Box[] BattleProof{get;init;}=Array.Empty<Box>();
    internal RosterReader.Result? RosterCandidates {get;init;}
}
public static class Scanner {
    public static string Runtime=Path.Combine(Catalog.Base,"runtime","python.exe");
    public static async Task<Reading> ReadAsync(BitmapSource image,int hint,bool force){
        // A translucent inventory must win over the map behind it. Share one OCR pass.
        Box[] words=Array.Empty<Box>();string warning="";
        try{words=await LocalVision.Read(image);}catch{warning="中文 OCR 未能启动，可手动选关。";}
        if(words.Length>0){
            var panel=await HeldReader.Read(image,words).ConfigureAwait(false);
            if(panel!=null)return new Reading(null,null,false,panel.Summary+" · 请核对后补入藏品",words,panel.Items,0,image.PixelWidth,image.PixelHeight){Held=panel};
            var shop=await StallReader.Read(image,words).ConfigureAwait(false);
            if(shop!=null)return new Reading(null,null,false,shop.Summary,words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){Shop=shop};
        }
        if(Catalog.Sarkaz||Catalog.Sui)return await StoryVision.Detect(image,words,hint,force,warning,false);
        if(Catalog.Sami){
            Box[] original=words;
            Box[] extra=Array.Empty<Box>();
            try{extra=await SamiVision.Extra(image);words=extra.Concat(words).Distinct().ToArray();}catch{warning+="辅助识别暂不可用。";}
            var result=IceReading.Detect(image,words,warning,extra,icons:true);
            if(result.Map!=null){
                try{result=result with{ScoutPanel=await IceScouting.Detail(image,original)};}
                catch(Exception ex)when(ex is not OutOfMemoryException){/* No direct panel evidence. Keep manual lookup. */}
            }
#if TIDE_STUDY_PREVIEW
            result=result with{Anchors=extra};
#endif
            if(result.Map==null&&result.Match==null&&result.Event==""){
                try{result=result with{RosterCandidates=await RosterReader.ReadFrame(image,words,force)};}
                catch(Exception e)when(e is not OutOfMemoryException){/* The regular OCR result remains usable. */}
            }
            return result;
        }
        var flat=string.Join(" ",words.Select(w=>w.text));
        int floor=Array.FindIndex(Catalog.Names,1,n=>flat.Contains(n));
        var items=RelicBridge.Names(words.Select(w=>w.text));
        var stage=Catalog.Match(words,out bool ambiguous);
        int mapWords=words.Count(k=>Catalog.Types.Any(t=>k.text.Contains(t))||k.text.Contains("知的"));
        bool likely=mapWords>=3;
        string msg=ambiguous?"读到同名关卡，需选择具体变体":stage!=null?"已识别 "+stage.Label:items.Length>0?$"发现 {items.Length} 个物品名称，请在背包确认":"未读到明确的关名或全图";
        Board? board=null,glimpse=null;
        // Small widescreen replays can lose every caption but one. Allow a
        // zoom fragment check, never a new automatic route from this cue.
        bool viewOnly=!force&&mapWords==1&&floor>0&&image.PixelHeight is >=400 and <480&&
            flat.Contains("收藏品")&&flat.Contains("编队")&&!ambiguous&&stage==null&&items.Length==0;
        // A small embedded game can lose every node caption. Allow only
        // the read-only inset detector on this weaker entry condition.
        bool insetOnly=!force&&!likely&&mapWords<2&&!viewOnly&&words.Length>=4&&image.PixelHeight>=395&&
            (floor is >=1 and <=5||flat.Contains("收藏品")&&
             words.Any(z=>z.y<image.PixelHeight*.09&&z.x>image.PixelWidth*.25&&z.x<image.PixelWidth*.66&&z.text.Length>=2));
        bool detailOnly=!force&&(ambiguous||stage!=null)&&floor is >=1 and <=5&&mapWords<2;
        if(likely||mapWords==2||force||words.Length==0||viewOnly||insetOnly||detailOnly){
            try{
                var map=await BlackFrames.Read(image,words,hint);
                bool readOnlyGrid=map is {source:"局部回看",template:"zoom-grid",ok:false,auto:false};
                if(!force&&map is {source:"局部回看",ok:false,auto:false}&&
                    (readOnlyGrid||!insetOnly&&!ambiguous&&stage==null)){
                    map.ok=true;
                    if(AtlasUnion.Accept(map)){glimpse=map;if(!ambiguous&&stage==null)msg=map.message;}
                }else if(!viewOnly&&!insetOnly&&!detailOnly&&map.Valid()&&(force||map.auto&&mapWords!=2)){
                    var gold=words.Where(z=>(z.x+z.w/2)*1280/image.PixelWidth is >=1136 and <1248 && (z.y+z.h/2)*720/image.PixelHeight is >=15 and <=53 && z.h*720/image.PixelHeight is >12 and <38 && z.text.All(char.IsDigit)).ToArray();
                    if(gold.Length==1&&int.TryParse(gold[0].text,out int n)&&n is >=0 and <=9999)
                        map.gold=MapMeters.For(map)?.VerifiedGold(n);
                    if(MapMeters.For(map)!=null)map.message+=" · 余额可在本局参谋核对";
                    board=map;msg=map.message;floor=map.floor;stage=null;ambiguous=false;
                }else if(!insetOnly&&mapWords!=2&&!ambiguous&&stage==null&&items.Length==0&&!string.IsNullOrWhiteSpace(map.message))
                    msg=map.ok?"地图置信不足，暂不记入本局":map.message;
            }catch(Exception e) {if(stage==null)msg=e.Message;}
        }
        var answer=new Reading(board,stage,ambiguous,warning+msg,words,items,Math.Max(0,floor),image.PixelWidth,image.PixelHeight);
        if(glimpse!=null)return answer with{Glimpse=glimpse};
        if(board==null&&stage==null&&!ambiguous){
            try{
                var hit=await RosterReader.ReadFrame(image,words,force);
                answer=answer with{RosterCandidates=hit};
                if(hit.Names.Length>0&&(hit.Eligible||hit.Source=="招募列表"))
                    answer=answer with{Message=hit.Source+" · "+hit.Names.Length+" 名候选，请到本局参谋核对。"};
            }catch(Exception ex)when(ex is not OutOfMemoryException){/* a name read is optional */}
        }
        return answer;
    }
}
public static class WindowsList {
    public record Target(IntPtr Handle,uint Pid,string Title);
    [StructLayout(LayoutKind.Sequential)]public struct R{public int x,y,r,b;}
    [StructLayout(LayoutKind.Sequential)]public struct Pt{public int x,y;}
    delegate bool Visit(IntPtr h,IntPtr l);
    [DllImport("user32.dll")]static extern bool EnumWindows(Visit visit,IntPtr l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder text,int length);
    [DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")]public static extern bool GetClientRect(IntPtr h,out R r);
    [DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);
    [DllImport("user32.dll")]public static extern bool ClientToScreen(IntPtr h,ref Pt p);
    [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]public static extern IntPtr SetStyle(IntPtr h,int idx,IntPtr style);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]public static extern IntPtr GetStyle(IntPtr h,int idx);
    [DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr insert,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")]public static extern uint GetDpiForWindow(IntPtr h);
    public static List<Target> All(){
        var result=new List<Target>();
        EnumWindows((h,l)=>{
            if(IsWindowVisible(h)&&GetClientRect(h,out var r)&&r.r>=360&&r.b>=180){
                GetWindowThreadProcessId(h,out uint pid);
                if(pid==Environment.ProcessId)return true;
                var title=new StringBuilder(300);
                if(GetWindowText(h,title,title.Capacity)>0&&title.ToString()!="Program Manager")result.Add(new Target(h,pid,title.ToString()));
            }return true;
        },IntPtr.Zero);return result;
    }
    public static bool Alive(Target t)=>GetWindowThreadProcessId(t.Handle,out var pid)!=0&&t.Pid==pid&&IsWindowVisible(t.Handle);
    public static bool Official(Target t){
        if(t.Title.Trim() is not ("明日方舟" or "Arknights"))return false;
        try{using var p=Process.GetProcessById((int)t.Pid);return p.ProcessName.Contains("arknights",StringComparison.OrdinalIgnoreCase);}
        catch{return false;}
    }
    public static Target? Auto()=>All().FirstOrDefault(Official);
}
