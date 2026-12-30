// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;
// Dynamic five-row, 2–3 column narrow UI. Never creates a receipt or carries data across frames.
internal static class CompactTicket {
 internal static bool Mark(Box z,int w,int h)=>z.text is "招募" or "进阶" && z.x>w*.24&&z.y>h*.08&&z.y<h*.9 &&
        z.w/h is >.025 and <.045 && z.h/h is >.012 and <.024;
 internal static bool Locate(Box[] words,int w,int h,out int[] cols,out int[] rows,out double pitch)=>
    Grid(words,w,h,false,out cols,out rows,out pitch);
 static bool Grid(Box[] words,int w,int h,bool supplement,out int[] cols,out int[] rows,out double pitch){
  cols=rows=Array.Empty<int>();pitch=0;
  if(w/(double)h is <1.55 or >1.65)return false;
  var marks=words.Where(z=>Mark(z,w,h)).Select(b=>(x:b.x+b.w*.5,y:b.y+b.h*.5)).OrderBy(q=>q.x).ToArray();
  if(supplement ? marks.Length is <6 or >7 : marks.Length is <8 or >15)return false;
  var sets=new List<List<(double x,double y)>>();
  foreach(var m in marks){
   if(sets.Count==0||m.x-sets[^1][0].x>h*.007)sets.Add(new());sets[^1].Add(m);
  }
  if(sets.Count is <2 or >3||sets.Any(s=>s.Count is <2 or >5))return false;
  if(supplement&&(sets.Count!=2||sets.Any(s=>s.Count<3)))return false;
  var c=sets.Select(s=>s.Average(m=>m.x)).ToArray();
  double dx=(c[^1]-c[0])/(c.Length-1);
  if(dx/w is <.25 or >.3||c.Select((x,i)=>Math.Abs(x-c[0]-dx*i)).Max()>.018*dx)return false;
  var d=sets.SelectMany(s=>s.OrderBy(z=>z.y).Select(z=>z.y).Zip(s.OrderBy(z=>z.y).Skip(1).Select(z=>z.y),(a,b)=>b-a)).Where(v=>v/h is >.135 and <.18).ToArray();
  if(d.Length<(supplement?2:3))return false;
  double dy=d.Average();if(dx/dy is <2.77 or >2.91)return false;
  int Row(double y)=>(int)Math.Round((y-.5*h)/dy)+2;
  if(sets.Any(s=>s.Select(z=>Row(z.y)).Distinct().Count()!=s.Count))return false;
  double top=marks.Average(m=>m.y-dy*Row(m.y));
  if(marks.Any(m=>Row(m.y) is <0 or >4||Math.Abs(m.y-top-dy*Row(m.y))>.035*dy))return false;
  cols=c.Select(x=>(int)Math.Round(x)).ToArray();rows=Enumerable.Range(0,5).Select(i=>(int)Math.Round(top+i*dy)).ToArray();pitch=dy;return true;
 }
 // If whole-frame OCR missed action words, require the actual glyph patches at every
 // unlabelled slot to match the same action on three other cards in this frame.
 // This verifies geometry only. Never synthesize names, prices or transaction boxes.
 internal static bool OnFrame(BitmapSource im,Box[] words,out int[] cols,out int[] rows,out double pitch){
    int w=im.PixelWidth,h=im.PixelHeight;
    if(Locate(words,w,h,out cols,out rows,out pitch))return true;
    if(!Grid(words,w,h,true,out var c,out var r,out double p))return false;
    int a=(int)Math.Round(p*.117),b=(int)Math.Round(p*.063);
    if(a<8||b<5||c.Length!=2||c[0]<a||c[^1]+a>w||r[0]<b||r[^1]+b>h)return false;
    var gray=new FormatConvertedBitmap(im,PixelFormats.Gray8,null,0);
    var samples=new List<(string action,float[] v)>();
    // Consistent rounding for odd integer row spacing at half pixels. Leave
    // the original grid untouched when cropping the text and prices.
    var sampleY=Enumerable.Range(0,5).Select(i=>(int)Math.Round(r[0]+i*p)).ToArray();
    if(sampleY[^1]+b>h)return false;
    foreach(int x in c)foreach(int y in sampleY){
        var actions=words.Where(z=>Mark(z,w,h)&&Math.Abs(z.x+z.w*.5-x)<p*.055&&Math.Abs(z.y+z.h*.5-y)<p*.05).ToArray();
        if(actions.Length>1)return false;
        var buf=new byte[4*a*b];
        gray.CopyPixels(new System.Windows.Int32Rect(x-a,y-b,2*a,2*b),buf,2*a,0);
        float avg=(float)buf.Average(t=>(double)t);
        var v=Array.ConvertAll(buf,t=>t-avg);
        float norm=MathF.Sqrt(v.Sum(t=>t*t));
        if(norm<MathF.Sqrt(v.Length)*23)return false;
        for(int i=0;i<v.Length;i++)v[i]/=norm;
        samples.Add((actions.SingleOrDefault()?.text??"",v));
    }
    static bool Same(float[] x,float[] y){
        float dot=0;
        for(int i=0;i<x.Length;i++)dot+=x[i]*y[i];
        return dot>=.91f;
    }
    var known=samples.Where(z=>z.action!="").ToArray();
    if(known.Length!=words.Count(z=>Mark(z,w,h)))return false;
    foreach(var slot in samples.Where(z=>z.action=="")){
        var matches=known.Where(z=>Same(slot.v,z.v)).ToArray();
        if(matches.Length<3||matches.Any(z=>z.action!=matches[0].action))return false;
    }
    cols=c;rows=r;pitch=p;return true;
 }
 internal static string Decide(string[] exact,SquadLabels.Vote v,int length,int pitch){
    var count=exact.Where(BossGuide.Actors.ContainsKey).GroupBy(z=>z).ToArray();
    if(count.Length>1)return "";
    if(count.Length==0)return v.Name.Length==1&&v.Score>=.87&&v.Gap>=.18&&length>=.10*pitch&&length<=.18*pitch?v.Name:"";
    string name=count[0].Key;
    if(name.Length==1)return v.Name==name && v.Score>=.87 && v.Gap>=.18 && length<=.18*pitch?name:"";
    if(v.Name==name && v.Score>=.74 && v.Gap>=.13)return name;
    if(v.Name==name && v.Score>=.79 && v.Gap>=.105 && count[0].Count()>=3)return name;
    // A fixed candidate text, all four binary views agree, and no strong contradictory glyph result.
    if(exact.Length==5&&name.Length>=5&&name.All(c=>c is >='a' and <='z' or >='A' and <='Z')&&exact.Skip(1).All(q=>q==name)&&
        (v.Score<.44||v.Name==name))return name;
    return "";
 }

