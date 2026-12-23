using Bento.Strategy;
namespace Tide;

internal static class BagGrid {
    // A scrolled inventory no longer shows its heading. Require a white down
    // arrow, two rows of item-coloured headings and separate inventory columns.
    // Only return rectangles. A match must still resolve to a unique full name.
    internal static Int32Rect[] Scrolled(BitmapSource input,Box[] words){
        if((!Catalog.Sui&&Catalog.Topic!="blackflow")||words.Length<16||words.Any(b=>b.text.Contains("确认")||b.text.Contains("请选择")))return Array.Empty<Int32Rect>();
        var direct=Locate(input,words);
        if(direct.Length!=0)return direct;
        // In a framed replay the dark inventory footer can end above a bright
        // subtitle margin. Require consistent edges before rescaling. Recheck
        // all normal arrow and grid evidence inside the derived viewport.
        int w=input.PixelWidth,h=input.PixelHeight;
        var small=new TransformedBitmap(input,new ScaleTransform(320d/w,180d/h));
        var gray=new FormatConvertedBitmap(small,PixelFormats.Gray8,null,0);
        var b=new byte[320*180];gray.CopyPixels(new Int32Rect(0,0,320,180),b,320,0);
        (int l,int r,int n) Band(int y){
            int l=320,r=-1,n=0;
            for(int x=0;x<320;x++)if(b[y*320+x]<95){l=Math.Min(l,x);r=x;n++;}
            return(l,r,n);
        }
        for(int y=170;y>142;y--){
            var row=Band(y);int width=row.r-row.l+1;
            if(width is <229 or >294||row.l<3||row.r>316||row.n<width*.87||Band(y+2).n>110)continue;
            var above=Band(y-12);
            if(Math.Abs(above.l-row.l)>2||Math.Abs(above.r-row.r)>2||above.n<width*.67)continue;
            int x0=row.l*w/320,span=width*w/320,height=span*9/16,top=(y+1)*h/180-height;
            if(top<0||span<720)continue;
            var rect=new Int32Rect(x0,top,span,height);
            var crop=new CroppedBitmap(input,rect);crop.Freeze();
            var local=words.Where(z=>z.x>=x0&&z.x<x0+span&&z.y>=top&&z.y<top+height).Select(z=>z with{x=z.x-x0,y=z.y-top}).ToArray();
            var cells=Locate(crop,local);
            if(cells.Length<7)continue;
            return cells.Select(z=>new Int32Rect(z.X+x0,z.Y+top,z.Width,z.Height)).ToArray();
        }
        return direct;
    }
    static Int32Rect[] Locate(BitmapSource input,Box[] words){
        if(words.Length==0||words.Any(b=>b.text.Contains("请选择")||b.text.Contains("确认购买")||
           b.text.Contains("投资系统")||b.text.Contains("确认出售")||b.text.Contains("确认招募")))return Array.Empty<Int32Rect>();
        int w=input.PixelWidth,h=input.PixelHeight;
        var scaled=new TransformedBitmap(input,new ScaleTransform(1280d/w,720d/h));
        var mono=new FormatConvertedBitmap(scaled,PixelFormats.Gray8,null,0);
        var buf=new byte[148*111];
        mono.CopyPixels(new Int32Rect(105,601,148,111),buf,148,0);
        int Pin(int x,int y)=>buf[148*y+x]>150?1:0;
        bool Arrow(int x,int y,int len){
            int stem=0,side=0,arm=0;
            for(int i=0;i<=len;i++){
                stem+=Pin(x,y-i);
                if(i>len/2)side+=Pin(x-6,y-i)+Pin(x+6,y-i);
                if(i>=2&&i<=10){
                    int z=y-i;
                    arm+=Math.Max(Pin(x-i,z),Math.Max(Pin(x-i,z-2),Pin(x-i,z+2)));
                    arm+=Math.Max(Pin(x+i,z),Math.Max(Pin(x+i,z-2),Pin(x+i,z+2)));
                }
            }
            if(stem<len-1||side>2||arm<14)return false;
            int label=0,blank=0;
            for(int i=-15;i<=15;i++){
                blank+=Pin(x+i,y+4);
                for(int j=9;j<=19;j++)label+=Pin(x+i,y+j);
            }
            return blank<6&&label is >=25 and <260;
        }
        bool found=false;
        for(int y=37;y<88&&!found;y++)for(int x=20;x<127;x++){
            if(Pin(x,y)==0||Pin(x,y-13)==0||Pin(x,y+3)!=0)continue;
            if(Arrow(x,y,17)){found=true;break;}
        }
        // A pillarboxed replay can put the arrow outside its usual gutter.
        // Accept that only with a complete three-column grid and a footer.
        if(!found&&!words.Any(b=>b.y>=.89*h&&((b.x>=.38*w&&
            RelicNames.Fold(b.text) is "思绪" or "干员" or "编队" or "密文板" or "通宝")||
            b.x<.24*w&&b.text=="收起")))return Array.Empty<Int32Rect>();
        var bg=new FormatConvertedBitmap(scaled,PixelFormats.Bgra32,null,0);
        var plane=new byte[1280*630*4];bg.CopyPixels(new Int32Rect(0,0,1280,630),plane,5120,0);
        var strips=new List<(int col,int y,Int32Rect rect)>();
        for(int col=0;col<3;col++){
            int first=new[]{153,539,862}[col],end=new[]{475,792,1200}[col];
            int start=-1,last=-1,lo=end,hi=0;
            for(int j=26;j<635;j++){
                int n=0,left=end,right=0;
                if(j<630)for(int i=first;i<end;i++){
                    int k=4*(j*1280+i),r=plane[k+2],g=plane[k+1],b=plane[k];
                    if(g>95&&g-r>42&&b-r>13&&Math.Abs(g-b)<96){
                        n++;left=Math.Min(left,i);right=i;
                    }
                }
                if(n>=4){
                    if(start<0)start=j;
                    lo=Math.Min(lo,left);hi=Math.Max(hi,right);last=j;
                }else if(start>=0&&j-last>3){
                    if(last-start is >=9 and <=23&&hi-lo is >=25 and <=263&&lo-first<=(col==0?127:108)){
                        int l=(lo-5)*w/1280,t=(start-3)*h/720;
                        strips.Add((col,(start+last)/2,new Int32Rect(l,t,(hi+7)*w/1280-l,(last+5)*h/720-t)));
                    }
                    start=-1;lo=end;hi=0;
                }
            }
        }
        var paired=strips.Where(z=>strips.Any(a=>a.col!=z.col&&Math.Abs(a.y-z.y)<6)).ToArray();
        if(paired.Length<4||!paired.Any(a=>paired.Any(b=>a.col==b.col&&Math.Abs(a.y-b.y) is >=88 and <=147)))return Array.Empty<Int32Rect>();
        if(!found){
            var aligned=paired.Where(a=>a.col==0&&paired.Where(b=>Math.Abs(a.y-b.y)<6)
                .Select(b=>b.col).Distinct().Count()==3).ToArray();
            if(aligned.Length<2||paired.Length<8||!paired.Any(a=>paired.Any(b=>b.y-a.y is >=88 and <=147&&
                paired.Any(c=>Math.Abs(c.y-2*b.y+a.y)<7&&c.y>b.y))))return Array.Empty<Int32Rect>();
        }
        return strips.Where(z=>paired.Any(a=>Math.Abs(a.y-z.y)<6||
            a.col==z.col&&Math.Abs(a.y-z.y) is >=88 and <=147)).OrderBy(z=>z.y/9).ThenBy(z=>z.col)
            .Take(24).Select(z=>z.rect).ToArray();
    }
}
