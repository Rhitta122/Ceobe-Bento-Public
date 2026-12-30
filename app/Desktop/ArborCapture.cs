using WL=Tide.WindowsList;
namespace Tide;

internal static class ArborPair
{
    // No cross-frame borrowing. A refresh may replace a product with the same name.
    internal static ArborReading? Agree(ArborReading? a,ArborReading? b){
        if(a?.Slots is not {Length:8}||b?.Slots is not {Length:8}||
            a.Fee!=null&&b.Fee!=null&&a.Fee!=b.Fee)return null;
        var shared=new ArborSlot?[8];
        for(int i=0;i<8;i++){
            var x=a.Slots[i];var y=b.Slots[i];
            if(x==null||y==null)continue;
            if(!x.Valid||!y.Valid||x.Name!=y.Name||x.Price!=null&&y.Price!=null&&x.Price!=y.Price||
               x.State==3||y.State==3||x.State!=0&&y.State!=0&&x.State!=y.State)return null;
            shared[i]=new(x.Name,x.Price==y.Price?x.Price:null,x.State==y.State?x.State:0);
        }
        return shared.Count(x=>x!=null)>=3?new(a.Fee==b.Fee?a.Fee:null,shared):null;
    }
    internal static async Task<ArborReading?> Inspect(BitmapSource a,BitmapSource b){
        if(a.PixelWidth!=b.PixelWidth||a.PixelHeight!=b.PixelHeight)return null;
        var one=await ArborReader.Inspect(a).ConfigureAwait(false);
        if(one==null)return null;
        var two=await ArborReader.Inspect(b).ConfigureAwait(false);
        return Agree(one,two);
    }
}

public sealed partial class Shell
{
    ArborEdit? arborCapturing;
    // The old window may have disappeared while an image or an OCR task is outstanding.
    // Keep the typed draft and the album. Only invalidate the transient picture and proposal.
    bool DetachArborWindow(){
        if(!Catalog.Sui||arbor is not {} e||
            e.Preview==null&&e.Proposal==null&&arborCapturing!=e)return false;
        ClearArborPreview();
        e.Status="游戏窗口已变更，旧预览已清除。手填内容保留，请重新读取。";
        return currentPage==0&&gardenTab==6&&!closed;
    }
    bool ArborActive(ArborEdit e,bool game){
        if(!ArborOwn(e)||run.Done||gardenTab!=6||arborAlbum||arborAdd||
            !(game?mode=="地图":currentPage==0))return false;
        var latest=ArborPage.Latest(run,e.Place);
        return e.Original!=null?ReferenceEquals(e.Original,latest):e.Round==(latest?.Round??0)+1;
    }
    void ClearArborPreview(){
        arborToken++;
        if(arbor is not {} e)return;
        e.Preview=null;e.Proposal=null;e.WasStored=false;e.Status="";
    }
    async Task ArborCapture(bool game,ArborEdit e,TextBlock notice){
        if(!ArborActive(e,game))return;
        if(busy){notice.Text="正在读取上一帧，稍后再试。";return;}
        ClearArborPreview();
        var t=target;
        if(testing||example||t==null||!WL.Alive(t)||!GameInput(t)||WL.IsIconic(t.Handle)){
            e.Status="请在「选择窗口」连接游戏并还原窗口。也可直接手填。";GardenDraw(game);return;
        }
        var ticket=arborToken;var generation=epoch;
        bool Same()=>ticket==arborToken&&generation==epoch&&t==target&&ArborActive(e,game);
        bool Ready()=>Same()&&WL.Alive(t)&&GameInput(t)&&!WL.IsIconic(t.Handle);
        manualEpoch=generation;busy=true;arborCapturing=e;
        e.Status=notice.Text=e.Place.Shop?"请保持易与货架不动，正在本机核对两帧…":"正在读取所选游戏窗口…";
        try{
            var first=await GrabGame(t,manual:true);
            if(!Ready()||first==null)throw new InvalidOperationException();
            VerifyWindow(t);
            var current=first;
            ArborReading? proposal=null;
            if(e.Place.Shop){
                await Task.Delay(150);
                if(!Ready())throw new InvalidOperationException();
                current=await GrabGame(t,manual:true);
                if(!Ready()||current==null)throw new InvalidOperationException();
                VerifyWindow(t);
                try{
                    proposal=await Task.Run(()=>ArborPair.Inspect(first,current));
                }catch(Exception ex)when(ex is not OutOfMemoryException){proposal=null;}
            }
            if(!Ready())throw new InvalidOperationException();
            VerifyWindow(t);WindowAvailable();
            if(!Ready())return;
            e.Preview=current;e.Proposal=proposal;
            e.Status=!e.Place.Shop?"请核对格位和画面。尚未保存。":
                proposal!=null?"已读到货架，请核对所选格位。本次尚未写入。":"两帧未能确认同一货架。请等画面稳定后重读，也可留图或手填。";
        }catch(Exception ex)when(ex is not OutOfMemoryException){
            if(Same()){
                if(ex is GameCapture.FrameSizeException)WindowProblem("取图失败 · "+ex.Message);
                e.Status="没有取得可用的新画面。请还原游戏、重选窗口或手动记录。";
            }
        }finally{
            arborCapturing=null;manualEpoch=null;busy=false;
            if(!closed&&generation==epoch&&t==target){
                nextCapture=Environment.TickCount64+1500;
                if(!focused||!autoScan)capture?.Reset();
            }
            if(Same())GardenDraw(game);
        }
    }
}
