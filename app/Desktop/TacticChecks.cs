using KB=Tide.TacticLibrary;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell {
    static void CheckTacticUI(string path,Action<bool,string> test,Action<UIElement,string,int,int> render,Action<Shell,string> tap){
        var all=KB.All;
        test(all.Length==68&&all.DistinctBy(e=>e.Id).Count()==68&&all.Count(e=>e.Brief)==53&&
            all.DistinctBy(e=>e.actor).Count()==24&&all.DistinctBy(e=>e.bv).Count()==23,"战术库 · 68 个唯一动作，53 条速读按原动作合并，23 稿 24 名干员");
        var annotated=all.Where(e=>e.quick.StartsWith("【")).ToArray();
        test(annotated.Length==44&&annotated.All(e=>!AnnualStudy.Data!.holdout.Contains(e.bv)&&
            e.quick.Contains(e.actor)&&e.caution!=""&&e.quick.Length<=44&&e.caution.Length<=32),
            "分工复盘 · 带主题的速读均对应原干员和风险提示，未混入留出稿");
        test(annotated.Select(e=>e.quick.Split('】')[0]).Distinct().Count()>=5&&
            annotated.All(e=>e.Matches(e.quick.Split('】')[0].TrimStart('【'),"")),
            "分工复盘 · 速读可以按战术主题检索");
        test(all.Count(e=>e.tag=="preview")==5&&all.Count(e=>e.tag=="rotate")==9&&all.Count(e=>e.tag=="slot")==54,
            "战术库 · 预览、撤回与部署分别归档");
        var archive=ReplayHints.Archive();
        int Valid(params KB.Entry[] rows)=>KB.Validate(new KB.Pack(1,"sami",15,Array.Empty<string>(),rows),archive).Length;
        var one=all.First(e=>e.Brief);
        test(Valid(one)==1&&Valid(one,one)==0&&Valid(one with{sha=new string('0',64)})==0&&
            Valid(one with{bv="BV0000000000"})==0,"战术库 · 拒绝同条重复及伪造来源");
        test(Valid(one with{cost1=one.cost1+1})==0&&Valid(one with{before=one.at})==0&&
            Valid(one with{at=one.at+1})==0&&Valid(one with{limit=""})==0&&Valid(one with{caution=""})==0,
            "战术库 · 拒绝数值错配、时序异常或丢失原限制");
        test(all.Any(e=>e.actor=="玛恩纳"&&e.Matches("叔叔",""))&&
             all.All(e=>e.Matches("本地备注","本地备注")&&!e.Matches("没有此记录 123456","")),
             "战术库 · 支持别名、组合搜索及私人备注");
        string where=Path.Combine(path,"tactic-run");
        string id="",star="";
        using(var journal=new Journal(where)){
            var a=new Shell(journal,true);
            var r=a.run;r.Difficulty=15;r.BossGoal="ro3_b_5_b";r.Team=new(){"逻各斯"};BG.SetRank(r,"逻各斯",2);
            var plan=BG.Build(r,BG.Resolve(r)!);
            var current=KB.ForTeam(plan,r);
            test(current.Length==2&&current.All(x=>x.stage=="虚无之偶"&&x.actor=="逻各斯")&&current[0].tag=="slot",
                "战术库 · N15 实际编队匹配精英和具体关卡，部署优先于预览");
            r.Difficulty=14;test(KB.ForTeam(plan,r).Length==0,"战术库 · N14 不自动引用 N15 战术");r.Difficulty=15;
            r.BossGoal="ro3_b_6_b";test(KB.ForTeam(plan,r).Length==0,"战术库 · 目标变更后不引用旧计划");r.BossGoal="ro3_b_5_b";
            r.Team=new(){"伊内丝"};test(KB.ForTeam(plan,r).All(e=>e.actor!="逻各斯"),"战术库 · 换队后不推荐旧队员");r.Team=new(){"逻各斯"};
            var ui=(FrameworkElement)a.Content;
            T? Find<T>(DependencyObject root,string name) where T:FrameworkElement{
                if(root is T node&&node.Name==name)return node;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);++i){
                    var child=Find<T>(VisualTreeHelper.GetChild(root,i),name);
                    if(child!=null)return child;
                }
                return null;
            }
            TextBox Field(string name)=>Find<TextBox>(ui,name)??throw new Exception("未显示 "+name);
            a.iceTab=6;a.coachView=0;a.Nav(0);
            render(ui,"tactics-fight",1080,710);tap(a,"战术详情");
            render(ui,"tactics-focus",1080,710);
            test(a.coachView==5&&a.tacSelected==current[0].Id&&a.tacText=="逻各斯","战术库 · 从打法直接定位对应干员的具体动作");
            tap(a,"回到打法");test(a.coachView==0,"战术库 · 返回原打法");
            tap(a,"战术库");tap(a,"重置");render(ui,"tactics-home",1170,740);
            Field("TacticFind").Text="不存在该干员";render(ui,"tactics-empty",950,580);tap(a,"查看全部");
            render(ui,"tactics-full",950,580);
            Field("TacticFind").Text="虚无之偶 逻各斯 部署";render(ui,"tactics-search",950,580);
            test(a.tacSelected==current[0].Id,"战术库 · 实时搜索关名、干员和动作");
            var before=JsonSerializer.Serialize(r);
            tap(a,"收藏");render(ui,"tactics-star",1080,710);
            Field("TacticNote").Text="这里是隔离试验笔记";tap(a,"保存笔记");
            id=KB.NoteKey(current[0]);star=KB.StarKey(current[0]);
            test(journal.Setting(id)=="这里是隔离试验笔记"&&journal.Setting(star)=="1"&&JsonSerializer.Serialize(r)==before,
                "战术库 · 收藏、保存笔记不写入本局战绩");
            a.tacMode=4;a.tacText="隔离试验";a.Nav(0);render(ui,"tactics-note",950,580);
            test(Field("TacticNote").Text=="这里是隔离试验笔记","战术库 · 已保存笔记可检索");
            a.tacMode=2;a.tacText="";a.Nav(0);render(ui,"tactics-quick",1000,650);
            var sample=annotated.First(e=>e.stage=="哨兵"&&e.tag=="slot");
            a.ShowTactic(false,sample,6);render(ui,"tactics-astra",1090,720);
            r.Team=new(){"伊内丝"};BG.SetRank(r,"伊内丝",2);r.BossGoal="ro3_b_5";r.CoachTicket="近卫";
            r.HudStats["希望"]="12";a.coachOffers="玛恩纳 锏";a.coachView=2;a.Nav(0);
            var boss=BG.Build(r,BG.Resolve(r)!);var replay=ReplayHints.Open(boss,r);
            var picks=BG.RankTicket(r,boss,"近卫",0,BG.ReadOffers(a.coachOffers,out _));
            var pick=picks.First(x=>KB.Ticket(replay,boss,r,x)!=null);
            test(KB.Ticket(replay,boss,r,pick) is {tag:"slot",stage:"萨米之熵"}&&
                KB.Ticket(replay,boss,r,pick with{Temporary=true})==null&&KB.Ticket(replay,boss,r,pick with{Budget=0})==null&&
                KB.Ticket(replay,boss,r,pick with{Direct=true})==null&&KB.Ticket(replay,boss,r,pick with{Budget=null})==null,
                "战术库 · 只给已能支付的适用券面附部署案例，排除临招、直升及余额不明");
            render(ui,"tactics-ticket",1070,725);tap(a,"看战术");
            test(a.coachView==5&&a.tacReturn==2,"战术库 · 券面进入实例详情");
            tap(a,"回到券面");
            test(a.coachView==2&&a.coachOffers=="玛恩纳 锏"&&DraftGuide.Hope(r)==12,"战术库 · 查阅后保留券面与希望");
            var store=TacticAddons.Load(journal);
            var extras=store.Inspect(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"data","sami","tactics-extra.json")));
            test(extras.Length==3&&extras.Select(x=>x.actor).SequenceEqual(new[]{"德克萨斯","黍","玛恩纳"}),
                "战术库 · 随版增补包三条均匹配原片与原文，无覆盖");
            var orig=all.First(x=>x.actor=="玛恩纳"&&x.stage=="萨米之熵"&&x.tag=="slot");
            var add=extras.Single(x=>x.Id==orig.Id);
            byte[] Package(params KB.Entry[] rows)=>JsonSerializer.SerializeToUtf8Bytes(new KB.Pack(1,"sami",15,Array.Empty<string>(),rows));
            bool Reject(params KB.Entry[] rows){
                try{store.Inspect(Package(rows));return false;}catch(InvalidDataException){return true;}
            }
            test(store.Inspect(Package(one)).Length==0&&store.Inspect(Package(add)).Single()==add&&Reject(add,add),
                "战术库 · 重复包不增票，包内冲突中止");
            test(Reject(add with{before=add.before+1})&&Reject(add with{cost2=0})&&Reject(add with{limit=""})&&
                 Reject(add with{quick="https://bad.invalid"})&&Reject(one with{quick="覆盖"})&&store.rows.Count==0,
                 "战术库 · 速读不可改原始费用、时间和限制，不接受外链或覆盖内置内容");
            store.rows.Add(orig.Id,new(add,false));store.Save(journal);store=TacticAddons.Load(journal);
            test(!store.damaged&&store.Approved(orig)==orig&&store.Inspect(Package(add)).Length==0&&
                Reject(add with{quick="冲突"}),"战术库 · 未采用的导入内容隔离，拒绝覆盖同条速读");
            a.tacMode=5;a.tacStage=a.tacMove=0;a.tacText="";a.tacReturn=-1;a.OpenCoach(false,5);
            render(ui,"tactics-pending",1050,710);tap(a,"采用速读");
            test(TacticAddons.Load(journal).Approved(orig)==add&&KB.All.Single(x=>x.Id==orig.Id)==orig,
                "战术库 · 采用速读后可离线读取，原始档案不变");
            tap(a,"撤销采用");test(TacticAddons.Load(journal).Approved(orig)==orig,"战术库 · 撤销采用后恢复原提示");
            a.Close();
        }
        using var again=new Journal(where);
        test(again.Setting(id)=="这里是隔离试验笔记"&&again.Setting(star)=="1","战术库 · 关闭重开后收藏与笔记仍可读取");
    }
}
