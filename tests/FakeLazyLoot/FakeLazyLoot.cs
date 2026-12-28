// Stands in for LazyLoot in tests: same names, shapes and visibility as the parts Owned Loot reaches for.
namespace LazyLoot;

public enum RollResult { UnAwarded = 0, Needed = 1, Greeded = 2, Passed = 5 }

public class CustomRestriction
{
    public uint Id { get; set; }
    public bool Enabled { get; set; }
    public RollResult RollRule { get; set; }
}

public class RestrictionGroup
{
    public List<CustomRestriction> Items { get; set; } = [];
}

public class Configuration
{
    public bool FulfEnabled = false;
    public int FulfRoll = 0;
    public bool RestrictionLootIsJobUpgrade = false;
    public int RestrictionLootIsJobUpgradeRollState = 1;
    public bool RestrictionLootLowerThanJobIlvl = false;
    public int RestrictionLootLowerThanJobIlvlRollState = 1;
    public bool RestrictionOtherJobItems = false;
    public bool RestrictionIgnoreItemLevelBelow = false;
    public bool RestrictionSeals = false;
    public RestrictionGroup Restrictions { get; set; } = new();
    public static int Saves;
    public void Save() => Saves++;
}

public class LazyLoot
{
    internal static Configuration Config = new();
}
