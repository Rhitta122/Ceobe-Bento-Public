using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

// Geometry only. No source artwork, frame buffers, thumbnails or profile data
// are retained. One crossed pair of strokes means E1, two pairs mean E2.
internal static class SquadPhase
{
    internal readonly record struct Mark(int Slot,string Name,int Rank);
    const int Width=26,Height=23;
    static readonly double[][] shapes={Model(1),Model(2)};
    static double[] Model(int rank){
        var p=new double[Width*Height];
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){
            double dx=Math.Abs(x-12.5);
            double Stroke(double level)=>Math.Min(Math.Abs(y-level+.69*dx)+.35*Math.Max(dx-11,0),
                Math.Abs(y-level-dx)+1.45*Math.Max(dx-4,0));
            double distance=rank==1?Stroke(12.4):Math.Min(Stroke(9.35),Stroke(15.7));
            p[y*Width+x]=Math.Clamp(1.8-.87*distance,0,1);
        }
        double mean=p.Average(),norm=Math.Sqrt(p.Sum(v=>(v-mean)*(v-mean)));
        return p.Select(v=>(v-mean)/norm).ToArray();
    }
    // The search window, both independent halves, contrast and separation
    // checks are the same as the offline 720-line experiment.
    internal static int Read(byte[] g,int stride,int cx,int cy){
        if(stride<42||cx<21||cy<20||cx+21>stride||cy+20>g.Length/stride)return 0;
        double first=-1,second=-1;int pos=0,rank=0;
        for(int y=cy-16;y<=cy-6;y++)for(int x=cx-17;x<=cx-9;x++){
            double a=0,b=0;int s=0,q=0;
            for(int j=0;j<Height;j++)for(int i=0;i<Width;i++){
                int k=j*Width+i,v=g[(y+j)*stride+x+i];
                s+=v;q+=v*v;a+=shapes[0][k]*v;b+=shapes[1][k]*v;
            }
            var norm=Math.Sqrt(Math.Max(.0001,q-s*(double)s/(Width*Height)));
            a/=norm;b/=norm;
            if(Math.Max(a,b)>Math.Max(first,second)){pos=y*stride+x;rank=b>a?2:1;}
            first=Math.Max(first,a);second=Math.Max(second,b);
        }
        if(Math.Max(first,second)<.77||Math.Abs(first-second)<.19||rank==0)return 0;
        var p=shapes[rank-1];
        double light=0,dark=0;int bright=0,shade=0;
        for(int side=0;side<2;side++){
            double a=0,aa=0,b=0,bb=0,ab=0;
            const int n=Height*13;
            for(int j=0;j<Height;j++)for(int i=side*13;i<(side+1)*13;i++){
                double v=g[pos+j*stride+i],t=p[j*Width+i];
                a+=v;b+=t;aa+=v*v;bb+=t*t;ab+=v*t;
                if(t>.025){light+=v;bright++;}
                if(t<-.01){dark+=v;shade++;}
            }
            if(aa<=a*a/n||ab-a*b/n<.70*Math.Sqrt((aa-a*a/n)*(bb-b*b/n)))return 0;
        }
        return light/bright>=160&&light/bright-dark/shade>=84?rank:0;
    }
    internal static Mark[] Inspect(BitmapSource image,SquadEvidence.Sample panel){
        if(!image.IsFrozen||!panel.Cells.Sure||panel.Popup||panel.Mask||panel.Wide||panel.Transitional||
           panel.Observed is not {Length:>=2} labels)return Array.Empty<Mark>();
        int w=image.PixelWidth,h=image.PixelHeight;
        int width=panel.Native?1152:1280;
        if(h<590||Math.Abs(w/(double)h-width/720d)>.015)return Array.Empty<Mark>();
        BitmapSource frame=w==width&&h==720?image:new TransformedBitmap(image,new ScaleTransform(width/(double)w,720d/h));
        // Ordinary 16:9 uses the full width rather than a centred panel.
        bool full=!panel.Inset&&!panel.Native;
        if(full){width=1152;frame=new TransformedBitmap(image,new ScaleTransform(width/(double)w,648d/h));}
        var gray=new byte[width*frame.PixelHeight];
        new FormatConvertedBitmap(frame,PixelFormats.Gray8,null,0).CopyPixels(gray,width,0);
        var marks=new List<Mark>();
        foreach(var label in labels){
            int slot=label.Slot;
            if(slot is <0 or >=13)continue;
            int col=slot<4?0:slot<9?1:2;
            int x=(width-1152)/2+(col==0?155:col==1?479:827);
            int y=(col==1?155:209)+100*(slot-(col==0?0:col==1?4:9))-(full?36:0);
            int rank=Read(gray,width,x,y);
            if(rank>0)marks.Add(new(slot,label.Name,rank));
        }
        return marks.ToArray();
    }
}

