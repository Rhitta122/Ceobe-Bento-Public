namespace Tide;

internal sealed partial class VariantSight {
    // 14x10 pooled contrast, not a screenshot. Two perspective scales of
    // enemy_1106_byokai_b. Candidate coordinates refer to the yellow sling.
    static readonly Profile farParcel=new(2,14,"344466365333442363236ec654456278532776938a8622211003349a88777875666899888b876aa99a9a888deaccba99af8878746786556b88566d8654433788667b67544437");
    static readonly Profile nearParcel=new(2,14,"632257bfc714324542327b7742234432111013542422221110011278467776666675434a88787c998a347977677b8957558afdbeeab99998665544576544435669c677543433");
    static bool PackageBlue(int r,int g,int b)=>b>=107&&b-g>=21&&b-r>=39;
    static bool AmberBand(int r,int g,int b)=>r>=108&&g>=82&&r-b>=40&&g-b>=14&&r-g<75;
    int Parcel(int cx,int cy,int radius){
        if(Count(cx-19,cy-radius+3,38,2*radius+14,PackageBlue)<15)return int.MinValue;
        double best=.56;int at=int.MinValue;
        for(int y=cy-radius;y<=cy+radius;y++){
            if(Count(cx-19,y+5,38,8,PackageBlue)<15||Count(cx-18,y-2,36,6,AmberBand)<7)continue;
            for(int x=cx-7;x<=cx+7;x++){
                if(Count(x-11,y+4,22,10,PackageBlue)<15||Count(x-10,y-2,20,6,AmberBand)<7)continue;
                if(Avg(x-7,y-4,14,3,1)>104||Avg(x-10,y,20,4,1)<96)continue;
                // Wide rotor above the sling, with dark open space separating them.
                if(Count(x-18,y-18,36,12,(r,g,b)=>g<69)<86)continue;
                double score=Math.Max(Match(farParcel,x,y,0,0),Match(nearParcel,x,y,0,0));
                if(score>best){best=score;at=y;}
            }
        }
        return at;
    }
    bool SandParcels(){
        // Three distinct hovers at F6, E6 and D6. At least two must have
        // consistent elevation. A lone passing object is never a formation.
        int[] rows={109,156,207};
        int[] measured={Parcel(397,rows[0],18),Parcel(396,rows[1],18),Parcel(395,rows[2],18)};
        for(int i=0;i<2;i++)for(int j=i+1;j<3;j++){
            if(measured[i]==int.MinValue||measured[j]==int.MinValue)continue;
            if(Math.Abs(measured[j]-measured[i]-rows[j]+rows[i])<=8)return true;
        }
        return false;
    }
    // Cobalt, not allied cyan. Look for the reflected visor and a second
    // vertical highlight on the dark plate, including partly covered badges.
    static bool Cobalt(int r,int g,int b)=>b>128&&b-g>37&&b-r>47&&g<161;
    bool GuardNear(int x,int y){
        if(Count(x-25,y-14,50,30,Cobalt)<16)return false;
        if(ShieldAt(x,y))return true;
        for(int j=y-13;j<=y+13;j++){
            if(Count(x-22,j,44,1,Cobalt)<8||Count(x-22,j+1,44,1,Cobalt)<7)continue;
            if(Count(x-15,j-11,30,10,(r,g,b)=>r<85&&g<86&&b<104)<151)continue;
            if(Count(x-14,j+5,28,16,(r,g,b)=>r<83&&g<88&&b<111)<240)continue;
            if(Count(x-14,j+7,28,13,Cobalt)<9)continue;
            for(int i=x-13;i<=x+11;i+=2)
                if(Count(i,j+7,4,13,Cobalt)>=8)return true;
        }
        return false;
    }
    int SandSupport(out bool ambiguous){
        bool pair=GuardNear(704,113)&&GuardNear(710,164);
        bool flying=SandParcels();
        ambiguous=pair&&flying;
        return pair==flying?-1:pair?2:1;
    }
    internal static bool ProbeSupport(BitmapSource input,int x,int y,bool drone){
        var v=new VariantSight(input);
        return drone?v.Parcel(x,y,8)!=int.MinValue:v.GuardNear(x,y);
    }
}
