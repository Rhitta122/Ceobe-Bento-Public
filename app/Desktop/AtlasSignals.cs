namespace Tide;

public sealed partial class Shell
{
    // These percentages are only used for normalized Sarkaz model outputs.
    // Sami vote counts, Garden rule hints and Blackflow step distributions
    // have different denominators, so none of them use this widget.
    UIElement StoryForecastPanel(SarkazGuess guess,bool mask,bool compact=false){
        string color=mask?Amber:Skin.Accent;
        var group=V(Pair(T(mask?"缺图标参考":"随机刷新参考",14,color,true),
            T("N18",12,Skin.Ghost,true)),Gap(6));
        if(!compact)group.Children.Add(AtlasText(guess.Note+"    ·    "+guess.Groups+" 稿  "+guess.N+" 次",12,Skin.Dim));
        foreach(int k in guess.Rank.Take(compact||mask?2:3)){
            double w=Math.Clamp(guess.P[k],0,1);
            string title=SarkazData.Name(k);
            var meter=new Grid{Height=4,Margin=M(7,0,9,0),Background=C(Skin.Stroke),VerticalAlignment=VerticalAlignment.Center};
            meter.ColumnDefinitions.Add(new(){Width=new GridLength(w,GridUnitType.Star)});
            meter.ColumnDefinitions.Add(new(){Width=new GridLength(1-w,GridUnitType.Star)});
            meter.Children.Add(new Border{Background=C(color)});
            var name=T(title,13,Skin.Light,true);name.MinWidth=68;
            var pct=AtlasType(w.ToString("P0"),15,color);
            pct.MinWidth=44;pct.TextAlignment=TextAlignment.Right;
            group.Children.Add(MarginOf(Left(name,Pair(meter,pct)),M(0,5,0,4)));
        }
        group.Children.Add(Gap(5));
        group.Children.Add(AtlasText(mask?"遮住已知图标做的推测。先核实节点，再计算走法。":"仅供权衡是否刷新。实际结果揭晓后再改路线。",12,Skin.Dim));
        var card=Boxed(group,Skin.Canvas,0,10,M(0,5,0,4));
        card.Name=mask?"AtlasMaskHint":"AtlasRefreshHint";
        card.BorderThickness=M(2);card.BorderBrush=C(color);
        return card;
    }
    // Keep a structural rule, a forecast, and the cost to reveal separate.
    UIElement GardenNote(string tag,string text,bool forecast){
        var ink=forecast?Skin.Accent:Skin.Second;
        var body=AtlasText(text,13,Skin.Light,true);
        body.Name=forecast?"GardenOpeningGuess":"FieldBoundary";
        var heading=Pair(T(tag,12,ink,true),T(forecast?"N18   /   尚未揭晓":"是非境",12,Skin.Ghost,true));
        var layer=V(heading,Gap(4),body);
        if(forecast)layer.Children.Add(AtlasText("评分仅供排序，未明格暂不计收益。",12,Skin.Dim));
        var badge=new Border{BorderBrush=C(forecast?"#C28A5A":"#448E81"),BorderThickness=new Thickness(1),
            Child=GardenGlyph(forecast?"未明":"拾遗",17,ink),Width=26,Height=31,
            VerticalAlignment=VerticalAlignment.Top,Margin=M(0,2,9,0)};
        var card=Boxed(Left(badge,layer),Skin.Canvas,0,9,M(0,6,0,0));
        card.BorderBrush=C(ink);card.BorderThickness=M(2);
        return card;
    }
    UIElement StorySlip(Board b,SarkazMove f,int due){
        var n=b.nodes[f.Index];
        string location=(n.col+1)+" 列 "+(n.row+1)+" 行";
        string verb=f.Caption(b).Split(' ',2).Last().Replace("刷成"," → ");
        string heading=(f.Vertical?"纵向":"向前")+"    /    "+location+(f.Roll!=null?"    ·    建议刷新":"");
        var pay=f.Payment;
        var strip=V(AtlasHero(heading,verb,null,pay.Outlay>0?"本线出发至少 "+due+" 缕":"首步无需构想"));
        var entries=new List<string>();
        if(pay.Refresh>0)entries.Add("刷新 −"+pay.Refresh);
        if(pay.Toll>0)entries.Add("纵移 −"+pay.Toll);
        if(pay.Refund>0)entries.Add(pay.Source+" +"+pay.Refund);
        if(pay.Event>0)entries.Add("事件 −"+pay.Event);
        strip.Children.Add(Gap(7));
        if(entries.Count>0)strip.Children.Add(AtlasText(string.Join("    /    ",entries),13,Skin.Accent,true));
        strip.Children.Add(AtlasText("抵达   "+pay.Arrival.Label+(pay.Confusion?"  ·  "+(pay.Life.HasValue?"生命余 "+pay.Life:"扣 1 生命，最低留 1"):""),13,pay.Confusion?Amber:Skin.Light));
        if(pay.Refund>0)strip.Children.Add(AtlasText("收取后   "+pay.Collected.Label,13,Skin.Light));
        if(pay.Event>0)strip.Children.Add(AtlasText("事件后   "+pay.After.Label,13,Skin.Light));
        if(pay.After.Status=="阻滞")strip.Children.Add(AtlasText("下步前须减负。",13,Amber,true));
        strip.Children.Add(Gap(4));
        strip.Children.Add(AtlasText(f.Reason,12,Skin.Dim));
        return strip;
    }
}
