namespace Tide;

// Tiny colored counters disappear in general page OCR. Look for the two crests,
// then normalize *only* the band, independently of the moving graph beneath it.
internal sealed partial class HeaderGlyphs {
    readonly int w,h; readonly byte[] rgb;
    internal readonly record struct Part(int X,int Y,int W,int H,int Area) {
        internal double C=>X+.5*W;
        internal double M=>Y+.5*H;
        internal int R=>X+W;
    }
    HeaderGlyphs(BitmapSource frame,double portion=.104){
        double scale=1080d/frame.PixelHeight;
        var strip=new CroppedBitmap(frame,new Int32Rect(0,0,frame.PixelWidth,(int)Math.Ceiling(frame.PixelHeight*portion)));
        var src=new TransformedBitmap(strip,new ScaleTransform(scale,scale));
        w=src.PixelWidth;h=src.PixelHeight;rgb=new byte[w*h*4];
        new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0).CopyPixels(rgb,w*4,0);
    }
    // A bright stripe that passes under the normal glyph baseline is
    // foreign ink. Count aligned columns on the two sides of that baseline.
    // Only the affected counter is withheld. The count never creates a value.
    internal static bool CrossesCounter(byte[] data,int width,int height,
            int left,int right,int start,int seam,int finish,bool interior=false){
        if(left<0||right>width||right-left<16||start<0||start>=seam||finish>height||
           finish-seam<3||data.Length/4<width*height)return false;
        int above=seam-start,below=finish-seam;
        int columns=0,under=0,run=0,longest=0;
        for(int x=left;x<right;x++){
            int high=0,low=0;bool inside=false;
            for(int y=start;y<finish;y++){
                int pos=(y*width+x)*4;
                if(Math.Min(data[pos],Math.Min(data[pos+1],data[pos+2]))<135)continue;
                if(y<seam){
                    high++;
                    if(2*(y-start)<above)inside=true;
                }else low++;
            }
            under+=low;
            if(low*3>=below&&high*4>=above&&(!interior||inside)){
                columns++;longest=Math.Max(longest,++run);
            }else run=0;
        }
        return columns>=Math.Max(3,(right-left)/24)&&longest>=2&&under*16>=(right-left)*below;
    }
    int Ink(int p,int channel){
        int b=rgb[p*4],g=rgb[p*4+1],r=rgb[p*4+2];
        return channel switch {
            1=>Math.Min(r-b,(g-b)*5/4),2=>b-r,
            3=>r<76&&b>80&&g>b-27?g:0,
            _=>Math.Min(r,Math.Min(g,b))
        };
    }
    List<Part> Groups(int x1,int y1,int x2,int y2,int ch,int cut,bool dark=false){
        x1=Math.Max(0,x1);y1=Math.Max(0,y1);x2=Math.Min(x2,w);y2=Math.Min(y2,h);
        var all=new List<Part>();
        if(x2<=x1||y2<=y1)return all;
        int stride=x2-x1+2;var bits=new bool[(y2-y1+2)*stride];
        for(int y=y1;y<y2;y++)for(int x=x1;x<x2;x++)
            bits[(y-y1+1)*stride+x-x1+1]=dark?Ink(y*w+x,ch)<cut:Ink(y*w+x,ch)>cut;
        var stack=new int[bits.Length];
        for(int i=stride+1;i<bits.Length-stride;i++){
            if(!bits[i])continue;
            int l=w,t=h,r=0,b=0,total=1;
            bits[i]=false;stack[0]=i;
            for(int j=0;j<total;j++){
                int p=stack[j],x=p%stride+x1-1,y=p/stride+y1-1;
                l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x);b=Math.Max(b,y);
                for(int yy=-stride;yy<=stride;yy+=stride)for(int xx=-1;xx<=1;xx++){
                    int k=p+yy+xx;if(!bits[k])continue;
                    bits[k]=false;stack[total++]=k;
                }
            }
            if(total>=8)all.Add(new(l,t,r-l+1,b-t+1,total));
        }
        return all;
    }
    const int W=7,H=10;
    record Shape(int D,double Aspect,double[] V);
    static readonly Lazy<List<Shape>> Fonts=new(Build);
    static double[] Normalize(double[] data){
        double mag=Math.Sqrt(data.Sum(t=>t*t));
        return data.Select(t=>t/Math.Max(.01,mag)).ToArray();
    }
    static List<Shape> Build(){
        var bank=new List<Shape>();
        foreach(string font in new[]{"Bahnschrift","Segoe UI","Arial","Calibri","Microsoft YaHei UI"})
        foreach(var weight in new[]{FontWeights.Normal,FontWeights.Bold}){
            var type=new Typeface(new FontFamily(font),FontStyles.Normal,weight,FontStretches.Normal);
            if(!type.TryGetGlyphTypeface(out var glyph))continue;
            for(int i=0;i<=9;i++){
                var g=glyph.GetGlyphOutline(glyph.CharacterToGlyphMap['0'+i],100,100);
                var b=g.Bounds;var ink=new double[W*H];
                for(int y=0;y<H;y++)for(int x=0;x<W;x++)
                    ink[y*W+x]=g.FillContains(new Point(b.X+(x+.5)*b.Width/W,b.Y+(y+.5)*b.Height/H))?.5:-.5;
                bank.Add(new(i,b.Width/b.Height,Normalize(ink)));
            }
        }
        try{
            using var src=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Catalog.Base,"vision","meter-shapes.json")));
            foreach(string field in new[]{"counter","life"})foreach(var item in src.RootElement.GetProperty(field).EnumerateObject()){
                var raw=item.Value.Deserialize<double[]>()!;
                if(raw.Length!=W*H+1)continue;
                int key=int.Parse(item.Name);
                bank.Add(new(key,raw[0],raw[1..]));
                if(key==6)bank.Add(new(9,raw[0],raw[1..].Reverse().ToArray()));
            }
        }catch(Exception ex)when(ex is not OutOfMemoryException){}
        return bank;
    }
    int? Digit(Part a,int ch,int cut){
        double ratio=a.W/(double)a.H;
        if(ch==1&&ratio<.51&&a.Area>.54*a.H*a.W)return null;
        if(ratio<.19||ratio>1.03)return null;
        var ink=new double[W*H];
        for(int y=0;y<a.H;y++)for(int x=0;x<a.W;x++){
            double val=Math.Clamp((Ink((a.Y+y)*w+a.X+x,ch)-cut)/125d,-.5,.5);
            for(int j=y*H/a.H;j* a.H<(y+1)*H;j++)for(int i=x*W/a.W;i*a.W<(x+1)*W;i++)
                ink[j*W+i]+=val*(Math.Min((i+1)*a.W,(x+1)*W)-Math.Max(i*a.W,x*W))*(Math.Min((j+1)*a.H,(y+1)*H)-Math.Max(j*a.H,y*H));
        }
        var norm=Normalize(ink);var rank=Enumerable.Repeat(-1d,10).ToArray();
        foreach(var shape in Fonts.Value){
            double score=0;for(int i=0;i<ink.Length;i++)score+=norm[i]*shape.V[i];
            score-=Math.Abs(ratio-shape.Aspect)*.69;
            rank[shape.D]=Math.Max(rank[shape.D],score);
        }
        int best=Array.IndexOf(rank,rank.Max());var lead=rank[best]-rank.Where((_,i)=>i!=best).Max();
        if(ratio<.44&&a.H>=10&&a.Area*1.0/(a.H*a.W)>.32&&rank[1]>.23&&rank[1]>=rank[best]-.025)return 1;
        return rank[best]>=.52&&lead>.064||rank[best]>.74&&lead>.031?best:null;
    }
    List<Part> Lines(int left,int right,double cy,double size,int ch,int cut){
        left=Math.Max(0,left);right=Math.Min(w,right);
        int y1=Math.Max(0,(int)(cy-size*.67)),y2=Math.Min(h,(int)(cy+size*.67));
        var list=new List<Part>();
        int start=-1,hi=-1,lo=h,num=0;
        for(int x=left;x<=right;x++){
            int count=0;
            if(x<right)for(int y=y1;y<y2;y++){
                if(Ink(y*w+x,ch)<=cut)continue;
                if(start<0)start=x;
                lo=Math.Min(lo,y);hi=Math.Max(hi,y);count++;num++;
            }
            if(count>0||start<0)continue;
            var a=new Part(start,lo,x-start,hi-lo+1,num);
            if(a.H>=size*.65&&a.W>=size*.11)list.Add(a);
            start=-1;lo=h;hi=-1;num=0;
        }
        return list;
    }
    // Downsampling can make the upper right stroke of an 8 disappear
    // at every usual reading threshold. Only veto a conflicting 5. Two
    // stacked enclosed spaces must persist at lower levels. A diagonal
    // slash in a zero can split it too, but the two boxes then overlap.
    bool StackedLoops(Part a){
        int l=a.X-4,t=a.Y-4,r=a.R+4,b=a.Y+a.H+4;
        if(l<0||t<0||r>w||b>h||a.H<12||a.W<6)return false;
        bool Split(int cut){
            var inner=Groups(l,t,r,b,0,cut,dark:true).Where(q=>
                q.X>l&&q.Y>t&&q.R<r&&q.Y+q.H<b&&
                3*q.W>=a.W&&7*q.H>=a.H&&19*q.Area>=a.W*a.H&&
                3*Math.Abs(q.C-a.C)<=a.W).OrderBy(q=>q.Y).ToArray();
            if(inner.Length!=2)return false;
            int topEnd=inner[0].Y+inner[0].H, bottomStart=inner[1].Y;
            return topEnd<bottomStart&&topEnd<=a.Y+.6*a.H&&bottomStart>=a.Y+.4*a.H;
        }
        bool low=Split(90),middle=Split(110);
        return low==middle?low:Split(130);
    }
    string? Number(int ch,int cut,double x1,double x2,double cy,double size,bool right=false){
        string? Attempt(int threshold){
            var matches=Lines((int)x1,(int)x2,cy,size,ch,threshold);
            if(size<18.5&&ch==0&&matches.Count>1&&matches[0].W<.7*size&&matches[0].X-x1<.26*size&&matches[0].H>=size*.68)matches.RemoveAt(0);
            if(matches.Count is 0 or >3||matches.Any(a=>a.X<=(int)x1||a.R>=(int)x2||a.H>size*1.28||Math.Abs(a.M-cy)>size*.22))return null;
            if(right&&x2-matches[^1].R>size*.84||matches.Zip(matches.Skip(1),(a,b)=>b.X-a.R).Any(g=>g>size*.5))return null;
            string line="";
            foreach(var a in matches){
                if(Digit(a,ch,threshold) is not int n)return null;
                line+=n;
            }
            return line.Length>1&&line.StartsWith('0')?null:line;
        }
        var readings=new[]{Attempt(cut),Attempt(cut-10),Attempt(cut+10),Attempt(cut+21),Attempt(cut-19)};
        var unique=readings.Where(q=>q!=null).GroupBy(q=>q).Where(g=>g.Count()>=2).ToArray();
        var seen=unique.Length==1?unique[0].Key:null;
        if(ch==0&&right&&cut==154&&seen?.EndsWith('5')==true&&Catalog.Topic=="blackflow"){
            var parts=Lines((int)x1,(int)x2,cy,size,0,cut);
            if(parts.Count==seen.Length&&StackedLoops(parts[^1])){
                disputed|=Dispute.Ingot;
                return null;
            }
        }
        if(reviewBlack&&ch==0&&cut is 154 or 194)return ReviewStem(seen,cut,x1,x2,cy,size,Attempt);
        return seen;
    }
    internal static string? TryNumber(BitmapSource frame,double x1,double x2,double cy,double height){
        var h=new HeaderGlyphs(frame);return h.Number(0,154,h.w*x1,h.w*x2,1080*cy,1080*height);
    }
    internal static Dictionary<string,string> ReadOnMap(BitmapSource frame,out bool obscured,out bool conflict){
        obscured=conflict=false;
        if(frame.PixelHeight<360||frame.PixelWidth/(double)frame.PixelHeight is <1.54 or >2.56)return new();
        var reader=new HeaderGlyphs(frame);
        var result=reader.Parse(true);
        obscured=reader.obscuredLife;
        conflict=reader.conflictHope;
        return result;
    }
    bool obscuredLife;
    internal static Dictionary<string,string> Scan(BitmapSource frame)=>ReadBand(frame,out _);
    internal static Dictionary<string,string> ReadBand(BitmapSource frame,out bool obscured){
        obscured=false;
        if(frame.PixelHeight<360||frame.PixelWidth/(double)frame.PixelHeight is <1.54 or >2.56)return new();
        var reader=new HeaderGlyphs(frame);
        var values=reader.Parse();
        obscured=reader.obscuredLife;
        return values;
    }
    // The current HP is drawn in blue. A pale stroke across its interior
    // can split a blue numeral into a convincing narrow '1', on every frame.
    // Sample only the inner strip, away from the icon and the slash. Never
    // infer the unoccluded value or throw away unrelated resources.
    bool LifeCovered(int sx,double sy,double unit){
        int left=(int)(sx+33*unit),right=(int)(sx+50*unit);
        int first=(int)sy,last=(int)(sy+19*unit);
        if(left<0||right>w||first<0||last>h||left>=right||first>=last)return true;
        int light=0;
        for(int y=first;y<last;y++)
            for(int x=left;x<right;x++)
                if(Ink(y*w+x,0)>=155)light++;
        return light*8>=(right-left)*(last-first);
    }
    // The dense rectangle at the end of the filled hope bar can survive
    // compression while the diamond and its base merge. Starting at that
    // rectangle can cut off the first digit, even on consecutive frames.
    internal static double? HopeCrest(Part first,Func<int,Part[]> read,double coin,double scale,int gap){
        // During a transaction, compression can blur the edges of a thin fill.
        // A tall dense bar still needs a separate upper crest to locate the digits.
        static bool Filled(Part p)=>p.Area>=.87*p.W*p.H||
            (p.H>=1.5*p.W&&p.Area>=.75*p.W*p.H);
        // A wallet animation may join an edge to an upright fill, shrinking
        // the density without moving the true crest. Never crop away the tens
        // digit from a low mark that is too close to the coin. Require the
        // original upper emblem at the proper spacing or decline the field.
        if(scale<=0||gap<=0)return null;
        bool displaced=first.Y>=18*scale&&coin-first.C<.90*gap*scale;
        if(!Filled(first)&&!displaced)return first.C;
        foreach(int cut in new[]{119,151}){
            var marks=read(cut).Where(m=>!Filled(m)&&m.Y<first.Y&&m.R<first.C&&
                Math.Abs((coin-m.C)/(gap*scale)-1)<.10).ToArray();
            if(marks.Length==0)continue;
            var mark=marks[0];
            if(marks.Any(q=>q.Y==mark.Y&&Math.Abs(q.C-mark.C)>4*scale))continue;
            return mark.C;
        }
        return null;
    }
    // Only salvage an otherwise blank current HP on registered Blackflow
    // maps. Compression may leave one good digit in each of the two
    // original vote groups. Insist on the same wide stroke across groups,
    // a complete single-digit field and no plausible conflicting reading.
    string? SplitLifeVotes(int sx,double cy,double z) {
        double size=17*z;
        if(size<16||size>30)return null;
        int left=(int)(sx+20*z),right=(int)(sx+68*z);
        int? value=null;
        Part? first=null;
        int votes=0;
        bool dim=false,bright=false;
        foreach(int cut in new[]{78,81,84,88,93,99,103}){
            var parts=Lines(left,right,cy,size,2,cut);
            if(parts.Count>1)return null;
            if(parts.Count==0)continue;
            var glyph=parts[0];
            if(glyph.X<=left||glyph.R>=right)return null;
            if(glyph.W<.50*size||glyph.W>.96*size||
               glyph.H<.83*size||glyph.H>1.16*size||
               Math.Abs(glyph.M-cy)>.16*size||Math.Abs(glyph.C-(sx+38*z))>5*z)continue;
            if(Digit(glyph,2,cut) is not int id)continue;
            if(id==1||value!=null&&id!=value)return null;
            if(first is Part a&&(Math.Abs(a.C-glyph.C)>.11*size||
               Math.Abs(a.M-glyph.M)>.10*size||Math.Abs(a.W-glyph.W)>.17*size))return null;
            if(id==6&&SplitBlueTop(glyph,cut)||id==3&&LostBlueEdge(glyph,0,1,sx,cy,z))return null;
            value=id;first??=glyph;
            votes++;dim|=cut<=81;bright|=cut>=84;
        }
        return votes>=3&&dim&&bright?value?.ToString():null;
    }

    // A compressed 3 can leave only the bright right stem. Before trusting
    // a lone 1, check the wider faint outline on the same blue counter.
    // A broad lower curl is evidence against 1, never enough to guess 3.
    bool LoneStemConflict(int sx,double cy,double z){
        double size=17*z;
        if(size<15||size>31)return false;
        int votes=0;
        foreach(int cut in new[]{61,69,78,84,93}){
            var parts=Lines((int)(sx+20*z),(int)(sx+68*z),cy,size,2,cut);
            if(parts.Count!=1)continue;
            var g=parts[0];
            if(g.H<.75*size||g.H>1.26*size||g.W<.49*size||g.W>1.02*size||
               Math.Abs(g.M-cy)>.2*size||Math.Abs(g.C-(sx+38*z))>6*z)continue;
            int tail=0;
            for(int y=g.Y+g.H*2/3;y<g.Y+g.H;y++){
                int low=g.R,high=g.X;
                for(int x=g.X;x<g.R;x++)
                    if(Ink(y*w+x,2)>cut){low=Math.Min(low,x);high=Math.Max(high,x);}
                if(high-low+1>=.40*size&&low<=g.X+.23*g.W)tail++;
            }
            if(tail>=2&&++votes>=2)return true;
        }
        return false;
    }

    // At the reward choice, compression can join two yellow digits into
    // one wide blob. Require the same two separate glyphs at stricter cuts.
    // Neither the fill bar, a past balance nor the reward text supplies a digit.
    string? SplitChoice(double cx,double ax,double ay,double scale){
        double y=ay+9*scale,height=18*scale;
        int left=(int)(cx+39*scale),right=(int)(ax-14*scale);
        var joined=Lines(left,right,y,height,1,76).Where(q=>q.W>=18*scale&&
            q.W<36*scale&&q.H>=12*scale&&q.H<=22*scale&&Math.Abs(q.M-y)<4.5*scale&&
            q.Area<.74*q.W*q.H).ToArray();
        if(joined.Length!=1)return null;
        var blob=joined[0];
        var anchored=new Dictionary<string,string>();
        AnchorHope(anchored,cx,ay,scale);
        if(!anchored.TryGetValue("希望",out var dual))return null;
        int votes=0;
        foreach(int cut in new[]{90,96,102,110}){
            var digits=Lines(left,right,y,height,1,cut)
                .Where(q=>q.H>=12*scale&&q.H<=22*scale&&q.W>=3*scale&&q.W<18*scale&&
                    q.Area<.74*q.W*q.H&&Math.Abs(q.M-y)<4.5*scale).OrderBy(q=>q.X).ToArray();
            if(digits.Length!=2||Math.Abs(digits[0].X-blob.X)>2*scale||
               Math.Abs(digits[1].R-blob.R)>2*scale||digits[1].X-digits[0].R>4*scale)continue;
            double end=digits[1].R+3*scale;
            var value=Number(1,cut,digits[0].X-3*scale,end,y,height);
            if(value==null)continue;
            if(value.Length!=2)return null;
            var limit=Number(0,107,end,ax-39*scale,y,height);
            if(limit==null)continue;
            if(dual!=value+"/"+limit)return null;
            votes++;
        }
        return votes>=2?dual:null;
    }
    Reading? choice;
    // A reward counter rolls through real, legible intermediate numbers.
    // Register the test to the currency and hope icons, not the screen edge.
    bool countingCoins;
    bool IngotInMotion(int left,int right,int top,int bottom){
        if(left<0||top<0||right>w||bottom>h||right<=left||bottom<=top||right-left>220)return false;
        Span<bool> columns=stackalloc bool[right-left];
        columns.Clear();
        int ink=0,tint=0,strong=0,rows=0,cols=0;
        for(int y=top;y<bottom;y++){
            int prior=tint;
            for(int x=left;x<right;x++){
                int p=(y*w+x)*4;
                int blue=rgb[p],green=rgb[p+1],red=rgb[p+2];
                if(green<128||blue<75)continue;
                ink++;
                if(green-red<12||blue-red<8)continue;
                tint++;
                if(!columns[x-left]){columns[x-left]=true;cols++;}
                if(green-red>=23&&blue-red>=15)strong++;
            }
            if(tint>prior)rows++;
        }
        return ink>=24&&2*tint>=ink&&10*strong>=ink&&cols>=6&&rows>=9;
    }

    Dictionary<string,string> Parse(bool confirmedMap=false){
        var result=new Dictionary<string,string>();
        List<Part> Triangle(int cut)=>Groups((int)(.705*w),0,w,85,3,cut)
            .Where(a=>a.W is >=40 and <=73&&a.H is >=34 and <=66&&a.W>1.02*a.H&&a.W<1.37*a.H&&
                a.Area>.15*a.W*a.H&&a.Area<.65*a.W*a.H).ToList();
        var coins=Triangle(110);
        if(coins.Count==0)coins=Triangle(150);
        if(coins.Count==0)coins=Triangle(88);
        if(coins.Count!=1)return result;
        var c=coins[0]; double scale=(c.W/59d+c.H/52d)*.75,ax=c.C,ay=c.M;
        Part[] Crest(int cut)=>Groups((int)(ax-266*scale),0,(int)(ax-113*scale),91,1,cut)
            .Where(a=>a.Y<32&&a.H>=10*scale&&a.H<44*scale&&a.W>=10*scale&&a.W<45*scale&&a.Area>48*scale*scale)
            .OrderBy(a=>a.Y).ToArray();
        var diamonds=Crest(97);
        if(diamonds.Length==0)diamonds=Crest(151);
        if(diamonds.Length==0)return result;
        void Value(string name,string? v){if(v!=null)result[name]=v;}
        int gap=Catalog.Sui?192:222;
        var crest=HopeCrest(diamonds[0],Crest,ax,scale,gap);
        double cx=crest??diamonds[0].C;
        double s=(ax-cx)/gap;
        if(Math.Abs(s/scale-1)<.10)scale=s;
        double Unit(double f)=>ax+scale*f;
        double Row(double f)=>ay+scale*f;
        Value("源石锭",Number(0,154,Unit(Catalog.Sui?25:61),Unit(Catalog.Sui?90:143),Row(9),18*scale,true));
        CheckClutter(result,ax,ay,scale);
        if(reviewBlack)countingCoins=IngotInMotion((int)Unit(58),(int)Unit(141),(int)Row(-2),(int)Row(21));
        // The end of the filled bar shifts with hope. Find the yellow digits
        // first, then look just to the right for the grey limit.
        var letters=Lines((int)(cx+39*scale),(int)Unit(-14),Row(9),18*scale,1,76)
            .Where(q=>q.H>=12*scale&&q.H<=22*scale&&q.W>=3*scale&&q.W<18*scale&&q.Area<.74*q.W*q.H&&Math.Abs(q.M-Row(9))<4.5*scale)
            .OrderBy(q=>q.X).ToArray();
        if(crest!=null&&letters.Length is >0 and <4){
            double last=letters[^1].R;
            var avail=Number(1,79,letters[0].X-3*scale,last+3*scale,Row(9),18*scale);
            var cap=Number(0,107,last+3*scale,Unit(-39),Row(9),18*scale);
            cap??=Number(0,139,last+3*scale,Unit(-39),Row(9),18*scale);
            if(avail!=null&&cap!=null&&int.Parse(cap)>0&&int.Parse(avail)<=int.Parse(cap))Value("希望",avail+"/"+cap);
            else if(cap==null&&avail!=null&&Number(1,106,letters[0].X-3*scale,last+3*scale,Row(9),18*scale)==avail){
                // Do not read an isolated digit without the small pointer before
                // the current balance. A missing cap stays unknown.
                int arrow=0;
                for(int y=(int)Row(5);y<Row(13);y++)
                for(int x=letters[0].X-(int)(10*scale);x<letters[0].X-(int)(2*scale);x++)
                    if(Ink(y*w+x,1)>105)arrow++;
                if(arrow>=10*scale*scale&&arrow<=52*scale*scale)Value("希望",avail);
            }
        }
        if(checkHopeOnly&&reviewBlack&&crest!=null&&letters.Length==0&&
           choice!=null&&LiveHeader.ClassPair(choice)&&SplitChoice(cx,ax,ay,scale) is {} split)
            result["希望"]=split;
        if(confirmedMap)AnchorHope(result,cx,ay,scale);
        else if(checkHopeOnly&&result.TryGetValue("希望",out var originalHope)){
            // A non-map can veto a contradictory old counter. It must not
            // acquire a new number or a new limit through map completion.
            AnchorHope(result,cx,ay,scale);
            if(!conflictHope)result["希望"]=originalHope;
        }
        if(Catalog.Topic=="blackflow"){
            // The lower part of a credit or subtitle can cross one or both
            // counters. Register each check to this frame's two HUD crests.
            bool Covered(double left,double right,bool interior=false)=>CrossesCounter(rgb,w,h,(int)Math.Max(0,left),
                (int)Math.Min(w,right),(int)Row(13),(int)Row(20),(int)Row(28),interior);
            if(reviewBlack&&Covered(cx+33*scale,Unit(-61),true)){
                result.Remove("希望");conflictHope=true;
            }
            if(Covered(Unit(54),Unit(143))){
                result.Remove("源石锭");disputed|=Dispute.Ingot;
            }
        }
        // Blue stripe of the tower. Its white mast and the LV medallion
        // move together even when a stream has black bars.
        int sx=0,best=0;
        for(int x=(int)(w*.053);x<w*.215;x++){
            int score=0;
            for(int y=18;y<76;y++){
                if(Ink(y*w+x,2)>81&&Ink(y*w+x+(int)(6*scale),0)>153)score++;
            }
            if(score>best){sx=x;best=score;}
        }

        if(best<17){
            if(crest!=null)SupportLevel(result,sx,scale,best,ay);
            return result;
        }
        double sy=ay+10.4*scale,t=scale;
        if(Catalog.Sui)sy-=2;
        double Left(double k)=>sx+t*k;
        var hp=Number(2,103,Left(23),Left(68),sy+10*t,17*t);
        if(hp==null&&best>=44)hp=Number(2,78,Left(20),Left(67),sy+10*t,17*t);
        if(hp==null&&best>=51&&reviewBlack&&reviewLimit&&reviewVitals)
            hp=SplitLifeVotes(sx,sy+10*t,t);
        obscuredLife=hp!=null&&best>=44&&LifeCovered(sx,sy,t);
        if(hp!=null&&best>=44&&!obscuredLife){
            var top=Number(0,95,Left(34+hp.Length*12),Left(81),sy+14*t,11*t);
            Value("目标生命值",top!=null&&int.Parse(top)>=int.Parse(hp)&&int.Parse(top)>0?hp+"/"+top:hp);
        }
        Value("护盾",Number(0,103,Left(114),Left(150),sy+10*t,15*t));
        if(reviewBlack&&reviewVitals&&hp=="1"&&result.ContainsKey("目标生命值")&&LoneStemConflict(sx,sy+10*t,t)){
            result.Remove("目标生命值");
            disputed|=Dispute.Life;
        }
        if(reviewVitals)ReviewVitals(result,sx,sy,t);
        if(reviewLimit)SupplementLimit(result,sx,sy,t);
        var level=Number(0,194,Left(151),Left(197),sy+4*t,20*t);
        if(best>=44&&int.TryParse(level,out int lv)&&lv>=1&&lv<=(Catalog.Sui?15:10))Value("指挥等级",level);
        if(crest!=null)SupportLevel(result,sx,scale,best,ay);
        return result;
    }
}
