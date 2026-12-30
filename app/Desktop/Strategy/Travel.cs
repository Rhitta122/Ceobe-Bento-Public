using System;
using System.Collections.Generic;
using System.Linq;

namespace Bento.Strategy;

// A board is an observation. Never add a road just because two cells touch.
public enum Place
{
    Fog, UnknownFight, UnknownEvent, Clear, Fight, Elite, Stronghold, Duel,
    Encounter, Merchant, Parts, Hire, Scout, Rest, Tunnel, Wish, Trade, Dispatch,
    Portal, Destiny, Exit, Shortcut, Guardian, UnconfirmedExit
}

public enum Gear
{
    Walk = 0, Wheels, Prosthesis, Engine, Spring, Cushion, Suit, Randomizer,
    Jet, Snow, Tendril, Principle, Remote, Seat, Steering, Horn, Express
}

public enum Intent { Balance, Preserve, Explore, Rush, Pursuit }
public enum Toll { None, Coin, Shield, Life, Appraisal }

public sealed record Cell(int Row, int Column, Place Type,
    bool Done = false, bool Occupied = false, bool Affected = false, bool Source = false,
    int Target = 0, int Bonus = 0);

public sealed record Road(int From, int To, bool BothWays = true);
public sealed record Stock(Gear Type, int Left);

public sealed record Expedition
{
    public Cell[] Cells { get; init; } = Array.Empty<Cell>();
    public Road[] Roads { get; init; } = Array.Empty<Road>();
    public Stock[] Parts { get; init; } = Array.Empty<Stock>();
    public int Here { get; init; }
    public int Floor { get; init; }
    public int? Energy { get; init; }
    public int? Coins { get; init; }
    public int? Hope { get; init; }
    public int? HopeCap { get; init; }
    public int? Life { get; init; }
    public int? Shield { get; init; }
    public int Reserve { get; init; }
    public int SaveHope { get; init; }
    public int Stored { get; init; }
    internal bool Preparing { get; init; } // Confirmed need, never an assumed voucher.
    public int MissingShopSlots { get; init; } // Actual lost columns in marked shops, never debited as coins.
    public int Risk { get; init; } // 0 ready, 1 watch, 2 weak, 3 critical.
    public int Drain { get; init; }
    public int Priority { get; init; } // bit mask of active tasks, not evidence of completion.
    public int Difficulty { get; init; } = -1;
    public bool Rescue { get; init; }
    public bool NeedCrossing { get; init; }
    public bool Vessels { get; init; }
    public bool Civilization { get; init; }
    // Clearing the source refunds energy even before the squad upgrade.
    // The separate upgrade protects against movement losses only.
    public bool PolicyExempt { get; init; }
    public bool LastFree { get; init; }
    public bool Breaks { get; init; }
    public bool Reroll { get; init; }
    public bool Overloaded { get; init; }
    public bool Refuge { get; init; }
    public bool BonusTrade { get; init; }
    public bool BonusWish { get; init; }
    public bool BonusRest { get; init; }
    public bool BonusCombat { get; init; }
    public bool BonusScout { get; init; }
    public bool BonusCoin { get; init; }
    public Toll Charge { get; init; }
    public Intent Mode { get; init; }
}

public enum Stop { None, Depart, Carry, Fight, Pursuit, Scout, Hint, AlreadyThere, Overload, Unknown, BadMap }
public sealed record Move(int From, int To, int Land, int Slot, Gear Via, int Price, int Restore,
    int Energy, int? Coins, int? Hope, int? Life, int? Shield, int Delta, int Targets,
    bool First, bool Uncertain, Place Kind);

public sealed record Journey(Stop End, Move[] Steps, int Score, int Targets, int Fog, int Fights)
{
    public bool ReachesExit => End is Stop.Depart or Stop.Carry or Stop.Fight;
    public int? EndEnergy => Steps.Length == 0 ? null : Steps[^1].Energy;
}

public sealed record Advice(Journey Best, Journey? Alternative, bool Limited, int Expanded, string Message);

