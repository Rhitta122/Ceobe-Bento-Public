namespace Tide;

// Numeric image gradients only. The online reader never looks up a hidden
// label. Require an independent regional title before considering icons.
internal sealed partial class SamiLattice {
    const int W=1280,H=720;
    static readonly Lazy<SamiLattice?> Model=new(()=>{
        try{return new SamiLattice();}
        catch(Exception e)when(e is IOException or ArgumentException or InvalidDataException or JsonException or UnauthorizedAccessException or OverflowException){return null;}
    });
    internal record Icon(string name,int[] v);
    internal record Hit(int x,int y,int row,string name,int score,int gap);
    readonly Icon[] icons;
    readonly double[] norms;
    static readonly int[] centers={142,203,263,324,384,445,505};
    static readonly int[] offsets=Enumerable.Range(0,21).SelectMany(j=>Enumerable.Range(0,23).Select(i=>W*(j*2-20)+i*2-22)).ToArray();
    // A coarse pass over every possible column position, followed by local refinement.
    static readonly int[] sparse=Enumerable.Range(0,483).Where(i=>i/23%3==1 && i%23%3==2).ToArray();
    readonly int[][] coarse;
    readonly double[] coarseNorms;
    static double Norm(int[] v)=>Math.Sqrt(v.Sum(z=>z*z));
    SamiLattice(){
        icons=Catalog.Read<Icon[]>("data/sami/icon-gradients.json");
        if(icons==null||icons.Length is <4 or >40||icons.Any(t=>t?.v==null||
            !Catalog.IceNodes.Contains(t.name)||t.v.Length!=966||t.v.Any(x=>x is <-80 or >80)))throw new InvalidDataException();
        norms=icons.Select(z=>Norm(z.v)).ToArray();
        if(norms.Any(z=>z<100))throw new InvalidDataException();
        coarse=icons.Select(z=>sparse.SelectMany(i=>new[]{z.v[2*i],z.v[2*i+1]}).ToArray()).ToArray();
        coarseNorms=coarse.Select(Norm).ToArray();
        if(coarseNorms.Any(v=>v<10))throw new InvalidDataException();
    }
    static int Cap(int v)=>v>80?80:v< -80?-80:v;
    static double Compute(byte[] p,int center,int[] v,bool reduced){
        int sum=0,n=0;
        int length=reduced?sparse.Length:offsets.Length;
        for(int k=0;k<length;k++){
            int j=center+offsets[reduced?sparse[k]:k];
            int dx=Cap(p[j+2]-p[j-2]),dy=Cap(p[j+2*W]-p[j-2*W]);
            sum+=dx*dx+dy*dy;
            v[n++]=dx;v[n++]=dy;
        }
        return Math.Sqrt(sum);
    }
    static double Score(int[] a,int[] b,double factor){
        int dot=0;
        for(int i=0;i<b.Length;i++)dot+=a[i]*b[i];
        return dot/factor;
    }
    Hit? Refine(byte[] p,int x0,int row,int[] v){
        var scores=new double[icons.Length];
        double best=0;int id=0,x=0,y=0;
        for(int cy=centers[row]-3;cy<=centers[row]+3;cy++){
            for(int cx=Math.Max(24,x0-3);cx<=Math.Min(W-25,x0+3);cx++){
                var mag=Compute(p,cy*W+cx,v,false);
                if(mag<410)continue;
                for(int k=0;k<icons.Length;k++){
                    double s=Score(v,icons[k].v,mag*norms[k]);
                    if(s>scores[k])scores[k]=s;
                    if(s>best){best=s;id=k;x=cx;y=cy;}
                }
            }
        }
        if(best<.745)return null;
        var gap=best-scores.Where((_,i)=>icons[i].name!=icons[id].name).DefaultIfEmpty(0).Max();
        if(gap<.10)return null;
        // Unreachable branches keep a dim copy of the symbol, often at a
        // very high normalized correlation. Require its bright foreground.
        int bright=0;
        foreach(int off in offsets)if(p[W*y+x+off]>=222)bright++;
        if(bright<12)return null;
        return new Hit(x,y,row,icons[id].name,(int)Math.Round(best*1000),(int)Math.Round(gap*1000));
    }
    internal List<Hit> Match(BitmapSource image){
        byte[] raw=new byte[W*H*4],p=new byte[W*H];
        image.CopyPixels(raw,W*4,0);
        return Match(raw,p);
    }
    List<Hit> Match(byte[] raw,byte[] p){
        foreach(int y in centers)
            for(int i=(y-26)*W;i<(y+27)*W;i++)p[i]=(byte)((raw[4*i]+raw[4*i+1]*2+raw[4*i+2])>>2);
        int[] v=new int[966];
        var hits=new List<Hit>();
        for(int row=0;row<centers.Length;row++){
            var candidates=new List<(int x,double value)>();
            for(int x=24;x<W-24;x+=3){
                double best=.48;
                for(int y=centers[row]-1;y<=centers[row]+1;y+=2){
                    var mag=Compute(p,y*W+x,v,true);
                    if(mag<145)continue;
                    for(int k=0;k<icons.Length;k++)best=Math.Max(best,Score(v,coarse[k],mag*coarseNorms[k]));
                }
                if(best>.48)candidates.Add((x,best));
            }
            foreach(var c in candidates.OrderByDescending(z=>z.value).Take(12)){
                if(hits.Any(t=>t.row==row&&Math.Abs(t.x-c.x)<66))continue;
                var h=Refine(p,c.x,row,v);
                if(h!=null)hits.Add(h);
            }
        }
        return hits.OrderBy(t=>t.x).ThenBy(t=>t.row).ToList();
    }

