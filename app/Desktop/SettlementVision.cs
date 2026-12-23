namespace Tide;

// Client pixels only. Ordinary victory and mission-failed overlays are not
// settlement cues. Match the theme-specific end banner, never the score.
internal static class SettlementVision
{
    internal readonly record struct Hit(string Topic,bool Clear,double Quality,int X,int Y,int Scale);
    const int W=544,H=304,Step=4;
    sealed record Pattern(string Topic,bool Clear,int Width,int Height,byte[] Pixels,Sample[] Points);
    readonly record struct Sample(int X,int Y,int Value);
    static readonly Lazy<Pattern[]> book=new(()=>Read().ToArray());

    static IEnumerable<Pattern> Read(){
        foreach(var topic in new[]{"sami","sarkaz","blackflow","sui"})
        foreach(bool clear in new[]{true,false}){
            Pattern? p=null;
            try{
                string path=Path.Combine(Catalog.Base,"vision","settlement",topic+(clear?"-clear.png":"-loss.png"));
                var img=LocalVision.Load(path);
                int w=img.PixelWidth,h=img.PixelHeight;
                if(w<100||w>250||h<48||h>140)continue;
                var rgb=new byte[w*h*4];img.CopyPixels(rgb,4*w,0);
                byte[] v=Channel(rgb,topic=="sui"&&!clear);
                var points=new List<Sample>(112);
                for(int y=0;y<8;y++)for(int x=0;x<14;x++){
                    int ix=(2*x+1)*w/28,iy=(2*y+1)*h/16;
                    int sum=0;
                    for(int row=iy-2;row<iy+2;row++)
                        for(int col=ix-2;col<ix+2;col++)sum+=v[row*w+col];
                    points.Add(new(ix,iy,sum/16));
                }
                p=new(topic,clear,w,h,v,points.ToArray());
            }catch(Exception ex)when(ex is IOException or FormatException or ArgumentException or InvalidDataException or NotSupportedException or UnauthorizedAccessException){
                // One missing reference cannot disable the other themes or the map.
            }
            if(p!=null)yield return p;
        }
    }

