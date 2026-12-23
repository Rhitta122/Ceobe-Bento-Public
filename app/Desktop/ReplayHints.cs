using BG=Tide.BossGuide;
using System.Text.RegularExpressions;
namespace Tide;

// A read-only snapshot for one coach view. No scan directories, user history,
// map labels or scores are read or written here. Reopen/recalculate to refresh.
internal sealed class ReplayHints {
    internal record Source(int number,string bv,int part,long cid,string sha,int difficulty,
                           double seconds,bool removed,bool eof);
    internal record Cue(int number,string bv,int part,long cid,string sha,int difficulty,
                        string stage,string actor,string partner,int skill,string tag,double at,string origin);
    internal record Fact(int number,long cid,string sha,string stage,string actor,string tag,double at,
                         int cost1,int cost2,int free1,int free2,bool opening){
        internal bool Consistent()=>cost1 is >=0 and <=99&&cost2 is >=-40 and <=99&&
            free1 is >=0 and <=15&&free2 is >=0 and <=15&&(tag switch {
                "preview"=>cost1==cost2&&free1==free2,
                "rotate"=>cost2>cost1&&free2==free1+1,
                "slot"=>cost2>=0&&cost2<cost1&&free2==free1-1,
                "overdraft"=>cost2<0&&free2==free1-1,
                _=>false
            });
    }
    readonly Cue[] cues;
    readonly Fact[] observations;
    ReplayHints(Cue[] cues,Fact[]? facts=null){this.cues=cues;observations=facts??Array.Empty<Fact>();}
    static readonly ReplayHints Empty=new(Array.Empty<Cue>());
    static bool Eligible(BG.Plan plan,Run r)=>BG.Active(r)&&r.Difficulty==15&&
        plan.Target.Exact?.id is "ro3_b_5" or "ro3_b_5_b" or "ro3_b_6_b"&&
        BG.Resolve(r)?.Exact==plan.Target.Exact;
    static byte[] Read(string name){
        string path=Path.Combine(AppContext.BaseDirectory,"data","sami",name);
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        if(input.Length is <2 or >512000)throw new JsonException();
        using var stream=new MemoryStream();
        input.CopyTo(stream);
        return stream.ToArray();
    }
    internal static ReplayHints Open(BG.Plan plan,Run r){
        if(!Eligible(plan,r))return Empty;
        return Archive();
    }
    internal static ReplayHints Archive(){
        byte[]? facts=null;
        try{facts=Read("replay-facts.json");}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){}
        try{return Parse(Read("replay-verified.json"),Read("replay-hints.json"),facts);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){return Empty;}
    }
    // A missing numeric field must not silently become "any skill" or time zero.
    static T[] Rows<T>(byte[] bytes){
        using var doc=JsonDocument.Parse(bytes);
        var names=typeof(T).GetProperties().Select(p=>p.Name).ToHashSet();
        var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Array||root.GetArrayLength()>1500)throw new JsonException();
        foreach(var row in root.EnumerateArray()){
            if(row.ValueKind!=JsonValueKind.Object)throw new JsonException();
            var remaining=new HashSet<string>(names);
            foreach(var field in row.EnumerateObject())
                if(!remaining.Remove(field.Name)||field.Value.ValueKind==JsonValueKind.Null)throw new JsonException();
            if(remaining.Count!=0)throw new JsonException();
        }
        return root.Deserialize<T[]>()!;
    }
    internal static ReplayHints Parse(byte[] verified,byte[] hints,byte[]? facts=null){
        // Optional observations can be unavailable while the other files refresh.
        Fact[] details=Array.Empty<Fact>();
        if(facts!=null){
            try{details=Rows<Fact>(facts).GroupBy(f=>(f.number,f.cid,f.sha,f.stage,f.actor,f.tag,f.at))
                .Where(g=>g.Count()==1).Select(g=>g.First()).Where(f=>f.Consistent()).ToArray();}
            catch(Exception e)when(e is JsonException or InvalidOperationException or ArgumentException){}
        }
        try {
            var sources=Rows<Source>(verified);
            if(sources.Length is 0 or >79||sources.Select(x=>x.number).Distinct().Count()!=sources.Length||
                sources.Select(x=>(x.bv,x.part)).Distinct().Count()!=sources.Length||
                sources.Select(x=>x.cid).Distinct().Count()!=sources.Length||
                sources.Select(x=>x.sha).Distinct().Count()!=sources.Length)return Empty;
            var byNumber=sources.Where(x=>x.number is >=1 and <=79&&x.part is >=1 and <=3&&x.cid>0&&
                x.difficulty==15&&x.removed&&x.eof&&x.seconds is >0 and <=99999&&
                Regex.IsMatch(x.bv,@"\ABV[A-Za-z0-9]{10}\z")&&Regex.IsMatch(x.sha,@"\A[0-9A-F]{64}\z"))
                .ToDictionary(x=>x.number);
            bool Valid(Cue c)=>byNumber.TryGetValue(c.number,out var s)&&c.bv==s.bv&&c.part==s.part&&
                c.cid==s.cid&&c.sha==s.sha&&c.difficulty==s.difficulty&&c.at>=0&&c.at<s.seconds&&
                c.origin is "checked" or "astra"&&c.stage is "哨兵" or "萨米之熵" or "虚无之偶"&&
                c.tag is "preview" or "overdraft" or "rotate" or "split" or "slot"&&
                BG.Actors.TryGetValue(c.actor,out var a)&&c.skill is >=0 and <=3&&c.skill<=a.moves.Length&&
                (c.partner==""?c.tag!="split":c.partner!=c.actor&&BG.Actors.ContainsKey(c.partner));
            return new(Rows<Cue>(hints).Where(Valid)
                .GroupBy(c=>(c.number,c.at,c.actor,c.tag)).Where(g=>g.Count()==1).Select(g=>g.First()).ToArray(),details);
        }catch(Exception e)when(e is JsonException or InvalidOperationException or ArgumentException){return Empty;}
    }
    static bool Present(BG.Plan plan,Run r,string name)=>plan.Selected.TryGetValue(name,out var play)&&
        play.slot>=0&&BG.Rank(r,name)>=play.phase&&
        (r.Team.Count>0?BG.Available(r,true).Contains(name):!plan.TeamOnly&&BG.Available(r).Contains(name));
    IEnumerable<Cue> Matches(BG.Plan plan,Run r){
        if(cues.Length==0||!Eligible(plan,r))return Array.Empty<Cue>();
        return cues.Where(c=>c.stage==plan.Target.Name&&(c.partner==""||Present(plan,r,c.partner))&&
            (c is not {origin:"checked",number:37,stage:"哨兵",actor:"玛恩纳",partner:"望",tag:"split",skill:3}
                ||plan.Selected["望"].slot==3)&&
            (c.tag!="split"||SamiCombos.Cap(r)!=1)).OrderByDescending(c=>c.tag=="split");
    }
    static bool Fits(Cue c,BG.Play p)=>c.actor==p.name&&p.slot>=0&&(c.skill==0||c.skill==p.slot);
    string? Observed(Cue c,bool compact,ISet<string>? guidance=null){
        if(c.origin!="astra"||c.skill!=0||c.partner!="")return null;
        var f=observations.FirstOrDefault(x=>x.number==c.number&&x.cid==c.cid&&x.sha==c.sha&&
            x.stage==c.stage&&x.actor==c.actor&&x.tag==c.tag&&x.at==c.at);
        if(f==null)return null;
        bool texas=c is {number:48,bv:"BV1Q39CBGEBs",part:1,stage:"哨兵",actor:"德克萨斯",tag:"slot",at:4765.5};
        if(texas&&f is not {cost1:12,cost2:5,free1:7,free2:6})return null;
        string action=c.tag switch {
            "preview"=>"选位后未下场",
            "rotate"=>"撤回",
            _=>texas?"在右下落地":"落地"
        };
        string advice=c.tag switch {
            "preview"=>"先看手牌和占位，别把选位当作已经接防。",
            "rotate"=>"先确认有人接防，再按本局回费和再部署时间安排下一手。",
            "overdraft"=>"本局若不能透支，先攒足费用再下。",
            _ when f.opening&&BG.Actors[c.actor].job=="先锋"=>"开局先用先锋回费，按本局费用给下一手留费、留位。",
            _ when f.free2==0=>"若本局也已满员，先找能安全撤回的人，再安排接手。",
            _=>"下场前按本局费用和空位，给下一手留足部署资源。"
        };
        if(compact&&f.opening&&c.tag=="slot"&&BG.Actors[c.actor].job=="先锋")
            advice="开局回费，按本局费用给下一手留位。";
        if(guidance!=null&&!guidance.Add(advice))advice="";
        return $"录像中{c.actor}{action}，费用 {f.cost1}→{f.cost2}，空位 {f.free1}→{f.free2}。{advice}";
    }
    string Text(Cue c,bool compact,bool next,ISet<string>? guidance){
        var name=next&&c.skill==0&&c.tag is "preview" or "rotate"?"":c.actor+(c.skill>0?" S"+c.skill:"");
        string tip=c.tag switch {
            "preview" when compact=>$"{name}选位后看扣费和落点，仍在手牌就重选。",
            "rotate" when compact=>$"{name}撤回前先接防，留费留位等再部署。",
            "preview"=>$"{name}选位后先看扣费和落点。仍在手牌就重新选位。",
            "overdraft"=>$"录像中出现负费用。正常局先攒足再下{name}，别照抄秒数。",
            "rotate"=>$"{name}撤回前先有人接防，预留一格，等费用和再部署就绪再下。",
            "split"=>$"若{c.partner}已守稳一路，再让{name}补另一侧。先核对射程和空位。",
            _=>$"下{name}前核对实际剩余部署位，落地后再看占位变化。"
        };
        // Map-specific directions belong to the reviewed moment, not every
        // occurrence of a tag or operator in the annual catalog.
        if(c.origin=="checked")tip=(c.number,c.bv,c.part,c.stage,c.actor,c.partner,c.skill,c.tag,c.at) switch {
            (31,"BV1xvEs6cEp3",2,"萨米之熵","艾拉","",0,"slot",5130)=>
                "右路清完再把艾拉转到中路接最后一敌。先核对射程，留好空位和费用。",
            (34,"BV1zd7R6NE7p",1,"虚无之偶","锏","",3,"rotate",4986) or
            (35,"BV1g9V66iEW3",1,"虚无之偶","锏","",3,"rotate",5641)=>
                "下路清完、有人接防再撤锏。预留费用和再部署时间，末敌到前转左上蓝点，开 S3 前先查冻结。",
            (35,"BV1g9V66iEW3",1,"虚无之偶","伊内丝","",2,"slot",5389)=>
                "若开局只有六个部署位，伊内丝 S2 先在下方入口左侧回费，给高台和治疗留位。",
            (37,"BV1DdVh6GEG6",1,"哨兵","玛恩纳","望",3,"split",4918)=>
                "右侧地面留给玛恩纳 S3 蓄力和望的棋子。等首领靠近、装置就绪再配合，左路留人接防。",
            (40,"BV13oGL6YEqg",1,"哨兵","新约能天使","逻各斯",0,"split",4484.5)=>
                "左上逻各斯守稳，再让新约能天使补左下。保住右侧主阵，先核对射程和空位。",
            _=>tip
        };
        tip=Observed(c,compact,guidance)??tip;
        int t=(int)c.at;
        string seconds=(c.at%60).ToString("00.###",System.Globalization.CultureInfo.InvariantCulture);
        return $"{tip}  ·  #{c.number} P{c.part} {t/3600:00}:{t/60%60:00}:{seconds}";
    }
    // Combine only actions that already passed all squad or ticket checks.
    // Independent clips of one action still take a single slot.
    static Cue[] Actions(IEnumerable<Cue> eligible)=>eligible.DistinctBy(c=>c.tag)
        .OrderByDescending(c=>c.tag=="split").ThenByDescending(c=>c.tag=="slot").Take(2).ToArray();
    string Summary(Cue[] actions,ISet<string>? guidance=null)=>
        string.Join("\n",actions.Select((c,i)=>Text(c,actions.Length>1,i>0,guidance)));
    IEnumerable<Cue[]> Display(BG.Plan plan,Run r)=>TeamCues(plan,r).GroupBy(c=>c.actor).Take(2).Select(Actions);
    // A cost/slot observation can stand on its own even when no boss skill
    // has been curated. Never synthesize a Play or change any ticket score.
    bool OnTeamObservation(Cue c,BG.Plan plan,Run r)=>
        c is {origin:"astra",skill:0,partner:""}&&c.tag is "slot" or "rotate" or "preview" or "overdraft"&&
        (!plan.Selected.TryGetValue(c.actor,out var play)||play.slot<0)&&
        BG.Available(r,true).Contains(c.actor)&&BG.Rank(r,c.actor)>=0&&Observed(c,false)!=null;
    internal IEnumerable<(Cue cue,Fact fact)> VerifiedPairs()=>from c in cues
        where c.origin=="astra"&&c.skill==0&&c.partner==""
        from f in observations
        where c.number==f.number&&c.cid==f.cid&&c.sha==f.sha&&c.stage==f.stage&&c.actor==f.actor&&c.at==f.at&&c.tag==f.tag
        select (c,f);
    internal IEnumerable<Cue> TeamCues(BG.Plan plan,Run r)=>Matches(plan,r)
        .Where(c=>(Present(plan,r,c.actor)&&Fits(c,plan.Selected[c.actor]))||OnTeamObservation(c,plan,r));
    internal IEnumerable<string> Fight(BG.Plan plan,Run r){
        var guidance=new HashSet<string>();
        foreach(var entry in Display(plan,r))
            yield return (r.Team.Count==0?"编入后参考  ·  ":"")+Summary(entry,guidance);
    }
    // Only annotate a priced, affordable candidate already produced by RankTicket.
    // The example is no evidence of a new role or better odds.
    internal IEnumerable<Cue> TicketCues(BG.Plan plan,Run r,BG.Pick pick){
        if(plan.TeamOnly||!pick.Enough||pick.Check||pick.Cost<0||pick.Cost>0&&pick.Budget!=DraftGuide.Hope(r)||
            pick.NoNewSkill||pick.Person.name!=pick.Skill.name||!IceVouchers.Allows(r.CoachTicket,pick.Person)||
            pick.Promote&&BG.Rank(r,pick.Person.name) is not (0 or 1))return Array.Empty<Cue>();
        int level=pick.Promote||pick.Direct?2:Math.Min(1,BG.Top(pick.Person));
        if(pick.Skill.phase>level)return Array.Empty<Cue>();
        return Matches(plan,r).Where(c=>Fits(c,pick.Skill));
    }
    internal string Draft(BG.Plan plan,Run r,BG.Pick pick,bool underTeamNotes=false){
        var eligible=Actions(TicketCues(plan,r,pick));
        // Filter after selecting examples, so a repeated generic action cannot
        // be silently replaced with the next clip of that same action.
        if(underTeamNotes)eligible=eligible.Except(Display(plan,r).SelectMany(x=>x)).ToArray();
        var summary=Summary(eligible);
        return summary==""?"":$"{pick.Action}后参考  ·  "+summary;
    }
}
