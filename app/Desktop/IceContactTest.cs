using I=Tide.IceIntel;
using BG=Tide.BossGuide;
using Cn=Tide.IceContact;
namespace Tide;
public sealed partial class Shell{
    void IceContactTest(Action<bool,string> test,Action<UIElement,string,int,int> render,string root){
        var normal=I.All.stages["ro3_n_4_1"];var urgent=I.All.stages["ro3_e_4_1"];
        var p2=normal.Main.Single(q=>q.blockCost==2);var p3=urgent.Main.Single(q=>q.blockCost==3);
        test(p2.name=="乌萨斯突击者"&&p3.name=="倾轧者"&&normal.name==urgent.name&&normal.layout==urgent.layout,"公司纠葛 · 普通与紧急接敌所需阻挡不同");
        test(Cn.Base("煌",1)==2&&Cn.Base("煌",2)==3&&Cn.Base("玛恩纳",2)==null&&Cn.Base("真言",2)==null&&Cn.Base("黍",-1)==null,
            "基础阻挡 · 不借用精二、未开技解放者、高台或未知练度");
        test(Cn.Budget(3,3,1).Contains("还差 1 点")&&Cn.Budget(2,3,1).Contains("接住后余 0 点")&&
            Cn.Budget(3,2,3).Contains("超过")&&Cn.Budget(3,null,1).Contains("不重复扣"),"空闲阻挡 · 临界、无效和未知输入");
        var f=new Run{StageId=urgent.id,BossGoal=I.Sentinel,Floor=4,Difficulty=15,CoachTicket="重装",
            Roster=new(){"玛恩纳","煌","真言","黍"},Team=new(){"玛恩纳","真言","煌"},
            Elite=new(){{"玛恩纳",2},{"煌",1},{"真言",2},{"黍",1}}};
        var reserve=Cn.Guards(f,3).Single();
        test(reserve.Name=="黍"&&reserve.Reserve&&Cn.Guards(f,2).Any(v=>v.Name=="煌"&&!v.Reserve),"接敌 · 对比本轮替补，没有把其他职业和未知状态强算成可用");
        bool Away()=>BG.Dispatch(f,"黍",true);
        test(Away()&&Cn.Guards(f,3).Length==0,"接敌 · 先行一步派出的三挡不在当前名单");
        f.HudStats["希望"]="7";
        BG.Plan Target()=>BG.Build(f,BG.Resolve(f)!);
        BG.Pick? Query(string raw)=>Cn.Next(f,urgent,p3,Target(),raw,null).choice;
        test(Query("星熊=7") is {Person.name:"星熊",Cost:7,Promote:false}&&Query("星熊")==null&&Query("星熊=7 星熊=4")==null&&
             Query("黍=3")==null,"重装券 · 只接受本局明确标价、无冲突、未派出的选项");
        f.HudStats["希望"]="6";test(Query("星熊=7")==null,"本券 · 希望差 1 不作建议");
        f.HudStats["希望"]="7";f.CoachTicket="先锋";test(Query("星熊=7")==null,"本券 · 券种不符");
        f.CoachTicket="重装";f.StageId=normal.id;
        test(Query("星熊=7")==null,"本券 · 预演同名紧急关不能替代当前普通关");
        f.StageId=urgent.id;
        test(Cn.Next(f,urgent,p3 with{extra=true},Target(),"星熊=7",null).choice==null,"本券 · 可选分支不迫使花希望");
        f.Elite["煌"]=2;test(Cn.Guards(f,3).Single().Name=="煌","本局 · 精二以后重新核阻挡");
        f.Elite["煌"]=1;
        using var db2=new Journal(Path.Combine(root,"contact-tmp"));
        var panel=new Shell(db2,true);
        try{
            var r=panel.run;
            r.Roster=f.Roster.ToList();r.Team=f.Team.ToList();r.Elite=new(f.Elite);
            r.BossGoal=I.Sentinel;r.StageId=urgent.id;r.Floor=4;r.Difficulty=15;r.HudStats["希望"]="7";
            r.CoachTicket="重装";panel.coachOffers="星熊=7";BG.Dispatch(r,"黍",true);
            string entry=JsonSerializer.Serialize(r);
            UIElement Create(I.StageData z,I.Foe enemy){
                var screen=panel.Practice(z,false,2,new IceBookmark(z,enemy,enemy.schedule[0],-1));
                Layout(screen);return screen;
            }
            void Layout(UIElement screen){
                screen.Measure(new Size(986,632));screen.Arrange(new Rect(0,0,986,632));screen.UpdateLayout();
            }
            bool Mark(UIElement pane,string phrase)=>Desc<TextBlock>(pane).Any(t=>t.Text.Contains(phrase));
            var body=Create(urgent,p3);
            void Edit(string tag,string val){Desc<TextBox>(body).Single(x=>x.Name==tag).Text=val;Layout(body);}
            Edit("BlockMax","3");Edit("BlockUsed","1");
            test(Mark(body,"还差 1 点")&&Mark(body,"10秒内阻挡数减1")&&Mark(body,"首招 星熊")&&!Mark(body,"替补 黍"),
                "紧急公司纠葛 · 实际面板显示剩余点数与本局可用券");
            render(body,"lab-guard",986,632);
            Edit("BlockMax","2");Edit("BlockUsed","0");
            test(Mark(body,"还差 1 点")&&!Mark(body,"还差 2 点"),"阻挡削减 · 已计上限不再扣");
            var preview=Create(normal,p2);
            test(Mark(preview,"预演其他")&&!Mark(preview,"首招 星熊")&&Mark(preview,"试摆 煌")&&Desc<TextBox>(preview).Single(t=>t.Name=="BlockMax").Text=="",
                "普通公司纠葛 · 按二挡筛选，预演不带入费用与实战读数");
            render(preview,"lab-guard-normal",986,632);
            var btn=Desc<Button>(preview).First(b=>b.Content is TextBlock t&&t.Text.StartsWith("试摆 煌"));
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout(preview);
            test(Desc<IceRouteView>(preview).Single().Study is {Unit.name:"煌",Rank:1,Team:true}&&JsonSerializer.Serialize(r)==entry,
                "对策带入站位 · 不改变实战编队、精英或资源");
            var boss=I.All.stages[I.Sentinel];var shadow=boss.Main.First(z=>z.id.StartsWith("enemy_1175_"));
            var target=Create(boss,shadow);
            test(Cn.Hidden(shadow)&&Mark(target,"试摆 真言 S3"),"哨兵 · 已招精二真言可从反隐建议带入三技能");
            var act=Desc<Button>(target).First(b=>b.Content is TextBlock t&&t.Text.StartsWith("试摆 真言 S3"));
            act.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout(target);
            test(Desc<IceRouteView>(target).Single().Study is {Unit.name:"真言",Action.slot:3}&&JsonSerializer.Serialize(r)==entry,"对策 · 试摆指定技能不改本局");
            r.Elite.Remove("真言");
            test(!Mark(Create(boss,shadow),"试摆 真言"),"练度未录入时不拿辅助假设试摆");
            r.Elite["真言"]=1;
            test(!Mark(Create(boss,shadow),"试摆 真言 S3"),"精一真言不借精二三技能反隐");
            r.CoachTicket="术师";r.HudStats["希望"]="3";panel.coachOffers="真言=3";
            var gain=Create(boss,shadow);
            test(Mark(gain,"本券可看")&&Mark(gain,"进阶 真言")&&!Mark(gain,"试摆 真言 S3"),"影刃 · 可支付的进阶建议与尚未解锁的技能分开");
            render(gain,"lab-sentinel-reveal",986,632);
            r.HudStats["希望"]="2";test(!Mark(Create(boss,shadow),"本券可看"),"影刃 · 差一点希望不报进阶");
            r.HudStats["希望"]="3";panel.coachOffers="真言";
            test(!Mark(Create(boss,shadow),"本券可看"),"影刃 · 未填实际标价只作手册参考");
        }finally{panel.Close();}
    }
}