    // The red text in the garden loss banner nearly disappears in luma.
    static byte[] Channel(byte[] rgb,bool red){
        var a=new byte[rgb.Length/4];
        for(int i=0,j=0;i<a.Length;i++,j+=4)a[i]=red?rgb[j+2]:(byte)((rgb[j]+2*rgb[j+1]+rgb[j+2])/4);
        return a;
    }
    static byte[] Reduce(byte[] a){
        var grid=new byte[W/Step*(H/Step)];
        for(int y=0;y<H;y+=Step)for(int x=0;x<W;x+=Step){
            int s=0;
            for(int r=y;r<y+Step;r++){
                int i=r*W+x;s+=a[i]+a[i+1]+a[i+2]+a[i+3];
            }
            grid[(y/Step)*(W/Step)+x/Step]=(byte)(s/16);
        }
        return grid;
    }
    static double Correlation(int n,long sx,long sy,long xx,long yy,long xy){
        long vx=xx*n-sx*sx,vy=yy*n-sy*sy;
        if(vx<=0||vy<64L*n*n||vy*9<vx)return 0;
        return (xy*n-sx*sy)/Math.Sqrt((double)vx*vy);
    }
    // Scan a small pyramid first. Only refine a likely patch at full resolution.
    static (double quality,int x,int y,int scale) Coarse(Pattern p,byte[] grid){
        double best=0;int bx=0,by=0,bz=0;
        Span<int> shifts=stackalloc int[p.Points.Length];
        int sx=0,xx=0;
        foreach(var pt in p.Points){sx+=pt.Value;xx+=pt.Value*pt.Value;}
        for(int z=80;z<=120;z+=5){
            int width=p.Width*z/100,height=p.Height*z/100;
            for(int k=0;k<shifts.Length;k++){
                var pt=p.Points[k];
                shifts[k]=(pt.Y*z/400)*(W/Step)+pt.X*z/400;
            }
            int range=p.Clear?92:76;
            int start=(W/2-range-width/2)/Step,end=(W/2+range-width/2)/Step;
            int last=Math.Min(H-height-4,(p.Clear?300:212)-height)/Step;
            for(int row=0;row<=last;row++)for(int col=start;col<=end;col++){
                int at=row*(W/Step)+col;
                int sy=0,yy=0,xy=0;
                for(int k=0;k<shifts.Length;k++){
                    int b=grid[at+shifts[k]];
                    sy+=b;yy+=b*b;xy+=b*p.Points[k].Value;
                }
                double score=Correlation(shifts.Length,sx,sy,xx,yy,xy);
                if(score>best){best=score;bx=col*Step;by=row*Step;bz=z;}
            }
        }
        return(best,bx,by,bz);
    }
    static double Fine(Pattern p,byte[] plane,int x,int y,int z,int stride,int start,int end){
        if(x<0||y<0||x+(p.Width*z+99)/100>W||y+(p.Height*z+99)/100>H)return 0;
        int sx=0,sy=0,xx=0,yy=0,xy=0,n=0;
        for(int j=1;j<p.Height-1;j+=stride){
            int row=(y+(j*z+50)/100)*W+x;
            for(int i=start+1;i<end-1;i+=stride){
                int a=p.Pixels[j*p.Width+i],b=plane[row+(i*z+50)/100];
                sx+=a;sy+=b;xx+=a*a;yy+=b*b;xy+=a*b;n++;
            }
        }
        return Correlation(n,sx,sy,xx,yy,xy);
    }
    static Hit? Match(Pattern p,byte[] plane,byte[] grid){
        var c=Coarse(p,grid);
        if(c.quality<.53)return null;
        double best=0;int bx=0,by=0,bz=0;
        for(int z=c.scale-4;z<=c.scale+4;z++){
            int left=c.x+(c.scale-z)*p.Width/200,top=c.y+(c.scale-z)*p.Height/200;
            for(int y=top-4;y<=top+4;y++)for(int x=left-4;x<=left+4;x++){
                double score=Fine(p,plane,x,y,z,6,0,p.Width);
                if(score>best){best=score;bx=x;by=y;bz=z;}
            }
        }
        if(best<.67)return null;
        var total=Fine(p,plane,bx,by,bz,2,0,p.Width);
        if(total<.72||Fine(p,plane,bx,by,bz,2,0,p.Width/2)<.61||
            Fine(p,plane,bx,by,bz,2,p.Width/2,p.Width)<.61)return null;
        return new Hit(p.Topic,p.Clear,total,bx,by,bz);
    }
    internal static Hit? Detect(BitmapSource frame){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(w<640||h<360||w<1.23*h||w>3.65*h)return null;
        double scale=Math.Min(w/1280d,h/720d);
        int rw=(int)Math.Round(W*scale),rh=(int)Math.Round(H*scale);
        int top=Math.Max(0,(int)Math.Round((h-720*scale)/2));
        BitmapSource roi=new CroppedBitmap(frame,new Int32Rect((w-rw)/2,top,rw,rh));
        if(rw!=W||rh!=H)roi=new TransformedBitmap(roi,new ScaleTransform(W/(double)rw,H/(double)rh));
        if(roi.Format!=PixelFormats.Bgra32)roi=new FormatConvertedBitmap(roi,PixelFormats.Bgra32,null,0);
        if(roi.PixelWidth!=W||roi.PixelHeight!=H)return null;
        var rgb=new byte[W*H*4];roi.CopyPixels(rgb,W*4,0);
        byte[] norm=Channel(rgb,false),grid=Reduce(norm);
        Hit? winner=null;
        foreach(var p in book.Value){
            bool red=p.Topic=="sui"&&!p.Clear;
            var pixels=red?Channel(rgb,true):norm;
            var hit=Match(p,pixels,red?Reduce(pixels):grid);
            if(hit==null)continue;
            if(winner!=null)return null;
            winner=hit;
        }
        return winner is {Quality:>=.78}?winner:null;
    }
}
