// SPDX-License-Identifier: AGPL-3.0-only
#nullable enable
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Tide;

// This is a read-only candidate for the CURRENT recruit card. It must never write a training
// level to the roster or infer elite rank, skill levels, masteries or modules from the digits.
internal static partial class VoucherLevels
{
    internal static int Max(int stars)=>stars switch {1 or 2=>30,3=>55,4=>70,5=>80,6=>90,_=>0};
    static readonly (int x,int y)[] arc=Enumerable.Range(-13,27).Select(i=>(
        (int)Math.Round(9.4*Math.Cos(i*Math.PI/16)),(int)Math.Round(9.4*Math.Sin(i*Math.PI/16)))).ToArray();
    static int? ReadLevel(byte[] image,int width,int height,double x,double y)
        =>Digit(image,width,height,x,y,false);
    static int? Contrast(byte[] image,int width,int height,double x,double y)
        =>Digit(image,width,height,x,y,true);
    static int? Digit(byte[] image,int width,int height,double x,double y,bool faded,bool neutral=false,int shift=0)
    {
        if(x<20||x>=width-20||y<20||y>=height-20)return null;
        int Hue(int px,int py){
            int i=(py*width+px)*4;
            return Math.Min(image[i+2],image[i+1])-image[i];
        }
        int White(int px,int py){
            int i=(py*width+px)*4;
            return Math.Min(Math.Min(image[i+2],image[i+1]),image[i]);
        }
        int u=0,v=0,score=0;
        for(int yy=(int)y-6;yy<=(int)y+6;yy++)
        for(int xx=(int)x-6;xx<=(int)x+6;xx++){
            int sum=0;foreach(var d in arc)sum+=Math.Clamp(Hue(xx+d.x,yy+d.y),0,140);
            if(sum>score){score=sum;u=xx;v=yy;}
        }
        if(score<(faded?1350:2250)||Math.Abs(u-x)>(faded?3:4)||Math.Abs(v-y)>(faded?3:4)||
            arc.Count(d=>Hue(u+d.x,v+d.y)>(faded?32:45))<22)return null;
        double top=0,bottom=0,left=0,right=0,dx1=0,dx2=0,dy1=0,dy2=0;
        for(int j=-11;j<=11;j++)for(int i=-11;i<=11;i++){
            if(i*i+j*j is <55 or >133)continue;
            int a=Math.Clamp(Hue(u+i,v+j)-35,0,120);
            if(Math.Abs(i)<=5){
                if(j<0){top+=a;dy1+=j*a;}else if(j>0){bottom+=a;dy2+=j*a;}
            }
            if(Math.Abs(j)>=4){
                if(i<0){left+=a;dx1+=i*a;}else if(i>0){right+=a;dx2+=i*a;}
            }
        }
        if(left<100||right<100||top<100||bottom<100)return null;
        double cx=u+(dx1/left+dx2/right)/2,cy=v+(dy1/top+dy2/bottom)/2;
        double floor=64;
        int strength=0,origin=0;
        if(faded){
            // The ring may survive the card dimmer while the digits lose contrast.
            // Estimate ink locally. Require clean side bands and two compatible decodes.
            var patch=new int[117];int pos=0;
            for(int j=-4;j<=4;j++)for(int i=-6;i<=6;i++)
                patch[pos++]=White((int)Math.Round(cx)+i,(int)Math.Round(cy)+j);
            Array.Sort(patch);
            int lo=patch[27],hi=patch[111];
            if(hi-lo<72||hi<116||lo>=110)return null;
            strength=hi-lo;origin=lo;
            floor=neutral?64:lo+strength*(shift==3?.26:.16);
        }
        // Keep the winning and runner-up levels distinct across subpixel alignments.
        double[] z=new double[140],peaks=new double[templates.Length];
        // A single 45 reading is not a class. Separately match both halves to
        // the independently observed 40 and 55 shapes, excluding the 45 exemplar.
        double compound=0;
        var first=templates.First(t=>t.level==40&&t.count>=3).shape;
        var secondDigit=templates.First(t=>t.level==55&&t.count>=3).shape;
        int window=shift!=0?3:1;
        for(int qy=-window;qy<=window;qy++)for(int qx=-window;qx<=window;qx++){
        double sum2=0;
        for(int j=0;j<10;j++)for(int i=0;i<14;i++){
            double tx=i-6.5+cx+(shift==0?.40:.30)*qx,ty=j-4.5+cy+(shift==0?.32:.30)*qy;
            int l=(int)tx,k=(int)ty;
            double a=tx-l,b=ty-k;
            var ink=Math.Max(0,(1-a)*(1-b)*White(l,k)+a*(1-b)*White(l+1,k)+
                (1-a)*b*White(l,k+1)+a*b*White(l+1,k+1)-floor);
            z[14*j+i]=ink;sum2+=ink*ink;
        }
        if(sum2<(faded?23500:45000))continue;
        double aa=0,bb=0,ab=0,cc=0,dd=0,cd=0;
        for(int i=0;i<z.Length;i++){
            double x0=z[i],target=i%14<7?first[i]:secondDigit[i];
            if(i%14<7){aa+=x0*x0;bb+=target*target;ab+=x0*target;}
            else{cc+=x0*x0;dd+=target*target;cd+=x0*target;}
        }
        if(aa>sum2*.2&&cc>sum2*.2)
            compound=Math.Max(compound,Math.Min(ab/Math.Sqrt(aa*bb),cd/Math.Sqrt(cc*dd)));
        for(int j=0;j<templates.Length;j++){
            var item=templates[j];
            double sim=0;
            for(int i=0;i<z.Length;i++)sim+=z[i]*item.shape[i];
            sim/=Math.Sqrt(sum2)*10000;
            peaks[j]=Math.Max(peaks[j],sim);
        }
        }
        double best=0,second=0;int chosen=0,n=0;
        for(int j=0;j<templates.Length;j++){
            var item=templates[j];double sim=peaks[j];
            if(sim>best){second=best;best=sim;chosen=item.level;n=item.count;}
            else if(sim>second)second=sim;
        }
        // A real narrow digit has two visible backgrounds. An opaque, uniform
        // block spanning one entire side of the number removes that evidence.
        if(chosen==1){
            int ox=(int)Math.Round(x),oy=(int)Math.Round(y);
            foreach(int side in new[]{-1,1}){
                int lo=255,hi=0,lo2=255,hi2=0;
                for(int j=-4;j<=4;j++)for(int i=2;i<=6;i++){
                    int level=White(ox+side*i,oy+j),color=Hue(ox+side*i,oy+j);
                    lo=Math.Min(lo,level);hi=Math.Max(hi,level);
                    lo2=Math.Min(lo2,color);hi2=Math.Max(hi2,color);
                }
                if(hi-lo<=1&&hi2-lo2<=1)return null;
            }
        }
        // Retry a blank on the very same frame. The badge and the text can land on
        // different sampling phases in a rescaled stream. Preserve the original
        // decoder. Constrain the refinement to less than a pixel and cross-check
        // all three exposure settings. No extrapolation from the operator's rarity.
        if(shift!=0){
            if(score<1750||n<3||!faded)return null;
            if(chosen==1){
                if(strength<100||n<10||best<.975||best-second<.36)return null;
                int ox=(int)Math.Round(cx),oy=(int)Math.Round(cy),rows=0,ink=0;
                for(int j=-4;j<=4;j++){
                    bool has=false;
                    for(int i=-6;i<=6;i++){
                        int z0=White(ox+i,oy+j)-origin;
                        if(Math.Abs(i)>=4&&z0>strength*.24)return null;
                        if(z0>strength*.55){has=true;ink++;}
                    }
                    if(has)rows++;
                }
                if(rows<6||ink<9||ink>33)return null;
            }else{
                if(chosen<10||best<(shift==1?.963:.934)||best-second<(shift==1?.038:.028))return null;
            }
            if(shift<3&&Digit(image,width,height,x,y,true,shift==1,shift+1)!=chosen)return null;
            return chosen;
        }
        if(chosen==45&&n==1&&score>=2250&&compound>=.945&&best>=.962&&best-second>=.080){
            if(!faded&&Digit(image,width,height,x,y,true)!=chosen)return null;
            if(faded&&!neutral&&Digit(image,width,height,x,y,true,true)!=chosen)return null;
            return chosen;
        }
        if(faded){
            if(chosen==1){
                if(n<3||score<1750||best<.963||best-second<.48)return null;
                if(!neutral&&Digit(image,width,height,x,y,true,true)!=chosen)return null;
                return 1;
            }
            if(n<3||best<(neutral?.915:.955)||best-second<(neutral?.025:.038))return null;
            if(!neutral&&Digit(image,width,height,x,y,true,true)!=chosen)return null;
            return chosen;
        }
        return n>=3&&best>=(chosen==1?.935:.973)&&best-second>=.035?chosen:null;
    }
    // Admit a fuzzy action only with two independent, locally legible buttons from THIS screen.
    static bool ActionMatch(byte[] g,int w,int y,int x,Box[] marks)
    {
        if(y<11||y+11>=g.Length/w||x<18||x+18>=w)return false;
        int hits=0;
        foreach(var b in marks){
            int xx=(int)Math.Round(b.x+b.w/2),yy=(int)Math.Round(b.y+b.h/2);
            if(xx<18||xx+18>=w||yy<11||yy+11>=g.Length/w||Math.Abs(yy-y)<40&&Math.Abs(xx-x)<40)continue;
            double best=0;
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                double dot=0,A=0,B=0;
                for(int dy=-7;dy<=7;dy++)for(int dx=-13;dx<=13;dx++){
                    int a=Math.Max(0,g[(y+dy)*w+x+dx]-94);
                    int v=Math.Max(0,g[(yy+dy+j)*w+xx+dx+i]-94);
                    dot+=a*v;A+=a*a;B+=v*v;
                }
                if(A>150000&&B>150000)best=Math.Max(best,dot/Math.Sqrt(A*B));
            }
            if(best>=.925&&++hits>=2)return true;
        }
        return false;
    }
    // Each crop covers one verb and one label only. A grid position is never evidence of a
    // recruit action. It can merely tell us where to perform a second, local OCR pass.
    internal static async Task<(bool[] recruit,string[][] label)> Local(byte[] gray,int w,List<(int x,int y,int len)> cells)
    {
        var proof=await LocalProof(gray,w,cells).ConfigureAwait(false);
        return (proof.recruit,proof.label);
    }
    static async Task<(bool[] recruit,string[][] label,bool[] advance)> LocalProof(byte[] gray,int w,List<(int x,int y,int len)> cells)
    {
        const int cw=212,ch=112;
        int width=4*cw;
        var pixels=new byte[width*ch*cells.Count];Array.Fill(pixels,(byte)255);
        int[] cuts={0,104,135,161};
        for(int n=0;n<cells.Count;n++){
            var (x,y,len)=cells[n];
            for(int k=0;k<cuts.Length;k++)for(int kind=0;kind<2;kind++){
                int left=kind==0?x-17:x-21,top=kind==0?y-10:y+29;
                int edge=kind==0?34:len;
                for(int j=0;j<40;j++)for(int i=0;i<2*edge;i++){
                    byte v=gray[(top+j/2)*w+left+i/2];
                    pixels[(ch*n+7+kind*55+j)*width+cw*k+12+i]=(byte)(k==0?255-v:v>=cuts[k]?0:255);
                }
            }
        }
        var test=BitmapSource.Create(width,ch*cells.Count,96,96,PixelFormats.Gray8,null,pixels,width);
        test.Freeze();
        var ocr=await LocalVision.Read(test).ConfigureAwait(false);
        string Word(int n,int k,int v)=>string.Concat(ocr.Where(b=>(int)((b.x+.5*b.w)/cw)==k&&
            (int)((b.y+.5*b.h)/ch)==n&&((b.y+.5*b.h)%ch<54?0:1)==v).OrderBy(b=>b.x).Select(b=>b.text)).Replace(" ","");
        var exact=new bool[cells.Count];var labels=new string[cells.Count][];
        var advance=new bool[cells.Count];
        for(int i=0;i<cells.Count;i++){
            var verbs=Enumerable.Range(0,4).Select(k=>Word(i,k,0)).ToArray();
            exact[i]=verbs.Count(z=>z=="招募")>=2&&!verbs.Any(z=>z.Contains("进阶"));
            advance[i]=verbs.Count(z=>z=="进阶")>=3&&!verbs.Any(z=>z.Contains("招募"));
            labels[i]=Enumerable.Range(0,4).Select(k=>Word(i,k,1)).ToArray();
        }
        return (exact,labels,advance);
    }
    internal static async Task<RosterReader.Result> Read(BitmapSource im,Box[] words,RosterReader.Result input)
    {
        if(Catalog.Topic!="blackflow"||input.Source!="招募列表"||input.Eligible||input.Names.Length<2||
            im.PixelHeight is <720 or >4320||im.PixelWidth<im.PixelHeight*1.5||im.PixelWidth>im.PixelHeight*2.1)return input;
        double scale=720.0/im.PixelHeight;
        var normalized=words.Select(b=>new Box(b.text,b.x*scale,b.y*scale,b.w*scale,b.h*scale)).ToArray();
        var marks=normalized.Where(b=>b.text=="招募"&&b.h is >=9 and <=17&&b.w is >=19 and <=30&&
            b.x>355&&b.y is >95 and <590).ToArray();
        if(marks.Length is <3 or >16)return input;
        BitmapSource frame=im;
        if(scale!=1)frame=new TransformedBitmap(im,new ScaleTransform(scale,scale));
        int w=frame.PixelWidth,h=frame.PixelHeight;
        var g=new byte[w*h];var rgb=new byte[w*h*4];
        new FormatConvertedBitmap(frame,PixelFormats.Gray8,null,0).CopyPixels(g,w,0);
        new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0).CopyPixels(rgb,w*4,0);
        var candidates=new List<(string name,int level)>();
        var seen=new HashSet<string>();var repeated=new HashSet<string>();
        var controls=marks.ToList();
        foreach(var col in marks){
            double X=col.x+.5*col.w;
            var cluster=marks.Where(b=>Math.Abs(b.x+.5*b.w-X)<3).ToArray();
            if(cluster.Length<3)continue;
            foreach(var row in marks){
                double Y=row.y+.5*row.h;
                if(!cluster.Any(z=>Math.Abs(Math.Abs(z.y+.5*z.h-Y)-111)<3)||
                   controls.Any(t=>Math.Abs(t.x+.5*t.w-X)<6&&Math.Abs(t.y+.5*t.h-Y)<8)||
                   normalized.Any(t=>t.text.Contains("进阶")&&Math.Abs(t.x+.5*t.w-X)<35&&Math.Abs(t.y+.5*t.h-Y)<12))continue;
                controls.Add(new Box("",X-12,Y-6,24,12));
            }
        }
        if(controls.Count>16)return input;
        var retry=new List<(int x,int y,int len)>();
        var details=new List<(SquadLabels.Vote vote,int level,bool inferred,bool known,bool raw)>();
        foreach(var b in controls){
            double x=b.x+.5*b.w,y=b.y+.5*b.h;
            if(!marks.Any(c=>Math.Abs(c.x+.5*c.w-x)<=4&&Math.Abs(Math.Abs(c.y+.5*c.h-y)-111)<=4))continue;
            var local=normalized.Where(t=>Math.Abs(t.y+.5*t.h-y-38)<4&&t.h is >=9 and <=18&&
                t.x>=x-42&&t.x<=x-13&&t.x+t.w<=x+72)
                .Select(t=>t.text.TrimStart('=','．','、','.', '＝','，','·','•','－')).Where(BossGuide.Actors.ContainsKey)
                .ToArray();
            if(local.Length>1)continue;
            if(local.Length==1&&!seen.Add(local[0])){repeated.Add(local[0]);continue;}
            if(x+22>=w||HasBanner(rgb,w,(int)Math.Round(x),(int)Math.Round(y)))continue;
            if(ReadLevel(rgb,w,h,x-152,y+35) is not int level)continue;
            // Check the same card's local ink, not a name in a neighbouring row or a side panel.
            int left=(int)Math.Round(x)-21,baseY=(int)Math.Round(y)+29,end=0;
            if(left<0||left+92>=w||baseY<0||baseY+20>=h)continue;
            for(int i=0;i<88;i++){
                int count=0;
                for(int j=2;j<18;j++)if(g[(baseY+j)*w+left+i]>115)count++;
                if(count<2)continue;
                if(end>=9&&i-end>=7)break;
                end=i;
            }
            if(end<7)continue;
            SquadLabels.PrepareNames();
            var check=await SquadLabels.Compare(g,w,left,baseY,end+3,20).ConfigureAwait(false);
            var name=check.Name;
            if(!BossGuide.Actors.TryGetValue(name,out var actor)||level>Max(actor.stars)||
               Math.Abs(end-13.2*name.Length)>6)continue;
            bool already=input.Names.Contains(name);
            if(local.Length!=0&&local[0]!=name)continue;
            if(local.Length==0&&!seen.Add(name)){repeated.Add(name);continue;}
            if(b.text=="招募"&&local.Length==1&&check.Score>=(already?.68:.80)&&check.Gap>=(already?.075:.135)&&
               (name.Length>1||already&&check.Score>=.87&&check.Gap>=.18)){
                candidates.Add((name,level));continue;
            }
            if(check.Score<.74||check.Gap<.11||baseY<40)continue;
            retry.Add((left+21,baseY-29,end+3));details.Add((check,level,b.text=="",already,local.Length!=0));
        }
        if(retry.Count!=0){
            var panel=await Local(g,w,retry).ConfigureAwait(false);
            var uncertain=new List<int>();
            for(int i=0;i<retry.Count;i++){
                var (check,level,inferred,known,raw)=details[i];
                var (x,y,len)=retry[i];
                if(inferred&&!panel.recruit[i]&&!ActionMatch(g,w,y,x,marks))continue;
                string name=check.Name;
                var reads=panel.label[i];
                if(reads.Any(t=>BossGuide.Actors.ContainsKey(t)&&t!=name))continue;
                int agree=reads.Count(t=>t==name);
                if(name.Length==1){
                    if(check.Score<.87||check.Gap<.18||len is <12 or >20||!known&&!panel.recruit[i])continue;
                    if(agree<2&&!(check.Score>=.89&&check.Gap>=.25&&reads.All(string.IsNullOrWhiteSpace)&&
                        !inferred&&panel.recruit[i]&&CompactTicket.Decide(reads,check,len,111)==name))continue;
                }else if(agree<(known&&raw||check.Score>=.83&&check.Gap>=.20?1:2)&&
                    !(known&&check.Score>=.82&&check.Gap>=.17&&!inferred)){
                    if(inferred&&check.Score>=.83&&check.Gap>=.20&&ActionMatch(g,w,y,x,marks))uncertain.Add(i);
                    continue;
                }
                candidates.Add((name,level));
            }
            // Never fill missing names by grid order. A borderline strip needs both offsets
            // on the same pixels, no competing operator, and independent local verb support.
            if(uncertain.Count is 1 or 2){
                var pair=new List<(int x,int y,int len)>();
                foreach(int i in uncertain){
                    var (x,y,len)=retry[i];
                    pair.Add((x-1,y,len+1));pair.Add((x+1,y,len-1));
                }
                var more=await Local(g,w,pair).ConfigureAwait(false);
                for(int j=0;j<uncertain.Count;j++){
                    var d=details[uncertain[j]];string name=d.vote.Name;
                    var a=more.label[2*j];var b=more.label[2*j+1];
                    if(a.Contains(name)&&b.Contains(name)&&!a.Concat(b).Any(t=>BossGuide.Actors.ContainsKey(t)&&t!=name))
                        candidates.Add((name,d.level));
                }
            }
        }
        // The same short card caption can depict distinct jobs. It cannot certify a form.
        var hits=candidates.Where(z=>BossGuide.Identity(z.name)!="阿米娅"&&!repeated.Contains(z.name))
            .ToDictionary(z=>z.name,z=>z.level);
        if(hits.Count==0)return input;
        var names=input.Names.Concat(hits.Keys).Distinct().ToArray();
        if(names.Length>20)return input;
        // A better transcription of a partial ticket is not an exhaustive roster.
        // Keep supplemental readings display-only. Never offer a new paid entry without human input.
        var seenNames=input.Names.ToHashSet();
        return input with{
            Training=hits.Where(k=>seenNames.Contains(k.Key)).ToDictionary(k=>k.Key,k=>k.Value),
            SupplementaryHints=hits.Where(k=>!seenNames.Contains(k.Key)).Select(k=>k.Key+" Lv."+k.Value).ToArray()};

    }
}
