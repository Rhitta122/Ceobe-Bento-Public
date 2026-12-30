namespace Tide;

// A visible opening hand is not a list of operators. These fields describe
// this frame only. No run ID, user decisions, balances or screenshots survive.
internal sealed record OpeningHand(string Phase,string?[] Slots,string Summary,int Rechecks=0,bool Obscured=false)
{
    internal const string Source="开局选项";
    const string Ticket="初始招募", Support="选择支援", Reward="收获培育成果", Combo="选择招募组合";
    static readonly string[] Types={"先锋","近卫","重装","狙击","术师","辅助","医疗","特种"};
    static readonly string[] Options={"未编号物","调查预付款","空间租赁","退行补偿","林间代步","巢寄生",
        "襁褓天马","襁褓骏鹰","襁褓巨龙","襁褓九头蛇","襁褓白泽","襁褓金乌"};

    static string Word(string text)=>text.Replace(" ","").Trim();
    internal static OpeningHand? Title(Box[] words,int w,int h){
        if(Catalog.Topic!="blackflow"||w<560||h<320||w/(double)h is <1.53 or >2.60)return null;
        // Keep a real list, popup or selected operator above the opening
        // layer. These controls never belong to the initial three cards.
        if(words.Any(b=>Word(b.text) is "放弃招募" or "确认招募" or "确认留存" or "留存这张招募券" or
            "选择助战" or "开始行动" or "已招募干员" or "获得干员" or "新干员"))return null;
        string? found=null;
        foreach(var b in words){
            double x=b.x+.5*b.w,y=b.y+.5*b.h;
            if(b.w<=0||b.h<=0||b.x<0||b.y<0||b.x+b.w>w+1||b.h/h is <.012 or >.066||
               Math.Abs((x-w*.5)/h)>.14||y/h is <.014 or >.085)continue;
            var name=Word(b.text);
            if(name is not (Ticket or Support or Combo or Reward))continue;
            if(found!=null)return null;
            found=name;
        }
        return found switch{
            Combo=>new(Combo,Array.Empty<string?>(),"选择招募组合 · 确认后再看初始券"),
            Reward=>new(Reward,Array.Empty<string?>(),"收获培育成果 · 请核对实际到账"),
            null when HiddenTitle(words,w,h)=>new(Ticket,Array.Empty<string?>(),"疑似初始券 · 请露出顶部标题",Obscured:true),
            null=>null,
            _=>new(found,Array.Empty<string?>(),found+" · 等卡面停稳再看")
        };
    }

    // Never accept a lone "招募" or a single portrait. A clipped title can
    // fence off operator names only with three distinct column anchors and
    // an explicit voucher sentence. The result is a hint, not an action.
    static bool HiddenTitle(Box[] boxes,int w,int h){
        bool sentence=false;
        int slots=0;
        foreach(var b in boxes){
            if(b.w<=0||b.h<=0||b.x<0||b.y<0||b.x+b.w>w+1||b.y+b.h>h+1)continue;
            double y=(b.y+b.h*.5)*480/h;
            if(y<86||y>264)continue;
            bool face=y<=142&&b.text.Contains("OPERATOR",StringComparison.OrdinalIgnoreCase);
            double x=(b.x+b.w*.5-w*.5)*480/h+(face?31:0);
            int k=(int)Math.Round(x/190);
            if(k is <-1 or >1||Math.Abs(x-k*190)>30)continue;
            if(!face){
                var label=Word(b.text);
                if(y is >=235 and <=264&&Types.Any(t=>label=="招募一个"+t+"干员"))sentence=true;
                else if(y is <191 or >234||!Types.Any(t=>label==t+"招募券"))continue;
            }
            slots|=1<<(k+1);
        }
        return slots==7&&sentence;
    }

    // Only inspect dark margins when a known central title appears unusually
    // low. The frame, HUD and all other readers keep their native coordinates.
    internal static (OpeningHand Hand,BitmapSource View,Box[] Words)? Framed(BitmapSource image,Box[] words){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(Catalog.Topic!="blackflow"||w<560||h<360||w/(double)h is <1.19 or >2.6||
           !words.Any(b=>(b.y+b.h*.5)/h is >=.067 and <=.178&&Math.Abs(b.x+b.w*.5-w*.5)<.14*h&&
            Word(b.text) is Ticket or Support or Combo or Reward))return null;
        if(StallReader.SymmetricInset(image) is not int top||top<6||h-2*top<320)return null;
        var local=words.Select(b=>new Box(b.text,b.x,b.y-top,b.w,b.h)).ToArray();
        if(Title(local,w,h-2*top) is not {} hand)return null;
        var cropped=new CroppedBitmap(image,new Int32Rect(0,top,w,h-2*top));
        cropped.Freeze();
        return(hand,cropped,local);
    }

