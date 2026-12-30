namespace Tide;

// A centered 16:10 viewport in a 16:9 recording leaves side bars. Test
// the page furniture and the grid before reading any extra labels. Never
// transform the capture used for other features or as the identity of a frame.
internal static partial class RosterReader
{
    internal static bool InsetPage(byte[] thumb,int width,int height)=>InsetPage(thumb,width,height,out _);
    internal static bool InsetPage(byte[] thumb,int width,int height,out bool transition)
    {
        transition=false;
        if(thumb.Length!=160*90*4||height<480||Math.Abs(width/(double)height-16d/9)>.018)return false;
        int bars=0,paper=0,orange=0,blue=0,low=0,high=0,edits=0,edges=0,covered=0;
        for(int y=0;y<90;y++)for(int x=0;x<160;x++){
            int p=(y*160+x)*4;
            int b=thumb[p],g=thumb[p+1],r=thumb[p+2];
            if((x is <6 or >=154)&&Math.Max(r,Math.Max(g,b))<40)bars++;
            // The same paper gutter runs between each column. A translucent
            // selection overlay can leave legible names but breaks the gutters.
            if(y is >=12 and <77&&(x is 11 or 57 or 103 or 148)){
                int shade=Math.Min(r,Math.Min(g,b));
                if(shade>170)paper++;
                if((x==11||x==148)&&shade>170)edges++;
                if((x==57||x==103)&&shade<145)covered++;
                if(x==11)low=high=shade;
                else{low=Math.Min(low,shade);high=Math.Max(high,shade);}
                if(x==148&&high-low>26)edits++;
            }
            if(y>=80&&x>=118&&r>150&&r>b+40&&g>b+9)orange++;
            if(y<10&&x>=101&&g>75&&b>r+45)blue++;
        }
        // A bright page on both outer rails and blocks covering the two
        // inner rails are only a veto on a squad vote, never on a ticket.
        transition=bars>=995&&blue>=12&&orange>=12&&
            (edges>=115&&edits>=28||edges>=91&&edits>=46&&covered>=38);
        return bars>=995&&paper>=235&&edits<=10&&orange>=55&&blue>=12;
    }
    internal static int InsetSlot(int x,int y){
        int column=x switch{>=306 and <=388=>0,>=785 and <=875=>1,>=1292 and <=1380=>2,_=>-1};
        if(column<0)return -1;
        int start=column==0?0:column==1?4:9;
        double d=y-(column==1?178:260);
        int row=(int)Math.Round(d/154.4);
        if(row<0||row>=(column==1?5:4)||Math.Abs(d-154.4*row)>10)return -1;
        return start+row;
    }
    static async Task<Result?> ReadInset(BitmapSource image,Box[] words,SquadGrid.Stamp stamp,Result primary)
    {
        if(primary.Source is not ("画面待核" or "编队")||primary.Panel is {Popup:true} or {Mask:true} or {Transitional:true}
            ||SquadGrid.Dialog(words))return null;
        // Measure the independently classified slots at 90% spacing; use
        // a second projection to return the text to the normal OCR height.
        int w=image.PixelWidth,h=image.PixelHeight;
        CroppedBitmap Center(double portion){
            int x=(int)Math.Round(w*(1-portion)/2),y=(int)Math.Round(h*(1-portion)/2);
            var crop=new CroppedBitmap(image,new Int32Rect(x,y,w-2*x,h-2*y));
            crop.Freeze();return crop;
        }
        var grid=Center(.90);
        var sample=SquadGrid.Read(grid,stamp);
        int n=sample.Cells.Count;
        int? printed=primary.Expected??RosterCount(words,w,h);
        if(!sample.Cells.Sure||n<3||sample.Popup||sample.Mask||sample.Wide||printed!=null&&printed!=n||
            primary.Strips>n||primary.Names.Length>=n)return null;
        var pass=await ReadInk(Center(.81),true).ConfigureAwait(false);
        // A badge can split a name strip at one scale. Accept the other
        // projection only if its geometry independently accounts for every
        // occupied seat, and all names in the union agree on their seat.
        if(n>=5&&pass.Strips==n-1&&pass.Positions.Length==n-1){
            var second=await ReadInk(grid,false).ConfigureAwait(false);
            pass=CompleteInset(pass,second,n)??pass;
        }
        return JoinInset(primary,pass,sample,printed);
        Task<Result> ReadInk(CroppedBitmap crop,bool centered){
            var scale=new TransformedBitmap(crop,new ScaleTransform(1600d/crop.PixelWidth,900d/crop.PixelHeight));
            var plane=new FormatConvertedBitmap(scale,PixelFormats.Gray8,null,0);
            var none=new Result("画面待核",Array.Empty<string>(),false);
            if(plane.PixelWidth!=1600||plane.PixelHeight!=900)return Task.FromResult(none);
            var gray=new byte[1600*900];plane.CopyPixels(gray,1600,0);
            return ReadLayout(gray,words,w,h,none,centered);
        }
    }
    internal static Result? CompleteInset(Result first,Result second,int n)
    {
        if(n is <5 or >13||first.Source!="编队"||second.Source!="编队"||!first.Eligible||!second.Eligible||
            first.Strips!=n-1||first.Positions.Length!=n-1||second.Strips!=n||
            first.Expected is int m&&m!=n||second.Expected is int k&&k!=n)return null;
        static bool Sound(Result r)=>r.Positions.Length==r.Names.Length&&
            r.Positions.All(p=>p.Slot is >=0 and <13&&r.Names.Contains(p.Name))&&
            r.Positions.Select(p=>p.Slot).Distinct().Count()==r.Names.Length&&
            r.Positions.Select(p=>p.Name).Distinct().Count()==r.Names.Length;
        if(!Sound(first)||!Sound(second)||first.Positions.Intersect(second.Positions).Count()<3)return null;
        var united=first.Positions.Union(second.Positions).OrderBy(p=>p.Slot).ToArray();
        if(united.Length!=n)return null;
        var combined=second with{Positions=united,Names=united.Select(p=>p.Name).ToArray()};
        return Sound(combined)?combined:null;
    }
    internal static Result? JoinInset(Result primary,Result pass,SquadEvidence.Sample sample,int? printed)
    {
        int n=sample.Cells.Count;
        if(primary.Source is not ("编队" or "画面待核")||primary.Panel is {Popup:true} or {Mask:true} or {Transitional:true}||
            primary.Expected is int requested&&requested!=n||primary.Strips>n||pass.Expected is int other&&other!=n||
            !sample.Cells.Sure||n<3||(sample.Cells.Occupied&~8191)!=0||sample.Popup||sample.Mask||sample.Wide||sample.Transitional||
            printed!=null&&printed!=n||pass.Source!="编队"||!pass.Eligible||pass.Strips!=n)return null;
        var labels=pass.Positions;
        string[] extra=SquadLabels.Independent(pass.Names);
        if(labels.Length<3||labels.Length>n||extra.Length!=labels.Length||
            labels.Select(p=>p.Slot).Distinct().Count()!=labels.Length||
            labels.Select(p=>p.Name).Distinct().Count()!=labels.Length||
            labels.Any(p=>p.Slot is <0 or >=13||(sample.Cells.Occupied&(1<<p.Slot))==0||!extra.Contains(p.Name)))return null;
        // A discordant original name or a placement conflict vetoes this pass.
        if(primary.Names.Except(extra).Any()||primary.Positions.Any(p=>p.Slot>=0&&!labels.Contains(p)))return null;
        // The sole consumer of the extra readings is the existing independent
        // capture verifier. They can never populate a roster from one still.
        // Do not turn a manually selected, unconfirmed list into the primary vote.
        if(primary.Source!="编队"&&primary.Names.Length!=0)return null;
        return primary with{Source="编队",Panel=sample with{Aligned=extra,Observed=labels,Inset=true},Expected=printed};
    }

