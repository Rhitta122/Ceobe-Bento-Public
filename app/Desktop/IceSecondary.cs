using I=Tide.IceIntel;
namespace Tide;

// A second layer is always a hypothetical placement. Keep it separate from the
// caster's actual range, target selection, vision, and eligible deployment cells.
internal sealed class IceSecondary {
    readonly IceReach.Study s;
    int[]? selected;
    public bool Picking;
    public IceSecondary(IceReach.Study owner){s=owner;}
    public bool Ray=>s.Unit?.id=="char_4117_ray"&&s.Rank>=1&&!s.UnknownRank;
    public bool Fire=>s.Action?.id=="skchr_reed2_2";
    public bool Supported=>Ray||Fire;
    public bool Flying=>s.Motion.Foe.Air||s.Motion.Route.motion=="FLY";
    public string Kind=>Ray?"沙地兽":"地面载体";
    public string Picker=>Picking?"取消选格":Ray?"试放沙地兽":"标记载体";
    public string Prompt=>Ray?"在蓝格内点一处可部署空格。另核对是否能放置。":"在蓝格内点一处地面干员的格子。只模拟被选中之后的效果。";
    public int Span=>Ray?(s.Rank>=2?25:15):Fire?(s.Level>=4?20:15):0;
    public bool Valid(int[] cell){
        if(!Supported||s.Hand!=null||s.Tile==null||cell.Length!=2||s.Tile.SequenceEqual(cell))return false;
        var m=s.Stage.Terrain;int r=cell[0],c=cell[1];
        if(r<0||c<0||r>=m.grid.Length||c>=m.grid[0].Length||!s.Covers(cell)||s.Stage.Banned(cell))return false;
        if(m.devices?.Any(p=>p.SequenceEqual(cell))==true&&!s.Cleared(cell))return false;
        return m.Tile(cell) is '+' or 'g'||Ray&&m.Tile(cell) is 'H' or 'h';
    }
    public int[]? Cell=>selected!=null&&Valid(selected)?selected:null;
    public void Clear(){Picking=false;selected=null;}
    public bool At(int[] cell){
        if(s.Motion.Playing||!Valid(cell))return false;
        selected=(int[])cell.Clone();Picking=false;return true;
    }
    // Fireballs move around a stationary centre on a 0.5 cell orbit and have a
    // collision radius of 0.6. This is a proximity illustration at TILE CENTRES.
    // Ignore phase, cooldown, target radius, and all damage. Do not turn it into
    // an eligibility or hit test. A diagonal neighbour's centre is too far.
    public HashSet<(int r,int c)> Zone(){
        var area=new HashSet<(int r,int c)>();
        if(Cell is not {} loc||Fire&&Flying||IceReach.Info is not {} catalog||!catalog.ranges.TryGetValue("x-4",out var offsets))return area;
        foreach(var v in offsets){
            int dr=v[0],dc=v[1];
            if(Fire&&dr*dr+dc*dc>1.1*1.1)continue;
            int r=loc[0]+dr,c=loc[1]+dc;
            if(r>=0&&c>=0&&r<s.Stage.Terrain.grid.Length&&c<s.Stage.Terrain.grid[0].Length)area.Add((r,c));
        }
        return area;
    }
    public bool Near(int[] cell)=>Zone().Contains((cell[0],cell[1]));
    public string Caption{
        get{
            if(!Supported)return "";
            if(s.Hand!=null)return "先核实本体已落地。";
            if(s.Tile==null)return "先标出本体所在格与朝向。";
            if(Picking)return Prompt;
            if(Cell is not {} p)return Ray?"可在本体射程内另试放沙地兽，独立核对索敌。":"标记一名待核对的地面载体，检查火球和路径的距离。";
            var name=I.Cell(p);
            if(Fire&&Flying)return name+" 载体。火球不能对空，已隐藏接近区。";
            var zone=Zone();var pass=s.Motion.Playing?Array.Empty<IceMotion.Leg>():s.Motion.Passage(zone);
            string visits=pass.Length==0?"":(" 途经 "+I.Cell(pass[0].to)+(pass.Length>1?" → "+I.Cell(pass[^1].to):"")+"。");
            string prefix=Ray?$"{name} 沙地兽 · 基础 3 费，不占部署位。{Span} 秒内优先索敌，不扩展视野。":$"{name} 载体 · 橙格只比格心距离。火球最长 {Span} 秒，不对空。";
            return prefix+(s.Motion.Playing?"":visits);
        }
    }
}