public static class Travel
{
    public static bool IsExit(this Place k) => k is Place.Exit or Place.Shortcut or Place.Guardian;
    public static bool IsShop(this Place k) => k is Place.Merchant or Place.Parts;
    public static bool IsBattle(this Place k) => k is Place.Fight or Place.Elite or Place.Stronghold or Place.Duel or Place.Guardian;
    // A duel can mean a fight for the roster, but its map marker is an event.
    public static bool IsCombatLanding(this Place k) => k is Place.Fight or Place.Elite or Place.Stronghold or Place.Guardian;
    public static bool IsUncertain(this Place k) => k is Place.Fog or Place.UnknownEvent or Place.UnknownFight or Place.UnconfirmedExit;
    public static bool CanRevisit(this Place k) => k.IsShop() || k is Place.Exit or Place.Shortcut or Place.Tunnel or Place.Destiny;
    public static bool IsOrdinaryEvent(this Place k) => k is Place.Encounter or Place.Merchant or Place.Parts or Place.Hire or Place.Scout
        or Place.Rest or Place.Tunnel or Place.Wish or Place.Trade or Place.Dispatch or Place.Portal or Place.Destiny;
    public static int Capacity(Gear g) => g switch {
        Gear.Engine or Gear.Principle => 3,
        Gear.Cushion or Gear.Suit or Gear.Tendril or Gear.Steering => 2,
        >= Gear.Wheels and <= Gear.Express => 1, _ => 0
    };

    public static bool CanJump(Gear g, Cell from, Cell to, Place effective)
    {
        long x = Math.Abs((long)from.Column - to.Column), y = Math.Abs((long)from.Row - to.Row);
        if (x + y == 0) return false;
        return g switch {
            Gear.Wheels => (x == 0 || y == 0) && x+y <= 2,
            Gear.Prosthesis or Gear.Engine or Gear.Remote => x <= 1 && y <= 1,
            Gear.Spring or Gear.Cushion => x+y <= 2,
            Gear.Suit => (x == 0 || y == 0) && x+y <= 3,
            // A random destination must never be used as an edge in a guaranteed path.
            Gear.Jet or Gear.Principle => true,
            // The landing icon and the action on arrival are different. Only this
            // occupied event has a confirmed Snow landing. Keep the hostile encounter.
            Gear.Snow => effective.IsOrdinaryEvent() || effective is Place.Clear or Place.Duel or Place.Exit or Place.Shortcut
                || effective==Place.UnknownFight && to is {Type:Place.Dispatch,Occupied:true,Done:false},
            Gear.Tendril => effective.IsShop(),
            Gear.Seat => effective.IsExit(),
            Gear.Steering => x == 0 || y == 0,
            Gear.Horn => x+y <= 2 && effective.IsCombatLanding(),
            Gear.Express => effective == Place.Encounter,
            _ => false
        };
    }

    public static int Price(Gear gear, int left, bool lastFree) =>
        gear is Gear.Spring or Gear.Randomizer or Gear.Jet or Gear.Remote ||
        (gear != Gear.Walk && left == 1 && lastFree) ? 0 : 1;

    public static bool CanCross(Gear g) => g is Gear.Principle or Gear.Jet;
    public static int? Gain(int? value, int amount, int? cap = null) =>
        value == null ? null : Math.Clamp(value.Value + amount, 0, cap ?? 10000);

    public static int Strength(int? life, int? shields, int available, bool sustain, bool holds, bool reaches)
    {
        if (life is <= 0 || life + (shields ?? 0) <= 2 && (!sustain || !holds)) return 3;
        int lacks = (sustain ? 0 : 1) + (holds ? 0 : 1) + (reaches ? 0 : 1);
        if (available == 0) return life is <= 2 ? 3 : 2;
        if (lacks >= 2 || life + (shields ?? 0) <= 3 || available <= 2) return 2;
        return lacks > 0 || life == null || life + (shields ?? 0) <= 5 ? 1 : 0;
    }
}