    internal static NodeSight.Icon[] Describe(List<Hit> hits)=>
        hits.Select(t=>new NodeSight.Icon(t.x,t.row,t.name,t.score,t.gap)).ToArray();
    internal static NodeSight.Icon[]? Supplement(BitmapSource source,List<Spot> text,HashSet<string> stages){
        int w=source.PixelWidth,h=source.PixelHeight;
        if(h<450||Math.Abs(w/(double)h-W/(double)H)>.022||Model.Value is not {} model)return null;
        BitmapSource image=source;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        if(w!=W||h!=H)image=new TransformedBitmap(image,new ScaleTransform(W/(double)w,H/(double)h));
        if(image.PixelWidth!=W||image.PixelHeight!=H)return null;
        var hits=model.Match(image);
        var view=Describe(hits);
        Merge(text,hits,stages);
        return view;
    }
    internal static void Merge(List<Spot> text,List<Hit> hits,HashSet<string> stages){
        bool Near(Hit t,Spot a)=>Math.Abs(t.x-a.x*W)<=52&&Math.Abs(t.y-a.y*H)<=31;
        bool Same(Hit t,Spot a)=>a.type==t.name||SamiMemory.Generic(t.name)&&SamiMemory.Generic(a.type)||stages.Contains(a.type)&&
            (SamiMemory.Generic(t.name)||t.name=="险路恶敌"&&Catalog.Stages.Any(s=>s.name==a.type&&s.kind=="首领"));
        bool Pair(Hit t,Hit u)=>Math.Abs(t.x-u.x)<=5&&Math.Abs(t.y-u.y)>=112||
            Math.Abs(t.x-u.x) is >=423 and <=456 or >=850 and <=906;
        // Isolated contours and screenshots of the cipher menu cannot create a column.
        var solid=hits.Where(t=>t.score>=745&&t.gap>=100).ToArray();
        var aligned=solid.Where(t=>solid.Any(u=>Pair(t,u))).ToArray();
        if(aligned.Length<2||!aligned.Any(t=>text.Any(a=>Near(t,a)&&Same(t,a)))&&
            (aligned.Length<4||!aligned.Any(t=>aligned.Any(u=>Math.Abs(t.x-u.x)>400))))return;
        foreach(var t in aligned){
            var overlaps=text.Where(a=>Near(t,a)).ToArray();
            if(overlaps.Length>1)continue;
            var spot=overlaps.FirstOrDefault();
            if(spot!=null){
                if(!Same(t,spot)){
                    // Hidden/visible disagreement is not a reveal.
                    text.Remove(spot);continue;
                }
                // OCR can read just the final 作战 characters of 紧急作战.
                // Keep the warning when the more specific icon is clear.
                if(t.name=="紧急作战"&&spot.type=="作战")spot.type=t.name;
            }else{
                if(text.Any(a=>Math.Abs(a.x*W-t.x)<100&&Math.Abs(a.y*H-t.y)<80))continue;
                spot=new Spot{type=t.name};text.Add(spot);
            }
            spot.x=t.x/(double)W;spot.y=t.y/(double)H;
        }
    }
}
