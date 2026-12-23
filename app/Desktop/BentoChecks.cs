using System.Windows.Automation;
namespace Tide;

public sealed partial class Shell
{
    // Invoked only inside --check-ui, with a fresh test journal and no game window.
    void CheckBento(string folder,Action<bool,string> check,Action<string,int,int> pageShot,Action<string> tap){
        if(!testing||!example)throw new InvalidOperationException();
        const string open="本局结算",confirm="确认结算";
        string original=JsonSerializer.Serialize(run);
        var root=(FrameworkElement)Content;
        static IEnumerable<E> Find<E>(DependencyObject o) where E:DependencyObject{
            if(o is E e)yield return e;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)
                foreach(var x in Find<E>(VisualTreeHelper.GetChild(o,i)))yield return x;
        }
        void Layout(){
            root.Measure(new Size(950,580));root.Arrange(new Rect(0,0,950,580));root.UpdateLayout();
        }
        bool Art(bool? choice){
            Layout();
            return Find<Image>(root).Any(a=>a.Source!=null&&a.Source==BentoArt(choice)&&a.ActualWidth>0);
        }
        TextBox Score(){
            Layout();return Find<TextBox>(root).Single(b=>AutomationProperties.GetName(b)=="结算分数");
        }
        var daily=CurrentFace;
        check(CuteMode&&RandomFaces&&daily.Art!=null,"新档案默认随机可爱小刻");
        pageShot("home",1366,768);
        db.Set("ceobe-style","classic");Nav(HomeIndex);pageShot("classic-home",1366,768);
        var startTools=Find<Button>(root).Single(b=>AutomationProperties.GetName(b)==open).Parent as WrapPanel;
        check(startTools!=null&&startTools.ActualWidth<=225,"经典立绘顶部耳朵留空");
        check(Title.StartsWith(AppName)&&Find<Image>(root).Any(x=>x.Source==ExpeditionSkin.Artwork("bento/mark")&&x.Source!=null),"白鸽图标和标题");
        check(BentoArt(null)!=null&&BentoArt(true)!=null&&BentoArt(false)!=null&&ExpeditionSkin.Artwork("bento/../../test")==null,"三张便当插图仅从白名单读取");
        db.Set("ceobe-style","cute");Nav(HomeIndex);
        tap(open);pageShot("pigeon",1366,768);
        check(currentPage==BentoIndex&&Art(null),"默认未判结果");
        tap(confirm);check(currentPage==BentoIndex&&!run.Done,"没有分数或胜负时不写入");
        tap("通关");Score().Text="1234";tap("挑战失败");pageShot("loss-preview",1366,768);
        check(Art(false)&&Score().Text=="1234","页内预览保留输入");
        Demo();Demo();
        check(!previewHud&&Art(false)&&Score().Text=="1234","返回结算保留浮栏预览前的选择和分数");
        tap("取消结算");check(OnHome&&JsonSerializer.Serialize(run)==original,"取消后未改记录");
        Nav(4);pageShot("records",950,580);tap(open);tap("取消结算");check(currentPage==4,"个人数据入口与返回");
        tap(open);tap("通关");Score().Text="-1";tap(confirm);
        check(!run.Done&&currentPage==BentoIndex,"负分拦截");
        Score().Text="100000000";tap(confirm);check(!run.Done,"超长分数拦截");
        Score().Text="";pageShot("feast",1366,768);pageShot("feast-small",950,580);tap(confirm);
        pageShot("feast-home",1366,768);
        check(OnHome&&Art(true)&&run.Done&&run.Cleared==true&&run.Score==null,"无分数通关在首页庆祝");
        var before=JsonSerializer.Serialize(run);
        var late=new Reading(new Board{floor=1,ok=true},null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),0,1280,720);
        Apply(late,true,false);Apply(late,false,false);
        check(OnHome&&JsonSerializer.Serialize(run)==before,"迟到画面不会覆盖确认结果");
        tap("切换结算表情");check(!Art(true)&&CuteMode&&CurrentFace==daily&&Find<Image>(root).Any(i=>i.Source==daily.Art),"结算切回原随机形象");
        tap("切换结算表情");check(Art(true),"重新查看结算");
        tap("切换向导");check(!Art(true),"隐藏设置优先");tap("切换向导");
        int count=run.Steps.Count;
        tap(open);tap(confirm);check(run.Steps.Count==count,"相同结果不重复记账");
        tap(open);tap("挑战失败");Score().Text="99999";pageShot("empty",1366,768);pageShot("empty-small",950,580);tap(confirm);
        pageShot("empty-home",950,580);
        check(run.Done&&run.Cleared==false&&run.Score==99999&&Art(false),"高分失败尊重手选结果");
        using(var reloaded=new Journal(db.Root)){
            check(reloaded.Current.Cleared==false&&reloaded.Current.Score==99999,"重开数据库可读结果");
        }
        Undo();check(run.Cleared==true&&run.Score==null&&Art(true),"撤销更正");
        Undo();check(JsonSerializer.Serialize(run)==original,"撤销恢复结算前一局");
        tap(open);Score().Text="0";tap(confirm);
        check(run.Done&&run.Score==0&&run.Cleared==null&&!Art(true)&&!Art(false)&&
            !JsonSerializer.Serialize(run).Contains("Cleared"),"旧档兼容，零分不等于失败");
        tap(open);tap("通关");tap(confirm);check(run.Cleared==true&&run.Score==0,"同分数可补录结果");
        db.Set("ceobe-style","cute");db.Set("ceobe-face","7494-2-3");Nav(HomeIndex);
        check(Art(true)&&CurrentFace.Id=="7494-2-3","结算不改用户的漫画选择");
        tap("切换结算表情");pageShot("tools",950,580);
        var tools=Find<Button>(root).Single(b=>AutomationProperties.GetName(b)=="结算后新一局").Parent as WrapPanel;
        check(tools!=null&&tools.ActualWidth<635&&tools.ActualHeight<=41,"Q版首页单排按钮与四主题入口分离");
        db.NewRun();Nav(HomeIndex);Layout();
        check(!run.Done&&run.Cleared==null&&!Art(true)&&Find<Image>(root).Any(i=>i.Source==CurrentFace.Art)&&
            db.Recent().First().Cleared==true,"新局恢复原表情，历史保留结果");
        Nav(4);pageShot("archive",950,580);
        check(Find<TextBlock>(root).Any(t=>t.Text.Contains("通关")),"历史列表可见结果");
        check(target==null&&panel==null&&!floating,"未接游戏或真实浮栏");
    }
}
