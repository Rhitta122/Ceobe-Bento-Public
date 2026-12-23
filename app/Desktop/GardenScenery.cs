using static Tide.V2;
namespace Tide;

// Manual hypothetical values only. In particular, "used" does not say how
// often this coin was cast. No new inventory, currency or route state.
internal static class GardenScenery
{
    internal sealed record Area(string Name,string Count,string Step,int Max,bool Decline=false);
    internal static readonly Area[] All={
        new("厉-南武盛景","战斗节点","再过一处战斗",5),
        new("花-百灶盛景","非战斗节点","再过一处非战斗",5),
        new("花-大荒盛景","实际投出","再投出一次",5),
        new("厉-勾吴盛景","实际投出","再投出一次",3,true),
        new("花-龙门盛景","结算可用锭","锭",5)
    };
    internal static Area? Find(string s)=>All.SingleOrDefault(x=>x.Name==s.Split(" · ")[0]);
    internal static int? Reward(Area area,int? value){
        if(value is not int n||n<0||n>9999)return null;
        if(area.Name=="花-龙门盛景")return Math.Min(60,n)/12;
        return area.Decline?Math.Max(0,area.Max-n):Math.Min(area.Max,n);
    }
    internal static string Tell(Area a,int? count){
        if(Reward(a,count) is not int total||count is not int n)
            return a.Name=="花-龙门盛景"?"填离盒结算时可用的锭，最多按 60 锭试算。":
                a.Decline?"未投出时为 3 件，每投一次减 1，最低 0。留钱别重计。":
                $"按持有期间的{a.Count}次数试算，最多 {a.Max} 件。";
        if(a.Name=="花-龙门盛景")
            return $"按每满 12 锭一件，可换 {total} 件。"+(total==5?"已到上限。":$"再有 {12*(total+1)-n} 锭可多一件。");
        int next=Reward(a,Math.Min(9999,n+1))!.Value;
        return $"此时离盒可得 {total} 件。"+(total==next?a.Decline?"已减至零。":"已达上限。":a.Step+$"后为 {next} 件。");
    }
}

public sealed partial class Shell
{
    UIElement GardenSceneryView(GardenScenery.Area area,int? gold,Func<bool> ready){
        bool cash=area.Name=="花-龙门盛景";
        var field=GardenNumberBox(null,cash?"离盒结算时的可用锭":"持有期间的"+area.Count+"次数",69);
        field.MaxLength=0;field.Name="SceneryAmount";
        var label=T(area.Name.Split('-')[1]+"   ·   "+area.Count+(cash?"":"数"),13,Skin.Light,true);
        var result=WrapText("",13,Ink,M(0,6));result.Name="SceneryQuote";
        var ui=V(Pair(label,field),result);
        void Display(){
            bool valid=ready();
            string? why=null;
            if(!valid)why="地图或钱盒已变化，请重新核对。";
            else if((field.Text.Any(x=>!char.IsWhiteSpace(x)&&!(x>='0'&&x<='9')))||field.Text.Trim().Length>4||
                     !GardenNumber(field.Text,9999,out var count))why="请填 0 到 9999 的整数，未知留空。";
            else result.Text=GardenScenery.Tell(area,count);
            if(why!=null)result.Text=why;
            result.Foreground=C(why!=null?Amber:Skin.Second);
        }
        field.TextChanged+=(_,_)=>Display();
        if(cash){
            var choices=new WrapPanel();
            if(gold is >=0 and <=9999){
                var now=Pill($"按当前 {gold} 锭",()=>field.Text=gold.Value.ToString(),false,true,28,7);
                now.Name="SceneryCash";choices.Children.Add(MarginOf(now,M(0,0,6,3)));
            }
            var zero=Pill("若先交出全部锭",()=>field.Text="0",false,true,28,7);
            zero.Name="SceneryZero";choices.Children.Add(zero);
            ui.Children.Add(MarginOf(choices,M(0,6)));
        }
        Display();
        return MarginOf(Boxed(ui,Skin.Surface,0,9),M(0,8));
    }
}
