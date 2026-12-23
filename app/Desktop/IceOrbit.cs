namespace Tide;

// Propose one of three non-repeating stops. Two visible goal outlines anchor the camera.
// No enemy sprites, clock, or learned per-account parameters. Never infer a phase or open window.
internal static class IceOrbit {
    internal static readonly string[] Cells={"","H12","D12","B11"};
    internal sealed record Signals(int[] anchors,int[][] windows);
    internal static int Classify(Signals? s){
        if(s?.anchors is not {Length:8} a||s.windows is not {Length:3})return 0;
        if(a[0]<110||a[1]<80||a[2]<68||a[3]<85||a[4]<78||a[7]<52||a.Any(v=>v is <0 or >700))return 0;
        int found=0;
        for(int i=0;i<3;i++){
            var t=s.windows[i];if(t is not {Length:20}||t.Any(v=>v is <0 or >1071))return 0;
            // Top, left, centre, right, bottom. Require a dark outer ring and a blue/white/gold
            // highlight at its centre. Reject a plain purple field, screen-wide flash or two matches.
            if(t[0]+t[16]<=260||t[0]<70||t[9]<35||t[10]<16||t[3]+t[19]+t[11]<=38||
               t[6]+t[14]+t[10]<=57||t[1]+t[17]>=600||t[4]+t[12]<=38)continue;
            if(found!=0)return 0;
            found=i+1;
        }
        return found;
    }
    internal static Signals Measure(BitmapSource src){
        var counts=new int[8];
        var pixels=new byte[65*63*4];
        void Blue(int x,int offset){
            src.CopyPixels(new Int32Rect(x-28,168,56,50),pixels,56*4,0);
            for(int k=0;k<56*50;k++){
                int j=k*4,b=pixels[j],g=pixels[j+1],r=pixels[j+2];
                if(b>r+52&&b>150&&g>92&&b>g+22)counts[offset+(k%56)/14]++;
            }
        }
        int[] Window(int x,int y){
            var v=new int[20];
            src.CopyPixels(new Int32Rect(x-32,y-31,65,63),pixels,65*4,0);
            for(int k=0;k<65*63;k++){
                int col=k%65,row=k/65;
                if((row<21||row>=42)&&(col<7||col>=58))continue;
                int j=k*4,b=pixels[j],g=pixels[j+1],r=pixels[j+2];
                int start=row<21?0:row>=42?16:col<17?4:col<48?8:12;
                if(b<61&&g<45&&r<50)v[start]++;
                if(b>162&&b>g+43&&b>r+27)v[start+1]++;
                if(r>208&&g>202&&b>215)v[start+2]++;
                if(r>168&&g>123&&b<143&&r>b+60)v[start+3]++;
            }
            return v;
        }
        Blue(370,0);Blue(483,4);
        return new(counts,new[]{Window(664,67),Window(704,230),Window(670,335)});
    }
    // This is an optional suggestion. The selected stop only changes on an explicit click.
    internal sealed class Pair {
        int previous,progress=-1;
        long sample;
        bool verified;
        public int Suggestion{get;private set;}
        public void Clear(){previous=0;progress=-1;sample=0;verified=false;Suggestion=0;}
        public void Observe(int spot,IceTempo speed,(int done,int total)? count,long now){
            if(spot is <1 or >3||speed is not (IceTempo.Normal or IceTempo.Double)||
               count.HasValue&&(count.Value.total!=118||count.Value.done is <0 or >118)){
                Clear();return;
            }
            int p=count?.done??-1;
            bool near=now-sample is >=300 and <=5200;
            bool ok=p<0||progress<0||p>=progress;
            Suggestion=near&&spot==previous&&ok&&(verified||p>=0)?spot:0;
            previous=spot;sample=now;verified=p>=0;progress=p;
        }
    }
}