    // Work on a transient, height-normalised strip. The central three cards
    // shrink about their own origin when the game UI scale changes.
    sealed class HandBand{
        readonly int width;
        readonly byte[] rgb;
        internal readonly double Center;
        internal HandBand(BitmapSource frame){
            double ratio=480d/frame.PixelHeight;
            BitmapSource view=frame;
            if(Math.Abs(ratio-1)>.001)view=new TransformedBitmap(frame,new ScaleTransform(ratio,ratio));
            if(view.Format!=PixelFormats.Bgra32)view=new FormatConvertedBitmap(view,PixelFormats.Bgra32,null,0);
            width=view.PixelWidth;Center=width*.5;
            rgb=new byte[width*4*305];
            view.CopyPixels(new Int32Rect(0,80,width,305),rgb,width*4,0);
        }
        internal bool Dark(int x,bool coupon){
            int dark=0,total=0;
            for(int y=187;y<326;y+=2)for(int u=x-62;u<x+62;u+=2){
                int i=((y-80)*width+u)*4;
                if((rgb[i]*29+rgb[i+1]*150+rgb[i+2]*77)<58*256)dark++;
                total++;
            }
            return dark>(coupon ? .62 : .50)*total;
        }
        // A subtitle, white lettering or the pointer can split a row of green.
        // Require a single connected outline instead of counting solid rows.
        internal int Button(int x,int column){
            const int stride=193;
            var ink=new bool[stride*83];
            for(int y=298;y<=378;y++)
            for(int u=x-95;u<=x+95;u++){
                int p=((y-80)*width+u)*4;
                if(rgb[p+1]-rgb[p+2]>60&&rgb[p+1]>93&&rgb[p]>28)
                    ink[(y-297)*stride+u-x+96]=true;
            }
            int found=0;
            var stack=new int[ink.Length];
            for(int n=stride;n<ink.Length-stride;n++){
                if(!ink[n])continue;
                int left=stride,right=0,top=83,bottom=0,size=1;
                ink[n]=false;stack[0]=n;
                for(int i=0;i<size;i++){
                    int p=stack[i],u=p%stride,y=p/stride;
                    left=Math.Min(left,u);right=Math.Max(right,u);
                    top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                    for(int dy=-stride;dy<=stride;dy+=stride)
                    for(int dx=-1;dx<=1;dx++){
                        int k=p+dy+dx;
                        if(ink[k]){ink[k]=false;stack[size++]=k;}
                    }
                }
                int w=right-left+1,h=bottom-top+1;
                if(left<=1||right>=191||top<=1||bottom>=81||
                   Math.Abs((left+right)*.5-96+column*(190-w*1.65))>10||
                   Math.Abs((top+bottom)*.5+297-(240+.9*w))>10||
                   h is <24 or >40||w is <90 or >133||w<2.95*h||w>3.95*h||
                   size<.42*w*h||size>.98*w*h)continue;
                if(found!=0)return 0;
                found=w;
            }
            return found;
        }
        // A portrait starts below the banner; a fading full-size voucher
        // does not. Without text this permits reading the *other* slots
        // only. It cannot identify an operator or assert a purchase.
        internal bool PortraitTop(int x,double scale){
            int half=(int)Math.Round(57*scale);
            int Y(int u,int y){
                int i=((y-80)*width+u)*4;
                return (rgb[i]*29+rgb[i+1]*150+rgb[i+2]*77)>>8;
            }
            for(int y=(int)(240-147*scale);y<=240-129*scale;y++){
                int contrast=0;
                for(int u=x-half;u<x+half;u++){
                    int under=Y(u,y+4);
                    if(under<81&&Y(u,y)-under>44)contrast++;
                }
                if(contrast>half*1.48&&Y(x-half-14,y+4)>87&&Y(x+half+14,y+4)>87)return true;
            }
            return false;
        }
    }