 // Re-read a complete single-character strip only after the rest of this
 // frame has independently established a consistent two-column ticket.
 // The resampled views share pixels. Require every view, never take the best.
 static async Task<bool> SingleStrip(byte[] pixels,int w,int left,int y,int len,int height,int step,
    SquadLabels.Vote raw,string[] labels){
    if(raw.Name.Length!=1||raw.Name[0] is <'一' or >'鿿'||!BossGuide.Actors.ContainsKey(raw.Name)||
       labels.Length!=5||!labels.All(string.IsNullOrEmpty)||
       !(raw.Score>=.80&&raw.Score<.87&&raw.Gap>=.22&&raw.Score>raw.Gap)||step<=0||len<.10*step||len>.18*step||
       height<.16*step||height>.20*step||height<12||height>40||
       w<=0||left<0||left>=w||y<0||height>pixels.Length/w-y||w-left<step*1.03)return false;
    // A cursor or a second character in the rest of the strip is ambiguous.
    int pad=(int)Math.Round(step*.018),end=(int)Math.Round(.80*step);
    for(int row=y+pad;row<y+height-pad;row++)
        for(int u=len;u<end;u++)if(pixels[row*w+left+u] is <18 or >88)return false;
    bool strong=false;
    foreach(int scale in new[]{2,3,4}){
        var clean=Upsample(pixels,w,left,y,len,height,scale);
        var read=await SquadLabels.Compare(clean,len*scale,0,0,len*scale,height*scale).ConfigureAwait(false);
        if(read.Name!=raw.Name||!(read.Score>=.87&&read.Gap>=.20))return false;
        if(read.Score>=.90&&read.Gap>=.24)strong=true;
    }
    return strong;
 }
 static bool SameTicket(string proposed,IReadOnlyList<string> source,IReadOnlyList<string> current){
    if(current.Count is <8 or >9||current.Distinct().Count()!=current.Count||
       current.Contains(proposed)||source.Any(n=>!current.Contains(n))||
       !BossGuide.Actors.TryGetValue(proposed,out var candidate)||string.IsNullOrEmpty(candidate.job))return false;
    return current.All(n=>BossGuide.Actors.TryGetValue(n,out var other)&&other.job==candidate.job);
 }


 // Narrow labels can have fewer horizontal pixels than the 36-column glyph
 // descriptor. Keep the original image vote and both exact OCR hits. Re-sample
 // only the same, fully bounded strip, never another card or an earlier frame.
 static async Task<bool> ConfirmCompactPair(byte[] g,int w,int left,int y,int len,int strip,int step,
        SquadLabels.Vote raw,string[] labels,string[] local){
     string nm=raw.Name;
     if(nm.Length!=2||!nm.All(c=>c is >= '一' and <= '鿿')||
        len>=36||len<step*.225||len>step*.30||raw.Score<.70||raw.Gap<.15||
        labels.Count(x=>x==nm)<2||labels.Any(x=>x.Length!=0&&x!=nm)||
        local.Any(t=>t!=nm)||!BossGuide.Actors.ContainsKey(nm)||
        BossGuide.Actors.Keys.Any(t=>t.Length>2&&t.Contains(nm,StringComparison.Ordinal)))return false;
     return await MatchPair(g,w,left,y,len,strip,nm,.80,.13).ConfigureAwait(false);
 }
 static async Task<bool> MatchPair(byte[] g,int w,int left,int y,int len,int strip,string name,double score,double gap){
     foreach(int zoom in new[]{2,3}){
        var pixels=Upsample(g,w,left,y,len,strip,zoom);
        var match=await SquadLabels.Compare(pixels,len*zoom,0,0,len*zoom,strip*zoom).ConfigureAwait(false);
        if(match.Name!=name||!(match.Score>=score&&match.Gap>=gap))return false;
     }
     return true;
 }
 // The selected card can be only 25–35 pixels wide at the nameplate.
 // This is a separate preview path. The ordinary multi-card thresholds stay unchanged.
 internal static bool PairEvidence(string[] text,SquadLabels.Vote vote,int len,int pitch){
    string nm=vote.Name;
    if(nm.Length!=2||!nm.All(c=>c is >= '一' and <= '鿿')||!BossGuide.Actors.ContainsKey(nm)||
       len>=36||len<pitch*.225||len>pitch*.30||!(vote.Score>=.68&&vote.Gap>=.15)||
       BossGuide.Actors.Keys.Any(t=>t.Length>2&&t.Contains(nm,StringComparison.Ordinal)))return false;
    return text.Length==5&&text[1]==nm&&text[2]==nm&&
       text.All(t=>t==""||t==nm||t.Length==2&&t[1]==nm[1]&&!BossGuide.Actors.ContainsKey(t));
 }
 static Task<bool> SamePair(byte[] g,int w,int left,int y,int len,int strip,string name)=>
    MatchPair(g,w,left,y,len,strip,name,.84,.18);

 // Same-frame rescue for a complete two-character label already found on the voucher.
 // Neither side-panel text alone nor a second observation can supply a missing card.
 static bool KnownPair(string name,SquadLabels.Vote v,string[] labels,string[] local,int len,int step)=>
    name.Length==2&&name.All(c=>c is >= '一' and <= '鿿')&&
    local.Length==1&&local[0]==name&&v.Score>=.70&&v.Gap>=.15&&
    len<36&&len>=step*.225&&len<=step*.30&&
    !labels.Any(x=>x!=name&&BossGuide.Actors.ContainsKey(x))&&
    !BossGuide.Actors.Keys.Any(x=>x.Length>2&&x.Contains(name,StringComparison.Ordinal));

