// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Ahead=Bento.Strategy.SquadHorizon;
using K=Bento.Strategy.SquadHorizon.Kind;
using HB=Bento.Strategy.HopeBudget;
namespace Tide;

internal static partial class LunchCoach
{
    // Hope awards grow both counters. A restoration, an override, and an unspent
    // voucher are not an award. Keep the two mutually exclusive choices separate.
    internal sealed record Branch(int Start,int? Limit,int Route,int Entry,int Hard,int? Price)
    {
        internal int Landing=>Start+Route+Entry;
        internal int After=>Landing+2;
        internal int? Ceiling=>Limit+Route+Entry+2;
        internal int Free=>Math.Max(0,After-Hard);
        internal int? Need=>Price is int ask?Math.Max(0,ask-Free):null;
        internal int? Before=>Price is int ask?Math.Max(0,ask-Math.Max(0,Landing-Hard)):null;
        internal bool Threshold=>Before>0&&Need==0;
        internal string At(int value)=>Limit==null?value.ToString():value+"/"+(Limit.Value+value-Start);
    }
    internal static string StayOption()=>Black?"休息":Catalog.Sui?"仅听导引":Catalog.Sarkaz?"留意当下":"咨询当地土著";

    internal static int? ObservedCeiling(Run r)=>Hope(r)==Stat(r,"希望")?Stat(r,"希望",true):null;

    internal static bool Ordinary(Run r)
    {
        if(r.Done||VerifyFirst(r)||ChainLocked(r)||r.Floor<1)return false;
        if(Catalog.Sami&&r.BossGoal=="3"&&!Carry(r,"路网"))return false;
        if(Catalog.Sui&&(r.Floor>8||Carry(r,"无封长盒")&&!Carry(r,"云与漆")))return false;
        if(Black){
            var state=Chain(r);
            if(state.Conflict||state.Third&&!state.Beacon&&!state.Sent)return false;
        }
        return !EndingRoute.Pending(r,r.Floor).Any(q=>q.Now.Accept("先行一步"));
    }

    internal static Branch? CompareBranch(Run r,int? price,int moved)
    {
        if(price is <0 or >12||moved<0||moved>64||moved%2!=0||moved!=0&&!Black||
           !Ordinary(r)||Hope(r) is not int now||now is <0 or >999)return null;
        int entry=Catalog.Sarkaz&&r.Sarkaz?.ScoutHope==true?1:0;
        return new(now,ObservedCeiling(r),moved,entry,Math.Clamp(Read(r).ReserveHope,0,999),price);
    }

    // Only the first shop before another settlement can share the projected
    // balance. A voucher, purchase or return on the next floor is not prepaid.
    internal static string? ShopHope(Run r,IReadOnlyList<Ahead.Stop> road)
    {
        if(r.Done||ChainLocked(r)||VerifyFirst(r)||Hope(r) is not int h||h is <0 or >999||
            Catalog.Sui&&(r.Floor>8||ResetAt(r)==Window.Considering))return null;
        int snow=0;
        bool sent=false;
        foreach(var n in road){
            if(n.Exposed||n.NoOutlook||n.TravelAward is not (0 or 2)||!Black&&n.TravelAward!=0)return null;
            snow+=n.TravelAward;
            if(n.Type==K.Choice&&n.Name=="经过")continue;
            if(n.Type==K.Send&&!sent){sent=true;continue;}
            if(n.Type!=K.Shop)return null;
            if(sent){
                if(CompareBranch(r,null,snow) is not {} plan)return null;
                int withCrew=Math.Max(0,plan.Landing-plan.Hard);
                return "派人可用 "+withCrew+"，不派可用 "+plan.Free+" 希望。";
            }
            if(snow==0)return null;
            return "融雪到账后，可用 "+Math.Max(0,h+snow-Math.Clamp(Read(r).ReserveHope,0,999))+" 希望。";
        }
        return null;
    }

    internal static string RestLine(Branch plan)
    {
        string entry=plan.Entry==1?"已点未来遐想，进格 +1。":"";
        string left=plan.Limit==null?"，上限待核":"";
        return entry+"选「"+StayOption()+"」得 2 希望，"+plan.At(plan.Landing)+" → "+plan.At(plan.After)+left+"。";
    }

