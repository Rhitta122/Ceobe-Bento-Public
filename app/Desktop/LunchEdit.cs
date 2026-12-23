using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal static bool AddMember(Run r,string raw,int stage)
    {
        string n=BG.Canon(raw);
        if(r.Done||!BG.Actors.TryGetValue(n,out var a)||stage< -1||stage>BG.Top(a))return false;
        var prior=BG.Members(r).FirstOrDefault(x=>BG.Identity(x)==BG.Identity(n));
        if(prior!=null&&prior!=n)return false;
        if(prior==null)r.Roster.Add(n);
        BG.SetRank(r,n,stage);
        PruneSkills(r,n,stage);
        r.Log("核对本局干员 · "+n+"  "+Phase(stage));return true;
    }

    internal static string? ValidateBalance(string label,string text)
    {
        var s=text.Trim().Replace('／','/');if(s=="")return null;
        int cap=label=="行动力"?99:label=="源石锭"?9999:999;
        var nums=s.Split('/');
        if(s.Length>12||nums.Length>(label is "希望" or "目标生命值"?2:1)||
           nums.Any(n=>n.Length==0||!n.All(c=>c is >= '0' and <= '9')||!int.TryParse(n,out int a)||a>cap))return label+"请填 0 至 "+cap+" 的整数";
        if(nums.Length==2 && int.Parse(nums[0])>int.Parse(nums[1]))return label+"不能超过上限";
        return null;
    }
    internal static void Balance(Run r,string field,string text)
    {
        if(r.Done || ValidateBalance(field,text)!=null || field is not ("目标生命值" or "希望" or "护盾" or "源石锭" or "行动力"))
            throw new ArgumentException("余额或记录状态不符");
        var s=text.Trim().Replace('／','/');
        int? amount=s.Length==0?null:int.Parse(s.Split('/')[0]);
        if(field=="源石锭"){
            r.GoldOverride=amount;
            if(Catalog.Sui)GardenData.Info(r).GoldChecked=amount!=null;
        }else{
            if(s.Length==0)r.HudStats.Remove(field);else r.HudStats[field]=s;
            if(Catalog.Sui){
                var g=GardenData.Info(r);
                if(field=="希望")g.OverHope=amount;
                if(field=="目标生命值")g.OverLife=amount;
                if(field=="护盾")g.ShieldChecked=amount!=null;
            }
            if(Catalog.Sarkaz&&r.Sarkaz is {} a){
                if(field=="目标生命值")a.Life=amount;
                if(field=="护盾")a.Shields=amount;
            }
            if(Black && field=="行动力"){
                var record=Edit(r);record.Stale=false;record.BalanceFloor=r.Floor;
            }
        }
    }
}
