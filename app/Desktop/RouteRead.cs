// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;
internal static class RouteRead
{
    internal static RelicOutlook For(Run run,int theme)
    {
        int f=run.Floor;
        if(theme!=LunchCoach.Theme||run.Done||f is <1 or >10||EndingRoute.Read(run)?.Quiet==true)
            return RelicOutlook.Empty(theme);
        var have=EndingRoute.Possessions(run);
        var steps=new List<RouteNeed>();
        foreach(var job in EndingRoute.Pending(run,f,false)){
            if(job.Now.Item==""||EndingRoute.Block(run,job.Story)!="")continue;
            var delay=EndingRoute.Delay(run,job,f);
            foreach(var name in job.Now.Item.Split(new[]{'|','+'},StringSplitOptions.RemoveEmptyEntries)){
                string key=name.Trim('“','”');
                if(key==""||have.Contains(key))continue;
                string why=delay;
                if(theme==6&&job.Story.Id==2&&why==""){
                    if(key=="沙盘α"&&f<2)why="第二至第四区再核对线人";
                    if(key=="沙盘β"&&f>3)why="已过前三个区域的商店窗口";
                }
                steps.Add(new RouteNeed(key,job.Story.Title,job.Now.Task,why));
            }
        }
        int keep=theme==6&&f is 1 or 2&&steps.Any(x=>x.Name=="谒日之祈")?10:
            theme==5&&f==9&&steps.Any(x=>x.Name=="隐蝶墨")&&!have.Contains("寅诗壶")?30:0;
        int life=theme==5&&f is 9 or 10&&steps.Any(x=>x.Name=="无封长盒")?6:0;
        int? level=theme==6&&int.TryParse(run.Balance("指挥等级"),out int lv)&&lv is >=1 and <=10?lv:null;
        return new(theme,f,steps.Distinct().ToArray()){Keep=keep,LifeNeeded=life,RecordedLevel=level};
    }
}
