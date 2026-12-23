namespace Tide;

// Normal battle camera, 16:9. Each rule has its own landmark check; never classify a
// missing feature simply by choosing a default variant. No frame is persisted.
internal sealed partial class VariantSight {
    const int W=854,H=480;
    readonly byte[] pixels;
    VariantSight(BitmapSource source){
        BitmapSource image=source;
        if(image.PixelWidth!=W||image.PixelHeight!=H)
            image=new TransformedBitmap(image,new ScaleTransform((double)W/image.PixelWidth,(double)H/image.PixelHeight));
        if(image.Format!=PixelFormats.Bgra32)image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        pixels=new byte[W*H*4];image.CopyPixels(new Int32Rect(0,0,W,H),pixels,W*4,0);
    }
    static readonly (int x,int y)[] Bases={(139,214),(522,214),(332,267),(460,267),(339,156),(639,156),(540,392)};
    static readonly int[] Fronts=Enumerable.Range(0,4).Select(dir=>{
        var lines=SamiVariants.Walls.Select((k,i)=>(p:SamiVariants.At(k),i))
            .GroupBy(t=>t.p[dir<2?0:1]);
        return lines.Select(line=>line.OrderBy(t=>(dir%2==0?1:-1)*t.p[dir<2?1:0]).First())
            .Aggregate(0,(m,t)=>m|(1<<t.i));
    }).ToArray();
    internal static int Wind(int damaged){
        if(System.Numerics.BitOperations.PopCount((uint)damaged)<3)return -1;
        int pick=-1;
        for(int i=0;i<4;i++){
            if((damaged&~Fronts[i])!=0)continue;
            if(pick>=0)return -1;
            pick=i;
        }
        return pick;
    }
    int Count(int x,int y,int w,int h,Func<int,int,int,bool> condition,int stride=1){
        int n=0;
        for(int j=y;j<y+h;j+=stride)
        for(int i=x;i<x+w;i+=stride){
            int p=(j*W+i)*4;
            if(condition(pixels[p+2],pixels[p+1],pixels[p]))n++;
        }
        return n;
    }
    int Avg(int x,int y,int w,int h,int channel=2){
        int n=0;
        for(int j=y;j<y+h;j++)
        for(int i=x;i<x+w;i++)n+=pixels[(j*W+i)*4+channel];
        return n/(w*h);
    }
    int Door(int x,int y,int w,int h)=>Count(x,y,w,h,(r,g,b)=>b>144&&b-r>38&&g>100);
    int hudTop;
    bool padded;
    bool Active(bool snow)=>Count(327,6+hudTop,32,26,(r,g,b)=>r-b>85&&r>136)>95&&
        Count(451,9+hudTop,24,23,(r,g,b)=>b-r>56&&b>118)>16&&
        Count(451,9+hudTop,24,23,(r,g,b)=>Math.Min(r,Math.Min(g,b))>157)>75&&
        // Bright snow fills the middle of 呼吸. Check the lettering in PAUSE
        // there instead of rejecting the board based on white pixel count.
        (snow?Count(372,215,6,49,(r,g,b)=>Math.Min(r,Math.Min(g,b))>222)<72||
              Count(391,215,6,49,(r,g,b)=>Math.Min(r,Math.Min(g,b))>222)<75:
              Count(321,215+hudTop/2,213,49,(r,g,b)=>Math.Min(r,Math.Min(g,b))>207,2)<505);
    internal static VariantSample? Read(BitmapSource src,string id){
        if(src.PixelHeight<448||Math.Abs(src.PixelWidth/(double)src.PixelHeight-16d/9)>.018)return null;
        try{
            var v=new VariantSight(src);
            // A narrow emulator bar displaces the HUD. Only compensate on
            // levels tested with this camera, using an independent bottom edge.
            if(id is "ro3_b_6_b" or "ro3_b_1_b" or "ro3_n_5_6" or "ro3_e_5_6" or "ro3_e_4_7" or "ro3_n_4_7"){
                for(int y=4;y<42;y++){
                    if(v.Count(451,y,24,1,(r,g,b)=>Math.Min(r,Math.Min(g,b))>169) is <7 or >18)continue;
                    if(y>=17)v.hudTop=y-9;
                    break;
                }
            }
            if(v.hudTop!=0&&id!="ro3_b_6_b"){
                int pad=0;
                while(pad<36&&v.Count(20,H-pad-1,W-40,1,(r,g,b)=>Math.Max(r,Math.Max(g,b))<36,5)>=153)pad++;
                if(pad<5||pad>=36||Math.Abs(pad-v.hudTop)>12)return null;
                v=new VariantSight(new CroppedBitmap(BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,v.pixels,W*4),
                    new Int32Rect(0,v.hudTop,W,H-v.hudTop-pad))){padded=true};
            }
            if(!v.Active(id=="ro3_b_1_b"))return null;
            if(id!=""&&SamiVariants.Find(id)==null)return null;
            var result=id==""||id==SamiVariants.Sand?v.Sand():v.Other(id);
            if(result!=null&&v.hudTop==0&&!v.padded)v.Features(result);
            return result;
        }catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or NotSupportedException or System.Runtime.InteropServices.COMException){
            return null;
        }
    }
    // A blue health strip must start near the left rim of the obstacle, not on
    // the high tile above it, the low tile below it or the deployment cards.
    bool Strip(int x,int y){
        for(int j=y-4;j<=y+4;j++){
            int run=0;
            for(int i=x-31;i<=x+24;i++){
                int p=(j*W+i)*4;
                int b=pixels[p],g=pixels[p+1],r=pixels[p+2];
                if(g-r>=22&&b-r>17&&g>110&&b>98){
                    run++;
                    if(run>=8&&i-run<=x-13)return true;
                }else run=0;
            }
        }
        return false;
    }
    VariantSample? Sand(){
        if(Door(742,125,98,89)<132||Count(100,75,660,295,(r,g,b)=>r-b>54&&r>145&&g>103&&r>g&&g>b,6)<2830)return null;
        int hurt=0,fallen=0,braced=0;
        for(int i=0;i<Bases.Length;i++){
            var (x,y)=Bases[i];
            int m=1<<i;
            int crown=Avg(x-5,y-56,17,13),face=Avg(x-8,y-27,20,16);
            int tone=face-Avg(x-8,y-27,20,16,0);
            if(Strip(x,i is 4 or 5?165:y)&&crown>157&&face<213){hurt|=m;continue;}
            // At F10 the lower half can be darkened by a moving environmental
            // effect. The exposed floor leaves a level sand-coloured band across
            // the upper half; a standing wall has a light cap on just one side.
            bool flat=false;
            if(i==5&&crown is >164 and <203){
                var band=Enumerable.Range(0,5).Select(k=>Avg(617+10*k,106,10,8)).ToArray();
                flat=band.Min()>170&&band.Max()<201&&band.Max()-band.Min()<16&&Avg(623,106,32,8,0)<136;
            }
            if(flat||(face>209||i is 4 or 5&&face>198)&&crown<face-14&&tone>=55&&tone<149){
                fallen|=m;continue;
            }
            // The reinforced model has a desaturated triangular rivet below a
            // straight darker cap. Warm sand veiling an ordinary wall has neither.
            int rim=y-(i==6?23:i>=4?35:40);
            int iron=Count(x-15,rim-4,34,14,(r,g,b)=>r-b<40&&Math.Abs(g-b)<35&&b>80&&r>=94);
            int edge=Enumerable.Range(rim-3,8).Min(j=>Avg(x-12,j,26,2));
            bool badge=i==6?Count(x-3,366,18,15,(r,g,b)=>r-b<52&&b>84)>=22:iron is >=9 and <=154;
            if(badge&&crown>195&&face is >143 and <209&&tone is >36 and <116&&
                crown-edge>=50&&(i==6||face-edge>=18))braced|=m;
        }
        int support=SandSupport(out var conflict);
        return new(SamiVariants.Sand,Wind(hurt),support,hurt,fallen,braced){Conflict=conflict};
    }
    int Fan(int x,int y)=>Count(x-15,y-14,31,29,(r,g,b)=>g>91&&b>r+3&&b-r<49);
    int Beacon(int[] xs,int y){
        int result=-1;
        for(int i=0;i<xs.Length;i++){
            int x=xs[i];
            int lamp=Count(x-7,y-6,12,13,(r,g,b)=>r-b>74&&r>158&&g>74&&r>g+9);
            if(lamp<6||lamp>113)continue;
            int post=Enumerable.Range(x-8,17).Max(k=>Count(k,y+8,2,29,(r,g,b)=>r<87&&g<85&&b<90));
            if(post<33)continue;
            if(result>=0)return -1;
            result=i;
        }
        return result;
    }
    VariantSample? Other(string id){
        switch(id){
            case "ro3_n_2_2":case "ro3_e_2_2":
                if(Door(623,123,90,98)<270||Fan(201,137)<350||Fan(360,345)<350)return null;
                int top=Fan(603,184),bottom=Fan(680,290);
                return new(id,top>380&&bottom<130?0:bottom>380&&top<130?1:-1);
            case "ro3_n_5_6":case "ro3_e_5_6":
                if(Door(106,145,102,98)<330)return null;
                return new(id,Beacon(new[]{366,428,549},98),Beacon(new[]{358,427,496},203));
            default:return Objects(id);
        }
    }
    bool ShieldAt(int x,int y){
        // A narrow blue visor on dark armour with a separate yellow insignia.
        int blue=Count(x-26,y-16,52,39,(r,g,b)=>b>135&&b-r>53&&b-g>10);
        if(blue is <36 or >225)return false;
        if(Count(x-26,y+4,52,19,(r,g,b)=>r-b>50&&r>120&&g>72)<8)return false;
        // Deployed units also have a blue bar and can stand over yellow grass.
        // The visor glows cobalt across multiple rows. The bar is thin cyan.
        if(Avg(x-10,y+6,17,14,1)>=92)return false;
        bool prior=false;
        for(int j=y-6;j<=y+7;j++){
            bool visor=Count(x-22,j,44,1,(r,g,b)=>b>135&&b-r>53&&b-g>44&&g<156)>=8;
            if(visor&&prior)return true;
            prior=visor;
        }
        return false;
    }
    VariantSample? Objects(string id){
        if(id is "ro3_b_6" or "ro3_b_6_b"){
            int minimum=id=="ro3_b_6_b"?465:585;
            if(Door(335,155,74,76)<minimum||Door(448,155,74,76)<minimum)return null;
            if(id=="ro3_b_6"){
                bool b8=ShieldAt(485,353),h6=ShieldAt(376,81);
                if(b8||h6)return new(id,b8==h6?-1:b8?1:2);
                // Only return the neutral arrangement on the standard unobstructed
                // camera. Presence is never inferred from a shadow over one slot.
                bool low=Avg(470,333,31,41,1) is >=31 and <=47&&Count(470,333,31,41,(r,g,b)=>g>99)<16;
                bool high=Avg(362,52,31,41,1) is >=76 and <=102&&Avg(362,52,31,41,0) is >=93 and <=121;
                return new(id,low&&high?0:-1);
            }
            return Sentinel(id);
        }
        if(id=="ro3_b_1_b")return Rubble(id);
        if(id is "ro3_e_4_7" or "ro3_n_4_7")return Restriction(id);
        return null;
    }
}
