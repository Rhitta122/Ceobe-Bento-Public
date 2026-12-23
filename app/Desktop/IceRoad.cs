using static Tide.V2;
using I=Tide.IceIntel;
namespace Tide;

internal static class IceRoad {
    internal static bool Holds(Run r)=>r.Bag.Any(g=>g.name=="路网"&&!g.used);
    internal static bool Applies(I.StageData z)=>z.kind is "普通" or "紧急"&&z.open.Length>0&&z.open.All(f=>f is >=1 and <=5)
        &&z.entries.Any(p=>p.schedule.Any(e=>e.Road));
    internal static string Note(bool held,I.StageData z,I.Spawn s){
        if(!s.Road||!Applies(z))return "";
        var first=held?"本局已记路网。":"假设持有路网，未写入本局。";
        string rule=s.specialCount?"这批有特殊计数标记，不能直接相加推算总数。":
            s.group!=null?"有组标记。只在同波同段核对随机候选。":"对照本局出敌，别按此推算剩余时间。";
        return first+(z.id switch{
            "ro3_e_5_7" or "ro3_n_5_7"=>"R44 从 C1 增加 10 只染污躯壳，经 B2 和 B4 再折向中路，每只配置间隔 1 秒。先给下路留清线，右下高台可作应急位。",
            "ro3_e_4_4" or "ro3_n_4_4"=>"D7 两只箭棘兽相距约 0.68 格。固定 R14 偏左，路网 R15 偏右。先看清两条血线，留好右侧接敌位。",
            "ro3_n_3_6" or "ro3_e_3_6"=>"多一名木裂战士，从 F1 到 F6，再向下折返。末段先守住拐点，两人可能重叠。",
            _=>rule});
    }
    internal static IEnumerable<IceScouting.Example> Clips(I.StageData z){
        if(z.id=="ro3_e_5_7")return IceScouting.Examples("POLLUTION").Where(e=>e.at is 3336.267 or 3339 or 3342.267 or 3344.3 or 7102.5);
        double[] times=z.id switch{
            "ro3_e_4_4"=>new[]{3205.6,3210.267,3256.5,3270.5,3406.867,3408.5},
            "ro3_n_3_6"=>new[]{2411.5,2452,2526,2533,2535,2537.267},
            _=>Array.Empty<double>()};
        return IceScouting.Examples("NET").Where(e=>times.Contains(e.at));
    }
}
public sealed partial class Shell{
    void RoadSequence(StackPanel info,I.StageData z,I.Spawn spawn){
        var note=IceRoad.Note(IceRoad.Holds(run),z,spawn);
        if(note.Length==0)return;
        info.Children.Add(WrapText(note,13,Amber,M(0,5)));
        var clips=IceRoad.Clips(z).ToArray();
        if(clips.Length==0)return;
        var body=V(WrapText("N15 实录   /   只核对可见操作，画面无法单独确认哪只是额外出敌。",12,Sub,M(0,5)));
        if(z.id=="ro3_e_5_7"&&IceExamples.List.FirstOrDefault(e=>e.n==44&&e.stageId==z.id) is {} film){
            body.Children.Add(WrapText("从先行一步拿路网，之后上移扣 1。进深埋迷境后这场面板是 57。满位再下 Lancet-2，开局费用另受远见者之示影响。",12,Ink,M(0,5)));
            foreach(var s in film.data.steps.Where(v=>v.at is 6805.866 or 6868.5 or 6922 or 6922.167 or 7002.5)){
                var b=Stamp(film.source,s.at,"›",s.note);b.Width=94;
                body.Children.Add(MarginOf(StyleKit.Left(MarginOf(b,M(0,0,6)),WrapText(s.note,12,Sub)),M(0,4)));
            }
        }
        foreach(var clip in clips){
            var t=TimeSpan.FromSeconds(clip.at);
            var b=Pill($"›  {(int)t.TotalMinutes:00}:{t.Seconds:00}",()=>Link(clip.Url,clip.note),false,true,25,5);
            b.Width=68;b.ToolTip=clip.note;
            body.Children.Add(MarginOf(StyleKit.Left(MarginOf(b,M(0,0,6)),WrapText(clip.note,12,Sub)),M(0,5)));
        }
        body.Visibility=Visibility.Collapsed;
        info.Children.Add(MarginOf(Pill("对照路网实录  ▾",()=>body.Visibility=body.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible,false,true,26,8),M(0,5,0,0)));
        info.Children.Add(body);
    }
}
