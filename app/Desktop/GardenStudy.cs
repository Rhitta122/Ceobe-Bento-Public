using BG=Tide.BossGuide;
namespace Tide;

internal static class GardenStudy
{
    internal sealed record Case(int Part,string Bv,string Stage,string? Variant,string Op,double At,double End,int No,
        string Kind,string Seen,string Use,int? Price,Dictionary<string,int> Skills){
        internal string Label=>Kind switch{"hire"=>"招募","promotion" or "promote"=>"进阶","borrow"=>"助战",_=>Kind};
        internal int Shelf=>Label switch{
            "招募" or "进阶" or "助战" or "卡面待核"=>2,
            "换币" or "战后换币" or "筹谋" or "投钱" or "附着品相"=>3,
            "故肆" or "纵移" or "地图" or "资格" or "分支" or "支线"=>4,_=>1
        };
        // Replace only timestamps inside the recorded segment. Small counts,
        // damage, durations, resource values and ratios stay in the prose.
        internal string TimeText=>System.Text.RegularExpressions.Regex.Replace(Seen,@"(?<![\d./])\d{3,5}(?:\.5)?(?![\d./])(?: ?秒)?",m=>{
            if(!double.TryParse(m.Value.TrimEnd('秒',' '),System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture,out double seconds)||seconds<At||seconds>End)return m.Value;
            var t=TimeSpan.FromSeconds(seconds);
            return t.ToString(t.TotalHours>=1?@"h\:mm\:ss":@"mm\:ss")+(t.Milliseconds>0?".5":"")+" ";
        });
        internal string Clock=>TimeSpan.FromSeconds(At).ToString(@"hh\:mm\:ss");
        internal string Link=>"https://www.bilibili.com/video/"+Bv+"/?p="+Part+"&t="+(int)At;
        internal bool Matches(Stage? s)=>s!=null&&Stage==s.name&&(string.IsNullOrEmpty(Variant)||s.id==Variant);
    }
    internal sealed class Lessons
    {
        public int Uploads{get;set;}
        public Dictionary<string,int> Stats{get;set;}=new();
        public Dictionary<string,int> Crew{get;set;}=new();
        public Dictionary<string,int> Pair{get;set;}=new();
        public Dictionary<string,int> StageBase{get;set;}=new();
        public Dictionary<string,int> Picks{get;set;}=new();
        public Dictionary<string,Dictionary<string,int>> ByStage{get;set;}=new();
        public Dictionary<string,Dictionary<string,int>> Aim{get;set;}=new();
        public Dictionary<string,int[]> MAA{get;set;}=new();
        public Case[] Reviewed{get;set;}=Array.Empty<Case>();
        public string Rule{get;set;}="base";
        // Numerical parity with study.mixed. Pair keys use Python code point order.
        internal double Prior(string stage,IEnumerable<string> crew,string name){
            var p=(double)Crew.GetValueOrDefault(name)/Math.Max(1,Stats.GetValueOrDefault("withCrew"));
            int c=ByStage.GetValueOrDefault(stage)?.GetValueOrDefault(name)??0;
            double direct=(c+4*p)/(StageBase.GetValueOrDefault(stage)+4);
            var ratios=crew.Distinct().Where(a=>a!=name&&Crew.GetValueOrDefault(a)>0).Select(a=>{
                var key=string.CompareOrdinal(a,name)<0?a+"|"+name:name+"|"+a;
                return (Pair.GetValueOrDefault(key)+5*p)/(Crew[a]+5);
            });
            double mutual=ratios.DefaultIfEmpty(p).Average();
            return Math.Round(Rule switch{"stage"=>direct,"context"=>.55*direct+.45*mutual,"party"=>.75*mutual+.25*p,_=>p},9);
        }
    }
    static readonly Lazy<Lessons> data=new(()=>GardenData.Read<Lessons>("lessons"));
    internal static Lessons Model=>data.Value;
    internal static bool Has(Run r,string item)=>LunchCoach.Carry(r,item);
    internal static bool Final(Stage? s)=>s?.name is "定乾坤" or "止变";
    internal static bool Candle(Stage? s)=>s!=null&&(s.id.StartsWith("ro5_sv_")||s.name=="谋岁者");
    internal static Stage? Resolve(Run r,string target)=>Catalog.Stages.FirstOrDefault(x=>target!=""&&x.id==target)
            ??r.Stage??Catalog.Stages.FirstOrDefault(x=>x.id==r.BossGoal);
    internal static string[] Roster(Run r,Stage? s,bool team=false){
        var g=r.Garden;
        return BG.Members(r).Where(n=>{
            string id=BG.Identity(n);
            if(g?.Away.Contains(id)==true)return false;
            if(team&&!r.Team.Select(BG.Canon).Contains(n))return false;
            bool scroll=g?.InScroll.Contains(id)==true;
            if(s?.name=="末狩")return scroll;
            if(Final(s))return true;
            return !scroll&&(!Candle(s)&&!(s==null&&r.Floor>8)||g?.Guests.Contains(id)==true);
        }).ToArray();
    }
    internal static string Scope(Run r,Stage? s)=>s?.name switch{
        "末狩"=>"按大狩维天后的入卷名单预排，归队时再核精英。普通暂离另计。",
        "谋岁者"=>"收笔后仅伺烛客可出战。暂离与入卷者不补位。",
        "止变" or "定乾坤"=>"来去处按结局禁用已解除预排。另行暂离仍排除，归队后核对实际编队。",
        _ when Candle(s)||s==null&&r.Floor>8=>"仅使用本局已标记的可用伺烛客。未燃烛的灰卡不计。",
        _=>"按本局可用干员预排。暂离与入卷者不计入沿途阵容。"
    };
    internal static string[] Roles(BG.Actor a)=>a.branch switch{
        "protector" or "artsprotector" or "unyield" or "primprotector" or "shotprotector" or "fortress" or "duelist"=>new[]{"阻挡"},
        "guardian"=>new[]{"阻挡","支援治疗"},
        "fastshot"=>new[]{"常态对空","高台输出"},
        "geek" when a.name=="新约能天使"=>new[]{"常态对空","高台输出"},
        "geek" when a.name is "阿" or "空构"=>new[]{"常态对空"},
        "pioneer"=>new[]{"回费","阻挡"},
        "centurion" or "lord" or "instructor" or "reaper" or "crusher" or "hammer"=>new[]{"近战输出","阻挡"},
        "summoner"=>new[]{"召唤"},
        "slower" or "stalker"=>new[]{"牵制"},
        "executor"=>new[]{"快活补位"},
        "merchant"=>new[]{"近战输出"},
        "charger"=>new[]{"近战输出","击杀回费"},
        "incantationmedic"=>new[]{"支援治疗","高台输出"},
        "watchman"=>new[]{"支援治疗"},
        "bearer" or "agent" or "tactician" or "counsellor"=>new[]{"回费"},
        _=>a.job switch{"医疗"=>new[]{"治疗"},"重装"=>new[]{"阻挡"},"近卫"=>new[]{"近战输出"},
            "术师" or "狙击"=>new[]{"高台输出"},_=>Array.Empty<string>()}
    };
    internal static string[] Missing(Run r,Stage? s,IEnumerable<string> team){
        bool weak=Final(s)&&Has(r,"不息");
        var have=team.Where(n=>!weak||r.Garden?.Guests.Contains(BG.Identity(n))!=true).Where(BG.Actors.ContainsKey).SelectMany(n=>Roles(BG.Actors[n])).ToHashSet();
        bool boss=Final(s)||s?.kind.StartsWith("首领")==true;
        string[] need=s?.kind.StartsWith("明烛")==true?new[]{"治疗","阻挡","高台输出"}:
            Final(s)?new[]{"阻挡","治疗","回费","近战输出","高台输出"}:
            boss||Has(r,"小磨唧")?new[]{"回费","阻挡","治疗","高台输出","近战输出"}:new[]{"阻挡","高台输出","治疗","回费"};
        return need.Where(k=>!have.Contains(k)).ToArray();
    }
    internal sealed record Offer(BG.Ticket Ticket,string Verb,string Stop,string Fit,double Weight,bool Candle,bool Member,int? Hope,int Grade,bool Counts,GardenSlip? Source=null){
        internal bool Ready=>Stop=="";
        internal string Name=>Ticket.Name;
    }
    internal static Offer Compare(Run r,Stage? s,BG.Ticket t,bool rite,bool team=false,GardenSlip? source=null){
        string n=t.Name,id=BG.Identity(n);
        var act=BG.Actors[n];int? hope=GardenData.Hope(r);
        string? old=BG.Members(r).FirstOrDefault(q=>BG.Identity(q)==id);
        int rank=BG.Rank(r,n),top=BG.Top(act);
        bool own=old!=null,lit=r.Garden?.Guests.Contains(id)==true;
        bool duplicate=own&&LunchCoach.IsReserveCopy(n);
        bool only=!duplicate&&rite&&own&&rank==top;
        var stored=source==null?null:GardenStash.Find(source.Kind);
        var locked=source==null?"":GardenStash.Guard(r,source,act,t,rite);
        if(stored is {Random:true,Direct:true}&&t.Temporary)t=t with{Direct=true};
        string job=r.CoachTicket;
        string verb=duplicate?"同名待核":only?"仅秉烛":own?"进阶":t.Temporary&&t.Direct?"直升临招":t.Temporary?"临招":t.Direct?"直升招募":"招募";
        string reason=r.Done?"本局已结算":
            duplicate?"已有同名预备，核实券面和实际人数，不按进阶或燃烛算":
            locked!=""?locked:
            source==null&&job!=""&&!t.AdvanceOnly&&job!=act.job&&(rite||!LunchCoach.FormQuoted(r,job,t))?"不在所选职业":
            BG.Away(r,n)?"暂离或已入卷":
            old!=null&&old!=n?"先核对形态":
            t.AdvanceOnly&&(rite||!own||rank!=1)?"进阶券需已招精一，单独使用":
            own&&(t.Direct||t.Temporary)?"已招，与招募标记冲突":
            (t.Direct||t.AdvanceOnly)&&top<2?"无法直升精二":
            t.Temporary&&rite&&source==null?"临招与特殊招募分开核对":
            only&&lit?"已经燃烛":
            only&&t.Price!=0?"仅秉烛须核对零希望":
            own&&!only&&(top<2||rank==2)?"无可进阶阶段":
            own&&rank!=1&&!only?"先确认已招精一":
            !t.Price.HasValue?"补券面价格":t.Price>0&&hope==null?"希望待核":t.Price>hope?"希望不足":"";
        var crew=Roster(r,s,team);
        bool joins=s?.name!="末狩"&&(!Candle(s)&&!(s==null&&r.Floor>8)||rite||lit);
        if(Final(s)&&Has(r,"不息")&&(rite||lit))joins=false;
        var gaps=Missing(r,s,crew);var roles=Roles(act);
        var fills=roles.Intersect(gaps).ToArray();
        string cue=duplicate?"不同个体需手动核实":!joins?s?.name=="末狩"?"需另行入卷，当前只补沿途":Final(s)?"不息削弱伺烛客，先核余量":"尚需燃烛，目标关暂不能上":
            only?"燃烛补资格，精英不变":
            own?"进阶后核对可用技能":fills.Length>0?"补 "+string.Join("、",fills):
            roles.Length>0?"可补 "+string.Join("、",roles):"核对技能和站位";
        double fill=fills.Select(k=>2.0+(gaps.Length-Array.IndexOf(gaps,k))*.16).Sum();
        // A structural fit outranks all associations. Only the six-star order
        // within the same job was tested by holding one member out.
        double prior=act.stars==6?Model.Prior(s?.name??"",crew,n):0;
        double weight=(joins?10:0)+fill+(only&&!crew.Contains(n)?1:own&&!only&&act.moves.Any(m=>m.phase==2)?.68:0)
            +(t.Price==0?.36:0)+prior;
        return new(t,verb,reason,cue,weight,rite,own,hope,rank,joins,source);
    }
    internal static int After(Offer x)=>Math.Min(BG.Top(BG.Actors[x.Name]),x.Member||x.Ticket.Direct?2:1);
    // BV1JYDeBxERJ, 00:00:23 / 00:02:02 / 01:15:51 / 02:16:34.
    // Base costs from https://prts.wiki/w/怒潮凛冬. No attack-speed
    // assumptions, inferred mastery, relic stacking or kill attribution.
    internal static string Practice(Run r,Stage? s,string n,int rank){
        if(FirstContact.Opening(n,rank) is {Length:>0} tip)return tip;
        if(n=="赤刃明霄陈"){
            if(rank<0)return "先确认实际精英，预览里的三技能并不保证入队可用。";
            if(rank==0)return "精零仅核一技能，二技能要到精一。";
            string jump="二技能会追击。末击目标仍在且落点可部署时会移位，先看原路阻挡和移动后的治疗范围。";
            if(s?.id=="ro5_n_1_6")jump+=" 凭票入内可试下半区偏左朝右，留人接靠近出口的敌人。";
            return rank==1?jump:jump+" 三技能另看剑气行进方向，遇高地、红门或蓝门会顺时针转向。";
        }
        return Zima(r,s,n,rank);
    }
    static string Zima(Run r,Stage? s,string n,int rank){
        if(n!="怒潮凛冬")return "";
        if(rank<0)return "先核本局精英，助战预览可能显示进阶后的技能。";
        if(rank==0)return "先核精英，精零未解锁二技能。";
        bool bonus=Has(r,"摩根队长佳酿");
        bool charge=Has(r,"折戟-浴血");
        string start=rank==1?
            "精一先看二技能，七级 24/53，首轮基础还差 29。每个触发天赋的高台回 1，第二次自动开启才持续。精一没有精二的停顿。":
            "三技能面前一格连锤五次。七级 15/32，专三 20/27，先看实际技力和高台位置。";
        if(s?.id=="ro5_n_1_6")start+=" 凭票入内可试底排中间朝上，提前布好治疗。";
        if(rank>=2&&s?.id is "ro5_n_4_2" or "ro5_n_6_2")start+=s.id=="ro5_n_4_2"?
            " 贪饵可试右路向左，先留再部署费用。":" 人镇底路向左接第一批，右路另留人。";
        if(bonus)start+=rank==1?" 佳酿初始 +5，七级还差 24。":" 仅计佳酿初始 +5，七级还差 12，专三还差 2。";
        if(charge)start+=" 浴血在攻击后回 2，不能算进落地技力。";
        return start;
    }
    internal static string[] Skills(string n,int level){
        if(!BG.Actors.TryGetValue(n,out var a)||level<0)return Array.Empty<string>();
        return a.moves.Select((m,i)=>(m,i)).Where(t=>t.m.phase<=level).Select(t=>"S"+(t.i+1)+" "+t.m.name).ToArray();
    }
    internal static bool Accept(Run r,Offer choice,Stage? target,bool team=false){
        if(!choice.Ready||choice!=Compare(r,target,choice.Ticket,choice.Candle,team,choice.Source))return false;
        // A candle-only visit can target an already advanced member. It adds no recruit.
        if(choice.Verb!="仅秉烛"&&!ChoiceBridge.Admit(r,choice.Name,choice.Ticket.Price,choice.Member,!choice.Member&&After(choice)==2))return false;
        if(choice.Source is {} slot&&!GardenStash.Remove(r,slot,true))return false;
        string n=choice.Name,id=BG.Identity(n);
        int price=choice.Ticket.Price!.Value;
        if(!choice.Member)r.Roster.Add(n);
        BG.SetRank(r,n,After(choice));
        var g=GardenData.Info(r);
        if(choice.Candle&&!g.Guests.Contains(id))g.Guests.Add(id);
        if(price>0){
            // Other effects may refund hope. Wait for the receipt or a fresh HUD.
            g.OverHope=null;{r.HudStats.Remove("希望");r.Wallet?.Forget("希望");}
        }
        r.Log((choice.Source==null?"":"使用"+GardenStash.Find(choice.Source.Kind)!.Name+" · ")+choice.Verb+" · "+n+"   希望 "+price+(choice.Candle&&choice.Verb!="仅秉烛"?" · 燃烛":""));
        return true;
    }
}
