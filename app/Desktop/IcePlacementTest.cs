using I=Tide.IceIntel;
namespace Tide;

// Independent forward enumeration of tiles and orientations, checked against
// reverse placement. Rotate the requested point back into the source table.
internal sealed class IcePlacementTest {
    readonly Run run=new(){
        Roster=new(){"真言","晓歌","刻俄柏","玛恩纳"},
        Elite=new(){{"真言",2},{"晓歌",2},{"刻俄柏",2},{"玛恩纳",2}}};
    int tested,noAnchor,empty,slots,positions,firstOutside;
    readonly HashSet<string> levels=new(),possible=new();
    readonly Dictionary<string,int> seen=new(),blocked=new();
    public object Summary()=>new{tested,noAnchor,empty,slots,positions,firstOutside,stages=levels.Count,possible=possible.Count,seen,blocked};
    public bool Complete(int all,int count)=>tested+noAnchor==all&&levels.Count==count&&seen.Count==4&&empty>0&&slots>0&&firstOutside>0;
    public void Probe(I.StageData z,IceMotion c,int index,Action<bool,string> check){
        var s=new IceReach.Study(z,c);
        string name=run.Roster[index%4];
        s.Select(run,name,name is "晓歌" or "刻俄柏"?2:3);
        var field=IceThreat.Pick(c.Foe);
        var steps=c.Legs.Where(p=>!p.hidden&&!p.jump&&p.Target==IceMotion.Place(p.to)).ToArray();
        if(steps.Length>0){
            var p=steps[index%steps.Length];
            if(p.dwell)c.Seek(p.op);
            else c.Scrub((p.end-.00001)/c.Length);
        }
        if(IcePlacement.Blocked(s)!="")c.Seek(-1);
        if(IcePlacement.Blocked(s)!=""||s.SelectedCell is not {} goal){
            check(IcePlacement.At(s,field).Length==0,"不适用时保留空集合");
            string reason=IcePlacement.Blocked(s);
            blocked[reason]=blocked.GetValueOrDefault(reason)+1;noAnchor++;return;
        }
        s.Realign();tested++;levels.Add(z.id);seen[name]=seen.GetValueOrDefault(name)+1;
        var board=z.Terrain;var zone=s.Data!.range??s.Unit!.attack[2];
        var raw=IceReach.Info!.ranges[zone].Select(q=>(q[0],q[1])).ToHashSet();
        bool Legal(int row,int col){
            var tile=board.grid[board.grid.Length-1-row][col];
            bool ground=name is "晓歌" or "玛恩纳";
            if(!(ground?"+g":"Hh").Contains(tile))return false;
            bool Blocked(int[] e)=>e[0]==row&&e[1]==col;
            return board.devices?.Any(Blocked)!=true&&z.banned?.Any(Blocked)!=true;
        }
        var all=new Dictionary<(int,int),int>();
        for(int row=0;row<board.grid.Length;row++)
        for(int col=0;col<board.grid[0].Length;col++){
            if(!Legal(row,col))continue;
            positions+=4;
            int dr=goal[0]-row,dc=goal[1]-col;
            int faces=0;
            if(raw.Contains((dr,dc)))faces|=1;
            if(raw.Contains((-dc,dr)))faces|=2;
            if(raw.Contains((-dr,-dc)))faces|=4;
            if(raw.Contains((dc,-dr)))faces|=8;
            if(faces>0)all[(row,col)]=faces;
        }
        var result=IcePlacement.At(s,field);slots+=result.Length;
        check(all.Count==result.Length&&result.DistinctBy(q=>q.Id).Count()==result.Length,"每个可行格恰一次");
        if(result.Length==0){empty++;return;}
        possible.Add(z.id);
        bool outside=false;
        foreach(var q in result){
            int row=q.Tile[0],col=q.Tile[1];
            check((all.GetValueOrDefault((row,col))&(1<<q.Face))!=0,"所选朝向覆盖本格");
            bool? inside=IcePlacement.Compare(field)?(goal[0]-row)*(goal[0]-row)+(goal[1]-col)*(goal[1]-col)<=field!.Range*field.Range:null;
            check(q.Inside==inside,"按本关效果比较距离");
            if(inside==false)outside=true;
        }
        if(outside){firstOutside++;check(result[0].Inside==false,"有圈外位时优先显示");}
        check(s.Pin(result[0])&&s.Covers(goal),"将首选带回站位面板");
    }
}
