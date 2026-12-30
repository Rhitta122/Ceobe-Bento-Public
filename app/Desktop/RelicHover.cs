using WL=Tide.WindowsList;
using Bento.Kitchen;
using Bento.Strategy;
namespace Tide;

internal static class CatalogIcons
{
    static IconLibrary Load(int t){
        var folder=Folder(t);
        return IconLibrary.Empty.Add(RelicBridge.All.Where(k=>k.Theme==t&&GradeMap.Root(k.Id)==k.Id).Select(k=>(k.Id,Path.Combine(folder,k.Id+".png")))).Guard(RelicBridge.All.Where(k=>k.Theme==t));
    }
    internal static string Folder(int t)=>Path.Combine(Catalog.Base,"data",t switch{3=>"sami",4=>"sarkaz",5=>"sui",6=>"",_=>throw new ArgumentOutOfRangeException(nameof(t))},"icons");
    static readonly Lazy<IconLibrary>[] libraries=Enumerable.Range(3,4).Select(t=>new Lazy<IconLibrary>(()=>Load(t))).ToArray();
    internal static IconLibrary Read(int t)=>t is >=3 and <=6?libraries[t-3].Value:IconLibrary.Empty;
}
public sealed partial class Shell
{
    IconCandidate? lastImage;
    long lastImageTime,nextIconFollowup;
    internal int HoverCadence(long now,bool retry,int ordinary){
        // Only speed up the first independent repeat on a stable icon. An
        // unrecognised game screen must not cause a permanent fast OCR loop.
        if(!retry||lastImage==null||now<nextIconFollowup)return ordinary;
        nextIconFollowup=now+4600;return Math.Min(ordinary,460);
    }
    HoverPlace? MouseRegion(WL.Target t){
        if(run.Done||example||testing||!GameInput(t)||WL.GetForegroundWindow()!=t.Handle)return null;
        var pt=new WL.Pt();
        if(!WL.GetClientRect(t.Handle,out var r)||!WL.ClientToScreen(t.Handle,ref pt)||r.r<320||r.b<180||
            !GetCursorPos(out var mouse))return null;
        if(emulator is {} trim){
            try{var a=trim.Rect(r.r,r.b);pt.x+=a.X;pt.y+=a.Y;r.r=a.Width;r.b=a.Height;}
            catch(InvalidDataException){return null;}
        }
        var p=new HoverPlace((mouse.x-pt.x)/(double)r.r,(mouse.y-pt.y)/(double)r.b);
        return p.Valid?p:null;
    }
    internal Reading MergeIcon(Reading read,IconCandidate? source,long now)
    {
        var previous=lastImage;long when=lastImageTime;
        lastImage=null;
        if(read.BlockItemHover||read.PartsAlert||read.MovementObscured||read.MovementPanel||read.RosterCandidates?.Opening!=null||read.Held!=null||read.Shop!=null||source==null||read.Map!=null||read.Match!=null||read.Ambiguous||read.Event!=""||now<=when&&previous!=null)return read;
        var known=Catalog.Items.FirstOrDefault(i=>i.id==source.Id);
        if(known==null||GradeMap.Root(source.Id)!=source.Id||read.Goods.Any(x=>GradeMap.Root(x.id)==source.Id))return read;
        if(read.Words.Any(b=>Math.Abs((b.x+b.w*.5)/Math.Max(read.Width,1)-source.Position.U)<.045&&
           Math.Abs((b.y+b.h*.5)/Math.Max(read.Height,1)-source.Position.V)<.048))return read;
        lastImage=source;lastImageTime=now;
        if(source.Id!=previous?.Id||!source.Position.Near(previous.Position)||now-when>6500)return read;
        if(GradeMap.Shared(source.Id))return read with {Hovered=source,IconTime=now,
            Message="悬停图标 · "+RelicNames.Series(known.name)+" 系列，品级待核，未记入背包"};
        return read with {Goods=read.Goods.Append(known).ToArray(),Hovered=source,IconTime=now,
            Message="悬停图标候选 · "+known.name+"，请核对，未记入背包"};
    }
}
