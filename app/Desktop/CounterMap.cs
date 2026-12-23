// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Hop=Bento.Strategy.SquadHorizon.Stop;
using K=Bento.Strategy.SquadHorizon.Kind;
namespace Tide;

internal static partial class LunchCoach
{
    internal static bool Seeking(Run r,Field v)
    {
        if(r.Done||v.Prep is not {CanGuide:true} look||look.Gap==Role.None&&Lure(r,v,look) is not {Search:true}||
           Life(r) is not >0||Hope(r)==null||v.Plan.Limited||v.TeamOnly||VerifyFirst(r)||ChainLocked(r))return false;
        // Side areas are not next floors. No assumption about access to a
        // roster in a separate arena, or the odds of getting a desired class.
        if(Catalog.Sui&&(r.Floor>8||v.Target?.name is "谋岁者" or "末狩")||
           Catalog.Sarkaz&&r.Floor>=9||Catalog.Sami&&r.Floor==8)return false;
        if(v.Target!=null&&v.Target.floors.Length!=0&&v.Target.floors.Max()<r.Floor)return false;
        return r.Floor>=1;
    }

    internal static string? CounterPath(Run r,Field v,IEnumerable<Hop> path)
    {
        if(v.Prep is not {} p||r.Done||ChainLocked(r)||VerifyFirst(r))return null;
        return CounterFrom(r,p,Horizon(r,v,path),v);
    }
    internal static string? CounterFrom(Run r,Pursuit p,SquadHorizon.Look look,Field? actual=null)
    {
        var pending=look.Steps;
        if(pending.Length==0)return null;
        string need=Title(p.Gap);
        string label=p.Label+"  ·  ";
        if(p.State!="")return label+p.State;
        if(p.GuardRoad)return label+"先过眼前战。补齐接线和续航前，不为找券绕去紧急。";
        if(actual!=null&&Lure(r,actual,p) is {Search:true}&&p.Gap is Role.None or Role.Reach or Role.Burst or Role.Arts){
            if(pending[0].Node.Type==K.Check)return label+"先看清 "+pending[0].Node.At+"，不预支未明的辅助券。";
            if(pending[0].Node.Type==K.Goal)return label+"先核结局前置，再考虑辅助券。";
            if(pending[0].Node.Exposed)return label+"先保眼前生存，别为辅助券绕险路。";
            if(pending[0].Node.Type==K.Send){
                if(p.Certain&&!pending[0].Node.NoOutlook&&r.Difficulty>=0&&Seeking(r,actual)&&
                   CatPrice(r,actual) is int plan&&CompareBranch(r,plan,0) is {Threshold:true})
                    return label+"不派人补 2 后可留够酒神"+(SnowRate(r,6).Cut>0?"折后首招 ":"标准首招 ")+plan+" 希望。保住对空，见到辅助券再核价。";
                return label+"派遣别抽空治疗或对空，核实回归时间再找辅助券。";
            }
            if(pending[0].Node.Type!=K.Shop||p.Gap==Role.None){
                string keep=CatPrice(r,actual) is int ask?(SnowRate(r,6).Cut>0?"折后首招先试留 ":"标准首招先试留 ")+ask+" 希望，实价另核。":"先核希望和实价。";
                return label+"沿途留意辅助券的酒神。"+keep+"别为赌券绕险路。";
            }
        }
        if(p.Gap==Role.None&&AtCore(p)&&actual!=null&&pending[0].Node is {Exposed:false} node&&
           node.Type is not (K.Check or K.Goal or K.Send)&&CoreAdvice(r,actual,p) is {Length:>0} note)
            return label+note+" 按当前路线走，不专门绕路。";
        if(p.Gap==Role.None)return label+"对策已有分工，优先走前置，现有核心不轻易派走。";
        string choice="";
        foreach(var step in pending){
            var n=step.Node;
            if(n.Type==K.Check)return label+n.At+" 先看清再排。不把未明格当成"+TicketFor(p.Gap)+"券。";
            if(n.Type==K.Goal)return label+n.At+" 先核对结局前置，之后再补"+need+"。";
            if(n.Exposed)return label+n.At+" 后生命余量偏低，先保生存。";
            if(n.Type==K.Shop&&!r.MerchantGone){
                if(choice!="")return label+"过「"+choice+"」后重读余额和预留，再到 "+n.At+" 行商看能否补"+need+"。";
                int? free=step.Ceiling;
                if(free==null)return label+"先核对 "+n.At+" 行商沿途扣费、结局交付和余额，不预支取款。";
                if(free<3)return label+n.At+" 先留钱，别为找"+need+"透支硬预留。";
                return label+n.At+" 行商购物至多 "+free+" 锭，先查能补"+need+"的商品。没有合适的就留钱，刷新后重看。";
            }
            if(n.Type==K.Recruit)return label+n.At+" 只按本战补位。应急人手不抵后续"+need+"。";
            if(n.Type==K.Send)return label+n.At+(FreeHope(r) is <3?
                " 优先核对能否不派人补希望，别把结局选项交掉。":" 先留住"+need+"人手，核实归队时间再派遣。");
            if(Black&&Read(r).Saved>0&&(n.Name=="险路尽头"||n.Type==K.Camp&&Read(r).Vessels))
                return label+n.At+" 先看留存的 "+Read(r).Saved+" 张券有没有"+TicketFor(p.Gap)+"。取出后不能再存，按当前希望比较。";
            if(Catalog.Sui&&n.Name=="指点迷津")
                return label+n.At+" 核对伺烛客资格，别把沿途人手直接算进残识。";
            if(n.Type is K.Hard or K.Fight)return label+n.At+" 战前核实"+need+"由谁接，"+(p.Gap==Role.Relief?"替身不能换线，打完看特种或先锋实券。":"打完再看实际奖励。");
            if(n.Type==K.Choice&&n.Name!="经过")choice=n.Name;
        }
        return label+"这段没有确认的补位点。先给"+need+"留希望，遇到"+TicketFor(p.Gap)+"券再算。";
    }
}