    // At 16:10 the squad cards have the width of the regular game plane.
    // Do not stretch all 720 lines into a 16:9 name grid. Preserve the
    // original footer for OCR and the identity of the unmodified capture.
    internal static bool NativeSquadPage(byte[] thumb,int width,int height)
    {
        if(thumb.Length!=160*90*4||width<960||height<590||width/(double)height is <1.55 or >=1.65)return false;
        int blue=0,orange=0;
        foreach(int x in new[]{6,55,102,154}){
            int paper=0;
            for(int y=11;y<77;y++){
                int i=4*(160*y+x);
                if(Math.Min(thumb[i],Math.Min(thumb[i+1],thumb[i+2]))>160)paper++;
            }
            if(paper<60)return false;
        }
        for(int y=0;y<10;y++)for(int x=100;x<160;x++){
            int i=4*(160*y+x);
            if(thumb[i]>thumb[i+2]+45&&thumb[i+1]>75)blue++;
        }
        for(int y=80;y<90;y++)for(int x=120;x<160;x++){
            int i=4*(160*y+x);
            if(thumb[i+2]>143&&thumb[i+2]>thumb[i]+42&&thumb[i+1]>thumb[i]+8)orange++;
        }
        return blue>=14&&orange>=65;
    }
    internal static (int X,int Y) NativeBand(int slot)
    {
        int col=slot<4?0:slot<9?1:2;
        int row=slot-(col==0?0:col==1?4:9);
        int x=col==0?323:col==1?824:1360;
        int y=(col==1?178:260)+(int)Math.Round(154.35*row);
        return ((int)Math.Round(800+(x-800)*.9),(int)Math.Round(450+(y-450)*.9));
    }
    internal static bool NativeBandFit(byte[] g,int slot,out bool border)
    {
        border=false;
        if(g.Length!=1600*900||slot is <0 or >=13)return false;
        var (x,y)=NativeBand(slot);
        int ink=0,dark=0,edge=0,tail=0;
        for(int i=x;i<x+132;i++){
            for(int j=y+2;j<y+20;j++){
                int value=g[j*1600+i];
                if(value<99)dark++;
                if(value>147)ink++;
            }
            if(g[(y+18)*1600+i]<110&&g[(y+30)*1600+i]>117)edge++;
        }
        for(int j=y+2;j<y+20;j++){
            if(g[j*1600+x+139]<112&&g[j*1600+x+157]>136)tail++;
        }
        border=edge>=56;
        return dark>840&&ink>=52&&tail>=10;
    }
    internal static bool NativeName(SquadLabels.Vote v,int span)
    {
        if(v.Name.Length==0||v.Score<.76||v.Gap<.12||span is <14 or >132)return false;
        if(v.Name is "珊比" or "蒂比" or "令" or "余" or "铃兰" or "梓兰")return false;
        if(v.Name.Length==1&&(v.Score<.85||v.Gap<.22))return false;
        if(v.Name.All(c=>c is >= '一' and <= '鿿')&&Math.Abs(span-v.Name.Length*18.65)>10)return false;
        return BossGuide.Actors.ContainsKey(v.Name);
    }
    // Only when all seats have an independent legible strip, keep a truncated
    // unplaced OCR suffix out of this suggestion. Never infer an alternate
    // operator from the suffix. The new name must pass the two-frame verifier.
    internal static Result? JoinNative(Result primary,Result pass,SquadEvidence.Sample sample,int? printed)
    {
        var signed=sample with{Native=true};
        var direct=JoinInset(primary,pass,signed,printed);
        if(direct!=null)return direct;
        int count=sample.Cells.Count;
        if(primary.Source!="编队"||!primary.Eligible||primary.Panel!=null||primary.Positions.Length!=0||
           primary.Expected!=count||printed!=count||primary.Names.Length>count||
           pass.Positions.Length!=count||pass.Names.Length!=count||count<4)return null;
        string[] exact=primary.Names.Intersect(pass.Names,StringComparer.Ordinal).ToArray();
        var shortNames=primary.Names.Except(pass.Names,StringComparer.Ordinal).ToArray();
        if(exact.Length<3||shortNames.Length is <1 or >2||exact.Length+shortNames.Length!=primary.Names.Length)return null;
        foreach(string shortName in shortNames){
            if(shortName.Length<3||!shortName.All(c=>c is >= '一' and <= '鿿')||
               !BossGuide.Actors.ContainsKey(shortName))return null;
            string[] longer=pass.Names.Where(n=>n.Length>shortName.Length&&
                n.EndsWith(shortName,StringComparison.Ordinal)).ToArray();
            if(longer.Length!=1||exact.Contains(longer[0]))return null;
        }
        return JoinInset(primary with{Names=exact},pass,signed,printed);
    }
    static async Task<Result?> ReadNativeSquad(BitmapSource image,Box[] words,SquadGrid.Stamp stamp,Result primary)
    {
        int w=image.PixelWidth,h=image.PixelHeight;
        if(!image.IsFrozen||primary.Source is not ("编队" or "画面待核")||SquadGrid.Dialog(words)||
           w<960||h<590||w/(double)h is <1.55 or >=1.65)return null;
        var small=new TransformedBitmap(image,new ScaleTransform(160d/w,90d/h));
        var thumb=new byte[160*90*4];
        new FormatConvertedBitmap(small,PixelFormats.Bgra32,null,0).CopyPixels(thumb,640,0);
        if(!NativeSquadPage(thumb,w,h))return null;
        int center=(int)Math.Round(w*9d/16);
        var grid=new CroppedBitmap(image,new Int32Rect(0,(h-center)/2,w,center));
        grid.Freeze();
        var sample=SquadGrid.Read(grid,stamp);
        var seen=sample.Cells;
        int? printed=RosterCount(words,w,h);
        if(!seen.Sure||seen.Count<3||sample.Mask||sample.Wide||sample.Popup||printed!=null&&printed!=seen.Count)return null;
        var plane=new TransformedBitmap(grid,new ScaleTransform(1600d/w,900d/center));
        var gray=new byte[1600*900];
        new FormatConvertedBitmap(plane,PixelFormats.Gray8,null,0).CopyPixels(gray,1600,0);
        int edges=0,columns=0;
        var seats=new List<int>();
        for(int slot=0;slot<13;slot++){
            bool fit=NativeBandFit(gray,slot,out bool edge);
            if(fit!=((seen.Occupied&(1<<slot))!=0))return null;
            if(!fit)continue;
            if(edge)edges++;
            columns|=slot<4?1:slot<9?2:4;
            seats.Add(slot);
        }
        if(edges<Math.Max(3,seats.Count-2)||columns is 1 or 2 or 4)return null;
        var labels=new List<SquadEvidence.Label>();
        foreach(int slot in seats){
            var (x,y)=NativeBand(slot);
            int span=InkSpan(gray,1600,x,y,132);
            var vote=await SquadLabels.Compare(gray,1600,x,y,span,23).ConfigureAwait(false);
            if(!NativeName(vote,span))continue;
            string name=vote.Name;
            if(name=="阿米娅"){
                name=AmiyaForm(gray,1600,x,y,.9);
                if(!BossGuide.Actors.ContainsKey(name))continue;
            }
            labels.Add(new(slot,name));
        }
        var pass=new Result("编队",labels.Select(x=>x.Name).ToArray(),true){
            Positions=labels.ToArray(),Expected=printed,Strips=seats.Count
        };
        return JoinNative(primary,pass,sample,printed);
    }
}
