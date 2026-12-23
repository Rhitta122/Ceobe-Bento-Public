namespace Tide;

// A batch of independent lines from ONE already classified screen. Retain coordinates
// until the last step so a wrapped title cannot be assigned to its neighbour.
internal static class LabelSheet {
    internal static async Task<string[]> Read(BitmapSource frame,Int32Rect[] cells,bool cyan=false,bool bright=false){
        if(cells.Length is <1 or >24)return Array.Empty<string>();
        var result=new string[cells.Length];Array.Fill(result,"");
        try{
            if(frame.Format!=PixelFormats.Bgra32&&frame.Format!=PixelFormats.Pbgra32&&frame.Format!=PixelFormats.Bgr32)
                frame=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
            const int stride=448,pitch=72;
            int height=cells.Length*pitch;
            var pixels=new byte[height*stride];Array.Fill(pixels,(byte)255);
            for(int i=0;i<cells.Length;i++){
                var r=cells[i];
                if(r.X<0||r.Y<0||r.Width<8||r.Height<6||r.X+r.Width>frame.PixelWidth||r.Y+r.Height>frame.PixelHeight)continue;
                double factor=Math.Min((stride-36d)/r.Width,(cyan?34d:46d)/r.Height);
                var region=new CroppedBitmap(frame,r);
                var tile=new TransformedBitmap(region,new ScaleTransform(factor,factor));
                int w=tile.PixelWidth,h=tile.PixelHeight;
                var buf=new byte[w*h*4];tile.CopyPixels(buf,4*w,0);
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    int k=(y*w+x)*4,b=buf[k],g=buf[k+1],red=buf[k+2];
                    int lum=cyan?(Math.Min(b,g)-red-25)*2:(Math.Min(red,Math.Min(g,b))-82)*3;
                    if(bright)lum=(g-48)*2;
                    pixels[(i*pitch+(pitch-h)/2+y)*stride+x+16]=(byte)(255-Math.Clamp(lum,0,255));
                }
            }
            var page=BitmapSource.Create(stride,height,96,96,PixelFormats.Gray8,null,pixels,stride);page.Freeze();
            var words=await LocalVision.Read(page).ConfigureAwait(false);
            for(int i=0;i<cells.Length;i++){
                var hits=words.Where(z=>z.y>=i*pitch+2&&z.y+z.h<=(i+1)*pitch-2&&z.h>=10).OrderBy(z=>z.x).ToArray();
                if(hits.Length==0||hits.Max(z=>z.y+z.h/2)-hits.Min(z=>z.y+z.h/2)>9)continue;
                result[i]=string.Concat(hits.Select(z=>z.text));
            }
        }catch(Exception ex)when(ex is not OutOfMemoryException){ /* existing page and single-line paths remain available */ }
        return result;
    }
}
