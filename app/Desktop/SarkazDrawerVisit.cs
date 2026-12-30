namespace Tide;

// Slots are relative to the first measured row of this frame. No part of this
// structure is stored in the run, exported, or used as evidence of a purchase.
internal sealed record DrawerPage(int Width,int Height,double Pitch,int Count,int[] Slots,int[] Blocked,int[] Used,string[] Retire);

// A visit is confined to the live, continuously open drawer of a single input.
// Strong overlaps position rows. A quick jump with too few landmarks remains
// a separate strip and can only be joined by a later, well anchored bridge.
internal sealed class SarkazDrawerVisit {
    sealed class Strip {
        internal readonly Dictionary<int,Item> Seen=new();
        internal readonly Dictionary<string,int> Where=new(StringComparer.Ordinal);
        // Keep both sides of an identity after it is used. A different item
        // in that slot, or a moved item under a cursor, invalidates geometry.
        internal readonly Dictionary<int,string> Occupants=new();
        internal bool Put(int slot,string id,Item? item){
            if(Where.TryGetValue(id,out int old)&&old!=slot||
                Occupants.TryGetValue(slot,out var other)&&other!=id)return false;
            Occupants[slot]=id;Where[id]=slot;
            if(item!=null)Seen[slot]=item;
            else Seen.Remove(slot);
            return true;
        }
        internal bool Include(Strip other,int offset){
            foreach(var (slot,id) in other.Occupants)
                if(!Put(offset+slot,id,other.Seen.GetValueOrDefault(slot)))return false;
            return true;
        }
        // Used identities can contradict an alignment but cannot establish it.
        internal (bool conflict,int? shift) Match(Strip next){
            int count=0,cols=0,first=-1;
            int? offset=null;
            bool spans=false;
            foreach(var (id,slot) in next.Where){
                if(!Where.TryGetValue(id,out var at)||!Seen.ContainsKey(at)||!next.Seen.ContainsKey(slot))continue;
                int d=at-slot;
                if(d%3!=0||offset.HasValue&&d!=offset.Value)return(true,null);
                offset=d;
                if(count==0)first=slot/3;
                if(slot/3!=first)spans=true;
                count++;
                cols|=1<<(slot%3);
            }
            if(offset is int shift&&next.Occupants.Any(p=>
                Occupants.TryGetValue(p.Key+shift,out var old)&&old!=p.Value||
                Where.TryGetValue(p.Value,out int at)&&at!=p.Key+shift))return(true,null);
            return(false,count>=3&&spans&&(cols&(cols-1))!=0?offset:null);
        }
    }
    const int MaxGap=4600,MaxItems=300,MaxParts=12;
    readonly List<Strip> strips=new();
    readonly HashSet<string> retired=new(StringComparer.Ordinal);
    object? owner,window;
    long runId,observed,fast,lastCover,serial;
    int epoch,width,height;
    double pitch;
    bool paused,overflow;
    string last="";
    // A layout break is not proof the player has opened another drawer.
    void BreakLayout(){
        strips.Clear();fast=0;pitch=0;paused=false;last="";serial++;
    }
    internal void Reset(){
        BreakLayout();
        owner=window=null;retired.Clear();overflow=false;
        observed=lastCover=0;
    }
    internal bool Moving(long now)=>strips.Count>0&&now>=observed&&now<=fast;
    internal void Cover(long now){
        if(now<=observed||now<=lastCover)return;
        if(now-observed>MaxGap)Reset();
        lastCover=now;paused=true;
    }
    static HeldSheet Rejected()=>new HeldSheet(Array.Empty<Item>(),0){ReviewOnly=true};
    internal HeldSheet Push(object who,long id,int token,object input,long now,HeldSheet page){
        if(page.Drawer is not {} p||!page.ReviewOnly||page.Visit||page.Earlier.Length!=0||
            p.Width<1||p.Height<1||!double.IsFinite(p.Pitch)||p.Pitch<=0||
            p.Count is <6 or >18||p.Slots.Length!=page.Items.Length||p.Slots.Length<6||
            p.Retire.Length!=p.Used.Length||p.Slots.Concat(p.Blocked).Any(i=>i<0||i>=p.Count)||
            p.Used.Any(i=>!p.Blocked.Contains(i))||p.Used.Distinct().Count()!=p.Used.Length||
            p.Blocked.Distinct().Count()!=p.Blocked.Length||p.Slots.Intersect(p.Blocked).Any()||
            p.Slots.Distinct().Count()!=p.Slots.Length||p.Retire.Any(string.IsNullOrWhiteSpace)||
            page.Items.Select(i=>i.id).Concat(p.Retire).Distinct(StringComparer.Ordinal).Count()!=page.Items.Length+p.Used.Length){
            BreakLayout();return Rejected();
        }
        if(owner!=null&&token<epoch)return Rejected() with{OutOfOrder=true};
        if(now<=observed||now<=lastCover)
            return page with{Items=page.Items.Where(item=>!retired.Contains(item.id)).ToArray(),
                Drawer=null,Visit=true,Parts=1,VisitId=serial,OutOfOrder=true};
        if(!ReferenceEquals(who,owner)||id!=runId||token!=epoch||!ReferenceEquals(input,window)||now-observed>MaxGap)
            Reset();
        if(width!=p.Width||height!=p.Height||Math.Abs(pitch-p.Pitch)>pitch*.04)BreakLayout();
        if(!overflow){
            foreach(string used in p.Retire){
                if(retired.Count==MaxItems&&!retired.Contains(used)){overflow=true;break;}
                retired.Add(used);
            }
        }
        if(overflow){BreakLayout();observed=now;return Rejected();}
        var source=new Strip();
        for(int i=0;i<page.Items.Length;i++){
            Item item=page.Items[i];
            source.Put(p.Slots[i],item.id,retired.Contains(item.id)?null:item);
        }
        for(int i=0;i<p.Used.Length;i++)source.Put(p.Used[i],p.Retire[i],null);
        foreach(var piece in strips)
            foreach(string used in p.Retire)
                if(piece.Where.TryGetValue(used,out int at))piece.Seen.Remove(at);
        var matches=new List<(Strip strip,int offset)>();
        foreach(var piece in strips){
            var (conflict,delta)=piece.Match(source);
            if(conflict){BreakLayout();matches.Clear();break;}
            if(delta is int shift)matches.Add((piece,shift));
        }
        if(matches.Count==0&&(paused||now-observed>1650||strips.Count>=MaxParts))BreakLayout();
        Strip combined=new();
        foreach(var (piece,delta) in matches){
            if(!combined.Include(piece,-delta)){
                BreakLayout();combined=new Strip();break;
            }
            strips.Remove(piece);
        }
        if(!combined.Include(source,0)){
            BreakLayout();combined=source;
        }
        if(combined.Occupants.Count+strips.Sum(s=>s.Occupants.Count)>MaxItems){
            BreakLayout();combined=source;
        }
        strips.Insert(0,combined);
        owner=who;runId=id;epoch=token;window=input;observed=now;paused=false;
        width=p.Width;height=p.Height;if(pitch==0)pitch=p.Pitch;
        if(page.Key!=last){fast=now+1550;last=page.Key;}
        var all=new Dictionary<string,Item>(StringComparer.Ordinal);
        foreach(var piece in strips)
            foreach(var pair in piece.Seen.OrderBy(t=>t.Key))all.TryAdd(pair.Value.id,pair.Value);
        var current=source.Seen.Values.Where(t=>combined.Where.ContainsKey(t.id)).Select(t=>t.id).ToHashSet(StringComparer.Ordinal);
        var earlier=all.Keys.Where(k=>!current.Contains(k)).ToArray();
        var separate=all.Keys.Where(k=>!combined.Where.ContainsKey(k)).ToArray();
        // The result is for the review surface only. Never re-submit it as a
        // current page or pass it to the recommendation and spend trackers.
        return page with{Items=all.Values.ToArray(),Drawer=null,Visit=true,VisitId=serial,Earlier=earlier,
            Separate=separate,Parts=strips.Count,Unread=p.Count-current.Count};
    }
}
