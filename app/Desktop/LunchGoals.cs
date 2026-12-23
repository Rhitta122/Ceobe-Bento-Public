namespace Tide;

internal static partial class LunchCoach
{
    internal record Preparation(int Id,Stage? Preview,Stage[] Options);
    internal static Preparation[] Next(Run r)
    {
        if(r.Done)return Array.Empty<Preparation>();
        int[] selected=EndingRoute.Selected(r);
        if(Catalog.Sami&&r.BossGoal is "2" or "3")selected=new[]{r.BossGoal=="2"?2:3};
        var result=new List<Preparation>();
        foreach(int id in selected){
            var story=EndingBook.All.FirstOrDefault(x=>x.Id==id);
            if(story==null||EndingRoute.Block(r,story)!=""||EndingRoute.Progress(r,story)>=story.Steps.Length)continue;
            string stem="ro"+Theme+"_b_"+(Catalog.Sui&&id==5?10:id+3);
            Stage? normal=Catalog.Stages.FirstOrDefault(s=>s.id==stem);
            if(normal==null)continue;
            // The game assigns a separate area number to interludes. In those areas
            // it is unsafe to infer that a lower-numbered ending was cleared.
            bool side=Catalog.Sami&&r.Floor==8||Catalog.Sui&&r.Floor>=9||Catalog.Sarkaz&&r.Floor==9;
            if(!side&&normal.floors.Length!=0&&normal.floors.Max()<r.Floor)continue;
            var options=Catalog.Stages.Where(s=>s.id==stem||s.id.StartsWith(stem+"_",StringComparison.Ordinal)||
                    Catalog.Sui&&id==5&&s.id.StartsWith("ro5_b_9_",StringComparison.Ordinal)).ToArray();
            string key=stem;
            if(Catalog.Sui&&id is 1 or 2&&Has(r,"无墨长卷"))key+="_b";
            if(Catalog.Sarkaz){
                var e=new SarkazEffects(r,r.Floor);
                if(id is 1 or 2)key+=e.Has("滚动先祖")?(e.Graft?"_d":"_b"):(e.Graft?"_c":"");
                if(id==4&&e.Petal&&r.Floor<=5)key="ro4_duel_b";
                if(id==3&&e.Zone==9&&e.Has("时与光"))key="ro4_t_7";
            }
            var preview=Catalog.Stages.FirstOrDefault(t=>t.id==key);
            if(key!=stem&&preview!=null&&!options.Contains(preview))options=new[]{preview};
            // A third-ending target is ambiguous. No Sentinel-specific windows or
            // Gardener-only tactics until the exact variant is selected/observed.
            if(Catalog.Sami&&id==3)preview=null;
            result.Add(new(id,preview,options));
        }
        return result.ToArray();
    }
    internal static Preparation? Preview(Run r)
    {
        if(Read(r).Target!=""||r.Stage!=null||Catalog.Stages.Any(x=>x.id==r.BossGoal))return null;
        return Next(r).FirstOrDefault();
    }
    internal static string GoalCaption(Run r,Stage? target)
    {
        if(target!=null)return target.Label;
        return Preview(r) is {Id:3} && Catalog.Sami?"园丁 / 哨兵 · 待核":"选择关卡或跟随结局";
    }
}
