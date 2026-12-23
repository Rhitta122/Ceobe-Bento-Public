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
}
