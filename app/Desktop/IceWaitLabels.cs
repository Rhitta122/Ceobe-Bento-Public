using System.Globalization;
namespace Tide;

// Label the first upcoming visit to each visible tile. The full list remains
// available for cycling and for waits with a fragment-relative end condition.
internal static class IceWaitLabels {
    internal record Tag(IceMotion.Stop Stop,int Number,string Text,Point Site,Rect Box);
    internal static Tag[] Layout(IceMotion clock,double cell,Rect bounds,Func<Point,Point> screen,IEnumerable<Point> reserve){
        if(clock.End||clock.Foe.Immobile||bounds.Width<58||bounds.Height<40||cell<12)return Array.Empty<Tag>();
        var visits=clock.Ahead(3).Where(p=>!p.hidden&&!p.absolute).DistinctBy(p=>p.Cell).ToArray();
        if(visits.Length==0)return Array.Empty<Tag>();
        var boxes=new List<Tag>(3);
        var protectedCells=reserve.Select(p=>new Rect(p.X-cell*.37,p.Y-cell*.37,cell*.74,cell*.74)).ToList();
        foreach(var q in visits){
            var xy=screen(q.Center);
            protectedCells.Add(new Rect(xy.X-5,xy.Y-5,10,10));
        }
        foreach(var q in visits){
            int number=clock.Stops.IndexOf(q)+1;
            var pt=screen(q.Center);
            string text=number.ToString("00",CultureInfo.InvariantCulture)+" · "+q.seconds.ToString("0.###",CultureInfo.InvariantCulture)+"s";
            double w=Math.Ceiling(text.Length*5.65+5),h=17;
            var dx=w/2+Math.Max(8,cell*.37+2.5);var dy=h/2+Math.Max(8,cell*.37+2.5);
            var slots=new (double x,double y)[]{
                (0,-dy),(dx,-cell*.32),(-dx,-cell*.32),(0,dy),(dx,cell*.32),(-dx,cell*.32),
                (dx,-dy),(-dx,-dy),(dx,dy),(-dx,dy),(dx,0),(-dx,0)};
            foreach(var slot in slots){
                var r=new Rect(Math.Round(pt.X+slot.x-w/2),Math.Round(pt.Y+slot.y-h/2),w,h);
                var pad=Rect.Inflate(r,1,1);
                if(!bounds.Contains(r)||protectedCells.Any(p=>p.IntersectsWith(pad)))continue;
                boxes.Add(new(q,number,text,pt,r));protectedCells.Add(pad);break;
            }
        }
        return boxes.ToArray();
    }
}