// The proof is tied to a live view. Only a deliberate player action on that
// same view can change the team. Unseen slots are never filled or removed.
internal sealed class SquadPair
{
    internal sealed record Proof(SquadPhase.Mark[] Marks,long Window,string Scope,long Time);
    SquadEvidence.Sample? last;
    string scope="";
    long lastWindow;
    Proof? active;
    internal void Reset(){last=null;active=null;scope="";}
    internal bool Current(Proof p,long window,string stamp,long now)=>ReferenceEquals(p,active)&&
        window!=0&&window==p.Window&&stamp==p.Scope&&now>=p.Time&&now-p.Time<=12000;
    internal Proof? Observe(SquadEvidence.Sample s,SquadEvidence.Verdict reviewed,long window,string stamp){
        var previous=last;
        active=null;last=null;
        if(window==0||reviewed.Blocked||reviewed.Count!=s.Cells.Count||reviewed.Check.Length!=0||
           !s.Cells.Sure||s.Popup||s.Wide||s.Mask||s.Transitional||s.Marks.Length==0||
           s.Observed is not {Length:>=2} names||names.Length>s.Cells.Count||
           names.Select(x=>x.Slot).Distinct().Count()!=names.Length||
           names.Select(x=>BG.Identity(x.Name)).Distinct().Count()!=names.Length||
           names.Any(x=>x.Slot is <0 or >=13||(s.Cells.Occupied&(1<<x.Slot))==0)||
           s.Marks.Select(x=>x.Slot).Distinct().Count()!=s.Marks.Length||
           s.Marks.Any(x=>!names.Contains(new(x.Slot,x.Name))||x.Rank is not (1 or 2))||
           s.Glyphs.Any(x=>names.Any(n=>n!=x&&(n.Slot==x.Slot||n.Name==x.Name))))return null;
        bool match=previous!=null&&lastWindow==window&&scope==stamp&&previous.Serial+1==s.Serial&&s.Time-previous.Time is >=250 and <=3200&&
            previous.Cells==s.Cells&&previous.Inset==s.Inset&&previous.Native==s.Native&&
            previous.Observed!.Length==names.Length&&previous.Observed.All(names.Contains);
        last=s;scope=stamp;lastWindow=window;
        if(!match)return null;
        var marks=s.Marks.Where(m=>previous!.Marks.Contains(m)&&reviewed.Names.Contains(m.Name)&&
            BG.Actors.TryGetValue(m.Name,out var actor)&&m.Rank<=BG.Top(actor)).ToArray();
        return marks.Length==0?null:active=new(marks,window,stamp,s.Time);
    }
    // Do a dry run first. Neither a full team nor a temporary restriction may
    // leave a partially added member in the player's record.
    internal static bool Offered(Run owner,SquadPhase.Mark m){
        if(owner.Done||m.Rank is not (1 or 2)||!BG.Actors.TryGetValue(m.Name,out var actor)||
           m.Rank>BG.Top(actor)||actor.loan||BG.Rank(owner,m.Name)>m.Rank||
           Meal.Status(owner,m.Name) is not (Meal.Duty.Normal or Meal.Duty.Checked)||
           BG.Members(owner).Any(n=>BG.Identity(n)==BG.Identity(m.Name)&&n!=m.Name)||
           Meal.OnTeam(owner,m.Name)&&BG.Rank(owner,m.Name)==m.Rank)return false;
        var cap=Meal.Read(owner).Capacity;
        return Meal.OnTeam(owner,m.Name)||owner.Team.Count<13&&(cap is <1 or >13||owner.Team.Count<cap);
    }
    internal bool CanConfirm(Run owner,Proof proof,SquadPhase.Mark m,long window,string stamp,long now){
        if(!Current(proof,window,stamp,now)||!proof.Marks.Contains(m)||!Offered(owner,m))return false;
        var draft=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(owner))!;
        return Apply(draft,m);
    }
    internal bool Confirm(Run owner,Proof proof,SquadPhase.Mark m,long window,string stamp,long now){
        if(!CanConfirm(owner,proof,m,window,stamp,now))return false;
        // The host's transaction restores the pre-edit snapshot on failure.
        if(!Apply(owner,m))throw new InvalidOperationException("编队资格发生变化，请重新核实。");
        Reset();return true;
    }
    static bool Apply(Run r,SquadPhase.Mark m)=>Meal.AddMember(r,m.Name,m.Rank)&&Meal.Ready(r,Meal.Target(r)).Contains(m.Name)&&
            (Meal.OnTeam(r,m.Name)||Meal.TeamChange(r,m.Name,true));

}
