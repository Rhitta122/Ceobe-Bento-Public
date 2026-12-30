using WL=Tide.WindowsList;
namespace Tide;

// Reuse boxes the selected reader already obtained. This feature never adds
// another capture, reads game memory or writes a foreign map to a journal.
internal sealed class ExpeditionFollow
{
    internal readonly record struct Marker(string Topic,string Region);
    static readonly (string id,string[] areas,string[] signs)[] sets={
        ("sami",Catalog.IceAreas,Catalog.IceNodes),("sarkaz",SarkazData.Areas,SarkazData.Names),
        ("blackflow",Catalog.BlackNames,Catalog.BlackTypes),("sui",GardenData.Areas,GardenData.Nodes)
    };
    static readonly string[] own={"切换主题","导入截图","读取窗口","选择窗口","独立演示","预览浮栏","潮迹",Shell.AppName,"返回本局地图","抓位榜","按本局补缺","校对连线","锁定校对","设置与隐私"};
    internal static Marker? Detect(Reading r){
        int w=r.Width,h=r.Height;
        if(w<640||h<360||r.Words.Length<3||r.Match!=null||r.Event!=""||r.Prompt!=""||r.Ambiguous)return null;
        var words=r.Words.Where(t=>t.w>0&&t.h>0&&t.x>=0&&t.y>=0&&t.x+t.w<=w+1&&t.y+t.h<=h+1)
            .Select(t=>(text:t.text.Replace(" ","").Trim(),x:(t.x+t.w*.5)/w,y:(t.y+t.h*.5)/h,sz:t.h/h)).ToArray();
        if(words.Any(t=>own.Any(t.text.Contains)))return null;
        var headers=words.Where(t=>t.x is >.26 and <.77&&t.y<.15&&t.sz is >.011 and <.085).Select(t=>t.text).ToHashSet();
        var signs=sets.SelectMany(s=>s.areas.Skip(1).Where(headers.Contains).Select(a=>new Marker(s.id,a))).ToArray();
        if(signs.Length!=1)return null;
        var candidate=signs[0];
        var names=sets.Single(s=>s.id==candidate.Topic).signs;
        var cells=words.Where(t=>t.y is >.16 and <.94&&t.sz is >.009 and <.075&&t.text.Length>=2&&
            t.text!="未知"&&names.Contains(t.text)).ToArray();
        if(cells.Length<2||cells.Max(t=>t.x)-cells.Min(t=>t.x)<.095)return null;
        var markers=sets.Where(s=>cells.Any(c=>s.signs.Contains(c.text)&&sets.Count(v=>v.signs.Contains(c.text))==1)).ToArray();
        bool foreign=sets.Any(s=>s.id!=candidate.Topic&&words.Any(t=>t.y>.16&&t.y<.94&&t.text!="未知"&&
            s.signs.Contains(t.text)&&sets.Count(v=>v.signs.Contains(t.text))==1));
        bool hud=headers.Contains("指挥等级")||words.Any(t=>t.y<.14&&t.text is "目标生命值" or "指挥等级");
        if(foreign||markers.Length!=1&&!(hud&&cells.Select(t=>t.text).Distinct().Count()>=3))return null;
        return candidate;
    }
    // A newly entered area can show the map before the player has selected a
    // starting node. Never infer a location from that state. Require independent
    // UI evidence in addition to a complete live grid for the theme alone.
    internal static Marker? StoryIdentity(Reading r,Board grid){
        if(r.Width<640||r.Height<360||r.Ambiguous||r.Event!=""||r.Match!=null||r.Prompt!=""||
           grid is not {ok:true,auto:true,template:"sarkaz",floor:>0,MindMap:{Meter.Complete:true,Prompt:""}}||
           grid.floor>=SarkazData.Areas.Length||grid.nodes.Count<3||grid.edges.Count<2||!grid.Valid())return null;
        var region=SarkazData.Areas[grid.floor];
        var words=r.Words.Where(t=>t.w>0&&t.h>0&&t.x>=0&&t.y>=0&&t.x+t.w<=r.Width+1&&t.y+t.h<=r.Height+1)
            .Select(t=>(text:t.text.Replace(" ","").Trim(),x:(t.x+t.w*.5)/r.Width,y:(t.y+t.h*.5)/r.Height,sz:t.h/r.Height)).ToArray();
        if(words.Any(t=>own.Any(t.text.Contains)))return null;
        // Windows OCR can read the Ω glyph leading 诡谲断章 as a zero.
        static string Title(string t)=>t is "Ω诡谲断章" or "0诡谲断章"?"诡谲断章":t;
        var areas=words.Where(t=>t.x is >.26 and <.77&&t.y<.15&&t.sz is >.011 and <.085)
            .Select(t=>Title(t.text)).Where(t=>sets.Any(s=>s.areas.Skip(1).Contains(t))).Distinct().ToArray();
        if(areas.Any(x=>x!=region))return null;
        if(grid.Here==null){
            if(areas.Length!=1||!grid.MindMap.Captured||grid.MindMap.Selected>=0||grid.inferred.Count!=0)return null;
            bool Footer(string text)=>words.Any(t=>t.text==text&&t.x is >.24 and <.78&&t.y is >.86 and <.995&&t.sz is >.009 and <.060);
            if(!Footer("思绪")||!Footer("思维负荷"))return null;
            if(!grid.edges.Any(e=>Math.Abs(grid.nodes[e[0]].x-grid.nodes[e[1]].x)>.095))return null;
        }
        return new Marker("sarkaz",region);
    }
    internal static async Task<Marker?> Probe(BitmapSource frame,Reading read,string current){
        var plain=Detect(read);
        if(plain!=null)return plain;
        if(read.Glimpse!=null||read.Map!=null||read.Match!=null||read.Prompt!=""||read.Event!=""||read.Ambiguous||
            read.Words.Any(t=>own.Any(t.text.Contains)))return null;
        // Both recognizers work on this same immutable screenshot. Additional
        // clues within one image can never count as the second observation.
        try{
            if(current!="sami"){
                var caps=await SamiVision.Extra(frame).ConfigureAwait(false);
                if(caps.Length!=0){
                    var joined=read with{Words=read.Words.Concat(caps).Distinct().ToArray()};
                    var result=Detect(joined);
                    if(result?.Topic=="sami")return result;
                    if(caps.Any(q=>Catalog.IceAreas.Skip(1).Contains(q.text)))return null;
                }
            }
            if(current!="sui"&&File.Exists(Scanner.Runtime)){
                var top=read.Words.Where(t=>t.y<frame.PixelHeight*.15).Select(t=>t.text.Trim()).ToHashSet();
                var matches=GardenData.Areas.Skip(1).Where(top.Contains).ToArray();
                if(matches.Length>0){
                    if(matches.Length!=1||sets.Where(v=>v.id!="sui").Any(v=>v.areas.Skip(1).Any(top.Contains)))return null;
                    var sui=await StoryVision.ParseLive(frame,true).ConfigureAwait(false);
                    if(sui is {template:"sui",auto:true,Garden:not null}&&sui.Valid()&&GardenData.Area(sui.floor)==matches[0]
                       &&sui.nodes.Count>=3&&sui.edges.Count>=2)return new Marker("sui",matches[0]);
                    return null;
                }
            }
            if(current!="sarkaz"&&File.Exists(Scanner.Runtime)){
                // Skip recognisable combat, roster and menu views. The map
                // reader verifies its own header, HUD, marker, meter and edges.
                if(read.RosterCandidates?.Eligible==true||read.Words.Any(t=>t.text.Trim() is "代理指挥" or "行动开始" or "剩余可放置干员"))return null;
                var points=read.Words.Where(t=>t.y<frame.PixelHeight*.15).Select(t=>t.text.Trim()).ToHashSet();
                if(Catalog.IceAreas.Skip(1).Any(points.Contains)||Catalog.BlackNames.Skip(1).Any(points.Contains))return null;
                var grid=await StoryVision.ParseLive(frame).ConfigureAwait(false);
                return StoryIdentity(read,grid);
            }
        }catch(Exception e)when(e is not OutOfMemoryException){/* Optional clues may be unavailable. */}
        return null;
    }
    Marker? previous;
    long first;
    internal void Reset(){previous=null;first=0;}
    internal bool Push(Marker? f,long now){
        if(f==null){Reset();return false;}
        if(previous!=f||now<first||now-first>10000){previous=f;first=now;return false;}
        if(now-first<500)return false;
        Reset();return true;
    }
}

