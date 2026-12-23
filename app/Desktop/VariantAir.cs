namespace Tide;

// Local contrast descriptors for the standard camera. No artwork, saved screenshots
// or player labels required. Locations are valid only after the HUD and exit checks.
internal sealed partial class VariantSight {
    sealed class Profile {
        public readonly int Step,Rows,Cols;
        public readonly double[] Coeff;
        public Profile(int step,int cols,string weights){
            Step=step;Cols=cols;Rows=weights.Length/cols;
            var x=weights.Select(c=>(double)Convert.ToInt32(c.ToString(),16)).ToArray();
            double m=x.Average(),norm=Math.Sqrt(x.Sum(v=>(v-m)*(v-m)));
            Coeff=x.Select(v=>(v-m)/norm).ToArray();
        }
    }
    static readonly Profile high=new(5,12,"666656745788655349b83546567767885977556466999a6559e54576cc465546979e65565546adee865655557deb8656"),
        low=new(5,12,"4555489945665454689b45547696778957975554778998976ea456887ec47664767887645534a8bca5544434aeee8765"),highLeft=new(5,12,"aa97365469ee843367a4249d5585767387473934589888687ea32766e8589687382594ad98a956268498a9aa64788566"),
        guard=new(2,14,"65445555655556889ccb98bba79954556ab8ca6644546333ab6327555687644544568a7846554946b5bd5545665954449c896555575435addd9367574655bccccbcd73acbbbc"),ward=new(2,14,"55666788999888778acd8aca999897877868bba999655444344557893347ab77985447444567868864356344345434444bb95443223336aceeb65544448cccdddb755447cddc"),
        guardTop=new(2,14,"aaabcd59dbbba8ca977645789aaa7679bc8aba98776645798a863446a85226a822269bb8696545677799d68a659578a58ad433338445447ad632235444537ac83432644434ab"),guardBottom=new(2,14,"b987664555568989bcca99bb989a4557ad8aca7555c63337da543756da774377335856c6ceda76765455c5a64395445456d4465586555457d545446542349aea3785747b46cc"),
        wardFront=new(2,14,"ec5777444468acedbc9c75a97646dcba996576444576666556655556446aeea9ca8666444577a65654446555567544444486455554544457ee66666654469aeeb76766557bbc"),wardRear=new(2,14,"a987a88cca7777deeca87db97777cc965545555679755566577555563578cb9cc643335556697664333596544665433358333446bca48bab7655567885accc98544445649ecc");

