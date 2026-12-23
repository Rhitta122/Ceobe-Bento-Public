namespace Tide;

// Offline journal acceptance probe: never writes a player archive. Two half
// second observations and a two-second-lag control use the same opening.
public sealed partial class Shell
{
    sealed record EntryPair(int No,int Zone,double Second,bool Exact,int Candidate,Board? Left,Board? Right,Board? Later);
    static void ReviewOpening(string dir){
        using var input=Console.OpenStandardInput();
        var samples=JsonSerializer.Deserialize<EntryPair[]>(input)??throw new InvalidDataException();
        if(samples.Length is <1 or >100)throw new InvalidDataException("回放范围");
        var result=new List<object>();
        bool Same(Board? a,Board? b)=>a?.Valid()==true&&b?.Valid()==true&&a.auto&&b.auto&&GardenFlow.SameView(a,b);
        static Board AsLive(Board b){
            var f=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(b))!;
            f.source="窗口识别";f.observed=true;
            return f;
        }
        static (bool accepted,int shown) Read(Board l,Board b,int level){
            var r=new Run{Difficulty=level};
            var one=AsLive(l);one.observed=false;
            var two=AsLive(b);var id=two.Signature();
            GardenAudit.Prepare(r,two,one);
            if(!two.Valid()||id!=two.Signature())throw new InvalidDataException("标签污染");
            var data=two.Garden!;
            int displayed=two.nodes.Select((_,i)=>GardenData.Guess(r,two,i)).Count(x=>x!=null);
            if(displayed!=data.Forecast.Length||level!=18&&(data.Anchor||displayed>0))throw new InvalidDataException("难度或显示");
            r.Take(two);
            if(GardenAudit.Review(r).Sum(t=>t.Waiting)!=displayed)throw new InvalidDataException("历史交接");
            return (data.Anchor,displayed);
        }
        foreach(var v in samples){
            if(v.No is <1 or >53||v.Zone is not (9 or 10)||v.Second<0)throw new InvalidDataException("样本范围");
            bool ok=Same(v.Left,v.Right),second=Same(v.Left,v.Later);
            var first=ok?Read(v.Left!,v.Right!,18):(false,0);
            if(ok)_=Read(v.Left!,v.Right!,17);
            var lag=second?Read(v.Left!,v.Later!,18):(false,0);
            if(v.Exact&&first.Item1&&first.Item2!=v.Candidate)throw new InvalidDataException("丢失有效提示");
            bool equal=second&&ok&&lag.Item1&&first.Item1&&
                v.Right!.Garden!.Forecast.SequenceEqual(v.Later!.Garden!.Forecast);
            result.Add(new {v.No,v.Zone,v.Second,v.Exact,v.Candidate,Same=ok,Anchored=first.Item1,Shown=first.Item2,
                Later=v.Later!=null,LaterStable=second,LaterShown=lag.Item2,LaterEqual=equal});
        }
        File.WriteAllText(Path.Combine(dir,"opening-check.json"),JsonSerializer.Serialize(result));
    }
    sealed record SampleWindow(int No,int Zone,Board?[] Frames);
    static void ReviewIntervals(string dir,bool hints=false){
        using var input=new StreamReader(Console.OpenStandardInput(),System.Text.Encoding.UTF8);
        var rows=new List<object>();
        while(input.ReadLine() is {} line){
            var s=JsonSerializer.Deserialize<SampleWindow>(line)!;
            if(s.No is <1 or >53||s.Zone is not (9 or 10)||s.Frames.Length>121||rows.Count>=2000)
                throw new InvalidDataException("检查范围");
            foreach(var t in s.Frames)if(t!=null&&(t.floor!=s.Zone||t.Garden==null||(!hints&&t.Garden.Forecast.Length!=0)||!t.Valid()))
                throw new InvalidDataException("非界园数据");
            // A score is mutable once the display gate has seen a frame.
            // Do not share mutated copies across the alternate clock phases.
            var encoded=hints?s.Frames.Select(b=>b==null?null:JsonSerializer.SerializeToUtf8Bytes(b)).ToArray():null;
            Board? At(int j)=>encoded==null?s.Frames[j]:encoded[j] is {} src?JsonSerializer.Deserialize<Board>(src):null;
            foreach(int ticks in new[]{4,5})for(int phase=0;phase<ticks;phase++)
            foreach(bool quick in new[]{false,true}){
                var run=new Run{Difficulty=18};
                int total=0,accelerated=0,confirmed=-1;
                Board? prior=null,screen=null;
                var cadence=new GardenCadence();
                for(int j=phase;j<s.Frames.Length;j+=ticks){
                    total++;cadence.Drop();
                    Board? b=At(j);
                    if(b==null){prior=null;continue;}
                    b.source="窗口识别";b.Garden!.Anchor=false;b.observed=false;
                    if(GardenFlow.SameView(prior,b)){
                        b.observed=true;
                        GardenAudit.Prepare(run,b,prior);
                        if(b.Garden.Anchor){confirmed=j;screen=b;break;}
                        if(!GardenFlow.SameView(run.Map,b))run.Take(b);
                    }
                    prior=b;
                    if(!quick||j+1>=s.Frames.Length||cadence.Delay(j*500,j*500+100,b,true)>=1000||!cadence.Take(j*500+500))continue;
                    accelerated++;total++;
                    if(At(j+1) is not {} later)continue;
                    later.source="窗口识别";later.Garden!.Anchor=false;later.observed=false;
                    if(!GardenFlow.SameView(b,later)||later.rewrite){
                        if(GardenCadence.Contradicts(b,later))prior=null;
                        continue;
                    }
                    prior=later;later.observed=true;
                    GardenAudit.Prepare(run,later,b);
                    if(later.Garden.Anchor){confirmed=j+1;screen=later;break;}
                    if(!GardenFlow.SameView(run.Map,later))run.Take(later);
                }
                if(!hints){rows.Add(new{s.No,s.Zone,ticks,phase,quick,confirmed,total,accelerated});continue;}
                int Place(int i)=>7*screen!.nodes[i].row+screen.nodes[i].col;
                var prompts=new List<object>();
                if(screen?.Garden is {} anchor){
                    foreach(var z in anchor.Forecast){
                        if(GardenData.Guess(run,screen,z.Index)==null)throw new InvalidDataException("界园显示门槛");
                        prompts.Add(new{cell=Place(z.Index),kind=z.Name,score=z.Score});
                    }
                }
                rows.Add(new{s.No,s.Zone,ticks,phase,quick,confirmed,total,accelerated,origin=screen==null?-1:Place(screen.Garden!.Origin),prompts});
            }
        }
        File.WriteAllText(Path.Combine(dir,"intervals.json"),JsonSerializer.Serialize(rows));
    }
}
