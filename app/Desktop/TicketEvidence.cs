using BG=Tide.BossGuide;
using Hit=Tide.RosterReader.Result;
using System.Windows.Media.Imaging;

namespace Tide;

// One current voucher and at most one arrival. Discard on imports, run or
// window changes. No inventory or roster writes occur here.
internal sealed class TicketEvidence
{
    internal sealed record Focus(string Name,string Verb);
    internal sealed record Note(string Name,string Verb,string Reason,long Time,bool Complete);
    (string Topic,long Run,long Hwnd) key;
    readonly List<(long time,Focus view)> recent=new();
    long last,when;
    Note? active;
    string partial="";
    public void Clear(){
        key=default;recent.Clear();active=null;partial="";last=when=0;
    }
    internal Note? Current(string topic,long owner,long handle,long time)=>
        key==(topic,owner,handle)&&handle!=0&&active is {} a&&time>=a.Time&&time-a.Time<=90000?a:null;
    internal void Interrupt()=>recent.Clear();
    internal void Dismiss(){recent.Clear();active=null;partial="";}
    internal static bool Ambiguous(string name)=>BG.Actors.Keys.Any(n=>n.StartsWith(name+"·",StringComparison.Ordinal));
    internal static bool Arrival(Hit result)=>result.Source is "获得或进阶" or "入队";
    internal static Hit Withhold(Hit h)=>h with{Source="到达待核",Names=Array.Empty<string>(),Eligible=false};
    internal Hit Observe(string topic,long owner,long handle,Hit h)
    {
        if(handle==0||h.Mark is not {} stamp){
            Clear();
            return Arrival(h)&&h.Names.Any(Ambiguous)?Withhold(h):h;
        }
        if(key!=(topic,owner,handle)){Clear();key=(topic,owner,handle);}
        long now=stamp.Time;
        if(stamp.Serial<=last||now<when)return Arrival(h)?Withhold(h):h;
        last=stamp.Serial;when=now;
        recent.RemoveAll(s=>now-s.time>2300);
        if(active!=null&&now-active.Time>90000)Dismiss();
        if(h.Source=="招募列表"){
            active=null;partial="";
            if(h.Selected is {} p&&BG.Actors.ContainsKey(p.Name)&&p.Verb is "招募" or "进阶")
                recent.Add((now,p));
            else recent.Clear();
            return h;
        }
        if(Arrival(h)){
            if(h.Names.Length!=1||!h.Eligible){Dismiss();return Withhold(h);}
            var arrived=h.Names[0];
            if(recent.Count==0&&active!=null&&(active.Name==arrived||partial==arrived))return Withhold(h);
            var choices=recent.Select(c=>c.view).Distinct().ToArray();
            Dismiss();
            if(Ambiguous(arrived))partial=arrived;
            if(choices.Length==0){
                if(!Ambiguous(arrived))return h;
                active=new(arrived,"待核","到达页姓名可能被截断，请手动核对全名。",now,false);
            }else if(choices.Length!=1){
                active=new("","待核","选中记录有变，请手动核对实际结果。",now,false);
            }else{
                var p=choices[0];
                if(p.Name==arrived&&!Ambiguous(arrived))
                    active=new(p.Name,p.Verb,"选中卡与到达页一致。",now,true);
                else if(p.Name.StartsWith(arrived+"·",StringComparison.Ordinal)||p.Name==arrived&&Ambiguous(arrived)){
                    partial=arrived;
                    active=new(p.Name,p.Verb,"到达页可能是简称。请再读一次完整编队。",now,false);
                }else active=new("","待核","选中卡与到达页不一致，保留原记录。",now,false);
            }
            return Withhold(h);
        }
        if(h.Source=="编队"&&partial!=""&&active is {Complete:false} target&&now>target.Time){
            var v=h.Review;
            if(v!=null&&!v.Blocked&&!v.Recheck&&v.Count==h.Names.Length&&v.Check.Length==0&&h.Eligible&&h.Names.Length>=2&&
                v.Names.Length==h.Names.Length&&v.Names.ToHashSet().SetEquals(h.Names)&&h.Names.Distinct().Count()==h.Names.Length&&
                h.Names.Contains(target.Name)&&!h.Names.Any(n=>n!=target.Name&&(n==partial||n.StartsWith(partial+"·",StringComparison.Ordinal)))){
                // A base name which is itself a prefix must never erase an
                // alternate form. Require positive evidence of the long name.
                if(target.Name!=partial){
                    active=target with{Reason="后续编队读到完整姓名。",Complete=true};
                    partial="";
                }
            }
            if(partial!=""&&h.Names.Any(n=>n==partial||n==target.Name||n.StartsWith(partial+"·",StringComparison.Ordinal))){
                var safe=h.Names.Where(n=>n!=partial&&n!=target.Name&&!n.StartsWith(partial+"·",StringComparison.Ordinal)).ToArray();
                return h with{Names=safe,Eligible=safe.Length>=2,Source=safe.Length>=2?"编队":"编队待核",
                    Review=v==null?null:v with{Names=safe,Extra=v.Extra.Intersect(safe).ToArray(),Note="有相近姓名，先核实全名。"}};
            }
        }
        recent.Clear();return h;
    }
}

