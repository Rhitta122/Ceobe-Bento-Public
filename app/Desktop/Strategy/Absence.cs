using System;
using System.Collections.Generic;
using System.Linq;

namespace Bento.Strategy;

// Describes the loss with current skill assignments, before a possible substitute.
// A single bench member must restore all affected needs with one legal skill.
public sealed record Absence(string Id, bool Selected, Role[] Loss, string? Backup, int? Slot)
{
    public bool PreservesCoverage => Loss.Length == 0 || Backup != null;
}

public sealed partial class Roster
{
    public Absence[] CheckAbsences()
    {
        // Keep counts before saturation so removing a redundant provider is free.
        var hard = new int[Needs.Length];
        var soft = new int[Needs.Length];
        foreach (var ability in Before.Skills.Values)
            for (int i = 0; i < Needs.Length; i++)
            {
                int level = Needs[i].Coverage(ability);
                if (level == 2) hard[i]++;
                else if (level == 1) soft[i]++;
            }

        var reserves = members.Where(m => !Before.Skills.ContainsKey(m.Id))
            .OrderBy(m => m.Id, StringComparer.Ordinal).ToArray();
        var result = new List<Absence>(members.Length);
        foreach (var member in members)
        {
            bool selected = Before.Skills.TryGetValue(member.Id, out var leaving);
            if (!selected)
            {
                result.Add(new(member.Id, false, Array.Empty<Role>(), null, null));
                continue;
            }
            bool Reduced(int i, Ability? replacement)
            {
                int removed = Needs[i].Coverage(leaving!);
                int added = replacement == null ? 0 : Needs[i].Coverage(replacement);
                int full = hard[i] - (removed == 2 ? 1 : 0) + (added == 2 ? 1 : 0);
                int possible = soft[i] - (removed == 1 ? 1 : 0) + (added == 1 ? 1 : 0);
                // Conditional skills never add up to continuous coverage.
                return full * 2 + (possible > 0 ? 1 : 0) < Before.Strength[Needs[i].Role];
            }
            int[] weaker = Enumerable.Range(0, Needs.Length).Where(i => Reduced(i, null)).ToArray();
            string? id = null;
            int? slot = null;
            if (weaker.Length > 0)
                foreach (var standby in reserves)
                {
                    var option = standby.Options.OrderBy(a => a.Slot).FirstOrDefault(a => weaker.All(i => !Reduced(i, a)));
                    if (option == null) continue;
                    id = standby.Id;
                    slot = option.Slot;
                    break;
                }
            result.Add(new(member.Id, true, weaker.Select(i => Needs[i].Role).ToArray(), id, slot));
        }
        return result.ToArray();
    }
}
