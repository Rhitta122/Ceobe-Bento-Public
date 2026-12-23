// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using Bento.Strategy;
namespace Bento.Kitchen;

internal sealed partial class TrayState
{
    internal string Key="",Who="",Query="",Feedback="";
    internal int Page,Filter;
    internal string[] Seen=Array.Empty<string>();
    internal List<TeamRelics.Offer> Selection=new();
    internal void Reset(string key="",string name="",int page=0){Key=key;Who=name;Page=page;Filter=0;Query="";Feedback="";NewVisit();Seen=Array.Empty<string>();}
    internal void Preview(Benefit item){Key=item.Id;Page=0;Filter=0;Query="";Feedback="";}
}
internal sealed record TrayStyle(Brush Card,Brush Tile,Brush Text,Brush Low,Brush Ink,Brush Hot,Brush Danger,
    Func<string,Action,bool,Button> Button,Func<string,string,TextBox> Input);
internal sealed partial class RelicWorkspace
{
    readonly RelicShelf data;
    readonly TrayState state;
    readonly TrayStyle s;
    readonly Growth[] growth;
    readonly Action<Benefit,bool,int?> store;
    readonly Action<Action<Locker>> save;
    readonly bool locked,combatLocked;
    readonly MarketMargin.Facts? purchase;
    readonly long visitRevision;
    readonly Action? leaveShop;
    readonly Action<Benefit,string[]>? designate;
    readonly Border left=new(),right=new(),bar=new();
    readonly TextBlock hint;
    readonly StackPanel rows=new();
    readonly ScrollViewer rail=new();
    readonly List<Benefit> observed=new();
    readonly string chapter;
    Benefit? selected;
    // Resolving a cover is a preview choice for this sheet only. It never
    // confirms ownership or substitutes for a grade in the next observation.
    string inspected="";
    readonly Dictionary<string,Benefit[]> families=new(StringComparer.Ordinal);
    int ObservedCount=>observed.Count-families.Values.Sum(g=>g.Length-1);
    Benefit[] Pending(Benefit? item)=>item!=null&&item.Id!=inspected&&observed.Contains(item)&&
        families.TryGetValue(RelicNames.Series(item.Name),out var members)?members:Array.Empty<Benefit>();
    bool actorList=>state.Page is 2 or 3;
    int limit=32;
    internal FrameworkElement Root {get;}
    Button Key(string label,Action go,bool on=false,string? id=null)
    {
        var b=s.Button(label,()=>{try{go();}catch(ArgumentException ex){Message(ex.Message,true);}},on);
        b.Margin=new(0,0,6,5);b.MinHeight=31;
        AutomationProperties.SetName(b,"藏品 · "+(id??label));b.Uid="藏品 · "+(id??label);
        return b;
    }
    TextBox Input(string value,string prompt,int n=36)
    {
        var box=s.Input(value,prompt);box.MaxLength=n;box.ToolTip=prompt;
        AutomationProperties.SetName(box,"藏品 · "+prompt);box.Uid="藏品 · "+prompt;
        return box;
    }
    TextBlock Text(string value,double size=13,Brush? color=null,bool strong=false,double top=0)
        =>new(){Text=value,FontSize=size,Foreground=color??s.Text,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap,Margin=new(0,top,0,5),LineHeight=Math.Ceiling(size*1.5)};
    static StackPanel Stack(params UIElement[] a){var p=new StackPanel();foreach(var e in a)p.Children.Add(e);return p;}
    static WrapPanel Wrap(params UIElement[] a){var p=new WrapPanel();foreach(var e in a)p.Children.Add(e);return p;}
    static Grid Pair(UIElement a,UIElement b,double l=1,double r=1)
    {
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new(){Width=new(l,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=new(10)});
        grid.ColumnDefinitions.Add(new(){Width=new(r,GridUnitType.Star)});
        Grid.SetColumn(b,2);grid.Children.Add(a);grid.Children.Add(b);
        return grid;
    }
    static DockPanel Split(UIElement top,UIElement body)
    {
        var p=new DockPanel();DockPanel.SetDock(top,Dock.Top);p.Children.Add(top);p.Children.Add(body);return p;
    }
    static ScrollViewer Scroll(UIElement a)=>new(){Content=a,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,PanningMode=PanningMode.VerticalOnly};
    static Border Box(UIElement v,Brush color,double pad=12)=>new(){Child=v,Background=color,Padding=new(pad),Margin=new(0,0,4,8)};
    Border Card(UIElement v,Brush color){
        var b=Box(v,s.Tile);b.BorderBrush=color;b.BorderThickness=new(3,0,0,0);return b;
    }
    void Message(string txt,bool error=false)
    {
        hint.Text=txt;hint.Foreground=error?s.Danger:s.Hot;
        hint.Visibility=txt==""?Visibility.Collapsed:Visibility.Visible;
    }
    internal RelicWorkspace(RelicShelf shelf,TrayState session,TrayStyle style,Growth[] persons,
        Action<Benefit,bool,int?> change,Action<Action<Locker>> settings,bool readOnly=false,Action<Benefit,string[]>? assign=null,Action? leaveShop=null,RelicOutlook? plan=null,bool combatLocked=false,MarketMargin.Facts? purchase=null)
    {
        this.leaveShop=leaveShop;this.combatLocked=combatLocked;this.purchase=purchase;
        forecast=trip=plan??RelicOutlook.Empty(shelf.Scene.Theme);
        data=shelf;state=session;visitRevision=state.Revision;s=style;growth=persons;store=change;save=settings;locked=readOnly;designate=assign;
        chapter=TopicInput.Chapters[data.Scene.Theme];
        observed.AddRange(state.Seen.Select(data.Item).OfType<Benefit>().GroupBy(x=>x.Id).Select(g=>g.First()));
        foreach(var g in observed.GroupBy(b=>RelicNames.Series(b.Name)).Where(g=>g.Count()>1&&g.Any(b=>RelicNames.Fold(b.Name)==g.Key)))
            families.Add(g.Key,g.OrderBy(b=>b.Name.Length).ThenBy(b=>b.Id,StringComparer.Ordinal).ToArray());
        state.Selection.RemoveAll(x=>x.Candidate.Item.Theme!=data.Scene.Theme||data.Item(x.Candidate.Item.Id)==null);
        selected=state.Page==3&&state.Key==""?null:data.Item(state.Key)??observed.FirstOrDefault()??data.Held.FirstOrDefault()?.Item??data.Catalog.FirstOrDefault(x=>x.Name=="铁卫-整固")??data.Catalog.FirstOrDefault();
        state.Key=selected?.Id??"";
        if(state.Who.Length==0)state.Who=data.Roster.FirstOrDefault(x=>x.Lineup&&!x.Away)?.Name??data.Roster.FirstOrDefault()?.Name??"";
        hint=Text("",13,s.Hot,true);Message(state.Feedback);state.Feedback="";
        left.Background=right.Background=s.Card;left.Padding=new(11,10,5,6);right.Padding=new(15,12,9,6);
        rail.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;rail.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        rail.PanningMode=PanningMode.VerticalOnly;rail.Content=rows;
        var nav=Box(Stack(bar,hint),s.Card,6);nav.Margin=new(0,0,0,5);nav.Padding=new(8,5,8,0);
        Root=Split(nav,Pair(left,right,29,71));Draw();
    }
    void Go(int page,string name="",string id="")
    {
        if(actorList!=(page is 2 or 3)){state.Query="";state.Filter=0;}
        if(name!="")state.Who=name;
        if(id!=""&&data.Item(id) is {} item){state.Key=item.Id;selected=item;}
        if(state.Page==1&&page!=1){hopeGap=null;previewRows=null;}
        showLadder=false;state.Page=page;limit=32;Message("");Draw();rail.ScrollToTop();
    }
    void Draw()
    {
        var nav=Wrap();
        string[] titles={"谁能用","掉落与商店","干员反查","伤害与生存"};
        for(int i=0;i<titles.Length;i++){
            int slot=i;
            nav.Children.Add(Key(titles[i]+(i==1&&state.Selection.Count>0?"  "+state.Selection.Count:""),()=>Go(slot),slot==state.Page,titles[i]));
        }
        int active=data.Roster.Count(x=>x.Lineup&&!x.Away);
        var total=Text(chapter+"   /   已招 "+data.Roster.Length+"   编队 "+active+"   持有 "+data.Held.Length+
            (data.Missing.Length>0?"   未匹配 "+data.Missing.Length:""),12,data.Missing.Length>0?s.Hot:s.Low,true,6);
        total.TextAlignment=TextAlignment.Right;
        bar.Child=Pair(nav,total,63,37);
        var filter=Wrap();
        string[] labels=actorList?new[]{"全部","已招","主力"}:new[]{"全部","已持有","画面 "+ObservedCount};
        for(int i=0;i<labels.Length;i++){
            int index=i;
            filter.Children.Add(Key(labels[i],()=>{state.Filter=index;state.Query="";limit=32;Draw();rail.ScrollToTop();},i==state.Filter,"筛选"+i));
        }
        var search=Input(state.Query,actorList?"按干员或职业查找":"按名称、职业或效果查找",60);
        search.Margin=new(0,0,7,7);search.TextChanged+=(_,_)=>{state.Query=search.Text;limit=32;Fill();rail.ScrollToTop();};
        string label=actorList?"干员与职业":"搜藏品、职业或效果";
        var title=Text(label+"   /   "+(actorList?data.All.Length:data.Catalog.Length),13,s.Ink,true);
        var top=Stack(title,search,filter);
        var old=left.Child as DockPanel;
        if(old!=null)old.Children.Remove(rail);
        left.Child=Split(top,rail);Fill();Details();
    }
    string Place(NameTag r)=>r.Away?"暂离":r.Lineup?data.Cache.Main.Contains(r.Name)?"主力":"出战":
        data.Scene.Team==null?"已招待定":"替补";
    void Fill()
    {
        rows.Children.Clear();var q=state.Query.Trim();
        bool Has(string value)=>q.Length==0||value.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
        int count=0;
        void Option(string a,string b,bool active,Action press,string id, Benefit? icon=null)
        {
            if(++count>limit)return;
            var btn=Key(a,press,active,id);
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;btn.Height=double.NaN;
            btn.Padding=new(10,5,9,5);
            var line=Text(a,14,btn.Foreground,true);line.Margin=new(0);var tail=Text(b,11.5,active?btn.Foreground:s.Low);tail.Margin=new(0);
            var copy=Stack(line,tail);
            btn.Content=actorList?Tide.PickArt.With(Tide.PickArt.Face(a,34),copy,8):
                icon!=null?Tide.PickArt.With(Tide.PickArt.Relic(icon,34),copy,8):copy;
            rows.Children.Add(btn);
        }
        if(actorList){
            var known=data.Roster.ToDictionary(z=>z.Name,StringComparer.OrdinalIgnoreCase);
            foreach(var p in data.All.OrderByDescending(x=>known.ContainsKey(x.Name)).ThenByDescending(x=>data.Cache.Main.Contains(x.Name)).ThenByDescending(x=>x.Stars)){
                var picked=known.TryGetValue(p.Name,out var tag);
                if(state.Filter==1&&!picked||state.Filter==2&&(!picked||!data.Cache.Main.Contains(p.Name))||!Has(p.Name+" "+p.RoleName))continue;
                Option(p.Name,p.RoleName+"   "+(picked?Place(tag!):"可试算"),p.Name==state.Who,
                    ()=>{state.Who=p.Name;Message("");Fill();Details();},"干员 "+p.Name);
            }
        }
        else{
            IEnumerable<Benefit> values=state.Filter==1?data.Held.Select(z=>z.Item):
                state.Filter==2?observed:data.Catalog.OrderByDescending(x=>x.Name==q).ThenByDescending(x=>observed.Contains(x))
                  .ThenByDescending(data.Has).ThenByDescending(x=>x.Id==state.Key&&q=="");
            var seenFamilies=new HashSet<string>(StringComparer.Ordinal);
            foreach(var b in values){
                if(!Has(b.Name+" "+b.Text+" "+b.Id))continue;
                string group=RelicNames.Series(b.Name);
                if(state.Filter!=1&&observed.Contains(b)&&families.TryGetValue(group,out var grades)){
                    if(!seenFamilies.Add(group))continue;
                    bool here=grades.Any(x=>x.Id==state.Key);
                    Option(group+" 系列",here&&inspected==state.Key?"预览 "+selected!.Name:"画面候选  ·  请选择品级",here,()=>{
                        showLadder=false;inspected="";state.Key=b.Id;selected=b;Message("");Fill();Details();
                    },"系列 "+grades[0].Id);
                    continue;
                }
                var tags=(data.Has(b)?"已持有  ":"")+(observed.Contains(b)?"画面候选  ":"")+b.Scope;
                Option(b.Name,tags,b.Id==state.Key,()=>{
                    showLadder=false;inspected=b.Id;state.Key=b.Id;selected=b;Message("");Fill();Details();
                },"条目 "+b.Id,b);
            }
        }
        if(count==0)rows.Children.Add(Text(!actorList&&state.Filter==2?"暂未读到明确名称，可在「全部」手选。":
            "未匹配。可切回全部，或检查本地资料。",13,s.Low));
        if(count>limit)rows.Children.Add(Key("继续查看   "+limit+" / "+count,()=>{limit+=32;Fill();}));
    }
    void Details()
    {
        var choices=Pending(selected);
        if(state.Page!=2&&choices.Length>1){
            var question=Stack(Text(RelicNames.Series(choices[0].Name)+" 系列",22,s.Text,true),
                Text("品级待核",14,s.Hot,true,8),
                Text("请对照游戏里的完整名称选择品级。点选只预览效果，背包和余额保持不变。",14,s.Low,false,8));
            var grades=Wrap();
            foreach(var entry in choices){
                string caption=RelicNames.Fold(entry.Name)==RelicNames.Series(entry.Name)?entry.Name+"（无后缀）":entry.Name;
                grades.Children.Add(Key(caption,()=>{
                    selected=entry;state.Key=entry.Id;inspected=entry.Id;Message("只预览本次所选品级，未自动记入背包。");
                    Fill();Details();
                },false,"核对品级 "+entry.Id));
            }
            grades.Margin=new(0,16,0,5);question.Children.Add(grades);
            question.Children.Add(Text("看不清后缀时可先保留候选，等完整文字出现再确认。",12,s.Low));
            right.Child=Scroll(question);return;
        }
        UIElement result=state.Page switch{
            1=>Market(),2=>Inverse(),3=>Calculator(),_=>Forward()
        };
        right.Child=Scroll(result);
    }
}
