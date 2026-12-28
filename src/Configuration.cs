using System.Runtime.Versioning;
using Dalamud.Configuration;

[assembly: SupportedOSPlatform("windows7.0")]

namespace OwnedLoot;

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool AutoSync = true;
    public bool ArmoireItemsOnly = false;

    public bool UseArmoire = true;
    public bool UseDresser = true;
    public bool UseBags = true;
    public bool UseSaddlebags = true;
    public bool UseRetainers = true;

    /// <summary>What LazyLoot should do with owned gear: 5 = pass, 0 = leave the roll window alone.</summary>
    public int SkipRule = RuleSync.Pass;

    /// <summary>Item ids of the LazyLoot rules this plugin created. Nothing else is ever edited.</summary>
    public HashSet<uint> ManagedRules = [];

    /// <summary>The rule value those entries were written with, to notice when the player edits one.</summary>
    public int ManagedRuleValue = RuleSync.Pass;
}