public sealed partial class Shell
{
    readonly ExpeditionFollow followGate=new();
    static string FollowFile=>Path.Combine(UpdateSlots.Home,"跟随游戏地图.txt");
    bool followGame,following;
    long holdFollow;
    internal bool Following=>following;
    bool FollowEnabled(){
        if(example||testing)return false;
        try{return File.Exists(FollowFile)&&File.ReadAllText(FollowFile).Trim()=="1";}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){return false;}
    }
    void FollowToggle(){
        if(testing||example)return;
        try{File.WriteAllText(FollowFile,followGame?"0":"1");}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){Say("联动设置无法保存，请检查程序目录。");return;}
        followGame=!followGame;followGate.Reset();holdFollow=0;Nav(5);
    }
    internal void ContinueGame(Shell old,bool automatic){
        if(!automatic){
            if(old.emulator!=null&&old.target is {} attached&&WL.Alive(attached)){Bind(attached);emulator=old.emulator;}
            holdFollow=Environment.TickCount64+30000;return;
        }
        ShowActivated=false;RevealOnConnect=old.floating||old.pendingHud;
        if(old.target is {} game&&WL.Alive(game)&&old.GameInput(game)){Bind(game);emulator=old.emulator;}
        Say("地图已确认，已跟随游戏切换至"+Skin.Name+"。");
    }
    bool FollowReading(ExpeditionFollow.Marker? found,WL.Target game,bool manual){
        if(!followGame||testing||example||manual||!autoScan||!focused||!GameInput(game)){
            followGate.Reset();return false;
        }
        if(found==null||found.Value.Topic==Skin.Id){
            followGate.Reset();return false;
        }
        // Discard these foreign frames. Once the new shell is ready it must
        // acquire and verify the next map in its own recognition pipeline.
        live=null;reading=null;autoPrev="";iceProbe.Clear();ResetEndingHit();
        long now=Environment.TickCount64;
        var skin=ExpeditionSkin.For(found.Value.Topic);
        if(ThemeLoading||now<holdFollow||previewHud||mode!=""||storyTrial!=null||storyEditing||storyHold||
           memoDrafts.Count!=0||(!OnHome&&currentPage!=0)||!IsEnabled||WL.GetForegroundWindow()!=game.Handle){
            followGate.Reset();Say("疑似"+skin.Name+"地图。当前操作已保留，可手动切换。");return true;
        }
        if(!followGate.Push(found,now)){
            Say("疑似"+skin.Name+"地图 · 等下一帧确认");if(floating)RefreshHud();return true;
        }
        ThemeRequest=skin.Id;following=true;
        try{ChangeTheme?.Invoke();}
        catch(Exception ex)when(ex is not OutOfMemoryException){
            holdFollow=now+30000;Say("切换未完成，保留当前主题。请手动检查"+skin.Name+"档案。");
        }finally{following=false;}
        return true;
    }
}