    // Small search radii allow bobbing. Require enough contrast before scoring.
    double Match(Profile p,int cx,int cy,int dx,int dy,bool? red=null){
        int w=p.Step,h=w==5?3:2,cols=p.Cols,rows=p.Rows;
        double best=0;
        for(int y=cy-dy;y<=cy+dy;y++)
        for(int x=cx-dx;x<=cx+dx;x++){
            if(red.HasValue){
                int count=0;
                for(int v=y-4;v<=y+5;v+=2)
                for(int u=x-8;u<=x+8;u+=2){
                    int idx=(v*W+u)*4;
                    if(pixels[idx+2]-pixels[idx+1]>34)count++;
                }
                if(red.Value?count<10:count>6)continue;
            }
            int sum=0,sq=0,k=0;
            double prod=0;
            for(int j=0;j<rows;j++){
                int a=((y-rows*h/2+j*h)*W+x-cols*w/2)*4+1;
                for(int i=0;i<cols;i++,a+=w*4){
                    int v;
                    if(w==2)v=(pixels[a]+pixels[a+4]+pixels[a+4*W]+pixels[a+4*W+4])/4;
                    else {
                        int t=0;
                        for(int z=a;z<a+3*4*W;z+=4*W)t+=pixels[z]+pixels[z+4]+pixels[z+8]+pixels[z+12]+pixels[z+16];
                        v=t/15;
                    }
                    sum+=v;sq+=v*v;prod+=v*p.Coeff[k++];
                }
            }
            double varSum=sq-(double)sum*sum/k;
            if(varSum>=k*100)best=Math.Max(best,prod/Math.Sqrt(varSum));
        }
        return best;
    }
    static readonly Profile highNormalL=new(5,12,"9998474577db9853589424ac6442779385363465968588673d5347a7d74676655789945695899acb84468789eee97555"),
        lowNormalR=new(5,12,"a8545686346b6333668734444573646636764333567777759e5335666d88b4885548894cb5bb979c797cb897caee79bd"),highEliteR=new(5,12,"98997788aa9a888559c5247a775458b65932548799a88ba95be446cbee4468b63553a965775756419666665655119766"),
        lowEliteL=new(5,12,"66555695678956635abc43557686688949b66696b99a78cb5e7467abade65ed456655ea4764556663555554567824765"),lowEliteR=new(5,12,"cca6456357ceb74577873247657365753874566586764787894445888b95bd7444446d5cd5cb45547a5dd8ca5642799d");
    VariantSample? Restriction(string id){
        // The blue exit is centred between the two grass tiles. An angled
        // deployment camera moves the entire board and invalidates all corners.
        if(Door(395,162,66,82)<1280||Door(392,166,15,76)<115||Door(448,166,15,76)<115)return null;
        bool urgent=id=="ro3_e_4_7";
        double[] q={Match(urgent?highLeft:highNormalL,270,78,7,7),Match(urgent?highEliteR:high,585,78,7,7),
            Match(urgent?lowEliteL:low,236,265,8,8),Match(urgent?lowEliteR:lowNormalR,616,265,8,8)};
        int hole=Array.IndexOf(q,q.Min());
        // The grass edge at C4 can resemble a rotor. Allow that one near miss
        // only when all three other bodies match strongly and are well separated.
        double lowestBody=q.Where((v,i)=>i!=hole).Min();
        bool grass=hole==2&&q[hole]<=.55&&lowestBody>=.83&&lowestBody-q[hole]>=.32;
        if(!grass&&(q[hole]>.48||lowestBody<.64))hole=-1;
        bool row=GuardNear(370,189)&&GuardNear(484,189),column=GuardNear(427,137)&&GuardNear(427,243);
        return new(id,hole,row==column?-1:row?1:2){Conflict=row&&column};
    }
    VariantSample? Rubble(string id){
        if(Door(742,298,112,98)<345||Door(759,301,91,16)<92)return null;
        int gap=GapAt(112,42);
        // Some letterboxed clients keep the UI at the rim but render the
        // distant row lower. Require the full two-stone signature there too.
        if(gap<0&&padded)gap=GapAt(136,28);
        return new(id,gap);
    }
    int GapAt(int y,int height){
        int gap=-1,blocks=0;
        for(int i=0;i<3;i++){
            int x=310+i*118;
            int r=Avg(x-18,y,36,height),g=Avg(x-18,y,36,height,1),b=Avg(x-18,y,36,height,0);
            if(g is >26 and <84&&b>g+6&&b>r+7)blocks++;
            else if(g is >91 and <181&&Math.Abs(b-r)<27&&Math.Abs(r-g)<23)gap=i;
        }
        return blocks==2?gap:-1;
    }
    bool OpeningCount()=>Count(358,13+hudTop,7,14,(r,g,b)=>Math.Min(r,Math.Min(g,b))>148)<2;
    VariantSample? Sentinel(string id){
        if(Count(406,31+hudTop,40,27,(r,g,b)=>r>123&&r-g>63&&r-b>32)<65)return null;
        // The kill counter is still one digit in the opening. A later drone
        // flying past H8 must never fill in a missed initial sighting.
        if(OpeningCount()){
            double def=Match(guard,512,40+hudTop,11,7,false);
            double res=Match(ward,481,46+hudTop,13,10,true);
            return new(id,def>.72&&res<.58?0:res>.72&&def<.58?1:-1);
        }
        // In wave two the two types must split. The grey pair holds at F11/E11,
        // the red pair near D11. Confirm both bodies, or the opposite halves
        // of the split as they pass over the top row.
        int mid=hudTop*3/5;
        bool rightGrey=Match(guardTop,638,124+mid,8,8,false)>.68&&Match(guardBottom,662,148+mid,8,8,false)>.66;
        double front=Match(wardFront,655,203+mid,9,8,true);
        double rear=Match(wardRear,672,194+mid,9,8,true);
        bool rightRed=front>.65&&rear>.65&&front+rear>1.375;
        if(!rightGrey&&!rightRed){
            rightRed=Match(ward,508,46+hudTop,46,9,true)>.71&&Match(guard,348,41+hudTop,50,10,false)>.61;
            rightGrey=Match(guard,506,41+hudTop,40,8,false)>.70&&Match(ward,345,46+hudTop,43,9,true)>.72;
        }
        return new(id,-1,rightGrey==rightRed?-1:rightGrey?1:0);
    }
}
