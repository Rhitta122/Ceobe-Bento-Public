using System.Text.RegularExpressions;
using BG=Tide.BossGuide;
namespace Tide;

// The public list states a team and its conditions. A separate, time-indexed
// review records what could be checked on screen. Neither becomes a run event.
internal static class Community {
    internal record Unit(string name,int skill,string module,int seenSkill=0,double seenAt=0,bool extra=false,bool uncertain=false){
        internal int Number=>seenSkill>0?seenSkill:skill;
        internal BG.Move? Move=>Number==0?null:BG.Actors[name].moves[Number-1];
        internal string Title=>name+(Move!=null?"  S"+Number+" "+Move.name:"")+
            (uncertain?"（落地待核）":extra?"（原片另见）":seenSkill!=0?"（原片，站标 S"+skill+"）":"")+(module==""?"":"  ·  "+module);
        internal bool Valid=>(!uncertain||extra)&&BG.Actors.TryGetValue(name,out var a)&&skill>=0&&skill<=a.moves.Length&&
            (skill!=0||a.moves.Length==0)&&module!=null&&
            (extra?seenSkill==0&&seenAt>0&&module=="":seenSkill==0?seenAt==0:seenSkill>0&&seenSkill<=a.moves.Length&&seenSkill!=skill&&seenAt>0);
    }
    internal record Step(double at,string text);
    internal record Note(string title,double duration,Step[] steps,string lesson,string condition);
    internal record Film(int no,string bv,string stage,string name,string source,string author,string date,
        string conditions,Unit[] team,Note? review,string? unavailable=null,string footageFlag=""){
        internal string Index=>"https://arkrog.com/relic-free/"+source;
        internal string Url(double t=0)=>"https://www.bilibili.com/video/"+bv+"/?t="+Math.Max(0,(int)t);
        internal string Label=>stage.StartsWith("ro3_e_")?"紧急 · "+name:stage.StartsWith("ro3_n_")?"普通 · "+name:name;
        internal string Caution=>conditions.Contains("拼接")?"拼接片段":conditions.Contains("概率假设")?"概率假设":
            conditions.Contains("假设")?"操作假设":conditions.Contains("bug相关",StringComparison.OrdinalIgnoreCase)?"依赖版本":footageFlag;
        internal bool Includes(int option)=>option switch{
            1=>Caution=="",2=>conditions.Length==0,3=>Caution!="",_=>true
        };
        internal bool Valid(){
            if(!Regex.IsMatch(bv,@"\ABV[0-9a-zA-Z]{10}\z")||!Regex.IsMatch(source,@"\Aro3_[a-z0-9_]+\z")||
                (stage!=source&&stage!=source.Replace("ro3_n_","ro3_e_"))||string.IsNullOrWhiteSpace(name)||
                string.IsNullOrWhiteSpace(author)||team.Length is <1 or >13||team.Any(u=>!u.Valid)||
                team.Select(u=>u.name).Distinct().Count()!=team.Length||conditions==null)return false;
            if(footageFlag is not ("" or "前后两段" or "补位不全" or "收尾换人" or "补位待核")||
               (footageFlag!=""&&review==null)||team.All(u=>u.extra))return false;
            if(unavailable!=null&&(string.IsNullOrWhiteSpace(unavailable)||review!=null))return false;
            if(review==null)return team.All(u=>u.seenSkill==0&&!u.extra);
            var x=review;
            if(!(x.duration>0&&x.duration<100000)||x.steps.Length is <3 or >40||
                new[]{x.lesson,x.title,x.condition}.Any(string.IsNullOrWhiteSpace))return false;
            double prev=-1;
            foreach(var s in x.steps){
                if(!(s.at>=0&&s.at>prev&&s.at<=x.duration)||string.IsNullOrWhiteSpace(s.text))return false;
                prev=s.at;
            }
            return prev>=x.duration*.5&&team.All(u=>(u.seenSkill==0&&!u.extra)||x.steps.Any(s=>s.at==u.seenAt&&
                s.text.Contains(u.name)&&(u.Move==null||s.text.Contains(u.Move.name.Trim('“','”')))));
        }
    }
    internal static readonly Film[] Films=Load();
    static Film[] Load(){
        try{
            var a=Catalog.Read<Film[]>("data/sami/community.json");
            var stages=Catalog.Read<Stage[]>("data/sami/stages.json").ToDictionary(x=>x.id,x=>x.name);
            return a.Where(f=>f.Valid()&&stages.GetValueOrDefault(f.stage)==f.name).DistinctBy(f=>f.bv).ToArray();
        }catch(Exception e)when(e is IOException or JsonException or ArgumentException or NullReferenceException or UnauthorizedAccessException){
            return Array.Empty<Film>();
        }
    }
    internal enum Status { Enough, Unknown, Locked, Missing }
    internal record Slot(Unit Hero,Status State);
    internal record Overlap(Film Data,Slot[] Items){
        internal int Same=>Items.Count(v=>v.State!=Status.Missing);
        internal int Ready=>Items.Count(v=>v.State==Status.Enough);
        internal int Missing=>Items.Length-Same;
    }
    internal static Overlap Compare(Film f,Run run,HashSet<string> have){
        Status Check(Unit u){
            if(!have.Contains(u.name))return Status.Missing;
            int need=u.Move?.phase??0;
            if(need==0)return Status.Enough;
            int rank=BG.Rank(run,u.name);
            return rank<0?Status.Unknown:rank<need?Status.Locked:Status.Enough;
        }
        return new(f,f.team.Where(u=>!u.uncertain).Select(u=>new Slot(u,Check(u))).ToArray());
    }
    internal static Overlap[] Match(IEnumerable<Film> options,Run run,bool team){
        var have=BG.Available(run,team).ToHashSet();
        var a=options.Where(f=>f.unavailable==null).Select(f=>Compare(f,run,have));
        // No account inventory, module inference, win probabilities or auto-selection.
        return a.OrderByDescending(x=>x.Data.review!=null)
            .ThenByDescending(x=>have.Count==0?0:(x.Ready*2+x.Same)/(double)x.Items.Length)
            .ThenByDescending(x=>x.Ready).ThenByDescending(x=>x.Same)
            .ThenBy(x=>x.Data.no).ToArray();
    }
    internal static string[] Auto(Run run){
        if(run.BossGoal=="")return run.StageId==""?Array.Empty<string>():new[]{run.StageId};
        var t=BG.Resolve(run);
        if(t==null)return Array.Empty<string>();
        return BG.Routes.Where(r=>r.ending==t.Ending&&t.May(r.id)).Select(r=>r.id).ToArray();
    }
}
