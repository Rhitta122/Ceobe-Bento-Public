namespace Tide;

public sealed record SarkazFrame(Board? Map,SarkazObservation? Observation,string Notice);

// A payment prompt by itself is never a label. The selected tile, two other
// anchors, successful-change banner and settled balances must agree on both
// sides of the prompt. Screenshots, manual edits and inferred links are excluded.
public sealed class SarkazMemory
{
    sealed record Intent(Board From,int Index,long Time,string Prompt,int Squad,int Difficulty,int Unit,
                         string Context,bool Horn,int[] Recent,double[] Prior);
    Board? last,armed,whole,after,beforeChange;
    Intent? pending;
    long stamp,armedAt,seenAt;
    bool committed;
    internal bool AwaitingPicture=>pending==null&&last!=null&&!committed;
    // The journal outlives a capture session. A provisional first frame
    // cannot consume the boundary. This flag never changes payment data.
    bool replayInterrupted=true,away;
    void Fence(){replayInterrupted=true;away=false;}
    public int Delay=>pending!=null?180:armed!=null?250:last!=null?(committed?500:260):980;
    internal void InterruptCapture(AtlasSweep sweep){
        Reset();
        sweep.Reset();
    }
    public void Reset(){
        last=armed=whole=after=null;pending=null;committed=false;Fence();stamp=armedAt=seenAt=0;
    }
    public static Board Copy(Board b)=>JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(b))!;
    static bool Sure(Board b,int i)=>i>=0&&i<b.nodes.Count&&b.nodes[i].type!="未知"&&!b.nodes[i].manual&&
        !b.MindMap!.Unclear.Contains(i);
    static int Pick(Board b)=>b.MindMap!.Selected;
    static bool Confirms(Board first,Board second,bool allowChange){
        if(first.floor!=second.floor||first.MindMap!.UiMode!=second.MindMap!.UiMode)return false;
        int i=Pick(first),j=Pick(second);
        if(!Sure(first,i)||!Sure(second,j))return false;
        var a=first.nodes[i];var b=second.nodes[j];
        if(a.row!=b.row||Math.Abs(a.x-b.x)>.014||!allowChange&&a.type!=b.type)return false;
        int anchors=0;
        for(int k=0;k<first.nodes.Count;k++){
            if(k==i||!Sure(first,k))continue;
            var t=first.nodes[k];
            int n=second.nodes.FindIndex(q=>q.row==t.row&&q.col-b.col==t.col-a.col);
            if(!Sure(second,n))continue;
            if(second.nodes[n].type!=t.type||Math.Abs(second.nodes[n].x-t.x)>.014)return false;
            anchors++;
        }
        return anchors>=2;
    }
    public void Prompt(string tag,Run run,long now){
        last=after=null;committed=false;Fence();
        if(tag is not ("paid" or "free")){pending=null;armed=null;return;}
        if(pending!=null&&tag==pending.Prompt&&now>=pending.Time&&now-pending.Time<=6500)return;
        pending=null;var pre=armed;armed=null;
        if(pre==null||now<=armedAt||now-armedAt>1800||run.Sarkaz==null)return;
        int i=Pick(pre),k=SarkazData.Key(pre.nodes[i].type);
        if(k is <1 or 7 or >11)return;
        var e=new SarkazEffects(run,pre.floor);
        bool free=tag=="free";
        if(free&&e.Squad==0)return;
        var prior=SarkazForecast.Roll(e,k,free)?.P??Array.Empty<double>();
        pending=new(pre,i,now,tag,e.Squad,e.Difficulty,e.Weight,SarkazForecast.Context(e),
                    e.Horn,SarkazForecast.Recent(run.Sarkaz),prior);
    }
    static SarkazObservation? Finish(Intent plan,Board b,Run run){
        var src=plan.From;bool free=plan.Prompt=="free";
        var e=new SarkazEffects(run,b.floor);
        if(plan.Squad!=e.Squad||plan.Horn!=e.Horn||plan.Unit!=e.Weight||plan.Difficulty!=e.Difficulty||
           plan.Context!=SarkazForecast.Context(e)||!plan.Recent.SequenceEqual(SarkazForecast.Recent(e.Settings)))return null;
        Mind x=src.MindMap!.Meter,y=b.MindMap!.Meter;
        int fee=free?0:1;
        if(!x.Complete||!y.Complete||x.Capacity!=y.Capacity||x.Ideas-y.Ideas!=fee||x.Weight-y.Weight!=fee*plan.Unit)return null;
        int k=SarkazData.Key(src.nodes[plan.Index].type),outcome=SarkazData.Key(b.nodes[Pick(b)].type);
        string rule="普通";
        if(free&&plan.Squad==2){
            if(e.Horn||outcome!=5)return null;
            rule="点刺首刷";
        }else if(e.Horn){
            if(outcome!=13)return null;
            rule="先知长角";
        }else if(!SarkazForecast.Allowed(b.floor,k).Contains(outcome)||e.Has("希望时代的涂鸦")&&outcome==2)return null;
        return new(DateTime.Now,b.floor,plan.Difficulty,k,outcome,plan.Squad,free,plan.Recent,rule,plan.Context,plan.Prior);
    }
    public static bool Steady(Board? a,Board b){
        if(a==null||a.Signature()!=b.Signature()||a.MindMap?.UiMode!=b.MindMap?.UiMode)return false;
        return a.nodes.Zip(b.nodes).All(p=>Math.Abs(p.First.x-p.Second.x)<.009&&Math.Abs(p.First.y-p.Second.y)<.009);
    }
    public void Gap(long now){
        armed=last=after=null;committed=false;Fence();
        if(pending!=null&&(now<pending.Time||now-pending.Time>2600))pending=null;
        if(now<seenAt||now-seenAt>5500)whole=null;
    }
    // A short blind interval is not a new map. Fence only a confirmed
    // same-name first column that could otherwise reuse off-screen nodes.
    static bool DrawerAtRisk(Run run,Board map){
        if(run.Map?.floor!=map.floor)return false;
        var s=run.Steps.LastOrDefault(p=>p.board!=null||p.glimpse!=null);
        if((s?.board??s?.glimpse) is not {Here:null,
           MindMap:{Captured:true,Selected:<0,Onscreen:null,Meter.Complete:true} prior} old||
           old.floor!=map.floor||old.nodes.All(n=>n.col<2)||map.Here!=null||
           map.MindMap is not {Onscreen:null} now)return false;
        bool drawing=old.atlas is {Cells.Length:>0} trail&&trail.Cells.Length>old.nodes.Count;
        if(!drawing&&!(old.storyBreak&&prior.Meter!=now.Meter))return false;
        var left=old.nodes.Where(n=>n.col==0).ToArray();
        if(left.Length is <3 or >4||left.Any(n=>n.type!=left[0].type))return false;
        if(now.Selected<0){
            var next=map.nodes.Where(n=>n.col==0).ToArray();
            return next.Length==left.Length&&next.All(n=>n.type==left[0].type);
        }
        return map.edges.Count==0&&map.nodes.Count==left.Length&&map.nodes.All(n=>n.col==0&&n.type==left[0].type);
    }
    public SarkazFrame Observe(Board b,Run run,long now){
        if(!b.auto||b.floor<1||!SarkazTravel.Valid(b)||b.MindMap!.ManualMeter||b.MindMap.CheckedPrices.Count>0||b.nodes.Any(n=>n.manual)||run.Sarkaz==null){
            Reset();return new(null,null,"待核对地图");
        }
        if(now<=stamp||now-stamp>8500)Reset();
        if(last is {MindMap:{} prior}&&(last.floor!=b.floor||prior.UiMode!=b.MindMap.UiMode||
           prior.Meter.Complete&&b.MindMap.Meter.Complete&&prior.Meter!=b.MindMap.Meter))
            Fence();
        if(replayInterrupted&&!away&&run.Map is {} origin&&last is {} earlier&&
           earlier.floor==origin.floor&&b.floor==origin.floor&&
           earlier.Signature()!=origin.Signature()&&b.Signature()!=origin.Signature())away=true;
        // The changed tile can leave the viewport before it becomes stable.
        // Fence the next accepted view at the preceding journal entry, even
        // if a prompt or a gap has interrupted the rolling reader.
        if(b.MindMap.Changed&&run.Map is {MindMap.Changed:false} active)beforeChange=active;
        if(whole!=null&&(whole.floor!=b.floor||now-seenAt>5500))whole=null;
        bool steady=now-stamp<=2500&&Steady(last,b);
        bool valid=b.MindMap.Meter.Complete&&Sure(b,Pick(b));
        SarkazObservation? result=null;
        if(pending!=null){
            var t=pending;
            if(now<=t.Time||now-t.Time>6300||!valid||!Confirms(t.From,b,true)){pending=null;after=null;}
            else if(after!=null&&Confirms(after,b,false)&&after.MindMap!.Meter==b.MindMap.Meter&&
                  (after.MindMap.Changed||b.MindMap.Changed)){
                result=Finish(t,b,run);
                pending=null;after=null;
            }else after=b;
        }
        if(pending==null&&last!=null&&valid&&last.MindMap!.Meter==b.MindMap.Meter&&
            now-stamp<=1500&&Confirms(last,b,false)){
            armed=b;armedAt=now;
        }else armed=null;
        committed=steady||result!=null;
        last=b;stamp=now;
        if(!committed)return new(null,null,pending==null?"等待第二帧确认":"确认刷新结果中");
        bool changed=beforeChange!=null&&beforeChange==run.Map&&beforeChange.floor==b.floor;
        beforeChange=null;
        if(changed&&result==null)whole=null;
        Board map=SarkazScroll.Join(whole,b,result!=null);
        bool risk=replayInterrupted&&DrawerAtRisk(run,map);
        // A repeated still frame did not revisit any of the hidden columns.
        // Defer the cut until the drawer opens or we actually move and return.
        bool same=risk&&!changed&&!away&&run.Map!.Signature()==map.Signature();
        map.storyBreak=changed||risk&&!same;
        replayInterrupted=same;
        away=false;
        map.observed=true;
        if(result!=null){
            var s=map.MindMap!;
            int i=s.Selected;var effects=new SarkazEffects(run,b.floor);
            if(result.Rule=="先知长角"&&!s.Truths.Contains(i))s.Truths.Add(i);
            if(s.Refreshes.TryGetValue(i,out int used))s.Refreshes[i]=Math.Min(effects.MaxRolls,used+1);
            else if(result.Free||effects.MaxRolls==1)s.Refreshes[i]=1;
            else s.Refreshes[i]=effects.MaxRolls; // cannot assume another chance on a resumed run
            s.FirstKnown=s.FirstUsed=true;
        }
        // Detail overlays may retain only a single column. Its confirmed
        // counters still flow to the reader, but a crop is not a new full
        // reference and cannot extend the 5.5s alignment time limit.
        if(b.nodes.Any(n=>n.col!=b.nodes[0].col)){
            whole=Copy(map);seenAt=now;
        }else if(whole!=null&&(whole.MindMap?.UiMode!=b.MindMap.UiMode||result!=null||
                 b.MindMap.Changed||whole.template!=b.template||!b.MindMap.Meter.Complete||
                 whole.MindMap.Meter!=b.MindMap.Meter||b.MindMap.Unclear.Count!=0||
                 b.nodes.Count<2||whole.nodes.GroupBy(n=>n.col).Count(col=>col.Count()==b.nodes.Count&&
                     b.nodes.All(p=>p.type!="未知"&&col.Any(q=>q.row==p.row&&q.type==p.type)))!=1))whole=null;
        return new(map,result,result==null?map.message:
            $"已核对 · {SarkazData.Name(result.Before)} → {SarkazData.Name(result.After)}　"+(result.Free?"免费":"消耗 1 缕"));
    }
}
// Merge only when two frames have a unique translation. Same-name rows
// repeated across several columns do not give an unambiguous alignment.
// Old screen coordinates are excluded from hit testing by Onscreen.
public static class SarkazScroll
{
    static Dictionary<(int,int),int> Index(Board b)=>b.nodes.Select((v,i)=>(v,i)).ToDictionary(t=>(t.v.col,t.v.row),t=>t.i);
    static bool Edge(Board b,int i,int j)=>b.edges.Any(e=>e.Contains(i)&&e.Contains(j));
    static bool Confident(Board b,int i)=>b.nodes[i].type!="未知"&&!b.MindMap!.Unclear.Contains(i);
    static int? Offset(Board old,Board fresh,bool replaced){
        var map=Index(old);var candidates=new HashSet<int>();
        foreach(var a in old.nodes)foreach(var b in fresh.nodes)if(a.row==b.row)candidates.Add(a.col-b.col);
        int? answer=null;
        foreach(int shift in candidates){
            bool reject=false,edge=false,at=false,shared=false;
            var matches=new List<int>();
            var kinds=new HashSet<string>();
            for(int i=0;i<fresh.nodes.Count;i++){
                var t=fresh.nodes[i];
                if(!map.TryGetValue((t.col+shift,t.row),out int j)||!Confident(old,j)||!Confident(fresh,i))continue;
                var p=old.nodes[j];
                if(t.type!=p.type){
                    if(replaced&&fresh.MindMap!.Selected==i)continue;
                    reject=true;break;
                }
                if(p.current&&t.current)at=true;
                if(old.MindMap!.Onscreen==null||old.MindMap.Onscreen.Contains(j))shared=true;
                foreach(int previous in matches){
                    var n=fresh.nodes[previous];
                    if(Edge(fresh,previous,i)&&Edge(old,map[(n.col+shift,n.row)],j))edge=true;
                }
                matches.Add(i);kinds.Add(t.type);
            }
            if(reject||!shared||matches.Count<2||!at&&(kinds.Count<2||!edge&&matches.Count<3))continue;
            // At least one column must have the same full row pattern.
            if(!matches.Select(i=>fresh.nodes[i].col).Distinct().Any(c=>
                 old.nodes.Where(q=>q.col==c+shift).Select(q=>q.row).OrderBy(y=>y)
                    .SequenceEqual(fresh.nodes.Where(q=>q.col==c).Select(q=>q.row).OrderBy(y=>y))))continue;
            int anchor=fresh.nodes[matches[0]].col;
            if(!at&&matches.All(i=>fresh.nodes[i].col==anchor)&&
               (AtlasUnion.RepeatedStory(fresh,anchor)||AtlasUnion.RepeatedStory(old,anchor+shift)))return null;
            if(answer.HasValue)return null;
            answer=shift;
        }
        return answer;
    }
    public static Board Join(Board? previous,Board current,bool replaced=false){
        var b=SarkazMemory.Copy(current);
        if(previous is not Board a||!a.auto||!b.auto||!a.observed||!a.Valid()||!b.Valid()||
           a.floor!=b.floor||a.MindMap!.UiMode!=b.MindMap!.UiMode||
           a.nodes.Any(q=>q.manual)||b.nodes.Any(q=>q.manual))return b;
        int? offset=Offset(a,b,replaced);
        if(!offset.HasValue)return b;
        int d=offset.Value;
        var bef=a.MindMap;var now=b.MindMap;
        bool balance=bef.Meter.Complete&&bef.Meter==now.Meter;
        // Do not preserve a location while a payment, an event, or a new
        // selected node may have changed it. Require a new visible marker.
        if(!balance&&!replaced&&b.Here==null)return b;
        var locations=Index(b);
        var mapped=new Dictionary<int,int>();
        for(int i=0;i<a.nodes.Count;i++){
            var n=a.nodes[i];
            if(locations.TryGetValue((n.col-d,n.row),out int at))mapped[i]=at;
        }
        int here=b.nodes.FindIndex(q=>q.current),prior=a.nodes.FindIndex(q=>q.current);
        bool moved=here>=0&&prior>=0&&mapped.GetValueOrDefault(prior,-1)!=here;
        if(moved){
            int dest=mapped.FirstOrDefault(k=>k.Value==here,new(-1,-1)).Key;
            if(dest<0||!Edge(a,prior,dest)||a.nodes[prior].col>a.nodes[dest].col||
               bef.Visited.Contains(dest)||!Confident(a,prior)||!Confident(b,here))return b;
            if(a.nodes[prior].col==a.nodes[dest].col&&!bef.Prices.Contains(dest))return b;
        }
        // Do not fill holes inside a currently visible column. A covered
        // icon, its links and its last price must be observed anew.
        int min=b.nodes.Min(q=>q.col),max=b.nodes.Max(q=>q.col);
        now.Onscreen=Enumerable.Range(0,b.nodes.Count).ToList();
        for(int i=0;i<a.nodes.Count;i++){
            var n=a.nodes[i];
            int c=n.col-d;
            if(c>=min&&c<=max)continue;
            mapped[i]=b.nodes.Count;
            b.nodes.Add(new(){col=c,row=n.row,type=n.type,x=n.x,y=n.y,
                current=here<0&&balance&&!replaced&&n.current&&!now.Changed&&now.Selected<0});
            if(bef.Unclear.Contains(i))now.Unclear.Add(mapped[i]);
        }
        if(b.nodes.Count>40)return SarkazMemory.Copy(current);
        bool Off(int i)=>!now.Onscreen.Contains(i);
        foreach(var e in a.edges){
            if(!mapped.TryGetValue(e[0],out int u)||!mapped.TryGetValue(e[1],out int v)||!Off(u)&&!Off(v))continue;
            if(Edge(b,u,v))continue;
            b.edges.Add(new[]{u,v});
        }
        int low=b.nodes.Min(q=>q.col);
        foreach(var n in b.nodes)n.col-=low;
        foreach(var (i,j) in mapped){
            if(bef.Visited.Contains(i)||moved&&i==prior)now.Visited.Add(j);
            if(a.nodes[i].type==b.nodes[j].type&&bef.Truths.Contains(i))now.Truths.Add(j);
            if(bef.Refreshes.TryGetValue(i,out int count)&&(a.nodes[i].type==b.nodes[j].type||replaced&&j==now.Selected))
                now.Refreshes[j]=count;
        }
        now.FirstKnown=bef.FirstKnown;now.FirstUsed=bef.FirstUsed;
        if(b.nodes.Count==now.Onscreen.Count)now.Onscreen=null;
        else{
            b.source="窗口拼接";
            b.message=SarkazData.Area(b.floor)+$" · 当前 {now.Onscreen.Count} 格 · 连续读到 {b.nodes.Count} 格";
        }
        return b.Valid()?b:SarkazMemory.Copy(current);
    }
}
