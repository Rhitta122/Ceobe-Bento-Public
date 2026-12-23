using static Tide.V2;
using BG=Tide.BossGuide;
using I=Tide.IceIntel;
using Cn=Tide.IceContact;
namespace Tide;

public sealed partial class Shell{
    // Small stamped choices only. These links select a skill for trial and have
    // no access to the recruitment or confirmation commands.
    static UIElement ContactChoices(IEnumerable<Cn.Choice> choices,Action<Cn.Choice>? pose){
        var buttons=new WrapPanel();
        foreach(var q in choices.Take(3)){
            if(pose==null)buttons.Children.Add(MarginOf(T(q.Label,12,Mint),M(0,2,8,2)));
            else buttons.Children.Add(MarginOf(Pill("试摆 "+q.Label,()=>pose(q),false,true,26,6),M(0,2,4,2)));
        }
        return buttons;
    }
    UIElement IceBlock(I.StageData stage,I.Foe subject,Action<Cn.Choice>? pose){
        var box=V();
        I.Foe? target=subject.blockCost>1?subject:stage.Main.Where(p=>p.blockCost>1).OrderByDescending(p=>p.blockCost).FirstOrDefault();
        if(target?.blockCost is not int need)return box;
        string opt=target.schedule.All(x=>x.Optional)?"如出现 ":"";
        box.Children.Add(WrapText($"{opt}{target.name}  /  接敌前要空出 {need} 点阻挡",13,Amber,M(0,6)));
        var agents=stage.Main.Where(p=>p.id is "enemy_1049_eagent" or "enemy_1049_eagent_2")
            .Where(p=>p.Known.Any(s=>s.name=="削减阻挡")).ToArray();
        foreach(var a in agents)box.Children.Add(WrapText(a.name+"攻击后可能削减阻挡。"+a.Known.First(t=>t.name=="削减阻挡").detail,12,Sub,M(0,4)));
        var ready=Cn.Guards(run,need);
        if(ready.Length>0){
            box.Children.Add(ContactChoices(ready,pose));
            box.Children.Add(WrapText("只比本局已确认的基础阻挡。另核天赋、技能与实际耐久。",11,Muted,M(0,2)));
        }else if(!run.Done&&BG.Available(run).Length>0)box.Children.Add(WrapText("暂无已确认的基础阻挡人选。另核精英阶段、技能和召唤物。",12,Sub,M(0,3)));
        var verdict=WrapText("",12,Sub,M(0,2));var inputs=new WrapPanel();
        int? max=null,used=null;
        void Update(){
            verdict.Text=Cn.Budget(need,max,used);
            verdict.Foreground=C(max.HasValue&&used.HasValue?max-used>=need?Mint:Amber:Sub);
        }
        void Read(string code,string title,Action<int?> set){
            var field=Input("","按当前状态填写，不计未来变化");
            field.Name=code;field.Width=93;field.Height=field.MinHeight=28;field.MaxLength=2;field.Padding=M(6,2);
            field.TextChanged+=(_,_)=>{
                var n=IceShop.Read(field.Text);
                field.BorderBrush=C(n!=null||field.Text.Trim()==""?Line:Red);set(n);Update();
            };
            inputs.Children.Add(MarginOf(V(T(title,11,Sub),field),M(0,4,8,0)));
        }
        Read("BlockMax","当前阻挡上限",v=>max=v);Read("BlockUsed","已占阻挡点数",v=>used=v);
        Update();box.Children.Add(inputs);box.Children.Add(verdict);return box;
    }
    UIElement IceLocal(I.StageData z,I.Foe enemy,bool game,Action<Cn.Choice>? pose){
        var box=V();var risks=Cn.Risks(enemy);
        var target=BG.Resolve(run);
        var plan=target!=null&&BG.Active(run)&&run.Sarkaz==null?BG.Build(run,target):null;
        string theme=plan==null?"本关核对":(run.StageId==z.id?"当前关":"预演")+"  /  目标 "+plan.Target.Name;
        box.Children.Add(Above(theme));
        string scope=enemy.schedule.All(t=>t.Optional)?"仅在该分支出现时核对。":"";
        if(scope!="")box.Children.Add(WrapText(scope,12,Amber,M(0,3)));
        var shown=new HashSet<string>();
        foreach(var risk in risks){
            box.Children.Add(WrapText(risk.Key+"  /  "+risk.Action,12,Ink,M(0,6)));
            if(plan==null)continue;
            var group=Cn.Sources(run,plan,risk.Key).Where(p=>!shown.Contains(p.Name)).Take(2).ToArray();
            foreach(var p in group)shown.Add(p.Name);
            if(group.Length>0)box.Children.Add(ContactChoices(group,pose));
        }
        if(plan==null){
            box.Children.Add(WrapText("N12–15 在「本局打法」选二或三结局并登记本局干员，可按名单核对路线。",12,Muted,M(0,6)));
            return box;
        }
        box.Children.Add(WrapText(shown.Count==0?"本局名单里暂无已核对的对应技能。可手动试摆。":"按本局已核实的精英阶段列出候选。还要核对实际技能与部署位。",11,Muted,M(0,5)));
        if(!Cn.Aligned(run,z,plan)){
            box.Children.Add(WrapText("预演其他关卡时不建议花希望。",12,Sub,M(0,5)));return box;
        }
        var (pick,why)=Cn.Next(run,z,enemy,plan,coachOffers,TacticTrainer.Load(db));
        if(pick!=null){
            box.Children.Add(WrapText("本券对照  "+pick.Action+" "+pick.Person.name+"  /  "+pick.Pay,13,Mint,M(0,7)));
            box.Children.Add(WrapText(why+"。先核对本局费用、编队和券面。",12,Sub,M(0,3)));
        }else if(scope.Length==0)box.Children.Add(WrapText("核对实际券种、标价、希望与结局缺口后再决定。",12,Sub,M(0,5)));
        if(game)box.Children.Add(MarginOf(Pill("核对下一张券  ›",()=>OpenCoach(true,2),true,true),M(0,7)));
        return box;
    }
}
