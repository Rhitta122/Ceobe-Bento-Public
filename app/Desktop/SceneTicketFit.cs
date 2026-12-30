namespace Tide;
internal static partial class RosterReader {
    internal sealed record TicketSample(byte[] Pixels,List<(int x,int y,int width)> Bars);
    internal static async Task<Result> ReadFittedTicket(BitmapSource image,Box[] words,Result original){
        var sample=PrepareTicket(image,words,original);
        return sample==null?original:await ExpandTicket(sample,original).ConfigureAwait(false);
    }
    // Both readers use the identical pixel test and current-frame evidence.
    internal static TicketSample? PrepareTicket(BitmapSource image,Box[] words,Result original){
        if(original.Source!="招募列表"||original.Eligible||original.Names.Length>=8||
           image.PixelWidth<800||image.PixelHeight<430||
           Math.Abs(image.PixelWidth/(double)image.PixelHeight-16d/9)>.055)return null;
        bool button=words.Any(t=>t.x>image.PixelWidth*.73&&t.y>image.PixelHeight*.84&&
            t.text.Replace(" ","").Contains("确认招募"));
        if(!button||words.Any(t=>t.text.Contains("留存")||t.text.Contains("收下")||t.text.Contains("直接离开")))return null;
        const int W=1600,H=900;
        var view=new TransformedBitmap(image,new ScaleTransform(W/(double)image.PixelWidth,H/(double)image.PixelHeight));
        var gray=new FormatConvertedBitmap(view,PixelFormats.Gray8,null,0);
        var g=new byte[W*H];gray.CopyPixels(g,W,0);
        var fit=TicketGrid(g);
        if(fit is not {} anchors)return null;
        // Normalize only observed name strips. Titles, operator details, roster
        // state and selected card evidence remain on the unmodified frame.
        const int stride=180;
        var samples=new byte[8*32*stride];var bars=new List<(int x,int y,int width)>();
        for(int i=0;i<anchors.corners.Length;i++){
            var (x,y)=anchors.corners[i];double z=anchors.scale;
            double x0=x-163*z,y0=y-29*z;
            for(int dy=0;dy<24;dy++)for(int dx=0;dx<150;dx++){
                double a=x0+dx*z,b=y0+dy*z;
                int k=(int)b*W+(int)a;
                double fx=a-(int)a,fy=b-(int)b;
                samples[(i*32+dy+4)*stride+dx+4]=(byte)Math.Round(
                    (1-fy)*(g[k]*(1-fx)+g[k+1]*fx)+fy*(g[k+W]*(1-fx)+g[k+W+1]*fx));
            }
            bars.Add((4,i*32+4,InkSpan(samples,stride,4,i*32+4,150)));
        }
        return new(samples,bars);
    }
    internal static async Task<Result> ExpandTicket(TicketSample sample,Result original){
        var hits=await TicketWords(sample.Pixels,180,sample.Bars,null).ConfigureAwait(false);
        if(hits.Length<3||hits.Length<=original.Names.Length||original.Names.Except(hits).Any()||
           SquadLabels.Independent(hits).Length!=hits.Length)return original;
        return original with{Names=hits};
    }
    // Lower right corners follow a repeated horizontal pitch close to 2.73
    // times the vertical pitch. Ignore partial columns and regular sized cards.
    internal static ((int x,int y)[] corners,double scale)? TicketGrid(byte[] plane) {
        const int w=1600;
        if(plane.Length!=w*900)return null;
        var points=new List<(int x,int y)>();
        for(int y=133;y<=788;y++){
            int streak=0;
            for(int x=433;x<1578;x++){
                int i=y*w+x;
                if(plane[i]<103&&plane[i+13*w]>135){streak++;continue;}
                if(streak>=111&&x>580&&plane[i-17*w-19]<106&&
                    plane[i-17*w+11]>140&&plane[i-39*w+9]>135&&plane[i-35*w-25]<115){
                    int idx=points.Count-1;
                    while(idx>=0&&(Math.Abs(x-points[idx].x)>12||y-points[idx].y>10))idx--;
                    if(idx<0)points.Add((x,y));else points[idx]=(Math.Max(points[idx].x,x),y);
                    if(points.Count>40)return null;
                }
                streak=0;
            }
        }
        var columns=points.Where(p=>points.Count(q=>Math.Abs(p.x-q.x)<=6)>=3).ToArray();
        var pairs=(from a in columns from b in columns
            where Math.Abs(a.y-b.y)<=4&&b.x-a.x is >=354 and <=451
            orderby a.y select (a,b)).ToArray();
        if(pairs.Length is <3 or >4)return null;
        double span=(pairs[^1].a.y+pairs[^1].b.y-pairs[0].a.y-pairs[0].b.y)/2d;
        int steps=(int)Math.Round(span/150);
        if(steps is <2 or >3)return null;
        double dy=span/steps;
        double dx=pairs.Average(t=>t.b.x-t.a.x);
        if(dy is <131 or >164.5||Math.Abs(dx/dy-2.73)>.06)return null;
        var pieces=new List<(int x,int y)>();
        foreach(var first in new[]{pairs[0].a,pairs[0].b}){
            var matched=points.Where(p=>Math.Abs(p.x-first.x)<=6&&
                Math.Abs(p.y-first.y-Math.Round((p.y-first.y)/dy)*dy)<=4).OrderBy(p=>p.y).ToArray();
            if(matched.Length is <3 or >4||matched[^1].y-matched[0].y>3*dy+4)return null;
            for(int i=1;i<matched.Length;i++)if(matched[i].y-matched[i-1].y<dy-4)return null;
            pieces.AddRange(matched);
        }
        if(pieces.Count<7||pairs.Any(t=>!pieces.Contains(t.a)||!pieces.Contains(t.b)))return null;
        return (pieces.ToArray(),(dy/171+dx/467)/2);
    }
}
