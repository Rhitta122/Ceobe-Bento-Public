using System;
using System.Linq;
using System.Collections.Generic;

namespace Tide;

// Pure value layer. No Run, window capture, storage, rating model or service.
// A positive slot says that a card is present. It never says who can fight.
internal sealed class SquadEvidence
{
    internal readonly record struct Slots(int Occupied, int Unknown)
    {
        internal int Count => System.Numerics.BitOperations.PopCount((uint)Occupied);
        internal bool Sure => Unknown==0 && Count is >=2 and <=13;
    }
    internal readonly record struct Label(int Slot,string Name);
    internal sealed record Sample(long Serial,long Time,Slots Cells,string[] Aligned,
        bool Popup=false,bool Wide=false,bool Mask=false,bool Transitional=false){
        internal bool Inset{get;init;}
        internal bool Native{get;init;}
        internal SquadPhase.Mark[] Marks{get;init;}=Array.Empty<SquadPhase.Mark>();
        internal Label[]? Observed{get;init;}
        internal Label[] Glyphs{get;init;}=Array.Empty<Label>();
    }
    internal sealed record Verdict(string[] Names,string[] Extra,string[] Check,string Note,int? Count,bool Blocked){
        internal bool Recheck{get;init;}
        internal SquadPair.Proof? Pair{get;init;}
    }
    // Five global, standardized card measurements. Parameters only, with no
    // operator ID, replay timestamps, panel order, name list or connection data.
    internal static double Presence(double dark,double spread,double strip,double left,double edges)
    {
        double logit=.9671181035414127
            +1.251629691456314*(dark-.38042346111158554)/.308407409722498
            +1.228052276668416*(spread-.39809786871502995)/.277985760615706
            +1.0472287796236555*(strip-.42622828784119127)/.36728226755687593
            +1.2133263306625277*(left-.4918525918525918)/.4016407793613407
            +1.2779326846906807*(edges-.13634610611527953)/.10882395186960749;
        return 1/(1+Math.Exp(-logit));
    }
    internal static Slots Classify(ReadOnlySpan<double> value)
    {
        if(value.Length!=13)return new(0,8191);
        int yes=0,weak=0;
        for(int i=0;i<13;i++){
            var p=value[i];
            if(!double.IsFinite(p)||p<0||p>1||p is >=.15 and <=.85)weak|=1<<i;
            else if(p>.85)yes|=1<<i;
        }
        return new(yes,weak);
    }

