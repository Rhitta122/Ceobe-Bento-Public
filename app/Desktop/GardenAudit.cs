namespace Tide;

// Only local, double-read window observations can participate. A cell's grid
// coordinate survives clipped columns and reindexing. Screenshots are inert.
internal static class GardenAudit
{
    internal sealed record Mark(string Tile,string Suggestion,int Score,string? Actual,bool Disputed){
        internal bool Resolved=>!Disputed&&Actual!=null;
        internal bool Right=>Resolved&&Actual==Suggestion;
        internal string Result=>Disputed?"冲突 · 排除":Actual==null?"尚未核实":Right?"吻合":"实为"+Actual;
    }
    internal sealed record Sheet(int Zone,DateTime Started,Mark[] Rows){
        internal int Correct=>Rows.Count(z=>z.Right);
        internal int Closed=>Rows.Count(z=>z.Resolved);
        internal int Conflict=>Rows.Count(z=>z.Disputed);
        internal int Waiting=>Rows.Length-Closed-Conflict;
    }
    static int Cell(Spot x)=>x.row*7+x.col;
    static int Start(Board b)=>Cell(b.nodes[b.Garden!.Origin]);
    static Spot? At(Board b,int tile){
        int i=b.nodes.FindIndex(n=>Cell(n)==tile);
        return i<0||b.Garden!.Weak.Contains(i)?null:b.nodes[i];
    }
    internal static bool Trust(Board b)=>b.observed&&b.auto&&b.source=="窗口识别"&&b.floor is 9 or 10&&b.Garden is {DeskFit:false,HudFit:false}&&!b.rewrite&&b.Valid();
    static bool Early(Board b){
        var g=b.Garden!;
        var secure=b.nodes.Where((n,i)=>!g.Weak.Contains(i)).ToArray();
        return g.Eligible&&secure.Length>=18&&secure.Count(x=>x.type!="未明") is >=4 and <=10;
    }
    static IEnumerable<Board> History(Run r,int zone)=>r.Steps.Where(s=>s.board?.floor==zone&&s.board.Garden!=null)
        .Select(s=>s.board!).Where(Trust);
    // Score only the first eligible prefix. Later displays carry a surviving
    // prediction forward, never refit or pick another forecast on a reveal.
    internal static void Prepare(Run r,Board b,Board? prior){
        if(b.Garden is not {} g||b.floor<9)return;
        var predictions=g.Forecast;g.Forecast=Array.Empty<GardenGuess>();g.Anchor=false;
        if(!Trust(b)||r.Difficulty!=18||r.Done||prior?.Garden is not {} before||!prior.Valid()||
           prior.rewrite||!prior.auto||prior.source!="窗口识别"||!GardenFlow.SameView(prior,b))return;
        int origin=Start(b);
        var history=History(r,b.floor).ToList();
        if(history.Any(p=>Start(p)!=origin))return;
        var first=history.FirstOrDefault(p=>p.Garden!.Anchor);
        if(first==null){
            if(!Early(b)||!Early(prior)||history.Any(p=>p.nodes.Count(x=>x.type!="未明")>10))return;
            g.Anchor=true;
            g.Forecast=predictions.Where(z=>before.Forecast.Contains(z)&&!g.Weak.Contains(z.Index)
                &&!history.Any(p=>At(p,Cell(b.nodes[z.Index])) is {type:not "未明"})).ToArray();
            return;
        }
        var left=new List<GardenGuess>();
        foreach(var z in first.Garden!.Forecast){
            int tile=Cell(first.nodes[z.Index]);
            if(At(b,tile) is not {type:"未明"}||history.Any(p=>At(p,tile) is {type:not "未明"}))continue;
            left.Add(z with{Index=b.nodes.FindIndex(x=>Cell(x)==tile)});
        }
        g.Forecast=left.ToArray();
    }
    internal static IEnumerable<Sheet> Review(Run r){
        if(r.Difficulty!=18)yield break;
        foreach(int zone in new[]{9,10}){
            var boards=History(r,zone).ToList();
            int j=boards.FindIndex(b=>b.Garden!.Anchor&&Early(b));
            if(j<0)continue;
            var first=boards[j];int origin=Start(first);
            var later=boards.Skip(j+1).ToArray();
            var report=new List<Mark>();
            foreach(var z in first.Garden!.Forecast){
                var spot=first.nodes[z.Index];int pos=Cell(spot);
                if(At(first,pos)?.type!="未明"||boards.Take(j).Any(p=>At(p,pos) is {type:not "未明"}))continue;
                string? actual=null;bool conflict=false;
                foreach(var b in later){
                    if(Start(b)!=origin||b.Garden!.Anchor){conflict=true;break;}
                    var s=At(b,pos);
                    if(s==null)continue;
                    if(s.type=="未明"){if(actual!=null){conflict=true;break;}continue;}
                    if(actual!=null&&s.type!=actual){conflict=true;break;}
                    actual=s.type;
                }
                report.Add(new(GardenData.Pos(spot),z.Name,z.Score,actual,conflict));
            }
            if(report.Count!=0)yield return new(zone,first.time,report.ToArray());
        }
    }
}
