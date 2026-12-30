namespace Tide;

// Ephemeral geometry for a moving, as yet unconfirmed viewport. No data
// from this class may enter Take(), the journal, planning or training.
internal sealed class StorySlide {
    sealed record Strip(Board View,Spot[][] Cols,string[] Keys,int[][] Links) {
        public double X(int j)=>Cols[j][0].x;
    }
    readonly List<Strip> recent=new();
    Board? latest;
    public void Reset(){latest=null;recent.Clear();}
    static Strip? Read(Board b){
        if(b is not {ok:true,auto:true,observed:false,storyBreak:false,rewrite:false,
            source:"窗口识别",template:"sarkaz",floor:>=1 and <=5,Garden:null,
            Here:null,atlas:null,sweep:null,gold:null,savedGold:null,meters:null,resources.Count:0,
            MindMap:{Captured:true,Changed:false,ManualMeter:false,Meter.Complete:true,Caption:"",UiMode:>0,
                Prompt:"",Selected:<0,Onscreen:null,Prices.Count:0,Refreshes.Count:0,
                ConfirmedBattles.Count:0,CheckedPrices.Count:0,Visited.Count:0,Truths.Count:0,
                Unclear.Count:0,FirstKnown:false,FirstUsed:false}}||
            b.nodes.Any(p=>p.manual||SarkazData.Key(p.type)<=0))return null;
        var cols=b.nodes.GroupBy(p=>p.col).OrderBy(g=>g.Key).Select(g=>g.OrderBy(p=>p.row).ToArray()).ToArray();
        if(cols.Length is <2 or >3)return null;
        var keys=new string[cols.Length];var links=new int[cols.Length-1][];
        for(int j=0;j<cols.Length;j++){
            var c=cols[j];
            if(c.Length is <2 or >4||c[0].col!=j||
               c.Where((p,i)=>p.row!=4-c.Length+2*i||Math.Abs(p.x-c[0].x)>.009||
                    i>0&&p.y<=c[i-1].y).Any()||
               j>0&&c[0].x-cols[j-1][0].x is <.23 or >.44)return null;
            keys[j]=string.Join("|",c.Select(p=>p.type));
            if(j==0)continue;
            var crossing=new List<int>();
            foreach(var e in b.edges){
                var u=b.nodes[e[0]];var v=b.nodes[e[1]];
                if(u.col>v.col)(u,v)=(v,u);
                if(u.col==j-1&&v.col==j)crossing.Add(u.row*8+v.row);
            }
            if(crossing.Select(i=>i/8).Distinct().Count()!=cols[j-1].Length||
               crossing.Select(i=>i%8).Distinct().Count()!=c.Length)return null;
            links[j-1]=crossing.OrderBy(i=>i).ToArray();
        }
        if(keys.Distinct().Count()!=cols.Length||b.nodes.Select(p=>p.type).Distinct().Count()<2)return null;
        return new(b,cols,keys,links);
    }
    // Called with a private AtlasSweep copy. Compare timestamps from the
    // actual captures, not the time at which a review is requested.
    public void Observe(Board input,Board copy){
        if(ReferenceEquals(input,latest)||input.source!="窗口识别"||Read(copy) is not {} part){Reset();return;}
        if(recent.Count>0){
            var prior=recent[^1].View;
            if((copy.time-prior.time).TotalMilliseconds is <60 or >1100||
               !AtlasUnion.Compatible(copy,prior)||copy.MindMap!.Meter!=prior.MindMap!.Meter)Reset();
        }
        recent.RemoveAll(p=>(copy.time-p.View.time).TotalSeconds>10);
        if(recent.Count>=16)recent.RemoveAt(0);
        recent.Add(part);latest=input;
    }
    // Each shared full column must indicate the same translation; the
    // horizontal roads in the overlap must match. A homogeneous column
    // alone never establishes a link, even if it contains several icons.
    static int? Shift(Strip a,Strip b,int min=1){
        int? offset=null;
        for(int i=0;i<a.Keys.Length;i++){
            int k=Array.IndexOf(b.Keys,a.Keys[i]);if(k<0)continue;
            if(offset.HasValue&&offset!=k-i)return null;
            offset=k-i;
        }
        if(offset is not int dx)return null;
        int l=Math.Max(0,-dx),h=Math.Min(a.Keys.Length,b.Keys.Length-dx);
        if(h-l<min)return null;
        if(h-l==1&&(a.Cols[l].Length<3||a.Cols[l].Select(p=>p.type).Distinct().Count()<2))return null;
        double pan=a.X(l)-b.X(l+dx);
        if(Math.Abs(pan)>.83)return null;
        for(int i=l;i<h;i++){
            int j=i+dx;
            if(a.Keys[i]!=b.Keys[j]||Math.Abs(a.X(i)-b.X(j)-pan)>.012||
               a.Cols[i].Zip(b.Cols[j]).Any(n=>Math.Abs(n.First.y-n.Second.y)>.012)||
               i+1<h&&!a.Links[i].SequenceEqual(b.Links[j]))return null;
        }
        return dx;
    }
    public Board? Review(Board input){
        if(!ReferenceEquals(input,latest)||recent.Count<2)return null;
        var head=recent[^1];
        if(input.time!=head.View.time||input.Signature()!=head.View.Signature()||
           SarkazMemory.Steady(recent[^2].View,head.View))return null;
        int[] at=new int[recent.Count];bool moving=false;
        var columns=new Dictionary<int,(Strip part,int index)>();
        var where=new Dictionary<string,int>();
        var votes=new Dictionary<int,int>();var bands=new Dictionary<int,int[]>();
        var dots=new Dictionary<int,HashSet<int>>();
        var bridges=new HashSet<int>();
        for(int i=recent.Count-1;i>=0;i--){
            var a=recent[i];
            if(i+1<recent.Count){
                var b=recent[i+1];
                if(Shift(a,b) is {} dx)at[i]=at[i+1]+dx;
                // A three-column bridge seen immediately afterwards can
                // independently place both two-column views.
                else if(i+2<recent.Count&&a.Keys.Length==2&&b.Keys.Length==2&&
                        recent[i+2] is {Keys.Length:3} bridge&&Shift(b,bridge,2) is {} r&&
                        Shift(a,bridge,2) is {} p&&Math.Abs(p-r)==1&&at[i+1]==at[i+2]+r)
                    at[i]=at[i+2]+p;
                else break;
                moving|=at[i]!=at[i+1]||Math.Abs(a.X(0)-b.X(0))>=.012;
            }
            if(a.Keys.Length==3)bridges.Add(at[i]+1);
            for(int j=0;j<a.Keys.Length;j++){
                int c=at[i]+j;
                if(where.TryGetValue(a.Keys[j],out int other)&&other!=c||
                   columns.TryGetValue(c,out var known)&&known.part.Keys[known.index]!=a.Keys[j])return null;
                where[a.Keys[j]]=c;columns[c]=(a,j);
                var vertical=new HashSet<int>();
                foreach(var e in a.View.edges){
                    var u=a.View.nodes[e[0]];var v=a.View.nodes[e[1]];
                    if(u.col==j&&v.col==j)vertical.Add(Math.Min(u.row,v.row));
                }
                if(dots.TryGetValue(c,out var common))common.IntersectWith(vertical);
                else dots[c]=vertical;
                if(j==a.Links.Length)continue;
                if(votes.ContainsKey(c)&&!bands[c].SequenceEqual(a.Links[j]))return null;
                bands[c]=a.Links[j];votes[c]=votes.GetValueOrDefault(c)+1;
            }
        }
        if(!moving)return null;
        bool Confirmed(int c)=>votes.GetValueOrDefault(c)>=2;
        int anchor=Confirmed(0)?0:head.Keys.Length==3&&Confirmed(1)?1:-1;
        if(anchor<0)return null;
        int low=anchor,high=anchor+1;
        // AB / BC may hide two identical B columns. Permit an internal
        // seam only if the three consecutive columns were seen together.
        while(Confirmed(low-1)&&bridges.Contains(low))low--;
        while(Confirmed(high)&&bridges.Contains(high))high++;
        var map=new Board{ok=true,source="拖动片段",message="仅回看已见路线 · 位置待停稳确认",
            floor=head.View.floor,time=head.View.time,template="sarkaz",MindMap=new(){UiMode=head.View.MindMap!.UiMode}};
        var ids=new Dictionary<(int,int),int>();
        for(int c=low;c<=high;c++){
            var (s,j)=columns[c];
            foreach(var n in s.Cols[j]){
                ids[(c,n.row)]=map.nodes.Count;
                map.nodes.Add(new(){col=c-low,row=n.row,type=n.type,x=(c-low+.5)/(high-low+1),y=(n.row+1)/8d});
            }
            foreach(int row in dots[c])map.edges.Add(new[]{ids[(c,row)],ids[(c,row+2)]});
            if(c>low)foreach(int key in bands[c-1])map.edges.Add(new[]{ids[(c-1,key/8)],ids[(c,key%8)]});
        }
        return map.Valid()?map:null;
    }
}
