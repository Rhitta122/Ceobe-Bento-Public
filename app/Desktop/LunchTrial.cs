using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // Transient view only. It cannot add members, record observations or edit a run.
    internal sealed class TrialCrew
    {
        public readonly string View;
        public readonly HashSet<string> Selected;
        public readonly Dictionary<string,int> Slots=new(StringComparer.Ordinal);
        internal TrialCrew(string view,IEnumerable<string> eligible,bool empty){
            View=view;
            Selected=new(empty?Array.Empty<string>():eligible,StringComparer.Ordinal);
        }
    }
}

public sealed partial class Shell
{
    Meal.TrialCrew? lunchTrial;
    string TrialStamp(bool game,Meal.Field full)=>string.Join(":",Catalog.Topic,game,run.Id,run.Floor,
        run.StageId,full.Target?.id,full.TeamOnly,full.Fit.Capacity,run.Map?.Signature(),
        string.Join("|",full.Active.Select(x=>x+"-"+BG.Rank(run,x))));

    void TrialTools(StackPanel parent,bool game,Meal.Field full)
    {
        bool ferry=full.Target?.id=="ro4_b_7";
        var current=lunchTrial;
        var stamp=TrialStamp(game,full);
        void Toggle(){
            if(lunchTab!=2||!ReferenceEquals(current,lunchTrial)||TrialStamp(game,full)!=stamp||run.Done)return;
            lunchTrial=current==null?new(stamp,full.Active,ferry):null;
            LunchRefresh(game);
        }
        string action=current!=null?"结束试算":ferry?"核对莲座送达名单":"试算本阶段可用干员";
        var change=LunchButton(action,Toggle,current!=null,"参谋 · 阶段试算");
        if(current==null){
            change.ToolTip="只比较这场能用的人和技能，不动已招、编队或备战记录。";
            parent.Children.Add(change);
            return;
        }
        var header=H(change,T((ferry?"已送达  ":"可用  ")+current.Selected.Count+" / "+full.Active.Length,13,Skin.Second,true));
        var panel=new WrapPanel();
        foreach(var name in full.Active){
            bool take=current.Selected.Contains(name);
            void Set(){
                if(lunchTab!=2||!ReferenceEquals(lunchTrial,current)||TrialStamp(game,full)!=stamp||run.Done)return;
                if(take){current.Selected.Remove(name);current.Slots.Remove(name);}else current.Selected.Add(name);
                LunchRefresh(game);
            }
            var chip=LunchButton((take?"✓  ":"＋  ")+name,Set,take,"阶段名单 · "+name);
            chip.Height=30;panel.Children.Add(chip);
        }
        parent.Children.Add(Boxed(V(header,WrapText(ferry?"只勾已由莲座送进目标点的人。每座最多三人，阵亡、没上座或中途落地的不计。":
            "点姓名排除暂时上不了场的人，再点可恢复。",12,Skin.Light,M(0,1,0,7)),panel),Skin.Surface,0,9,M(0,0,0,8)));
    }
}
