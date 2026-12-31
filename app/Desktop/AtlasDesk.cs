using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    // All prices, directions and destinations are supplied by the individual
    // route solvers. Browsing a card is a view-local operation, never a Run edit.
    sealed record AtlasLine(int Start,string Name,string Bill,string Why,string Meter,
        string Overview,string Footer,int[] Stops,Func<int,Action<int>,UIElement> Map)
    {
        internal IEnumerable<Bento.Strategy.SquadHorizon.Stop> Agenda{get;init;}=Array.Empty<Bento.Strategy.SquadHorizon.Stop>();
        internal string First{get;init;}="";
        internal string Comparison{get;init;}="";
        internal string Key{get;init;}="";
        internal string Reading{get;init;}="";
        internal string Explanation{get;init;}="";
    }

    UIElement AtlasMapBar(string title,string meter,string accent){
        var number=new AtlasPlate(Skin,true){Width=36,Height=36,Margin=M(0,0,8)};
        var label=AtlasType(title,17,Skin.Light);
        var caption=AtlasType(meter,14,accent);caption.ToolTip=meter;
        var line=Left(H(number,label),Pair(new Border{Height=1,Margin=M(14,0,14,0),Background=C(Skin.Stroke)},caption));
        line.Margin=M(12,7,14,7);
        return line;
    }
    UIElement AtlasRule(string label,string note,string color){
        var icon=Boxed(T(label,12,Skin.InkOnAccent,true),color,0,0,M(0,1,10,0));
        icon.Padding=M(7,3,7,3);icon.VerticalAlignment=VerticalAlignment.Top;
        return Left(icon,AtlasText(note,13,Skin.Dim));
    }
    Button AtlasChoice(int n,bool selected,string caption,string bill,Action select){
        var button=Named(B("",select,selected?Skin.Tile:Skin.Deep,Skin.Light,44,null,0),"路线方案 "+(n+1),caption+"\n"+bill);
        button.Height=double.NaN;button.MinHeight=49;
        button.Padding=M(0);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var left=Boxed(AtlasType((n+1).ToString("00"),18,selected?Skin.InkOnAccent:Skin.Ghost),
                       selected?Skin.Tab:Skin.Canvas,0,0,M(0,0,10));
        left.Width=39;left.Child.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        var name=AtlasText(caption,14,selected?Skin.Light:Skin.Dim,true);
        var text=V(name);
        if(bill!="")text.Children.Add(AtlasText(bill,12,selected?Skin.Accent:Skin.Ghost));
        text.Margin=M(0,6,7,6);
        var cursor=I(selected?"\uE73E":"\uE76C",13,selected?Skin.Accent:Skin.Ghost);
        cursor.Margin=M(0,0,12,0);
        button.Content=Left(left,Pair(text,cursor));
        button.Margin=M(0,0,0,2);
        return button;
    }
    UIElement AtlasProof(Board map,int idx){
        var node=map.nodes[idx];
        var where=Catalog.Sui?GardenData.At(map,idx):Meal.Point(node)+"  "+node.type;
        string text="",stamp=where,tone=Skin.Accent;
        string Help(string s){var phrase=s.Replace("\r","").Trim();return phrase.Split('\n').FirstOrDefault()??"";}
        if(Catalog.Sami){
            var h=learnMaps&&node.type==KeyNodes.Mystery?MemoryFor(map).Hints.GetValueOrDefault(idx):null;
            if(h!=null){
                text=h.Summary+"    /    "+Help(h.Detail);tone=Amber;
            }else{ text=SamiEnvironment.Directions(map,idx,null); if(text=="")text=IceData.Hint(node.type); }
        }else if(Catalog.Sarkaz){
            var layer=map.MindMap!;
            bool uncertain=layer.Unclear.Contains(idx)||SarkazData.Key(node.type)==0;
            var env=new SarkazEffects(run,map.floor);
            if(uncertain){
                var guess=env.Difficulty==18?SarkazForecast.Mask(map,idx):null;
                text=guess==null?"图标待核，暂不指定类型。":"遮图参考    "+guess.Top()+"    ·    待现场核对";
                tone=Amber;
            }else text=node.current?"所在格。点其他格核对费用或刷新。":layer.Visited.Contains(idx)?"已经到达，不重复计算。":
                "图示为当前记录。刷新后的类型请以现场为准。";
        }else if(Catalog.Sui){
            var g=map.Garden!;
            var guess=GardenData.Guess(run,map,idx);
            string clue=GardenBoundary.Explain(map,idx);
            text=g.Weak.Contains(idx)?"轮廓待核，暂不计入复盘。":
                guess!=null?guess+"    ·    尚未揭晓":
                clue!=""?clue:node.type=="未明"?"未明格不计收益。返回地图点问号试算烛火。":GardenPlan.Explain(run,map,idx).Why;
            if(node.type=="未明"||g.Weak.Contains(idx)||guess!=null)tone=Amber;
        }
        var row=AtlasRule(stamp,text,tone);
        System.Windows.Automation.AutomationProperties.SetName(row,"节点核对 "+idx);
        return row;
    }
    UIElement AtlasDesk(bool game,Board board,List<AtlasLine> choices,StackPanel notes,string empty,LunchCoach.Field field,bool lowValue=false){
        var sheet=new Border();
        var head=new Border();
        var foot=new Border{Padding=M(13,9,12,10),Background=C(Skin.Canvas)};
        var summary=new Border();
        var list=V();
        var section=V(summary,Gap(11),Pair(AtlasLabel("路线对照","ROUTES"),T("切换查看连线",12,Skin.Ghost)),Gap(6),list,Rule(10));
        notes.Children.Insert(0,section);
        notes.Margin=M(13,13,13,15);
        var right=Scroll(notes);
        var book=HorizonViews(right,field,game);
        var widen=AtlasWidthSwitch();
        TextBlock? legend=null;
        var body=Area(Pair(head,widen),sheet,foot);
        string title=Catalog.Sami?"雪原勘测":Catalog.Sarkaz?"奇语行程":board.floor>8?"残识寻灯":"界园行卷";
        void Render(int active,bool animate){
            var line=choices[active];
            book.Bind(line.Agenda,active,choices.Count,next=>Render(next,true));
            int focus=-1;
            head.Child=AtlasMapBar(title,line.Meter,Skin.Accent);
            var detail=new Border();
            var hint=AtlasText(line.Footer,12,Skin.Ghost);
            legend=hint;
            var row=V(detail,hint);hint.Margin=M(0,4,0,0);
            foot.ToolTip=line.Footer;
            var scroll=Scroll(row);scroll.MaxHeight=82;
            foot.Child=scroll;
            void Describe(int i){
                int signal=Catalog.Sami&&learnMaps?line.Stops.FirstOrDefault(j=>board.nodes[j].type==KeyNodes.Mystery&&MemoryFor(board).Hints.ContainsKey(j),-1):-1;
                detail.Child=i>=0?AtlasProof(board,i):signal>=0?AtlasProof(board,signal):
                    AtlasRule(line.Key,line.Reading,Skin.Accent);
                scroll.ScrollToTop();
            }
            void ShowMap(bool markOnly=false){
                // Keep the existing surface when only its selection changes.
                // In particular keep keyboard focus and manually panned columns.
                if(markOnly){
                    if(sheet.Child is IceBoard ice){ice.Mark(focus);return;}
                    if(sheet.Child is ScrollViewer{Content:StoryChart scroll}){scroll.Mark(focus);return;}
                }
                sheet.Child=line.Map(focus,i=>{
                    if(i<0||i>=board.nodes.Count)return;
                    focus=i==focus?-1:i;
                    Describe(focus);
                    ShowMap(true);
                });
            }
            Describe(-1);ShowMap();
            summary.Child=AtlasHero((active==0?"优先":"备选 "+active)+"    /    "+line.Name,
                line.First,line.Why,line.Bill);
            list.Children.Clear();
            for(int i=0;i<choices.Count;i++){
                int next=i;var option=choices[i];
                string shortName=option.Start<0?option.Name:Catalog.Sui?GardenData.At(board,option.Start):option.Overview;
                string meter=option.Comparison;
                var btn=AtlasChoice(next,i==active,shortName,meter,()=>{
                    if(next!=active)Render(next,true);
                    else if(focus>=0){focus=-1;Describe(-1);ShowMap(true);}
                });
                list.Children.Add(btn);
            }
            if(line.Explanation!="")list.Children.Add(WrapText(line.Explanation,13,Skin.Dim,M(0,5)));
            if(animate){
                right.ScrollToTop();
                Transit.Enter(summary,!testing,7,133);
                Transit.Enter(sheet,!testing,4,116);
            }
        }
        if(choices.Count==0){
            widen.Visibility=Visibility.Collapsed;
            head.Child=AtlasMapBar(title,lowValue?"可达 · 暂不推荐":"等待核对",Amber);
            var blank=V(Skin.Emblem(58,Skin.Ghost),Gap(12),AtlasText(empty,15,Skin.Dim));
            blank.VerticalAlignment=VerticalAlignment.Center;blank.Margin=M(20,0,20,0);
            sheet.Child=blank;
            section.Children.Clear();
            section.Children.Add(lowValue?AtlasHero("保留票券","先比较纵移代价","回地图点选目标，可查看已确认的通路和花费。"):
                AtlasHero("路线待核","先确认当前地图",empty));
            section.Children.Add(Gap(16));
        }else Render(0,false);
        return AtlasColumns(body,book.View,widen,63,on=>{
            if(legend!=null)legend.Visibility=on?Visibility.Collapsed:Visibility.Visible;
        });
    }
}
