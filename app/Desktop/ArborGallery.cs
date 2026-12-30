using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    long arborHistory;
    static string ArborSummary(ArborPage item){
        var pieces=item.Slots.Select((x,i)=>x is null?"":$"{i+1}  {x.Name}   {(x.Price==null?"价待核":x.Price+" 生命")}  {ArborSlot.Status[x.State]}").Where(x=>x.Length>0);
        return string.Join("\n",new[]{item.Place.Shop?item.Caption:"",item.Text,string.Join("       ",pieces)}.Where(x=>x.Length>0));
    }
    void ArborArchive(StackPanel host,Run selected){
        var records=ArborPage.Of(selected).OrderByDescending(x=>x.Saved).ToArray();
        var gallery=arborHistory==selected.Id;
        int count;
        try{count=db.Pictures(selected.Id).Count;}
        catch(Exception ex)when(ex is not OutOfMemoryException){count=-1;}
        if(records.Length==0&&count==0)return;
        var section=V(Rule(9));
        var action=Pill(gallery?"收起相册":$"本局相册  {count}",()=>{
            arborHistory=gallery?0:selected.Id;arborPhoto=null;arborMessage="";Nav(4);
        },gallery,true,30,9);
        action.Name="TreeReviewAlbum";action.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
        section.Children.Add(Pair(GardenTitle("树洞手记","NOTES"),action));
        if(count<0)section.Children.Add(WrapText("相册暂时无法打开。",13,Amber));
        if(count>0&&gallery)section.Children.Add(new Border{Height=388,Child=ArborGallery(selected,false,true)});
        foreach(var item in records){
            section.Children.Add(WrapText(item.Place.Target+"    "+item.Saved.ToString("MM-dd HH:mm"),14,Skin.Accent,M(0,8)));
            section.Children.Add(WrapText(ArborSummary(item),13,Skin.Light,M(0,4)));
        }
        section.Children.Add(Rule(9));host.Children.Add(section);
    }
    void ArborSaveImage(bool game,ArborEdit e){
        if(!ArborOwn(e)||run.Done||e.Preview is not {} shot||e.WasStored)return;
        try{
            if(db.Pictures(run.Id).Count>=40)e.Status="本局已存 40 张。先去本局相册删除不需要的图片。";
            else{
                db.SaveArborPicture(run,e.Place,e.Round,shot);
                e.WasStored=true;e.Status="已存入本局相册。文字和货架请另点「保存手记」。";
            }
        }catch(Exception ex)when(ex is not OutOfMemoryException){e.Status="留图未完成。请到本局相册核对。";}
        GardenDraw(game);
    }
    void ArborDeleteImage(Run owner,ArborPicture p,bool game,bool archive,bool confirmed=false){
        bool Ready()=>!closed&&Catalog.Sui&&owner.Id==p.RunId&&
            (archive?currentPage==4&&arborHistory==owner.Id&&(gardenHistory==owner.Id||gardenHistory==0&&owner.Id==run.Id):
             ReferenceEquals(run,owner)&&arborAlbum&&gardenTab==6);
        if(!Ready())return;
        if(!(testing&&confirmed)&&!Ask("删除这张本地图片",p.Place.Target+"\n删除后无法撤销，手记和其他图片保留。"))return;
        if(!Ready())return;
        try{
            arborMessage=db.RemoveArborPicture(p)?"图片已删除。":"图片已变化，请核对。";arborPhoto=null;
        }catch(Exception ex)when(ex is not OutOfMemoryException){arborMessage="删除未完成，请重新打开相册核对。";}
        if(archive)Nav(4);else GardenDraw(game);
    }
    UIElement ArborGallery(Run owner,bool game,bool archive){
        List<ArborPicture> items;
        try{items=db.Pictures(owner.Id);}
        catch(Exception ex)when(ex is not OutOfMemoryException){return WrapText("相册暂时无法打开。可先记录文字。",14,Amber);}
        var head=V(GardenTitle(archive?"留图回看":"本局相册","LOCAL"),
            WrapText("按留图时间排列。图片单独保存在本机，删除手记或撤销不影响图片。",12,Sub,M(0,7)));
        if(arborMessage!="")head.Children.Add(WrapText(arborMessage,13,Skin.Second,M(0,6)));
        if(items.Count==0)return V(head,Rule(12),WrapText("还没有留图。打开一个节点，预览后再选「存入本局相册」。",14,Skin.Light));
        int i=Math.Max(0,items.FindIndex(t=>t==arborPhoto));var selected=items[i];
        void Choose(int index){
            if(index<0||index>=items.Count)return;
            arborPhoto=items[index];arborMessage="";
            if(archive)Nav(4);else GardenDraw(game);
        }
        var prev=Pill("上一张",()=>Choose(i-1),false,true,30,8);prev.IsEnabled=i>0;prev.Name="ArborPrevious";
        var next=Pill("下一张",()=>Choose(i+1),false,true,30,8);next.IsEnabled=i+1<items.Count;next.Name="ArborNext";
        var delete=Pill("删除图片",()=>ArborDeleteImage(owner,selected,game,archive),false,true,30,8);delete.Name="TreeDeletePhoto";
        var target=selected.Place.Target+(selected.Place.Shop?$"    货架 {selected.Round}":"");
        head.Children.Add(MarginOf(Pair(WrapText(target,14,Skin.Accent),H(prev,T($" {i+1} / {items.Count}  ",13,Ink,true,M(0,5)),next,delete)),M(0,6,0,6)));
        BitmapSource? src=null;
        try{src=db.ReadArborPicture(selected);}catch(Exception ex)when(ex is not OutOfMemoryException){}
        UIElement pic=src==null?WrapText("未能打开这张图，其他记录仍可查看。",14,Amber):
            new Image{Source=src,Stretch=Stretch.Uniform,Name="TreePhoto"};
        return Area(head,pic,T(new DateTime(selected.Ticks).ToString("yyyy-MM-dd HH:mm:ss")+"    ·    仅本机",12,Sub,false,M(0,6)));
    }
}
