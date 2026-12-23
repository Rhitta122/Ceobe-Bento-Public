using System.Windows.Controls.Primitives;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell{
    bool reviewingSignals;
    static Board SignalBoard(bool revealed=false){
        var b=SamiCoachChecks.Fixture();
        b.nodes[0].type="不期而遇";b.nodes[4].type="安全的角落";b.nodes[5].type="兴致盎然";
        if(revealed){
            b.nodes[1].type=KeyNodes.Lost;b.nodes[2].type=KeyNodes.Shop;
            b.time=b.time.AddMinutes(1);
            foreach(var n in b.nodes)n.x+=.039;
        }
        return b;
    }
    // The isolated demo has no live observations. Exercise all four
    // filters with a temporary model of a map, never with a journal write.
    static Run ProbeDemo(){
        var a=SignalBoard();var b=SignalBoard(true);
        var r=new Run{Id=1,Difficulty=15,Floor=3};
        r.Steps.Add(new(a.time,"演示观察",3,"",a));r.Steps.Add(new(b.time,"演示揭晓",3,"",b));
        for(int i=1;i<=3;i++){
            var q=new FogTrial{Step=0,Node=i,Area=3,Fog=KeyNodes.Mystery,Search=new(82,15,i==2?0:2)};
            if(i<3){q.Reveal=1;q.RevealedNode=i;q.Answer=b.nodes[i].type;}
            r.Forecasts.Add(q);
        }
        return r;
    }
    // Keep this view self-contained. Changing a filter never calls the map
    // tracker or asks today's model to re-score an old game.
    UIElement ReviewSignals(Run selected,Run[] history,bool game,bool demo=false){
        var host=new Border();
        if(example){selected=ProbeDemo();history=new[]{selected};demo=true;}
        var rows=history.DistinctBy(r=>r.Id).SelectMany(ProbeReview.Read).ToArray();
        bool recent=selected==history[0];
        int item=1,filter=0,cursor=0,zoom=0;
        var models=rows.Select(e=>e.Mark.Model).Distinct().OrderByDescending(t=>t).ToArray();
        int model=models.FirstOrDefault();
        var titles=new[]{"误报","漏报","相符","待揭晓","全部"};
        void Draw(){
            var body=V();
            Button ActionKey(string id,string text,Action go,bool active=false,int pad=9){
                var b=Pill(text,go,active,false,28,pad);b.Name=id;b.Margin=M(0,0,5,0);return b;
            }
            var left=H(ActionKey("ProbeClose","‹  预测核对",()=>{reviewingSignals=false;ShowIcePanel(game,5);}),
                T((demo?"隔离样例   /   ":"")+"N15   探路线索核对",15,Skin.Accent,true,M(6,4,0,0)));
            var scope=H(ActionKey("ProbeOne",history.Length>1?"选中局":"第 "+selected.Id+" 局",()=>{recent=false;cursor=filter=0;Draw();},!recent),
                ActionKey("ProbeMany","本局和最近 100 局",()=>{recent=true;cursor=filter=0;Draw();},recent));
            if(!example&&history.Length>1){
                string Caption(Run r)=>"第 "+r.Id+" 局  "+r.At.ToString("MM/dd");
                var choose=Pick(Caption(selected),history.Select(Caption),i=>{selected=history[i];recent=false;cursor=filter=0;Draw();},137);
                choose.Name="ProbeChoose";
                scope.Children.Insert(0,MarginOf(choose,M(0,0,5,0)));
            }
            body.Children.Add(Pair(left,scope));body.Children.Add(Gap(7));
            var guide=WrapText(example?"模拟格位与门槛结果，不计入个人记录。点击任一张图可放大核对。":
                item==3&&model==110?"先行一步只提示到列。同列问号可能一起过线，图中逐格核对首次分数，不能用它判断具体在哪一格。":
                "只核对首次探路分。达到门槛的格子记为过线，实际提示次数受目标、路线和抗干扰余额影响。与正式预测分开统计。",12,Sub,M(0,5));
            var kinds=H();
            for(int n=0;n<4;n++){
                int j=n;
                kinds.Children.Add(ActionKey("ProbeKind"+j,AnnualStudy.Priority[j],()=>{item=j;cursor=filter=0;Draw();},item==j));
            }
            if(!recent&&!rows.Any(e=>e.Owner==selected&&e.Mark.Model==model))model=rows.FirstOrDefault(e=>e.Owner==selected)?.Mark.Model??model;
            var editions=H();
            foreach(int code in models.Where(t=>recent||rows.Any(e=>e.Owner==selected&&e.Mark.Model==t))){
                string label=example?"只作演示":code==82?"0.8.2 评分":"0.11 评分";
                if(models.Length>1)editions.Children.Add(ActionKey("ProbeVer"+code,label,()=>{model=code;filter=cursor=0;Draw();},code==model));
                else editions.Children.Add(T(label,12,Muted,false,M(0,5)));
            }

            var all=rows.Where(e=>(recent||e.Owner==selected)&&e.Applies(item)&&e.Mark.Model==model).ToArray();
            var status=ProbeReview.Count(all,item);
            if(!learnMaps)body.Children.Add(WrapText("地图记忆已关，只读已有记录。",13,Amber,M(0,4)));
            if(status.Total==0){
                var empty=WrapText("暂无可核线索。开启地图记忆并选 N15 后，等第 2 至 5 层的地图稳定。仅在没有本局回忆、历史投票或确定结论的格子记录。旧局、截图和密文改写不会补填。",14,Sub,M(0,14,12,12));
                empty.Name="ProbeEmpty";body.Children.Add(empty);
                body.Children.Insert(2,Pair(kinds,editions));body.Children.Add(guide);host.Child=Scroll(body);return;
            }
            var tally=WrapText($"可核 {status.Rated} / {status.Total} 格    ·    过线 {status.Alerts} 格，其中 {status.Pending} 格待揭晓",14,Ink,M(0,6,0,7));
            tally.Name="ProbeTally";
            var bar=H();
            var counts=new[]{status.Extra,status.Missed,status.Match,status.Waiting,status.Total};
            if(counts[filter]==0)filter=Array.FindIndex(counts,n=>n>0);
            for(int n=0;n<counts.Length;n++){
                int k=n;var b=ActionKey("ProbeFilter"+n,titles[k]+" "+counts[k],()=>{cursor=0;filter=k;Draw();},filter==k);
                b.IsEnabled=counts[k]>0;bar.Children.Add(b);
            }
            var group=all.Where(x=>filter==4||x.Result(item)==titles[filter]).ToArray();
            cursor=Math.Clamp(cursor,0,group.Length-1);
            var flip=H();
            if(group.Length>1){
                flip.Children.Add(ActionKey("ProbePrev","‹",()=>{cursor=(cursor+group.Length-1)%group.Length;Draw();},false,10));
                flip.Children.Add(T($"{cursor+1} / {group.Length}",13,Skin.Second,true,M(4,5,9,0)));
                flip.Children.Add(ActionKey("ProbeNext","›",()=>{cursor=(cursor+1)%group.Length;Draw();},false,10));
            }
            body.Children.Add(Pair(kinds,bar));
            body.Children.Add(Pair(tally,editions));
            var entry=group[cursor];var q=entry.Q;
            string text=entry.Called(item)?AnnualStudy.Priority[item]+"过线":"未到"+AnnualStudy.Priority[item]+"门槛";
            string answer=entry.After==null?"仍未揭晓":"实读 "+q.Answer;
            var result=WrapText($"第 {entry.Owner.Id} 局    ·    {Catalog.IceAreas[q.Area]}    ·    首图 {entry.Position}     {text}  →  {answer}",14,Skin.Second,M(0,2,0,7));
            result.Name="ProbeSelected";body.Children.Add(Pair(result,flip));
            if(entry.After==null&&zoom==2)zoom=0;
            var compare=new UniformGrid{Columns=zoom==0?2:1,Rows=1};
            UIElement Shot(Board b,int key,string tag,int which){
                var map=new IceBoard(b){Width=886,Height=478,IsHitTestVisible=false};
                map.Mark(key);
                // Crop empty margins only, keeping the original node coordinates.
                double top=Math.Max(0,b.nodes.Min(t=>t.y)*map.Height-54);
                double bottom=Math.Min(map.Height,b.nodes.Max(t=>t.y)*map.Height+58);
                var field=new Canvas{Width=map.Width,Height=bottom-top,ClipToBounds=true};
                Put(field,map,0,-top);
                double x=b.nodes[key].x*map.Width,y=b.nodes[key].y*map.Height-top-8;
                var mark=new Border{BorderBrush=C("#FFF192"),BorderThickness=new Thickness(5),Width=107,Height=49,IsHitTestVisible=false};
                Put(field,mark,x-53.5,y-24.5);
                var frame=new Viewbox{Stretch=Stretch.Uniform,Child=field};
                var view=B("",()=>{zoom=zoom==0?which:0;Draw();},Skin.Tile,Ink,32,null,0);
                view.Name="ProbeMap"+which;
                view.Height=double.NaN;
                var detail=Pair(T(tag,13,Ink,true),T(zoom==0?"放大  ＋":"返回对照",12,Skin.Second));
                var sheet=Area(MarginOf(detail,M(3,0,3,5)),frame);
                view.Content=sheet;view.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                view.ToolTip=zoom==0?"只看此图。金框是核对位置。":"恢复前后两幅图";
                return MarginOf(view,M(0,0,6,0));
            }
            if(zoom!=2)compare.Children.Add(Shot(entry.Before,q.Node,"首次观察    /    "+text,1));
            if(zoom!=1)compare.Children.Add(entry.After==null?Boxed(WrapText("等待在同一张地图确认这一格。未揭晓不参与命中和误报。",14,Sub,M(12,24,10,0)),Skin.Tile,0,8):
                Shot(entry.After,q.RevealedNode,"后来揭晓    /    "+q.Answer,2));
            var foot=V(guide);
            guide.ToolTip="金框为核对位置。平移前后用邻格对齐。过线却揭晓为别的类型算误报，低于门槛但揭晓为目标算漏报。排除整层、冲突和无法定位的记录不计。";
            if(zoom==0)host.Child=Area(body,compare,foot);
            else{
                var tools=H(ActionKey("ProbePair","‹  返回对照",()=>{zoom=0;Draw();}));
                if(entry.After!=null)tools.Children.Add(ActionKey("ProbeOpposite",zoom==1?"看揭晓":"看首图",()=>{zoom=3-zoom;Draw();},true));
                var desc=WrapText($"第 {entry.Owner.Id} 局    ·    {Catalog.IceAreas[q.Area]}    ·    "+text+"  →  "+answer,14,Skin.Second,M(4,3));
                host.Child=Area(MarginOf(Pair(desc,tools),M(0,0,0,8)),compare,WrapText("金框标出同一格。这里回放当时读到的节点与连线，不会重新打分。",13,Sub,M(0,6)));
            }
        }
        Draw();return host;
    }
}
