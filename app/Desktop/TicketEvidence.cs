using BG=Tide.BossGuide;
using Hit=Tide.RosterReader.Result;
using System.Windows.Media.Imaging;

namespace Tide;

// One current voucher and at most one arrival. Discard on imports, run or
// window changes. No inventory or roster writes occur here.
internal sealed class TicketEvidence
{
    internal sealed record Focus(string Name,string Verb);
    internal sealed record Note(string Name,string Verb,string Reason,long Time,bool Complete){
        // A conflict is not a proposed operator. Retain only the observed
        // arrival for the life of this note so a reread cannot bypass it.
        internal PromotionReceipt? Recovery{get;init;}
        internal string? ConflictingArrival{get;init;}
    }
    (string Topic,long Run,long Hwnd) key;
    readonly List<(long time,Focus view)> recent=new();
    long last,when;
    PromotionReceipt? pending;
    Note? active;
    string partial="";
    public void Clear(){
        key=default;pending=null;recent.Clear();active=null;partial="";last=when=0;
    }
    internal Note? Current(string topic,long owner,long handle,long time)=>
        key==(topic,owner,handle)&&handle!=0&&active is {} a&&time>=a.Time&&time-a.Time<=90000?a:null;
    internal void Interrupt(){recent.Clear();pending=null;if(active?.Recovery!=null)active=null;}
    internal void Dismiss(){pending=null;recent.Clear();active=null;partial="";}
    internal static bool Ambiguous(string name)=>BG.Actors.Keys.Any(n=>n.StartsWith(name+"·",StringComparison.Ordinal));
    internal static bool Arrival(Hit result)=>result.Source is "获得或进阶" or "入队";
    internal static Hit Withhold(Hit h)=>h with{Source="到达待核",Names=Array.Empty<string>(),Eligible=false};
    internal Hit Observe(string topic,long owner,long handle,Hit h,Run? context=null)
    {
        if(handle==0||h.Mark is not {} stamp){
            Clear();
            return Arrival(h)&&h.Names.Any(Ambiguous)?Withhold(h):h;
        }
        if(key!=(topic,owner,handle)){Clear();key=(topic,owner,handle);}
        long now=stamp.Time;
        if(stamp.Serial<=last||now<when){pending=null;return Arrival(h)?Withhold(h):h;}
        var prior=pending;pending=null;
        last=stamp.Serial;when=now;
        recent.RemoveAll(s=>now-s.time>2300);
        if(active!=null&&now-active.Time>90000)Dismiss();
        if(h.Source=="招募列表"){
            active=null;partial="";
            if(h.Selected is {} p&&BG.Actors.ContainsKey(p.Name)&&p.Verb is "招募" or "进阶")
            {
                recent.Add((now,p));
                if(p.Verb=="进阶"&&context?.Id==owner&&Catalog.Topic==topic&&h.Names.Count(n=>n==p.Name)==1)
                    pending=PromotionReceipt.Begin(context,p.Name,stamp);
            }
            else recent.Clear();
            return h;
        }
        if(Arrival(h)){
            if(h.Names.Length!=1||!h.Eligible){Dismiss();return Withhold(h);}
            var arrived=h.Names[0];
            if(recent.Count==0&&active!=null&&(active.Name==arrived||partial==arrived||
                active.ConflictingArrival==arrived))return Withhold(h);
            var choices=recent.Select(c=>c.view).Distinct().ToArray();
            Dismiss();
            if(Ambiguous(arrived))partial=arrived;
            if(choices.Length==0){
                if(!Ambiguous(arrived))return h;
                active=new(arrived,"待核","到达页姓名可能被截断，请手动核对全名。",now,false);
            }else if(choices.Length!=1){
                active=new("","待核","选中记录有变，请手动核对实际结果。",now,false){ConflictingArrival=arrived};
            }else{
                var p=choices[0];
                if(p.Name==arrived&&!Ambiguous(arrived))
                    active=new(p.Name,p.Verb,"选中卡与到达页一致。",now,true){
                        Recovery=p.Verb=="进阶"&&prior?.Matches(context,arrived,stamp)==true?prior:null};
                else if(p.Name.StartsWith(arrived+"·",StringComparison.Ordinal)||p.Name==arrived&&Ambiguous(arrived)){
                    partial=arrived;
                    active=new(p.Name,p.Verb,"到达页可能是简称。请再读一次完整编队。",now,false);
                }else active=new("","待核","选中卡与到达页不一致，保留原记录。",now,false){ConflictingArrival=arrived};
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
    internal static Int32Rect? Region(byte[] pixels)=>FindRegion(pixels,75);
    internal static Int32Rect? DenseRegion(byte[] pixels)=>FindRegion(pixels,35);
    static Int32Rect? FindRegion(byte[] pixels,int top,bool highlight=false){
        if(pixels.Length!=W*H*4)return null;
        var raw=new byte[W*H];
        for(int y=top;y<434;y++)for(int x=227;x<W;x++){
            int i=y*W+x,k=i*4,b=pixels[k],g=pixels[k+1],r=pixels[k+2];
            int v=Math.Max(g,b),c=v-r;
            if(v<=43||v>=197||c*255<105*v)continue;
            // Approximate HSV 172..216 degrees without a float conversion.
            if(g>r&&b>r&&60*(b-g)>=(highlight?-42:-8)*c&&60*(b-g)<=36*c)raw[i]=1;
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
            if(tail>2600&&r-l+1>=(highlight?98:111)&&r-l+1<=194&&b-t+1 is >=49 and <=89)
                result.Add(new(l,t,r-l+1,b-t+1));
        }
        if(result.Count!=1)return null;
        var hit=result[0];
        return hit.X+hit.Width>=846||hit.X==227||hit.Y<=top||hit.Y+hit.Height>=434?null:hit;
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
    // A full-width voucher may replace its action verb with a relic banner.
    // Keep the banner a same-frame hint only. It is not a recruitment receipt.
    internal sealed record Highlight(string Name,string Action){
        internal string Caption=>Action==""?$"增益券高亮 · {Name}，请核对招募或进阶与费用。":
            $"选中待确认 · {Name}（{Action}），请核对费用。";
    }
    static string Label(Box b)=>Clean(b.text).TrimStart('=','．','。','、',',','，','·');
    static bool Valid(Box b,int w,int h)=>b.w>0&&b.h>0&&b.x>=0&&b.y>=0&&b.x+b.w<=w+1&&b.y+b.h<=h+1;
    static double MidX(Box b,int w)=>(b.x+b.w*.5)*W/w;
    static double MidY(Box b,int h)=>(b.y+b.h*.5)*H/h;
    internal static string Header(Box[] words,int w,int h){
        if(w<800||h<450||w/(double)h is <1.74 or >1.81||
            !words.Any(b=>Valid(b,w,h)&&MidY(b,h)<31&&MidX(b,w) is >250 and <354&&Clean(b.text)=="希望")||
            words.Any(b=>Clean(b.text) is "确认留存" or "希望不足" or "直接离开" or "确认放弃" or "留存这张招募券"))return "";
        var captions=words.Where(b=>Valid(b,w,h)&&b.x*W/w is >=25 and <=60&&(b.x+b.w)*W/w<200&&
            MidY(b,h) is >=49 and <=60).Select(b=>Clean(b.text)).Distinct().ToArray();
        if(captions.Length!=1||captions[0].Length<2||!BG.Actors.ContainsKey(captions[0])||
           TicketEvidence.Ambiguous(captions[0]))return "";
        return captions[0];
    }
    // The highlighted entry must agree with the left detail, a known grid row
    // and one exact nameplate in its own cell. An incomplete last column is unsafe.
    internal static Highlight? Inspect(Box[] words,int w,int h,Int32Rect area,bool benefit,Box[] plate){
        var who=Header(words,w,h);
        if(who==""||area.Width is <98 or >185||area.Height is <55 or >69||
           area.X<=228||area.X+area.Width>=844||area.Y+area.Height>=425)return null;
        int row=(int)Math.Round((area.Y-56)/74d);
        if(row<0||row>4||Math.Abs(area.Y-56-74*row)>5)return null;
        int dy=74*row;
        bool Top(Box b)=>Valid(b,w,h)&&MidX(b,w) is >=141 and <=225&&MidY(b,h) is >33 and <64&&Clean(b.text)=="收藏品增益";
        if(benefit!=words.Any(Top))return null;
        var markers=words.Where(b=>Valid(b,w,h)&&Label(b) is "进阶" or "招募"&&
             MidX(b,w) is >274 and <836&&MidY(b,h) is >=77 and <=384).ToArray();
        double anchor=area.X+area.Width-40;
        var siblings=markers.Where(b=>Math.Abs(MidX(b,w)-anchor)<=13&&
            Math.Abs(MidY(b,h)-(82+dy))>58&&
            Math.Abs((MidY(b,h)-82)/74-Math.Round((MidY(b,h)-82)/74))<=.06).ToArray();
        if(siblings.Select(b=>Math.Round((MidY(b,h)-82)/74)).Distinct().Count()<2)return null;
        double x=siblings.Average(b=>MidX(b,w));
        if(siblings.Any(b=>Math.Abs(MidX(b,w)-x)>4))return null;
        string verb="";
        if(benefit){
            if(!words.Any(b=>Valid(b,w,h)&&MidY(b,h)>444&&MidX(b,w)>585&&
                (Label(b)=="放弃"||Clean(b.text).EndsWith("募并增益",StringComparison.Ordinal)))||
               siblings.Any(b=>Label(b)!="进阶"))return null;
        }else{
            if(!words.Any(b=>Valid(b,w,h)&&MidY(b,h)>444&&MidX(b,w) is >=593 and <=660&&Label(b)=="放弃")||
               !words.Any(b=>Valid(b,w,h)&&MidY(b,h)>444&&MidX(b,w)>711&&Label(b)=="确认招募"))return null;
            var mark=markers.Where(b=>Math.Abs(MidX(b,w)-x)<6&&Math.Abs(MidY(b,h)-(82+dy))<=4).ToArray();
            if(mark.Length!=1)return null;
            verb=Label(mark[0]);
        }
        var labels=words.Concat(plate).Where(b=>Valid(b,w,h)&&Math.Abs(MidX(b,w)-x)<=21&&
            Math.Abs(MidY(b,h)-(108+dy))<=5&&b.x*W/w>area.X&&(b.x+b.w)*W/w<area.X+area.Width+1)
            .Select(Label).Where(t=>BG.Actors.ContainsKey(t)).Distinct().ToArray();
        return labels.Length==1&&labels[0]==who?new(who,verb):null;
    }
    internal static async Task<Highlight?> TryHighlight(BitmapSource source,Box[] words){
        int w=source.PixelWidth,h=source.PixelHeight;
        if(Catalog.Topic!="blackflow"||Header(words,w,h)=="")return null;
        bool bonus=words.Any(b=>Clean(b.text)=="收藏品增益");
        var s=new TransformedBitmap(source,new ScaleTransform((double)W/w,(double)H/h));
        var plane=new FormatConvertedBitmap(s,PixelFormats.Bgra32,null,0);
        if(plane.PixelWidth!=W||plane.PixelHeight!=H)return null;
        var buf=new byte[4*W*H];plane.CopyPixels(buf,4*W,0);
        if(FindRegion(buf,35,true) is not {} area)return null;
        int green=0,blue=0,cyan=0,ribbon=0;
        for(int y=area.Y;y<area.Y+area.Height;y++)for(int x=area.X;x<area.X+area.Width;x++){
            int k=(y*W+x)*4,b=buf[k],g=buf[k+1],r=buf[k+2];
            if(g-r>50&&g-b>16)green++;
            if(b-r>50&&b-g>16)blue++;
            if(b-r>35&&g-r>30&&Math.Abs(b-g)<=25)cyan++;
            if(y<area.Y+20&&r-g>50&&r-b>30)ribbon++;
        }
        // A loan mark covers the top of some promotions. Require the red
        // strip and a solid cyan body as well as the blue trim on that card.
        int count=area.Width*area.Height;
        bool loan=!bonus&&area.Width<=110&&ribbon>=110&&2*cyan>=count&&6*blue>=count;
        if(bonus?green<1800||green<blue*3:blue<green*3||(!loan&&blue<1500))return null;
        if(Inspect(words,w,h,area,bonus,Array.Empty<Box>()) is {} hit)
            return loan&&hit.Action!="进阶"?null:hit;
        if(!bonus||area.X+area.Width is <432 or >442)return null;
        // The first column can lose its name under the green shine. Read only
        // that plate, never a row above/below or the neighbouring portrait.
        int row=(int)Math.Round((area.Y-56)/74d);
        if(row<0||row>4)return null;
        int l=353*w/W,t=(99+74*row)*h/H;
        var band=new CroppedBitmap(source,new Int32Rect(l,t,75*w/W,17*h/H));
        var mag=new TransformedBitmap(band,new ScaleTransform(3,3));mag.Freeze();
        var extra=await LocalVision.Read(mag).ConfigureAwait(false);
        var local=extra.Select(b=>new Box(b.text,l+b.x/3,t+b.y/3,b.w/3,b.h/3)).ToArray();
        return Inspect(words,w,h,area,true,local);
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