 static byte[] Upsample(byte[] g,int w,int left,int y,int len,int strip,int zoom){
     int line=len*zoom;
     var result=new byte[line*strip*zoom];
     int phase=zoom*2;
     for(int j=0;j<strip*zoom;j++){
       int sy=Math.Clamp(j*2+1-zoom,0,(strip-1)*phase);
       int a=(y+sy/phase)*w+left,b=(y+Math.Min(sy/phase+1,strip-1))*w+left;
       int q=sy%phase;
       for(int i=0;i<line;i++){
         int sx=Math.Clamp(i*2+1-zoom,0,(len-1)*phase);
         int u=sx/phase,v=Math.Min(u+1,len-1),p=sx%phase;
         int m=g[a+u]*(phase-p)+g[a+v]*p,n=g[b+u]*(phase-p)+g[b+v]*p;
         result[j*line+i]=(byte)((m*(phase-q)+n*q+phase*phase/2)/(phase*phase));
       }
     }
     return result;
 }
 internal static bool PreviewToken(Box[] words)=>words.Any(x=>{
    var label=x.text.Replace(" ","");
    return label.EndsWith("招募券",StringComparison.Ordinal)||label.EndsWith("确认招募",StringComparison.Ordinal);
 });
 // A two-character strip can be too short for the OCR word detector. Extend only
 // this strip, not its neighbours. All copies count as one same-frame reading.
 static async Task<HashSet<int>> ReadShort(byte[] g,int w,int strip,int step,
     List<(int x,int y,int len)> bars,List<(int n,string who)> rows){
    var accepted=new HashSet<int>();
    if(rows.Count==0)return accepted;
    int scale(int n)=>(int)Math.Round(n*step/111.0);
    int[] cuts={0,84,106,128,150,172};
    int cw=scale(176),ch=scale(42),pad=scale(11),gap=scale(2),stride=cuts.Length*cw;
    if(pad+strip>ch)return accepted;
    var px=new byte[stride*ch*rows.Count];Array.Fill(px,(byte)255);
    for(int n=0;n<rows.Count;n++){
        var (x,y,len)=bars[rows[n].n];
        if(2*pad+4*len+3*gap>cw)continue;
        for(int k=0;k<cuts.Length;k++)for(int j=0;j<strip;j++)for(int u=0;u<len;u++){
            int raw=g[(y+j)*w+x+u];
            byte ink=(byte)(k==0?255-raw:raw>=cuts[k]?0:255);
            int idx=(n*ch+pad+j)*stride+k*cw+pad+u;
            for(int i=0;i<4;i++)px[idx+i*(len+gap)]=ink;
        }
    }
    var im=BitmapSource.Create(stride,ch*rows.Count,96,96,PixelFormats.Gray8,null,px,stride);im.Freeze();
    var text=await LocalVision.Read(im).ConfigureAwait(false);
    for(int n=0;n<rows.Count;n++){
        var (slot,who)=rows[n];
        int same=0;bool conflict=false;
        for(int k=0;k<cuts.Length;k++){
            var words=text.Where(b=>(int)((b.y+b.h*.5)/ch)==n&&(int)((b.x+b.w*.5)/cw)==k).OrderBy(b=>b.x);
            string result=string.Concat(words.Select(b=>b.text)).Replace(" ","");
            if(result==string.Concat(who,who,who,who))same++;
            else if(result.Length==8&&result!=string.Concat(who,who,who,who)&&
                result==string.Concat(Enumerable.Repeat(result[..2],4))&&BossGuide.Actors.ContainsKey(result[..2]))conflict=true;
        }
        if(same>=2&&!conflict)accepted.Add(slot);
    }
    return accepted;
 }
 // In a three-column scroll the final portrait border can be outside the screen.
 // The glyphs still have to finish on the same dark strip, with visible trailing
 // space on all five cards. A clipped word or an overlay rejects this fallback.
 internal static bool TrailingSpace(byte[] g,int w,int x,int y,int span,int strip,int step){
    if(step<1||w<=0||x<0||x>=w||y<0||strip<1||strip>g.Length/w-y)return false;
    int room=w-x;
    if(room<step*.62||room>step*.91||span<step*.10||span>step*.78||
       room-span<step*.10||strip<step*.16||strip>step*.20)return false;
    int inset=(int)Math.Round(step*.018);
    for(int r=y+inset;r<y+strip-inset;r++)
        for(int c=x+span;c<w;c++)
            if(g[r*w+c] is <18 or >88)return false;
    return true;
 }
 // A narrow coupon can still show two complete columns when a third one
 // is cut off. Retry the action captions themselves. Every occupied slot
 // needs evidence on this frame before we try the original name reader.
 static async Task<string?> DarkAction(byte[] sheet,int cw,int ch,int slot){
    int stride=3*cw;
    if(slot is <0 or >=10||sheet.Length!=10*stride*ch)return null;
    int top=slot*ch*stride;
    var pix=new byte[4*ch*stride];Array.Fill(pix,(byte)255);
    int contrast=0,bright=0;
    for(int r=0;r<ch;r++)for(int c=0;c<cw;c++){
        int value=255-sheet[top+stride*r+c];
        if(value>=205)bright++;
        if(value is >=72 and <=175)contrast++;
        for(int i=0;i<12;i++){
            int off=(i/3*ch+r)*stride+i%3*cw+c;
            pix[off]=(byte)Math.Clamp(255-(value-i%4*10)*(i/4+2),0,255);
        }
    }
    if(bright>cw*ch/45||contrast<cw*ch/16)return null;
    var view=BitmapSource.Create(stride,ch*4,96,96,PixelFormats.Gray8,null,pix,stride);
    view.Freeze();
    var reads=await LocalVision.Read(view).ConfigureAwait(false);
    var votes=new HashSet<int>();string? verb=null;
    foreach(var z in reads){
        if(z.text is not ("招募" or "进阶"))continue;
        double x=(z.x+z.w*.5)/cw,y=(z.y+z.h*.5)/ch;
        if(x<0||x>=3||y<0||y>=4||Math.Abs(x%1-.5)>.13||Math.Abs(y%1-.5)>.18||
           z.w/cw is <.37 or >.70||z.h/ch is <.37 or >.84)return null;
        if(verb!=null&&verb!=z.text)return null;
        verb=z.text;
        if(!votes.Add((int)y*3+(int)x))return null;
    }
    // These passes are all from one frame. They validate geometry only.
    return votes.Count>=3&&votes.Select(i=>i/4).Distinct().Count()>=2?verb:null;
 }
 static async Task<(int[] X,int[] Y,double Step)?> RecoverActions(BitmapSource im,Box[] words){
    int w=im.PixelWidth,h=im.PixelHeight;
    if(Catalog.Topic!="blackflow"||w<960||h<590||w/(double)h is <1.55 or >=1.65)return null;
    var found=words.Where(b=>Mark(b,w,h)).Select(b=>(X:b.x+b.w*.5,Y:b.y+b.h*.5,b.text)).OrderBy(b=>b.X).ToArray();
    if(found.Length is <4 or >7)return null;
    var left=found.Where(b=>b.X-found[0].X<=.007*h).ToArray();
    var right=found.Where(b=>found[^1].X-b.X<=.007*h).ToArray();
    if(left.Length<2||right.Length<2||left.Length+right.Length!=found.Length)return null;
    double dx=right.Average(b=>b.X)-left.Average(b=>b.X);
    if(dx/w is <.25 or >.30)return null;
    int Row(double y)=>(int)Math.Round((y-.5*h)/(dx/2.84))+2;
    int min=Row(found.Min(b=>b.Y)),max=Row(found.Max(b=>b.Y));
    if(min<0||max>4||max-min<2)return null;
    var top=found.Where(b=>Row(b.Y)==min).ToArray();
    var bottom=found.Where(b=>Row(b.Y)==max).ToArray();
    // Missing leading or trailing verbs are recoverable only with two distinct
    // paired rows and a full same-frame check of the remaining captions.
    bool interior=top.Length!=2||bottom.Length!=2;
    if(interior){
        if(found.Length<5||!CompactFocus.Controls(words,w,h))return null;
        var pairs=left.Select(a=>Row(a.Y)).Intersect(right.Select(b=>Row(b.Y))).OrderBy(i=>i).ToArray();
        if(pairs.Length<2)return null;
        min=pairs[0];max=pairs[^1];
        top=found.Where(b=>Row(b.Y)==min).ToArray();
        bottom=found.Where(b=>Row(b.Y)==max).ToArray();
    }
    if(top.Length!=2||bottom.Length!=2)return null;
    double step=(bottom.Average(b=>b.Y)-top.Average(b=>b.Y))/(max-min);
    if(step/h is <.135 or >.18||dx/step is <2.77 or >2.91)return null;
    double start=found.Average(b=>b.Y-Row(b.Y)*step);
    if(found.Any(b=>Math.Abs(b.Y-start-Row(b.Y)*step)>.035*step))return null;
    int[] xs={(int)Math.Floor(left.Average(b=>b.X)),(int)Math.Floor(right.Average(b=>b.X))};
    var ys=Enumerable.Range(0,5).Select(i=>(int)Math.Floor(start+i*step)).ToArray();
    int a=(int)Math.Round(step*.153),bH=(int)Math.Round(step*.09);
    if(a<12||bH<7||xs[0]-a<0||xs[1]+a>w||ys[0]-bH<0||ys[4]+bH>h)return null;
    var caption=new string?[10];
    foreach(var t in found){
        int n=(t.X-xs[0]<dx*.5?0:5)+Row(t.Y);
        if(caption[n]!=null)return null;
        caption[n]=t.text;
    }
    var plane=new FormatConvertedBitmap(im,PixelFormats.Gray8,null,0);
    int cw=8*a+4,ch=6*bH,stride=3*cw;
    var bytes=new byte[10*ch*stride];Array.Fill(bytes,(byte)255);
    var chip=new byte[4*a*bH];
    for(int n=0;n<10;n++){
        plane.CopyPixels(new System.Windows.Int32Rect(xs[n/5]-a,ys[n%5]-bH,2*a,2*bH),chip,2*a,0);
        for(int y=0;y<2*bH;y++)for(int x=0;x<2*a;x++){
            int v=chip[2*a*y+x];
            for(int pass=0;pass<3;pass++){
                byte color=pass==0?(byte)(255-v):(byte)(v>(pass==1?123:171)?0:255);
                int offset=(n*ch+y*3)*stride+pass*cw+(cw-6*a)/2+x*3;
                for(int dy=0;dy<3;dy++)for(int u=0;u<3;u++)bytes[offset+dy*stride+u]=color;
            }
        }
    }
    var contact=BitmapSource.Create(stride,ch*10,96,96,PixelFormats.Gray8,null,bytes,stride);
    contact.Freeze();
    var reread=await LocalVision.Read(contact).ConfigureAwait(false);
    int confirmed=0;
    foreach(var line in reread){
        if(line.text is not ("招募" or "进阶"))continue;
        double y=(line.y+line.h*.5)/ch,x=(line.x+line.w*.5)/cw;
        if(y<0||y>=10||x<0||x>=3||Math.Abs(y%1-.5)>.18||Math.Abs(x%1-.5)>.13)continue;
        if(line.w/cw is <.37 or >.70||line.h/ch is <.37 or >.84)continue;
        int n=(int)y;
        if(caption[n]!=null&&caption[n]!=line.text)return null;
        if(caption[n]==null)confirmed++;
        caption[n]=line.text;
    }
    // Low contrast can hide the only dark button left on a settled five-row
    // coupon. Re-read only this slot, using its own pixels from the first pass.
    // A complete row or a detail title cannot substitute for a missing verb.
    if(confirmed+found.Length==9&&CompactFocus.Controls(words,w,h)){
        int n=Array.IndexOf(caption,null);
        if(n<0||await DarkAction(bytes,cw,ch,n).ConfigureAwait(false) is not {} extraVerb)return null;
        caption[n]=extraVerb;confirmed++;
    }
    if(confirmed+found.Length!=10||caption.Any(name=>name==null))return null;
    return (xs,ys,step);
 }
 internal static async Task<RosterReader.Result> Read(BitmapSource im,Box[] words,RosterReader.Result seen){
    int w=im.PixelWidth,h=im.PixelHeight;
    if(seen.Source!="招募列表"||seen.Eligible)return seen;
    bool recaptured=false;
    if(!OnFrame(im,words,out var cols,out var rows,out double dy)){
      // The preceding reward screen can show a voucher before any cards are visible.
      if(PreviewToken(words))SquadLabels.PrepareNames();
      var reread=await RecoverActions(im,words).ConfigureAwait(false);
      if(!reread.HasValue)return seen;
      (cols,rows,dy)=reread.Value;
      recaptured=true;
    }
    int step=(int)Math.Round(dy);int D(double f)=>(int)Math.Round(dy*f);int strip=D(.18);if(strip<12||strip>40)return seen;
    var plane=new FormatConvertedBitmap(im,PixelFormats.Gray8,null,0);var g=new byte[w*h];plane.CopyPixels(g,w,0);
    int[] cuts={0,101,123,145,169};int cw=D(2.12),ch=D(.61),pad=D(.09);int ow=cw*cuts.Length;
    var pix=new byte[ow*ch*cols.Length*5];Array.Fill(pix,(byte)255);
    var bars=new List<(int x,int y,int len)>();bool clipped=false;
    for(int n=0;n<cols.Length*5;n++){
      int x=cols[n/5]-D(.19),y=rows[n%5]+D(.26);
      if(x<0||x>=w||y<0||y+strip>h)return seen;
      bool right=x+D(1.03)>=w;
      if(right){
         if(cols.Length!=3||n/5!=2||Catalog.Topic!="blackflow"||w-x<step*.62||w-x>step*.91)return seen;
         clipped=true;
      }
      bool edge=false;
      for(int i=x+D(.91);!right&&i<=x+D(1.02);i++){
          int bright=0,dark=0;
          for(int v=0;v<strip;v++){
           if(g[(y+v)*w+i]>=135)bright++;
           if(g[(y+v)*w+i-D(.12)]<110)dark++;
          }
          if(bright>=.83*strip&&dark>=.4*strip){edge=true;break;}
      }
      if(!right&&!edge)return seen;
      int end=0;
      for(int u=0;u<D(.79)&&x+u<w;u++){
       int count=0;for(int v=D(.018);v<strip-D(.018);v++)if(g[(y+v)*w+x+u]>115)count++;
       if(count<D(.018))continue;if(end>=D(.08)&&u-end>=D(.065))break;end=u;
      }
      int span=end+D(.028);
      if(right&&!TrailingSpace(g,w,x,y,span,strip,step))return seen;
      bars.Add((x,y,span));
      for(int k=0;k<cuts.Length;k++)for(int j=0;j<strip*2;j++)for(int i=0;i<2*span;i++){
       int q=g[(y+j/2)*w+x+i/2];pix[(n*ch+pad+j)*ow+k*cw+pad+i]=(byte)(k==0?255-q:q>=cuts[k]?0:255);
      }
    }
    var frame=BitmapSource.Create(ow,ch*bars.Count,96,96,PixelFormats.Gray8,null,pix,ow);frame.Freeze();
    // Start the font job only after a complete geometry check when a voucher preview was missed.
    SquadLabels.PrepareNames();
    var keys=await LocalVision.Read(frame).ConfigureAwait(false);
    var hits=new List<string>();
    var pair=new List<(int n,string nm)>();
    var known=new List<(int n,string who,bool detail)>();
    var isolated=new List<(int n,SquadLabels.Vote raw,string[] labels)>();
    var resolved=new string[bars.Count];
    var extra=new List<(int n,string who)>();var retry=new List<(int n,string who)>();
    for(int n=0;n<bars.Count;n++){
      var (left,y,len)=bars[n];var v=await SquadLabels.Compare(g,w,left,y,len,strip).ConfigureAwait(false);
      var labels=new string[cuts.Length];
      for(int k=0;k<cuts.Length;k++){
        var line=keys.Where(b=>(int)((b.y+b.h*.5)/ch)==n&&(int)((b.x+b.w*.5)/cw)==k).OrderBy(b=>b.x);
        labels[k]=string.Concat(line.Select(b=>b.text)).Replace(" ","");
      }
      string name=Decide(labels,v,len,step);
      // A whole-image vote is usable only if the full word is on this label, not the detail panel or an adjacent clipped column.
      var local=words.Where(b=>b.x>=left-D(.20)&&b.x+b.w<=left+len+D(.03)&&Math.Abs(b.y+.5*b.h-y-.5*strip)<.35*strip&&b.h<=strip)
         .Select(b=>b.text.Replace(" ","").TrimStart('=','一','－','·','•','、')).Where(BossGuide.Actors.ContainsKey).Distinct().ToArray();
      if(local.Length>1||local.Length==1&&name!=""&&local[0]!=name)name="";
      else if(name==""&&v.Name.Length>=2&&v.Score>=.80&&v.Gap>=.18&&local.Length==1&&local[0]==v.Name&&
         !labels.Any(z=>BossGuide.Actors.ContainsKey(z)&&z!=v.Name))name=v.Name;
      // Retain a name already read in this frame only if a complete independent card strip also supports it.
      if(name==""&&local.Length==0&&v.Name.Length>=2&&seen.Names.Contains(v.Name)&&v.Score>=.84&&v.Gap>=.22&&
         len>=v.Name.Length*step*.09&&!labels.Any(z=>BossGuide.Actors.ContainsKey(z)&&z!=v.Name))name=v.Name;
      if(name==""&&local.Length==0&&Catalog.Topic=="blackflow"&&len>=.74*step&&len<=.87*step&&
         v.Name.StartsWith("预备干员-",StringComparison.Ordinal)&&CompactFocus.Controls(words,w,h)&&
         await SquadLabels.ConfirmReserve(g,w,left,y,len,strip,v,labels).ConfigureAwait(false)){
          extra.Add((n,v.Name));
          continue;
      }
      if(name==""&&await ConfirmCompactPair(g,w,left,y,len,strip,step,v,labels,local).ConfigureAwait(false)){
          extra.Add((n,v.Name));
          continue;
      }
      if(name!=""){hits.Add(name);resolved[n]=name;continue;}
      if(Catalog.Topic=="blackflow"&&bars.Count==10&&!clipped&&local.Length==0&&
         v.Name.Length==1&&labels.All(string.IsNullOrEmpty)&&v.Score>=.80&&v.Score<.87&&v.Gap>=.22)
          isolated.Add((n,v,labels));
      if(local.Length==0&&PairEvidence(labels,v,len,step))pair.Add((n,v.Name));
      if(!clipped&&!recaptured&&Catalog.Topic=="blackflow"&&seen.Names.Contains(v.Name)&&
         KnownPair(v.Name,v,labels,local,len,step)){
          bool detail=labels.Contains(v.Name)&&words.Any(b=>b.x>=0&&b.x<=.022*w&&
             b.y+.5*b.h>=.103*h&&b.y+.5*b.h<=.126*h&&b.text.Trim()==v.Name);
          known.Add((n,v.Name,detail));
      }
      if(local.Length!=0||!v.Name.All(c=>c is >= '一' and <= '鿿')||
         labels.Any(z=>BossGuide.Actors.ContainsKey(z))||BossGuide.Actors.Keys.Any(t=>t.Length>v.Name.Length&&t.StartsWith(v.Name,StringComparison.Ordinal)))continue;
      if(v.Name.Length==2&&v.Score>=.80&&v.Gap>=.13&&len>=step*.225&&len<=step*.30&&labels.All(string.IsNullOrEmpty))
          retry.Add((n,v.Name));
      if(v.Name.Length==3&&v.Score>=.86&&v.Gap>=.3&&len>=step*.34&&len<=step*.405&&
         labels.Count(z=>z.Length==3&&z.StartsWith(v.Name[..2],StringComparison.Ordinal))>=2&&
         labels.All(z=>z==""||z==v.Name[..2]||z.Length==3&&z.StartsWith(v.Name[..2],StringComparison.Ordinal))&&
         await SquadLabels.ConfirmEnd(g,w,left,y,len,strip,v.Name).ConfigureAwait(false))
          extra.Add((n,v.Name));
    }
    if(hits.Count<bars.Count*.55||hits.Count!=hits.Distinct().Count())return seen;
    var verified=await ReadShort(g,w,strip,step,bars,retry).ConfigureAwait(false);
    extra.AddRange(retry.Where(item=>verified.Contains(item.n)));
    foreach(var row in extra)
        if(!hits.Contains(row.who)&&extra.Count(v=>v.who==row.who)==1)resolved[row.n]=row.who;
    if(extra.Count!=0)hits=resolved.Where(name=>!string.IsNullOrEmpty(name)).ToList();
    if(recaptured&&(hits.Count<8||hits.Count!=hits.Distinct().Count()||
        seen.Names.Any(name=>!hits.Contains(name))))return seen;
    if(clipped&&(hits.Count<12||hits.Count!=hits.Distinct().Count()||
        seen.Names.Any(n=>!hits.Contains(n))||resolved.Skip(10).Count(n=>!string.IsNullOrEmpty(n))<4))return seen;
    if(!recaptured&&!clipped&&Catalog.Topic=="blackflow"&&seen.Selected==null&&
       bars.Count==10&&hits.Count==9&&pair.Count==1&&seen.Names.All(hits.Contains)&&
       CompactFocus.Controls(words,w,h)){
        var (index,nm)=pair[0];var (left,y,len)=bars[index];
        if(string.IsNullOrEmpty(resolved[index])&&!hits.Contains(nm)&&
           words.Any(b=>b.x>=0&&b.x<=.022*w&&(b.y+b.h*.5)/h is >=.103 and <=.126&&b.text.Trim()==nm)&&
           await SamePair(g,w,left,y,len,strip,nm).ConfigureAwait(false)){
            var pick=await CompactFocus.ReadBound(im,words,new Int32Rect(left,y,len,strip)).ConfigureAwait(false);
            if(pick?.Name==nm&&pick.Verb=="招募"){
                resolved[index]=nm;
                return seen with{Names=seen.Names.Where(resolved.Contains).Concat(resolved).Distinct().ToArray(),Selected=pick};
            }
        }
    }
    if(isolated.Count==1&&seen.Selected==null){
        var (index,raw,labels)=isolated[0];
        var (left,y,len)=bars[index];
        if(string.IsNullOrEmpty(resolved[index])&&SameTicket(raw.Name,seen.Names,hits)&&
           await SingleStrip(g,w,left,y,len,strip,step,raw,labels).ConfigureAwait(false)){
            resolved[index]=raw.Name;
            hits=resolved.Where(s=>!string.IsNullOrEmpty(s)).ToList();
        }
    }
    // Do not use the extra name to pass a list, a selection, or any other card check.
    if(known.Count==1&&hits.Count>=.8*bars.Count){
        var (index,name,detail)=known[0];var (left,y,len)=bars[index];
        if(string.IsNullOrEmpty(resolved[index])&&!hits.Contains(name)){
           bool keep=detail&&await SamePair(g,w,left,y,len,strip,name).ConfigureAwait(false);
           if(!keep&&CompactFocus.Controls(words,w,h)&&
              await MatchPair(g,w,left,y,len,strip,name,.80,.13).ConfigureAwait(false)){
              var complete=await ReadShort(g,w,strip,step,bars,new(){(index,name)}).ConfigureAwait(false);
              keep=complete.Contains(index);
           }
           if(keep)hits.Add(name);
        }
    }
    return seen with{Names=seen.Names.Where(hits.Contains).Concat(hits).Distinct().ToArray()};
 }
}