    // Mask adjacent card art and vertical dividers. Normalize only the
    // label bands belonging to active vouchers. Keep every slot separate.
    static BitmapSource? Labels(BitmapSource frame,double unit,bool[] active,double zoom){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        double scale=zoom/unit;
        int l=(int)Math.Round(w*.5-270*unit),y0=(int)Math.Round(h*.5-39*unit);
        int width=w-2*l, height=(int)Math.Round(64*unit);
        if(l<0||y0<0||width<1||height<1||y0+height>h)return null;
        var crop=new CroppedBitmap(frame,new Int32Rect(l,y0,width,height));crop.Freeze();
        var field=new TransformedBitmap(crop,new ScaleTransform(scale,scale));field.Freeze();
        var gray=new FormatConvertedBitmap(field,PixelFormats.Gray8,null,0);
        int fw=gray.PixelWidth,fh=gray.PixelHeight;
        var raw=new byte[fw*fh];gray.CopyPixels(raw,fw,0);
        int lane=(int)Math.Round(150*zoom),row=(int)Math.Round(44*zoom);
        var sheet=new byte[lane*row*6];
        Array.Fill(sheet,(byte)255);
        for(int slot=0;slot<3;slot++){
            if(!active[slot])continue;
            int middle=(int)Math.Round(.5*fw+zoom*192*(slot-1));
            for(int note=0;note<2;note++){
                int half=(int)Math.Round(zoom*(note==0?51:61));
                int dh=(int)Math.Round(zoom*(note==0?11:10));
                int y=(int)Math.Round((h*.5-y0)*scale+zoom*(note==0?-20:8));
                if(y-dh<0||y+dh>fh||middle-half<0||middle+half>fw)continue;
                for(int j=-dh;j<dh;j++)
                for(int u=-half;u<half;u++){
                    int value=raw[(y+j)*fw+middle+u];
                    sheet[((slot*2+note)*row+row/2+j)*lane+lane/2+u]=(byte)(255-value);
                }
            }
        }
        var view=BitmapSource.Create(lane,6*row,96,96,PixelFormats.Gray8,null,sheet,lane);
        view.Freeze();return view;
    }

    // Some pillarboxed recordings yield zero words even when the three
    // buttons remain intact. Restrict this extra read to that combination.
    internal static async Task<OpeningHand?> WideBlank(BitmapSource frame){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(Catalog.Topic!="blackflow"||h<330||w<720||w/(double)h is <2.0 or >2.6)return null;
        var band=new HandBand(frame);
        for(int i=-1;i<=1;i++){
            int x=(int)band.Center+190*i;
            if(!band.Dark(x,true)||band.Button(x,i)==0)return null;
        }
        double unit=h/480d;
        var region=new Int32Rect((int)Math.Round(w*.5-155*unit),(int)Math.Round(4*unit),
            (int)Math.Round(310*unit),(int)Math.Round(45*unit));
        var part=new CroppedBitmap(frame,region);part.Freeze();
        double scale=2/unit;
        var view=new TransformedBitmap(part,new ScaleTransform(scale,scale));view.Freeze();
        var local=await LocalVision.Read(view).ConfigureAwait(false);
        var names=local.Where(b=>Word(b.text)==Ticket&&Math.Abs((b.x+b.w*.5)/scale/unit-155)<64&&
            b.h/scale/unit is >6 and <29).ToArray();
        return names.Length==1?new(Ticket,Array.Empty<string?>(),"初始招募 · 等卡面停稳再看",1):null;
    }

