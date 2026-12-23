// SPDX-License-Identifier: AGPL-3.0-only
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Bento.Strategy;
namespace Bento.Kitchen;

internal sealed partial class RelicWorkspace
{
    // Field DP and the displayed price can change on every deployment. Never persist this trial.
    UIElement CostPreview(Benefit item,string effect)
    {
        var fields=Wrap();
        TextBox Read(string caption){
            var field=Input("",caption,3);field.Width=86;field.Margin=new Thickness(0,0,10,5);
            fields.Children.Add(Stack(Text(caption,12,s.Low),field));return field;
        }
        var cash=Read("场上费用");var cap=Read("费用上限");var tag=Read("本次部署费");
        static int? Parse(TextBox t)=>int.TryParse(t.Text,NumberStyles.None,CultureInfo.InvariantCulture,out int n)?n:null;
        var result=Text("",14,s.Ink,true);result.Uid="藏品 · 保档试算";
        void Refresh(object? sender,TextChangedEventArgs? e)
        {
            var test=GardenCost.Check(item,Parse(cash),Parse(cap),Parse(tag));
            result.Text=test?.Hint??"请填本次实价和已计入加成的费用上限。场上费用不能超过上限。";
            result.Foreground=test is { Retains:false }?s.Hot:s.Ink;
        }
        cash.TextChanged+=Refresh;cap.TextChanged+=Refresh;tag.TextChanged+=Refresh;
        Refresh(null,null);
        return Card(Stack(Text("落地前    /    99 费保档",14,s.Text,true),fields,result,
            Text("急需接敌时先保线，部署后重查"+effect+"。仅算这次支出，未计期间回费。",12,s.Low)),s.Ink);
    }
}
