using System.Windows.Automation;
namespace Tide;

public sealed partial class Shell
{
    // Use --check-ui <fresh directory> atlas quick. The stand-in journal,
    // example screens and WPF images never require an actual target window.
    void CheckAtlasUi(Action<bool,string> check,Action<string,int,int> page,Action<string> tap,
                      Func<string,bool> has,Action<string> hud,bool smallSet)
    {
        if(!testing||!example)throw new InvalidOperationException("仅限离屏演示");
        run.HudStats["希望"]="7/12";
        if(LunchCoach.Black){
            run.StageId="ro6_b_4";run.HudStats["行动力"]="8";run.HudStats["目标生命值"]="4/8";
            LunchCoach.AddMember(run,"芬",1);LunchCoach.AddMember(run,"斑点",1);
        }
        void Shot(string name)=>page(name,1366,768);
        var before=JsonSerializer.Serialize(run);
        MainRoute();Shot("map");
        T Sole<T>() where T:UIElement=>ThemeElements<T>((UIElement)Content).Single();
        bool Proof(int i)=>ThemeElements<FrameworkElement>((UIElement)Content).Any(x=>AutomationProperties.GetName(x)=="节点核对 "+i);
        int clue=-1;
        if(!smallSet){page("map-small",990,600);page("map-wide",1920,1080);page("map-150",1280,720);Shot("map");}
        if(Catalog.Sami){
            tap("萨米 · 地图线索");Shot("evidence");
            check(ThemeElements<TextBlock>((UIElement)Content).Any(x=>x.Text=="尚未揭晓"),"可展开线索来源");
            tap("萨米 · 地图线索");
            tap("核对连线");Shot("verify");tap("完成核线");Shot("verified");
            tap("萨米 · 切换备选");Shot("switch");tap("萨米 · 切换备选");Shot("restored");
        }
        if(LunchCoach.Black){
            var b=run.Map!;
            clue=b.nodes.FindIndex(n=>Clues.Candidates(b,b.nodes.IndexOf(n)).Length>0&&Clues.Events(b,b.nodes.IndexOf(n)).Length>0);
            check(clue>=0,"存在候选和事件两种线索");
            Sole<BoardView>().Highlight?.Invoke(clue);Shot("clue");
            tap("树海线索 · 本层事件");Shot("events");
            check(ThemeElements<TextBlock>((UIElement)Content).Any(t=>t.Text.Contains("本层已观测事件")),"事件与位置的统计分开");
            tap("树海线索 · 节点候选");tap("关闭节点线索");Shot("cleared");
            check(!has("关闭节点线索"),"退出线索");
        }
        tap("本局参谋");Shot("route");page("route-small",990,600);
        if(!smallSet){page("route-150",1280,720);page("route-wide",1920,1080);Shot("route");}
        check(currentPage==LunchIndex&&lunchTab==0,"在路线页比较");
        tap("路线大图");Shot("expanded");
        if(!smallSet)page("expanded-small",990,600);
        check(has("恢复路线对照"),"可从大图返回");
        tap("恢复路线对照");Shot("normal");
        if(LunchCoach.Black){
            if(has("切换备选路线")){
                tap("切换备选路线");Shot("alternate");check(lunchSecond,"对照另一条黑流路线");
                tap("切换备选路线");check(!lunchSecond,"恢复优先路线");
            }
            tap("路径步骤 1");Shot("focus");check(lunchSpot>=0,"黑流步骤定位");
            tap("路线大图");Shot("focused-wide");
            Sole<BoardView>().Chosen?.Invoke(clue);Shot("route-clue");
            check(has("路线大图"),"点未知格自动恢复双栏");
            check(has("关闭节点线索"),"步骤定位后仍可查图");
            tap("关闭节点线索");
            if(!smallSet){
                page("focus-small",990,600);Sole<BoardView>().Chosen?.Invoke(clue);
                page("route-clue-small",990,600);check(has("关闭节点线索"),"小窗仍可看黑流线索");
                tap("关闭节点线索");
            }
        }else{
            check(has("路线方案 1"),"首条路线可见");
            if(has("路线方案 2")){
                tap("路线方案 2");Shot("alternate");
                check(has("路线方案 1"),"保留首条可回选");
                tap("路线大图");Shot("alt-big");tap("恢复路线对照");Shot("alt-back");
                check(ThemeElements<TextBlock>((UIElement)Content).Any(x=>x.Text.StartsWith("备选 1")),"还原大图保留备选");
                tap("路线方案 1");Shot("restore");
            }
            if(Catalog.Sami){
                var board=Sole<IceBoard>();int i=run.Map!.nodes.FindIndex(n=>n.current);
                board.SelectSpot!.Invoke(run.Map.nodes[i]);Shot("focus");
                check(ReferenceEquals(board,Sole<IceBoard>())&&Proof(i),"萨米点格不重置画布");
                board.SelectSpot!.Invoke(run.Map.nodes[i]);Shot("deselect");
                check(!Proof(i),"取消选点");
            }
            if(Catalog.Sarkaz){
                var board=Sole<StoryChart>();
                board.Inspect(4);Shot("focus");
                check(ReferenceEquals(board,Sole<StoryChart>())&&Proof(4),"奇语点格不重置平移");
                board.Inspect(4);Shot("deselect");check(!Proof(4),"取消选点");
            }
            if(Catalog.Sui){
                int i=run.Map!.nodes.FindIndex(p=>p.type=="未明");
                if(i>=0){
                    var b=run.Map!;
                    tap(GardenData.At(b,i));Shot("focus");
                    check(gardenNode<0,"路线预览未改地图选择");
                }
            }
        }
        check(before==JsonSerializer.Serialize(run),"点选与对照不修改本局档案");
        tap("参谋 · 返回地图");
        Demo();TogglePanel("地图");hud("hud-map");
        OpenLunch(true);hud("hud-route");
        check(mode=="参谋"&&previewHud,"Tab 进入本局路线");
        LunchReturn(true);check(mode=="地图","Tab 返回节点图");Demo();
        check(before==JsonSerializer.Serialize(run),"Tab 预览不修改本局档案");
        if(Catalog.Sarkaz){
            // Compare the same cell with and without its icon. Do not persist the mask.
            var b=run.Map!;var layer=b.MindMap!;
            int i=4;storySlot=i;StoryGo(false,0);Shot("seen");
            var tile=b.nodes[i];tile.type="未知";layer.Unclear.Add(i);layer.Refreshes.Remove(i);
            check(b.Valid()&&SarkazForecast.Mask(b,i)!=null,"遮图为提示场景");
            var masked=JsonSerializer.Serialize(run);
            StoryGo(false,0);Shot("masked");
            check(tile.type=="未知"&&JsonSerializer.Serialize(run)==masked,"预测未揭开图标");
        }
        if(Catalog.Sui){
            var b=run.Map!;
            var next=b.nodes.FindIndex(n=>n.type=="未明"&&GardenLight.Find(run,b,b.nodes.IndexOf(n)).Lines.Length>0);
            check(next>=0,"存在烛火试算格");
            SelectGardenNode(next,false);Shot("candle");
            check(before==JsonSerializer.Serialize(run),"未确认试算不消耗烛火");
            SelectGardenNode(14,false);Shot("boundary");
            check(ThemeElements<TextBlock>((UIElement)Content).Any(x=>x.Name=="FieldBoundary")&&
                before==JsonSerializer.Serialize(run),"残识边列规则与实际持有分离");
            // Known synthetic fixture, rendered only in this isolated --check-ui session.
            string oldSource=b.source;bool wasAuto=b.auto,wasRead=b.observed,eligible=b.Garden!.Eligible;
            b.source="窗口识别";b.observed=b.auto=b.Garden.Eligible=true;
            b.Garden.Forecast=new[]{new GardenGuess(next,"祸乱",68)};
            var prior=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(b))!;
            GardenAudit.Prepare(new Run{Difficulty=18},b,prior);
            check(b.Valid()&&b.Garden.Anchor&&b.Garden.Forecast.Length==1,"演示双读一致才展示开图候选");
            var record=JsonSerializer.Serialize(run);
            SelectGardenNode(next,false);Shot("forecast");
            check(ThemeElements<TextBlock>((UIElement)Content).Any(x=>x.Name=="GardenOpeningGuess"&&x.Text.Contains("68")&&!x.Text.Contains('%'))&&
                b.nodes[next].type=="未明"&&JsonSerializer.Serialize(run)==record,"分数不转百分比，不替换问号");
            run.Difficulty=15;GardenDraw(false);Shot("no-forecast");
            check(!ThemeElements<TextBlock>((UIElement)Content).Any(x=>x.Name=="GardenOpeningGuess"),"离开 N18 自动隐藏预测");
            run.Difficulty=18;b.Garden.Forecast=Array.Empty<GardenGuess>();b.Garden.Anchor=false;
            b.auto=wasAuto;b.observed=wasRead;b.source=oldSource;b.Garden.Eligible=eligible;
            check(JsonSerializer.Serialize(run)==before,"还原独立演示条件");
            VisitGardenDemo(0,false);Shot("outside");
            if(!smallSet)page("outside-small",990,600);
            void Visit(int tile,string key,int value,int reserve){
                SetTickets(run,value,reserve);GardenGo(false,0);Shot("outside-ready");
                string stamp=JsonSerializer.Serialize(run);
                var button=ThemeElements<Button>((UIElement)Content).Single(x=>x.Name=="GardenTile"+tile);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot(key);
                check(stamp==JsonSerializer.Serialize(run),"仅查看票价，不扣票 "+tile);
            }
            Visit(7,"reach",7,4);
            check(ThemeElements<TextBlock>((UIElement)Content).Any(x=>x.Name=="ReachPath"&&x.Text=="B6  ›  B4  ›  C3"),"纵移与向前分步显示");
            Visit(3,"toll",14,7);
            check(ThemeElements<Border>((UIElement)Content).Count(x=>x.Name=="CheckNextPrice")==1,"待核票价单独标记");
        }
        check(target==null&&panel==null&&!floating,"未连接游戏或真实浮窗");
    }
}