    // A target estimate is a separate expense. It must fit above, never replace,
    // the player's reserve. No ticket is generated or charged by this preview.
    internal sealed record Trail(int? Ask,bool Lure,string Now,string Choice,string Verdict,string Next,Branch? Plan,bool Interactive=false,bool Ready=false);
    internal static Trail? TrailHope(Run r,Field f,Ahead.Look look,int? manual)
    {
        if(r.Done||ChainLocked(r)||VerifyFirst(r)||look.Steps.Length==0||manual is <0 or >12||
           Hope(r) is not int h||h is <0 or >999)return null;
        int hard=Math.Clamp(Read(r).ReserveHope,0,999);
        int free=Math.Max(0,h-hard);
        int? cap=ObservedCeiling(r);
        string now="现在 "+h+(cap!=null?"/"+cap:"")+"   ·   留 "+hard+"   ·   可用 "+free;
        var first=look.Steps[0].Node;
        var known=look.Steps.TakeWhile(s=>s.Node.Type!=K.Check&&s.Node.Type!=K.Goal&&
            !s.Node.Exposed&&!s.Node.NoOutlook).Select(s=>s.Node).ToArray();
        var open=known.SkipWhile(n=>n.Name=="经过"&&n.Type==K.Choice).FirstOrDefault();
        if(Catalog.Sui&&r.Floor>8)
            return new(null,false,now,"","","残识先核对烛火、生命和伺烛客，别在这里套用普通招募价格。",null);
        if(open==null)
            return new(null,false,now,"","",first.Exposed?"生命余量偏低，先保眼前生存。":first.Type==K.Goal?"先办结局前置，不把同格的其他收益算进来。":"先核当前位置、连线与状态，不预支下一格。",null);
        bool stay=open.Type==K.Send;
        int moves=known.TakeWhile(n=>n!=open).Append(open).Sum(n=>n.TravelAward);
        if(!Black&&moves!=0||moves is <0 or >6||moves%2!=0)return null;
        var branch=stay?CompareBranch(r,manual,moves):null;
        if(stay&&branch==null)return new(null,false,now,"","","先核实结局、入卷等选项，不能与补希望兼得。",null);
        bool guard=f.Prep?.GuardRoad==true||Life(r) is not >3||f.Active.Length==0;
        bool cat=!guard&&r.Difficulty>=0&&Seeking(r,f)&&f.Prep is {Certain:true,Gap:Role.None or Role.Reach or Role.Burst or Role.Arts}&&CatPrice(r,f)!=null;
        int? ask=manual??(cat?CatPrice(r,f):null);
        bool named=manual==null&&ask!=null&&cat;
        if(branch!=null)branch=branch with{Price=ask};
        string focus=named?"酒神首招估价":"目标试价";
        int net=h+moves;
        string path=moves>0?"融雪移动 +"+moves+"，到格 "+net+"。":"";
        string choice=path+(branch!=null?RestLine(branch):"");
        int possible=branch?.After??net;
        int available=Math.Max(0,possible-hard);
        string verdict="";
        if(ask is int price&&HB.Account(possible,hard,price,new()) is {} bill){
            string cost=focus+" "+price+"。";
            string payment=bill.Allowed?"付后余 "+bill.Left+(hard>0&&bill.Left>=hard?"，守住预留":""):
                "还差 "+(price-available)+(possible>=price?"，硬付会动用预留":"");
            verdict=cost+(possible!=h?"若到账，可用 "+available+"，":"")+payment+"。";
            if(branch is {Threshold:true})
                verdict=cost+"若派人还差 "+branch.Before+"。不派可用 "+available+"，付后余 "+bill.Left+"。";
            if(price==0)verdict=cost+"免希望仍占一张券，先核人选和编队位。";
        }else if(possible!=h)verdict="若到账，可用 "+available+" 希望。";
        string next=guard?"先保眼前战力，核实接线和治疗。":
            named?"等辅助券实价，精一二技能可诱导木裂。":"看到券面再按实价比较。";
        if(stay){
            var later=look.Steps.SkipWhile(s=>s.Node!=open).Skip(1).FirstOrDefault()?.Node;
            if(later?.Type==K.Goal)next="下一步先核结局条件，不为招募改道。";
            else if(guard||later?.Type is K.Hard or K.Fight)
                next="先保下一战的接线、对空和治疗。归队奖励现在不能花。";
            else if(later?.Type==K.Check)next="后面还没看清，不把隐藏格当成招募券。";
            else if(later?.Type==K.Shop)next="到店先核锭价。买券和招人分两笔，券面还没确定。";
            else if(branch is {Before:0}&&ask>0)next="希望已够。若后路安全，可比较派替补进阶。";
        }
        if(Catalog.Sui&&open.Name=="指点迷津")
            next=GardenStash.Current(r).Any(s=>GardenStash.Present(r,s))?
                "有留存券，特别招募通常少花 2。试填折后价，别再扣一次。"+GardenStash.Brief(r):
                "没登记留存券，不能把减费当作已到手的希望。";
        if(Black&&open.Name is "险路尽头" or "险路小径" or "险路恶敌")
            next=open.Name=="险路尽头"?"先按到达时的希望用留存券。剩余行动力离开后再转。":
                open.Name=="险路小径"?"小径带走剩余行动力，本层不能用留存券。":"先过关，剩余行动力后转希望。";
        if(Catalog.Sui&&ResetAt(r)==Window.Considering)next+=" 点墨会清空希望，先核对取得顺序。";
        return new(ask,named,now,choice,verdict,next,branch,true,ask==null||available>=ask);
    }
}
