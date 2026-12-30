namespace Tide;

// Diagnostic only, full-screen 16:10 and 16:9. Match names against this theme's
// catalog. No raw OCR, account identifiers or game images in the output.
internal static class MarketReplay {
    internal static object? Read(BitmapSource src){
        double ratio=src.PixelWidth/(double)src.PixelHeight;
        if(Catalog.Topic!="blackflow"||src.PixelWidth<640||
            Math.Min(Math.Abs(ratio-1.6),Math.Abs(ratio-16d/9))>.035)return null;
        double scale=src.PixelHeight/480d;
        int offset=(int)Math.Round((src.PixelWidth-768*scale)/2);
        int X(int v)=>(int)Math.Round(v*scale);
        Int32Rect R(int x,int y,int w,int h)=>new(X(x)+offset,X(y),X(w),X(h));
        int? Dig(int x,int y,int w,int h,int limit)=>TillDigits.Read(src,R(x,y,w,h),limit);
        var names=Catalog.Items.Where(i=>i.type=="零件").Select(i=>i.name).Distinct().ToArray();
        var words=Task.Run(()=>LocalVision.Read(src)).GetAwaiter().GetResult();
        string Text(int x,int y,int w,int h)=>string.Concat(words.Where(q=>
            q.x+q.w/2>=X(x)+offset&&q.x+q.w/2<X(x+w)+offset&&q.y+q.h/2>=X(y)&&q.y+q.h/2<X(y+h))
            .OrderBy(q=>q.x).Select(q=>q.text)).Replace(" ","");
        string? Match(string value)=>names.SingleOrDefault(n=>value==n);
        var ask=Text(365,272,239,30);
        var title=Match(Text(279,112,179,35));
        bool Sold(int x,int y){
            if(Text(x+20,y+45,80,33).Contains("售罄"))return true;
            var crop=new CroppedBitmap(src,R(x+41,y+53,34,17));
            int sw=crop.PixelWidth,sh=crop.PixelHeight,tw=sw+24,th=sh+16;
            var bgra=new byte[sw*sh*4];crop.CopyPixels(bgra,sw*4,0);
            var paper=Enumerable.Repeat((byte)255,tw*th*4).ToArray();
            for(int i=0;i<sw*sh;i++){
                int gray=bgra[i*4+1];
                int k=((i/sw+8)*tw+i%sw+12)*4;
                paper[k]=paper[k+1]=paper[k+2]=(byte)Math.Clamp(255-4*(gray-53),0,255);
            }
            var ink=BitmapSource.Create(tw,th,96,96,PixelFormats.Bgra32,null,paper,tw*4);
            var enlarged=new TransformedBitmap(ink,new ScaleTransform(1.75,1.75));
            enlarged.Freeze();
            return string.Concat(Task.Run(()=>LocalVision.Read(enlarged)).GetAwaiter().GetResult()
                .Select(q=>q.text)).Replace(" ","")=="售罄";
        }
        var slots=new List<object>();
        for(int j=0;j<2;j++)for(int k=0;k<4;k++){
            if(j==k&&k==0||j==1&&k==3)continue;
            int x=246+124*k,y=102+128*j;
            var item=Match(Text(x,y,116,25));
            var price=Dig(x+80,y+95,35,26,2);
            slots.Add(new{slot=j*4+k,item,sold=Text(x+20,y+45,80,33).Contains("售罄")||
                item!=null&&price==null&&title==null&&Sold(x,y),price});
        }
        var quote=System.Text.RegularExpressions.Regex.Match(ask,@"(\d{1,3})购买");
        return new{wallet=Dig(693,11,55,20,4),title,question=title!=null&&ask.Contains("购买"+title),
            quoted=quote.Success?(int?)int.Parse(quote.Groups[1].Value):null,confirm=Text(508,303,165,35).Contains("确认购买"),
            slots};
    }
}
