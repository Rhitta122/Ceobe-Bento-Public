using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    FrameworkElement StoryBackdrop(){
        var body=new Grid{Width=1600,Height=900,Background=Skin.Art()};
        var valid=run.Map is Board map&&SarkazTravel.Valid(map);
        bool sample=!valid;
        Board b=sample?StorySample():run.Map!;
        var e=new SarkazEffects(run,b.floor);
        var options=valid?SarkazRoute.Find(run,b,adjust:LunchCoach.ForMap(run,b)):null;
        var plan=options?.Best;
        var heading=Pair(FieldTitle("无终奇语　/　"+SarkazData.Area(b.floor),"SARKAZ"),
            T((sample||example?"预览示例":"本局预览")+"　"+b.MindMap!.Meter.Label,19,Mint,true));
        var chart=new StoryChart(b,plan,e,onPick:(i,x,y)=>{
            if(!valid)return;
            storySlot=i;storyLink=-1;storyEditing=storyEconomical=false;StoryGo(true,0);
        });
        var sc=chart.Scroller();
        var hint=WrapText(options?.Summary(b)??"示意图，当前尚未采到地图",17,Ink);
        // Leave the top-right strip free for enemy portraits of any count.
        var area=Area(V(heading,Gap(12)),sc,MarginOf(hint,M(0,16)));
        area.Margin=M(145,181,122,92);
        body.Children.Add(new Border{Background=C(Skin.Surface),IsHitTestVisible=false});
        body.Children.Add(area);
        if(mode!=""){body.Opacity=.36;body.IsHitTestVisible=false;}
        return body;
    }
    void StoryShortcuts(Canvas canvas){
        if(previewHud)Put(canvas,StoryBackdrop(),0,0);
        var list=V();
        void One(string label,string icon,Action act,bool focus=false){
            list.Children.Add(ThemedShortcut(I(icon,16,focus?Ink:Gray),label,act,focus));
        }
        One("路线","\uE8B2",()=>{storySlot=storyLink=-1;storyEditing=false;StoryGo(true,0);},true);
        One("思绪","\uE71D",()=>ShowStoryBag(true));
        One("结局","\uE7C1",()=>StoryGo(true,1));
        One("队伍","\uE716",()=>StoryGo(true,2));
        One("抓位","\uE8FA",()=>StoryGo(true,3));
        One("打法","\uE8B3",()=>StoryGo(true,4));
        int top=new[]{287,181,459,555}.OrderBy(y=>live?.nodes.Count(n=>n.x<.145&&n.y*900>y-48&&n.y*900<y+278)??0).First();
        Put(canvas,list,18,top);
    }
    void HoverStory(Board map,double x,double y,Canvas layer){
        var now=Environment.TickCount64;
        int idx=StoryHit(map,x,y);
        if(idx<0){
            if(now>hideAfter){lastPoint=-1;layer.Children.Clear();}
            return;
        }
        hideAfter=now+250;
        if(lastPoint==idx)return;
        lastPoint=idx;layer.Children.Clear();
        var n=map.nodes[idx];var m=map.MindMap!;
        var e=new SarkazEffects(run,map.floor);
        var adjust=LunchCoach.ForMap(run,map);
        var path=SarkazRoute.Find(run,map,adjust:adjust);
        var lead=path.Paths.FirstOrDefault(v=>v.First.Index==idx);
        var text=V(Pair(T(n.type,17,Ink,true),T(n.current?"所在格":m.Visited.Contains(idx)?"已走过":$"{n.col+1} 列 {n.row+1} 行",13,Gray)),Gap(6));
        if(n.current)text.Children.Add(WrapText(path.Summary(map),13,Mint));
        else if(lead!=null){
            var need=lead.Verification(map,e.Settings.Reserve);
            if(need!="")text.Children.Add(WrapText(need,12,Amber,M(0,3)));
            text.Children.Add(WrapText(lead.First.Caption(map),14,Mint));
            text.Children.Add(WrapText(lead.First.Payment.Detail,13,Ink,M(0,4)));
            text.Children.Add(WrapText(lead.First.Reason,12,Gray,M(0,4)));
        }else if(path.Prepare.FirstOrDefault(v=>v.Move.Index==idx) is SarkazPreparation setup){
            text.Children.Add(WrapText("调整后可选 "+setup.Move.Caption(map),14,Amber));
            text.Children.Add(WrapText(setup.Detail+(setup.Items.Length>0?" 后用覆盖前一枚。":"")+" 请重新识图。",13,Ink,M(0,4)));
        }else if(!m.Visited.Contains(idx)&&SarkazRoute.Find(run,map,12,idx,adjust:adjust).Best is SarkazPath beyond){
            var need=beyond.Verification(map,e.Settings.Reserve);
            if(need!="")text.Children.Add(WrapText(need,12,Amber,M(0,3)));
            text.Children.Add(WrapText("先走 "+beyond.First.Caption(map),14,Mint));
            text.Children.Add(WrapText($"{beyond.Steps.Length} 步试算　"+beyond.Account(e.Settings.Reserve),13,Ink,M(0,4)));
            text.Children.Add(WrapText("按已知的收支预计余 "+beyond.End.Label,12,Gray,M(0,4)));
        }else{
            var msg=path.Warnings.FirstOrDefault(s=>s.StartsWith($"{n.col+1}列{n.row+1}行 "));
            if(msg==null)msg=m.Prices.Contains(idx)?"已见纵向价签，先核对构想、负荷和难度。":"当前没有直达建议。";
            text.Children.Add(WrapText(msg,13,Amber));
        }
        if(e.Difficulty==18&&(m.Unclear.Contains(idx)||n.type=="未知")&&SarkazForecast.Mask(map,idx) is SarkazGuess guess)
            text.Children.Add(StoryForecastPanel(guess,true,true));
        if(SarkazRefresh.Quote(run,map,idx) is SarkazQuote quote)
            text.Children.Add(WrapText((m.NeedsBalance(map)&&quote.Feasible?"试算 · ":"")+quote.Detail,12,quote.Feasible?Gray:Amber,M(0,5)));
        else if(e.Vertical!=null&&map.edges.Any(v=>v.Contains(idx)&&map.nodes[v[0]].col==map.nodes[v[1]].col))
            text.Children.Add(WrapText($"纵向每段 {e.Vertical} 缕，刷新另算。",12,Sub,M(0,4)));
        var card=Boxed(text,Skin.Overlay,0,13,null,Skin.Stroke);
        card.Width=313;FloatAt(layer,card,new Point(1600*n.x,900*n.y),1600,821);
    }
    static int StoryHit(Board map,double x,double y){
        if(!SarkazTravel.Valid(map))return -1;
        var visible=map.MindMap!.Onscreen?.AsEnumerable()??Enumerable.Range(0,map.nodes.Count);
        return visible.Where(i=>Math.Abs(map.nodes[i].x*1600-x)<102&&Math.Abs(map.nodes[i].y*900-y)<49)
            .OrderBy(i=>Math.Abs(map.nodes[i].y*900-y)+.5*Math.Abs(map.nodes[i].x*1600-x)).FirstOrDefault(-1);
    }
}
