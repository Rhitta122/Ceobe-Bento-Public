namespace Tide;

// The fast header OCR is advisory. A separate high-contrast crop must agree before a number is shown.
// Neither view is passed to the map or roster parser.
internal static class IceCount{
    internal static async Task<Box[]> Panel(BitmapSource frame,bool contrast=false){
        if(frame.PixelHeight<448||Math.Abs(frame.PixelWidth/(double)frame.PixelHeight-16d/9)>.018)return Array.Empty<Box>();
        try{
            int x=(int)Math.Round(frame.PixelWidth*358/854d),y=(int)Math.Round(frame.PixelHeight*5/480d);
            int w=(int)Math.Round(frame.PixelWidth*78/854d),h=(int)Math.Round(frame.PixelHeight*32/480d);
            double scale=(contrast?192d:264d)/w;
            BitmapSource crop=new CroppedBitmap(frame,new Int32Rect(x,y,w,h));
            if(contrast){
                var buf=new byte[w*h*4];if(crop.Format!=PixelFormats.Bgra32)crop=new FormatConvertedBitmap(crop,PixelFormats.Bgra32,null,0);
                crop.CopyPixels(buf,w*4,0);
                for(int i=0;i<buf.Length;i+=4){
                    int gray=Math.Min(buf[i],Math.Min(buf[i+1],buf[i+2]));
                    byte v=(byte)(255-Math.Clamp((gray-105)*3,0,255));
                    buf[i]=buf[i+1]=buf[i+2]=v;buf[i+3]=255;
                }
                crop=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,buf,w*4);
            }
            var zoom=new TransformedBitmap(crop,new ScaleTransform(scale,scale));
            zoom.Freeze();
            var words=await LocalVision.Read(zoom).ConfigureAwait(false);
            return words.Select(t=>new Box(t.text,x+t.x/scale,y+t.y/scale,t.w/scale,t.h/scale)).ToArray();
        }catch(Exception e)when(e is not OutOfMemoryException){return Array.Empty<Box>();}
    }
}