    string theme="";
    long runId,window,last,when;
    // Only names that have actually been read can be consulted later. No
    // previous name is ever copied into a new panel to fill an empty slot.
    readonly Dictionary<string,long> support=new(StringComparer.Ordinal);
    readonly HashSet<string> seen=new(StringComparer.Ordinal);
    // One entry per physical slot from a single independent capture. Seeing
    // another operator, an intervening dialog or a different layout breaks it.
    readonly Dictionary<int,(string Name,long Since,long Last)> rows=new();
    int layout;
    bool inset,native;
    internal readonly SquadPair Pair=new();
    internal void BreakSlots(){Pair.Reset();rows.Clear();layout=0;inset=native=false;}
    static bool Similar(string x,string y)=>x!=y&&((x is "珊比" or "蒂比")&&(y is "珊比" or "蒂比")
        ||(x is "余" or "令")&&(y is "余" or "令")
        ||(x is "铃兰" or "梓兰")&&(y is "铃兰" or "梓兰"));
    (string[] Names,bool NeedNext) AtSlots(Sample sample,string[] a,string[] b,bool fits)
    {
        if(layout!=sample.Cells.Occupied||inset!=sample.Inset||native!=sample.Native)BreakSlots();
        inset=sample.Inset;native=sample.Native;
        layout=sample.Cells.Occupied;
        var secondary=fits?b:Array.Empty<string>();
        var text=sample.Observed!.Where(p=>a.Contains(p.Name)||secondary.Contains(p.Name)).ToArray();
        var ink=sample.Glyphs.Where(p=>SquadGlyph.Target(p.Name)).ToArray();
        var labels=text.Concat(ink).Distinct().ToArray();
        var current=new Dictionary<int,(string Name,long Since,long Last)>();
        var extra=new List<string>();
        bool again=false;
        // At least two ordinary, unambiguous labels must anchor the panel.
        bool Good(Label p)=>p.Slot is >=0 and <13&&(layout&(1<<p.Slot))!=0&&
            !labels.Any(q=>q!=p&&(p.Name==q.Name||p.Slot==q.Slot));
        bool anchored=text.Where(Good).Select(p=>p.Slot).Distinct().Count()>=2;
        // An ordinary unplaced reading may itself occupy the alleged empty
        // seat. Never invent a new person in a layout we cannot reconcile.
        if(!anchored||!a.All(n=>text.Any(p=>p.Name==n&&Good(p)))){
            BreakSlots();return(Array.Empty<string>(),false);
        }
        foreach(var p in labels.Where(Good)){
            bool same=rows.TryGetValue(p.Slot,out var old)&&old.Name==p.Name
                &&sample.Time>=old.Last&&sample.Time-old.Last<=3200;
            current[p.Slot]=(p.Name,same?old.Since:sample.Time,sample.Time);
            if(a.Contains(p.Name))continue;
            if(!secondary.Contains(p.Name)&&!ink.Contains(p))continue;
            if(a.Any(n=>Similar(n,p.Name))||labels.Any(q=>Similar(p.Name,q.Name)))continue;
            if(same&&sample.Time-old.Since>=250)extra.Add(p.Name);
            else again=true;
        }
        rows.Clear();
        foreach(var pair in current)rows.Add(pair.Key,pair.Value);
        if(a.Length+extra.Count>sample.Cells.Count)return(Array.Empty<string>(),false);
        return(extra.ToArray(),again&&a.Length+extra.Count<sample.Cells.Count);
    }
    internal void Reset()
    {
        support.Clear();seen.Clear();BreakSlots();theme="";
        runId=window=last=when=0;
    }
    internal Verdict Observe(string topic,long owner,long handle,Sample sample,string[] legacy,
                             int? expected,int? strips,string[] confirmed)
    {
        if(owner!=runId||topic!=theme||handle!=window){
            Reset();theme=topic;runId=owner;window=handle;
        }
        var a=legacy.Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.Ordinal).ToArray();
        var b=sample.Aligned.Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.Ordinal).ToArray();
        var cells=sample.Cells;
        int count=cells.Count;
        var none=Array.Empty<string>();
        Verdict Hold(string reason)=>new(none,none,none,reason,null,true);
        bool live=handle!=0;
        if(live){
            if(sample.Serial<=last||sample.Time<when)return Hold("已忽略重复或过期的编队画面。");
            last=sample.Serial;when=sample.Time;
        }
        if(sample.Popup||sample.Transitional){
            BreakSlots();return Hold("请等弹窗或切换动画结束，再读编队。");
        }
        // A wide or dim layout is never corrected by the statistical reader.
        // Its original OCR stays available for individual manual review.
        bool uncertain=!cells.Sure||expected!=null&&expected!=count||strips>count||
            a.Length>count||b.Length>count;
        bool clean=!uncertain&&!sample.Wide&&!sample.Mask;
        bool fits=clean&&count>=3&&b.Length>=2&&(a.Length==0||a.Intersect(b).Take(2).Count()==2)
            &&a.Union(b).Count()<=count;
        // Live frame IDs, not separate crops of the same capture, are votes.
        // A still image imported from disk neither consumes nor primes support.
        var plus=fits&&live?b.Except(a).Where(n=>support.TryGetValue(n,out long t)
            &&sample.Time-t>=250).ToArray():none;
        bool recheck=false;
        if(!live||!clean||count<3)BreakSlots();
        else if(sample.Observed!=null){
            // New grabs record positions. Older name-only observations can
            // still measure the prior rule but cannot arm slot confirmation.
            (plus,recheck)=AtSlots(sample,a,b,fits);
        }
        var proposed=a.Concat(plus).ToArray();
        var longer=confirmed.Concat(seen).Concat(clean?b:none).Distinct(StringComparer.Ordinal).ToArray();
        var overlap=proposed.Where(n=>longer.Any(p=>p.Length>n.Length&&
            p.EndsWith(n,StringComparison.Ordinal)&&!proposed.Contains(p))).ToArray();
        var emit=proposed.Except(overlap).ToArray();
        var extra=plus.Intersect(emit).ToArray();
        if(live&&clean){
            foreach(string id in a.Concat(fits?b:none).Except(overlap))
                support.TryAdd(id,sample.Time);
            foreach(string id in emit)seen.Add(id);
        }
        string note=overlap.Length>0?"姓名可能被遮挡，移开光标再读。请分别核对异格和原干员。":
            sample.Wide?"宽屏布局只保留原读数，需逐名核对。":
            sample.Mask?"卡面可能被遮挡，请手动核实本战资格。":
            uncertain?"槽位或人数待核，未补名。":
            sample.Inset&&emit.Length<count&&recheck?$"画面有 {count} 个编队位，已核 {emit.Length} 名候选。请停留一帧或手动核对。":
            emit.Length<count?(recheck||fits&&b.Length>emit.Length?"请停在编队页再读一帧。":"有名牌未读全，可手动补录。"):
            extra.Length>0?"两帧补读 "+extra.Length+" 人，确认后才记入。":"请核对姓名、技能和出战资格。";
        return new(emit,extra,overlap,note,clean?count:null,false){Recheck=recheck&&overlap.Length==0};
    }
}
