namespace Tide;

// Reconstruct the model context using only the icons on the current screen.
// Earlier observations enter as a four-bit mask. A missing icon is not a label.
internal static class NodeSight {
    internal sealed record Icon(int x,int row,string name,int score,int gap);
    const string Personal="失商树先遇安兴得";
    internal static char Code(string s)=>s switch{
        "失与得"=>'失',"诡意行商"=>'商',"树篱之途"=>'树',"先行一步"=>'先',"诡秘的预感"=>'?',
        "凶戾的预感"=>'战',"命运所指"=>'命',"作战"=>'普',"紧急作战"=>'紧',"安全的角落"=>'安',
        "不期而遇"=>'遇',"兴致盎然"=>'兴',"迷雾重重"=>'雾',"得偿所愿"=>'得',_=>'_'};
    static double Median(IEnumerable<double> values){
        var a=values.OrderBy(q=>q).ToArray();
        return (a[(a.Length-1)/2]+a[a.Length/2])*.5;
    }
    static double Pitch(Icon[] all){
        var known=all.Where(t=>t.score>=780&&t.gap>=135).ToArray();
        var delta=new List<double>();var far=new List<double>();
        for(int i=0;i<known.Length;i++)for(int k=i+1;k<known.Length;k++){
            int w=Math.Abs(known[i].x-known[k].x);
            if(w>=382&&w<=496)delta.Add(w);else if(w>=764&&w<=992)far.Add(w*.5);
        }
        if(delta.Count==0)delta=far;
        return delta.Count>0&&delta.Max()-delta.Min()<14?Median(delta):427.5;
    }
    static int[] Columns(Icon[] all,int floor,string pattern){
        var groups=new List<List<Icon>>();
        foreach(var t in all.Where(x=>x.score>=735&&x.gap>=128).OrderBy(t=>t.x)){
            if(groups.Count==0||Math.Abs(groups[^1][0].x-t.x)>10)groups.Add(new());
            groups[^1].Add(t);
        }
        var result=new List<int>();
        foreach(var group in groups){
            int n=group.Count;
            if(n!=pattern.Length||n<2||n>4||floor==2&&n>3||pattern.Contains('命')&&floor<4)continue;
            var col=group.OrderBy(t=>t.row).ToArray();
            if(!col.Select(t=>t.row).SequenceEqual(Enumerable.Range(0,n).Select(i=>4-n+2*i)))continue;
            var x=(int)Math.Round(Median(col.Select(t=>(double)t.x)));
            if(x>=28&&x<=1252&&col.Select(t=>Code(t.name)).SequenceEqual(pattern))result.Add(x);
        }
        return result.ToArray();
    }
    internal static Dictionary<string,int> Summarize(int f,string shape,Dictionary<int,string> neighbors){
        string Read(int k)=>neighbors.GetValueOrDefault(k)??"";
        bool Entry(string q)=>q.Length>(f==2?2:3)||q.Any(c=>!"紧普战遇".Contains(c));
        string left=Read(-2)+Read(-1),right=Read(1)+Read(2);
        var a=new Dictionary<string,int>();
        if(left.Length+right.Length==0)return a;
        string remaining=string.Concat(neighbors.Where(x=>x.Key!=0&&(x.Key>0||Entry(x.Value))).Select(x=>x.Value));
        if((f==2||f==4)&&right.Length!=0&&right.All(x=>x=='得'))remaining=remaining.Replace("得","");
        void Count(string key,string s){
            if(s.Length<2)return;
            a[key]=Math.Min(3,s.Count(Personal.Contains));
            a[key+"Fog"]=Math.Min(3,s.Count(c=>c=='?'));
            a[key+"Fight"]=Math.Min(3,s.Count("战普紧".Contains));
        }
        Count("left",left);Count("right",right);
        int d=0;
        foreach(int k in new[]{-2,-1}){
            var s=Read(k);
            if(s.Length>=2)d=Math.Max(d,-k+(Entry(s)?1:0));
        }
        if(d>0)a["leftDepth"]=d;
        if(right.Length>1)a["nextType"]=(right.Any("?战".Contains)?1:0)+(right.All("命得".Contains)?2:0);
        a["visibleExtras"]=remaining.Distinct().Count("兴安得".Contains);
        a["visibleMeet"]=remaining.Contains('遇')?1:0;
        a["available"]=Math.Min(5,remaining.Count(c=>!"紧普战命".Contains(c))+shape.Count(c=>c=='?'));
        return a;
    }
    internal static NodeKernel.View Context(NodeKernel.View target,Icon[] icons){
        var cleared=target with{curr=0,unknown=0,count=0,span=new()};
        if(icons.Length==0||icons.Length>128||!NodeKernel.Suitable(cleared))return cleared;
        var candidates=Columns(icons,target.area,target.shape);
        if(candidates.Length==0)return cleared;
        var stable=icons.Where(x=>x.score>=825&&x.gap>=165&&x.x>=43&&x.x<=1237).ToArray();
        int bits=0;
        foreach(var h in stable){
            int k=Personal.IndexOf(Code(h.name));
            if(k>=0)bits|=1<<k;
        }
        var v=cleared with{curr=bits,unknown=Math.Min(9,stable.Count(t=>Code(t.name)=='?')),count=Math.Min(12,stable.Length)};
        if(candidates.Length!=1)return v;
        int x0=candidates[0];double pitch=Pitch(icons);
        var side=new List<(int index,Icon value)>();
        foreach(var t in stable){
            int j=(int)Math.Round((t.x-x0)/pitch);
            if(j==0||Math.Abs(j)>2||Math.Abs(t.x-x0-j*pitch)>12)continue;
            side.Add((j,t));
        }
        var groups=side.GroupBy(t=>t.index).Where(g=>g.Count()<=4&&g.Select(t=>t.value.row).Distinct().Count()==g.Count())
            .ToDictionary(g=>g.Key,g=>new string(g.OrderBy(t=>t.value.row).Select(t=>Code(t.value.name)).ToArray()));
        return v with{span=Summarize(v.area,v.shape,groups)};
    }
}
