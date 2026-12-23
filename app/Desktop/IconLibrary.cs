// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using Bento.Strategy;
namespace Bento.Kitchen;

using System.IO;
using System.Threading;
using System.Windows.Media.Imaging;

internal readonly record struct HoverPlace(double U,double V)
{
    public bool Valid=>U>=0&&V>=0&&U<1&&V<1;
    public bool Near(HoverPlace p)=>Math.Abs(p.U-U)<=.010&&Math.Abs(p.V-V)<=.016;
}
internal sealed record IconCandidate(string Id,HoverPlace Position,double Error,double Margin);

// In-memory descriptors only. A stationary pointer supplies the search area, not
// an application-wide screenshot. No click, screen position or bitmap is saved.
internal sealed class IconLibrary
{
    const int Side=26,Move=7,Frame=Side+Move*2;
    readonly record struct Pixel(int At,int R,int G,int B){
        internal int Tone=>(R*3+G*6+B)/10;
    }
    sealed record Pattern(string Id,Pixel[] Probes,Pixel[] Full,int Penalty,Ink[] Signature,Stroke[] Strokes,Ink[] Detail);
    bool complete;
    // Missing a near neighbour can turn an abstention into a false match. Keep
    // the imported reference in memory until the rest of its family arrives.
    readonly HashSet<string> awaiting=new(StringComparer.Ordinal);
    internal int Awaiting=>awaiting.Count;
    internal string[] Missing {get;private set;}=Array.Empty<string>();
    readonly Pattern[] templates;
    // Bind extra caution to equipment series with shared covers or tier marks.
    // This uses the names in the local catalog, never an embedded picture.
    readonly HashSet<string> similar=new(StringComparer.Ordinal);
    readonly HashSet<string> competing=new(StringComparer.Ordinal);
    internal IconLibrary Guard(IEnumerable<Benefit> inventory){
        var result=new IconLibrary(templates);
        var collection=inventory.ToArray();
        var groups=collection.GroupBy(b=>RelicNames.Series(b.Name),StringComparer.Ordinal)
            .Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.Ordinal);
        foreach(var row in collection){
            string n=row.Name;
            if(n.StartsWith("支援",StringComparison.Ordinal)||n.Contains("国王")||
               n.Length>3&&n[2]=='-'||groups.Contains(RelicNames.Series(n)))
                result.similar.Add(row.Id);
        }
        string Family(Benefit r){
            string name=RelicNames.Series(r.Name);
            if(groups.Contains(name))return name;
            if(name.Contains("国王"))return "国王";
            if(name.StartsWith("支援",StringComparison.Ordinal))return "支援";
            if(name.Length>3&&name[2]=='-')return "职业";
            return "";
        }
        var known=new HashSet<string>(Ids,StringComparer.Ordinal);
        static string PeerSet(Benefit item){
            if(item.Theme==5&&item.Id.StartsWith("rogue_5_relic_custog_",StringComparison.Ordinal))return "界园组合";
            string key=RelicNames.Series(item.Name);
            // Fold canonicalizes both full-width colons and the grade separator.
            int pos=key.IndexOfAny(new[]{'-',':','·'});
            // Profession manuals share covers across different prefixes. A tiny
            // badge or a hand symbol cannot be distinguished from an absent peer.
            if(pos==2&&key[pos]=='-')return item.Grant is >0 and <9?"指定职业典训":"职业书册";
            if(key.EndsWith("之手",StringComparison.Ordinal))return "之手";
            if(pos>=2)return key.Substring(0,pos);
            if(key.StartsWith("支援",StringComparison.Ordinal))return "支援";
            if(key.Contains("国王"))return "国王";
            return "";
        }
        var missing=new SortedSet<string>(StringComparer.Ordinal);
        foreach(var group in collection.Where(b=>RelicNames.Fold(b.Name)==RelicNames.Series(b.Name)).GroupBy(PeerSet)){
            if(group.Key==""||!group.Any(b=>known.Contains(b.Id))||group.All(b=>known.Contains(b.Id)))continue;
            foreach(var b in group){
                if(known.Contains(b.Id))result.awaiting.Add(b.Id);
                else missing.Add(b.Name);
            }
        }
        result.Missing=missing.ToArray();
        result.complete=templates.Length>=32&&collection.GroupBy(b=>RelicNames.Series(b.Name))
            .All(group=>group.Any(row=>known.Contains(row.Id)&&RelicNames.Fold(row.Name)==group.Key));
        foreach(var family in collection.GroupBy(Family)){
            if(family.Key==""||family.Count()<3||!family.All(p=>known.Contains(p.Id)))continue;
            foreach(var p in family)result.competing.Add(p.Id);
        }
        return result;
    }
    IconLibrary(Pattern[] entries)=>templates=entries;
    internal static IconLibrary Empty {get;}=new(Array.Empty<Pattern>());
    internal int Count=>templates.Length;
    internal string[] Ids=>templates.Select(p=>p.Id).ToArray();
    internal IconLibrary Add(IEnumerable<(string id,string file)> choices,CancellationToken cancel=default)
    {
        var map=templates.ToDictionary(x=>x.Id);
        int files=0;
        foreach(var (id,file) in choices){
            cancel.ThrowIfCancellationRequested();
            if(++files>400)throw new ArgumentException("一次最多选择 400 张本地图标。");
            try{
                var template=Decode(id,file);
                if(template!=null)map[id]=template;
            }catch(Exception ex)when(ex is not (OutOfMemoryException or OperationCanceledException)){ }
        }
        return new IconLibrary(map.Values.OrderBy(b=>b.Id,StringComparer.Ordinal).ToArray());
    }
    internal static BitmapSource? LocalImage(string file)
    {
        if(!Path.IsPathRooted(file)||file.StartsWith(@"\\",StringComparison.Ordinal)||file.StartsWith("//",StringComparison.Ordinal)
            ||file.IndexOf(':',2)>=0||!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase))return null;
        if(new DriveInfo(Path.GetPathRoot(file)!).DriveType==DriveType.Network||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return null;
        using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length is <80 or >3145728)return null;
        var capture=new PngBitmapDecoder(input,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnDemand);
        if(capture.Frames.Count!=1)return null;
        var first=capture.Frames[0];
        int w=first.PixelWidth,h=first.PixelHeight;
        if(w is <20 or >768||h is <20 or >768||Math.Min(w,h)*4<Math.Max(w,h))return null;
        var source=new FormatConvertedBitmap(first,PixelFormats.Bgra32,null,0);
        var content=new byte[w*h*4];source.CopyPixels(content,4*w,0);
        var frozen=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,content,4*w);
        frozen.Freeze();
        return frozen;
    }
    static Pattern? Decode(string key,string file)
    {
        var source=LocalImage(file);if(source==null)return null;
        return Shape(key,source,false)??Shape(key,source,true);
    }
    static Pattern? Shape(string key,BitmapSource source,bool thin)
    {
        int w=source.PixelWidth,h=source.PixelHeight,sz=Math.Max(w,h);
        var bytes=new byte[4*w*h];source.CopyPixels(bytes,w*4,0);
        var all=new List<Pixel>();
        int Step(int i,int span)=>(int)Math.Round((span-sz)*.5+sz*i/(double)Side);
        for(int j=0;j<Side;j++)for(int i=0;i<Side;i++){
            int left=Step(i,w),top=Step(j,h),right=Step(i+1,w),bottom=Step(j+1,h);
            if(left<0||top<0||right>w||bottom>h)continue;
            int r=0,g=0,b=0,a=0;
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++){
                int k=(y*w+x)<<2;
                b+=bytes[k];g+=bytes[k+1];r+=bytes[k+2];a+=bytes[k+3];
            }
            int count=(right-left)*(bottom-top);
            if(count==0||a<count*(thin?160:232))continue;
            all.Add(new Pixel(j*Frame+i,r/count,g/count,b/count));
        }
        if(all.Count<18)return null;
        var ordered=all.OrderBy(x=>x.Tone).ToArray();
        int contrast=ordered[ordered.Length*9/10].Tone-ordered[ordered.Length/10].Tone;
        if(contrast<13)return null;
        int penalty=thin?10:all.Count<58||contrast<44?12:0;
        var probes=new List<Pixel>();
        // Contrast pairs at distinct positions cheaply prune the translation search.
        int cut=ordered.Length/26;
        for(int i=cut;i<ordered.Length/2&&probes.Count<14;i++){
            foreach(int k in new[]{ordered.Length-1-i,i}){
                var p=ordered[k];
                if(probes.All(q=>Math.Abs(q.At/Frame-p.At/Frame)+Math.Abs(q.At%Frame-p.At%Frame)>(penalty==0?3:1)))probes.Add(p);
            }
        }
        return probes.Count<9?null:new Pattern(key,probes.ToArray(),all.ToArray(),penalty,Signature(bytes,w,h),thin?Strokes(bytes,w,h):Array.Empty<Stroke>(),thin?Signature(bytes,w,h,Grid*2):Array.Empty<Ink>());
    }
    static int Difference(Pixel p,int pixel)=>Math.Abs(p.B-(pixel&255))+
        Math.Abs(p.G-((pixel>>8)&255))+Math.Abs(p.R-((pixel>>16)&255));
    static int Cost(Pattern shape,int[] image,int origin,int previous)
    {
        var tries=shape.Probes;
        int first=Difference(tries[0],image[origin+tries[0].At]);
        if(first>268)return previous;
        int err=first+Difference(tries[1],image[origin+tries[1].At]);
        if(err>368)return previous;
        for(int i=2;i<tries.Length;i++){
            var probe=tries[i];err+=Difference(probe,image[origin+probe.At]);
            if(i==5&&err>812)return previous;
        }
        if(err>tries.Length*118)return previous;
        var set=shape.Full;int sum=0,cut=Math.Min(112,previous)*set.Length;
        foreach(var p in set){
            sum+=Difference(p,image[origin+p.At]);
            if(sum>=cut)return previous;
        }
        return Math.Min(previous,sum/set.Length);
    }
    // Optional second pass for a dimmed foreground. Limit the correction to
    // one common contrast term, with no per-channel hue correction. Ignore
    // clipped highlights only if enough other cells still prove the match.
    static int Dimmed(Pixel[] points,int[] raw,int width,int[] a,int[] b,int original)
    {
        double n=0,sx=0,sy=0,xx=0,xy=0,yy=0;
        foreach(var p in points){
            int u=p.At%Frame,v=p.At/Frame;
            int count=(a[u+1]-a[u])*(b[v+1]-b[v]);
            if(count<=0)return original;
            int r=0,g=0,blue=0;
            for(int y=b[v];y<b[v+1];y++){
                int last=y*width+a[u+1];
                for(int x=y*width+a[u];x<last;x++){
                    int pixel=raw[x];r+=(pixel>>16)&255;g+=(pixel>>8)&255;blue+=pixel&255;
                }
            }
            r/=count;g/=count;blue/=count;
            if(r>241&&g>241&&blue>241&&p.Tone<163)continue;
            n+=3;sx+=p.R+p.G+p.B;sy+=r+g+blue;xx+=p.R*p.R+p.G*p.G+p.B*p.B;
            xy+=r*p.R+g*p.G+blue*p.B;yy+=r*r+g*g+blue*blue;
        }
        if(n<points.Length*2.53)return original;
        double dx=xx-sx*sx/n,dy=yy-sy*sy/n,cov=xy-sx*sy/n;
        if(dx<1100*n||dy<600*n||cov*cov<.91*dx*dy)return original;
        double scale=cov/dx,offset=(sy-scale*sx)/n;
        if(scale<.72||scale>1.09||offset< -20||offset>41)return original;
        double residual=Math.Sqrt(Math.Max(0,dy-cov*scale)/n);
        return Math.Min(original,(int)Math.Round(2.1*residual+4));
    }
    // The primary matcher ignores translucent cells. In complete catalogues we
    // can also verify the full silhouette at sub-pixel offsets, using the local
    // background. A second template with a comparable fit still vetoes a match.
    const int Grid=20;
    readonly record struct Ink(int R,int G,int B,int Alpha);
    readonly record struct Stroke(int At,Ink Color);
    static Stroke[] Strokes(byte[] raw,int w,int h){
        var projected=Signature(raw,w,h,Side);
        return projected.Select((p,k)=>new Stroke(k/Side*Frame+k%Side,p))
            .Where(s=>s.Color.Alpha>=110).OrderByDescending(s=>s.Color.Alpha).Take(42).ToArray();
    }
    // Thin lines have few opaque cells. Estimate the colour beneath them from
    // the corners, then propose a position for the full independent check.
    static int Outline(Stroke[] lines,int[] pixels,int at,int previous){
        int a=pixels[at],b=pixels[at+Side-1];
        int c=pixels[at+Frame*(Side-1)],d=pixels[at+(Frame+1)*(Side-1)];
        int Average(int i)=>(((a>>i)&255)+((b>>i)&255)+((c>>i)&255)+((d>>i)&255))>>2;
        int r=Average(16),g=Average(8),blue=Average(0);
        int sum=0,cap=previous*lines.Length;
        foreach(var point in lines){
            var p=point.Color;int pixel=pixels[at+point.At];int k=255-p.Alpha;
            sum+=Math.Abs(p.R+k*r/255-((pixel>>16)&255))+Math.Abs(p.G+k*g/255-((pixel>>8)&255))+
                 Math.Abs(p.B+k*blue/255-(pixel&255));
            if(sum>=cap)return previous;
        }
        return sum/lines.Length;
    }
    static Ink[] Signature(byte[] raw,int w,int h,int grid=Grid){
        var ink=new Ink[grid*grid];int scale=Math.Max(w,h);
        const int taps=5,count=taps*taps;
        for(int y=0;y<grid;y++)for(int x=0;x<grid;x++){
            int r=0,g=0,b=0,alpha=0;
            for(int j=0;j<taps;j++)for(int i=0;i<taps;i++){
                int u=(int)Math.Floor((w-scale)*.5+(x+(i+.5)/taps)*scale/grid);
                int v=(int)Math.Floor((h-scale)*.5+(y+(j+.5)/taps)*scale/grid);
                if(u<0||v<0||u>=w||v>=h)continue;
                int pos=(v*w+u)*4,a=raw[pos+3];
                b+=raw[pos]*a;g+=raw[pos+1]*a;r+=raw[pos+2]*a;alpha+=a;
            }
            ink[y*grid+x]=new Ink(r/(count*255),g/(count*255),b/(count*255),alpha/count);
        }
        return ink;
    }
    static int Sqr(int n)=>n*n;
    static int Residual(Ink[] pattern,Ink[] pixels,Ink bg,int limit){
        int sum=0;
        for(int i=0;i<pattern.Length;i++){
            var p=pattern[i];var s=pixels[i];int a=255-p.Alpha;
            sum+=Sqr(p.R+a*bg.R/255-s.R)+Sqr(p.G+a*bg.G/255-s.G)+Sqr(p.B+a*bg.B/255-s.B);
            if(sum>=limit)return limit;
        }
        return sum;
    }
    static Ink ReadPoint(int[] input,int w,double x,double y){
        int l=(int)x,t=(int)y,o=t*w+l;
        int a=(int)((x-l)*256),b=(int)((y-t)*256);
        int tl=input[o],tr=input[o+1],bl=input[o+w],br=input[o+w+1];
        int Channel(int k)=>((((tl>>k)&255)*(256-a)+((tr>>k)&255)*a)*(256-b)+
                             (((bl>>k)&255)*(256-a)+((br>>k)&255)*a)*b)>>16;
        return new Ink(Channel(16),Channel(8),Channel(0),0);
    }
    IconCandidate? VerifyShape(int index,int[] input,int width,int height,(double x,double y,double length) pose,HoverPlace cursor,bool sparse=false){
        var shape=templates[index].Signature;
        int total=Grid*Grid;
        var sample=new Ink[total];
        var aligned=new Ink[total];
        int maxRms=sparse?8:13,range=sparse?2:1;
        double dz=sparse?.026:.04,delta=sparse?.20:.32;
        int best=total*3*maxRms*maxRms;
        Ink background=default;bool ok=false;
        for(int zoom=-range;zoom<=range;zoom++){
            double side=pose.length*(1+dz*zoom),stride=side/Grid,d=stride/4;
            for(int dy=-range;dy<=range;dy++)for(int dx=-range;dx<=range;dx++){
                double left=pose.x-side/2+dx*stride*delta-.5,top=pose.y-side/2+dy*stride*delta-.5;
                if(left<0||top<0||left+side>=width-1||top+side>=height-1)continue;
                int r=0,g=0,b=0,n=0;
                for(int y=0;y<Grid;y++)for(int x=0;x<Grid;x++){
                    int k=y*Grid+x;
                    double u=left+stride*(x+.5),v=top+stride*(y+.5);
                    var p=ReadPoint(input,width,u-d,v-d);var q=ReadPoint(input,width,u+d,v-d);
                    var s=ReadPoint(input,width,u-d,v+d);var t=ReadPoint(input,width,u+d,v+d);
                    var px=new Ink((p.R+q.R+s.R+t.R)/4,(p.G+q.G+s.G+t.G)/4,(p.B+q.B+s.B+t.B)/4,0);
                    sample[k]=px;
                    if(shape[k].Alpha<6){r+=px.R;g+=px.G;b+=px.B;n++;}
                }
                if(n<total/10)continue;
                var bg=new Ink(r/n,g/n,b/n,0);
                int error=Residual(shape,sample,bg,best);
                if(error<best){best=error;background=bg;ok=true;Array.Copy(sample,aligned,total);}
            }
        }
        if(!ok)return null;
        int energy=0,opaque=0;
        for(int k=0;k<total;k++){
            var p=aligned[k];
            energy+=Sqr(p.R-background.R)+Sqr(p.G-background.G)+Sqr(p.B-background.B);
            if(shape[k].Alpha>=160)opaque++;
        }
        if(sparse){
            if(!SparseMatch(shape,aligned,background,energy,best))return null;
        }else // Contrast must be present over the occupied part of the tile. Padding
        // can be most of the area of a chain. Keep the global residual check.
        if(opaque<18||energy<13*best||energy<Math.Max(total/4,opaque)*3*17*17)return null;
        int second=total*3*60*60;
        for(int j=0;j<templates.Length;j++)if(j!=index){
            second=Residual(templates[j].Signature,aligned,background,second);
            if(second<=best*(sparse?3:2)||second-best<total*3*9*9)return null;
        }
        double rms=Math.Sqrt(best/(total*3.0));
        return new IconCandidate(templates[index].Id,cursor,rms,Math.Sqrt(second/(total*3.0))-rms);
    }
    static bool SparseMatch(Ink[] shape,Ink[] aligned,Ink background,int energy,int best,bool pooled=false){
        int total=shape.Length;
        // Verify foreground support separately from transparent margins. A flat
        // or unrelated patch must not pass on background similarity alone.
        int support=0,hits=0,seen=0;
        double predicted=0,actual=0,joint=0;
        for(int k=0;k<total;k++){
            var p=shape[k];var s=aligned[k];int a=p.Alpha;
            int x=s.R-background.R,y=s.G-background.G,z=s.B-background.B;
            int magnitude=Sqr(x)+Sqr(y)+Sqr(z);
            if(a<42)continue;
            int u=p.R-background.R*a/255,v=p.G-background.G*a/255,w=p.B-background.B*a/255;
            int reference=Sqr(u)+Sqr(v)+Sqr(w);
            predicted+=reference;actual+=magnitude;joint+=u*x+v*y+w*z;
            if(a>=(pooled?80:150))seen++;
            if(reference<3*(pooled?10*10:16*16))continue;
            support++;
            if(Sqr(x-u)+Sqr(y-v)+Sqr(z-w)<reference*.30)hits++;
        }
        if(seen<(pooled?12:16)||support<(pooled?9:24)||hits*5<support*4||energy<4*best||actual<total*3*(pooled?20:36)||
            joint<.69*predicted||joint>1.19*predicted||joint*joint<.88*predicted*actual)return false;
        return true;
    }
    // Last resort for a single isolated, low-fill tile. Recover its centre
    // and scale from contrast-weighted moments, not a match on solid pixels.
    // Reject clutter before the higher resolution verification.
    struct Mass {
        public double M,X,Y,Q;
        public void Add(double x,double y,int r,int g,int b,bool luma=false){
            double w=luma?Math.Abs(r+2*g+b)*.25-22:Math.Sqrt((Sqr(r)+Sqr(g)+Sqr(b))/3.0)-6;
            if(w<=0)return;
            w=Math.Min(85,w);
            M+=w;X+=w*x;Y+=w*y;Q+=w*(x*x+y*y);
        }
        public double Radius=>M>0?Math.Sqrt(Math.Max(0,(Q-(X*X+Y*Y)/M)/M)):0;
    }
    IconCandidate? ByMass(int[] image,int width,int height,int cx,int cy,double scale,HoverPlace cursor,CancellationToken cancel,
        int suggested=-1,(double x,double y,double length) pose=default){
        cancel.ThrowIfCancellationRequested();
        if(!templates.Any(t=>t.Strokes.Length>=18)||templates.Count(t=>t.Strokes.Length>=18)>8)return null;
        // A neighbour or panel edge can contaminate one of the background
        // corners. Only retry narrow patterns within the inner field. Do not
        // resolve an ambiguous pair by cropping away one of the candidates.
        int wide=(int)Math.Round(scale*135);
        bool ambiguous=false;
        var answer=Search(wide,false);
        if(answer!=null||ambiguous||!templates.Any(t=>t.Strokes.Length>=18&&Narrow(t)))return answer;
        return Search((int)Math.Round(scale*52),true);
        IconCandidate? Search(int d,bool inner){
            if(cx-d<0||cy-d<0||cx+d>=width||cy+d>=height)return null;
            int tl=image[(cy-d)*width+cx-d],tr=image[(cy-d)*width+cx+d];
            int bl=image[(cy+d)*width+cx-d],br=image[(cy+d)*width+cx+d];
            int Mid(int c)=>(((tl>>c)&255)+((tr>>c)&255)+((bl>>c)&255)+((br>>c)&255)+2)/4;
            int Dx(int c)=>((tr>>c)&255)+((br>>c)&255)-((tl>>c)&255)-((bl>>c)&255);
            int Dy(int c)=>((bl>>c)&255)+((br>>c)&255)-((tl>>c)&255)-((tr>>c)&255);
            int r=Mid(16),g=Mid(8),b=Mid(0);
            int rx=Dx(16),ry=Dy(16),gx=Dx(8),gy=Dy(8),bx=Dx(0),by=Dy(0);
            if(Math.Abs(rx)+Math.Abs(ry)+Math.Abs(gx)+Math.Abs(gy)+Math.Abs(bx)+Math.Abs(by)>400)return null;
            Mass full=default,peaks=default;
            int step=Math.Max(1,(int)scale);
            for(int y=-d;y<=d;y+=step){
                int row=(cy+y)*width+cx;
                for(int x=-d;x<=d;x+=step){
                    int px=image[row+x];
                    int u=((px>>16)&255)-r-(rx*x+ry*y)/(4*d);
                    int v=((px>>8)&255)-g-(gx*x+gy*y)/(4*d);
                    int w=(px&255)-b-(bx*x+by*y)/(4*d);
                    if(Sqr(u)+Sqr(v)+Sqr(w)>3*6*6)full.Add(x+.5,y+.5,u,v,w);
                    if(Math.Abs(u+2*v+w)>88)peaks.Add(x+.5,y+.5,u,v,w,true);
                }
            }
            // Neighbouring UI accents can shift the broad estimate. A second
            // proposal uses strong luminance alone. Both need full RGB verification.
            IconCandidate? result=null;
            foreach(var t in templates){
                if(t.Strokes.Length<18||awaiting.Contains(t.Id)||inner&&!Narrow(t))continue;
                cancel.ThrowIfCancellationRequested();
                var match=TryFit(t,full,false)??TryFit(t,peaks,true);
                if(match==null&&suggested>=0&&ReferenceEquals(t,templates[suggested]))
                    match=Verify(t,pose.x-cx,pose.y-cy,pose.length);
                if(match==null&&Narrow(t)&&peaks.Radius>0&&peaks.Radius<26)match=TryFit(t,peaks,true,true);
                if(match==null)continue;
                if(result!=null){ambiguous=true;return null;}
                result=match;
            }
            return result;
            IconCandidate? TryFit(Pattern t,Mass seen,bool luma,bool compact=false){
                double radius=seen.Radius;
                if(radius<4*scale||radius>72*scale)return null;
                Mass reference=default;
                var signature=compact?t.Detail:t.Signature;
                int size=compact?Grid*2:Grid;
                for(int i=0;i<signature.Length;i++){
                    var p=signature[i];
                    reference.Add((i%size+.5)/size-.5,(i/size+.5)/size-.5,
                        p.R-p.Alpha*r/255,p.G-p.Alpha*g/255,p.B-p.Alpha*b/255,luma);
                }
                if(reference.Radius<.08)return null;
                double length=radius/reference.Radius;
                // Fine edges spread the peak radius under a small raster footprint.
                if(compact)length*=.90;
                if(length<28*scale||length>205*scale)return null;
                double ratio=seen.M*step*step*size*size/(reference.M*length*length);
                if(compact?reference.M<72||ratio<.24||ratio>5:ratio<.45||ratio>2.5||luma&&reference.M<500)return null;
                double x0=seen.X/seen.M-length*reference.X/reference.M;
                double y0=seen.Y/seen.M-length*reference.Y/reference.M;
                if(Math.Abs(x0)>.28*length||Math.Abs(y0)>.28*length)return null;
                if(compact){
                    return Verify(t,x0,y0,length,true);
                }
                return Verify(t,x0,y0,length);
            }
            IconCandidate? Verify(Pattern t,double x,double y,double side,bool expand=false)=>
                CheckMass(t,image,width,height,cx,cy,x,y,side,d,new Ink(r,g,b,0),
                    new Ink(rx,gx,bx,0),new Ink(ry,gy,by,0),cursor,cancel,expand);
        }
    }
    // Wide, shallow chains lose their individual highlights under downsampling.
    // Require support at BOTH native and low-pass scales before accepting one.
    static bool Narrow(Pattern pattern){
        int x0=Grid,y0=Grid,x1=0,y1=0;
        for(int i=0;i<pattern.Signature.Length;i++){
            if(pattern.Signature[i].Alpha<42)continue;
            int x=i%Grid,y=i/Grid;
            x0=Math.Min(x0,x);x1=Math.Max(x1,x);
            y0=Math.Min(y0,y);y1=Math.Max(y1,y);
        }
        return x1-x0>=Grid/2&&2*(x1-x0+1)>=3*(y1-y0+1);
    }
    static bool BandCheck(Ink[] shape,Ink[] observed,Ink bg,int energy,int residual){
        if(energy*5<12*residual||residual>Grid*Grid*3*56)return false;
        bool coarse=energy<3*residual||residual>Grid*Grid*3*36;
        var blurred=new Ink[shape.Length];var sample=new Ink[shape.Length];
        int covered=0,agree=0;
        double xx=0,xy=0,yy=0;
        for(int j=0;j<shape.Length;j++){
            var p=shape[j];var s=observed[j];
            int r=p.R-bg.R*p.Alpha/255,g=p.G-bg.G*p.Alpha/255,b=p.B-bg.B*p.Alpha/255;
            int x=s.R-bg.R,y=s.G-bg.G,z=s.B-bg.B;
            int e=Sqr(r)+Sqr(g)+Sqr(b);
            if(p.Alpha>=42){
                xx+=e;xy+=r*x+g*y+b*z;yy+=Sqr(x)+Sqr(y)+Sqr(z);
                if(e>=3*16*16){covered++;if(Sqr(r-x)+Sqr(g-y)+Sqr(b-z)<.30*e)agree++;}
            }
        }
        coarse|=xy*xy<.71*xx*yy;
        if(yy<shape.Length*3*36||covered<24||agree*5<4*covered||xy<.72*xx||xy>1.17*xx||xy*xy<.60*xx*yy)return false;
        Ink Smooth(Ink[] data,int at){
            int x=at%Grid,y=at/Grid;
            int r=0,g=0,b=0,a=0;
            int radius=coarse?2:1;
            for(int v=-radius;v<=radius;v++)for(int u=-radius;u<=radius;u++){
                var q=data[Math.Clamp(y+v,0,Grid-1)*Grid+Math.Clamp(x+u,0,Grid-1)];
                int w=coarse?(3-Math.Abs(v))*(3-Math.Abs(u)):(v==0?2:1);
                r+=q.R*w;g+=q.G*w;b+=q.B*w;a+=q.Alpha*w;
            }
            int norm=coarse?81:12;
            return new Ink((r+norm/2)/norm,(g+norm/2)/norm,(b+norm/2)/norm,(a+norm/2)/norm);
        }
        int observedPower=0;
        for(int j=0;j<shape.Length;j++){
            blurred[j]=Smooth(shape,j);var s=sample[j]=Smooth(observed,j);
            observedPower+=Sqr(s.R-bg.R)+Sqr(s.G-bg.G)+Sqr(s.B-bg.B);
        }
        return SparseMatch(blurred,sample,bg,observedPower,Residual(blurred,sample,bg,int.MaxValue),true);
    }



    IconCandidate? CheckMass(Pattern t,int[] image,int width,int height,int cx,int cy,double x0,double y0,double length,
        int d,Ink bg,Ink dx,Ink dy,HoverPlace cursor,CancellationToken cancel,bool expand=false){
        const int total=Grid*Grid;
        var sample=new Ink[total];var aligned=new Ink[total];
        int best=total*3*8*8;
        bool ok=false;
        // Match against the premultiplied template after subtracting only the
        // unoccluded fraction of a slowly varying background at each cell.
        for(int z=-3;z<=3;z++){
            cancel.ThrowIfCancellationRequested();
            double side=length*(1+.024*z),stride=side/Grid;
            int span=expand?6:2;
            for(int j=-span;j<=span;j++)for(int i=-span;i<=span;i++){
                double l=x0-side/2+i*.24*stride,h=y0-side/2+j*.24*stride;
                if(l+cx<1||h+cy<1||l+cx+side>=width-2||h+cy+side>=height-2)continue;
                int err=0;
                for(int k=0;k<total&&err<best;k++){
                    double x=l+(k%Grid+.5)*stride,y=h+(k/Grid+.5)*stride;
                    int sr=0,sg=0,sb=0;
                    for(int v=-3;v<=3;v+=2)for(int u=-3;u<=3;u+=2){
                        var q=ReadPoint(image,width,cx+x-.5+u*stride/8,cy+y-.5+v*stride/8);
                        sr+=q.R;sg+=q.G;sb+=q.B;
                    }
                    var p=t.Signature[k];int a=255-p.Alpha;
                    int R=sr/16-(int)Math.Round((x*dx.R+y*dy.R)*a/(4*d*255));
                    int G=sg/16-(int)Math.Round((x*dx.G+y*dy.G)*a/(4*d*255));
                    int B=sb/16-(int)Math.Round((x*dx.B+y*dy.B)*a/(4*d*255));
                    sample[k]=new Ink(R,G,B,0);
                    err+=Sqr(p.R+bg.R*a/255-R)+Sqr(p.G+bg.G*a/255-G)+Sqr(p.B+bg.B*a/255-B);
                }
                if(err<best){best=err;ok=true;Array.Copy(sample,aligned,total);}
            }
        }
        if(!ok)return null;
        int energy=aligned.Sum(p=>Sqr(p.R-bg.R)+Sqr(p.G-bg.G)+Sqr(p.B-bg.B));
        if(!SparseMatch(t.Signature,aligned,bg,energy,best)&&
            !(Narrow(t)&&BandCheck(t.Signature,aligned,bg,energy,best)))return null;
        int second=total*3*60*60;
        foreach(var other in templates)if(!ReferenceEquals(other,t)){
            second=Residual(other.Signature,aligned,bg,second);
            if(second<=3*best||second-best<total*3*9*9)return null;
        }
        double rms=Math.Sqrt(best/(total*3.0));
        return new IconCandidate(t.Id,cursor,rms,Math.Sqrt(second/(total*3.0))-rms);
    }



    internal IconCandidate? Find(BitmapSource src,HoverPlace cursor,CancellationToken cancel=default)
    {
        if(!cursor.Valid||Count==0)return null;
        int w=src.PixelWidth,h=src.PixelHeight;
        if(w<440||h<240||w>9200||h>4900||w*(long)h>33554432)return null;
        int cx=(int)(w*cursor.U),cy=(int)(h*cursor.V);
        double scale=h/720d;
        int reach=(int)Math.Ceiling(184*scale);
        int x0=Math.Max(0,cx-reach),y0=Math.Max(0,cy-reach);
        int width=Math.Min(w,cx+reach)-x0,height=Math.Min(h,cy+reach)-y0;
        var clip=new Int32Rect(x0,y0,width,height);
        var plane=src.Format==PixelFormats.Bgra32||src.Format==PixelFormats.Bgr32||src.Format==PixelFormats.Pbgra32?
            src:new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        var input=new int[width*height];
        plane.CopyPixels(clip,input,width*4,0);
        cx-=x0;cy-=y0;
        var pixels=new int[Frame*Frame];var errors=Enumerable.Repeat(116,Count).ToArray();
        var pose=new (double x,double y,double length)[Count];
        int[] a=new int[Frame+1],b=new int[Frame+1];
        int strokes=-1,strokeCost=64;
        (double x,double y,double length) strokePose=default;
        for(double side=31;side<192;side*=1.102){
            cancel.ThrowIfCancellationRequested();
            if(side*scale<Side)continue;
            for(int i=0;i<=Frame;i++){
                int delta=(int)Math.Round((i-Frame/2)*scale*side/Side);
                a[i]=cx+delta;b[i]=cy+delta;
            }
            int low=255,high=0;
            for(int j=0;j<Frame;j++)for(int i=0;i<Frame;i++){
                int ix=j*Frame+i;
                if(a[i]<0||b[j]<0||a[i+1]>width||b[j+1]>height){pixels[ix]=0;continue;}
                int rr=0,gg=0,bb=0;
                int cnt=(a[i+1]-a[i])*(b[j+1]-b[j]);
                if(cnt<=0){pixels[ix]=0;continue;}
                for(int y=b[j];y<b[j+1];y++){
                    int end=y*width+a[i+1];
                    for(int p=y*width+a[i];p<end;p++){
                        int pix=input[p];bb+=pix&255;gg+=(pix>>8)&255;rr+=(pix>>16)&255;
                    }
                }
                rr/=cnt;gg/=cnt;bb/=cnt;
                pixels[ix]=(rr<<16)|(gg<<8)|bb;
                int lum=(rr+gg+bb)/3;if(lum>high)high=lum;if(lum<low)low=lum;
            }
            if(high-low<49)continue;
            for(int n=0;n<templates.Length;n++){
                var entry=templates[n];int best=errors[n];
                for(int dy=0;dy<=2*Move;dy++){
                    if(b[dy]<0||b[dy+Side]>height)continue;
                    for(int dx=0;dx<=2*Move;dx++){
                        if(a[dx]<0||a[dx+Side]>width)continue;
                        if(complete&&entry.Strokes.Length>=18){
                            int e=Outline(entry.Strokes,pixels,dy*Frame+dx,strokeCost);
                            if(e<strokeCost){
                                strokeCost=e;strokes=n;
                                strokePose=(cx+(dx-Move)*scale*side/Side,cy+(dy-Move)*scale*side/Side,scale*side);
                            }
                        }
                        int cost=Cost(entry,pixels,dy*Frame+dx,best);
                        if(cost<best){best=cost;pose[n]=(cx+(dx-Move)*scale*side/Side,cy+(dy-Move)*scale*side/Side,scale*side);}
                    }
                }
                errors[n]=best;
            }
        }
        // Compare near matches again with sub-cell offsets. Small badges are
        // easy to confuse, so a good absolute score alone never breaks a tie.
        foreach(var n in Enumerable.Range(0,Count).Where(n=>errors[n]<96)
                .OrderBy(n=>errors[n]).Take(14)){
            cancel.ThrowIfCancellationRequested();
            var (x,y,z)=pose[n];var s=templates[n];
            int best=errors[n];double bx=x-z/2,by=y-z/2,gap=z/Side;
            for(int zoom=-1;zoom<=1;zoom++)
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                double step=z*(1+zoom*.035)/Side;
                double left=x-(.5*Side-i*.39)*step,top=y-(.5*Side-j*.39)*step;
                if(left<0||top<0||top+step*Side>height||left+step*Side>width)continue;
                for(int k=0;k<=Side;k++){a[k]=(int)(left+step*k+.5);b[k]=(int)(top+step*k+.5);}
                int sum=0,cap=best*s.Full.Length;
                foreach(var p in s.Full){
                    int u=p.At%Frame,v=p.At/Frame;
                    int cnt=(a[u+1]-a[u])*(b[v+1]-b[v]);
                    if(cnt<=0){sum=cap;break;}
                    int r=0,g=0,blue=0;
                    for(int row=b[v];row<b[v+1];row++){
                        int end=row*width+a[u+1];
                        for(int at=row*width+a[u];at<end;at++){
                            int pixel=input[at];r+=(pixel>>16)&255;g+=(pixel>>8)&255;blue+=pixel&255;
                        }
                    }
                    sum+=Math.Abs(p.R-r/cnt)+Math.Abs(p.G-g/cnt)+Math.Abs(p.B-blue/cnt);
                    if(sum>=cap)break;
                }
                if(sum<cap){best=sum/s.Full.Length;bx=left;by=top;gap=step;}
            }
            if(best>18&&best<88&&bx>=0&&by>=0&&bx+gap*Side<=width&&by+gap*Side<=height){
                for(int k=0;k<=Side;k++){a[k]=(int)(bx+gap*k+.5);b[k]=(int)(by+gap*k+.5);}
                best=Dimmed(s.Full,input,width,a,b,best);
            }
            errors[n]=best;
        }
        for(int i=0;i<errors.Length;i++)errors[i]+=templates[i].Penalty;
        int index=Array.IndexOf(errors,errors.Min());
        int winner=errors[index];errors[index]=1000;int next=errors.Min();
        bool series=similar.Contains(templates[index].Id);
        int max=series?18:37;
        if(series&&competing.Contains(templates[index].Id)&&next>=winner+22&&next*3>=winner*5)max=31;
        // A close family match is riskier than an ordinary singleton.
        bool pass=max==31?winner<=27&&next-winner>=24&&5*next>=9*winner:
            winner<=(max==18?24:37)&&next-winner>=10&&5*next>=7*winner;
        var chosen=templates[index];
        if(awaiting.Contains(chosen.Id))return null;
        if(pass){
            // For low-contrast opaque cores the border is the distinguishing
            // feature. A uniform patch of a different icon is not evidence.
            if(chosen.Penalty==12&&chosen.Full.Length>=58&&chosen.Signature.Count(x=>x.Alpha<6)>=Grid*Grid/10)
                return VerifyShape(index,input,width,height,pose[index],cursor);
            return new(chosen.Id,cursor,winner/3d,(next-winner)/3d);
        }
        if(!complete)return null;
        cancel.ThrowIfCancellationRequested();
        IconCandidate? normal=pose[index].length>0&&winner<=83&&winner!=next?
            VerifyShape(index,input,width,height,pose[index],cursor):null;
        if(strokes<0)return normal??ByMass(input,width,height,cx,cy,scale,cursor,cancel);
        var fine=VerifyShape(strokes,input,width,height,strokePose,cursor);
        if(fine==null&&normal==null&&strokePose.length>0&&templates[strokes].Strokes.Length>=18){
            cancel.ThrowIfCancellationRequested();
            return VerifyShape(strokes,input,width,height,strokePose,cursor,true)??
                ByMass(input,width,height,cx,cy,scale,cursor,cancel,strokeCost<=48||Narrow(templates[strokes])?strokes:-1,strokePose);
        }
        return fine!=null&&normal!=null&&fine.Id!=normal.Id?null:normal??fine;
    }
}
