using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal static (string Text,string Token)[] OfferEdits(Quote option,bool emergency)
    {
        var a=option.Ticket;string n=a.Name;
        var changes=new List<(string,string)>();
        if(!a.AdvanceOnly)
        {
            changes.Add(("重新估价",n));
            if(!emergency&&!option.Own){
                changes.Add(("临时招募","*"+n));
                if(BG.Top(BG.Actors[n])==2)
                    changes.Add((a.Direct?"取消直升":"标记直升",(a.Direct?"":"+")+n+
                        (a.Price!=null&&!a.Temporary?"="+a.Price:"")));
            }
            var prefix=!emergency&&a.Direct?"+":"";
            for(int i=0;i<=(emergency?4:12);i++)
                changes.Add(("实付 "+i+(emergency?" 锭":" 希望"),prefix+n+"="+i));
        }
        changes.Add(("移除 "+n,""));
        return changes.ToArray();
    }

    internal static string? Requote(string raw,string name,string replacement)
    {
        var options=BG.ReadOffers(raw,out var invalid);
        if(invalid.Length!=0||options.All(t=>t.Name!=name))return null;
        var list=new List<string>();
        bool promotion=BG.AdvanceMode(raw);
        foreach(var t in options)
        {
            if(t.Name==name)
            {
                if(replacement!=""){
                    if(t.Level!=null&&(replacement==name||replacement.StartsWith(name+"=",StringComparison.Ordinal)))
                        replacement=t.Entry+replacement[name.Length..];
                    list.Add(replacement);
                }
                continue;
            }
            string prefix=t.Temporary?"*":t.Direct?"+":"";
            string price=!t.Temporary&&!promotion&&t.Price!=null?"="+t.Price:"";
            list.Add(prefix+t.Entry+price);
        }
        if(promotion&&list.Count>0)list.Insert(0,BG.AdvanceTag);
        string result=string.Join(" ",list);
        var parsed=BG.ReadOffers(result,out var errors);
        return errors.Length==0&&parsed.Length==options.Length-(replacement==""?1:0)
            && (replacement==""||parsed.Any(t=>t.Name==name))?result:null;
    }
}
