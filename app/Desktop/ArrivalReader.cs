namespace Tide;

// The short acquisition title has its own layout. It may be a promotion
// or a hire. Never infer a price, a promotion or squad membership here.
internal static class ArrivalReader {
    internal static async Task<RosterReader.Result?> Read(BitmapSource image,byte[] thumb){
        // Fast gate on the black profession tile, star and bright name band.
        int shade=0,light=0,star=0;
        for(int y=49;y<=71;y++)for(int x=51;x<99;x++){
            int k=4*(y*160+x);
            int white=Math.Min(thumb[k],Math.Min(thumb[k+1],thumb[k+2]));
            if(y>=62&&x is >=66 and <74&&white<68)shade++;
            if(y>=62&&x is >=75 and <92&&white>165)light++;
            if(y<60&&x<65&&white>188)star++;
        }
        if(shade<30||light<5||star<16)return null;
        var reduced=new TransformedBitmap(image,new ScaleTransform(1280d/image.PixelWidth,720d/image.PixelHeight));
        var bg=new FormatConvertedBitmap(reduced,PixelFormats.Bgra32,null,0);
        const int w=768,h=234,left=394,top=364;
        var raw=new byte[4*w*h];
        bg.CopyPixels(new Int32Rect(left,top,w,h),raw,4*w,0);
        var bw=new byte[w*h];
        for(int i=0;i<bw.Length;i++)bw[i]=Math.Min(raw[i*4],Math.Min(raw[i*4+1],raw[i*4+2]));
        int White(int x,int y)=>bw[(y-top)*w+x-left];
        bool Star(int x,int y){
            int hit=0,gap=0;
            for(int dy=-12;dy<=12;dy+=4)for(int dx=-12;dx<=12;dx+=4)if(White(x+dx,y+dy)>199)hit++;
            if(hit<38)return false;
            foreach(int dx in new[]{-34,34})foreach(int dy in new[]{-34,34})if(White(x+dx,y+dy)<195)gap++;
            return gap>=2;
        }
        int sy=0;
        foreach(var (x,y) in new[]{(476,447),(495,435)}){
            for(int a=-8;a<=8&&sy==0;a+=4)for(int b=-8;b<=8&&sy==0;b+=4)
                if(Star(x+a,y+b))sy=y;
        }
        if(sy==0)return null;
        var votes=new List<SquadLabels.Vote>();
        foreach(int y in sy==447?new[]{494,496,490}:new[]{475,477,481}){
            // Check the complete width of each successive ideograph; the
            // displayed type uses nearly constant 77 px advances at 720p.
            for(int count=1;count<=6;count++){
                int margin=602+(count-1)*77,ink=0,edges=0;
                for(int j=0;j<74;j++)for(int i=0;i<75;i++){
                    if(White(margin+i,y+j)<222)continue;
                    ink++;
                    if(i>1&&White(margin+i-2,y+j)<184)edges++;
                }
                if(ink<395||edges<72)break;
                int next=0;
                for(int j=0;j<74;j++)for(int i=78;i<150;i++)if(White(margin+i,y+j)>=225&&White(margin+i-2,y+j)<181)next++;
                if(next>116&&count<6)continue;
                var vote=await SquadLabels.Compare(bw,w,602-left,y-top,count*77-1,74,true).ConfigureAwait(false);
                if(vote.Name.Length==count)votes.Add(vote);
            }
        }
        var best=votes.Where(v=>v.Score>=(v.Name.Length>1?.59:.76)&&v.Gap>=(v.Name.Length>1?.125:.18)).GroupBy(v=>v.Name)
            .Where(g=>g.Count()>=2).Select(g=>g.Key).ToArray();
        var names=best.Length==1?best:Array.Empty<string>();
        var r=new RosterReader.Result("获得或进阶",names,names.Length==1);
#if TIDE_STUDY_PREVIEW
        return r with{Details=votes.Select(v=>v.Name+" "+v.Score+" "+v.Gap+" "+v.Runner).ToArray()};
#else
        return r;
#endif
    }

