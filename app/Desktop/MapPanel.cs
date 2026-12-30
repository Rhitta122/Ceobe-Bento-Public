using System.Windows.Controls.Primitives;
namespace Tide;

public sealed partial class Shell
{
    static readonly Dictionary<string,string> eventsArt=Catalog.Read<Dictionary<string,string>>("data/icons/events.json");
    const string PopupBg="#222B30";
    static Border ClueCard(Board data,int i,Action dismiss,double available,bool embedded=false){
        var skin=ExpeditionSkin.For("blackflow");
        var spot=data.nodes[i];var clues=Clues.For(data,i);
        var choices=Clues.Candidates(data,i);var events=Clues.Events(data,i);
        bool dual=choices.Length>0&&events.Length>0;
        var close=Named(B("",dismiss,skin.Tile,skin.Light,24,null,6),"关闭节点线索");
        close.Content=I("\uE8BB",11,skin.Light);
        var identity=H(T(spot.type,17,skin.Light,true),T("    "+(spot.row+1)+" 行 "+(spot.col+1)+" 列",12,skin.Accent,true));
        var header=V(Pair(identity,close),T(clues.FirstOrDefault()??"位置待核",12,skin.Dim,false,M(0,3,0,0)));
        header.Margin=M(13,9,10,9);
        var top=V(new Grid{Children={new AtlasPlate(skin),header}});
        var tabs=new Grid{Margin=M(11,10,11,0)};
        var stage=new Border{Padding=M(11,8,10,6)};
        var foot=new Border{Padding=M(11,6,11,9)};
        var card=Boxed(Area(top,stage,foot),skin.Overlay,0,0,null,skin.Stroke);
        if(!embedded){
            card.Width=330;card.MaxHeight=Math.Max(84,Math.Min(490,available-14));card.Effect=V2.Shade();
        }
        if(dual){
            tabs.ColumnDefinitions.Add(new());tabs.ColumnDefinitions.Add(new());
            top.Children.Add(tabs);
            if(!embedded)card.Height=Math.Min(397,card.MaxHeight);
        }
        void Display(bool encounter){
            var body=V();
            if(dual){
                tabs.Children.Clear();
                for(int n=0;n<2;n++){
                    int tab=n;bool on=(n==1)==encounter;
                    string name=n==0?"节点候选":"本层事件";
                    var key=Named(B(name+"    "+(n==0?choices.Length:events.Length),()=>Display(tab==1),
                        on?skin.Tab:skin.Tile,on?skin.InkOnAccent:skin.Light,30,null,2),"树海线索 · "+name);
                    Grid.SetColumn(key,n);tabs.Children.Add(key);
                }
            }
            void Note(string s)=>body.Children.Add(AtlasText(s,12,skin.Ghost));
            if(!encounter&&EndingRoute.ExitHints(data,true).Contains(spot))
                Note("出口候选 · 构型符合，点亮后核对类型。");
            string notice="";
            if(!encounter&&Clues.FirstReadNote(data,i) is {Length:>0} pending){
                body.Children.Add(WrapText(pending,13,skin.Light,M(0,1,0,3)));
                notice="暂不按步数推测这个节点。";
            }else if(!encounter&&Clues.TraderHint(data,i)){
                body.Children.Add(Left(MarginOf(V2.Node("诡意行商",30),M(0,0,9,0)),
                    T(Clues.GreenTitle,13,skin.Light,true)));
                Note("这里通常是绿商。黄商是秘境行商。");
                Note("按出生点、道路和出口核对，不能只数步数。");
                notice="社区构型参考，未计入路线收益。";
            }else if(!encounter&&choices.Length>0){
                bool right=clues.Any(x=>x.Contains("右区剩余"));
                Note(right?"右区剩余名额":"同类步数频率　·　各类单独计数，非本格概率");
                if(spot.type=="未知")Note("未分辨战斗或事件，合并两类候选。");
                var candidates=new UniformGrid{Columns=2,Margin=M(0,5,0,0)};
                foreach(var kind in choices){
                    string amount=Clues.Frequency(data,i,kind);
                    var desc=V(T(kind,12,skin.Light,true));
                    string tally=Clues.MeasuredAt(data,i,kind);
                    if(amount=="100%"&&tally.Length>0)desc.Children.Add(AtlasText(tally,11,skin.Accent));
                    else if(amount!="")desc.Children.Add(AtlasType(amount,14,skin.Accent));
                    desc.VerticalAlignment=VerticalAlignment.Center;
                    var tile=Left(MarginOf(V2.Node(kind,27),M(1,0,8)),desc);
                    var block=Boxed(tile,skin.Canvas,0,4,M(0,0,3,3));block.MinHeight=42;
                    block.ToolTip=kind+(tally!=""?"  ·  "+tally+"，非本格概率":"");
                    candidates.Children.Add(block);
                }
                body.Children.Add(candidates);
                notice=right?"候选需点亮确认。":(data.floor==4?"普通四层参考。":"")+"点亮后再核对节点类型。";
            }else if(encounter&&events.Length>0){
                Note("不期而遇  ·  本层已观测事件占比");
                var cards=new UniformGrid{Columns=2,Margin=M(0,6,0,1)};
                foreach(string name in events){
                    var photo=new Image{Source=V2.ImageFor("icons/"+eventsArt.GetValueOrDefault(name)),Stretch=Stretch.UniformToFill,Height=57,ClipToBounds=true};
                    var caption=Pair(T(name,11.5,skin.Light,true),AtlasType(Clues.EventFrequency(data,i,name),12,skin.Accent));
                    caption.Margin=M(1,3,1,1);caption.ToolTip=name;
                    cards.Children.Add(MarginOf(V(photo,caption),M(2,0,4,6)));
                }
                body.Children.Add(cards);
                notice=(data.floor==4?"普通四层参考。":"")+"仅统计本层事件，具体内容以揭晓为准。";
            }
            if(body.Children.Count==0)Note(spot.current?"当前所在节点。":spot.type.StartsWith("未知")?"这个位置暂无线索。":"本次读图已显示节点类型。");
            foot.Child=notice!=""?AtlasText(notice,12,skin.Second):null;
            foot.Visibility=notice==""?Visibility.Collapsed:Visibility.Visible;
            if(embedded){
                if(encounter)body.Children.Add(Named(B("返回行动记录",dismiss,skin.Tile,skin.Light,30,null,6),"收起本层事件"));
                stage.Child=body;
            }else stage.Child=Scroll(body);
        }
        Display(choices.Length==0&&events.Length>0);
        return card;
    }
    static void FloatAt(Canvas over,Border card,Point p,double w,double h){
        card.Measure(new Size(card.Width,h));
        double x=p.X+26+card.Width>w?p.X-card.Width-25:p.X+26;
        V2.Put(over,card,Math.Clamp(x,6,Math.Max(6,w-card.Width-6)),Math.Clamp(p.Y-88,6,Math.Max(6,h-card.DesiredSize.Height-7)));
    }
    UIElement MapPage()=>MapSheet(false);
    UIElement MapSheet(bool game){
        if(RecallPage(game) is {} remembered)return remembered;
        Board data=game?hudMap??live??run.Map??Displayed:Displayed;
        bool sample=data.source=="构型预览";
        bool latest=!run.PoolHold&&!sample&&(data==run.Map||data==live);
        var title=H(MarginOf(MapIdentity("树海"),M(0,0,9)));
        string[] cn={"","第一层","第二层","第三层","第四层","第五层","第六层"};
        void Choose(Board b){
            if(game){hudMap=b;RefreshHud();}
            else{preview=b==run.Map?null:b;chosen=-1;Nav(0);}
        }
        for(int j=1;j<=5;j++){
            int floor=j;var saved=run.Steps.LastOrDefault(s=>s.board?.floor==floor)?.board;
            if(game&&saved==null&&data.floor!=floor)continue;
            var pill=MapTab(cn[j],()=>Choose(saved??Board.Preview(Catalog.Maps.First(m=>m.floor==floor))),j==data.floor);
            pill.ToolTip=Catalog.Names[j]+(saved!=null?" · 本局记录":" · 构型预览");title.Children.Add(pill);
        }
        title.Children.Add(MapTools(game,data.floor));
        var layouts=Catalog.Maps.Where(m=>m.floor==data.floor).OrderBy(m=>int.TryParse(m.id.Split('-').Last(),out int n)?n:0).ToArray();
        int selected=Array.FindIndex(layouts,l=>l.id==data.template);
        string label=sample?"构型预览":data.source+"  "+data.time.ToString("HH:mm");
        var options=H(T(Catalog.Names[data.floor]+"   ·   "+label,12,Sub,false,M(0,0,12)));
        if(!game){
            options.Children.Add(Pick(selected<0?"实测图":"构型  "+(selected+1).ToString("00"),layouts.Select((m,i)=>$"构型 {(i+1):00}   ·   {m.rows} × {m.columns}"),i=>Preview(layouts[i]),102));
        }
        UIElement resourceRow=Counters(false,latest||run.PoolHold?null:data);
        if(run.StoreNote.Length>0&&!sample){
            var shop=V2.Pill("行商记录",()=>{bagPending="shop";OpenPage(2);});
            shop.ToolTip=WrapText(run.StoreNote,13,Ink);((TextBlock)shop.ToolTip).MaxWidth=345;
            resourceRow=Pair(resourceRow,shop);
        }
        var top=V(Pair(title,options),Gap(9),resourceRow,Gap(12));
        var canvas=new BoardView(data){Selected=game?-1:chosen,Filter=filter};
        if(run.PoolHold)top.Children.Add(WrapText(LiveWallet.PoolHint,13,Skin.Accent,M(2,0,0,5)));
        else if(latest&&LunchOnMap(game,data,canvas) is {} hint)top.Children.Add(hint);
        var over=new Canvas{ClipToBounds=true};var wrap=new Grid();wrap.Children.Add(canvas);wrap.Children.Add(over);
        var idle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(230)};
        void Clear(){idle.Stop();over.Children.Clear();}
        idle.Tick+=(_,_)=>Clear();
        void CardAt(int k){
            idle.Stop();
            if(k<0){if(!over.IsMouseOver)idle.Start();return;}
            Clear();
            var card=ClueCard(data,k,Clear,canvas.ActualHeight);
            card.MouseEnter+=(_,_)=>idle.Stop();card.MouseLeave+=(_,_)=>idle.Start();
            FloatAt(over,card,canvas.Position(k),canvas.ActualWidth,canvas.ActualHeight);
        }
        wrap.SizeChanged+=(_,_)=>Clear();
        canvas.Highlight=CardAt;canvas.Unloaded+=(_,_)=>Clear();
        canvas.Chosen=k=>{if(game)CardAt(k);else{chosen=k;Nav(0);}};
        top.Children.Add(ScoutBar(data,canvas,latest));
        if(game)return MapSurface(Area(top,wrap),true,16);
        var tools=H();var commands=H();
        string[] kinds=new[]{"" ,"行商","作战","未知"}.Concat(Catalog.Types.Skip(1)).Concat(data.nodes.Select(n=>n.type)).Distinct().ToArray();
        tools.Children.Add(Pick(filter==""?"高亮节点":filter,kinds.Select(k=>k==""?"全部节点":k),k=>{filter=kinds[k];Nav(0);RefreshHud();},129));
        tools.Children.Add(T($"{data.nodes.Count} 格  ·  {data.edges.Count} 条连线",12,Sub,false,M(12)));
        Board Copy()=>JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(data))!;
        if(sample&&run.Map==null&&!example)commands.Children.Add(V2.Pill("体验示例",OpenExample));
        if(sample)commands.Children.Add(V2.Pill("用此构型手动记录",()=>{
            var b=Copy();b.source="手动构型";b.time=DateTime.Now;preview=null;chosen=-1;Change(r=>r.Take(b));Say("已记入本局，点击格子可标注位置与类型。");
        },true));
        if(preview!=null&&run.Map!=null)commands.Children.Add(V2.Pill("返回本局地图",()=>Choose(run.Map)));
        if(latest&&chosen>=0&&chosen<data.nodes.Count){
            int idx=chosen;
            void Fix(string? name){
                var b=Copy();if(name==null){foreach(var n in b.nodes)n.current=false;b.nodes[idx].current=true;}else b.nodes[idx].type=name;
                b.nodes[idx].manual=true;b.meters=null;b.time=DateTime.Now;b.source="手动校正";preview=null;Change(r=>r.Take(b));Say("本次校正已记入探索记录。");
            }
            commands.Children.Add(T(BoardView.Explain(data.nodes[idx]),12,Ink,true,M(0,0,11)));
            commands.Children.Add(Pick("改类型",Catalog.BlackTypes,k=>Fix(Catalog.BlackTypes[k]),95));
            commands.Children.Add(MarginOf(V2.Pill("设为当前位置",()=>Fix(null),true),M(8)));
        }else if(latest)commands.Children.Add(T("悬停查看详情，点选可校正节点",12,Sub));
        var foot=Pair(tools,commands);foot.Margin=M(0,11);
        return MapSurface(Area(top,wrap,foot),false,12);
    }
}
