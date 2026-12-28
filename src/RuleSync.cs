namespace OwnedLoot;

/// <summary>LazyLoot's item rule list, reduced to what syncing needs.</summary>
public interface IRuleList
{
    IReadOnlyList<Rule> Read();
    void Add(uint id, int rollRule);

    /// <summary>Changes the first rule for each id, which is the one LazyLoot uses.</summary>
    void SetRules(IReadOnlySet<uint> ids, int rollRule);

    /// <summary>Removes the first rule for each id.</summary>
    void Remove(IReadOnlySet<uint> ids);
}

public readonly record struct Rule(uint Id, bool Enabled, int RollRule);

public readonly record struct SyncResult(int Added, int Removed, int Updated)
{
    public bool Changed => Added + Removed + Updated > 0;
}

/// <summary>
/// Brings LazyLoot's rules in line with what is owned, touching only rules this plugin created.
/// A rule of ours that the player has since switched off or changed becomes theirs and is left alone.
/// </summary>
public static class RuleSync
{
    public const int DoNothing = 0;
    public const int Pass = 5;

    public static SyncResult Apply(
        IRuleList list, IReadOnlySet<uint> owned, HashSet<uint> managed, int managedValue, int skipRule)
    {
        var existing = new HashSet<uint>();
        var ours = new HashSet<uint>();

        foreach (var rule in list.Read())
        {
            // LazyLoot uses the first rule for an id, so that is the one that counts here too.
            if (existing.Add(rule.Id) && managed.Contains(rule.Id) && rule.Enabled && rule.RollRule == managedValue)
                ours.Add(rule.Id);
        }

        var stale = ours.Where(id => !owned.Contains(id)).ToHashSet();
        if (stale.Count > 0)
            list.Remove(stale);
        ours.ExceptWith(stale);

        var updated = 0;
        if (managedValue != skipRule && ours.Count > 0)
        {
            list.SetRules(ours, skipRule);
            updated = ours.Count;
        }

        var added = 0;
        foreach (var id in owned.Order())
        {
            if (existing.Contains(id))
                continue;
            list.Add(id, skipRule);
            ours.Add(id);
            added++;
        }

        managed.Clear();
        managed.UnionWith(ours);
        return new SyncResult(added, stale.Count, updated);
    }
}
