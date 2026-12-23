// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // StageId may come from a manual lookup. It gives conditional advice only.
    // A forecast, a goal id and a matching stage on a different floor do not qualify.
    internal static Stage? EndingScene(Run r,int id){
        if(r.Done||string.IsNullOrEmpty(r.StageId)||r.Stage is not {} s||!s.floors.Contains(r.Floor))return null;
        int match=s.id switch{
            "ro3_b_4" or "ro3_b_4_b" or "ro4_b_4" or "ro4_b_4_b" or "ro4_b_4_c" or "ro4_b_4_d" or
                "ro5_b_4" or "ro5_b_4_b" or "ro6_b_4" or "ro6_b_4_b"=>1,
            "ro3_b_5" or "ro3_b_5_b" or "ro4_b_5" or "ro4_b_5_b" or "ro4_b_5_c" or "ro4_b_5_d" or
                "ro5_b_5" or "ro5_b_5_b" or "ro6_b_5" or "ro6_b_5_b"=>2,
            "ro3_b_6" or "ro3_b_6_b" or "ro4_b_6" or "ro5_b_6" or "ro5_dv_5" or "ro6_b_6"=>3,
            "ro3_b_7" or "ro3_b_7_b" or "ro4_b_7" or "ro5_b_7" or "ro6_b_7"=>4,
            "ro4_b_8" or "ro5_b_8" or "ro5_b_9_a" or "ro5_b_9_b" or "ro5_b_9_c" or "ro5_b_9_d" or "ro5_b_9_e" or
                "ro5_b_10" or "ro5_b_10_b"=>5,
            _=>0
        };
        return match!=0&&match==id?s:null;
    }
    internal static bool SceneNow(Junction x,int id)=>x.Current&&x.Live(id)&&
        x.Step(id)<EndingBook.All[id-1].Steps.Length&&EndingScene(x.Run,id)!=null;

    // A rounded capacity is a movement threshold, not an extra budget to spend.
    internal sealed record CrownWeight(int Each,int Before,int After,int Clear,int Move,string Status){
        internal string Describe(){
            string action=Move>0?"下步若仍阻滞，至少再减 "+Move+" 负荷才可走。":
                Clear>0?"尚未阻滞，恢复清晰须减 "+Clear+"。":"未超过临界点。";
            return Before+" → "+After+"，"+Status+"。"+action;
        }
    }
    internal static bool MayTakeCrown(Junction x)=>Catalog.Sarkaz&&x.Live(2)&&x.Floor==2&&
        x.Step(2)==0&&!x.Got("纯白花瓣")&&!x.Got("无字地契")&&!x.Got("巴别塔誓言");
    internal static CrownWeight? CrownImpact(int? load,int? capacity,bool light){
        if(load is not int n||n is <0 or >999||capacity is not int cap||cap is <1 or >999)return null;
        int each=light?6:5,after=n+each*2;
        var m=new Mind(null,after,cap);
        return new(each,n,after,Math.Max(0,after-cap),SarkazTravel.WeightRelief(m),m.Status);
    }
    internal static string AtCrown(Junction x){
        bool light=x.Got("时与光");
        var impact=CrownImpact(x.H.Load,x.H.Limit,light);
        return (light?"含时与光，两件各 6。":"两件各 5 负荷。")+
            (impact?.Describe()??"在「连打取舍」填收取前的负荷和临界点。");
    }
    internal static string CombinedCost(Junction x){
        int extra=(x.Got("巴别塔誓言")?3:0)+
            (x.Got("终结的骨架")||x.Got("终结的躯体")||x.Got("终结的实相")?2:0);
        return extra==0?"先核誓言和终结藏品，按卡面费用部署。":
            (extra==5?"誓言 +3、终结 +2，合计 +5。":extra==3?"誓言使部署费 +3。":"终结使部署费 +2。")+
            "卡面已计入就别再加一次。";
    }
    internal static string AboutCandles(Junction x){
        bool chess=x.Got("忘生珍珑");
        return (chess?"忘生珍珑让":"先核棋盘，持有时")+"初始技力减半，先查首开。"+
            (x.Got("云与漆")?"已记云与漆，防落地失血。":"战后看到云与漆不等于拿到，选取后再按落地失血排治疗。");
    }
    internal static string ModuleAdvice(Junction x){
        int cost=(x.Got("沙盘α")?2:0)+(x.Got("沙盘β")?3:0);
        return (cost==0?"先核实价与回费。":"已录沙盘使部署费 +"+cost+"，按卡面排起手。")+
           "治疗要覆盖源阶方模块。保到激活可削去源阶方 8% 最大生命，模块归零会炸全场。";
    }
}