    // The 16:10 title uses a smaller star row and tighter name than the
    // 16:9 panel. No choice, balance, party or preceding name is consulted.
    internal static bool CompactTitle(byte[] b){
        if(b.Length!=160*90*4)return false;
        int Grey(int x,int y){
            int p=(y*160+x)*4;
            return Math.Min(b[p],Math.Min(b[p+1],b[p+2]));
        }
        for(int x=59;x<=79;x+=10){
            int white=0;
            for(int i=x;i<x+5;i++)for(int y=51;y<56;y++)if(Grey(i,y)>165)white++;
            if(white<15)return false;
        }
        int shade=0,ink=0;
        for(int y=59;y<65;y++){
            for(int x=68;x<74;x++)if(Grey(x,y)<100)shade++;
            for(int x=76;x<84;x++)if(Grey(x,y)>135)ink++;
        }
        return shade>=5&&ink>=9;
    }
    internal static string CompactName(int stars,IEnumerable<SquadLabels.Vote> votes){
        // A second crop only checks alignment. It is not a second frame.
        // Do not infer single characters or promote a plausible short prefix.
        var groups=votes.Where(v=>v.Name.Length>=2&&v.Score>=.59&&v.Gap>=.125)
            .GroupBy(v=>v.Name).ToArray();
        if(groups.Length!=1||groups[0].Count()<2)return "";
        string name=groups[0].Key;
        return BossGuide.Actors.TryGetValue(name,out var a)&&a.stars==stars&&!TicketEvidence.Ambiguous(name)?name:"";
    }
    // A bright costume behind the label can imitate part of another glyph.
    // Re-read the entire band, including the area beyond the proposed name.
    // A crop ending at the proposed last glyph could silently validate a prefix.
    internal static bool MatchesWholeBand(string name,Box[] labels){
        var text=labels.Where(b=>b.y/1.8-14<49&&b.x/1.8-16<65*(name.Length+1))
            .Where(b=>b.text.Trim().Length>0).ToArray();
        if(name.Length is <2 or >6||text.Length!=1||text[0].text.Replace(" ","")!=name)return false;
        var word=text[0];
        return Math.Abs(word.x/1.8-20)<=12&&Math.Abs(word.w/1.8-65*name.Length)<=16&&
            word.h/1.8 is >=38 and <=80;
    }
    static async Task<bool> CheckCompactBand(byte[] bw,int stride,int x,int y,string name){
        const int W=512,H=124;
        var pixels=new byte[W*H];Array.Fill(pixels,(byte)255);
        for(int v=0;v<89;v++)for(int u=0;u<480;u++)
            if(bw[(v+y)*stride+x+u]>=242)pixels[(v+14)*W+16+u]=0;
        var raw=BitmapSource.Create(W,H,96,96,PixelFormats.Gray8,null,pixels,W);
        var sheet=new TransformedBitmap(raw,new ScaleTransform(1.8,1.8));sheet.Freeze();
        var labels=await LocalVision.Read(sheet).ConfigureAwait(false);
        return MatchesWholeBand(name,labels);
    }
    // On light artwork the white title can join the stars above or the
    // transliteration below it. Keep complete components in the whole row,
    // including the space after the proposed name. Do not draw missing ink.
    static byte[] ClearCompactInk(byte[] bw,int stride,int x,int y){
        const int width=480,height=68;
        var ink=new bool[width*height];
        for(int j=0;j<height;j++)for(int i=0;i<width;i++)
            ink[width*j+i]=bw[stride*(j+y)+x+i]>=241;
        var row=new byte[width*89]; // Also used by the full-width second reader.
        var queue=new int[ink.Length];
        for(int start=0;start<ink.Length;start++){
            if(!ink[start])continue;
            ink[start]=false;queue[0]=start;
            int count=1;
            bool cut=false;
            for(int k=0;k<count;k++){
                int idx=queue[k],u=idx%width,v=idx/width;
                if(v<=1||v==height-1)cut=true;
                for(int a=Math.Max(0,u-1);a<=Math.Min(width-1,u+1);a++)
                    for(int b=Math.Max(0,v-1);b<=Math.Min(height-1,v+1);b++){
                        int pos=b*width+a;
                        if(!ink[pos])continue;
                        ink[pos]=false;queue[count++]=pos;
                    }
            }
            if(cut||count<6)continue;
            for(int k=0;k<count;k++)row[queue[k]]=255;
        }
        return row;
    }
    static async Task<string> CheckPaleTitle(byte[] bw,int stride,int x,int y,int stars,List<SquadLabels.Vote> raw){
        // Four crops are one image. Their raw agreement only permits a new
        // read. Both the templates and full-row OCR must agree independently.
        if(stars!=6||raw.Count!=4)return "";
        string seed=raw[0].Name;
        if(seed.Length is <4 or >6||raw.Any(v=>v.Name!=seed||v.Score<.50||v.Gap<.05)||
           raw.Count(v=>v.Gap>=.125)<2||TicketEvidence.Ambiguous(seed)||
           !BossGuide.Actors.TryGetValue(seed,out var a)||a.stars!=stars||
           BossGuide.Actors.Keys.Any(n=>n.Length>seed.Length&&n.StartsWith(seed,StringComparison.Ordinal)))return "";
        var clean=ClearCompactInk(bw,stride,x,y);
        var aligned=new List<SquadLabels.Vote>();
        foreach(var (dx,dy) in new[]{(2,2),(3,4),(5,3),(6,5)}){
            var vote=await SquadLabels.Compare(clean,480,dx,dy,seed.Length*65-1,63,true).ConfigureAwait(false);
            if(vote.Name!=seed||vote.Score<.76||vote.Gap<.18)return "";
            aligned.Add(vote);
        }
        if(CompactName(stars,aligned)!=seed)return "";
        return await CheckCompactBand(clean,480,0,0,seed).ConfigureAwait(false)?seed:"";
    }
    internal static async Task<RosterReader.Result?> ReadCompact(BitmapSource image){
        var thumb=new TransformedBitmap(image,new ScaleTransform(160d/image.PixelWidth,90d/image.PixelHeight));
        var small=new FormatConvertedBitmap(thumb,PixelFormats.Bgra32,null,0);
        byte[] preview=new byte[160*90*4];small.CopyPixels(preview,640,0);
        if(!CompactTitle(preview))return null;
        var scaled=new TransformedBitmap(image,new ScaleTransform(1152d/image.PixelWidth,720d/image.PixelHeight));
        var bg=new FormatConvertedBitmap(scaled,PixelFormats.Bgra32,null,0);
        const int x0=388,y0=379,w=634,h=176;
        var pixels=new byte[4*w*h];bg.CopyPixels(new Int32Rect(x0,y0,w,h),pixels,4*w,0);
        var bw=new byte[w*h];
        for(int k=0,i=0;k<bw.Length;k++,i+=4)bw[k]=Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]));
        int At(int x,int y)=>bw[(y-y0)*w+x-x0];
        int black=0,icon=0;
        for(int y=477;y<522;y++)for(int x=491;x<536;x++){
            var tone=At(x,y);
            if(tone<64)black++;
            if(tone>195)icon++;
        }
        if(black<790||icon<80)return null;
        int stars=0;
        foreach(int x in new[]{441,511,582,653,723,793}){
            int light=0;
            for(int j=414;j<=438;j+=3)for(int i=x-12;i<=x+12;i+=3)if(At(i,j)>199)light++;
            if(light<75)break;
            stars++;
        }
        if(stars<3)return null;
        var votes=new List<SquadLabels.Vote>();
        var outlined=new List<SquadLabels.Vote>();
        foreach(var (x,y) in new[]{(542,465),(543,467),(545,466),(546,468)}){
            const int pitch=65;
            for(int n=1;n<=6;n++){
                int edge=0,ink=0,tail=0,brightTail=0,brightEdge=0;
                for(int j=y;j<y+63;j++)for(int i=x+(n-1)*pitch;i<x+n*pitch;i++){
                    if(At(i,j)>=220){
                        ink++;
                        if(At(i-2,j)<177){edge++;if(At(i,j)>=242)brightEdge++;}
                    }
                    if(At(i+pitch,j)>=225&&At(i+pitch-2,j)<181){tail++;if(At(i+pitch,j)>=242)brightTail++;}
                }
                if(ink<430||edge<80)break;
                if(tail>87){
                    if(n>=2&&tail<=135&&brightTail<55&&brightEdge>=2*brightTail&&brightEdge>85){
                        var outline=await SquadLabels.Compare(bw,w,x-x0,y-y0,n*pitch-1,63,true).ConfigureAwait(false);
                        if(outline.Name.Length==n&&outline.Score>=.68&&outline.Gap>=.18)outlined.Add(outline);
                    }
                    continue;
                }
                if(n>=2){
                    var v=await SquadLabels.Compare(bw,w,x-x0,y-y0,n*pitch-1,63,true).ConfigureAwait(false);
                    if(v.Name.Length==n)votes.Add(v);
                }
                break;
            }
        }
        var name=CompactName(stars,votes);
        if(name==""&&outlined.Count==4){
            var other=CompactName(stars,outlined);
            if(other!=""&&votes.All(v=>v.Score<.59||v.Gap<.125||v.Name==other)&&
               !BossGuide.Actors.Keys.Any(v=>v.Length>other.Length&&v.StartsWith(other,StringComparison.Ordinal))&&
               await CheckCompactBand(bw,w,540-x0,463-y0,other).ConfigureAwait(false))name=other;
        }
        if(name==""&&outlined.Count==0)
            name=await CheckPaleTitle(bw,w,540-x0,463-y0,stars,votes).ConfigureAwait(false);
        return new("获得或进阶",name==""?Array.Empty<string>():new[]{name},name!="");
    }
}
