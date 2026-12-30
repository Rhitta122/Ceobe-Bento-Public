namespace Tide;

/// <summary>Verifies visible links between the endpoints actually read from a Sami map.
/// Coordinates are in the same 1280 x 720 space as SamiVision.</summary>
public static class SamiLinks {
    const int W=1280,H=720;
    public static bool IsVertical(Board b,int[] e)=>Math.Abs(b.nodes[e[0]].x-b.nodes[e[1]].x)<.07;
    public static string Report(Board b){
        int v=b.edges.Count(e=>IsVertical(b,e));
        return b.edges.Count==0?"未确认连线":$"横向 {b.edges.Count-v}  ·  纵向 {v}";
    }
    public static string Neighbors(Board b,int i){
        if(i<0||i>=b.nodes.Count||b.edges.Count==0)return "";
        var lines=new List<string>();
        foreach(var edge in b.edges.Where(e=>e.Contains(i))){
            var s=b.nodes[i];var other=b.nodes[edge[0]==i?edge[1]:edge[0]];
            string direction=IsVertical(b,edge)?other.y<s.y?"↑ 上行":"↓ 下行":other.x<s.x?"← 来路":
                other.y<s.y-.04?"↗ 右上":other.y>s.y+.04?"↘ 右下":"→ 向右";
            lines.Add(direction+"   "+other.type);
        }
        return string.Join("\n",lines);
    }
    public static List<int[]> Detect(BitmapSource image,Board board,bool highlighted=true){
        var links=new List<int[]>();
        if(board.template!="sami"||board.nodes.Count<2||board.nodes.Count>60||
           image.PixelHeight<450||Math.Abs((double)image.PixelWidth/image.PixelHeight-W/(double)H)>.022)return links;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        if(image.PixelWidth!=W||image.PixelHeight!=H)
            image=new TransformedBitmap(image,new ScaleTransform(W/(double)image.PixelWidth,H/(double)image.PixelHeight));
        if(image.PixelWidth!=W||image.PixelHeight!=H)return links;
        var pixels=new byte[W*H*4];
        image.CopyPixels(pixels,W*4,0);
        return ReadLinks(pixels,board,highlighted);
    }
    internal static List<int[]> ReadLinks(byte[] pixels,Board board,bool highlighted,bool confluence=false){
        var links=new List<int[]>();
        var points=board.nodes.Select(n=>(x:(int)Math.Round(n.x*W),y:(int)Math.Round(n.y*H))).ToArray();
        if(!board.rewrite&&points.Any(p=>PublicRoutes.HasBanner(pixels,p.x,p.y)||IceNotice.Match(pixels,p.x,p.y)))board.rewrite=true;
        for(int i=0;i<points.Length;i++)for(int j=i+1;j<points.Length;j++){
            var a=points[i];var b=points[j];
            if(a.y<70||b.y<70||a.y>625||b.y>625||a.x<0||b.x<0||a.x>=W||b.x>=W)continue;
            int dx=Math.Abs(a.x-b.x),dy=Math.Abs(a.y-b.y);
            if(dx<=14&&dy is >=110 and <=132){
                if(Vertical(pixels,(a.x+b.x)/2,Math.Min(a.y,b.y)))
                    links.Add(a.y<b.y?new[]{i,j}:new[]{j,i});
            }else if(dx is >=420 and <=480&&dy<=260){
                int dest=a.x<b.x?j:i;
                bool boss=highlighted&&dy>50&&(board.nodes[dest].type=="险路恶敌"||
                    Catalog.Sami&&Catalog.Stages.Any(s=>s.kind=="首领"&&s.name==board.nodes[dest].type));
                var from=a.x<b.x?a:b;var into=a.x<b.x?b:a;
                if(Horizontal(pixels,from,into,highlighted,confluence&&boss)||boss&&Horizontal(pixels,from,
                    (into.x,into.y+Math.Sign(from.y-into.y)*Math.Min(17,dy/9)),true))
                    links.Add(a.x<b.x?new[]{i,j}:new[]{j,i});
            }
        }
        if(highlighted)RejectSplices(points,links);
        return links;
    }
    // At a fan-in next to a fan-out a long diagonal can appear to pass
    // the pixel test by switching from one real path to the other. Require
    // positive evidence of all three shorter sides before discarding it.
    internal static void RejectSplices((int x,int y)[] p,List<int[]> edges){
        if(edges.Count<4)return;
        var horizontal=edges.Where(e=>p[e[1]].x-p[e[0]].x>400).ToArray();
        var pairs=horizontal.Select(e=>(e[0],e[1])).ToHashSet();
        bool Ambiguous(int[] e){
            var (a,b)=(p[e[0]],p[e[1]]);
            if(b.x-a.x<=400||Math.Abs(b.y-a.y)<210)return false;
            foreach(var f in horizontal){
                var (c,d)=(p[f[0]],p[f[1]]);
                if(Math.Abs(a.x-c.x)>14||Math.Abs(b.x-d.x)>14||Math.Abs(d.y-c.y)>75||
                    (a.y-c.y)*(b.y-d.y)>=0)continue;
                if(pairs.Contains((e[0],f[1]))&&pairs.Contains((f[0],e[1])))return true;
            }
            return false;
        }
        edges.RemoveAll(Ambiguous);
    }