// Call only after a successful compact fit. All inputs must belong to the SAME frame.
// Retain only pre-existing whole-frame readings with an independently verified local name strip.
internal static class CompactTicketEdge {
 internal static async Task<RosterReader.Result> Retain(BitmapSource im,Box[] words,RosterReader.Result first,RosterReader.Result fitted){
  if(first.Source!="招募列表"||first.Eligible||ReferenceEquals(first,fitted)||fitted.Source!=first.Source||fitted.Eligible)return fitted;
  int w=im.PixelWidth,h=im.PixelHeight;
  if(!CompactTicket.Locate(words,w,h,out var cols,out var rows,out double pitch)||cols.Length!=2)return fitted;
  int D(double r)=>(int)Math.Round(r*pitch);
  int x=cols[^1]+(cols[^1]-cols[^2])-D(.19),len=w-x,strip=D(.18),margin=D(.018);
  if(strip<12||strip>40||margin<1||x<0||len<D(.24)||len>D(.82))return fitted;
  var restored=new HashSet<string>();
  byte[]? g=null;
  foreach(int row in rows){
    int y=row+D(.26);
    if(y<0||y+strip>h)return fitted;
    var candidate=words.Where(b=>b.x>=x-D(.20)&&b.x<=x+D(.055)&&b.x+b.w<=w-margin&&b.w>0&&
       Math.Abs(b.y+.5*b.h-y-.5*strip)<strip*.35&&b.h>=strip*.43&&b.h<=strip)
       .Select(b=>b.text.Replace(" ","").TrimStart('=','一','－','·','•','、')).Where(BossGuide.Actors.ContainsKey).Distinct().ToArray();
    if(candidate.Length!=1)continue;
    var name=candidate[0];
    if(!first.Names.Contains(name)||fitted.Names.Contains(name)||name.Length<2||
        name.Any(c=>c<'\u4e00'||c>'\u9fff')||len<name.Length*.10*pitch+2*margin||
        BossGuide.Actors.Keys.Any(k=>k.Length>name.Length&&k.StartsWith(name,StringComparison.Ordinal)))continue;
    if(g==null){g=new byte[w*h];new FormatConvertedBitmap(im,PixelFormats.Gray8,null,0).CopyPixels(g,w,0);}
    // The right boundary of the card can be off-screen. Its final glyph must not touch the window boundary.
    bool clear=true;
    for(int j=margin;j<strip-margin;j++)for(int i=0;i<margin;i++)
        if(g[(y+j)*w+x+i]>=100||g[(y+j)*w+w-1-i]>=100)clear=false;
    if(!clear)continue;
    var v=await SquadLabels.Compare(g,w,x,y,len,strip).ConfigureAwait(false);
    if(v.Name!=name||v.Score<.74||v.Gap<.13)continue;
    int[] cuts={0,101,123,145,169};int cw=D(2.12),ch=D(.61),pad=D(.09),ow=cw*cuts.Length;
    var pix=new byte[ow*ch];Array.Fill(pix,(byte)255);
    for(int k=0;k<cuts.Length;k++)for(int j=0;j<2*strip;j++)for(int i=0;i<2*len;i++){
      int q=g[(y+j/2)*w+x+i/2];pix[(pad+j)*ow+k*cw+pad+i]=(byte)(k==0?255-q:q>=cuts[k]?0:255);
    }
    var frame=BitmapSource.Create(ow,ch,96,96,PixelFormats.Gray8,null,pix,ow);frame.Freeze();
    var keys=await LocalVision.Read(frame).ConfigureAwait(false);
    var reads=Enumerable.Range(0,cuts.Length).Select(k=>string.Concat(keys.Where(b=>(int)((b.x+b.w*.5)/cw)==k)
        .OrderBy(b=>b.x).Select(b=>b.text)).Replace(" ","")).ToArray();
    if(reads.Count(z=>z==name)<2||CompactTicket.Decide(reads,v,len,(int)Math.Round(pitch))!=name)continue;
    if(!restored.Add(name))return fitted;
  }
  return restored.Count==0?fitted:fitted with{Names=first.Names.Where(n=>restored.Contains(n)||fitted.Names.Contains(n)).Concat(fitted.Names).Distinct().ToArray()};
 }
}

