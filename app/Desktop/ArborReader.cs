namespace Tide;

// A preview is a proposal for the selected page. It owns no journal, inventory or balances.
internal sealed record ArborReading(int? Fee,ArborSlot?[] Slots);
internal static class ArborReader
{
    const int W=1280,H=720;
    // Match only whole printed titles, including repeated names in separate places.
    static string Key(string text)=>System.Text.RegularExpressions.Regex.Replace(text,"[\\s《》〈〉<>·•．.。:：—_－-]","");
    static readonly Lazy<Dictionary<string,string>> Vocabulary=new(()=>GardenData.Items.Value.Select(x=>x.name)
        .Append("票券").Distinct().GroupBy(Key).Where(x=>x.Key.Length>=2&&x.Count()==1)
        .ToDictionary(x=>x.Key,x=>x.Single(),StringComparer.Ordinal));
    static string? Title(string s){
        var key=Key(s);
        var names=Vocabulary.Value;
        if(names.TryGetValue(key,out string? found))return found;
        // A printed separator between two words may be read as a long horizontal stroke.
        if(key.IndexOfAny(new[]{'一','“','”'})<0)return null;
        var q=names.Values.Where(x=>x.Contains('-')&&Key(x.Replace('-','一'))==key.Replace('“','一').Replace('”','一')).Take(2).ToArray();
        return q.Length==1?q[0]:null;
    }
    static int Score(byte[] p,int x,int y,int w,int h,Func<int,int,int,int> signal){
        int total=0;
        for(int dy=y;dy<y+h;dy++)for(int dx=x;dx<x+w;dx++){
            int i=(dy*W+dx)*4;
            total+=signal(p[i],p[i+1],p[i+2]);
        }
        return total/(w*h);
    }
    // The game can move the shelf without resizing the window. Measure two independent
    // title rows; the fourth and first right edges set the horizontal scale.
    static BitmapSource Register(BitmapSource img,ref byte[] p){
        byte[] pixels=p;
        bool Blue(int x,int y){
            int i=(y*W+x)*4;int b=pixels[i];
            return b>=150&&b-pixels[i+2]>35&&b-pixels[i+1]>26;
        }
        int[] Row(int begin,int end,int need,int count,out double cy){
            cy=0;int[]? found=null;int start=-1;
            for(int y=begin;y<=end;y++){
                int a=0;
                if(y<end)for(int x=350;x<1240;x++)if(Blue(x,y))a++;
                if(a>need){if(start<0)start=y;continue;}
                int t=start;start=-1;
                if(t<=begin||y>=end||y-t is <21 or >46)continue;
                var bars=new List<int>();
                int left=-1,right=-1;
                for(int x=304;x<W+6;x++){
                    int n=0;
                    if(x<W)for(int j=t+3;j<y-3;j++)if(Blue(x,j))n++;
                    if(n*10>=(y-t-6)*3){
                        if(left<0)left=x;
                        right=x+1;
                    }else if(left>=0&&x-right>=5){
                        if(right-left is >=132 and <=212)bars.Add(right);
                        left=-1;
                    }
                }
                if(bars.Count!=count)continue;
                if(found!=null)return Array.Empty<int>();
                cy=(t+y)*.5;found=bars.ToArray();
            }
            return found??Array.Empty<int>();
        }
        var ends=Row(120,250,380,4,out double up);
        if(ends.Length!=4)return img;
        var bottom=Row(313,460,170,2,out double down);
        if(bottom.Length!=2)return img;
        double scale=(ends[3]-ends[0])/592d;
        if(scale is <.82 or >1.095||Math.Abs(211*scale-down+up)>=3)return img;
        for(int i=0;i<4;i++)if(Math.Abs(ends[i]-ends[0]-197*scale*i)>=3||
            (i<2&&Math.Abs(bottom[i]-ends[i])>=3))return img;
        if(Math.Abs(ends[0]-610)<=2&&Math.Abs(ends[3]-1202)<=2&&
           Math.Abs(up-195)<2&&Math.Abs(down-406)<2)return img;
        double dx=(ends[0]+bottom[0])*.5-610*scale;
        double dy=(up+down)*.5-300.5*scale;
        if(dx+270*scale<0||dx+1210*scale>=W-1||dy+132*scale<0||dy+590*scale>=H-1)return img;
        byte[] resized=new byte[p.Length];
        for(int y=132;y<=590;y++){
            double fy=dy+y*scale;
            int top=(int)fy;double sy=fy-top;
            for(int x=270;x<=1210;x++){
                double fx=dx+x*scale;
                int left=(int)fx;double sx=fx-left;
                int a=(top*W+left)*4,b=(y*W+x)*4;
                // Preserve the thin strokes of the small refresh quote.
                if(x<410){
                    int at=((int)Math.Round(fy)*W+(int)Math.Round(fx))*4;
                    resized[b]=pixels[at];resized[b+1]=pixels[at+1];resized[b+2]=pixels[at+2];resized[b+3]=255;
                    continue;
                }
                for(int c=0;c<3;c++){
                    int t=a+c,d=t+4*W;
                    resized[b+c]=(byte)Math.Round((pixels[t]*(1-sx)+pixels[t+4]*sx)*(1-sy)+(pixels[d]*(1-sx)+pixels[d+4]*sx)*sy);
                }
                resized[b+3]=255;
            }
        }
        p=resized;
        var normalized=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,p,W*4);
        normalized.Freeze();return normalized;
    }
    static int FeeInk(byte[] p,int x,int y){
        int i=(y*W+x)*4;
        return Math.Min(p[i],Math.Min(p[i+1],p[i+2]));
    }
    static int? Refresh(byte[] p,string raw){
        // Locate minus separately. Do not read a partial price or the top right balance.
        int x0=-1,x1=-1;
        for(int x=348;x<=359;x++){
            bool lit=false;
            for(int y=159;y<=164;y++)if(FeeInk(p,x,y)>=117)lit=true;
            if(lit){if(x0<0)x0=x;x1=x;}
        }
        if(x0<347||x1-x0 is <2 or >6)return null;
        int left=x1+1,width=389-left,height=22;
        var nums=new List<int>();
        foreach(int edge in new[]{104,106,108,110,112,114}){
            byte[] buf=new byte[width*height*4];
            for(int i=0;i<width*height;i++){
                int x=left+i%width,y=149+i/width;
                int d=Math.Clamp((int)((p[(y*W+x)*4+1]-edge)*3.7),0,255);
                buf[i*4]=buf[i*4+1]=buf[i*4+2]=(byte)d;buf[i*4+3]=255;
            }
            var tile=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,buf,width*4);
            int? q=TillDigits.Read(tile,new Int32Rect(0,0,width,height),2);
            if(q.HasValue)nums.Add(q.Value);
        }
        var mark=System.Text.RegularExpressions.Regex.Match(raw,"^[一—－-]([0-9]{1,2})$");
        if(nums.Count<2||nums.Distinct().Count()!=1)return null;
        if(raw.Length>0&&raw!=nums[0].ToString()&&(!mark.Success||mark.Groups[1].Value!=nums[0].ToString()))return null;
        return nums[0];
    }
    // The game dims unaffordable offers and already sold items independently.
    // Only use a printed number with a clear left divider and at least two
    // agreeing contrast cuts. This is not evidence of a debit or of ownership.
    static int? LowContrast(byte[] p,int x,int y,bool sold){
        int l=sold?131:48;
        if(Score(p,x+140,y+155,5,32,(b,g,r)=>Math.Min(b,Math.Min(g,r))>l+8?100:0)>3)return null;
        const int w=38,h=39;
        var rect=new Int32Rect(0,0,w,h);
        int? result=null;int matches=0;
        for(int offset=0;offset<=12;offset+=4){
            var buf=new byte[w*h*4];
            for(int i=0;i<w*h;i++){
                int a=((y+153+i/w)*W+x+143+i%w)*4;
                int v=Math.Min(p[a],Math.Min(p[a+1],p[a+2]));
                buf[4*i]=buf[4*i+1]=buf[4*i+2]=(byte)Math.Clamp((v-l-offset)*(sold?17:8)+117,0,255);
                buf[4*i+3]=255;
            }
            var tile=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,buf,w*4);
            if(TillDigits.Read(tile,rect,2) is not int n)continue;
            if(result!=null&&n!=result)return null;
            result=n;matches++;
        }
        return matches>=2?result:null;
    }
    // Discount cards shift the life symbol left. Isolate the single full-size
    // digit after the strike; never reuse the crossed-out amount as a quote.
    static int? Discounted(byte[] p,int x,int y,bool sold){
        int Ink(int u,int v)=>FeeInk(p,x+u,y+v);
        int width=0,right=0;
        for(int v=168;v<=172;v++){
            int start=113;
            for(int u=start;u<=159;u++){
                int ink=Ink(u,v);
                if(ink<(sold?153:114)||ink>210){start=u+1;continue;}
                if(u-start+1>width){width=u-start+1;right=u;}
            }
        }
        if(width is <20 or >38||right is <146 or >158)return null;
        int left=178,last=0,top=190,bottom=0;
        for(int v=154;v<=188;v++)for(int u=right-4;u<=177;u++){
            if(Ink(u,v)<211)continue;
            if(bottom>0&&v>bottom+1)return null;
            left=Math.Min(left,u);last=Math.Max(last,u);
            top=Math.Min(top,v);bottom=Math.Max(bottom,v);
        }
        if(left-right is <3 or >9||left<153||last is <170 or >176||last-left is <8 or >23||
           top is <155 or >159||bottom is <183 or >187)return null;
        for(int u=left;u<=last;u++){
            int v=top;
            while(v<=bottom&&Ink(u,v)<211)v++;
            if(v>bottom)return null;
        }
        const int w=32,h=39;
        byte[] buf=new byte[w*h*4];
        int? result=null;int votes=0;
        for(int edge=sold?161:100,pass=0;pass<4;pass++,edge+=sold?8:16){
            for(int k=0;k<w*h;k++){
                int u=148+k%w;
                int l=u>right+1&&u<=177?Ink(u,153+k/w):0;
                buf[k*4]=buf[k*4+1]=buf[k*4+2]=(byte)Math.Clamp((l-edge)*6+116,0,255);
                buf[k*4+3]=255;
            }
            var tile=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,buf,w*4);
            if(TillDigits.Read(tile,new Int32Rect(0,0,w,h),1) is not int n)continue;
            if(result!=null&&result!=n)return null;
            result=n;votes++;
        }
        return votes>=2?result:null;
    }
    static BitmapSource? Fit(BitmapSource src){
        if(src.PixelWidth<945||src.PixelHeight<536||Math.Abs(src.PixelWidth*9.0/src.PixelHeight-16)>.05)return null;
        if(src.Format!=PixelFormats.Bgra32)src=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        if(src.PixelWidth!=W||src.PixelHeight!=H)src=new TransformedBitmap(src,
            new ScaleTransform(W/(double)src.PixelWidth,H/(double)src.PixelHeight));
        return src.PixelWidth==W&&src.PixelHeight==H?src:null;
    }
    const int CW=214,CH=52,N=6;
    sealed record Strip(int x,int y,int w,int h,int threshold,double boost);
    static BitmapSource Sheet(byte[] b,List<Strip> all,int cols){
        int w=cols*CW*2,h=((all.Count+cols-1)/cols)*CH*2;
        var data=new byte[w*h*4];Array.Fill(data,(byte)255);
        for(int i=0;i<all.Count;i++){
            var p=all[i];int x0=(i%cols)*CW*2+CW-p.w,y0=(i/cols)*CH*2+CH-p.h;
            for(int r=0;r<p.h*2;r++)for(int c=0;c<p.w*2;c++){
                int src=((p.y+r/2)*W+p.x+c/2)*4;
                int z=(int)(p.boost*(Math.Min(b[src+1],b[src+2])-p.threshold));
                int dst=((y0+r)*w+x0+c)*4;
                byte val=(byte)Math.Clamp(126-z,0,255);
                data[dst]=data[dst+1]=data[dst+2]=val;
            }
        }
        var sheet=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,data,w*4);
        sheet.Freeze();return sheet;
    }
    static async Task<string[]> Lines(BitmapSource sheet,int cols,int n){
        var words=await LocalVision.Read(sheet).ConfigureAwait(false);
        return Enumerable.Range(0,n).Select(i=>string.Concat(words.Where(z=>
            (int)((z.x+z.w*.5)/(CW*2))==i%cols&&(int)((z.y+z.h*.5)/(CH*2))==i/cols).OrderBy(z=>z.x).Select(z=>z.text))).ToArray();
    }

    internal static async Task<ArborReading?> Inspect(BitmapSource input){
        if(!Catalog.Sui||Fit(input) is not {} img)return null;
        var p=new byte[W*H*4];img.CopyPixels(p,W*4,0);
        img=Register(img,ref p);
        if(Score(p,299,175,97,34,(b,g,r)=>g-r>46?100:0) is <30 or >68)return null;
        var strips=new List<Strip>();var sold=new bool[N];var prices=new int?[N];var faint=new int?[N];var band=new bool[N];
        for(int i=0;i<N;i++){
            int x=427+i%4*197,y=177+i/4*211;
            int title=Score(p,x+8,y+5,164,27,(b,g,r)=>b-r>94?100:0);
            int foot=Score(p,x+10,y+156,42,28,(b,g,r)=>g);
            int dim=Score(p,x+8,y+5,164,27,(b,g,r)=>b-r is >=44 and <=90?100:0);
            int mid=Score(p,x+7,y+86,16,23,(b,g,r)=>g);
            // Require the whole row to be legible. Dark red prices alone never mean sold.
            if(title>=53&&foot<=54&&mid>=166)sold[i]=false;
            else if(dim>=55&&foot is >=99 and <=139&&mid is >=147 and <=185)sold[i]=true;
            else return null;
            if(sold[i]){
                // A stable translucent horizontal stripe with a sharp top AND bottom
                // on both edges is different from a red unaffordable price.
                bool Edge(int offset){
                    int At(int y0)=>Score(p,x+offset,y+y0,14,3,(b,g,r)=>g);
                    return At(77)-At(88)>=27&&At(117)-At(107)>=20;
                }
                band[i]=Edge(8)&&Edge(160);
            }
            strips.Add(new(x+6,y+2,173,29,sold[i]?160:140,1.6));
            strips.Add(sold[i]?new(x+6,y+2,171,29,174,3.6):new Strip(x+6,y+2,173,29,161,2.5));
            strips.Add(sold[i]?new(x+54,y+84,75,27,109,3):new Strip(x+6,y+2,173,29,130,1.6));
            strips.Add(sold[i]?new(x+7,y+3,171,25,183,5.5):new Strip(x+107,y+155,76,36,128,1.9));
            var rect=new Int32Rect(x+143,y+153,38,39);
            if(Score(p,x+84,y+155,45,33,(b,g,r)=>b-r>40&&g-r>28?100:0)>=24){
                if(!sold[i]||band[i])prices[i]=Discounted(p,x,y,sold[i]);
            }else if(!sold[i]&&Score(p,x+105,y+158,28,29,(b,g,r)=>b-r>40&&g-r>28?100:0)>=15){
                // Black divider separates the life symbol from the number. Reject a clipped tens digit.
                if(Score(p,x+140,y+155,5,32,(b,g,r)=>Math.Min(b,Math.Min(g,r))>145?100:0)<3)
                    {prices[i]=TillDigits.Read(img,rect,2);faint[i]=TillDigits.Read(img,rect,2,true);}
            }else if(sold[i]?band[i]:
                Score(p,x+106,y+154,72,35,(b,g,r)=>r-g>=34?100:0)>16&&
                Score(p,x+110,y+157,26,28,(b,g,r)=>Math.Min(r,Math.Min(g,b))>76?100:0) is >=15 and <=68)
                prices[i]=LowContrast(p,x,y,sold[i]);
        }
        for(int x=821;x<1100;x+=197)if(Score(p,x+9,393,158,26,(b,g,r)=>b-r>49?100:0)>30)return null;
        strips.Add(new(333,176,63,32,67,1.7));
        strips.Add(new(349,149,33,21,133,5.0));
        strips.Add(new(618,9,96,34,183,2.2));
        strips.Add(new(281,175,119,34,107,1.5));
        var token=await Lines(Sheet(p,strips,4),4,strips.Count).ConfigureAwait(false);
        if(token[24]!="刷新"&&token[27]!="刷新")return null;
        var seats=new ArborSlot?[8];
        for(int i=0;i<N;i++){
            var labels=new[]{Title(token[4*i]),Title(token[4*i+1]),Title(token[4*i+(sold[i]?3:2)])}.OfType<string>().Distinct().ToList();
            if(labels.Count!=1)continue;
            int state=sold[i]?(token[4*i+2]=="售罄"||band[i]?2:0):1;
            if(!sold[i]&&faint[i] is int candidate){
                if(prices[i]==null&&token[4*i+3]==candidate.ToString())prices[i]=candidate;
                else if(prices[i]!=candidate)prices[i]=null;
            }
            seats[i]=new(labels[0],prices[i],state);
        }
        return seats.Count(x=>x!=null)>=3?new(Refresh(p,token[25]),seats):null;
    }
}
