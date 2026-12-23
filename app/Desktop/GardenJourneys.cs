namespace Tide;

internal static class GardenJourneys
{
    // A teaching deck reconstructed from consecutive readings. Maps are
    // independent of active and saved runs. No prediction labels or advice.
    internal sealed record View(double Time,Board Map,int Next,bool Side){
        internal string Current=>GardenData.At(Map,Map.nodes.IndexOf(Map.Here!));
        internal string Move=>Next<0?"停在这里":Side?"纵移 ×3":"向前";
        internal string Stamp=>GardenForks.Clock(Time)+(Time%1!=0?".5":"");
    }
    internal sealed record Walk(string Bv,int Part,int No,int Goal,View[] Steps,string[] Test){
        internal string Key=>Bv+"-"+Part+"-"+Steps[0].Time;
        internal string End=>Steps[^1].Map.Here!.type;
        internal int Fee=>Steps.Count(x=>x.Side)*3;
        internal string Name=>Fee==9?"三次纵移":Fee==6?"连续纵移":Goal<0?"视野外":Test[0]=="existing way"?"另有走法":"前进再纵移";
        internal string Url(int index)=>"https://www.bilibili.com/video/"+Bv+"/?p="+Part+"&t="+(int)Steps[index].Time;
        internal bool Valid{
            get{
                if(Steps is not {Length:3 or 4}||Test==null||Steps.Length!=Test.Length+2||
                    No is <1 or >33||Part is <1 or >2||Bv==null||!System.Text.RegularExpressions.Regex.IsMatch(Bv,@"\ABV[0-9A-Za-z]{10}\z"))return false;
                for(int j=0;j<Steps.Length;j++){
                    var v=Steps[j];
                    if(v?.Map is not {} b||!b.Valid()||b.floor!=Steps[0].Map.floor||b.floor>8||b.Here==null||b.auto||
                        b.Garden!.Notice||b.rewrite||b.observed||v.Time is <=0 or >86400||!double.IsFinite(v.Time))return false;
                    if(j>0){
                        var prev=Steps[j-1];var chosen=prev.Map.nodes[prev.Next];
                        if(v.Time<=prev.Time||v.Time-prev.Time>470||chosen.type!=b.Here.type||chosen.row!=b.Here.row)return false;
                    }
                    int at=b.nodes.IndexOf(b.Here),n=v.Next;
                    if(j==Steps.Length-1){if(n!=-1||v.Side)return false;continue;}
                    if(n<0||n>=b.nodes.Count||!GardenMap.Has(b.edges,at,n)||b.nodes[n].type=="未知")return false;
                    if(v.Side?!GardenMap.Has(b.Garden.Paid,at,n):j!=0||b.nodes[n].col!=b.Here.col+1)return false;
                }
                if(Goal<0)return Goal==-1&&Steps.Length==3&&Test[0]=="unseen goal";
                var start=Steps[0].Map;
                return Goal<start.nodes.Count&&start.nodes[Goal].type==End&&start.nodes[Goal].row==Steps[^1].Map.Here!.row&&
                       start.nodes[Goal].col==start.Here!.col+(Steps[0].Side?0:1)&&Test.All(t=>t is "budget" or "existing way");
            }
        }
    }
    static Walk[] Read(){
        try{
            byte[] bytes=File.ReadAllBytes(Path.Combine(Catalog.Base,"data/sui/transfers.json"));
            if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))!="F32891B4AB6A2BB6C6ABE8C21BDF71EF33FC570F616802069DCCA4E17E40F587")
                return Array.Empty<Walk>();
            var v=JsonSerializer.Deserialize<Walk[]>(bytes);
            if(v is {Length:17}&&v.All(x=>x.Valid)&&v.Select(x=>x.Key).Distinct().Count()==17)return v;
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException){}
        return Array.Empty<Walk>();
    }
    static readonly Lazy<Walk[]> data=new(Read);
    internal static Walk[] All=>data.Value;
    internal static string Compare(Walk walk,int turn=0){
        if(turn>0){
            var v=walk.Steps[turn];
            if(v.Next<0)return "这次走法到此结束。按原时码查中途开销或奖励，再与本局比较。";
            if(turn==walk.Steps.Length-2)return "最后一张 ×3 价签已经出现，先核手中票券和商店预留。";
            var check=walk.Steps[turn+1].Map.nodes[walk.Steps[turn+1].Next];
            return "这次价签已出现。再去"+check.type+"，还要等下一次回图核对。";
        }
        var first=walk.Steps[0];
        if(walk.Goal<0)return "起初没看清终点，不能按回图补画路线。到下一列再看竖线和价签。";
        var b=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(first.Map))!;
        var r=new Run{Difficulty=18};r.Take(b);
        r.HudStats["票券"]=walk.Fee.ToString();GardenData.Info(r).Bound=true;
        var candidates=GardenReach.Find(r,b,walk.Goal);
        if(candidates.At(0) is {} route){
            return "同一终点另有 "+route.Codes(b)+(route.Fee==0?"，不用纵移票。":"，纵移只需 3 票。")+"中途收益不同。";
        }
        return candidates.Estimate is {} q?"起初只有第一步能核对。"+q.Caution(b):"起初未能确认全程。";
    }
}
