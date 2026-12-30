namespace Tide;

// Two moving views can confirm visible roads before a player stops scrolling.
// Never promote their counters, cursor, predicted cells or prices.
internal static class GardenSlide {
    internal const string Source="滑动回看";
    internal static bool Strip(Board b)=>Catalog.Sui&&b.source==Source&&!b.observed&&!b.auto&&b.floor is >=1 and <=8&&
        !b.rewrite&&b.inferred.Count==0&&b.atlas==null&&b.Garden is {Notice:false,Life:null,Hope:null,Prices.Length:0,Paid.Length:0}&&
        b.resources is {Count:0}&&b.gold==null&&b.savedGold==null&&b.meters==null&&b.Valid()&&
        b.nodes.All(n=>!n.current&&!n.manual)&&b.nodes.Count>=4&&b.edges.Count>=3;
    internal static Board? Confirm(Board? a,Board b,long gap){
        if(!Catalog.Sui||a==null||gap is <=0 or >1200||b.floor>8||
           a.source!="窗口识别"||b.source!="窗口识别"||!a.auto||!b.auto||
           !AtlasUnion.Accept(a)||!AtlasUnion.Accept(b)||!AtlasUnion.Compatible(a,b)||
           a.nodes.Count!=b.nodes.Count||a.edges.Count!=b.edges.Count||
           b.nodes.Count<4||b.edges.Count<3||a.atlas!=null||b.atlas!=null)return null;
        var pos=a.nodes.Select((p,i)=>(p,i)).ToDictionary(t=>(t.p.col,t.p.row),t=>t.i);
        var strip=new Board{ok=true,source=Source,template="sui",time=b.time,floor=b.floor,
            Garden=new GardenMap{Mode=b.Garden!.Mode,DeskFit=b.Garden.DeskFit,HudFit=b.Garden.HudFit||a.Garden!.HudFit}};
        double? shift=null;
        var indices=new List<int>();
        foreach(var p in b.nodes){
            if(!pos.TryGetValue((p.col,p.row),out int i))return null;
            indices.Add(i);
            var q=a.nodes[i];double dx=p.x-q.x;
            shift??=dx;
            if(Math.Abs(dx-shift.Value)>.012||Math.Abs(p.y-q.y)>.012||
               q.current!=p.current||p.type!=q.type&&p.type!="未知"&&q.type!="未知")return null;
            strip.nodes.Add(new Spot{col=p.col,row=p.row,x=p.x,y=p.y,type=p.type==q.type?p.type:"未知"});
        }
        var known=strip.nodes.Where(n=>n.type!="未知").ToArray();
        if(Math.Abs(shift??0) is <.013 or >.22||known.Length<3||
            known.Select(p=>p.type).Distinct().Count()<2||known.Select(p=>p.col).Distinct().Count()<2)return null;
        foreach(var e in b.edges){
            if(!GardenMap.Has(a.edges,indices[e[0]],indices[e[1]]))return null;
            strip.edges.Add(new[]{e[0],e[1]});
        }
        return Strip(strip)?strip:null;
    }
    internal static bool Adds(Run r,Board b){
        var frames=RecallMaps.Frames(r);
        if(frames.Length==0)return true;
        var last=frames[^1].Map;
        if(!AtlasUnion.Accept(last)||!AtlasUnion.Compatible(last,b))return true;
        var union=new AtlasUnion(last);union.Import(last);
        var before=union.Draw().Map;
        if(!union.Include(b))return false;
        var after=union.Draw().Map;
        return after.nodes.Count>before.nodes.Count||after.edges.Count>before.edges.Count;
    }
}