    internal async Task<OpeningHand> Read(BitmapSource image,Box[] words){
        if(Phase==Combo||Obscured)return this;
        int w=image.PixelWidth,h=image.PixelHeight;
        double factor=h/480d;
        double X(Box b)=>(b.x+b.w*.5-w*.5)/factor;
        double Y(Box b)=>(b.y+b.h*.5-h*.5)/factor+240;
        if(Phase==Reward){
            var labels=words.Where(b=>Math.Abs(X(b))<=230&&Y(b) is >185 and <271)
                .Select(b=>Word(b.text)).Where(t=>t is "源石锭" or "希望").Distinct().ToArray();
            return labels.Length==0?this:new(Phase,labels,"培育成果 · "+string.Join("、",labels)+" · 核对到账");
        }
        bool ticket=Phase==Ticket;
        var band=new HandBand(image);
        var wanted=new bool[3];
        var faces=new bool[3];
        if(ticket){
            var buttons=Enumerable.Range(-1,3).Select(i=>band.Button((int)band.Center+190*i,i)).ToArray();
            var widths=buttons.Where(b=>b!=0).ToArray();
            bool Portrait(Box b)=>Y(b) is >86 and <146&&b.text.Contains("OPERATOR",StringComparison.OrdinalIgnoreCase);
            if(widths.Length==0)return words.Count(Portrait)>=2?
                new(Phase,Array.Empty<string?>(),"初始招募 · 未确认可用券，请核对画面"):this;
            if(widths.Max()-widths.Min()>6)return this;
            double scale=widths.Average()/116.5;
            if(scale is <.77 or >1.07)return this;
            for(int k=0;k<3;k++){
                int x=(int)Math.Round(band.Center+192*(k-1)*scale);
                if(buttons[k]>0){
                    if(!band.Dark(x,true))return this;
                    wanted[k]=true;
                }else{
                    faces[k]=words.Any(b=>Portrait(b)&&Math.Abs(X(b)-(192*(k-1)-31)*scale)<=25);
                    if(!faces[k]&&!band.PortraitTop(x,scale))return this;
                }
            }
            factor*=scale;
        }else{
            for(int k=0;k<3;k++){
                wanted[k]=band.Dark((int)band.Center+190*(k-1),false);
                if(!wanted[k])return this;
            }
        }

        var votes=Enumerable.Range(0,3).Select(_=>new Dictionary<string,int>()).ToArray();
        void Collect(string text,double x,double y,int bit){
            string label=Word(text);
            int k=(int)Math.Round(x/190)+1;
            if(k<0||k>2||!wanted[k]||Math.Abs(x-190*(k-1))>30)return;
            if(ticket){
                var name=Types.FirstOrDefault(t=>(y is >=191 and <=234&&label==t+"招募券")||
                    (y is >=235 and <=264&&label=="招募一个"+t+"干员"));
                if(name==null&&bit!=1&&y is >=206 and <=230)
                    name=Types.FirstOrDefault(t=>label.Length==5&&label.StartsWith(t+"招",StringComparison.Ordinal)&&label.EndsWith("券",StringComparison.Ordinal));
                if(name==null)return;
                label=name+"招募券";
            }else if(y is <249 or >328||!Options.Contains(label))return;
            votes[k][label]=votes[k].GetValueOrDefault(label)|bit;
        }
        foreach(var b in words)Collect(b.text,X(b),Y(b),1);
        int times=Rechecks;
        if(Enumerable.Range(0,3).Any(k=>wanted[k]&&votes[k].Count==0)){
            if(ticket){
                for(int pass=0;pass<2;pass++){
                    var sheet=Labels(image,factor,wanted,pass==0?2.75:3);
                    if(sheet==null)return this;
                    var local=await LocalVision.Read(sheet).ConfigureAwait(false);
                    times++;
                    foreach(var b in local){
                        int lane=(int)((b.y+.5*b.h)*6/sheet.PixelHeight);
                        if(lane<0||lane>5||Math.Abs((b.x+.5*b.w)/sheet.PixelWidth-.5)>.18||
                           b.y<lane*sheet.PixelHeight/6d||b.y+b.h>(lane+1)*sheet.PixelHeight/6d+1)continue;
                        Collect(b.text,190*(lane/2-1),lane%2==0?220:248,pass==0?2:4);
                    }
                }
            }else{
                int left=(int)Math.Round(w*.5-factor*311),y=(int)Math.Round(272*factor);
                int span=(int)Math.Round(622*factor),height=(int)Math.Round(87*factor);
                if(left<0||y<0||left+span>w||y+height>h)return this;
                var crop=new CroppedBitmap(image,new Int32Rect(left,y,span,height));crop.Freeze();
                foreach(double mag in new[]{2d,2.75}){
                    double scale=mag/factor;
                    var piece=new TransformedBitmap(crop,new ScaleTransform(scale,scale));piece.Freeze();
                    var local=await LocalVision.Read(piece).ConfigureAwait(false);
                    foreach(var b in local)Collect(b.text,(left+(b.x+b.w*.5)/scale-w*.5)/factor,
                        (y+(b.y+b.h*.5)/scale)/factor,times==0?2:4);
                    times++;
                }
            }
        }
        string?[] slots=new string?[3];
        for(int i=0;i<slots.Length;i++){
            if(votes[i].Count!=1)continue;
            var vote=votes[i].Single();
            if((vote.Value&1)==1||vote.Value==6)slots[i]=vote.Key;
        }
        if(!slots.Any(x=>x!=null))return this with{Rechecks=times};
        string Label(int i)=>slots[i] is {} label?(ticket?label[..^3]:label):faces[i]?"干员":"待核";
        return new(Phase,slots,(ticket?"初始券":"开局支援")+" · "+string.Join(" / ",Enumerable.Range(0,3).Select(Label)),times);
    }
}