// A dense voucher shows a blue action card and a separate selection panel.
// The list is deliberately never a source of click or arrival evidence.
internal static class CompactFocus
{
    const int W=854,H=480;
    static string Text(Box w)=>w.text.Replace(" ","").Replace("　","").Replace('•','·').Trim();
    static bool Button(Box b,int w,int h)=>b.y>.91*h&&b.y+b.h<=h&&b.x>.72*w&&b.w>0&&b.h>0;
    internal static bool Controls(Box[] words,int w,int h)=>
        w>=600&&h>=330&&w/(double)h is >=1.55 and <1.65&&
        words.Any(b=>Button(b,w,h)&&b.x<w*.84&&Text(b)=="放弃")&&
        words.Any(b=>Button(b,w,h)&&b.x>w*.85&&(Text(b).Contains("确认")||Text(b).EndsWith("招募",StringComparison.Ordinal)))&&
        !words.Any(b=>Text(b) is "希望不足" or "确认留存" or "留存这张招募券" or "直接离开" or "确定招募");
    // Geometric agreement with the action row AND its sibling column is
    // required even when the cursor occludes the price or an adjacent card.
    static bool Rows(Box[] words,int w,int h,double x,double y){
        if(Math.Abs(y-(83+Math.Round((y-83)/74)*74))>4||y<78||y>385)return false;
        var marks=words.Where(b=>CompactTicket.Mark(b,w,h)).Select(b=>
            (x:(b.x+b.w*.5)*W/w,y:(b.y+b.h*.5)*H/h)).ToArray();
        return marks.Any(m=>Math.Abs(m.x-x)<5&&Math.Abs(m.y-y)>62&&
            Math.Abs((m.y-y)/74-Math.Round((m.y-y)/74))<.06&&
            marks.Any(n=>Math.Abs(n.y-m.y)<4&&Math.Abs(Math.Abs(n.x-m.x)-234)<8));
    }
    static bool Side(Box[] words,int w,int h,string name){
        var header=words.Where(b=>b.x>=0&&b.x<=.022*w&&b.w>0&&b.h>0&&b.x+b.w<=.24*w).ToArray();
        var chinese=header.Where(b=>(b.y+b.h*.5)/h is >=.103 and <=.126).Select(Text).Where(x=>x.Length>0).Distinct().ToArray();
        if(chinese.Length>0)return chinese.Length==1&&chinese[0]==name;
        // Some games render an English codename legibly but the translated
        // header is blank in OCR. It may corroborate an exact on-card name
        // only if it is also a unique full identifier, never by substring.
        var ids=header.Where(b=>(b.y+b.h*.5)/h is >=.079 and <=.098).Select(Text).Distinct().ToArray();
        if(ids.Length!=1||ids[0].Length<5||!ids[0].All(c=>c is >= 'A' and <= 'Z' or >= 'a' and <= 'z'))return false;
        var who=RelicBridge.People.Where(a=>a.Id.EndsWith("_"+ids[0],StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return who.Length==1&&who[0].Name==name;
    }
    internal static TicketEvidence.Focus? Resolve(Box[] words,int w,int h,Int32Rect area,Box[] extra){
        if(!Controls(words,w,h)||area.X<=227||area.X+area.Width>=846||area.Y<45||area.Y+area.Height>=434||
            area.Height is <54 or >69||area.Width is <125 or >185)return null;
        var verbs=new HashSet<string>();var names=new HashSet<string>();
        double x=0,y=0;
        foreach(var b in words.Concat(extra)){
            if(b.w<=0||b.h<=0||b.y*H/h<=area.Y||(b.y+b.h)*H/h>=area.Y+area.Height+1)continue;
            double cx=(b.x+.5*b.w)*W/w,cy=(b.y+.5*b.h)*H/h;
            double dx=area.X+area.Width-cx,dy=area.Y+area.Height-cy;
            if(dx<8||dx>72||dy<0||dy>=area.Height||b.x*W/w<=area.X||(b.x+b.w)*W/w>=area.X+area.Width)continue;
            string s=Text(b);
            if(s is "招募" or "进阶"&&dy is >=27 and <=41){
                if(verbs.Count>0&&(Math.Abs(x-cx)>5||Math.Abs(y-cy)>4))return null;
                verbs.Add(s);x=cx;y=cy;
            }else if(dy is >=3 and <=15){
                s=s.TrimStart('=','·','，','。','《');
                if(BossGuide.Actors.ContainsKey(s))names.Add(s);
            }
        }
        if(verbs.Count!=1||names.Count!=1||!Rows(words,w,h,x,y))return null;
        string name=names.Single();
        return name.Length>=2&&!TicketEvidence.Ambiguous(name)&&Side(words,w,h,name)?new(name,verbs.Single()):null;
    }
    static async Task<Box[]> Crop(BitmapSource image,int x,int y,int w,int h,int mode){
        const int pad=7;
        var cut=new CroppedBitmap(image,new Int32Rect(x,y,w,h));
        int margin=mode==0?0:pad;
        int scale=Math.Clamp((int)Math.Round((mode is 0 or 3?270d:180d)/(.125*image.PixelHeight)),1,4);
        BitmapSource part=cut;
        if(mode!=0){
            var gray=new byte[w*h];int stride=w+pad*2;
            var data=new byte[stride*(h+pad*2)];Array.Fill(data,(byte)255);
            new FormatConvertedBitmap(cut,PixelFormats.Gray8,null,0).CopyPixels(gray,w,0);
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                int c=gray[j*w+i];
                data[(j+pad)*stride+i+pad]=(byte)Math.Clamp(mode==1?725-c*4:425-c*3,0,255);
            }
            part=BitmapSource.Create(stride,h+2*pad,96,96,PixelFormats.Gray8,null,data,stride);
        }
        var enlarged=new TransformedBitmap(part,new ScaleTransform(scale,scale));enlarged.Freeze();
        var boxes=await LocalVision.Read(enlarged).ConfigureAwait(false);
        return boxes.Select(b=>new Box(b.text,x+b.x/scale-margin,y+b.y/scale-margin,b.w/scale,b.h/scale)).ToArray();
    }
    internal static Task<TicketEvidence.Focus?> Read(BitmapSource image,Box[] words)=>ReadBound(image,words,null);
    internal static bool InsideNameplate(Int32Rect mark,int w,int h,Int32Rect area){
        double dx=area.X+area.Width-(mark.X+mark.Width*.5)*W/w;
        double dy=area.Y+area.Height-(mark.Y+mark.Height*.5)*H/h;
        return mark.Width>0&&mark.Height>0&&dx is >=29 and <=49&&dy is >=4 and <=13&&
            mark.X*W/w>area.X&&(mark.X+mark.Width)*W/w<area.X+area.Width;
    }
    internal static async Task<TicketEvidence.Focus?> ReadBound(BitmapSource image,Box[] words,Int32Rect? plate){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(!Controls(words,w,h)||words.Count(b=>CompactTicket.Mark(b,w,h))<2)return null;
        var s=new TransformedBitmap(image,new ScaleTransform((double)W/w,(double)H/h));
        var plane=new FormatConvertedBitmap(s,PixelFormats.Bgra32,null,0);
        if(plane.PixelWidth!=W||plane.PixelHeight!=H)return null;
        var px=new byte[4*W*H];plane.CopyPixels(px,4*W,0);
        if(TicketFocus.DenseRegion(px) is not {} area||area.Height is <54 or >69||area.Width is <125 or >185)return null;
        if(plate is {} mark&&!InsideNameplate(mark,w,h,area))return null;
        if(Resolve(words,w,h,area,Array.Empty<Box>()) is {} exact)return exact;
        int x=area.X+area.Width,y=area.Y+area.Height;
        // Two distinct readings of the same action strip, never another frame.
        var raw=await Crop(image,(x-75)*w/W,area.Y*h/H,73*w/W,area.Height*h/H,0).ConfigureAwait(false);
        var high=await Crop(image,(x-75)*w/W,area.Y*h/H,73*w/W,area.Height*h/H,1).ConfigureAwait(false);
        var more=raw.Concat(high).ToArray();
        if(Resolve(words,w,h,area,more) is {} p)return p;
        if(!words.Concat(more).Any(b=>Text(b) is "进阶" or "招募"&&Math.Abs((b.y+.5*b.h)*H/h-y+34)<7&&
            x-(b.x+.5*b.w)*W/w is >=8 and <=72))return null;
        var strip=await Crop(image,(x-76)*w/W,(y-17)*h/H,74*w/W,18*h/H,2).ConfigureAwait(false);
        var all=more.Concat(strip).ToArray();
        var p2=Resolve(words,w,h,area,all);
        if(plate is {} bound){
            // Keep all conflicting reads. Recut the actual plate with the left badge out of the margin.
            if(p2!=null)return p2;
            var tight=await Crop(image,(x-65)*w/W,(y-16)*h/H,69*w/W,15*h/H,3).ConfigureAwait(false);
            if(!tight.Any(b=>Math.Abs(b.y+.5*b.h-bound.Y-.5*bound.Height)<bound.Height*.35&&
                Math.Abs(b.x+.5*b.w-bound.X-.5*bound.Width)<bound.Width*.55&&Text(b).TrimStart('=').Length==2))return null;
            return Resolve(words,w,h,area,all.Concat(tight).ToArray());
        }
        if(p2!=null||!words.Any(b=>b.x>=0&&b.x<.022*w&&(b.y+b.h*.5)/h is >=.103 and <=.126&&
            Text(b).Length>=4&&BossGuide.Actors.ContainsKey(Text(b))))return p2;
        // Long labels can straddle the nameplate when a card settles.
        // Retry only this strip and retain all prior conflicts.
        var large=await Crop(image,(x-76)*w/W,(y-17)*h/H,74*w/W,18*h/H,3).ConfigureAwait(false);
        return Resolve(words,w,h,area,all.Concat(large).ToArray());
    }
}
