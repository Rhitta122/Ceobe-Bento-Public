// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Bento.Kitchen;

internal static class RecoveryCheck
{
    // These effects have a separately verified continuous-SP term. No hit, kill, or
    // on-deployment gains are treated as continuous regeneration.
    internal static bool Candidate(Benefit x)=>x.Grant==15||
        x.Id is "rogue_3_relic_book_8" or "rogue_5_relic_legacy_53" or "rogue_5_relic_fight_13"||
        x.Parts.Any(p=>p.Effect is "modify_sp_recover[normal]" or "modify_sp_recover[medic]" or "modify_sp_recover[caster]");

    internal static ChoiceEvidence.FirstCast? First(ActorSpec actor,int? slot,bool active,bool deployed,
        bool steady,decimal? remaining,decimal? rate,decimal? deadline,Benefit? selected,
        Influence[] before,Influence[] after)
    {
        if(!active||!deployed||!steady||remaining is not (>0 and <=9999)||rate is not (>=.001m and <=9999)||
            deadline is <0 or >9999||slot is not (>=1 and <=3))return null;
        // The two scenarios must differ by one known continuous effect. Resolve again
        // from this operator's own slot and conditions, never another teammate's.
        bool Unsure(Influence x)=>x.Partial||x.Mode==Channel.Check||x.Amount(Stat.StartSp)!=0||
            x.Amount(Stat.SkillCost)!=0||x.Source.Grant==10||x.Source.Grant==13;
        if(before.Any(Unsure)||after.Any(Unsure)||before.Any(x=>Candidate(x.Source)||x.Amount(Stat.Recovery)!=0))return null;
        var applied=after.Where(x=>Candidate(x.Source)||x.Amount(Stat.Recovery)!=0).ToArray();
        if(applied.Length!=1||!Candidate(applied[0].Source)||selected!=null&&
           (applied[0].Source.Theme!=selected.Theme||applied[0].Source.Id!=selected.Id))return null;
        decimal added=applied[0].Amount(Stat.Recovery);
        if(added<=0||added>9999)return null;
        return ChoiceEvidence.NaturalWindow(actor,slot,remaining,rate,added,deadline,true);
    }
    internal static string Text(ChoiceEvidence.FirstCast pair)
    {
        string Sec(decimal t)=>Delta.Fmt(decimal.Ceiling(t*100)/100);
        string boundary=pair.MeetsNewDeadline switch{
            true=>"    ·    计入后可赶上目标",
            false=>"    ·    未改变能否赶上目标",
            _=>""
        };
        return "自然回技首开    "+Sec(pair.Before)+" → "+Sec(pair.After)+" 秒"+boundary;
    }
}
