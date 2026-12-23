// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Bento.Strategy;
namespace Bento.Kitchen;

internal sealed partial class RelicWorkspace
{
    readonly RelicOutlook trip;
    RelicOutlook forecast;
    UIElement Outing(){
        var pane=Stack();
        if(trip.Needs.Length>0){
            string steps=string.Join("；",trip.Needs.Select(x=>x.Branch+" · "+x.Name+
                (x.Delay==""?"":"（"+x.Delay+"）")).Distinct());
            pane.Children.Add(Text("第 "+trip.Floor+" 区 · 当前结局步骤   "+steps,12,s.Hot));
        }
        if(data.Scene.Theme is 3 or 4){
            var n=Input(forecast.Elites?.ToString()??"","关键战前预计通过的紧急数",1);
            n.Width=45;n.Margin=new(0,0,7,5);
            void Try(bool more){
                int? count=Number(n,"预计紧急数",6);
                forecast=trip with{Elites=count,FinalFocus=count.HasValue&&more};
                previewRows=null;
                Mode(showLadder);
            }
            pane.Children.Add(Wrap(Text("关键战前预计通过紧急  ",12,s.Low,false,6),n,
                Key("全程均衡",()=>Try(false),forecast.Elites.HasValue&&!forecast.FinalFocus,"均衡试算"),
                Key("偏重决战",()=>Try(true),forecast.FinalFocus,"决战试算"),
                Key("重置",()=>{forecast=trip;previewRows=null;Mode(showLadder);},false,"取消路线试算")));
            if(forecast.Elites.HasValue)pane.Children.Add(Text("只试算成长藏品，未修改已过场次、层数或战斗面板。",12,s.Low));
        }
        return pane;
    }
}
