// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Ahead=Bento.Strategy.SquadHorizon;
namespace Tide;

public sealed partial class Shell
{
    // One local target price per open map. Switching the route reuses the trial,
    // while re-reading a map or a run deliberately starts from live balances.
    UIElement? TrailCard(Meal.Field field,Ahead.Look look,int? price,Action<int?> remember)
    {
        var initial=Meal.TrailHope(run,field,look,price);
        if(initial==null)return null;
        StackPanel card=new(){Name="TrailBudget"};
        void Select(int? n){
            var next=Meal.TrailHope(run,field,look,n);
            if(next==null){card.Children.Clear();return;}
            remember(n);
            Render(next);
        }
        void Render(Meal.Trail state){
            card.Children.Clear();card.Tag=state;
            card.Children.Add(AtlasLabel("希望试算",state.Lure?"酒神 · 辅助券":state.Interactive?"预留另算":"先核现场"));
            var now=AtlasText(state.Now,13,Skin.Light,true);now.Uid="沿途希望 · 当前";
            card.Children.Add(now);
            if(state.Choice.Length>0)card.Children.Add(WrapText(state.Choice,13,Skin.Light,M(0,4,0,0)));
            if(state.Interactive){
                var row=new WrapPanel{Margin=M(0,6,0,0)};
                int actual=state.Ask??0;
                void Step(string glyph,string label,int? value){
                    var b=Named(B(glyph,()=>Select(value),Skin.Tile,Skin.Light,29,null,2),"沿途希望 · "+label);
                    b.Width=32;b.IsEnabled=value is null or >=0 and <=12;
                    b.Margin=M(0,0,4,4);row.Children.Add(b);
                }
                Step("−","少一",actual-1);
                string[] sums=Enumerable.Range(0,13).Select(k=>"试价 "+k).ToArray();
                var key=Named(Pick(state.Ask is int ask?(state.Lure?"估价 ":"试价 ")+ask:"选目标价",
                    sums,q=>Select(q),96),"沿途希望 · 选价");
                key.ToolTip="只填预计要花的希望。支持 0 至 12，手动预留另保留。不会记为已有招募券。";
                key.Margin=M(0,0,4,4);row.Children.Add(key);
                Step("+","多一",actual+1);
                var reset=Named(B("还原",()=>Select(null),Skin.Tile,Skin.Second,29,null,2),"沿途希望 · 还原");
                reset.Width=51;reset.ToolTip="回到本次推演的初始估计，不改变本局预留。";
                reset.Margin=M(0,0,0,4);row.Children.Add(reset);
                card.Children.Add(row);
            }
            if(state.Verdict.Length>0){
                var word=WrapText(state.Verdict,13,state.Ready?Skin.Accent:Amber,M(0,3,0,0));
                word.Uid="沿途希望 · 差额";card.Children.Add(word);
            }
            card.Children.Add(WrapText(state.Next,12,Skin.Dim,M(0,5,0,0)));
        }
        Render(initial);
        var box=Boxed(card,Skin.Surface,0,9,M(0,8,0,4));
        box.Tag=initial.Interactive;
        return box;
    }
}
