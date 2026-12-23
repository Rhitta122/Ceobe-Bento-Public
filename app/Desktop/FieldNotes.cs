using System.Security.Cryptography;
using System.Text.RegularExpressions;
using static Tide.V2;
namespace Tide;

// Supplemental recordings are historical tests and teaching examples only.
// There is deliberately no path into AnnualStudy.Rows or the player's journal.
internal static class FieldNotes {
    internal record Bill(double at,int before,bool vertical,int credit,bool enter,int after,int? lifeBefore,int? lifeAfter){
        internal SamiPassage Passage=>new(before,vertical,credit switch{
            0=>SamiCredit.None,6=>SamiCredit.Full,1=>SamiCredit.Plunder,_=>(SamiCredit)99
        },enter);
        internal bool Valid=>Passage.Valid&&after==Passage.After&&
            (lifeBefore==null&&lifeAfter==null||lifeBefore>=lifeAfter&&lifeAfter>0&&lifeBefore-lifeAfter<=2*Passage.Charges);
        internal string Text(){
            var pay=Passage;
            var parts=new List<string>{before+" 点"};
            if(vertical)parts.Add("纵移 −1");
            if(credit==1)parts.Add("过点 +1");
            if(credit==6)parts.Add("回至 "+pay.Available);
            if(enter)parts.Add("入迷境 −1");
            if(pay.Charges==0&&credit==0)parts.Add("未扣点");
            parts.Add("余 "+after);
            return string.Join("  →  ",parts)+(lifeBefore!=null?$"    生命上限 {lifeBefore} → {lifeAfter}":"");
        }
    }
    internal record Note(AnnualStudy.Part source,string group,string title,BossFilms.Step[] steps,string lesson,Bill[] ledger);
    internal record Group(string group,int parts,int n,int bv,int targets,int @base,int pairs,double baseLoss,double loss,int routes);
    internal record Set(int schema,bool final,string annual,string plan,int seconds,int frames,Group[] groups,Note[] notes,BossFilms.Case[] cases);
    internal static readonly Set? Current=Load(1);
    internal static readonly Set? Meter=Load(2);
    internal static readonly Set? Full=Load(3);
    static IEnumerable<Set> Books=>new[]{Current,Meter,Full}.OfType<Set>();
    internal static Note[] Notes=>Books.SelectMany(x=>x.notes).ToArray();
    internal static BossFilms.Case[] Cases=>Books.SelectMany(x=>x.cases).ToArray();
    static Set? Load(int schema){
        try{
            var filename=schema switch{1=>"supplement.json",2=>"gauge.json",3=>"fullmeter.json",_=>throw new ArgumentException()};
            var path=Path.Combine(AppContext.BaseDirectory,"data","sami",filename);
            if(!File.Exists(path)||new FileInfo(path).Length>1500000)return null;
            byte[] raw=File.ReadAllBytes(path);
            if(Convert.ToHexString(SHA256.HashData(raw))!=File.ReadAllText(Path.ChangeExtension(path,"sha256")).Trim())return null;
            var content=JsonSerializer.Deserialize<Set>(raw);
            return content!=null&&Valid(content,schema==2,schema==3)?content:null;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or
            ArgumentException or NullReferenceException or OverflowException or NotSupportedException){return null;}
    }
    internal static bool Valid(Set d,bool meter=false,bool six=false){
        var rows=d.notes;
        if(!AnnualStudy.Ready||meter&&six||d.schema!=(six?3:meter?2:1)||!d.final||d.annual!=AnnualStudy.Digest||d.plan.Length!=64||
            rows.Length!=(six?6:meter?12:15)||d.seconds!=(six?38916:meter?77668:98307)||rows.Sum(r=>r.source.seconds)!=d.seconds||rows.Sum(r=>r.source.frames)!=d.frames||
            rows.Select(r=>r.source.bv).Distinct().Count()!=rows.Length||rows.Select(r=>r.source.sha).Distinct().Count()!=rows.Length||
            rows.Select(r=>r.source.cid).Distinct().Count()!=rows.Length)return false;
        if(six){
            if(d.plan!="B194C2DCCB180884106C2C8303407FABF82ED6F51C9E7E61512EA8F10538357E"||
                Current==null||Meter==null||d.groups.Length!=0||rows.Any(r=>r.group!="verification"||
                Current.notes.Concat(Meter.notes).Any(n=>n.source.bv==r.source.bv||n.source.sha==r.source.sha||n.source.cid==r.source.cid)))return false;
        }else if(meter){
            if(Current==null||d.groups.Length!=0||rows.Count(r=>r.group=="pilot")!=3||rows.Count(r=>r.group=="blind")!=9||
                rows.Any(r=>Current.notes.Any(n=>n.source.bv==r.source.bv||n.source.sha==r.source.sha||n.source.cid==r.source.cid)))return false;
        }else if(d.groups.Length!=2||d.groups[0].group!="focus"||d.groups[1].group!="additional"||
            d.groups.Any(g=>g.parts!=(g.group=="focus"?3:12)||g.parts!=rows.Count(r=>r.group==g.group)||
                g.bv<1||g.bv>g.parts||g.targets<g.pairs||g.targets<g.@base||g.pairs<0||g.@base<0||g.targets>g.n||
                g.routes<0||g.loss is <0 or >2||g.baseLoss is <0 or >2))return false;
        foreach(var n in rows){
            var p=n.source;
            if(!Regex.IsMatch(p.bv,@"\ABV[A-Za-z0-9]{10}\z")||!Regex.IsMatch(p.sha,@"\A[0-9A-F]{64}\z")||
                p.cid<1||p.part is <1 or >3||p.seconds is <=0 or >99999||Math.Abs(p.seconds*2-p.frames)>2||
                !p.removed||!p.reachedEof||p.gaps!=0||p.rows.Length+p.seen.Length+p.draft.Length!=0||
                string.IsNullOrWhiteSpace(n.title)||string.IsNullOrWhiteSpace(n.lesson)||n.steps.Length<3||
                AnnualStudy.Parts.Any(a=>a.bv==p.bv||a.cid==p.cid||a.sha==p.sha))return false;
            bool Sequence(IEnumerable<double> points){
                double last=-1;
                foreach(double t in points){
                    if(!double.IsFinite(t)||t<0||t>=p.seconds||t<=last)return false;
                    last=t;
                }
                return true;
            }
            if(!Sequence(n.steps.Select(s=>s.at))||!Sequence(n.ledger.Select(s=>s.at))||
                n.steps.Any(s=>string.IsNullOrWhiteSpace(s.note))||n.ledger.Any(s=>!s.Valid))return false;
        }
        return d.cases.Length>0&&d.cases.Select(c=>c.Key).Distinct().Count()==d.cases.Length&&
            d.cases.All(c=>rows.Any(n=>n.source.bv==c.bv&&n.source.cid==c.cid&&n.source.sha==c.sha&&n.source.part==c.part));
    }
    internal static void Check(Action<bool,string> ok){
        if(Current is not {} d){
            ok(!File.Exists(Path.Combine(AppContext.BaseDirectory,"data","sami","supplement.json")),"补充复盘未启用");
            return;
        }
        var bills=Notes.SelectMany(n=>n.ledger).ToArray();
        if(File.Exists(Path.Combine(AppContext.BaseDirectory,"data","sami","gauge.json")))
            ok(Meter is {} m&&Valid(m,true)&&!Valid(m)&&Notes.Length==27+(Full?.notes.Length??0)&&
               Notes.All(n=>n.source.rows.Length+n.source.draft.Length+n.source.seen.Length==0),
               "独立读数复测的实走笔记另计，不把人工读数、战斗或自动标签混入年度预测");
        if(File.Exists(Path.Combine(AppContext.BaseDirectory,"data","sami","fullmeter.json")))
            ok(Full is {} f&&Valid(f,six:true)&&!Valid(f,true)&&Notes.Length==33&&
                !Valid(f with{plan=new string('0',64)},six:true)&&
                !Valid(f with{notes=f.notes.Select((n,i)=>i==0?n with{source=Meter!.notes[0].source}:n).ToArray()},six:true),
                "满点检查的 6 段与其余 27 段隔离，逐一校验原片和抽取计划");
        ok(bills.All(x=>x.Valid&&!(x with{after=x.after+1}).Valid)&&bills.Any(b=>b.vertical&&b.enter&&b.credit==6)&&
            bills.Any(b=>!b.vertical&&b.enter&&b.before==0)&&bills.Any(b=>b.vertical&&b.before==b.after)&&
            bills.Any(b=>!b.vertical&&!b.enter&&b.after==b.before),"实录逐笔复算 "+bills.Length+" 组，含回满、过点回补、取消与两笔扣费");
        ok(!Valid(d with{annual="mismatch"})&&!Valid(d with{notes=d.notes.Skip(1).Append(d.notes[1]).ToArray()})&&
            !Valid(d with{notes=d.notes.Select((r,i)=>i!=0?r:r with{source=AnnualStudy.Parts[0]}).ToArray()}),
            "拒绝混入年度样本、重复稿件和错误的资料版本");
        ok(Cases.All(c=>BossFilms.Cases.Any(s=>s.Data==c&&s.Earlier().Length==0))&&
            AnnualStudy.Rows.All(e=>!Notes.Any(n=>n.source.bv==e.Source.bv)),
            "补充首领时码与原片绑定。不会用早期的抓位自动记录训练或冒充人工核实");
    }
}
