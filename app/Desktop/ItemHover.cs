namespace Tide;

public sealed partial class Shell{
    bool lastFrameIsGame;
    string dwell="";
    Point dwellOrigin;
    long dwellStart;
    bool dismissed;
    void ResetItem(){
        dwell="";dismissed=false;dwellStart=0;detailLayer?.Children.Clear();
    }
    // Prefer explicit label evidence. A second, independent frame is required for icons.
    void TrackItem(Reading? frame,double x,double y,long now,Canvas layer){
        Item? selected=null;bool fromIcon=false,unsure=false;
        if(frame is {Width:>0,Height:>0}&&frame.Goods.Length>0&&x>=0&&x<1600&&y>=0&&y<900){
            foreach(var b in frame.Words){
                double a=1600d/frame.Width,c=900d/frame.Height;
                if(x<b.x*a-7||x>(b.x+b.w)*a+7||y<b.y*c-6||y>(b.y+b.h)*c+6)continue;
                var names=Bento.Strategy.RelicNames.Index(RelicBridge.Here,LunchCoach.Theme);
                var ids=Bento.Strategy.RelicNames.Read(names,b.text);
                unsure=ids.Length>1;
                selected=frame.Goods.FirstOrDefault(g=>ids.Contains(g.id)||g.name==b.text.Trim());
                if(selected!=null)break;
            }
        }
        if(selected==null&&frame?.Hovered is {} icon&&now-frame.IconTime is >=0 and <4200&&
            icon.Position.Near(new(x/1600,y/900))){
            unsure=GradeMap.Shared(icon.Id);
            selected=(unsure?Catalog.Items.AsEnumerable():frame.Goods).FirstOrDefault(g=>g.id==icon.Id);fromIcon=selected!=null;
        }
        if(selected==null){if(dwell!=""){ResetItem();layer.Children.Clear();}return;}
        var cursor=new Point(x,y);
        string tipKey=selected.id+selected.name+(unsure?"?":fromIcon?"*":"");
        if(dwell!=tipKey||(cursor-dwellOrigin).Length>30){
            layer.Children.Clear();dwell=tipKey;dwellStart=now;dwellOrigin=cursor;dismissed=false;return;
        }
        if(now-dwellStart<850||dismissed||layer.Children.Count>0)return;
        var close=V2.Flat(I("\uE8BB",12,V2.Snow),()=>{layer.Children.Clear();dismissed=true;},"关闭");
        var art=V2.Picture(selected.id,selected.name,60);art.ToolTip=null;
        var details=V(T(unsure?Bento.Strategy.RelicNames.Series(selected.name)+" 系列":selected.name,16,V2.Leaf,true),Gap(5),T(unsure?"品级待核，未代选":$"{selected.type}   {selected.rarity}    ·    本局记录 {run.Bag.Count(g=>!g.used&&g.name==selected.name)} 件",12,V2.Gray));
        var head=Pair(StyleKit.Left(MarginOf(art,M(0,0,10)),details),close);
        var panel=V(head,Gap(8),WrapText(unsure?"同系列有多个等级，请在背包核对完整名称和后缀。":selected.desc,14,V2.Snow));
        if(!unsure&&RelicBridge.Match(selected.id,selected.name) is {} info)panel.Children.Add(WrapText(RelicGlimpse(info),13,V2.Leaf,M(0,7)));
        panel.Children.Add(T((fromIcon?"图标试识":"名称识别")+"  ·  未自动添加    /    参谋 → 藏品",11,V2.Gray,false,M(0,8)));
        var card=Boxed(panel,PopupBg,11,15,null,"#516168");
        card.Width=330;card.Effect=V2.Shade();FloatAt(layer,card,cursor,1600,895);
    }
}
