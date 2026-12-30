namespace Tide;

/// <summary>Read visible Sami map captions only. Coordinates returned in client-image pixels.</summary>
public static partial class SamiVision
{
    const int W=1280,H=720;
    static readonly string[] Areas={"深埋迷境","初霜湖泽","密静林地","昧明冻土","积冰岩骸","无瑕花园","远见之构","永恒之尘"};
    static readonly string[] Fog={"凶戾的预感","诡秘的预感"};
    internal static string Caption(string text)=>text.Trim().TrimStart('×','x','X','✕','>','<','乂','メ','Ⅹ','*','☓','⚔','·',' ')
        .Replace("的預感","的预感").Replace("的顸感","的预感");
    record Pattern(int area,int w,int h,double[] vector);
    static readonly Lazy<Pattern[]> Signals=new(ReadSignals);
    static Pattern[] ReadSignals(){
        var patterns=new List<Pattern>();
        for(int i=0;i<Areas.Length;i++){
            var path=Path.Combine(AppContext.BaseDirectory,"data","sami","signal",i+".png");
            if(!File.Exists(path))continue;
            try{
                var pic=LocalVision.Load(path);int w=pic.PixelWidth,h=pic.PixelHeight;
                if(w>46||h>35)continue;
                var gray=Gray(pic,new Int32Rect(0,0,w,h));
                var mean=gray.Average(k=>(double)k);var norm=Math.Sqrt(gray.Sum(k=>(k-mean)*(k-mean)));
                if(norm>0)patterns.Add(new Pattern(i,w,h,gray.Select(k=>(k-mean)/norm).ToArray()));
            }catch(Exception e) when(e is IOException or FormatException or NotSupportedException){}
        }
        return patterns.ToArray();
    }
    static byte[] Gray(BitmapSource pic,Int32Rect rect){
        var raw=new byte[rect.Width*rect.Height*4];var plane=new byte[rect.Width*rect.Height];
        pic.CopyPixels(rect,raw,rect.Width*4,0);
        for(int i=0;i<plane.Length;i++)plane[i]=(byte)((raw[4*i]+2*raw[4*i+1]+raw[4*i+2])/4);
        return plane;
    }
    static (int area,double score,double margin) Anchor(byte[] src,int width,int height){
        double best=0,runner=0;int area=-1;
        foreach(var model in Signals.Value){
            double top=0;
            for(int y=0;y<=height-model.h;y++)for(int x=0;x<=width-model.w;x++){
                double dot=0,total=0,sq=0;int j=0;
                for(int dy=0;dy<model.h;dy++){
                    int off=(y+dy)*width+x;
                    for(int dx=0;dx<model.w;dx++){
                        int a=src[off+dx];dot+=a*model.vector[j++];total+=a;sq+=a*a;
                    }
                }
                double variance=sq-total*total/j;
                if(variance>j*8)top=Math.Max(top,dot/Math.Sqrt(variance));
            }
            if(top>best){runner=best;best=top;area=model.area;}else runner=Math.Max(runner,top);
        }
        return (area,best,best-runner);
    }
    // Cluster bright, node-sized label runs without assuming a particular route, floor or horizontal scroll.
    static List<Int32Rect> Labels(byte[] lum,int threshold){
        var list=new List<Int32Rect>();
        var links=new List<(int x,int x2,int y,int parent)>();
        int first=0;
        int Root(int k){while(links[k].parent!=k)k=links[k].parent;return k;}
        void Join(int j,int k){int a=Root(j),b=Root(k);if(a==b)return;if(a<b)(a,b)=(b,a);var s=links[a];links[a]=(s.x,s.x2,s.y,b);}
        for(int y=99;y<630;y++){
            while(first<links.Count&&links[first].y<y-3)first++;
            for(int x=1;x<W-1;x++){
                if(lum[y*W+x]<threshold)continue;
                int start=x,last=x;
                while(x<W-1&&x-last<9){x++;if(lum[y*W+x]>=threshold)last=x;}
                int idx=links.Count;links.Add((start,last,y,idx));
                for(int j=first;j<idx;j++){
                    var a=links[j];if(a.x<=last+9&&a.x2>=start-9)Join(j,idx);
                }
            }
        }
        foreach(var group in Enumerable.Range(0,links.Count).GroupBy(Root)){
            var runs=group.Select(k=>links[k]);
            int x=runs.Min(t=>t.x),end=runs.Max(t=>t.x2),y=runs.First().y,h=runs.Last().y-y+1,w=end-x+1;
            if(x<12||end>W-5||h is <12 or >21||w is <29 or >123)continue;
            int bright=0,dark=0;
            for(int a=y;a<y+h;a++)for(int b=x;b<=end;b++){
                int c=lum[a*W+b];if(c>=threshold)bright++;if(c<150)dark++;
            }
            if(dark<w*h*.22||bright<w*h*.09||bright>w*h*.59)continue;
            list.Add(new Int32Rect(x-3,y-3,w+6,h+6));
            if(list.Count==16)break;
        }
        return list;
    }
    internal static Func<BitmapSource,int>? StudyHeader {get;set;}
    public static Task<Box[]> Extra(BitmapSource image)=>ExtraCore(image,-1);
    static async Task<Box[]> ExtraCore(BitmapSource image,int certified){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(h<450||Math.Abs((double)w/h-16d/9)>.022)return Array.Empty<Box>();
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        double sx=(double)w/W,sy=(double)h/H;
        // Tiny first pass avoids a second full-frame OCR request on all non-map screens.
        var crop=new CroppedBitmap(image,new Int32Rect((int)Math.Round(587*sx),(int)Math.Round(44*sy),(int)Math.Round(50*sx),(int)Math.Round(36*sy)));
        var signal=new TransformedBitmap(crop,new ScaleTransform(50d/crop.PixelWidth,36d/crop.PixelHeight));
        var (area,score,margin)=Anchor(Gray(signal,new Int32Rect(0,0,50,36)),50,36);
        // A scaled 4K client can slightly weaken the small temperature icon. Only accept
        // a borderline icon if the title also agrees across independent thresholds.
        int reference=certified>=0?certified:StudyHeader?.Invoke(image)??-1;
        if(reference>=0&&score>.91&&margin>.05&&area!=reference)return Array.Empty<Box>();
        bool weak=reference<0&&Signals.Value.Length>0&&score<.65;
        if(weak&&(score<.55||area<0||margin<.01))return Array.Empty<Box>();
        BitmapSource resized=w==W&&h==H?image:new TransformedBitmap(image,new ScaleTransform(1/sx,1/sy));
        var lum=Gray(resized,new Int32Rect(0,0,W,H));
        var blocks=Labels(lum,182);
        foreach(var b in Labels(lum,194)){
            if(blocks.Count>=19)break;
            if(!blocks.Any(a=>Math.Abs(a.Y-b.Y)<7&&Math.Abs(a.X+a.Width-b.X-b.Width)<18))blocks.Add(b);
        }
        blocks.Insert(0,new Int32Rect(643,46,92,28)); // zone name
        blocks.Insert(1,new Int32Rect(1165,18,91,30)); // ingots
        const int cellW=222,cellH=58,cols=5;
        int[] thresholds={130,145,163,176,188};
        int aw=cols*cellW,ah=blocks.Count*cellH;
        var canvas=new byte[aw*ah*4];Array.Fill(canvas,(byte)255);
        for(int i=0;i<blocks.Count;i++){
            var r=blocks[i];
            for(int v=0;v<cols;v++){
                for(int y=0;y<r.Height*1.6;y++)for(int x=0;x<r.Width*1.6;x++){
                    int src=(r.Y+(int)(y/1.6))*W+r.X+(int)(x/1.6);
                    if(lum[src]<thresholds[v])continue;
                    int dst=4*((i*cellH+5+y)*aw+v*cellW+8+x);
                    canvas[dst]=canvas[dst+1]=canvas[dst+2]=0;
                }
            }
        }
        var patch=BitmapSource.Create(aw,ah,96,96,PixelFormats.Bgra32,null,canvas,aw*4);patch.Freeze();
        var words=await LocalVision.Read(patch).ConfigureAwait(false);
        var result=new List<Box>();
        var stages=Catalog.Stages.Select(s=>s.name).ToHashSet();
        for(int i=0;i<blocks.Count;i++){
            var r=blocks[i];string[] seen=new string[cols];
            foreach(var b in words.Where(b=>(int)((b.y+b.h*.5)/cellH)==i).OrderBy(b=>b.x)){
                int col=(int)((b.x+b.w*.5)/cellW);if(col>=0&&col<cols)seen[col]+=b.text;
            }
            string[] labels=seen.Where(t=>!string.IsNullOrEmpty(t)).ToArray();
            string? value=null;
            if(i==0){
                var titles=Areas.Where(k=>labels.Any(t=>t.Contains(k))).ToArray();
                if(titles.Length>1)return Array.Empty<Box>();
                value=titles.FirstOrDefault();
                if(reference>=0){
                    if(value!=null&&value!=Areas[reference])return Array.Empty<Box>();
                    value=Areas[reference];
                }
                if(weak&&(value!=Areas[area]||labels.Count(t=>t.Contains(Areas[area]))<2))return Array.Empty<Box>();
                if(value==null&&area>0&&score>.885&&margin>.045&&labels.Any(t=>t.Distinct().Count(c=>Areas[area].Contains(c))>=2))value=Areas[area];
                if(value==null||area>0&&score>.91&&margin>.05&&Areas[area]!=value)return Array.Empty<Box>();
            }else if(i==1){
                if(certified>=0)continue; // The top-right currency is anchored separately.
                var gold=labels.Where(k=>k.Length<=4&&k.All(c=>c>='0'&&c<='9')).GroupBy(t=>t).OrderByDescending(g=>g.Count()).ToList();
                if(gold.Count==1&&gold[0].Count()>=2)value=gold[0].Key;
            }else{
                var matches=labels.Select(Caption).Where(k=>Catalog.IceNodes.Skip(1).Contains(k)||stages.Contains(k)).GroupBy(k=>k).ToList();
                if(matches.Count==1&&(!stages.Contains(matches[0].Key)||matches[0].Count()>=2))value=matches[0].Key;
                else if(matches.Count==0&&r.Width>=84){
                    foreach(var kind in Fog)
                        if(labels.Count(v=>v==kind.Replace("预",""))>=2)value=kind;
                }
            }
            if(value!=null)result.Add(new Box(value,r.X*sx,r.Y*sy,r.Width*sx,r.Height*sy));
        }
        return result.ToArray();
    }
}
