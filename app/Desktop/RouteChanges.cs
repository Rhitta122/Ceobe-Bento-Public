namespace Tide;

// Lives only as long as the current map view. Graph search and drawing can
// share this list. Observation, prediction, journals and export stay raw.
internal sealed class RouteChanges {
    readonly Board board;
    readonly Dictionary<(int,int),bool> edits=new();
    readonly Dictionary<int,SamiCredit[]> credits=new();
    readonly HashSet<int> passed=new();
    internal RouteChanges(Board b){board=b;}
    internal bool For(Board b)=>ReferenceEquals(b,board);
    static (int,int) Key(int a,int b)=>a<b?(a,b):(b,a);
    internal int Count=>edits.Count;
    internal int Skipped=>passed.Count;
    internal bool Passed(int i)=>passed.Contains(i);
    internal void Restore()=>passed.Clear();
    internal bool Skip(int i,bool value=true){
        if(i<0||i>=board.nodes.Count||board.template!="sami"||board.nodes[i].current||board.nodes[i].manual)return false;
        if(value){passed.Add(i);credits.Remove(i);}
        else passed.Remove(i);
        return true;
    }
    internal int Marked=>credits.Count;
    internal IEnumerable<int> Positions=>credits.Keys.OrderBy(i=>i);
    internal bool MayMark(int i)=>board.template=="sami"&&board.floor is >=1 and <=6&&
        i>=0&&i<board.nodes.Count&&!Passed(i)&&board.nodes[i] is {manual:false,current:false};
    internal bool OnVictory(int i)=>MayMark(i)&&(board.nodes[i].type is "凶戾的预感" or "作战" or "紧急作战" or "险路恶敌"||
        Catalog.Stages.Any(s=>s.name==board.nodes[i].type&&s.kind is "普通" or "紧急" or "险路恶敌"));
    SamiCredit[] Stack(int i){
        var v=credits.GetValueOrDefault(i);
        return v!=null&&MayMark(i)&&(!v.Contains(SamiCredit.Full)||board.nodes[i].type==KeyNodes.Tree)?v:Array.Empty<SamiCredit>();
    }
    internal SamiCredit Credit(int i)=>Stack(i).FirstOrDefault();
    internal SamiCredit[]? Extra(int i)=>Stack(i) is {Length:>1} v?v[1..]:null;
    internal string Summary(int i)=>string.Join(" → ",Stack(i).Select(SamiPassage.Caption));
    internal bool RemoveLast(int i){
        var v=Stack(i);
        if(v.Length<=1)return credits.Remove(i);
        credits[i]=v[..^1];return true;
    }
    internal bool Mark(int i,SamiCredit kind,bool append=false){
        if(!MayMark(i)||kind is <SamiCredit.None or >SamiCredit.Full||
            kind==SamiCredit.Full&&board.nodes[i].type!=KeyNodes.Tree)return false;
        if(kind==SamiCredit.None)credits.Remove(i);
        else credits[i]=append?Stack(i).Append(kind).ToArray():new[]{kind};
        return true;
    }
    internal void ClearMarks()=>credits.Clear();
    internal bool Added(int a,int b)=>edits.GetValueOrDefault(Key(a,b));
    internal void Reset()=>edits.Clear();
    // On a long diagonal the detector can accidentally switch tracks near a
    // merge. Ask for a visual check only when the proposed leg uses such a
    // link. Neither delete a real line nor use this as a node-type feature.
    internal bool CheckDiagonal(int a,int b){
        if(a<0||b<0||a>=board.nodes.Count||b>=board.nodes.Count||a==b)return false;
        var s=board.nodes[a];var t=board.nodes[b];
        if(t.x-s.x<.30||Math.Abs(t.y-s.y)<.295)return false;
        bool Between(int k)=>board.nodes[k].y>Math.Min(s.y,t.y)+.04&&board.nodes[k].y<Math.Max(s.y,t.y)-.04;
        bool Cross(int first,int second)=>Lines().Any(e=>e.Contains(first)&&e.Contains(second));
        bool Split(int origin,int col)=>board.nodes.Select((p,i)=>(p,i)).Any(c=>c.p.col==col&&Between(c.i)&&Cross(origin,c.i));
        return Cross(a,b)&&Split(a,t.col)&&Split(b,s.col);
    }
    internal IEnumerable<int[]> Lines(bool includePassed=false){
        foreach(var e in board.edges)
            if((includePassed||!Passed(e[0])&&!Passed(e[1]))&&!edits.ContainsKey(Key(e[0],e[1])))yield return e;
        foreach(var p in edits)
            if(p.Value&&(includePassed||!Passed(p.Key.Item1)&&!Passed(p.Key.Item2)))yield return new[]{p.Key.Item1,p.Key.Item2};
    }
    internal string Action(int a,int b){
        if(!board.Valid()||board.template!="sami"||a<0||b<0||a==b||
           a>=board.nodes.Count||b>=board.nodes.Count||Passed(a)||Passed(b))return "";
        if(edits.ContainsKey(Key(a,b)))return "撤回此处";
        var x=board.nodes[a];var y=board.nodes[b];
        if(x.manual||y.manual)return "";
        if(board.edges.Any(e=>Key(e[0],e[1])==Key(a,b)))return "排除此线";
        // A correction must be explicit and cannot jump over a spot or join
        // arbitrary columns. Require two aligned nodes and a visible gap.
        if(x.col!=y.col||Math.Abs(x.x-y.x)>=.07||Math.Abs(x.y-y.y)<.02||
           board.nodes.Any(n=>n!=x&&n!=y&&n.col==x.col&&
               n.y>Math.Min(x.y,y.y)&&n.y<Math.Max(x.y,y.y))||Lines().Count()>=90)return "";
        return "补竖线";
    }
    internal bool Toggle(int a,int b){
        string action=Action(a,b);
        if(action=="")return false;
        var k=Key(a,b);
        if(!edits.Remove(k))edits[k]=action=="补竖线";
        return true;
    }
}