    // Both flanks must contrast with the stroke. This rejects boundaries of dark
    // caption blocks, shadowed trees and the single-pixel blue selection rays.
    static int Luma(byte[] image,int x,int y){
        int p=4*(y*W+x);
        return (image[p]+2*image[p+1]+image[p+2])/4;
    }
    static int Cyan(byte[] image,int x,int y){
        int p=4*(y*W+x);
        return Math.Min((int)image[p],image[p+1])-image[p+2];
    }
    static int Violet(byte[] image,int x,int y){
        int p=4*(y*W+x);
        return Math.Min(image[p]-image[p+1],2*(image[p+2]-image[p+1]));
    }
    static bool Vertical(byte[] pixels,int x,int y){
        if(x<18||x>=W-18||y+100>=H)return false;
        // The title covers the upper half of the gap. Across the remaining strip
        // dots repeat on a 12px pitch, with small variations due to OCR box jitter.
        for(int xx=x-6;xx<=x+10;xx++){
            long bits=0;
            for(int d=59;d<=97;d++){
                int yy=y+d;
                int v=(Luma(pixels,xx-1,yy)+Luma(pixels,xx,yy)+Luma(pixels,xx+1,yy))/3;
                int sides=Math.Min(Luma(pixels,xx-7,yy),Luma(pixels,xx+7,yy));
                int cyan=Cyan(pixels,xx,yy);
                if(v<125&&sides-v>26||cyan>51&&cyan-Math.Max(Cyan(pixels,xx-7,yy),Cyan(pixels,xx+7,yy))>25)
                    bits|=1L<<(d-59);
            }
            for(int shift=0;shift<=9;shift++){
                long aligned=bits>>shift;
                static bool Dot(long value)=>(value&(value>>1)&15)!=0;
                if(Dot(aligned)&&Dot(aligned>>12)&&Dot(aligned>>24))return true;
            }
        }
        return false;
    }

    static bool Horizontal(byte[] image,(int x,int y) a,(int x,int y) b,bool highlighted,bool confluence=false){
        // The horizontal strip begins after the outgoing arrow and ends before
        // the destination. Verify the entire S-shaped transition, not just stubs.
        int first=a.x+114,last=b.x-100;
        int dy=b.y-a.y;
        for(int profile=0;profile<3;profile++){
            int hits=0,head=0,middle=0,tail=0,gap=0,longest=0,clear=0;
            for(int j=0;j<36;j++){
                double t=(j+.5)/36;
                double u=profile==0?t*t*(3-2*t):profile==1?t:(1-Math.Tanh(3-6*t))*.5;
                int x=(int)Math.Round(first+(last-first)*t);
                int y=(int)Math.Round(a.y+2+dy*u);
                bool hit=false;
                int tolerance=j<5||j>=31?7:Math.Clamp(7+Math.Abs(dy)/22,7,16);
                for(int k=y-tolerance;k<=y+tolerance;k++){
                    int v=(Luma(image,x,k-1)+Luma(image,x,k)+Luma(image,x,k+1))/3;
                    int sides=Math.Min(Luma(image,x,k-10),Luma(image,x,k+10));
                    if(v<107&&sides-v>=27){hit=true;break;}
                    int cyan=(Cyan(image,x,k-1)+Cyan(image,x,k)+Cyan(image,x,k+1))/3;
                    if(cyan>46&&cyan-Math.Max(Cyan(image,x,k-10),Cyan(image,x,k+10))>20){hit=true;break;}
                    // Revealed combat paths glow violet. Compare the core
                    // against both flanks, including on a blue background.
                    if(!highlighted)continue;
                    int violet=(Violet(image,x,k-1)+Violet(image,x,k)+Violet(image,x,k+1))/3;
                    if(violet>29&&violet-Math.Max(Violet(image,x,k-12),Violet(image,x,k+12))>17){hit=true;break;}
                }
                if(hit){hits++;gap=0;if(j<10)head++;else if(j>=26)tail++;else middle++;if(j>=8&&j<33)clear++;}
                else longest=Math.Max(longest,++gap);
            }
            if(hits>=25&&head>=6&&tail>=5&&middle>=10&&longest<=6)return true;
            // White selection brackets cover the first part of a road. On a
            // separately verified pair only, require the rest to be continuous.
            if(confluence&&clear==25&&tail>=8&&Brackets(image,a.x,a.y))return true;
        }
        return false;
    }
    static bool Brackets(byte[] image,int x,int y){
        if(x<149||x>=W-149||y<17||y>=H-21)return false;
        for(int side=-1;side<=1;side+=2){
            int top=0,bottom=0,tip=0,total=0;
            for(int dx=94;dx<=148;dx++)for(int dy=-16;dy<=20;dy++){
                if(Luma(image,x+side*dx,y+dy)<=225)continue;
                total++;
                if(dx<=120&&dy<=-5)top++;
                if(dx<=120&&dy>=9)bottom++;
                if(dx>120&&dy is >=-4 and <=8)tip++;
            }
            if(total is <130 or >520||top<18||bottom<18||tip<32)return false;
        }
        return true;
    }
}
