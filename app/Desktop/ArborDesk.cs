using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    ArborEdit? arbor;
    ArborPlace arborManual=new(9,17,16,"拾遗");
    string arborMessage="";
    bool arborAdd,arborAlbum;
    ArborPicture? arborPhoto;
    long arborToken;
    void ResetArbor(){
        arbor=null;arborManual=new(9,17,16,"拾遗");arborMessage="";
        arborAdd=arborAlbum=false;arborPhoto=null;arborToken++;
    }
    bool ArborOwn(ArborEdit edit)=>!closed&&Catalog.Sui&&arbor==edit&&ReferenceEquals(run,edit.Owner);
    bool ArborLeave(){
        if(arbor is not {Dirty:true})return true;
        return Ask("这页有未保存的内容","放弃这页的修改并继续吗？取消后可先点「保存手记」。");
    }
    void ArborGo(bool game){
        arborToken++;arborAdd=arborAlbum=false;arborMessage="";arborPhoto=null;
        GardenGo(game,6);
    }
    void ArborOpen(bool game,ArborPlace place,ArborPage? chosen=null,bool next=false){
        if(!Catalog.Sui||!place.Valid)return;
        var old=chosen??ArborPage.Latest(run,place);
        if(ArborPage.Conflict(run,place)){Say("同一格已有其他类型的手记。请在「树洞手记」核对原记录。");return;}
        if(chosen!=null&&!ArborPage.Of(run).Any(p=>ReferenceEquals(p,chosen)&&p.Place==place))return;
        if(next&&(old==null||!place.Shop||run.Done||old.Round>=120))return;
        if(run.Done&&old==null){Say("已结算，只能查看已有手记。");return;}
        if(!next&&arbor is {} edit&&ArborOwn(edit)&&edit.Place==place&&ReferenceEquals(edit.Original,old)){
            ArborGo(game);return;
        }
        if(!ArborLeave())return;
        arbor=new(run,place,old,next);
        ArborGo(game);
    }
    FrameworkElement ArborLink(Board b,int i,bool game){
        var place=ArborPlace.Locate(b,i);
        if(place==null)return WrapText("格位不稳，请在树洞手记里手选位置。",12,Amber,M(0,5));
        var note=ArborPage.Latest(run,place);
        var go=Pill(note==null?"写这格的手记":"查看和编辑",()=>{
            if(gardenNode!=i||!ReferenceEquals(b,GardenBoard())||ArborPlace.Locate(b,i)!=place){
                Say("地图已更新，请重新点选格子。");return;
            }
            ArborOpen(game,place);
        },true,true,30,9);
        go.Name="ArborLink";
        var block=V(Pair(T("树洞手记  ·  "+ArborPlace.At(place.Cell),14,Skin.Accent,true),go));
        if(note!=null)block.Children.Add(WrapText((place.Shop?note.Caption+"   ":"")+note.Text,13,Skin.Light,M(0,6)));
        else if(place.Shop)block.Children.Add(WrapText("进店后读货架，记录刷新费和已购格。",12,Sub,M(0,5)));
        if(ArborPage.Legacy(run,place) is {Length:>0} legacy)
            block.Children.Add(WrapText("旧手记未记起点，先核对   "+legacy,12,Amber,M(0,6)));
        return MarginOf(GardenFrame(block,9,Skin.Tile),M(0,7));
    }
    // Keep the ordinary undo stack but avoid trading, route and inventory side effects.
    void ArborCommit(Action<Run> update){
        if(run.Done||!Catalog.Sui)throw new InvalidOperationException();
        string before=JsonSerializer.Serialize(run);
        var prior=run.Garden;
        var list=prior?.Arbor;
        try{
            if(list!=null)prior!.Arbor=new(list);
            update(run);
            db.Save();
        }catch{
            run.Garden=prior;
            if(prior!=null)prior.Arbor=list;
            throw;
        }
        undo.AddFirst(before);
        while(undo.Count>35)undo.RemoveLast();
    }
    void ArborStore(bool game,ArborEdit e){
        if(!ArborOwn(e)||run.Done)return;
        if(e.Proposal!=null&&!e.Dirty&&e.Original!=null){
            e.Status="表内还没有改动。先核对预览并补空，或手动填写。";GardenDraw(game);return;
        }
        e.Status=e.Build(out var page);
        if(page==null){GardenDraw(game);return;}
        if(!ArborPage.Accepts(run,e.Original,page)){
            e.Status="记录已变化或本局记录过多，请重新选格核对。";GardenDraw(game);return;
        }
        try{
            var after=new ArborEdit(run,e.Place,page){
                Status=e.Proposal!=null?"已保存表内手记。未填入的预览内容不入账。":"已保存到本局   ·   "+page.Place.Target,Preview=e.Preview,WasStored=e.WasStored};
            ArborCommit(r=>ArborPage.Store(r,e.Original,page));
            arbor=after;arborToken++;
            GardenDraw(game);
            Say(after.Status);
        }catch(Exception ex)when(ex is not OutOfMemoryException){
            if(ReferenceEquals(e.Owner,run)){arbor=e;e.Status="保存未完成，请核对后重试。";}
            else ResetArbor();
            Say("未确认保存。请重开树洞手记核对。");GardenDraw(game);
        }
    }
    void ArborRemove(bool game,ArborEdit e,bool confirmed=false){
        if(!ArborOwn(e)||run.Done||e.Original is not {} item||
           !ArborPage.Of(run).Any(x=>ReferenceEquals(item,x)))return;
        if(!(testing&&confirmed)&&!Ask("删除这份手记","只删除 "+item.Place.Label+" 的这份记录，其他货架和相册保留。"))return;
        if(!ArborOwn(e)||run.Done||!ArborPage.Of(run).Any(x=>ReferenceEquals(item,x)))return;
        try{
            ArborCommit(r=>GardenData.Info(r).Arbor!.Remove(item));
            arbor=null;arborToken++;arborMessage="已删除这份记录。可用「撤销」找回。";
        }catch(Exception ex)when(ex is not OutOfMemoryException){e.Status="删除失败，原记录保留。";}
        GardenDraw(game);
    }
    UIElement ArborDesk(bool game){
        if(arbor!=null&&!ArborOwn(arbor))ResetArbor();
        var pages=ArborPage.Of(run).OrderByDescending(x=>x.Saved).ToArray();
        var list=V();
        var add=Pill("按格添加",()=>{
            if(!ArborLeave())return;
            arbor=null;arborToken++;arborAdd=true;arborAlbum=false;arborMessage="";GardenDraw(game);
        },true,true,30,9);add.Name="ArborAdd";add.IsEnabled=!run.Done;
        var albums=Pill(arborAlbum?"返回手记":"本局相册",()=>{
            arborToken++;arborAlbum=!arborAlbum;arborAdd=false;arborPhoto=null;arborMessage="";GardenDraw(game);
        },arborAlbum,true,30,9);albums.Name="ArborAlbums";
        var top=V(Pair(GardenTitle("本局","NOTES"),T(pages.Length+" 份",13,Sub)),
            MarginOf(H(add,MarginOf(albums,M(6))),M(0,9)),Rule(9));
        if(pages.Length==0)list.Children.Add(WrapText("在路线图点已揭晓的拾遗、易与或祸乱。\n\n地图不在眼前，也能按格添加。",13,Sub));
        foreach(var entry in pages){
            var here=!arborAlbum&&!arborAdd&&arbor?.Original==entry;
            string title=entry.Place.Label;
            var btn=Pill(title,()=>ArborOpen(game,entry.Place,entry),here,true,31,8);
            btn.Name="TreeNote"+entry.Place.Area+"G"+entry.Place.Origin+"P"+entry.Place.Cell+"R"+entry.Round;
            btn.ToolTip=entry.Place.Target+"   "+entry.Saved.ToString("MM-dd HH:mm");
            btn.HorizontalAlignment=HorizontalAlignment.Stretch;
            var sub=entry.Place.Shop?"第 "+entry.Round+" 页  ·  "+(entry.Fee.HasValue?$"刷新 {entry.Fee} 票":"刷新费待核"):
                entry.Saved.ToString("HH:mm");
            list.Children.Add(V(btn,WrapText("起点 "+ArborPlace.At(entry.Place.Origin)+"    "+sub,12,here?Skin.Accent:Sub,M(4,4,0,11))));
        }
        var old=run.Garden?.Notes?.Where(q=>q.Key.EndsWith(" 易与",StringComparison.Ordinal)).ToList();
        if(old is {Count:>0}){
            list.Children.Add(T("旧手记  ·  起点待核",13,Amber,true,M(0,8)));
            foreach(var v in old)list.Children.Add(WrapText(v.Key+"  "+v.Value,12,Sub,M(0,6)));
        }
        var left=GardenFrame(Area(top,Scroll(list)),12);
        UIElement body;
        if(arborAlbum)body=ArborGallery(run,game,false);
        else if(arborAdd)body=ArborChoose(game);
        else if(arbor is {} e)body=ArborForm(e,game);
        else{
            var choices=V(GardenTitle("树洞手记","FIELD NOTES"),Gap(9));
            if(arborMessage!="")choices.Children.Add(WrapText(arborMessage,14,Skin.Accent,M(0,4,0,9)));
            choices.Children.Add(WrapText("本局按境、起点和格位记录。先选一个格子。",15,Skin.Light));
            var board=GardenBoard();int known=0;
            if(board?.floor is 9 or 10){
                var group=new WrapPanel();
                for(int i=0;i<board.nodes.Count;i++)if(ArborPlace.Locate(board,i) is {} at){
                    known++;
                    int index=i;
                    var pick=Pill(ArborPlace.At(at.Cell)+"   "+at.Kind,()=>{
                        if(ReferenceEquals(board,GardenBoard())&&ArborPlace.Locate(board,index)==at)ArborOpen(game,at);
                        else{arborMessage="地图刚刚更新，请重新点选。";GardenDraw(game);}
                    },false,true,32,12);pick.Name="KnownCell"+at.Cell;
                    group.Children.Add(MarginOf(pick,M(0,0,7,7)));
                }
                if(known>0){
                    choices.Children.Add(Rule());
                    choices.Children.Add(T("上次地图   /   "+GardenData.Area(board.floor)+"    起点 "+GardenData.Pos(board.nodes[board.Garden!.Origin]),13,Skin.Accent,true,M(0,0,0,8)));
                    choices.Children.Add(group);
                }
            }
            if(known==0)choices.Children.Add(WrapText("暂时没有可选的树洞格。点左栏「按格添加」，也可以返回路线读图。",14,Sub,M(0,8)));
            choices.Children.Add(Rule());
            choices.Children.Add(WrapText("拾遗    记下选项和收获。\n易与    先标明本店位置，再读商品。刷新后另开一页。\n祸乱    记下关名、敌人或下次要带的干员。",14,Skin.Light));
            choices.Children.Add(WrapText("只在本机保存。未读清的可留空。手记不会改变本局资源。",12,Sub,M(0,12)));
            body=Scroll(choices);
        }
        return GardenSplit(GardenFrame(body,14),left,246,true);
    }
    UIElement ArborChoose(bool game){
        var x=arborManual;
        var areas=new[]{ "是非境 · 起点 D3","今昔境 · 起点 B3","今昔境 · 起点 D3","今昔境 · 起点 F3" };
        void Set(ArborPlace p){arborManual=p;arborMessage="";GardenDraw(game);}
        var zone=Pick(areas[x.Area==9?0:1+(x.Origin-15)/2],areas,i=>Set(x with{Area=i==0?9:10,Origin=i==0?17:13+2*i}),188);
        var type=Pick(x.Kind,ArborPlace.Types,i=>Set(x with{Kind=ArborPlace.Types[i]}),108);
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Rows=5,Columns=7,MaxWidth=570,HorizontalAlignment=HorizontalAlignment.Left};
        for(int i=0;i<35;i++){
            int pos=i;
            var btn=Pill(i==x.Origin?"起点":ArborPlace.At(i),()=>Set(x with{Cell=pos}),i==x.Cell,true,32,9);
            btn.IsEnabled=i!=x.Origin;btn.Width=63;btn.Name="TreePos"+i;
            grid.Children.Add(MarginOf(btn,M(0,0,4,4)));
        }
        var action=Pill("打开这格",()=>ArborOpen(game,x),true,true,34,15);
        action.IsEnabled=x.Valid&&!ArborPage.Conflict(run,x);action.Name="TreeChoose";
        return Scroll(V(GardenTitle("按格添加","LOCATION"),Gap(10),H(zone,MarginOf(type,M(9))),
            WrapText("对照完整地图。列从左往右数，行从上往下数，先确认起点。",13,Sub,M(0,11,0,9)),
            grid,WrapText(action.IsEnabled?x.Target:x.Valid?"这格已有不同类型的手记，先核对左栏。":"起点不能记作其他节点。",14,action.IsEnabled?Skin.Accent:Amber,M(0,6)),
            MarginOf(action,M(0,9)),WrapText("这里只选记录位置，不会改变游戏或地图。",12,Sub,M(0,9))));
    }
}
