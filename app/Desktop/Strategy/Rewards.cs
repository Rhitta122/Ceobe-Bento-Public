using System;
using System.Numerics;

namespace Bento.Strategy;

// Relative utility, not a probability. A target flag means "visit and check", never
// "award received". The UI exposes the actual AP, life, coins and hope separately.
public static class Rewards
{
    public static int Value(Expedition e, Place p, Gear via, bool first, int? coins, int? hope, int? life, int? shield, bool occupied)
    {
        int free = (coins ?? 0) - e.Reserve;
        bool poor = hope != null && hope < Math.Max(3, e.SaveHope);
        int risk = Math.Max(e.Risk, life + (shield ?? 0) <= 2 ? 2 : 0);
        if (e.Mode == Intent.Preserve) risk = Math.Min(risk + 1, 3);
        if (e.Mode == Intent.Explore && risk == 1) risk = 0;
        int raw = !first ? 0 : p switch {
            Place.Scout => 5,
            Place.Merchant => free >= 12 ? 15 : free >= 6 ? 9 : free >= 3 ? 4 : 0,
            Place.Parts => free >= 6 ? 8 : e.Parts.Length > 0 ? 4 : 1,
            Place.Hire => free >= 4 ? 6 + 3*risk : 1 + risk,
            Place.Encounter => 4,
            Place.Wish => 11,
            Place.Trade => 7,
            Place.Rest => (risk >= 2 ? 10 : 3) + (e.Vessels && e.Stored > 0 && !poor ? 6 : 0),
            Place.Dispatch => poor ? 9 : 4,
            Place.Portal => e.Parts.Length > 0 && risk < 2 ? 4 : 0,
            Place.Destiny => 1,
            Place.Fight => 8 + (poor ? 2 : 0) - 4*risk,
            Place.Stronghold => 11 - 6*risk,
            Place.Elite => 13 - 7*risk,
            Place.Duel => 9 - 6*risk,
            Place.UnknownFight => -1 - 4*risk,
            Place.UnknownEvent => -1,
            Place.Fog => -2 - 2*risk,
            _ => 0
        };
        // Only compare known, affordable opportunities. Policy charges have
        // already been paid for this step. Never value a reroll as an acquisition.
        if(e.Preparing&&first&&!occupied&&via!=Gear.Express&&risk<2&&e.Priority==0&&
           !e.Reroll&&e.Mode==Intent.Balance&&hope!=null&&e.Hope!=null){
            int liquid=Math.Min(e.Coins??0,coins??0)-e.Reserve;
            if(p==Place.Rest&&e.Vessels&&e.Stored>0&&!poor&&hope>e.SaveHope)raw+=2;
            else if(p==Place.Merchant&&liquid>=6&&!poor&&e.MissingShopSlots==0)raw+=2;
            else if(p==Place.Dispatch&&poor)raw+=1;
        }
        if (first && occupied) raw -= 3 + 4*risk;
        if (via != Gear.Walk)
        {
            if (first && !occupied)
            {
                if (p == Place.Trade && e.BonusTrade) raw += 13;
                if (p == Place.Wish && e.BonusWish) raw += 7;
                if (p == Place.Rest && e.BonusRest) raw += 5;
                if (p.IsCombatLanding() && e.BonusCombat) raw += 4;
            }
            if (first && p == Place.Scout && e.BonusScout) raw += 5;
            raw -= via switch {
                Gear.Spring => 0, Gear.Jet => 6, Gear.Principle or Gear.Steering => 4,
                Gear.Seat or Gear.Express or Gear.Tendril => 3, _ => 2
            };
            if (via == Gear.Snow && e.Hope != null) raw += poor ? 5 : 2;
            if (via == Gear.Tendril) raw += 3;
        }
        return raw;
    }

    public static int Exit(Expedition e, Place p, int energy, int? hope, int? coins, bool crossingLeft)
    {
        if (!p.IsExit()) return 0;
        // Only the departure score sees this conversion. The voucher screen
        // still has the pre-exit balance, even if the two numbers look full.
        int convert = Math.Max(0, energy);
        bool needsHope = hope != null && hope < Math.Max(3, e.SaveHope);
        int end = p switch {
            Place.Shortcut => 6 + energy * 3,
            Place.Exit => (e.Difficulty is >= 0 and < 16 ? 3 : 0)
                + (e.Stored > 0 ? Math.Min(3,e.Stored)*(hope is > 0 ? 4 : 1) : 0)
                + convert * (needsHope ? 4 : 2),
            _ => convert * (needsHope ? 4 : 2)
        };
        if (e.NeedCrossing && crossingLeft) end += 11;
        if (e.Reserve > 0 && coins != null) end -= Math.Clamp(e.Reserve - coins.Value, 0, 30)*3;
        return end;
    }

    public static int Objectives(Expedition e, int targets) => BitOperations.PopCount((uint)(e.Priority & targets));
}
