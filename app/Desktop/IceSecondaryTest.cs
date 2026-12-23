using I=Tide.IceIntel;
namespace Tide;
public sealed partial class Shell{
    void IceSecondaryChecks(Action<bool,string> test,Action<UIElement,string,int,int> render){
        var stage=I.All.stages[I.Sand];
        var screen=Practice(stage,false,3);
        void Show(){
            screen.Measure(new Size(934,570));screen.Arrange(new Rect(0,0,934,570));screen.UpdateLayout();
        }
        void Tap(string name,bool optional=false){
            var choice=Desc<Button>(screen).FirstOrDefault(x=>x.Content is TextBlock t&&t.Text.StartsWith(name)&&x.IsEnabled);
            if(choice==null&&optional)return;
            if(choice==null)throw new InvalidDataException("未找到按钮 "+name);
            choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Show();
        }
        IceRouteView Map()=>Desc<IceRouteView>(screen).Single();
        int[] e2={4,1},e4={4,3},e5={4,4},d4={3,3},d3={3,2},f8={5,7};
        Show();Tap("看莱伊和沙地兽",true);Tap("试摆 莱伊  F8");Tap("途经 E4");
        var ray=Map().Study!;
        test(Map().Clock.Spawn.route==2&&Map().Clock.Summary.StartsWith("途经 E4")&&ray.Tile!.SequenceEqual(f8)&&
             ray.Data is {need:33,initial:20,duration:16}&&ray.PhaseNote.Contains("装满")&&ray.Action!.id=="skchr_ray_3",
             "时光之沙 · R2 莱伊向左，三技能先装弹");
        test(!ray.Covers(e4)&&ray.Covers(e5)&&ray.Second.Near(e4)&&ray.Second.Near(d4)&&
            !ray.Second.Near(e2)&&ray.Second.Cell!.SequenceEqual(e5)&&ray.Second.Zone().Count==9&&ray.Second.Span==25,
            "沙地兽 · E5 临时补 E4、D4，够不到 E2，本体范围不变");
        render(screen,"lab-ray",934,570);
        Tap("初停 E2");Tap("只看本体");
        test(Map().Clock.Summary.StartsWith("E2")&&ray.Second.Cell==null&&ray.Second.Zone().Count==0&&!ray.Covers(e4)&&ray.Covers(e5),
            "沙地兽 · 初停与本体覆盖独立");
        Tap("试加沙地兽 E5");Tap("途经 D4");
        test(Map().Clock.Summary.StartsWith("途经 D4")&&ray.Second.Near(d4)&&!ray.Second.At(e4)&&
             !ray.Second.At(f8)&&!ray.Second.At(new[]{4,5})&&!ray.Second.At(new[]{-1,4})&&ray.Second.Cell!.SequenceEqual(e5),
             "沙地兽 · 不从附加范围接力，不叠本体，不放传送口或越界");
        var solo=new Run{Roster=new(){"莱伊"},Elite=new(){{"莱伊",1}}};
        var compare=new IceReach.Study(stage,Map().Clock);compare.Select(solo,"莱伊",3);
        test(compare.Place(f8)&&compare.Action==null&&compare.Second.Ray&&compare.Second.Span==15,
            "沙地兽 · 精一只有 15 秒，不借用精二三技能");
        compare.Direction=2;
        test(!compare.Second.At(e5)&&compare.Second.At(new[]{5,4})&&!compare.Covers(e5),
            "沙地兽 · 常态可在同排高台，不能直接放 E5");
        compare.Direction=0;test(compare.Second.Cell==null,"沙地兽 · 旋转方向清空试摆");
        solo.Elite.Clear();compare.Select(solo,"莱伊");
        test(!compare.Second.Supported&&!compare.Second.At(e5),"沙地兽 · 练度不明不开放");
        Tap("看苇草和异德");Tap("试摆 焰影苇草  C5");Tap("途经 E4");
        var reed=Map().Study!;
        test(Map().Clock.Spawn.route==2&&reed.Second.Cell!.SequenceEqual(d4)&&reed.Second.Near(e4)&&
             reed.Second.Near(d3)&&!reed.Second.Near(e5)&&!reed.Second.Near(e2)&&reed.Second.Zone().Count==5&&
             reed.Second.Span==20&&reed.Passage.Length==0&&reed.TargetLimitation.Contains("载体"),
             "火球 · D4 按格心可接近 E4，E5 斜角不计算，蓝格不当伤害");
        test(reed.Second.Valid(new[]{2,3})&&!reed.Second.At(new[]{2,2})&&!reed.Second.At(e4)&&reed.PhaseNote.Contains("最多 2 人")&&
             !reed.Second.At(new[]{-1,0})&&reed.Second.Cell!.SequenceEqual(d4),"火球 · 只模拟在范围内的地面载体，拒绝高台和范围外");
        render(screen,"lab-reed",934,570);
        Tap("试摆 灵知  C3");
        test(Map().Study!.PhaseNote.Contains("免疫冻结")&&Map().Study!.Second.Cell==null&&Map().Study!.Direction==1,
            "时光之沙 · 灵知朝上，不沿用苇草辅助层");
        Tap("试摆 缄默德克萨斯  D4");
        test(Map().Study!.Covers(e5)&&Map().Study!.PhaseNote.Contains("落地")&&!Map().Study!.Second.Supported,
            "时光之沙 · 异德落地九格与跟随火球分开");
        Tap("试摆 焰影苇草  F6");Tap("途经 D4");
        var other=Map().Study!;
        test(other.Second.Cell!.SequenceEqual(e4)&&other.Second.Near(d4)&&Map().Clock.Summary.StartsWith("途经 D4")&&
             Desc<TextBlock>(screen).Any(t=>t.Text.Contains("57 费")),"时光之沙 · 上路第二轮 57 费、E4 载体");
        other.Level=3;
        test(other.Second.Span==15&&other.PhaseNote.Contains("最多 1 人"),"火球 · 三级仅一名，持续 15 秒");
        other.ToggleHand();
        test(other.Second.Cell==null&&other.Second.Zone().Count==0&&!other.Second.At(e4),"火球 · 仍在手中不能标载体");
        Tap("试摆 灵知  F4");test(Desc<TextBlock>(screen).Any(t=>t.Text.Contains("朝向待核")),"时光之沙 · 再部署朝向只是假设");
        Tap("对照两轮费用");test(Map().Study==null&&Desc<TextBlock>(screen).Any(t=>t.Text.Contains("合计 39 费"))&&
            Desc<TextBlock>(screen).Any(t=>t.Text.Contains("合计 57 费")),"时光之沙 · 同 BV 两轮独立时码，回收试摆");
        render(screen,"lab-relay",934,570);
        Tap("‹  返回实录");Tap("对照满位操作");
        test(Desc<TextBlock>(screen).Any(t=>t.Text.Contains("满位时先确认")),"时光之沙 · 对照两份原作报价与占位");
    }
}
