// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;

internal static partial class LunchCoach
{
    // Event order and combat priority are deliberately independent. A spent
    // key cannot be inferred from inventory lag or a highlighted option.
    internal sealed record Tuning(int First,int[] Owned,int[] Missing,int Use,bool MustCheck,string Lead,string Advice,string[] Rows);
    internal static readonly string[] RitualParts={"击坠“神明”","焚毁“文明”","湮没“光明”"};
    static readonly string[] RitualBenefit={"首次灾厄之口保住危朽","不封锁待部署区","降低灾厄之口伤害"};
    static readonly string[] RitualPrice={
        "泪之聚落要交出全部锭，有定位或保命预留就别押这份",
        "标记的失与得要随机交 2 件自然物，丢不起关键材料就跳过",
        "无效验尸要先过关，再从战后奖励选取"};
    internal static Tuning? Tune(Junction x,bool fragile){
        if(!Black||!x.Current||!x.Live(3)||x.Step(3)>=3||!x.Got("怦然信标")||
            x.Floor is <1 or >6||ChainLocked(x.Run)||Chain(x.Run).Untuned||
            x.Lines.Any(z=>z.Key=="exclusive"))return null;
        bool here=x.Floor==6;
        int first=here?Math.Clamp(x.H.TuningStep,1,4)-1:0;
        bool token=x.Got("源私钥");
        bool check=token&&first>0&&first<3&&!x.H.KeyConfirmed;
        int preference=x.H.Prefer;
        var remain=Enumerable.Range(first,3-first);
        var have=remain.Where(i=>x.Got(RitualParts[i])).ToArray();
        int[] order=fragile?new[]{2,1,0}:new[]{1,2,0};
        var missing=order.Where(i=>i>=first&&!have.Contains(i)).OrderByDescending(i=>preference==i+1).ToArray();
        int use=token&&!check&&missing.Length>0?missing[0]:-1;
        string Plan(int i){
            if(i<first)return "已过，效果以实际交付为准";
            if(have.Contains(i))return "可交原件";
            if(use==i)return "可用源私钥";
            if(check)return "先核钥匙是否还在";
            return here?"缺材料，可跳过":"尚缺";
        }
        string[] rows=Enumerable.Range(0,3).Select(i=>(i==first&&here?"当前  ":"0"+(i+1)+"  ")+
            RitualParts[i]+"  ·  "+Plan(i)+(i<first?"":"  /  "+RitualBenefit[i])).ToArray();
        string lead,advice;
        if(first==3){
            lead="调谐窗口已过";
            advice="先核已交的几项。没交付的按原机制应对，不再安排用钥匙。";
        }else if(missing.Length==0){
            lead=first==0?"三件齐备，别再花私钥":"剩下的材料已齐";
            advice="逐项交付才有削弱，拿到本身不生效。";
        }else{
            int m=missing[0];
            lead=check?"先核源私钥是否还在":preference is >=1 and <=3&&m==preference-1?"按所选优先项留材料":
                m==2?"先看灾厄之口伤害":m==1?"轮换需要待部署区":"保首次危朽";
            advice=(check?"前一步可能已用源私钥，未核实不重复安排。":"")+
               (use>=0?"源私钥只抵一项，留给"+RitualParts[use]+"，"+RitualBenefit[use]+"。":
                    "还缺"+RitualParts[m]+"，交付可"+RitualBenefit[m]+"。");
            if(here&&use>first&&!have.Contains(first))advice+="这一步若用钥匙，后面就不能再用。";
            int cost=missing.FirstOrDefault(i=>i!=use,-1);
            if(!here&&cost>=0)
                advice+="找"+RitualParts[cost]+"时，"+RitualPrice[cost]+"。";
            advice+=here?"只看当前及后面的选项。":"调谐仪式交付才生效。";
        }
        return new(first,have,missing,use,check,lead,advice,rows);
    }
}
