// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // Nothing here spends a voucher or mutates a run. An unassigned bag entry might
    // already have fired in the game. Compare alternatives without resolving that fact.
    internal sealed record GiftRecipient(string Name,string Verb,int Grade,string Caution){
        internal bool Clear=>Caution.Length==0;
    }
    internal sealed record SkillCost(string Name,int Slot,string Release,string Pay,string Warning);

    internal static int? SnackCost(Power? power,Activation activation)
    {
        if(activation is not (Activation.Manual or Activation.Automatic)||
            power is not {total:>0 and <=9999,type:"INCREASE_WITH_TIME" or "INCREASE_WHEN_ATTACK" or "INCREASE_WHEN_TAKEN_DAMAGE"})return null;
        // Round at this effect. Other discounts cannot be combined without their order.
        return (power.total*4+2)/5;
    }

    internal static SkillCost[] GiftSkills(GiftRecipient who)
    {
        if(!who.Clear||who.Grade is <0 or >2||!People.Value.TryGetValue(who.Name,out var unit))return Array.Empty<SkillCost>();
        var result=new List<SkillCost>();
        for(int i=0;i<unit.skills.Length;i++){
            var k=unit.skills[i];if(k.phase>who.Grade)continue;
            var mode=TriggerFor(k.key);
            string Cost(Power? p,string level)=>SnackCost(p,mode) is int c?level+" "+p!.total+" → "+c:"";
            var price=string.Join("   /   ",new[]{Cost(k.l7,"7级"),who.Grade==2?Cost(k.m3,"专三"):""}.Where(t=>t.Length>0));
            string release=mode switch{
                Activation.Passive=>"被动",Activation.Manual=>"手动 → 尝试自动",Activation.Automatic=>"原为自动",_=>"触发待核"
            };
            string warning=(who.Name,i+1) switch{
                ("阿消",2)=>"要等重敌走到坑边再推时，提前开可能错过位置。",
                ("酒神",2)=>"改变预热，召唤的落点和时机仍要自己选。",
                ("酒神",3)=>"要卡首领窗口时，留意提前开技。",
                ("死芒",2)=>"先对照接敌时间，别把更早开当作多打一轮。",
                _=>""
            };
            if(price.Length==0)price=mode==Activation.Passive?"不计技力折扣":"无可靠消耗值";
            result.Add(new(k.name,i+1,release,price,warning));
        }
        return result.ToArray();
    }

    internal static GiftRecipient PresentGift(Quote q)
    {
        string why=q.Verb=="应急"?"应急雇佣，先在局内确认是否生效":
            q.Returning?"离队后重招，先核归属":
            q.Ticket.Temporary||q.Verb=="临招"?"临时招募，先核归属":
            !q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||q.Result.Status is Actionability.Invalid or Actionability.OffTeam?
                "先核本券资格和出战条件":
            q.Verb is not ("首招" or "进阶" or "直升")?"先核实际动作":"";
        return new(q.Name,q.Verb,q.Grade,why);
    }

    internal static GiftRecipient? LaterGift(Run r,string name)
    {
        if(!Black||!BG.Actors.TryGetValue(name,out var a)||a.loan||r.Done||ChainLocked(r)||VerifyFirst(r))return null;
        var prev=BG.Members(r).FirstOrDefault(k=>BG.Identity(k)==BG.Identity(name));
        if(prev==null)return new(name,"假设首招",Math.Min(1,BG.Top(a)),"");
        if(prev!=name||BG.Top(a)!=2||BG.Rank(r,name)!=1||!BattleAllowed(r,name)||OneBattle(r,name)||CanRehire(r,name))return null;
        return new(name,"假设进阶",2,"");
    }
    // Compare one still-unassigned gift. A displayed phase says which skills
    // are available, never which skill the player will equip in the next fight.
    internal static string SpeedGift(GiftRecipient who)
    {
        const string check="先核技能和出手条件，固定间隔的效果另算。";
        if(!Black||!who.Clear||who.Grade is <0 or >2||!People.Value.TryGetValue(who.Name,out var unit))return check;
        var ready=unit.skills.Select((skill,i)=>(skill,slot:i+1)).Where(t=>t.skill.phase<=who.Grade).ToArray();
        if(ready.Length==0)return check;
        bool Has(string key)=>ready.Any(t=>t.skill.key==key);
        if(who.Name=="遥"&&Has("skchr_haruka_2"))
            return "若带二技能，治疗时受疗者身边有敌人才有法伤收益。攻速不加快自动充能，第二次开技才常驻。";
        if(who.Name=="古米"&&Has("skchr_sunbr_1"))
            return "备用军粮靠自动充能。若要更快攒出下一份治疗，先看回技，攻速帮不上。";
        if(unit.branch=="summoner")
            return "先看本人能否持续出手。若靠召唤物输出，还要另核它们能否获得攻速。";
        string Slots(string kind)=>string.Join("、",ready.Where(t=>t.skill.l7?.type==kind&&
            (who.Grade<2||t.skill.m3==null||t.skill.m3.type==kind)).Select(t=>t.slot));
        string attack=Slots("INCREASE_WHEN_ATTACK"),time=Slots("INCREASE_WITH_TIME"),hurt=Slots("INCREASE_WHEN_TAKEN_DAMAGE");
        if(attack.Length>0)return "带 "+attack+" 技能时，能连续打到敌人才有更多攻回机会。"+(time.Length>0?"自动回复的技能另算。":"留意接敌空档。");
        if(hurt.Length>0)return "带 "+hurt+" 技能时靠受击回技。先看能否接敌，攻速不能替代受击。";
        if(ready.All(t=>t.skill.l7?.type=="INCREASE_WITH_TIME"&&
            (who.Grade<2||t.skill.m3==null||t.skill.m3.type=="INCREASE_WITH_TIME")))return "自动回复不随攻速加快。先看能否持续普攻或治疗，固定间隔的效果另算。";
        return check;
    }

    internal static string GiftEffect(int code)=>code switch{
        9=>"攻速 +50。先看需要持续普攻或靠攻击回技的人。",
        10=>"攻击 +100%，攻速 +50。技能禁用，自动技能也不能开。靠关键技能过关的人先避开。",
        11=>"首次部署时攻击 +50%。撤退再上不能按首放算。",
        12=>"攻击 +120%，攻速 −50。清杂、连续命中或靠攻击回技可能变慢。",
        13=>"技力需求降 20%，满足条件会尝试自动开。需要手动留技时要慎选。",
        14=>"攻击范围内的干员每 3 秒获 1 技力。看部署朝向和覆盖，不能算成落地就有。",
        _=>"请核实藏品说明。"
    };
    internal static string GateGift(Quote q,GiftRecipient who,Run run,bool last){
        if(!who.Clear)return who.Caution+"，不推定接手。";
        if(q.Result.Status==Actionability.CannotPay)return "希望不足，别把这次试算当作已能招募。";
        if(!q.Quoted||q.Price==null)return "先核招募还是进阶，再按画面实价决定。";
        if(q.Price>FreeHope(run))return "会动用手动预留。先保预留，再选人。";
        if(q.Result.Status==Actionability.Verify||Hope(run)==null&&q.Price>0)return "希望或条件待核，先不要算到这人身上。";
        if(q.Result.Loses.Length>0)return "先补回"+Join(q.Result.Loses)+"，别为一件藏品丢掉必要位置。";
        string fee=q.Price==0?"0 希望也可能用掉机会。":"";
        if(q.Spend&&q.Result.Improves.Length>0)return fee+"眼前能补"+q.Gains()+"，急需时先保本战。";
        return fee+(last?"末券只看眼前收益和副作用。":"若能稳住本战，可先留给更合适的人。");
    }

    internal static string VoucherTerms(Run r,Quote q)
    {
        if(r.Done||!q.Fits||!q.Result.Bid.Eligible||q.Result.Status is Actionability.Invalid or Actionability.OffTeam||
            !BG.Actors.TryGetValue(q.Name,out var a)||a.stars<4||q.Ticket.Temporary||a.loan||q.Ticket.AdvanceOnly||q.Returning)return "";
        int star=a.stars;
        string rate="";
        if(Catalog.Sami){
            var discount=SnowRate(r,star);
            if(discount.Caption=="")return "";
            if(q.Own)return "进阶不再扣首招优惠。";
            if(discount.Cut==null)return q.Quoted?"多项首招优惠，按实价，不重复加减。":"多项首招优惠，先核券面，不猜叠加。";
            rate=discount.Caption+" · 首招减 2";
        }else if(Catalog.Sarkaz&&star>=5){
            var flags=new SarkazEffects(r,r.Floor);
            bool letter=star==6&&flags.Has("人事部密信");
            bool oath=flags.Has("奎萨图什塔允诺");
            if(!letter&&!oath)return "";
            if(q.Own&&letter&&!oath)return "人事部密信只减首招，进阶不减。";
            bool free=q.Own&&(SarkazData.Attributes.Value.GetValueOrDefault(flags.Settings.BandId)?.desc??"").Contains("进阶干员不消耗希望");
            if(free)return "分队免进阶，按本次实价，不再加减。";
            rate=(q.Own?"进阶":"首招")+(letter&&!q.Own?" · 密信减 2":"")+(oath?" · 允诺加 1":"");
        }else return "";
        if(q.Quoted)return rate+"。按实价，不重复加减。";
        return q.Price.HasValue?rate+"，已计入估价。":rate+"，请核实价。";
    }
}
