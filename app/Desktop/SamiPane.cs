namespace Tide;

// The drawer is independently anchored. Its title repeats a real stage name
// but is not a map caption. Never infer the selected stage from the left.
internal static class SamiPane {
    internal readonly record struct Flag(int X,int Y,int Size,bool Urgent);
    // A coloured vertical stripe, dark card and white combat emblem must
    // agree in the original image. Do not use full-frame colour totals.
    internal static Flag? Locate(BitmapSource frame){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(h<450||Math.Abs((double)w/h-16d/9)>.022)return null;
        int x0=(int)(.607*w),y0=(int)(.035*h);
        int width=(int)(w*.98)-x0,height=(int)(h*.34)-y0;
        var raw=new byte[4*width*height];
        if(frame.Format!=PixelFormats.Bgra32&&frame.Format!=PixelFormats.Pbgra32&&frame.Format!=PixelFormats.Bgr32)
            frame=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
        frame.CopyPixels(new Int32Rect(x0,y0,width,height),raw,4*width,0);
        int Colour(int x,int y){
            int p=(x+y*width)*4;
            int b=raw[p],g=raw[p+1],r=raw[p+2];
            if(r>=146&&r-b>=55&&r-g>=45)return 1;
            if(b>=155&&b-r>=42&&b-g>=34&&r>=70)return 2;
            return 0;
        }
        bool Emblem(int x,int y,int size){
            int start=x+(int)(size*.52),end=x+(int)(size*1.83);
            if(end>=width||y+size>=height)return false;
            int dark=0,white=0,area=size*(end-start);
            for(int a=y;a<y+size;a++)for(int b=start;b<end;b++){
                int p=4*(b+a*width);
                int v=(raw[p]+2*raw[p+1]+raw[p+2])/4;
                if(v<106)dark++;
                if(v>176)white++;
            }
            return dark>=area*.34&&white>=area*.041&&white<=area*.53;
        }
        Flag? found=null;
        for(int x=0;x+x0<=.735*w;x++){
            int run=0,kind=0;
            for(int y=0;y<height;y++){
                int c=Colour(x,y);
                if(c!=kind){
                    if(kind!=0&&run>=h*.068&&run<=h*.112&&y-run+y0<h*.215&&Emblem(x,y-run,run)){
                        var f=new Flag(x+x0,y-run+y0,run,kind==1);
                        if(found is {} old){
                            if(old.Urgent!=f.Urgent||Math.Abs(old.X-f.X)>h*.019||Math.Abs(old.Y-f.Y)>h*.018)return null;
                            if(old.Size<f.Size)found=f;
                        }else found=f;
                    }
                    kind=c;run=0;
                }
                run++;
            }
        }
        return found;
    }
    // Only a repeated, exact name on the white title strip is eligible for
    // supplemental reading. A collapsed toast masks the text with its own
    // message, so the stage names below the map never break a tie here.
    static async Task<string?> Title(BitmapSource image,Flag f,HashSet<string> names){
        int start=f.X+(int)(2.07*f.Size),top=f.Y+(int)(.43*f.Size);
        int end=Math.Min(image.PixelWidth,f.X+(int)(5.93*f.Size)),bottom=f.Y+(int)(1.045*f.Size);
        if(end-start<48||bottom-top<12||bottom>image.PixelHeight)return null;
        var rect=new Int32Rect(start,top,end-start,bottom-top);
        var src=new FormatConvertedBitmap(new CroppedBitmap(image,rect),PixelFormats.Gray8,null,0);
        var data=new byte[rect.Width*rect.Height];src.CopyPixels(data,rect.Width,0);
        const int pitch=314,stride=pitch*4;
        var patch=new byte[stride*76];Array.Fill(patch,(byte)255);
        int scaled=Math.Min(284,(int)Math.Round(rect.Width*46d/rect.Height));
        for(int y=0;y<46;y++)for(int x=0;x<scaled;x++){
            byte v=data[(y*rect.Height/46)*rect.Width+x*rect.Width/scaled];
            int p=(y+12)*stride+x+11;
            patch[p]=(byte)(255-v);
            patch[p+pitch]=v>110?(byte)0:(byte)255;
            patch[p+2*pitch]=v>151?(byte)0:(byte)255;
            patch[p+3*pitch]=v>182?(byte)0:(byte)255;
        }
        var pixels=BitmapSource.Create(stride,76,96,96,PixelFormats.Gray8,null,patch,stride);pixels.Freeze();
        var words=await LocalVision.Read(pixels).ConfigureAwait(false);
        var votes=words.GroupBy(b=>(int)((b.x+.5*b.w)/pitch))
            .Select(g=>string.Concat(g.OrderBy(b=>b.x).Select(b=>b.text)).Replace(" ",""))
            .Where(names.Contains).GroupBy(t=>t).ToArray();
        return votes.Length==1&&votes[0].Count()>=2?votes[0].Key:null;
    }
    internal static async Task<Reading?> Filter(BitmapSource image,Reading r,string warning=""){
        if(!Catalog.Sami||r.Held!=null||r.Shop!=null||r.RosterCandidates?.Eligible==true||
            r.Width<=0||r.Height<=0||r.Tempo!=IceTempo.None||r.CoveredTitle||
            r.Width!=image.PixelWidth||r.Height!=image.PixelHeight||!SamiScale.LooksInset(image))return null;
        double X(Box b)=>(b.x+b.w*.5)/r.Width;
        double Y(Box b)=>(b.y+b.h*.5)/r.Height;
        bool central=r.Words.Any(b=>X(b) is >.23 and <.49&&Y(b) is >.13 and <.41&&b.text.Contains("抗干扰指数"))&&
            r.Words.Any(b=>X(b) is >.32 and <.57&&Y(b) is >.23 and <.55&&b.text.Contains("当前坍缩值"));
        var right=r.Words.Where(b=>X(b)>.63&&Y(b) is >.05 and <.85).ToArray();
        bool controls=right.Any(b=>Y(b) is >.30 and <.80&&
            (b.text.Contains("敌方情报")||b.text.Contains("出发前往")||b.text.Contains("出发湔往")||
            b.text=="地图"||b.text.Contains("附加条件")));
        // Compressed or narrow text often breaks a control into two words.
        // A dense body alone cannot select a stage or mask valid map lines.
        bool body=right.Count(b=>Y(b) is >.25 and <.69&&b.h<.038*r.Height&&b.text.Length>=2)>=3;
        if(!central&&!controls&&!body)return null;
        var names=Catalog.Stages.Select(s=>s.name).ToHashSet();
        string Label(Box b)=>SamiVision.Caption(b.text.Replace(" ",""));
        Reading Hide(string text)=>r with{
            Map=null,Glimpse=null,Frame=null,Match=null,Ambiguous=false,CoveredTitle=true,
            Event="",Prompt="",ScoutPanel=null,CommandMeter=null,
            Words=r.Words.Where(b=>!names.Contains(Label(b))).ToArray(),
            Message=warning+text+"，保留上次地图"};
        if(central)return Hide("抗干扰详情 · 收起面板后继续识图");
        if(r.Event!=""||r.Prompt!="")return null;
        if(Locate(image) is not {} f){
            // A toast or a partially refreshed HUD can split the stripe.
            // Two distinct drawer controls allow abstaining, never a guess.
            bool hidden=right.Any(b=>Y(b) is >.3 and <.7&&b.text.Contains("敌方情报"))&&
                right.Any(b=>Y(b)<.29&&b.text.Contains("勘察"))&&
                (r.Map==null||r.Map.nodes.All(n=>n.x<.64)&&r.Map.edges.All(e=>SamiLinks.IsVertical(r.Map,e)));
            return hidden?Hide("战前详情 · 收起提示后再读关名"):null;
        }
        // An intact horizontal path reaching into the drawer is contradictory.
        // Fall back to normal inspection rather than deleting a valid route.
        if(r.Map is {} map&&map.edges.Any(e=>!SamiLinks.IsVertical(map,e)&&
             e.Any(i=>i>=0&&i<map.nodes.Count&&map.nodes[i].x>f.X/(double)r.Width+.04)))return null;
        var band=right.Where(b=>b.x>f.X+f.Size*1.70&&b.x<f.X+f.Size*3.18&&
            b.y+b.h*.5>f.Y&&b.y+b.h*.5<f.Y+f.Size*1.13).ToArray();
        var titles=band.Where(b=>b.h>=f.Size*.26&&b.h<=f.Size*.63&&
             b.y+b.h*.5>f.Y+f.Size*.37&&names.Contains(Label(b))).DistinctBy(Label).ToArray();
        bool lower=band.Any(b=>Label(b) is "普通作战" or "作战");
        bool higher=band.Any(b=>Label(b) is "紧急作战" or "紧急");
        if(titles.Length>1||lower&&f.Urgent||higher&&!f.Urgent)
            return Hide("战前详情 · 标题或变体待确认");
        string? name=titles.Length==1?Label(titles[0]):null;
        if(name==null&&controls&&!band.Any(b=>b.text.Contains("坍缩")||b.text.Contains("范式")))
            name=await Title(image,f,names).ConfigureAwait(false);
        if(name==null)return Hide("战前详情 · 标题或变体待确认");
        var options=Catalog.Stages.Where(s=>s.name==name&&s.kind==(f.Urgent?"紧急":"普通")&&
             (r.Floor is 0 or 8||SamiMemory.InRegion(s,r.Floor))).ToArray();
        if(options.Length!=1)return Hide("战前详情 · 请核对关名和变体");
        var match=options[0];
        return r with{Map=null,Frame=null,Glimpse=null,Match=match,VerifiedSamiDetail=true,Ambiguous=false,CommandMeter=null,
            ScoutPanel=null,Message=warning+"战前详情 · "+match.Label+" · 保留上次地图"};
    }
}
