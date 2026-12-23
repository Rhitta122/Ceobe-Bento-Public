using static Tide.V2;
namespace Tide;
public sealed partial class Shell
{
    (bool Game,double Offset,bool Tail)? coinScroll;
    void CoinChange(bool game,ScrollViewer? scroll,Action<Run> change){
        var old=coinScroll;
        try{
            coinScroll=scroll==null?null:(game,scroll.VerticalOffset,scroll.ScrollableHeight>0&&scroll.ScrollableHeight-scroll.VerticalOffset<4);
            GardenChange(game,change);
        }finally{coinScroll=old;}
    }
    void RestoreCoins(bool game,ScrollViewer area){
        if(coinScroll is not {} pos||pos.Game!=game||pos.Offset<=0)return;
        void Restore(object? sender,RoutedEventArgs e){
            area.Loaded-=Restore;
            if(pos.Tail)area.ScrollToEnd();else area.ScrollToVerticalOffset(pos.Offset);
        }
        area.Loaded+=Restore;
    }
    FrameworkElement GardenStamp(Goods coin,bool game,ScrollViewer scroll,Func<bool> current){
        string label="投出时"+(GardenToss.Unit(coin)=="盾"?"护盾":"锭数");
        var edit=GardenNumberBox(coin.Toss?.Basis,label+" · "+coin.name,60);
        edit.Name="TossInput";edit.MaxLength=GardenToss.Limit(coin).ToString().Length;
        var warn=WrapText("",12,Amber);warn.Visibility=Visibility.Collapsed;
        void Alert(string msg){warn.Text=msg;warn.Visibility=Visibility.Visible;}
        var commit=Pill("记下",()=>{
            if(!current()||!run.Bag.Any(x=>ReferenceEquals(x,coin))){Alert("请先保存资源，或重新核对本轮记录。");return;}
            if(!GardenNumber(edit.Text,GardenToss.Limit(coin),out int? basis)){Alert("请填 0 至 "+GardenToss.Limit(coin)+"，未知留空。");return;}
            if(basis==coin.Toss?.Basis){Alert("已是当前记录。");return;}
            CoinChange(game,scroll,r=>{
                int j=r.Bag.FindIndex(x=>ReferenceEquals(x,coin));
                if(j<0)return;
                r.Bag[j]=GardenToss.Note(coin,basis);
                r.Log(coin.name+" · "+label+" "+Num(basis));
            });
        },false,true,30,8);
        commit.Name="TossSave";commit.IsEnabled=edit.IsEnabled=!run.Done;
        var actions=new WrapPanel();
        actions.Children.Add(T(label,12,Sub,false,M(0,7,7,0)));
        actions.Children.Add(edit);actions.Children.Add(MarginOf(commit,M(5,1,0,0)));
        return V(MarginOf(actions,M(0,6,0,0)),warn);
    }
    FrameworkElement GardenKeepPanel(bool game,ScrollViewer scroll,Func<bool> current){
        var sample=run.Bag.ToArray();
        var picked=new HashSet<int>();bool confirm=false;
        var row=new WrapPanel();
        var quote=WrapText("",14,Skin.Second,M(0,3,0,4));
        var hint=WrapText("",12,Sub);
        Button apply=null!;
        void Display(){
            var wallet=GardenMarket.Budget(run);var balance=wallet.Spendable;
            quote.Text=(wallet.Reserve>0?"留 "+wallet.Reserve+" 锭后，":"")+GardenToss.Quote(picked.Count,balance);
            quote.Foreground=C(balance<GardenToss.Cost(picked.Count)?Amber:Skin.Second);
            apply.Content=confirm?"确认已重投":"登记已重投";
            hint.Foreground=C(confirm?Amber:Sub);
            hint.Text=confirm?"保留选中项，清除其余投出标记。请按游戏补记新结果、变币与余额。":
                "解锁《留钱篇》后，留一枚花 1 锭，两枚共 5 锭。票券另计。请在游戏里重投后登记。";
        }
        apply=Pill("登记已重投",()=>{
            if(!current()||!GardenToss.Eligible(run,sample,picked)){
                confirm=false;Display();hint.Foreground=C(Amber);hint.Text="请先保存资源，或重新核对本轮记录。未更改钱盒。";return;
            }
            if(!confirm){confirm=true;Display();return;}
            CoinChange(game,scroll,r=>GardenToss.Rethrown(r,sample,picked));
            Say("已登记重投，请核对变化后的通宝、底栏和余额。");
        },false,true,32,9);
        apply.IsEnabled=!run.Done;apply.Name="Rethrow";
        for(int p=0;p<sample.Length;p++){
            int pos=p;var coin=sample[pos];
            if(!coin.used||!GardenMoney.CanCast(coin))continue;
            var suffix=sample.Count(x=>x.name==coin.name)>1?" #"+(1+sample.Take(pos).Count(x=>x.name==coin.name)):"";
            var name=coin.name+suffix;
            Button toggle=null!;
            toggle=Pill("留 "+name,()=>{
                confirm=false;
                if(!picked.Remove(pos)){
                    if(picked.Count>=2){Display();hint.Text="最多留两枚。再点一次已选通宝即可取消。";hint.Foreground=C(Amber);return;}
                    picked.Add(pos);
                }
                toggle.Content=(picked.Contains(pos)?"✓ ":"留 ")+name;
                toggle.Foreground=C(picked.Contains(pos)?Skin.Second:Ink);
                Display();
            },false,true,30,8);
            toggle.IsEnabled=!run.Done;toggle.Name="KeepCoin"+pos;
            toggle.ToolTip=name+(coin.memo!=""?" · "+coin.memo:"")+(GardenToss.Kept(coin)?" · 上次保留":" · 已投出");
            row.Children.Add(MarginOf(toggle,M(0,0,6,5)));
        }
        Display();
        return Boxed(V(Pair(T("下次重投  ·  留钱试算",15,Ink,true),apply),MarginOf(row,M(0,6,0,0)),quote,hint),Skin.Surface,0,10,M(0,6,0,3));
    }
}
