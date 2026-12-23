namespace Tide;

// OCR only nominates names. Only a player confirmation may alter the run.
internal static class RosterReader {
    internal const string AssistantView="助手界面";
    internal record Result(string Source,string[] Names,bool Eligible) {
        public int? Expected{get;init;}
        public int? Strips{get;init;}
        internal SquadEvidence.Sample? Panel{get;init;}
        internal SquadGrid.Stamp? Mark{get;init;}
        internal TicketEvidence.Focus? Selected{get;init;}
        internal SquadEvidence.Label[] Positions{get;init;}=Array.Empty<SquadEvidence.Label>();
        internal SquadEvidence.Verdict? Review{get;init;}
#if TIDE_STUDY_PREVIEW || TIDE_ROSTER_DIAGNOSTICS
        public string[] Details{get;init;}=Array.Empty<string>();
#endif
    }
    internal static string FullLabel(string read,int count,SquadLabels.Vote vote){
        if(vote.Name=="")return read;
        if(read=="")return vote.Score>=.57&&vote.Gap>=.09?vote.Name:"";
        // A fragmented strip can OCR as a different legitimate operator
        // (e.g. the two surviving characters of 纯烬艾雅法拉 read as 艾拉).
        if(vote.Name.Length>read.Length&&vote.Score>=.57){
            if(vote.Name.EndsWith(read,StringComparison.Ordinal))
                return vote.Score>=.75&&vote.Gap>=.17?vote.Name:"";
            if(count<=1&&vote.Name.Length>=read.Length+2&&vote.Score>=.83&&vote.Gap>=.25)
                return vote.Name;
        }
        return read;
    }
    static int? RosterCount(Box[] words,int width,int height){
        foreach(var b in words){
            if(b.x<width*.075||b.x>width*.235||b.y<height*.90||b.y>height*.99)continue;
            var parts=Clean(b.text).Replace('／','/').Split('/');
            if(parts.Length==2&&int.TryParse(parts[0],out int count)&&int.TryParse(parts[1],out int max)&&
                count>0&&max>=count&&max<=13)return count;
        }
        return null;
    }
    static string Clean(string text)=>text.Trim(' ','·','\n','\t','，',':','：').Replace(" ","").Replace('•','·').Replace('－','-');
    internal static Result Identify(Box[] words,int width,int height,bool manual){
        if(width<100||height<100)return new("",Array.Empty<string>(),false);
        var boxes=words.Where(w=>w.w>0&&w.h>0&&w.x>=0&&w.y>=0&&w.x+w.w<=width+1&&w.y+w.h<=height+1)
            .Select(w=>(name:Clean(w.text),x:(w.x+w.w*.5)/width,y:(w.y+w.h*.5)/height,h:w.h/height)).ToArray();
        bool Found(string needle)=>boxes.Any(b=>b.name.Contains(needle));
        // The coach itself lists operators beside “加入编队” or “移出编队”.
        // A full window and a clipped advice panel have different landmarks.
        if(Found("本局参谋")||Found("核对干员和阶段")||Found("填入候选")||Found("参谋设置")||
            Found("本局设置")&&(Found("返回地图")||Found("下一张券"))||Found("补位收益")&&Found("加入本局"))
            return new(AssistantView,Array.Empty<string>(),false);
        bool tools=Found("呼出浮栏")||Found("选择窗口")||Found("读取窗口");
        bool rosterTools=Found("识别名单")||Found("记为已招")||Found("看抓位");
        bool advice=Found("按本局可用")||Found("登记进阶")||Found("登记首招")||Found("试排编队")||Found("优先进阶");
        bool rosterActions=Found("加入编队")||Found("移出编队")||Found("本局已招")||Found("本局干员");
        if((tools&&(Found("潮迹")||Found(Shell.AppName)||Found("Tab游戏内呼出")))||
           (rosterTools&&rosterActions)||
           (advice&&(Found("核对券面")||Found("识别券面")||Found("录入券面"))))
            return new(AssistantView,Array.Empty<string>(),false);
        bool offers=boxes.Any(z=>z.name.Replace("已招募干员","").Contains("招募"))||Found("进阶")||Found("招募券")||Found("放弃招募")||Found("确认招募")||Found("招募指令")||Found("可招募")||Found("临时招募")||Found("可进阶");
        bool squad=boxes.Any(b=>b.name.Contains("编队")&&!b.name.Contains("加入编队")&&
            !b.name.Contains("移出编队")&&!b.name.Contains("试排编队")&&!b.name.Contains("已编队")&&
            !b.name.Contains("，编队"))||Found("开始行动")||Found("已招募干员");
        bool arrival=Found("干员加入")||Found("新干员")||Found("获得干员");
        var candidates=boxes.Where(b=>b.h is >=.010 and <=.104&&b.y>.11&&b.x>.03&&b.x<.98)
            .OrderBy(b=>b.y).ThenBy(b=>b.x).Select(b=>b.name.TrimStart('=','一','－','·','•','、'))
            .Where(x=>BossGuide.Actors.ContainsKey(x)).Distinct().Take(20).ToArray();
        if(offers)return new("招募列表",candidates,false);
        if(squad&&candidates.Length>=2)return new("编队",candidates,true){Expected=RosterCount(words,width,height)};
        if(arrival&&candidates.Length==1)return new("入队",candidates,true);
        return new("画面待核",manual?candidates:Array.Empty<string>(),false);
    }
    // The official PC squad screen compresses each name into a narrow dark
    // strip. Windows OCR generally misses the strips on a whole frame.
    // Re-read just these strips in a single in-memory contrast sheet.
    // "Submitting feedback" adds a translucent footer after a lineup is
    // confirmed. Measure the step in two adjacent empty gutters before
    // correcting the middle column's fifth label and its trailing edge.
    // This operates on a private 1600x900 OCR plane, never on the source.
    internal static bool RestoreFooter(byte[] gray){
        const int w=1600;
        if(gray.Length!=w*900)return false;
        int Patch(int x,int y){
            int sum=0;
            for(int j=y;j<y+6;j++)for(int i=x;i<x+14;i++)sum+=gray[j*w+i];
            return sum/84;
        }
        int a=Patch(1006,749),b=Patch(1031,749),p=Patch(1006,766),q=Patch(1031,766);
        if(a<174||b<174||Math.Abs(a-b)>14||Math.Abs(p-q)>14||
           p<62||q<62||a-p<36||b-q<36||Math.Abs(Patch(1006,777)-p)>16)return false;
        double gain=Math.Min(2.75,(a+b)/(double)(p+q));
        for(int y=784;y<831;y++)for(int x=807;x<1054;x++)
            gray[y*w+x]=(byte)Math.Min(255,Math.Round(gain*gray[y*w+x]));
        return true;
    }
    internal static async Task<Result> ReadFrame(BitmapSource image,Box[] words,bool manual){
        var stamp=SquadGrid.Mark(image);
        var value=await ReadPanel(image,words,manual).ConfigureAwait(false);
        return value with{Mark=stamp};
    }
    static async Task<Result> ReadPanel(BitmapSource image,Box[] words,bool manual){
        int width=image.PixelWidth,height=image.PixelHeight;
        var baseRead=Identify(words,width,height,manual);
        if(baseRead.Source==AssistantView)return baseRead;
        var stamp=SquadGrid.Mark(image);
        if(baseRead.Source!="招募列表"&&SquadGrid.Dialog(words))
            return new Result("编队待核",Array.Empty<string>(),false){
                Panel=new(stamp.Serial,stamp.Time,default,Array.Empty<string>(),Popup:true)};
        if(width<600||height<330||width/(double)height is <1.65 or >1.91)return baseRead;
        async Task<Result> Offer(Result before){
            var selection=TicketFocus.Read(image,words);
            var card=manual?await ReadTicket(image,before).ConfigureAwait(false):before;
            return card with{Selected=await selection.ConfigureAwait(false)};
        }
        if(baseRead.Source=="招募列表")return await Offer(baseRead).ConfigureAwait(false);
        const int w=1600,h=900;
        var thumb=new TransformedBitmap(image,new ScaleTransform(160d/width,90d/height));
        var bg=new FormatConvertedBitmap(thumb,PixelFormats.Bgra32,null,0);var colors=new byte[160*90*4];bg.CopyPixels(colors,640,0);
        int paper=0,orange=0,blue=0,confirm=0,left=0;
        for(int y=0;y<90;y++)for(int x=0;x<160;x++){
            int at=4*(160*y+x),b=colors[at],g=colors[at+1],r=colors[at+2];
            if(y<76&&(x is 3 or 53 or 103 or 153)&&b>155&&g>155&&r>155)paper++;
            if(y>=80&&x>=121&&r>150&&r>b+40&&g>b+9)orange++;
            if(y<10&&x>=101&&g>75&&b>r+45)blue++;
            if(y>=82&&y<=86&&x>=135&&x<156&&b>105&&g>67&&r<80&&b>r+57)confirm++;
            if(x<=37&&y>11&&y<79&&Math.Min(r,Math.Min(b,g))>180)left++;
        }
        if(confirm>32&&left>1070){
            var menu=new Result("招募列表",baseRead.Names,false);
            return await Offer(menu).ConfigureAwait(false);
        }
        if(paper<133||orange<12&&blue<5)
            return await ArrivalReader.Read(image,colors).ConfigureAwait(false)??baseRead;
        var rescaled=new TransformedBitmap(image,new ScaleTransform((double)w/width,(double)h/height));
        var plane=new FormatConvertedBitmap(rescaled,PixelFormats.Gray8,null,0);
        var gray=new byte[w*h];plane.CopyPixels(gray,w,0);
        // Read WPF pixels on the owning thread. Only detached buffers may
        // cross the asynchronous Windows OCR continuation.
        SquadEvidence.Sample? probe=null;
        byte[] compact=Array.Empty<byte>();
        try{probe=SquadGrid.Read(image,stamp,out compact);}
        catch(Exception error)when(error is not OutOfMemoryException){}
        var legacy=await ReadStrips(gray,words,width,height,baseRead).ConfigureAwait(false);
        if(probe==null||legacy.Source is not ("编队" or "画面待核"))return legacy;
        try{
            if(probe.Popup)return new Result("编队待核",Array.Empty<string>(),false){Panel=probe};
            probe=probe with{Observed=legacy.Positions};
            var before=legacy.Source=="编队"?legacy.Names:Array.Empty<string>();
            int count=probe.Cells.Count;
            // Do not pay for an additional OCR pass on an already complete list,
            // an unfamiliar layout, a dimmed panel or a conflicting count.
            int? total=legacy.Expected??RosterCount(words,width,height);
            if(probe.Cells.Sure&&!probe.Wide&&!probe.Mask&&count>=3&&before.Length<count&&
                (total==null||total==count)&&!(legacy.Strips>count)){
                var added=await ReadStrips(SquadGrid.Align(gray),words,width,height,
                    new("画面待核",Array.Empty<string>(),false)).ConfigureAwait(false);
                if(added.Source=="编队"&&added.Eligible&&added.Names.Length<=count)
                    probe=probe with{Aligned=SquadLabels.Independent(added.Names),
                        Observed=legacy.Positions.Concat(added.Positions).Distinct().ToArray()};
                if(before.Length>=2||probe.Aligned.Length>=2){
                    try{probe=probe with{Glyphs=await SquadGlyph.Read(compact,probe).ConfigureAwait(false)};}
                    catch(Exception error)when(error is not OutOfMemoryException){}
                }
            }
            if(legacy.Source=="编队")return legacy with{Panel=probe};
            if(probe.Aligned.Length>=2)return new Result("编队",Array.Empty<string>(),false){Panel=probe,Expected=total};
        }catch(Exception error)when(error is not OutOfMemoryException){
            // Any failure in the optional pass leaves the primary OCR available.
        }
        return legacy;
    }
    static async Task<Result> ReadStrips(byte[] gray,Box[] words,int width,int height,Result baseRead)
    {
        const int w=1600,h=900;
        bool shaded=RestoreFooter(gray);
        var samples=new List<(int x,int y,int width)>();
        // Name strips at the right end of each operator card. Search by
        // contrast rather than assuming a fixed number of unlocked slots.
        foreach(int x in new[]{347,825,1337}){
            const int wide=145;
            var mask=new int[h];var light=new int[h];
            for(int y=71;y<h-24;y++){
                for(int u=x;u<x+wide;u++){
                    byte z=gray[y*w+u];
                    if(z<99)mask[y]++;
                    if(z>141)light[y]++;
                }
            }
            var chosen=new List<int>();
            for(int y=75;y<h-52;y++){
                if(mask[y]<56||light[y+17]<68||light[y+25]<68)continue;
                if(mask[y-8]<52||mask[y-14]<47||mask[y+1]<54)continue;
                int edge=y;
                while(edge<h-43&&mask[edge+1]>56&&edge-y<20)edge++;
                int cy=edge-13;
                if(light.Skip(cy-10).Take(22).Sum()<54||chosen.Any(c=>Math.Abs(cy-c)<85))continue;
                chosen.Add(cy);samples.Add((x,cy-13,wide));y=edge+30;
            }
        }
        if(samples.Count>18)return baseRead;
        // The bottom row can meet a grey footer, hiding the usual white
        // edge. Use the stagger only after two other strips agree with it.
        if(samples.Count(s=>Math.Abs(s.y-(s.x==825?178:260)-154.4*Math.Round((s.y-(s.x==825?178:260))/154.4))<=3)>=2){
            var aligned=new List<(int x,int y,int width)>();
            foreach(int x in new[]{347,825,1337}){
                for(int i=0;i<(x==825?5:4);i++){
                    int y=(x==825?178:260)+(int)Math.Round(i*154.4);
                    int dark=0,ink=0;
                    for(int v=2;v<22;v++)for(int u=0;u<145;u++){
                        int z=gray[(y+v)*w+x+u];
                        if(z<98)dark++;
                        else if(z>147)ink++;
                    }
                    if(dark>895&&ink>43)aligned.Add((x,y,145));
                }
            }
            if(aligned.Count>=2)samples=aligned;
        }
        // A second PC layout leaves a narrow margin around the entire
        // squad. Test both grids against the *bottom edges* of the printed
        // strips, independent of the operators. A tie keeps the default.
        var compact=new List<(int x,int y,int width)>();
        int normalFit=0,compactFit=0;
        int Contrast(int x,int y){
            int hits=0;
            for(int u=5;u<137;u++){
                int end=(y+26)*w+x+u;
                if(gray[end-4*w]<110&&gray[end+5*w]>117)hits++;
            }
            return hits;
        }
        foreach(int x in new[]{347,825,1337})for(int i=0;i<(x==825?5:4);i++){
            int y=(x==825?178:260)+(int)Math.Round(i*154.4);
            int ax=x==347?357:x==825?825:1323;
            int ay=(int)Math.Round(450+(y-450)*.970);
            if(Contrast(x,y)>59)normalFit++;
            if(Contrast(ax,ay)>59)compactFit++;
            int ink=0,dark=0;
            for(int v=2;v<22;v++)for(int u=0;u<142;u++){
                int z=gray[(ay+v)*w+ax+u];
                if(z<98)dark++;
                else if(z>147)ink++;
            }
            if(dark>895&&ink>43)compact.Add((ax,ay,142));
        }
        int right=0;
        for(int i=0;i<4;i++){
            int y=260+(int)Math.Round(i*154.4);
            int edge=0;
            for(int v=5;v<21;v++){
                int last=(y+v)*w+1475;
                if(gray[last-5]<100&&gray[last+9]>130)edge++;
            }
            if(edge>10)right++;
        }
        bool inset=compact.Count>=3&&(right>=2||compactFit>=3&&compactFit>=normalFit+2);
        if(inset)samples=compact;
        // Another viewport keeps the playfield full width while the cards
        // use 90 percent spacing. Require multiple bottom edges on distinct
        // columns and several dark-to-light transitions at the right border.
        var small=new List<(int x,int y,int width)>();
        int smallFit=0,ends=0;
        foreach(int x in new[]{389,820,1281})for(int i=0;i<(x==820?5:4);i++){
            int bottom=(x==820?229:303)+i*139;
            int black=0,white=0,edge=0;
            for(int v=bottom-20;v<bottom-3;v++){
                if(gray[v*w+x+137]<105&&gray[v*w+x+150]>125)edge++;
                for(int u=x;u<x+132;u++){
                    int shade=gray[v*w+u];
                    if(shade<98)black++;
                    else if(shade>147)white++;
                }
            }
            if(black<710||white<35)continue;
            if(edge>11)ends++;
            if(Contrast(x,bottom-26)>59)smallFit++;
            small.Add((x,bottom-24,132));
        }
        bool narrow=smallFit>=3&&smallFit>=Math.Max(normalFit,compactFit)+1&&ends>=3&&small.Select(a=>a.x).Distinct().Count()>=2;
        if(narrow)samples=small;
        // Widescreen squad strips can use the standard row spacing while
        // the two outside columns spread towards the screen edges. Look for
        // the actual end of the right column, before reading any names.
        bool outerLayout=false;
        if(!narrow&&!inset&&normalFit>=3){
            var outer=new List<(int x,int y,int width)>();
            int lastEdges=0;
            foreach(int x in new[]{323,824,1362})for(int i=0;i<(x==824?5:4);i++){
                int y=(x==824?181:263)+(int)Math.Round(i*154.4);
                int black=0,white=0,edge=0;
                for(int row=y+2;row<y+23;row++){
                    if(x==1362&&gray[row*w+1518]<102&&gray[row*w+1534]>123)edge++;
                    for(int u=x;u<x+151;u++){
                        int grayness=gray[row*w+u];
                        if(grayness<98)black++;
                        else if(grayness>147)white++;
                    }
                }
                if(black<935||white<40)continue;
                if(edge>=14)lastEdges++;
                outer.Add((x,y,151));
            }
            outerLayout=lastEdges>=2&&outer.Select(a=>a.x).Distinct().Count()>=2;
            if(outerLayout)samples=outer;
        }
        // Match the actual end of a name bar. A 16:9 capture may keep
        // the full stage but push the left column 20 pixels to the left.
        // A squad with only three cards has no right column to vote for it.
        if(!narrow){
            var aligned=new List<(int x,int y,int width)>();
            foreach(int center in new[]{502,991,1498})for(int i=0;i<(center==991?5:4);i++){
                int y=(center==991?178:260)+(int)Math.Round(i*154.4);
                int best=0,rightEnd=0;
                for(int x=center-37;x<=center+40;x++){
                    int count=0;
                    for(int v=2;v<20;v++){
                        int p=(y+v)*w+x;
                        if(gray[p-7]<105&&gray[p-16]<105&&gray[p+11]>128&&gray[p+17]>135)count++;
                        if(gray[p-3]<112&&gray[p+5]>120)count++;
                    }
                    if(count>best){best=count;rightEnd=x;}
                }
                if(best<24)continue;
                int ink=0,dark=0;
                for(int v=1;v<22;v++)for(int x=rightEnd-162;x<rightEnd-18;x++){
                    int value=gray[(y+v)*w+x];
                    if(value>=125)ink++;if(value<103)dark++;
                }
                if(dark>880&&ink>38)aligned.Add((rightEnd-163,y-1,148));
            }
            // A dim footer can imitate the margins of an inset. Require two
            // repeated edges outside the compact right border to override it.
            bool wideEdge=aligned.Count(a=>a.x>=1347)>=2;
            if((!inset||wideEdge)&&aligned.Count>=2&&aligned.Count>=samples.Count-1&&
               aligned.Any(a=>aligned.Count(z=>Math.Abs(a.x-z.x)<6)>=2)){
                inset=false;samples=aligned;normalFit=Math.Max(normalFit,samples.Count);
            }
        }
        if(samples.Count<2)return baseRead;
        for(int i=0;i<samples.Count;i++){
            var s=samples[i];
            samples[i]=(s.x,s.y,InkSpan(gray,w,s.x,s.y,s.width));
        }
        const int cols=4,cw=272,ch=64;
        int aw=cw*cols,ah=ch*samples.Count;
        var buf=new byte[aw*ah];Array.Fill(buf,(byte)255);
        int[] cuts={105,132,156,177};
        for(int i=0;i<samples.Count;i++){
            var region=samples[i];
            for(int v=0;v<cols;v++){
                for(int y=0;y<(narrow?38:44);y++)for(int x=0;x<region.width*1.65;x++){
                    int src=(region.y+(int)(y/1.65))*w+region.x+(int)(x/1.65);
                    if(gray[src]>cuts[v])buf[(i*ch+8+y)*aw+v*cw+8+x]=0;
                }
            }
        }
        var canvas=BitmapSource.Create(aw,ah,96,96,PixelFormats.Gray8,null,buf,aw);canvas.Freeze();
        var reading=await LocalVision.Read(canvas).ConfigureAwait(false);
        var found=new List<string>();
        var positions=new List<SquadEvidence.Label>();
#if TIDE_STUDY_PREVIEW || TIDE_ROSTER_DIAGNOSTICS
        var details=new List<string>{$"layout {normalFit}/{compactFit} {inset} {right} {smallFit} {ends} {narrow} {outerLayout}"};
#endif
        for(int i=0;i<samples.Count;i++){
            var raw=reading.Where(b=>(int)((b.y+b.h/2)/ch)==i).GroupBy(b=>(int)((b.x+b.w/2)/cw))
                .Select(g=>Clean(string.Concat(g.OrderBy(b=>b.x).Select(b=>b.text))).TrimStart('=','一','－','·','•')).ToArray();
            var row=raw.Where(BossGuide.Actors.ContainsKey).GroupBy(n=>n).OrderByDescending(g=>g.Count()).ToArray();
            string read="";
            if(row.Length>0&&(row.Length==1||row[0].Count()>row[1].Count())&&(row[0].Count()>=2||row[0].Key.Length>=2))
                read=row[0].Key;
            var r=samples[i];
            // The spinning diamond can touch the bottom-left corner.
            bool underBanner=shaded&&r.y is >=792 and <=800&&r.x is >=810 and <=833&&r.width>=15;
            int leftCut=underBanner?3:0,bandHeight=underBanner?20:narrow?23:26;
            int start=r.x+leftCut,span=r.width-leftCut;
            var vote=await SquadLabels.Compare(gray,w,start,r.y,span,bandHeight).ConfigureAwait(false);
            if(read=="")vote=await FinePrint(gray,w,start,r.y,span,bandHeight,vote);
            read=FullLabel(read,read==""?0:row[0].Count(),vote);
            if(read=="阿米娅"&&vote.Name==read&&vote.Score>=.62&&vote.Gap>=.09){
                string option=AmiyaForm(gray,w,r.x,r.y,narrow?.9:inset?.97:1);
                if(BossGuide.Actors.ContainsKey(option))read=option;
            }
            if(read!=""){
                found.Add(read);
                positions.Add(new(SquadGlyph.Slot(r.x,r.y),read));
            }
#if TIDE_STUDY_PREVIEW || TIDE_ROSTER_DIAGNOSTICS
            details.Add($"{r.x},{r.y}/{r.width} {string.Join('/',raw)} >{vote.Name} {vote.Score} {vote.Gap} {vote.Runner}");
#endif
        }
        var names=found.Distinct().ToArray();
        var result=names.Length>=2?new Result("编队",names,true){
            Positions=positions.ToArray(),
            Expected=RosterCount(words,width,height),
            Strips=samples.Count<=13&&(inset||narrow||normalFit>=3)?samples.Count:null
        }:baseRead;
#if TIDE_STUDY_PREVIEW || TIDE_ROSTER_DIAGNOSTICS
        return result with{Details=details.ToArray()};
#else
        return result;
#endif
    }

