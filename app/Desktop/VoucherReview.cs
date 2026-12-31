// SPDX-License-Identifier: AGPL-3.0-only
#nullable enable
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Tide;
internal static partial class VoucherLevels
{
    internal sealed record Seen(string Name,int? Level,bool ZeroMark,bool Banner);
    // A closed white loop in the hope strip is a prompt to inspect a free alternative.
    // Never write this as a price, remove a reserve, or infer a recruit from it.
    static bool PossibleZero(byte[] rgb,int w,int x,int y){
        int White(int i,int j){
            int k=4*((y+j)*w+x+i);
            return Math.Min(rgb[k],Math.Min(rgb[k+1],rgb[k+2]));
        }
        int gold=0;
        for(int j=12;j<=21;j++)for(int i=-24;i<-8;i++){
            int k=4*((y+j)*w+x+i);
            if(rgb[k+2]>120&&rgb[k+1]>88&&rgb[k+1]-rgb[k]>45)gold++;
        }
        if(gold<50)return false;
        int l=24,r=0,t=26,b=0;
        for(int j=10;j<24;j++)for(int i=6;i<=23;i++){
            if(White(i,j)<120)continue;
            l=Math.Min(l,i);r=Math.Max(r,i);t=Math.Min(t,j);b=Math.Max(b,j);
        }
        if(r-l is <5 or >8||b-t is <8 or >11||Math.Abs(l+r-28)>3)return false;
        for(int i=l+2;i<=r-2;i++){
            if(Math.Max(White(i,t),White(i,t+1))<112||Math.Max(White(i,b),White(i,b-1))<112)return false;
        }
        int clear=0;
        for(int j=t+2;j<=b-2;j++){
            if(Math.Max(White(l,j),White(l+1,j))<111||Math.Max(White(r,j),White(r-1,j))<111)return false;
            if(White((r+l)/2,j)<90)clear++;
        }
        return clear>=4;
    }
    static bool HasBanner(byte[] rgb,int w,int x,int y){
        int red=0,blue=0;
        for(int dy=-45;dy<=-40;dy++)for(int dx=-42;dx<22;dx++){
            int k=((y+dy)*w+x+dx)*4;
            if(rgb[k+2]>94&&rgb[k+2]-Math.Max(rgb[k+1],rgb[k])>45)red++;
            if(rgb[k]>102&&rgb[k+1]>78&&rgb[k]-rgb[k+2]>55)blue++;
        }
        return Math.Max(red,blue)>240;
    }
    static int Extent(byte[] a,int w,int left,int top){
        int end=0;
        for(int i=0;i<Math.Min(92,w-left-2);i++){
            int mass=0;
            for(int j=2;j<=17;j++)if(a[(top+j)*w+left+i]>=112)mass++;
            if(mass<2)continue;
            if(end>=8&&i-end>=6)break;
            end=i;
        }
        return end+3;
    }
    // A clipped Latin operator ID can carry a visually distinct suffix. Allow only a
    // review of a printed promotion. Never add this name to recognized hires, levels,
    // or ordinary candidates. A duplicate or an uncertain prefix defeats this check.
    internal static string PromotionTail(string part,IEnumerable<string> actors){
        if(part.Length is <4 or >9 || !part.All(c=>c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9')||
           !part.Any(char.IsDigit)||part.Count(char.IsLetter)<3)return "";
        var matches=actors.Where(n=>n.EndsWith(part,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(matches.Length!=1||matches[0].Length-part.Length is <1 or >2||
           !matches[0].All(c=>c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9'))return "";
        return matches[0];
    }
    static async Task<bool> CheckSuffix(byte[] g,int w,int x,int y,string part){
        const int cw=240,ch=94;
        int span=part.Length*9+14,top=y+29;
        if(x<=0||span*3+16>=cw||x+span>=w||top+20>g.Length/w)return false;
        var canvas=new byte[4*cw*ch];Array.Fill(canvas,(byte)255);
        int[] cuts={0,110,138,170};
        for(int k=0;k<4;k++)for(int j=0;j<60;j++)for(int i=0;i<3*span;i++){
            var b=g[(top+j/3)*w+x+i/3];
            canvas[(j+13)*4*cw+k*cw+15+i]=(byte)(k==0?255-b:b>=cuts[k]?0:255);
        }
        var frame=BitmapSource.Create(cw*4,ch,96,96,PixelFormats.Gray8,null,canvas,cw*4);
        frame.Freeze();
        var words=await LocalVision.Read(frame).ConfigureAwait(false);
        string Cell(int k)=>string.Concat(words.Where(t=>(int)((t.x+.5*t.w)/cw)==k).OrderBy(t=>t.x).Select(t=>t.text)).Trim();
        return Enumerable.Range(0,4).Count(k=>Cell(k).Equals(part,StringComparison.OrdinalIgnoreCase))>=2;
    }
    // A single Chinese caption needs a complete dark strip after the glyph.
    // Retain one vote per source card. Repeating its pixels only gives the local
    // line reader enough width to handle a single character.
    internal static bool CompleteTail(byte[] g,int w,int left,int top){
        if(w<66||left<0||left>w-64||top<0||top+20>g.Length/w)return false;
        for(int t=2;t<18;t++)for(int u=16;u<64;u++)
            if(g[(top+t)*w+left+u] is <25 or >83)return false;
        return true;
    }
    // A high single-glyph match can be the start of a longer caption.
    // A clipped or occluded second character vetoes the short reading
    // including a name or level that came from another pass on this image.
    internal static bool CutAfterGlyph(byte[] gray,int width,int left,int top){
        if(left<0||width<32||left>width-32||top<0||top+20>gray.Length/width)return true;
        int run=0,even=0,level=-1;
        for(int x=14;x<32;x++){
            int low=0,high=0,lo=255,hi=0;
            for(int y=2;y<18;y++){
                int v=gray[(top+y)*width+left+x];
                if(v<36)low++;
                if(v>210)high++;
                lo=Math.Min(lo,v);
                hi=Math.Max(hi,v);
            }
            run=low>=14||high>=14?run+1:0;
            if(run>=4)return true;
            // Reject a solid overlay covering the next character. A uniformly
            // flat label background to the end of the strip is inconclusive.
            even=lo==hi?(lo==level?even+1:1):0;
            level=lo;
            if(even>=10&&left+64<=width){
                int different=0;
                for(int j=2;j<18;j++)for(int u=50;u<64;u++)
                    if(gray[(top+j)*width+left+u]!=level)different++;
                if(different>56)return true;
            }
        }
        return false;
    }
    static async Task<bool> RepeatGlyph(byte[] g,int w,int left,int top,string name){
        if(name.Length!=1||name[0] is <'一' or >'鿿'||!CompleteTail(g,w,left,top))return false;
        const int cw=124,width=4*cw,height=72;
        var bytes=new byte[width*height];Array.Fill(bytes,(byte)255);
        for(int k=0;k<4;k++)for(int n=0;n<3;n++)for(int j=0;j<20;j++)for(int i=0;i<16;i++){
            int value=g[(top+j)*w+left+i];
            int pv=k==0?255-value:k==1?Math.Clamp(320-2*value,0,255):value>=(k==2?100:139)?0:255;
            bytes[(j+12)*width+k*cw+12+n*18+i]=(byte)pv;
        }
        var picture=BitmapSource.Create(width,height,96,96,PixelFormats.Gray8,null,bytes,width);
        picture.Freeze();
        var words=await LocalVision.Read(picture).ConfigureAwait(false);
        var text=Enumerable.Range(0,4).Select(k=>string.Concat(words.Where(t=>(int)((t.x+.5*t.w)/cw)==k)
            .OrderBy(t=>t.x).Select(t=>t.text)).Replace(" ","")).Where(t=>t.Length>0).ToArray();
        return text.Contains(new string(name[0],3))&&!text.Any(s=>s.Length==3&&s.All(c=>c==s[0])&&s[0]!=name[0]);
    }
    internal static bool LabelSupported(string name,string[] labels,int count){
        if(name.Length is <2 or >5||name.Any(c=>c is <'一' or >'鿿'))return false;
        var text=labels.Select(CanonCaption).ToArray();
        return text.Count(t=>t==name)>=count&&!text.Any(t=>t!=name&&BossGuide.Actors.ContainsKey(t));
    }
    static string CanonCaption(string text){
        var z=text.TrimStart('=','．','、','.', '＝','，','·','•','－','《','|');
        if(z.Length==7&&z.StartsWith("預备干员",StringComparison.Ordinal))z="预"+z[1..];
        if(z.Length==7&&z.StartsWith("预备干员",StringComparison.Ordinal)&&z[4] is '·' or '•' or '．' or '、' or '－')
            z=z[..4]+"-"+z[5..];
        return z;
    }
    // Recheck a row whose button was missed by the whole-page OCR. A
    // candidate must match both halves of the recruit text from this same
    // frame, disagree with the promotion examples and pass local OCR.
    static bool Resembles(byte[] gray,int width,int x,int y,Box[] samples)
    {
        int height=gray.Length/width;
        if(samples.Length==0||x<20||x+20>=width||y<12||y+12>=height)return false;
        foreach(var sample in samples){
            int ox=(int)Math.Round(sample.x+sample.w/2),oy=(int)Math.Round(sample.y+sample.h/2);
            if(ox<20||ox+20>=width||oy<12||oy+12>=height||
               Math.Abs(x-ox)<50&&Math.Abs(y-oy)<40)continue;
            bool ok=false;
            for(int dy=-2;dy<=2&&!ok;dy++)for(int dx=-2;dx<=2&&!ok;dx++){
                ok=true;
                for(int side=-1;side<=0;side++){
                    double a=0,b=0,c=0,d=0,e=0;int n=0;
                    for(int v=-7;v<=7;v++)for(int h=13*side;h<13*(side+1);h++){
                        double p=gray[(y+v)*width+x+h];
                        double q=gray[(oy+v+dy)*width+ox+h+dx];
                        a+=p;b+=q;c+=p*p;d+=q*q;e+=p*q;n++;
                    }
                    double va=c-a*a/n,vb=d-b*b/n;
                    if(va<n*22*22||vb<n*22*22||e-a*b/n<.79*Math.Sqrt(va*vb)){ok=false;break;}
                }
            }
            if(ok)return true;
        }
        return false;
    }
    static async Task<HashSet<(int,int)>> OtherActions(byte[] g,int w,int anchor, Box[] line,Box[] marks,Box[] elite)
    {
        var list=new List<(int x,int y,int len)>();
        var accepted=new HashSet<(int,int)>();
        // On a promotion-heavy page, one full recruit label can remain.
        // In this case require two distinct negative rows and a fresh, exact
        // reading on the candidate itself in addition to both image halves.
        if(marks.Length!=1||elite.Select(z=>((int)Math.Round(z.x/316),(int)Math.Round(z.y/111))).Distinct().Count()<2)return accepted;
        for(int x=anchor-3*316;x<w-32;x+=316){
            if(x<375)continue;
            for(int j=0;j<5;j++){
                int y=124+111*j;
                if(line.Any(t=>Math.Abs(t.x+.5*t.w-x)<21&&Math.Abs(t.y+.5*t.h-y)<7&&
                    (t.text=="招募"||t.text.Contains("进阶")))||
                    ActionMatch(g,w,y,x,marks)||!Resembles(g,w,x,y,marks)||Resembles(g,w,x,y,elite))continue;
                list.Add((x,y,26));
            }
        }
        if(list.Count is <1 or >8)return accepted;
        var proof=await LocalProof(g,w,list).ConfigureAwait(false);
        for(int i=0;i<list.Count;i++)if(proof.recruit[i]&&!proof.advance[i])accepted.Add((list[i].x,list[i].y));
        return accepted;
    }
    // Recover captions from visible rows only. Missing or contradictory evidence
    // remains unknown. Do not join pages, trust a prior frame, or infer names by order.
    // Recheck a small batch of completed captions detached from the full frame.
    // Matching resize variants support a review prompt only, never a transaction.

    static async Task<string[][]> SmoothCaptions(byte[] gray,byte[] levels,int w,List<(int x,int y,int len)> sheet){
        const int cw=200,ch=100,cols=12;
        int ww=cw*cols,hh=ch*sheet.Count;
        var buf=new byte[ww*hh];Array.Fill(buf,(byte)255);
        for(int j=0;j<sheet.Count;j++){
            var (cx,cy,len)=sheet[j];
            for(int k=0;k<cols;k++){
                var g=(k%2)==0?gray:levels;
                double scale=2.5+.3*(k/2);
                int x0=cx-23,y0=cy+28;
                for(int y=0;y<21*scale;y++) for(int x=0;x<Math.Min(len+5,44)*scale;x++){
                    double fx=x/scale,fy=y/scale;int ix=(int)fx,iy=(int)fy;
                    double rx=fx-ix,ry=fy-iy;int p=(iy+y0)*w+x0+ix;
                    double orig=(g[p]*(1-rx)+g[p+1]*rx)*(1-ry)+(g[p+w]*(1-rx)+g[p+w+1]*rx)*ry;
                    buf[(j*ch+8+y)*ww+k*cw+8+x]=(byte)(255-Math.Clamp((orig-48)*1.7,0,255));
                }
            }
        }
        var bitmap=BitmapSource.Create(ww,hh,96,96,PixelFormats.Gray8,null,buf,ww);bitmap.Freeze();
        var o=await LocalVision.Read(bitmap).ConfigureAwait(false);
        string name(int r,int c)=>string.Concat(o.Where(b=>(int)((b.x+b.w/2)/cw)==c&&(int)((b.y+b.h/2)/ch)==r).OrderBy(b=>b.x).Select(b=>b.text)).Replace(" ","");
        return Enumerable.Range(0,sheet.Count).Select(j=>Enumerable.Range(0,cols).Select(k=>name(j,k)).ToArray()).ToArray();
    }

    internal static async Task<RosterReader.Result> Review(BitmapSource im,Box[] words,RosterReader.Result input)
    {
        if(Catalog.Topic!="blackflow"||input.Source!="招募列表"||input.Eligible||input.Names.Length<1||
            im.PixelHeight is <720 or >4320||im.PixelWidth<im.PixelHeight*1.5||im.PixelWidth>im.PixelHeight*2.1)return input;
        double scale=720.0/im.PixelHeight;
        var line=words.Select(b=>new Box(b.text,b.x*scale,b.y*scale,b.w*scale,b.h*scale)).ToArray();
        var tags=line.Where(t=>t.text is "招募" or "进阶" && t.x>310&&t.y>95&&t.y<590&&t.h>=8&&t.h<=17&&t.w>=17&&t.w<=32).ToArray();
        var marks=tags.Where(z=>z.text=="招募").ToArray();
        var elite=tags.Where(z=>z.text=="进阶").ToArray();
        if(tags.Length is <3 or >16)return input;
        int row(double y)=>(int)Math.Round((y-124)/111);
        if(tags.Any(t=>Math.Abs(124+111*row(t.y+.5*t.h)-t.y-.5*t.h)>3))return input;
        var vs=tags.Select(b=>b.x+b.w/2).ToArray();
        var anchor=vs.Select(pos=>vs.Select(d=>d-316*Math.Round((d-pos)/316)).Where(d=>Math.Abs(d-pos)<4).ToArray())
            .OrderByDescending(a=>a.Length).First();
        if(anchor.Length<3||anchor.Length*5<vs.Length*4||tags.Select(z=>row(z.y+.5*z.h)).Distinct().Count()<2)return input;
        BitmapSource frame=scale==1?im:new TransformedBitmap(im,new ScaleTransform(scale,scale));
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(h<709)return input;
        var g=new byte[w*h];var rgb=new byte[w*h*4];
        new FormatConvertedBitmap(frame,PixelFormats.Gray8,null,0).CopyPixels(g,w,0);
        new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0).CopyPixels(rgb,w*4,0);
        var data=(byte[])g.Clone();
        var found=new List<Seen>();int frees=0;
        var advances=new List<string>();int promotionCount=0;
        var blocked=new HashSet<string>();
        var freeRows=new List<(int row,int percent)>();var matchedRows=new Dictionary<string,(int row,int percent)>();
        var both=new HashSet<int>();var pairwise=new HashSet<int>();
        var pending=new List<(int x,int y,int len)>();var doubleCheck=new HashSet<int>();
        var detail=new List<(Seen item,SquadLabels.Vote vote,bool raw,bool verb,bool known,bool shape)>();
        var secondLook=await OtherActions(g,w,(int)Math.Round(anchor.Average()),line,marks,elite).ConfigureAwait(false);
        for(int x=(int)Math.Round(anchor.Average())-3*316;x<w-26;x+=316){
            if(x<375)continue;
            for(int j=0;j<5;j++){
                int y=124+111*j;
                var verb=line.Where(z=>Math.Abs(z.x+.5*z.w-x)<21&&Math.Abs(z.y+.5*z.h-y)<7).ToArray();
                bool printed=verb.Any(z=>z.text=="招募")||secondLook.Contains((x,y));
                bool promote=verb.Any(z=>z.text=="进阶");
                bool inferred=false;
                if(!printed&&!promote&&elite.Length>=2&&!verb.Any(b=>b.text.Contains("招募"))&&
                    ActionMatch(g,w,y,x,elite)&&!ActionMatch(g,w,y,x,marks)){
                    promote=true;inferred=true;
                }
                if(promote)promotionCount++;
                if(verb.Any(z=>z.text.Contains("进阶"))&&(!promote||printed))continue;
                if(CutAfterGlyph(g,w,x-20,y+29)){
                    // Never treat the remaining grid fragment as a recruit.
                    int leading=Extent(g,w,x-20,y+29);
                    if(leading is >=12 and <=19){
                        var lone=await SquadLabels.Compare(g,w,x-20,y+29,leading,20).ConfigureAwait(false);
                        if(lone.Name.Length==1&&lone.Score>=.77&&lone.Gap>=.12)blocked.Add(lone.Name);
                        foreach(var q in line.Where(t=>Math.Abs(t.y+.5*t.h-y-38)<5&&t.x>=x-42&&t.x+t.w<=x+5)){
                            string n=CanonCaption(q.text);
                            if(n.Length==1&&BossGuide.Actors.ContainsKey(n))blocked.Add(n);
                        }
                        continue;
                    }
                }
                bool zero=!promote&&PossibleZero(rgb,w,x,y),banner=HasBanner(rgb,w,x,y);
                if(!promote&&!printed&&!ActionMatch(g,w,y,x,marks)){
                    // A covered verb cannot authorize a choice. Warn about the slot
                    // only if both the coloured banner and the zero are on this row.
                    if(zero&&banner){
                        frees++;
                        freeRows.Add((j+1,(int)Math.Round(x*100d/w)));
                    }
                    continue;
                }
                if(!promote&&(zero||banner)){frees++;freeRows.Add((j+1,(int)Math.Round(x*100d/w)));}
                int left=x-20,top=y+29;
                // A 16:10 recording can cut the tail of the card while leaving every
                // character visible. Require an empty margin after the last stroke.
                int available=Math.Min(w-left,94);
                var patch=new byte[available*20];
                for(int t=0;t<20;t++)Array.Copy(g,(top+t)*w+left,patch,t*available,available);
                Array.Sort(patch);int lo=patch[patch.Length/3],hi=patch[patch.Length*97/100];
                bool shaded=hi-lo<60;
                if(lo>130||shaded&&(!printed||banner||hi-lo<50||!ActionMatch(g,w,y,x,marks)))continue;
                for(int t=0;t<20;t++)for(int u=0;u<available;u++){
                    int p=(top+t)*w+left+u;
                    data[p]=(byte)Math.Clamp((g[p]-lo)*220/Math.Max(50,hi-lo),0,255);
                }
                if(promote&&!inferred&&!banner&&elite.Length>=2&&x+68<w){
                    var fragments=line.Where(t=>Math.Abs(t.y+.5*t.h-y-38)<4&&t.h is >=9 and <=17&&
                        t.x>=x-32&&t.x<=x+2&&t.x+t.w<=x+48&&t.w>=25).Select(t=>CanonCaption(t.text)).ToArray();
                    if(fragments.Length==1){
                        var part=fragments[0];
                        string suspect=PromotionTail(part,BossGuide.Actors.Keys);
                        if(suspect!=""&&!input.Names.Contains(suspect)&&
                            await CheckSuffix(g,w,x,y,part).ConfigureAwait(false)){
                            advances.Add(suspect);
                            continue;
                        }
                    }
                }
                int rawLen=Extent(g,w,left,top),len=Extent(data,w,left,top);
                if(len<10||rawLen<10||Math.Max(len,rawLen)+3>available)continue;
                // Widely spaced last strokes can break Extent() early. A complete
                // caption box may direct a re-read. Validate the ink on both channels.
                var full=line.Where(t=>Math.Abs(t.y+.5*t.h-y-38)<4&&t.h is >=8 and <=18&&
                    t.x>=x-41&&t.x<=x-11&&t.x+t.w<=x+60)
                    .Select(t=>CanonCaption(t.text)).Where(BossGuide.Actors.ContainsKey).Distinct().ToArray();
                string label=full.Length==1?full[0]:"";
                bool spelled=printed&&zero&&!banner&&label.Length is >=2 and <=4&&
                    label.All(c=>c>=0x4e00&&c<=0x9fff)&&BossGuide.Identity(label)!="阿米娅";
                int end=(int)Math.Round(13.25*label.Length+2);
                bool split=spelled&&Math.Min(len,rawLen)<end-5&&Math.Max(len,rawLen)<=end+2&&end+8<available;
                if(split){
                    int ink=0,tail=0;
                    for(int t=2;t<18;t++)for(int u=end-8;u<end+8;u++){
                        int pos=(top+t)*w+left+u;
                        if(g[pos]<110&&data[pos]<120)continue;
                        if(u<end)ink++;else if(u>=end+1)tail++;
                    }
                    if(ink<5||tail>1)continue;
                    rawLen=len=end;
                }
                // A thin hyphen can vanish after normalization. Validate the whole
                // strip independently in both channels before accepting the suffix.
                bool gapRead=printed||ActionMatch(g,w,y,x,marks);
                bool shortLine=!promote&&gapRead&&zero&&!banner&&rawLen is >=39 and <=45&&len is >=26 and <=32;
                if(shortLine){
                    int tail=0,after=0;
                    for(int t=2;t<18;t++)for(int u=32;u<Math.Min(available,rawLen+6);u++){
                        int index=(top+t)*w+left+u;
                        if(g[index]<112&&data[index]<122)continue;
                        if(u<rawLen)tail++;else after++;
                    }
                    if(tail>=9&&after<2&&available>=rawLen+5)len=rawLen;
                    else shortLine=false;
                }
                if(Math.Abs(len-rawLen)>5){
                    if(rawLen<43||len>rawLen)continue;
                    len=rawLen;
                }
                var a=await SquadLabels.Compare(g,w,left,top,rawLen,20).ConfigureAwait(false);
                var b=await SquadLabels.Compare(data,w,left,top,len,20).ConfigureAwait(false);
                if(a.Name!=b.Name||!BossGuide.Actors.TryGetValue(a.Name,out var actor)||BossGuide.Identity(a.Name)=="阿米娅")continue;
                var best=b.Score>a.Score?b:a;
                string name=best.Name;
                if(shaded&&name.Length!=1)continue;
                bool reserve=name.StartsWith("预备干员-",StringComparison.Ordinal);
                bool known=input.Names.Contains(name);
                bool stable=best.Score>=.815&&best.Gap>=.20&&Math.Min(a.Score,b.Score)>=.765&&Math.Min(a.Gap,b.Gap)>=.12;
                bool latin=name.Length>=5&&name.All(c=>c<128);
                var legend=line.Where(t=>Math.Abs(t.y+.5*t.h-y-38)<5&&t.x>=x-41&&t.x<=x-11&&t.x+t.w<=x+75)
                    .Select(t=>CanonCaption(t.text)).ToArray();
                bool corroborate=!promote&&!known&&!reserve&&zero&&!banner&&name.Length==2&&
                    name.All(c=>c>=0x4e00&&c<=0x9fff)&&len is >=26 and <=32&&Math.Abs(len-rawLen)<3&&
                    Math.Min(a.Score,b.Score)>=.73&&Math.Min(a.Gap,b.Gap)>=.105&&best.Score>=.785;
                bool same=spelled&&label==name&&Math.Abs(rawLen-end)<=3&&Math.Abs(len-end)<=3&&
                    Math.Min(a.Score,b.Score)>=.68&&Math.Min(a.Gap,b.Gap)>=.10&&best.Gap>=.225;
                if(split&&!same)continue;
                bool suffixReview=reserve&&zero&&banner&&rawLen is >=85 and <=90&&len is >=85 and <=90&&
                    Math.Min(a.Score,b.Score)>=.835&&a.Runner.StartsWith("预备干员-")&&b.Runner.StartsWith("预备干员-");
                bool twoLetter=zero&&!banner&&printed&&!known&&name.Length==2&&
                    name.All(ch=>ch>=0x4e00&&ch<=0x9fff)&&len is >=27 and <=32&&Math.Abs(len-rawLen)<3&&
                    a.Score>=.72&&b.Score>=.72&&Math.Min(a.Gap,b.Gap)>=.10&&Math.Max(a.Gap,b.Gap)>=.22&&
                    legend.Contains(name);
                bool dual=!promote&&!banner&&printed&&!shortLine&&!shaded&&name.Length==2&&
                    len is >=26 and <=32&&Math.Abs(len-rawLen)<=1&&
                    Math.Min(a.Score,b.Score)>=.72&&Math.Min(a.Gap,b.Gap)>=.08&&Math.Max(a.Gap,b.Gap)>=.095&&
                    legend.All(s=>!BossGuide.Actors.ContainsKey(s)||s==name);
                bool half=dual&&!known&&!corroborate&&!twoLetter&&!same&&Math.Min(a.Score,b.Score)>=.80&&Math.Min(a.Gap,b.Gap)>=.09&&
                    best.Gap<.13&&await SquadLabels.BothEnds(g,w,left,top,rawLen,name).ConfigureAwait(false)&&
                    await SquadLabels.BothEnds(data,w,left,top,len,name).ConfigureAwait(false);
                if(!same&&!corroborate&&!twoLetter&&!suffixReview&&!half&&(best.Score<(known?.69:.715)||best.Gap<(reserve?.045:known?.09:.13)||
                    Math.Min(a.Score,b.Score)<.57||Math.Min(a.Gap,b.Gap)<(reserve?.02:.07)))continue;
                var local=line.Where(t=>Math.Abs(t.y+.5*t.h-y-38)<5&&t.h is >=8 and <=18&&t.x>=x-41&&t.x<=x-11&&t.x+t.w<=x+75)
                    .Select(t=>CanonCaption(t.text)).Where(BossGuide.Actors.ContainsKey).ToArray();
                if(local.Any(n=>n!=name))continue;
                if(shaded){
                    if(!known&&name.Length==1&&len is >=14 and <=17&&rawLen is >=14 and <=17&&
                        Math.Min(a.Score,b.Score)>=.9&&Math.Min(a.Gap,b.Gap)>=.24&&
                        await RepeatGlyph(g,w,left,top,name).ConfigureAwait(false)){
                        found.Add(new(name,null,zero,false));
                        if(zero)matchedRows.TryAdd(name,(j+1,(int)Math.Round(x*100d/w)));
                    }
                    continue;
                }
                if(promote){
                    // The promotion verb has a different meaning. Strong same-row evidence only,
                    // never transfer its grade, level or price and never treat it as a new hire.
                    if(!known&&!banner&&name.Length==1&&len is >=14 and <=17&&
                        rawLen is >=14 and <=17&&Math.Min(a.Score,b.Score)>=.9&&Math.Min(a.Gap,b.Gap)>=.24&&
                        elite.Length>=2&&ActionMatch(g,w,y,x,elite)&&
                        (!inferred||(await LocalProof(g,w,new(){(x,y,len)}).ConfigureAwait(false)).advance[0])&&
                        await RepeatGlyph(g,w,left,top,name).ConfigureAwait(false)){
                        advances.Add(name);
                        continue;
                    }
                    if(inferred&&(!stable||!local.Contains(name)))continue;
                    if(!banner&&!reserve&&name.Length>=2&&best.Score>=.79&&best.Gap>=.20&&
                        (local.Contains(name)||Math.Min(a.Score,b.Score)>=.835&&Math.Min(a.Gap,b.Gap)>=.24)&&
                        Math.Abs(len-rawLen)<4)advances.Add(name);
                    else if(!inferred&&!banner&&!reserve&&local.Length==0&&name.Length>=2&&
                        Math.Min(a.Score,b.Score)>=.81&&Math.Min(a.Gap,b.Gap)>=.20&&
                        Math.Abs(len-rawLen)<3&&Math.Abs(len-name.Length*13.3)<=4){
                        var advanceCrop=await Local(g,w,new(){(x,y,len)}).ConfigureAwait(false);
                        var labels=advanceCrop.label[0].Select(CanonCaption).ToArray();
                        if(labels.Contains(name)&&!labels.Any(s=>s!=name&&BossGuide.Actors.ContainsKey(s)))
                            advances.Add(name);
                    }
                    else if(!known&&!inferred&&!banner&&!reserve&&name.Length is >=2 and <=5&&
                        Math.Min(a.Score,b.Score)>=.72&&Math.Min(a.Gap,b.Gap)>=.15&&
                        Math.Abs(len-rawLen)<3&&Math.Abs(len-name.Length*13.3)<=4){
                        var p=await LocalProof(data,w,new(){(x,y,len)}).ConfigureAwait(false);
                        if(p.advance[0]&&LabelSupported(name,p.label[0],local.Contains(name)?2:3))
                            advances.Add(name);
                    }
                    continue;
                }
                int? level=ReadLevel(rgb,w,h,x-152,y+35)??Contrast(rgb,w,h,x-152,y+35);
                if(level==null&&!banner&&a.Name==b.Name&&best.Score>=.77&&best.Gap>=.16&&
                    (printed||local.Contains(name))&&Math.Abs(len-rawLen)<4)
                    level=Digit(rgb,w,h,x-152,y+35,true,false,1);
                if(level>Max(actor.stars))level=null;
                if(input.Training.TryGetValue(name,out var old)){
                    if(level is int seen&&seen!=old)continue;
                    level=old;
                }
                if(same&&best.Score<.715&&level==null)continue;
                var item=new Seen(name,level,zero,banner);
                if(zero||banner)matchedRows.TryAdd(name,(j+1,(int)Math.Round(x*100d/w)));
                // If local OCR failed, require the complete pixel label under two cutoffs,
                // a printed verb, a separated runner-up and a correctly sized name strip.
                // Use for explicit review only; the check must never add a price.
                if(shortLine&&!known){
                    if(name.Length!=3||Math.Min(a.Score,b.Score)<.82||Math.Min(a.Gap,b.Gap)<.2||level==null)continue;
                    doubleCheck.Add(pending.Count);
                    pending.Add((x+1,y,len));detail.Add((item,best,false,printed,known,false));
                    continue;
                }
                if(twoLetter&&level!=null&&local.Contains(name)){found.Add(item);continue;}
                if(printed&&!known&&!banner&&zero&&name.Length==2&&len is >=26 and <=32&&level!=null&&
                   Math.Min(a.Score,b.Score)>=.82&&Math.Min(a.Gap,b.Gap)>=.18&&Math.Max(a.Gap,b.Gap)>=.225&&
                   legend.All(t=>!BossGuide.Actors.ContainsKey(t)||t==name)){found.Add(item);continue;}
                if(!known&&!reserve&&printed&&zero&&name.Length is >=2 and <=5&&
                    name.All(c=>c>=0x4e00&&c<=0x9fff)&&
                    Math.Abs(len-13.25*name.Length-2.0)<=3&&Math.Abs(rawLen-len)<3&&
                    Math.Min(a.Score,b.Score)>=.77&&Math.Min(a.Gap,b.Gap)>=.25&&
                    (level!=null||Math.Min(a.Score,b.Score)>=.85)&&
                    legend.All(s=>!BossGuide.Actors.ContainsKey(s)||s==name)){
                    found.Add(item);continue;
                }
                bool shape=best.Score>=.86&&best.Gap>=.21&&Math.Min(a.Score,b.Score)>=.76&&Math.Min(a.Gap,b.Gap)>=.14;
                if(latin&&printed&&zero&&shape&&level!=null&&legend.Any(k=>k.TrimStart('一','-')==name)){
                    found.Add(item);continue;
                }
                if(!reserve&&printed&&local.Contains(name)&&name.Length>=2){
                    found.Add(item);continue;
                }
                if(name.Length==1){
                    if((shape||stable&&best.Gap>.27)&&len is >=12 and <=19&&level!=null&&(printed||ActionMatch(g,w,y,x,marks)))found.Add(item);
                    continue;
                }
                if(half&&level==null)continue;
                if(half)both.Add(pending.Count);
                if(dual)pairwise.Add(pending.Count);
                if(corroborate&&best.Gap<.13)doubleCheck.Add(pending.Count);
                pending.Add((x+1,y,len));detail.Add((item,best,local.Contains(name),printed,known,shape));
            }
        }
        if(pending.Count>0){
            var extra=await Local(data,w,pending).ConfigureAwait(false);
            var retry=new List<int>();
            for(int i=0;i<pending.Count;i++){
                var (item,vote,raw,verb,known,shape)=detail[i];
                var (x,y,len)=pending[i];
                var words2=extra.label[i].Select(CanonCaption).ToArray();
                // A cropped suffix may itself be the name of a different operator.
                // Permit a shorter suffix only if the full name was also read twice.
                var hits=words2.Count(v=>v==item.Name);
                if(doubleCheck.Contains(i)&&(hits<2||words2.Any(z=>z!=""&&z!=item.Name)))continue;
                if(words2.Any(t=>t!=item.Name&&BossGuide.Actors.ContainsKey(t)&&
                    !(t.Length<item.Name.Length&&item.Name.EndsWith(t,StringComparison.Ordinal)&&hits>=2&&shape)))continue;
                if(item.Name.StartsWith("预备干员-",StringComparison.Ordinal)){
                    var reserveReads=words2.Concat(line.Where(t=>Math.Abs(t.y+.5*t.h-y-38)<5&&t.x>=x-42&&t.x<=x-12&&t.x+t.w<=x+76)
                        .Select(t=>CanonCaption(t.text))).ToArray();
                    if(!await SquadLabels.ConfirmReserve(g,w,x-21,y+29,len,20,vote,reserveReads).ConfigureAwait(false)){
                        if(!item.Banner||!item.ZeroMark||item.Level!=55||len is <85 or >90||vote.Score<.865||
                           !await SquadLabels.ReviewTail(g,w,x-21,y+29,len,vote,reserveReads).ConfigureAwait(false))continue;
                    }
                }else{
                    bool crisp=vote.Score>=.80&&vote.Gap>=.21;
                    bool weak=!known&&vote.Score<.75&&hits<2||
                        !raw&&hits==0&&!(item.Level!=null&&(shape||crisp)&&(verb||known||extra.recruit[i]));
                    if(weak&&!known&&!verb&&!raw&&hits<2&&!both.Contains(i)&&!doubleCheck.Contains(i)&&
                        item.Level!=null&&!item.Banner&&!item.ZeroMark&&item.Name.Length is 2 or 3&&
                        item.Name.All(c=>c>=0x4e00&&c<=0x9fff)&&Math.Abs(len-13.25*item.Name.Length-2)<=2&&
                        vote.Score>=.72&&vote.Gap>=.15&&x>=25&&x+len+6<w&&y+52<h&&
                        ActionMatch(g,w,y,x-1,marks)&&!ActionMatch(g,w,y,x-1,elite)&&
                        !line.Any(z=>Math.Abs(z.x+z.w*.5-x)<21&&Math.Abs(z.y+.5*z.h-y)<7&&z.text.Contains("进阶"))){
                        retry.Add(i);
                        continue;
                    }
                    if(weak||both.Contains(i)){
                        if(item.Level==null||!pairwise.Contains(i)||!verb||
                           words2.Any(t=>t!=""&&t!=item.Name&&BossGuide.Actors.ContainsKey(t)))continue;
                        if(!known&&!raw&&hits==0&&vote.Score<.82)continue;
                        if(!both.Contains(i)&&(!await SquadLabels.BothEnds(g,w,x-21,y+29,len,item.Name).ConfigureAwait(false)||
                            !await SquadLabels.BothEnds(data,w,x-21,y+29,len,item.Name).ConfigureAwait(false)))continue;
                    }
                }
                found.Add(item);
            }
            if(retry.Count is >0 and <=6&&found.Count+retry.Count<=15){
                var labels=await SmoothCaptions(g,data,w,retry.Select(i=>pending[i]).ToList()).ConfigureAwait(false);
                for(int j=0;j<retry.Count;j++){
                    var item=detail[retry[j]].item;
                    var id=BossGuide.Identity(item.Name);
                    if(found.Any(z=>BossGuide.Identity(z.Name)==id)||advances.Any(z=>BossGuide.Identity(z)==id)||
                       retry.Count(i=>BossGuide.Identity(detail[i].item.Name)==id)!=1)continue;
                    var text=labels[j].Select(CanonCaption).ToArray();
                    if(text.Any(n=>n!=""&&n!=item.Name&&BossGuide.Actors.ContainsKey(n)))continue;
                    if(Enumerable.Range(0,6).Count(k=>text[2*k]==item.Name&&text[2*k+1]==item.Name)>=4)
                        found.Add(item);
                }
            }
        }
        if(blocked.Count>0){
            // Conflicting evidence for a single-character name is never resolved
            // by preserving an earlier unverified full-page OCR token.
            found.RemoveAll(t=>blocked.Contains(t.Name));
            advances.RemoveAll(blocked.Contains);
            input=input with{Names=input.Names.Where(n=>!blocked.Contains(n)).ToArray(),
                Training=input.Training.Where(q=>!blocked.Contains(q.Key)).ToDictionary(q=>q.Key,q=>q.Value),
                SupplementaryHints=input.SupplementaryHints.Where(t=>!blocked.Any(n=>t==n||t.StartsWith(n+" Lv.",StringComparison.Ordinal))).ToArray()};
        }
        var promoted=advances.GroupBy(BossGuide.Identity).Where(z=>z.Count()==1).Select(z=>z.Single()).ToArray();
        var separate=promoted.Select(BossGuide.Identity).ToHashSet();
        var valid=found.Where(v=>!separate.Contains(BossGuide.Identity(v.Name))).GroupBy(t=>BossGuide.Identity(t.Name)).Where(a=>a.Count()==1).Select(a=>a.Single()).ToArray();
        if(valid.Length>15)return input;
        var training=input.Training.Where(t=>!separate.Contains(BossGuide.Identity(t.Key))).ToDictionary(p=>p.Key,p=>p.Value);
        foreach(var card in valid)
            if(card.Banner)training.Remove(card.Name);
            else if(card.Level is int value&&input.Names.Contains(card.Name))training.TryAdd(card.Name,value);
        var more=valid.Where(t=>!input.Names.Contains(t.Name)).Select(t=>t.Name+(t.Level==null||t.Banner?"":" Lv."+t.Level)).ToArray();
        var prior=input.SupplementaryHints.Where(t=>!promoted.Any(n=>t.StartsWith(n+" Lv.",StringComparison.Ordinal))&&!valid.Any(c=>t.StartsWith(c.Name+" Lv.",StringComparison.Ordinal)));
        foreach(var t in valid)
            if(matchedRows.TryGetValue(t.Name,out var rowHit))freeRows.Remove(rowHit);
        return input with{CheckFreeRows=freeRows.Select(t=>t.row).Distinct().OrderBy(t=>t).ToArray(),
            FreeSpots=freeRows.Count is >0 and <=3?string.Join("、",freeRows.OrderBy(t=>t.row).ThenBy(t=>t.percent)
                .Select(t=>"第"+t.row+"行约"+t.percent+"%处")):"",VisiblePromotions=promoted,UnreadPromotions=promotionCount-promoted.Length,ReviewCards=valid,Training=training,SupplementaryHints=more.Concat(prior).ToArray(),
            UnnamedFree=Math.Max(0,frees-valid.Count(t=>t.ZeroMark||t.Banner))};
    }
}