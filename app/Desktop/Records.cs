using Microsoft.Win32;
using TextElement=System.Windows.Documents.TextElement;
using System.Windows.Controls.Primitives;

namespace Tide;

public sealed partial class Shell
{
    const string RecInk=Ink, RecGray=Sub, RecSoft=Lift, RecPaper="#DD10171D";
    bool recStats;
    int recRange=20, recLimit=50;
    int? recFloor;
    string? recFirst,recSecond,recPart;
    bool recShowSingle=true,recShowPart=true;
    double recStatsOffset;
    readonly HashSet<int> recHidden=new();

    static Button RecButton(string text,Action callback,bool active=false,int h=30){
        var b=B(text,callback,active?Mint:RecSoft,active?Bg:RecInk,h,null,12);
        b.Tag=new CornerRadius(0);
        return b;
    }
    static Border RecLabel(string label){
        var x=Boxed(T(label,12,RecInk),RecSoft,0,0,M(0,0,6,5));
        x.Padding=M(10,4,10,4);return x;
    }
    static FrameworkElement RecIcon(string name,double size){
        string id=Catalog.Items.FirstOrDefault(x=>x.name==name)?.id??"";
        var pic=V2.Picture(id,name,size);
        pic.ToolTip=name;
        return pic;
    }
    // Older runs contain no "inventory complete" bit. Only use a category with an explicit observation.
    static bool RecObserved(Run r,string type){
        if(r.Bag.Any(g=>g.type==type))return true;
        return r.Steps.Any(s=>s.text.StartsWith("获得"+type+" · ",StringComparison.Ordinal));
    }
    static IEnumerable<Goods> RecHeld(Run r)=>r.Bag.Where(g=>!g.used);
    static int? RecCount(Run r,string type)=>RecObserved(r,type)?RecHeld(r).Count(g=>g.type==type):null;
    static string RecNum(int? value)=>value?.ToString()??"—";
    static string RecTitle(Run r)=>r.Stage?.Label??(r.Floor>0&&r.Floor<Catalog.Names.Length ? Catalog.Names[r.Floor] : Catalog.Theme);
    static FrameworkElement RecMini(string title,string amount){
        var v=V(T(title,11,RecGray),T(amount,20,RecInk,true,M(0,1)));
        v.Width=96;return v;
    }
    UIElement RecordsPage(){
        // Re-reading an archived run would replace the board objects when stepping through snapshots.
        UIElement host;
        if(!recStats&&old!=null)host=RecReview(old.Id==run.Id?run:old);
        else{
            var rows=new[]{run}.Concat(db.Recent(recStats?recRange:recLimit)).ToList();
            host=recStats?RecStatistics(rows):RecList(rows);
        }
        var outer=Lacquer(host,15);
        outer.MaxWidth=1024;
        return outer;
    }
    UIElement RecList(List<Run> rows){
        var items=V();
        foreach(var r in rows.Take(recLimit)){
            bool current=r.Id==run.Id;
            var info=H(T($"第 {r.Id} 局",12,current?Mint:RecInk,true),T($"{r.At:yyyy.MM.dd   HH:mm}",12,RecGray,false,M(16)));
            if(current)info.Children.Add(T("本局",12,Mint,true,M(16)));
            if(r.Done)info.Children.Add(T(Outcome(r),12,r.Cleared==true?Amber:RecGray,true,M(14)));
            var top=Pair(V(info,T(RecTitle(r),18,RecInk,true,M(0,3))),
                H(RecMini("分数",RecNum(r.Score)),RecMini("收藏品",RecNum(RecCount(r,"收藏品")))));
            var icons=H();
            var relics=RecHeld(r).Where(g=>g.type=="收藏品").ToArray();
            var shown=relics.Length>0?relics:RecHeld(r).ToArray();
            if(shown.Length==0)icons.Children.Add(T(r.Bag.Count>0?"暂无持有物品":"暂无物品记录",12,RecGray));
            foreach(var g in shown.Take(12))icons.Children.Add(MarginOf(Medal(RecIcon(g.name,24),28,Skin.Ghost),M(0,0,6)));
            if(shown.Length>12)icons.Children.Add(T("+"+(shown.Length-12),12,RecGray));
            icons.Height=28;
            var line=new Border{Background=C(Line),Height=1,Margin=M(0,8,0,7)};
            var b=B("",()=>{old=r;historyMap=null;recFloor=null;Nav(4);},current?"#20343D":StyleKit.Panel,RecInk,109,null,0);
            LeafRow(b,current,Alloy);
            var indicator=new Border{Width=2,Height=109,Background=C(current?Alloy:RecSoft)};
            var arrow=I("\uE76C",14,current?Alloy:RecGray);
            if(b is TraceButton tab)tab.BindSymbol(arrow,4);
            var content=V(top,line,Pair(icons,arrow));
            content.VerticalAlignment=VerticalAlignment.Center;
            b.Content=StyleKit.Left(indicator,MarginOf(content,M(16,0,15)));b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Tag=new CornerRadius(0);b.Margin=M(0,0,7,7);
            b.ToolTip="回看第 "+r.Id+" 局的地图与记录";
            items.Children.Add(b);
        }
        if(rows.Count>recLimit)items.Children.Add(RecButton("更早记录",()=>{recLimit+=50;Nav(4);}));
        var heading=FolioBanner(4,"个人数据","EXPLORATION LOG",H(MarginOf(TurnLaunch(run),M(0,0,8)),RecButton("对局统计",()=>{recStats=true;Nav(4);},true,32)));
        var facts=H();
        void AddFact(string name,string value){
            var label=T(name,13,Skin.Dim);
            var data=T(value,17,Alloy,true,M(10));
            facts.Children.Add(H(label,data));
            facts.Children.Add(new Border{Width=1,Height=14,Margin=M(18,0,18,0),Background=C(Skin.Stroke)});
        }
        AddFact("本局难度",run.Difficulty<0?"—":"N "+run.Difficulty);
        AddFact("已招干员",run.Roster.Count+" 人");
        AddFact("地图记录",run.Steps.Count(s=>s.board!=null)+" 张");
        var intro=V(heading,MarginOf(Pair(facts,T(Catalog.Theme,13,Skin.Ghost)),M(5,12,12,12)));
        return Area(intro,LedgerBackdrop(Scroll(items),201),RecScore());
    }
    UIElement RecScore(){
        var value=Input(run.Score?.ToString()??"","本局结算分数");
        value.Width=116;value.MaxLength=8;value.Background=C(StyleKit.Panel);value.Foreground=C(RecInk);
        value.CaretBrush=C(Mint);value.BorderBrush=C(Line);
        void Save(){
            if(!int.TryParse(value.Text,out int n)||n<0){Say("结算分数请填写非负整数。");return;}
            FinishBento(n,run.Done?run.Cleared:null,false);
        }
        value.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Save();}};
        var tools=H(value,MarginOf(RecButton("保存分数",Save,true,34),M(10)),MarginOf(BentoEntry(value),M(10)));
        if(Catalog.Sami&&run.Difficulty==15&&!example)
            tools.Children.Add(MarginOf(RecButton("评价本局干员",()=>{weightTab=1;OpenCoach(false,6);},false,34),M(10)));
        var row=Pair(T("本局结算分数",13,RecGray),tools);
        return MarginOf(row,M(0,10,8));
    }
    UIElement RecReview(Run r){
        var back=RecButton("‹   个人数据",()=>{old=null;historyMap=null;recFloor=null;Nav(4);});
        var head=Pair(StyleKit.Left(MarginOf(back,M(0,0,12)),T(RecTitle(r),15,RecInk,true)),
            H(MarginOf(TurnLaunch(r),M(0,0,9)),RecLabel("分数  "+RecNum(r.Score)),RecLabel("收藏品  "+RecNum(RecCount(r,"收藏品")))));
        var body=V();
        if(r.Done&&r.Cleared.HasValue)body.Children.Add(T("探索结果    "+Outcome(r),15,Mint,true,M(0,0,0,10)));
        var floors=r.Steps.Select(s=>s.floor).Append(r.Floor).Distinct().OrderBy(x=>x).ToArray();
        if(!recFloor.HasValue||!floors.Contains(recFloor.Value))recFloor=r.Map?.floor??r.Floor;
        int fl=recFloor.Value;
        var tabs=new WrapPanel();
        string Floor(int n)=>Catalog.AreaName(n);
        foreach(int f in floors)tabs.Children.Add(MarginOf(RecButton(Floor(f),()=>{historyMap=null;recFloor=f;Nav(4);},f==fl,28),M(0,0,6,6)));
        var steps=r.Steps.Where(s=>s.floor==fl).ToList();
        var frames=steps.Where(s=>s.board!=null).Select(s=>s.board!).ToList();
        var selected=frames.Contains(historyMap!)?historyMap:frames.LastOrDefault();
        body.Children.Add(T("地图",15,RecInk,true,M(0,0,0,9)));
        body.Children.Add(tabs);
        var info=new WrapPanel{Margin=M(0,2,0,6)};
        info.Children.Add(RecLabel("难度  "+(r.Difficulty>=0?r.Difficulty.ToString():"—")));
        info.Children.Add(RecLabel("本层记录  "+steps.Count));
        info.Children.Add(RecLabel("地图快照  "+frames.Count));
        if(selected!=null){
            info.Children.Add(RecLabel("源石锭  "+RecNum(selected.savedGold??selected.gold)));
            info.Children.Add(RecLabel("格子  "+selected.nodes.Count));
            info.Children.Add(RecLabel("连线  "+selected.edges.Count));
        }
        body.Children.Add(info);
        if(selected!=null){
            FrameworkElement map=Catalog.Sami?new IceBoard(selected){Height=274}:new BoardView(selected){Compact=true,Height=274,DetailCards=false};
            map.SizeChanged+=(_,_)=>map.Clip=new RectangleGeometry(new Rect(0,0,map.ActualWidth,map.ActualHeight));
            body.Children.Add(map);
            int index=frames.IndexOf(selected);
            void Move(int delta){historyMap=frames[index+delta];Nav(4);}
            var before=RecButton("上一张",()=>Move(-1),false,26);before.IsEnabled=index>0;
            var after=RecButton("下一张",()=>Move(1),false,26);after.IsEnabled=index<frames.Count-1;
            body.Children.Add(MarginOf(Pair(T($"{selected.time:HH:mm:ss}    {selected.source}   ·   {index+1} / {frames.Count}",12,RecGray),H(before,MarginOf(after,M(6)))),M(0,7)));
        }else body.Children.Add(Boxed(T("这一层尚未记录地图",13,RecGray),StyleKit.Panel,0,17));
        body.Children.Add(T("本层足迹",15,RecInk,true,M(0,17,0,9)));
        var timeline=V();
        if(steps.Count==0)timeline.Children.Add(T("本层暂无操作记录。",13,RecGray));
        foreach(var s in steps.AsEnumerable().Reverse()){
            UIElement label=WrapText(s.text,13,RecInk);
            if(s.board!=null){
                var go=RecButton("回看",()=>{historyMap=s.board;Nav(4);},ReferenceEquals(s.board,selected),27);
                label=Pair(label,go);
            }
            var clock=T(s.time.ToString("HH:mm:ss"),12,s.board!=null?Mint:RecGray);clock.Width=78;
            timeline.Children.Add(MarginOf(StyleKit.Left(clock,label),M(0,4,0,5)));
        }
        body.Children.Add(Boxed(timeline,StyleKit.Panel,0,14));
        if(RecHeld(r).Any()){
            body.Children.Add(T("本局最后记录的持有物品",14,RecInk,true,M(0,16,0,8)));
            var items=new WrapPanel();
            foreach(var g in RecHeld(r))items.Children.Add(MarginOf(RecIcon(g.name,34),M(0,0,7,5)));
            body.Children.Add(Boxed(items,StyleKit.Panel,0,14));
        }
        return Area(MarginOf(head,M(0,0,6,15)),Scroll(MarginOf(body,M(0,0,7))),r.Id==run.Id?RecScore():null);
    }
    static string[] RecTitles=>Catalog.Sami?new[]{"平均结算分","平均收藏品数","平均密文板数","平均宣告次数"}:new[]{"平均结算分","平均收藏品数","平均零件数","平均实托邦数"};
    static string[] RecTypes=>new[]{"","收藏品",Catalog.Secondary,"实托邦"};
    FrameworkElement RecPoster(List<Run> rows){
        var top=Pair(H(Boxed(Brand(),"#163840",0,7),MarginOf(V(T("小刻的肉鸽便当   /   "+Catalog.Theme,18,RecInk,true),
            T($"最近 {rows.Count} 局对局统计  ·  {rows.Last().At:MM.dd} – {rows.First().At:MM.dd}",12,RecGray,false,M(0,5))),M(14))),
            T("EXPEDITION REPORT",11,Mint,true));
        var grid=new UniformGrid{Rows=1,Margin=M(0,5,0,3)};
        for(int i=0;i<4;i++){
            if(recHidden.Contains(i))continue;
            var valid=rows.Select(r=>i==0?r.Score:i==3&&Catalog.Sami?(RecObserved(r,"密文板")?r.Steps.Count(x=>x.text.StartsWith("密文宣告 · ")):null):RecCount(r,RecTypes[i])).Where(x=>x.HasValue).Select(x=>x!.Value).ToList();
            string val=valid.Count==0?"—":valid.Average().ToString("0.##");
            var title=T(RecTitles[i],13,Mint);
            var num=T(val,29,RecInk,true,M(0,2,0,2));
            var group=V(title,num,T($"有效 {valid.Count} 局",11,RecGray));
            group.HorizontalAlignment=HorizontalAlignment.Center;grid.Children.Add(group);
        }
        var card=V(top,Rule(13),grid);
        var selected=rows.Where(r=>RecObserved(r,"收藏品")).ToArray();
        var parts=rows.Where(r=>RecObserved(r,Catalog.Secondary)).ToArray();
        bool Has(Run r,string s)=>RecHeld(r).Any(g=>g.type=="收藏品"&&g.name==s);
        var bottom=new UniformGrid{Rows=1,Margin=M(0,18,0,1)};
        void Highlight(string name,string caption,string value,int n,string? second=null){
            var line=H(RecIcon(name,28));
            if(second!=null){line.Children.Add(RecIcon(second,28));name+=" + "+second;}
            line.Children.Add(T(value,18,RecInk,true,M(8)));
            var group=V(T(caption,12,Mint),Gap(3),line,WrapText(name+"  ·  "+n+" 局",11,RecGray));
            group.MaxWidth=196;group.HorizontalAlignment=HorizontalAlignment.Center;
            bottom.Children.Add(group);
        }
        if(recFirst!=null&&selected.Length>0){
            string Rate(Func<Run,bool> accepts)=>((double)selected.Count(accepts)/selected.Length).ToString("0.#%");
            if(recSecond!=null)Highlight(recFirst,"组合同时持有率",Rate(r=>Has(r,recFirst)&&Has(r,recSecond)),selected.Length,recSecond);
            if(recShowSingle)Highlight(recFirst,"收藏品持有率",Rate(r=>Has(r,recFirst)),selected.Length);
        }
        if(recShowPart&&recPart!=null&&parts.Length>0)Highlight(recPart,"平均持有件数",parts.Average(r=>RecHeld(r).Count(g=>g.type==Catalog.Secondary&&g.name==recPart)).ToString("0.##"),parts.Length);
        if(bottom.Children.Count>0)card.Children.Add(bottom);
        card.Children.Add(WrapText("按各局最后一次记录的持有情况统计。未记录该类物品的局次不计入该项。",11,RecGray,M(0,15)));
        var box=Boxed(card,StyleKit.Panel,0,21);
        box.Background=new LinearGradientBrush(C("#203741").Color,C("#141D25").Color,30);
        box.BorderThickness=M(3);box.BorderBrush=C(Mint);
        TextElement.SetFontFamily(box,FontFamily);
        return box;
    }
    void RecExport(List<Run> rows){
        var dialog=new SaveFileDialog{Title="保存个人统计卡",FileName="小刻的肉鸽便当-对局统计-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),Filter="PNG 图片|*.png",DefaultExt=".png",OverwritePrompt=true};
        if(dialog.ShowDialog(this)!=true)return;
        try{
            var render=RecPoster(rows);
            render.Measure(new Size(700,double.PositiveInfinity));double height=Math.Ceiling(render.DesiredSize.Height);
            render.Arrange(new Rect(0,0,700,height));render.UpdateLayout();
            var bmp=new RenderTargetBitmap(1400,(int)height*2,192,192,PixelFormats.Pbgra32);
            bmp.Render(render);LocalVision.Save(bmp,dialog.FileName);
            Say("统计卡已保存到 "+dialog.FileName);
        }catch(Exception e){Say("保存统计卡失败。"+e.Message);}
    }
    UIElement RecStatistics(List<Run> source){
        var rows=source.Take(recRange).ToList();
        var labels=rows.SelectMany(r=>r.Bag).Where(g=>g.type=="收藏品").Select(g=>g.name).Distinct().ToArray();
        var parts=rows.SelectMany(r=>r.Bag).Where(g=>g.type==Catalog.Secondary).Select(g=>g.name).Distinct().ToArray();
        if(recFirst==null||!labels.Contains(recFirst))recFirst=labels.FirstOrDefault();
        if(recSecond==null||recSecond==recFirst||!labels.Contains(recSecond))recSecond=null;
        if(recPart==null||!parts.Contains(recPart))recPart=parts.FirstOrDefault();
        var back=RecButton("‹   个人数据",()=>{recStats=false;recStatsOffset=0;Nav(4);});
        var export=RecButton("导出 PNG",()=>RecExport(rows),true);
        var head=Pair(H(back,T("对局统计",20,RecInk,true,M(14))),export);
        var scope=H(T("最近",13,RecGray,false,M(0,0,8)));
        foreach(int n in new[]{5,10,20,50,100})scope.Children.Add(MarginOf(RecButton(n+" 局",()=>{recRange=n;Nav(4);},recRange==n,28),M(0,0,5)));
        var metricsBody=V();
        var scroll=Scroll(MarginOf(metricsBody,M(0,0,7)));
        scroll.Loaded+=(_,_)=>scroll.ScrollToVerticalOffset(recStatsOffset);
        void RefreshCard(){recStatsOffset=scroll.VerticalOffset;Nav(4);}
        var metrics=new WrapPanel();
        for(int i=0;i<4;i++){
            int idx=i;
            metrics.Children.Add(MarginOf(RecButton(RecTitles[i],()=>{
                if(!recHidden.Remove(idx)){if(recHidden.Count>=3){Say("请保留至少一个统计指标。");return;}recHidden.Add(idx);}
                RefreshCard();
            },!recHidden.Contains(i),28),M(0,0,6,6)));
        }
        var controls=new WrapPanel();
        void Choose(string title,string? chosen,string[] values,bool active,Action<bool> toggle,Action<string> set){
            if(values.Length==0)return;
            var check=new CheckBox{Content=title,IsChecked=active,Foreground=C(RecGray),FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,Margin=M(0,0,0,6)};
            check.Click+=(_,_)=>{toggle(check.IsChecked==true);RefreshCard();};
            var field=Pick(chosen??"选择第二件收藏品",values,i=>{set(values[i]);RefreshCard();},185);
            controls.Children.Add(MarginOf(V(check,field),M(0,0,12,9)));
        }
        Choose("收藏品持有率",recFirst,labels,recShowSingle,on=>recShowSingle=on,s=>recFirst=s);
        var others=labels.Where(s=>s!=recFirst).ToArray();
        Choose("两件组合同时持有率",recSecond,others,recSecond!=null,on=>recSecond=on?others[0]:null,s=>recSecond=s);
        Choose("指定"+Catalog.Secondary+"平均持有件数",recPart,parts,recShowPart,on=>recShowPart=on,s=>recPart=s);
        metricsBody.Children.Add(V(scope,Gap(12),RecPoster(rows),Gap(14),metrics,Gap(5),controls));
        metricsBody.Children.Add(WrapText("分数只计算已计分的局次。物品按记录过对应类别的局次计算。导出只包含上方深色卡片。",12,RecGray));
        return Area(MarginOf(head,M(0,0,7,12)),scroll);
    }
}