    // All three Amiya forms have the same printed name. Read a suggestion
    // from the class mark only on a fitted squad row. The medic mark has
    // strokes in both directions, the guard mark is a narrow diagonal.
    // The caster's third skill occupies a space left blank by both others.
    internal static string AmiyaForm(byte[] image,int stride,int left,int top,double scale){
        int cx=left-(int)Math.Round(231*scale),cy=top-(int)Math.Round(88*scale);
        int r=(int)Math.Round(19*scale);
        if(stride<=0||scale is <.85 or >1.05||cx<r||cy<r||
           left+154>stride||top+1>image.Length/stride)return "阿米娅";
        int dark=0,total=0;
        for(int dy=-51;dy<-24;dy++)for(int dx=107;dx<144;dx++){
            int p=(top+(int)Math.Round(dy*scale))*stride+left+(int)Math.Round(dx*scale);
            if(image[p]<93)dark++;
            total++;
        }
        if(dark<total*.85)return "阿米娅";
        double n=0,u=0,v=0,uu=0,vv=0,uv=0;
        for(int j=-r;j<=r;j++)for(int i=-r;i<=r;i++){
            if(image[(cy+j)*stride+cx+i]<152)continue;
            n++;u+=i;v+=j;uu+=i*i;vv+=j*j;uv+=i*j;
        }
        double size=n/(scale*scale);
        if(size is <114 or >562||Math.Abs(u)>n*6||Math.Abs(v)>n*6)return "阿米娅";
        double gap=Math.Sqrt((uu-u*u/n)*(vv-v*v/n));
        if(gap<100)return "阿米娅";
        double corr=(uv-u*v/n)/gap;
        if(size>=286&&Math.Abs(corr)<.27)return "医疗阿米娅";
        if(size<=330&&corr>.91)return "近卫阿米娅";
        return "阿米娅";
    }
    // An isolated cursor, star or skill graphic above the end of the
    // actual name should not be glued to the last glyph. Cut only after a
    // long empty interval in the printed midline, never between characters.
    static int InkSpan(byte[] g,int stride,int x,int y,int width){
        int last=-1;
        for(int u=0;u<width;u++){
            int hits=0;
            for(int v=3;v<=19;v++)if(g[(y+v)*stride+x+u]>=123)hits++;
            if(hits<2)continue;
            if(last>=13&&u-last>=12)return Math.Min(width,last+5);
            last=u;
        }
        return last>=13?Math.Min(width,last+5):width;
    }
    // At low scale, captures blur the inner strokes of one- and two-glyph
    // names. Vote again on mild local contrast in the lettering band.
    // Never break a tie in favour of a different name.
    static async Task<SquadLabels.Vote> FinePrint(byte[] pixels,int stride,int x,int y,int width,int height,SquadLabels.Vote basic){
        if(basic.Score<.55||basic.Gap>=.12||basic.Name.Length>4||
           width<8||height<10||x<2||x+width+2>stride||y<2||y+height+2>pixels.Length/stride)return basic;
        var ink=new byte[width*height];
        for(int j=0;j<height;j++)for(int i=0;i<width;i++){
            int p=(y+j)*stride+x+i;
            int other=pixels[p-1]+pixels[p+1]+pixels[p-stride]+pixels[p+stride];
            int wide=pixels[p-2]+pixels[p+2]+pixels[p-2*stride]+pixels[p+2*stride];
            int z=pixels[p];
            ink[j*width+i]=(byte)Math.Clamp(3*z-(other+wide)/4,0,255);
        }
        var finer=await SquadLabels.Compare(ink,width,0,1,width,height-2).ConfigureAwait(false);
        if(finer.Name!=basic.Name||finer.Score<.62||finer.Gap<=basic.Gap)return basic;
        if(finer.Score>=.74&&finer.Gap is >=.06 and <.105&&basic.Score>=.69){
            // Compare a narrower text band. Both preceding readings must
            // agree on the name. No relaxed acceptance threshold here.
            var cropped=await SquadLabels.Compare(ink,width,0,2,width,height-5).ConfigureAwait(false);
            if(cropped.Name==finer.Name&&cropped.Score>=.70&&cropped.Gap>finer.Gap)return cropped;
        }
        return finer;
    }
    static async Task<string[]> TicketWords(byte[] g,int w,List<(int x,int y,int width)> bars,List<string>? details){
        if(bars.Count<2)return Array.Empty<string>();
        const int cw=296,ch=68;
        int[] cut={101,123,145,169};
        int width=cw*cut.Length,height=ch*bars.Count;
        var outp=new byte[width*height];Array.Fill(outp,(byte)255);
        for(int n=0;n<bars.Count;n++){
            var (x,y,len)=bars[n];
            for(int i=0;i<cut.Length;i++)for(int v=0;v<46;v++)for(int u=0;u<len*1.80;u++)
                if(g[(y+(int)(v/1.92))*w+x+(int)(u/1.80)]>=cut[i])
                    outp[(n*ch+8+v)*width+i*cw+8+u]=0;
        }
        var picture=BitmapSource.Create(width,height,96,96,PixelFormats.Gray8,null,outp,width);picture.Freeze();
        var words=await LocalVision.Read(picture).ConfigureAwait(false);
        var hits=new List<string>();
        for(int n=0;n<bars.Count;n++){
            var (x,y,len)=bars[n];
            var lines=words.Where(b=>(int)((b.y+b.h/2)/ch)==n)
                .GroupBy(b=>(int)((b.x+b.w/2)/cw))
                .Select(group=>Clean(string.Concat(group.OrderBy(b=>b.x).Select(b=>b.text))).TrimStart('=','一','－','·','•'))
                .Where(BossGuide.Actors.ContainsKey).GroupBy(s=>s).OrderByDescending(k=>k.Count()).ToArray();
            var vote=await SquadLabels.Compare(g,w,x,y,len,24).ConfigureAwait(false);
            vote=await FinePrint(g,w,x,y,len,24,vote);
            bool unambiguous=lines.Length>0&&(lines.Length==1||lines[0].Count()>lines[1].Count());
            string read=unambiguous&&lines[0].Count()>=2?lines[0].Key:"";
            if(vote.Score>=.61&&vote.Gap>=.105)read=FullLabel(read,read==""?0:lines[0].Count(),vote);
            else if(unambiguous&&vote.Name==lines[0].Key&&vote.Score>=.44)read=vote.Name;
            if(read!="")hits.Add(read);
#if TIDE_ROSTER_DIAGNOSTICS
            var wordsHere=words.Where(b=>(int)((b.y+b.h/2)/ch)==n).Select(b=>b.text);
            details?.Add($"{x},{y}/{len} {string.Join('/',wordsHere)} >{vote.Name} {vote.Score} {vote.Gap} {vote.Runner}");
#endif
        }
        return hits.Distinct().ToArray();
    }
    // A voucher may be horizontally scrolled. Locate the right edge of
    // each dark card independently and never treat visible offers as hires.
    static async Task<Result> ReadTicket(BitmapSource image,Result fallback){
        const int w=1600,h=900;
        var scale=new ScaleTransform((double)w/image.PixelWidth,(double)h/image.PixelHeight);
        var resized=new TransformedBitmap(image,scale);
        var plane=new FormatConvertedBitmap(resized,PixelFormats.Gray8,null,0);
        var g=new byte[w*h];plane.CopyPixels(g,w,0);
        var boxes=new List<(int x,int y)>();
        foreach(int y in new[]{232,402,574,744}){
            var dark=new int[w];var light=new int[w];
            for(int x=535;x<w;x++)for(int j=-7;j<=5;j++){
                byte z=g[(y+j)*w+x];
                if(z<90)dark[x]++;
                if(z>137)light[x]++;
            }
            int start=0;
            for(int x=590;x<w-22;x++){
                bool edge=light[x+12]>=11&&dark[x-12]>=10&&light[x+21]>=11&&dark[x-18]>=10;
                if(edge){if(start==0)start=x;continue;}
                if(start==0)continue;
                if(x-start is >=15 and <=26)boxes.Add(((start+x-1)/2,y));
                start=0;
            }
        }
        if(boxes.Count is <2 or >18)return fallback;
        // A scroll can put the third column's right edge just outside the
        // window while all of its names are still visible. Only extend a
        // repeated row pitch, and require an intact dark strip and end gap.
        var extend=new List<(int x,int y)>();
        foreach(var row in boxes.GroupBy(q=>q.y)){
            var line=row.OrderBy(q=>q.x).ToArray();
            if(line.Length<2)continue;
            int x=line[^1].x,gap=x-line[^2].x,end=x+gap,y=row.Key;
            if((Math.Abs(gap-467)>6&&Math.Abs(gap-490)>6)||end<w-20||end>w+13)continue;
            if(boxes.Count(p=>Math.Abs(x-p.x)<7)<2)continue;
            int ink=0,dark=0,tail=0;
            for(int i=y-10;i<=y+7;i++)for(int u=end-162;u<end-14;u++){
                int value=g[i*w+u];
                // Selection puts a translucent blue veil over the letters.
                if(value>123)ink++;
                if(value<110)dark++;
                if(u>end-23&&value>122)tail++;
            }
            if(ink>47&&dark>820&&tail<=5)extend.Add((end,y));
        }
        if(extend.Count>=2)boxes.AddRange(extend);
        var bars=new List<(int x,int y,int width)>();
        int anchor=boxes.Min(b=>b.x);
        foreach(var card in boxes.OrderBy(b=>(b.x-anchor+32)/64).ThenBy(b=>b.y)){
            if(!boxes.Any(other=>Math.Abs(other.x-card.x)<7&&other.y!=card.y||
                Math.Abs(Math.Abs(other.x-card.x)-467)<7||Math.Abs(Math.Abs(other.x-card.x)-490)<7))continue;
            int left=card.x-164,top=card.y-13;
            bars.Add((left,top,InkSpan(g,w,left,top,150)));
        }
        List<string>? details=null;
#if TIDE_ROSTER_DIAGNOSTICS
        details=new();
#endif
        var hits=await TicketWords(g,w,bars,details).ConfigureAwait(false);
        var result=new Result("招募列表",hits.Concat(fallback.Names).Distinct().Take(20).ToArray(),false);
#if TIDE_ROSTER_DIAGNOSTICS
        return result with{Details=details.ToArray()};
#else
        return result;
#endif
    }
}
