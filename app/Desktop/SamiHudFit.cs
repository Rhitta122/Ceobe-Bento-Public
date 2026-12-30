namespace Tide;

// Salvage the top-centre caption only. The zone number in this routine
// is an index into Areas, never the large numeric interference meter.
public static partial class SamiVision {
    // Sample the original pixels once per hypothesis without resizing the
    // (independently anchored) combat board, currency, or status counters.
    internal static async Task<int> CheckZone(BitmapSource image){
        if(Signals.Value.Length!=Areas.Length||StudyHeader!=null||
           image.PixelHeight<450||Math.Abs((double)image.PixelWidth/image.PixelHeight-16d/9)>.022)return -1;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        double sx=image.PixelWidth/(double)W,sy=image.PixelHeight/(double)H;
        int left=(int)(570*sx),top=(int)(27*sy);
        int width=(int)(762*sx)-left,height=(int)(95*sy)-top;
        var src=Gray(image,new Int32Rect(left,top,width,height));
        byte Sample(double x,double y,double scale){
            double u=Math.Clamp((640+(x-640)*scale)*sx-left,0,width-1.001),
                v=Math.Clamp(y*scale*sy-top,0,height-1.001);
            int i=(int)u,j=(int)v,p=j*width+i;
            u-=i;v-=j;
            return (byte)Math.Round((1-v)*((1-u)*src[p]+u*src[p+1])+v*((1-u)*src[p+width]+u*src[p+width+1]));
        }
        var strip=new byte[53*40];
        var options=new List<(int area,double score,double margin,double scale)>();
        foreach(double scale in new[]{.88,.90,.93,.96,.99,1.02}){
            for(int y=0;y<40;y++)for(int x=0;x<53;x++)strip[y*53+x]=Sample(586+x,42+y,scale);
            var (area,score,margin)=Anchor(strip,53,40);
            if(score>=.71&&margin>=.014)options.Add((area,score,margin,scale));
        }
        if(options.Count<2)return -1;
        var best=options.MaxBy(x=>x.score);
        if(best.area<0||best.score<.75||best.margin<.02||
           options.Any(a=>a.area!=best.area&&a.score>=best.score-.04)||
           options.Count(a=>a.area==best.area&&Math.Abs(a.scale-best.scale)<.061)<2)return -1;
        // Multiple text thresholds. A second, incompatible exact title
        // cancels the rescue. Matching a temperature icon alone is insufficient.
        const int pitch=232,rows=72,cols=5,wide=pitch*cols;
        var cuts=new[]{136,154,174,187,0};
        var levels=new[]{best.scale,Math.Min(1.02,best.scale+.026),Math.Min(1.03,best.scale+.051)};
        var canvas=new byte[wide*rows*levels.Length*4];Array.Fill(canvas,(byte)255);
        for(int j=0;j<levels.Length;j++)
        for(int y=0;y<56;y++)for(int x=0;x<196;x++){
            byte value=Sample(642+x*.5,46+y*.5,levels[j]);
            for(int k=0;k<cols;k++){
                if(value<cuts[k])continue;
                int ix=((j*rows+7+y)*wide+pitch*k+12+x)*4;
                canvas[ix]=canvas[ix+1]=canvas[ix+2]=k==cols-1?(byte)Math.Clamp(515-2.3*value,0,255):(byte)0;
            }
        }
        var field=BitmapSource.Create(wide,rows*levels.Length,96,96,PixelFormats.Bgra32,null,canvas,wide*4);
        field.Freeze();
        var words=await LocalVision.Read(field).ConfigureAwait(false);
        var votes=new HashSet<int>();var supporting=new HashSet<(int,int)>();
        foreach(var group in words.GroupBy(b=>((int)((b.y+b.h*.5)/rows),(int)((b.x+b.w*.5)/pitch)))){
            string text=string.Concat(group.OrderBy(b=>b.x).Select(b=>b.text)).Replace(" ","").Replace('澤','泽');
            if(Areas.Any(n=>n!=Areas[best.area]&&text.Contains(n)))return -1;
            if(text.Contains(Areas[best.area]))votes.Add(group.Key.Item2);
            if(UniquePartial(text)==best.area)supporting.Add(group.Key);
        }
        if(votes.Count>=2||votes.Count>=1&&supporting.Count>=2||
           best.margin>=.03&&supporting.Count>=3&&supporting.Select(s=>s.Item1).Distinct().Count()>=2)return best.area;
        return -1;
    }
    // Only compare title strings in the small HUD field. Three characters
    // must remain in order with at most a single substitution or deletion.
    internal static int UniquePartial(string text){
        if(text.Length is <3 or >4)return -1;
        int answer=-1;
        for(int i=0;i<Areas.Length;i++){
            string area=Areas[i];
            if(area.Length!=4)continue;
            bool ok=text.Length==4?Enumerable.Range(0,4).Count(j=>text[j]==area[j])>=3:
                Enumerable.Range(0,4).Any(j=>area.Remove(j,1)==text);
            if(!ok)continue;
            if(answer!=-1)return -1;
            answer=i;
        }
        return answer;
    }
    // Full-frame OCR alone can produce a small, valid-looking map even
    // though the temperature/title pass rejected the header and no icons
    // were checked. Only a strict extension may replace that reading.
    internal static bool Preserves(Board old,Board candidate){
        if(old.floor!=candidate.floor||old.template!="sami"||candidate.template!="sami"||
           old.nodes.Count>=candidate.nodes.Count||old.rewrite!=candidate.rewrite||
           !old.Valid()||!candidate.Valid())return false;
        var ids=new List<int>();
        foreach(var n in old.nodes){
            var hits=Enumerable.Range(0,candidate.nodes.Count).Where(i=>{
                var m=candidate.nodes[i];
                return Math.Abs(m.x-n.x)<=.035&&Math.Abs(m.y-n.y)<=.037&&
                    m.type==n.type&&m.current==n.current;
            }).ToArray();
            if(hits.Length!=1||ids.Contains(hits[0]))return false;
            ids.Add(hits[0]);
        }
        return old.edges.All(e=>e.Length==2&&candidate.edges.Any(d=>d.Length==2&&d[0]==ids[e[0]]&&d[1]==ids[e[1]]));
    }
    internal static async Task<Reading?> RestoreVisible(BitmapSource image,Reading first,string warning,bool nativeAnchor){
        if(!Catalog.Sami||nativeAnchor||first.Match!=null||first.Ambiguous||
           first.Held!=null||first.Shop!=null||first.Event!=""||first.Prompt!=""||first.CoveredTitle||
           first.Tempo!=IceTempo.None||first.RosterCandidates?.Eligible==true||
           !SamiScale.LooksInset(image))return null;
        int zone=await CheckZone(image).ConfigureAwait(false);
        if(zone<0)return null;
        int area=Array.IndexOf(Catalog.IceAreas,Areas[zone]);
        if(area<1||first.Floor>0&&area!=first.Floor)return null;
        var keys=await ExtraCore(image,zone).ConfigureAwait(false);
        if(!keys.Any(k=>k.text==Areas[zone]))return null;
        var retry=IceReading.Detect(image,keys.Concat(first.Words).Distinct().ToArray(),warning,keys,icons:true);
        if(retry.Map is not {} board||!board.Valid()||board.floor!=area||board.nodes.Count<3||
           board.edges.Count<2||board.nodes.Select(n=>n.col).Distinct().Count()<2||
           !board.edges.Any(e=>!SamiLinks.IsVertical(board,e)))return null;
        if(first.Map is {} previous&&!Preserves(previous,board))return null;
        return retry with{Message=retry.Message+"  ·  已复核区域标题"};
    }
}
