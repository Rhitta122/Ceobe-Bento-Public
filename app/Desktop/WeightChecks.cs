using BG=Tide.BossGuide;
using KB=Tide.TacticLibrary;
using Learn=Tide.TacticTrainer;
namespace Tide;
public sealed partial class Shell {
    static void CheckWeights(string path,Action<bool,string> check,Action<UIElement,string,int,int> render,Action<Shell,string> tap){
        void Test(bool ok,string note)=>check(ok,"抓位学习 · "+note);
        var corpus=Learn.Public;
        var sealedBv=AnnualStudy.Data!.holdout;
        var clean=KB.All.Where(e=>e.tag=="slot"&&!sealedBv.Contains(e.bv)).ToArray();
        Test(corpus.Rows.Length==37&&corpus.Rows.Select(x=>x.Bv).Distinct().Count()==16&&clean.Length==44&&
            corpus.Vocabulary==91&&corpus.Rows.All(o=>!sealedBv.Contains(o.Bv)),"整稿隔离，44 条部署去重并匹配技能后得到 16 稿 37 个样本");
        Test(Learn.Train(clean.Concat(clean).Reverse(),sealedBv).Version==corpus.Version&&
            Learn.Train(KB.All,null).Rows.Length==0,"重放、撤回、取消预览、封存稿和输入顺序不影响模型，缺少留出清单时停用");
        Test(Learn.Train(clean.Select(e=>e with{quick="加分",lesson="新表述"}),sealedBv).Version==corpus.Version,
            "改动速读或复述不会变成训练票数");
        Test(corpus.Folds.Count(f=>f.Pass)==2&&corpus.Folds.Any(f=>f.Stage=="虚无之偶"&&!f.Pass&&f.Videos==1)
            &&corpus.Weights.Where(x=>x.Support==1).All(x=>x.Prior==0),"分关验证闸门及单稿保护");
        Test(corpus.Weights.All(w=>w.Pooled>0&&w.Conditional>0&&w.Prior is >=0 and <=12)
            &&corpus.Folds.All(f=>double.IsFinite(f.StageLoss)&&double.IsFinite(f.PooledLoss)),"公开权重和损失均有限且有界");
        Test(Learn.Train(clean.Where(e=>e.actor!="锏"),sealedBv).Version!=corpus.Version,"增删真实部署样本会重新训练权重");
        File.WriteAllBytes(Path.Combine(path,"tactics-model.json"),JsonSerializer.SerializeToUtf8Bytes(corpus,new JsonSerializerOptions{
            WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping}));
        string root=Path.Combine(path,"weight-sandbox");
        const string stage="哨兵",actor="锏",other="克莱门莎";
        BG.Plan Plan(Run r)=>BG.Build(r,BG.Resolve(r)!);
        BG.Ticket[] offers={new(other),new(actor)};
        void Init(Run r){
            r.Difficulty=15;r.BossGoal="ro3_b_6_b";r.CoachTicket="近卫";r.HudStats["希望"]="7";
        }
        BG.Pick[] Real(Run r,Learn? m)=>BG.RankTicket(r,Plan(r),"近卫",0,offers,m);
        using(var db=new Journal(root)){
            var a=new Shell(db,true);var r=db.Current;Init(r);
            var ui=(FrameworkElement)a.Content;
            var baseM=Learn.Load(db);var raw=Real(r,null);var adjusted=Real(r,baseM);
            string Dump(BG.Pick[] p)=>string.Join(", ",p.Select(x=>x.Person.name+" "+x.Score));
            File.WriteAllLines(Path.Combine(path,"weights-demo.txt"),new[]{Dump(raw),Dump(adjusted)});
            Test(baseM.Get(stage,actor).Points==3&&baseM.Get("萨米之熵",actor).Points==1&&baseM.Get("虚无之偶",actor).Points==0,
                "同一干员按关卡独立计算，弱证据不迁移");
            Test(raw.Length==2&&raw[0].Score==raw[1].Score&&raw[0].Person.name==other&&adjusted[0].Person.name==actor&&
                adjusted[0].Learning?.Original==raw[1].Score&&adjusted[0].Score==raw[1].Score+3,"同价近卫券真实改序，显示原始分和调整值");
            Test(raw.All(x=>x.Learning==null)&&baseM.Adjust(r,Plan(r),adjusted)==adjusted&&
                BG.RankTicket(r,Plan(r),"近卫",0,null,baseM).All(x=>x.Learning==null),"重复计算不叠加，无实际券面不调整");
            var p=raw.Single(p=>p.Person.name==actor);
            bool No(BG.Pick x)=>baseM.Adjust(r,Plan(r),new[]{x}).Single().Learning==null;
            Test(No(p with{Temporary=true})&&No(p with{Direct=true})&&No(p with{Budget=null})&&No(p with{Budget=2})
                &&No(p with{Promote=true})&&No(p with{Skill=p.Skill with{phase=2}}),"临招、直升、希望不明、不够、精英未知和技能未就绪不调分");
            Test(No(p with{Score=0})&&No(p with{Lost=new[]{"前排"}})&&No(p with{Gains=Array.Empty<string>()})
                &&No(p with{Skill=p.Skill with{slot=-1}}),"不复活负收益、缺少技能、降级和无补缺候选");
            var first=raw[0];
            Test(baseM.Adjust(r,Plan(r),new[]{first with{Cost=4},p})[0].Person.name==other&&
                baseM.Adjust(r,Plan(r),new[]{first with{Temporary=true},p})[0].Person.name==other&&
                baseM.Adjust(r,Plan(r),new[]{first with{Person=first.Person with{job="重装"}},p})[1].Learning==null,
                "不跨券价、保护项与职业强行改序");
            var plan=Plan(r);
            r.Difficulty=14;Test(Real(r,baseM).All(x=>x.Learning==null),"不作用于 N14");r.Difficulty=15;
            r.BossGoal="3";
            Test(Real(r,baseM).All(x=>x.Learning==null)&&baseM.Adjust(r,plan,raw)==raw,"未指定具体首领及切换目标不复用旧计划");Init(r);
            a.iceTab=6;a.coachView=2;a.coachOffers=other+" "+actor;a.Nav(0);
            render(ui,"weights-ticket",1090,730);tap(a,"查看权重");
            render(ui,"weights-home",1080,720);render(ui,"weights-small",950,580);
            Test(a.coachView==6,"券面可进入抓位学习");
            tap(a,"看依据");Test(a.coachView==5&&a.tacReturn==6,"权重可跳回原始战术");
            tap(a,"回到权重");tap(a,"暂停学习");
            var paused=Learn.Load(db);
            Test(!paused.Enabled&&Dump(Real(r,paused))==Dump(raw),"暂停后原分、原顺序完全恢复");
            tap(a,"恢复学习");tap(a,"查看券面");
            Test(a.coachView==2&&a.coachOffers==other+" "+actor&&Learn.Load(db).Enabled,"恢复学习后保留券面和原希望");
            Test(!Learn.Rate(db,r,plan,actor,1),"未招到不能评价");
            r.Team.Add(actor);Test(!Learn.Rate(db,r,Plan(r),actor,1),"精英阶段未知不评价");
            BG.SetRank(r,actor,1);plan=Plan(r);
            Test(!Learn.Rate(db,r,plan,actor,0)&&Learn.Eligible(r,plan).SequenceEqual(new[]{actor}),"只允许已核对干员，拒绝无效评价");
            var before=JsonSerializer.Serialize(r);
            tap(a,"抓位学习");tap(a,"本局实测");render(ui,"weights-feedback",1040,680);tap(a,"有帮助");
            var learned=Learn.Load(db);
            Test(learned.Labels.Length==1&&learned.Get(stage,actor).Points>3&&learned.Get(stage,actor,r.Id).Points==3&&
                learned.Get("萨米之熵",actor).Points==1&&learned.Get(stage,other).Points==0,"有帮助提高下局权重，本局及其他关卡和干员不变");
            Test(!Learn.Rate(db,r,plan,actor,1)&&Learn.Load(db).Labels.Length==1,"同局、同关、同人不能重复刷分");
            tap(a,"没帮上");
            Test(Learn.Load(db).Get(stage,actor).Points<0&&Learn.Load(db).Labels.Length==1,"更正负反馈会降权并替换原记录");
            tap(a,"反馈记录");tap(a,"撤回反馈");
            Test(Learn.Load(db).Get(stage,actor).Points==3&&Learn.Load(db).Labels.Length==0,"撤回后权重精确恢复");
            var example=KB.All.First(e=>e.tag=="slot"&&e.stage==stage&&e.actor==actor);
            a.ShowTactic(false,example,6);tap(a,"没帮上");render(ui,"weights-case",1120,720);
            Test(Learn.Load(db).Labels.Length==1&&JsonSerializer.Serialize(r)==before,"战术库直接反馈，不写战绩、希望、地图与编队");
            db.Save();a.Close();
        }
        using(var reopened=new Journal(root)){
            var m=Learn.Load(reopened);
            Test(m.Labels.Length==1&&m.Get(stage,actor).Points==-1,"重启后从原始反馈重算相同权重");
            reopened.NewRun();var r=reopened.Current;Init(r);
            var next=Real(r,m);
            File.AppendAllText(Path.Combine(path,"weights-demo.txt"),string.Join(", ",next.Select(x=>x.Person.name+" "+x.Score))+Environment.NewLine);
            Test(next[0].Person.name==other&&next[1].Learning?.Learned.Points==-1,"跨局负反馈自动改变实际券面排序");
            Learn.Pause(reopened,true);
            Test(!Learn.Load(reopened).Enabled&&Learn.Load(reopened).Labels.Length==1,"暂停保留反馈");
            Learn.Pause(reopened,false);
            Test(Learn.Remove(reopened,m.Labels.Single())&&Real(r,Learn.Load(reopened))[0].Person.name==actor,"撤销历史反馈后重算恢复");
            r.Team.Add(actor);BG.SetRank(r,actor,1);r.Done=true;
            var closed=new Shell(reopened,true);closed.Nav(4);tap(closed,"评价本局干员");
            render((FrameworkElement)closed.Content,"weights-settled",1000,630);tap(closed,"有帮助");
            Test(Learn.Load(reopened).Labels.Length==1&&Real(r,Learn.Load(reopened)).Length==0&&r.Done,
                "结算后新局前仍能从个人数据补评，不恢复抓位或修改战绩");
            tap(closed,"撤回反馈");closed.Close();r.Done=false;
            for(int n=0;n<18;n++){
                if(n!=0){reopened.NewRun();r=reopened.Current;Init(r);r.Team.Add(actor);BG.SetRank(r,actor,1);}
                if(!Learn.Rate(reopened,r,Plan(r),actor,-1))throw new Exception("实测积累失败");
            }
            Test(Learn.Load(reopened).Get(stage,actor) is {Bad:18,Points:-10,Check.Hold:false},"多局一致反馈逐步学习且不突破限幅");
            var beforeDrift=Learn.Load(reopened).Get(stage,actor);
            for(int i=0;i<8;i++){
                reopened.NewRun();r=reopened.Current;Init(r);r.Team.Add(actor);BG.SetRank(r,actor,1);
                if(!Learn.Rate(reopened,r,Plan(r),actor,1))throw new Exception("变化复核失败");
            }
            var drift=Learn.Load(reopened);
            Test(drift.Get(stage,actor) is {Check.Hold:true,Points:3}&&drift.Get(stage,actor,r.Id-7)==beforeDrift,
                "近八次复核变差时退回公开权重，未来反馈不能影响更早的结果");
            for(int i=0;i<20;i++){
                reopened.NewRun();r=reopened.Current;Init(r);r.Team.Add(actor);BG.SetRank(r,actor,1);
                if(!Learn.Rate(reopened,r,Plan(r),actor,1))throw new Exception("恢复复核失败");
            }
            Test(Learn.Load(reopened).Get(stage,actor) is {Check.Hold:false,Points:11,Good:28,Bad:18},"退回后继续对照，后续结果稳定则自动恢复");
            var bad=reopened.Setting(Learn.Key).Replace("\"Value\":-1","\"Value\":1");
            reopened.Set(Learn.Key,bad);
            Test(Learn.Load(reopened).Broken&&!Learn.Rate(reopened,r,Plan(r),actor,1)&&reopened.Setting(Learn.Key)==bad,"反馈损坏停用并保留原文");
            reopened.Set(Learn.Key,"{");Test(!Learn.Load(reopened).Enabled,"截断数据安全退回原评分");
        }
    }
}