// Restrict reading to a single, intact highlighted card on the voucher page.
// The verb must occur inside its action strip; whole-window text is not a vote.
internal static class TicketFocus
{
    const int W=854,H=480;
    internal static Int32Rect? Region(byte[] pixels){
        if(pixels.Length!=W*H*4)return null;
        var raw=new byte[W*H];
        for(int y=75;y<434;y++)for(int x=227;x<W;x++){
            int i=y*W+x,k=i*4,b=pixels[k],g=pixels[k+1],r=pixels[k+2];
            int v=Math.Max(g,b),c=v-r;
            if(v<=43||v>=197||c*255<105*v)continue;
            // Approximate HSV 172..216 degrees without a float conversion.
            if(g>r&&b>r&&60*(b-g)>=-8*c&&60*(b-g)<=36*c)raw[i]=1;
        }
        var q=new int[raw.Length];var result=new List<Int32Rect>();
        for(int i=0;i<raw.Length;i++){
            if(raw[i]!=1)continue;
            int head=0,tail=1;raw[i]=2;q[0]=i;int l=W,t=H,r=0,b=0;
            while(head<tail){
                int a=q[head++],x=a%W,y=a/W;
                l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
                void Offer(int z){if(raw[z]!=1)return;raw[z]=2;q[tail++]=z;}
                Offer(a-W);Offer(a+W);if(x>0)Offer(a-1);if(x+1<W)Offer(a+1);
            }
            if(tail>2600&&r-l+1 is >=111 and <=194&&b-t+1 is >=49 and <=89)
                result.Add(new(l,t,r-l+1,b-t+1));
        }
        if(result.Count!=1)return null;
        var hit=result[0];
        return hit.X+hit.Width>=846||hit.X==227||hit.Y<=75||hit.Y+hit.Height>=434?null:hit;
    }
    static string Clean(string s)=>s.Replace(" ","").Replace("　","").Replace('•','·').Trim();
    internal static TicketEvidence.Focus? Parse(Int32Rect area,Box[] words,int width,int height){
        if(width<=0||height<=0)return null;
        var names=new HashSet<string>();var verbs=new HashSet<string>();
        foreach(var box in words){
            double x=(box.x+box.w*.5)*W/width,y=(box.y+box.h*.5)*H/height;
            double fromRight=area.X+area.Width-x,fromBottom=area.Y+area.Height-y;
            if(box.w<=0||box.h<=0||x<area.X||y<area.Y||fromRight<=0||fromBottom<=0)continue;
            string word=Clean(box.text);
            if(word is "招募" or "进阶"&&fromRight is >=10 and <=59&&fromBottom is >=26 and <=56)
                verbs.Add(word);
            if(BG.Actors.ContainsKey(word)&&box.x*W/width>area.X&&
                (box.x+box.w)*W/width<area.X+area.Width)names.Add(word);
        }
        return verbs.Count==1&&names.Count==1?new(names.Single(),verbs.Single()):null;
    }
    internal static async Task<TicketEvidence.Focus?> Read(BitmapSource source,Box[] words){
        try{
            var s=new TransformedBitmap(source,new ScaleTransform((double)W/source.PixelWidth,(double)H/source.PixelHeight));
            var plane=new FormatConvertedBitmap(s,PixelFormats.Bgra32,null,0);
            if(plane.PixelWidth!=W||plane.PixelHeight!=H)return null;
            var buf=new byte[4*W*H];plane.CopyPixels(buf,4*W,0);
            if(Region(buf) is not {} region)return null;
            int w=source.PixelWidth,h=source.PixelHeight;
            if(Parse(region,words,w,h) is {} match)return match;
            int x=(int)Math.Floor(region.X*w/(double)W),y=(int)Math.Floor(region.Y*h/(double)H);
            var crop=new CroppedBitmap(source,new Int32Rect(x,y,region.Width*w/W,region.Height*h/H));
            var enlarged=new TransformedBitmap(crop,new ScaleTransform(3,3));enlarged.Freeze();
            var extra=await LocalVision.Read(enlarged).ConfigureAwait(false);
            var local=extra.Select(q=>new Box(q.text,x+q.x/3,y+q.y/3,q.w/3,q.h/3));
            return Parse(region,words.Concat(local).ToArray(),w,h);
        }catch(Exception e)when(e is not OutOfMemoryException){return null;}
    }
}
