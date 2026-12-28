using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using Dalamud.Plugin;

namespace OwnedLoot;

/// <summary>
/// Reaches LazyLoot's live configuration. LazyLoot has no public API for its rules, and it rewrites
/// its whole JSON from memory on every save, so changing the file while it runs would be undone.
/// Resolved fresh for each sync: holding on to it would keep an old copy alive after LazyLoot updates.
/// </summary>
public sealed class LazyLootBridge : IRuleList
{
    private const BindingFlags Any =
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly object config;
    private readonly IList items;
    private readonly Type ruleType;
    private readonly PropertyInfo id, enabled, rollRule;
    private readonly MethodInfo save;

    private LazyLootBridge(object config)
    {
        this.config = config;
        var restrictions = Get(config, "Restrictions");
        items = (IList)Get(restrictions, "Items");
        ruleType = items.GetType().GetGenericArguments()[0];
        id = Prop("Id");
        enabled = Prop("Enabled");
        rollRule = Prop("RollRule");
        // Checked up front, so an incompatible LazyLoot is refused before anything is touched.
        save = config.GetType().GetMethod("Save", Any, Type.EmptyTypes)
               ?? throw new MissingMethodException(config.GetType().Name, "Save");
    }

    public static LazyLootBridge? TryConnect(IDalamudPluginInterface plugins, out string problem)
    {
        if (!plugins.InstalledPlugins.Any(p => p.InternalName == "LazyLoot" && p.IsLoaded))
        {
            problem = "LazyLoot isn't installed or isn't turned on.";
            return null;
        }

        var assembly = AssemblyLoadContext.All
            .SelectMany(context => context.Assemblies)
            .FirstOrDefault(a => a.GetName().Name == "LazyLoot" && plugins.GetPlugin(a) is { IsLoaded: true });
        if (assembly == null)
        {
            problem = "LazyLoot is on, but its settings couldn't be found.";
            return null;
        }

        return FromAssembly(assembly, out problem);
    }

    public static LazyLootBridge? FromAssembly(Assembly assembly, out string problem)
    {
        try
        {
            var config = assembly.GetType("LazyLoot.LazyLoot", true)!.GetField("Config", Any)?.GetValue(null)
                         ?? throw new MissingFieldException("LazyLoot.Config");
            problem = string.Empty;
            return new LazyLootBridge(config);
        }
        catch (Exception e)
        {
            problem = $"This LazyLoot version stores its settings differently ({e.GetBaseException().Message}). Nothing was changed.";
            return null;
        }
    }

    public IReadOnlyList<Rule> Read() => items.Cast<object>().Select(ToRule).ToList();

    public void Add(uint itemId, int rule)
    {
        var entry = Activator.CreateInstance(ruleType)!;
        id.SetValue(entry, itemId);
        enabled.SetValue(entry, true);
        rollRule.SetValue(entry, Enum.ToObject(rollRule.PropertyType, rule));
        items.Add(entry);
    }

    public void SetRules(IReadOnlySet<uint> ids, int rule)
    {
        var value = Enum.ToObject(rollRule.PropertyType, rule);
        var seen = new HashSet<uint>();
        foreach (var entry in items)
        {
            var itemId = ToRule(entry!).Id;
            if (ids.Contains(itemId) && seen.Add(itemId))
                rollRule.SetValue(entry, value);
        }
    }

    public void Remove(IReadOnlySet<uint> ids)
    {
        var seen = new HashSet<uint>();
        for (var i = 0; i < items.Count;)
        {
            var itemId = ToRule(items[i]!).Id;
            if (ids.Contains(itemId) && seen.Add(itemId))
                items.RemoveAt(i);
            else
                i++;
        }
    }

    public void Save() => save.Invoke(config, null);

    /// <summary>LazyLoot settings that would stop missing armoire gear from being greeded.</summary>
    public IReadOnlyList<string> SetupHints()
    {
        var hints = new List<string>();
        if (!Flag("FulfEnabled"))
            hints.Add("Auto-rolling is off. Type /fulf on.");
        if (Number("FulfRoll") != 0)
            hints.Add("FULF isn't set to Need. Type /fulf need so upgrades and new mounts are needed.");
        if (!Flag("RestrictionLootIsJobUpgrade"))
            hints.Add("Turn on \"Roll Greed on items if the current equipped item of the same type has a higher item level\".");
        else if (Number("RestrictionLootIsJobUpgradeRollState") != 0)
            hints.Add("The \"equipped item has a higher item level\" rule is set to Pass. Change it to Greed.");
        if (Flag("RestrictionLootLowerThanJobIlvl") && Number("RestrictionLootLowerThanJobIlvlRollState") != 0)
            hints.Add("The \"lower than your current job item level\" rule is set to Pass. Change it to Greed.");
        if (Flag("RestrictionOtherJobItems"))
            hints.Add("Turn off \"Pass on items I can't use with current job\".");
        if (Flag("RestrictionIgnoreItemLevelBelow"))
            hints.Add("Turn off \"Pass on items with an item level below\".");
        if (Flag("RestrictionSeals"))
            hints.Add("Turn off the expert delivery seal value rule.");
        return hints;
    }

    private bool Flag(string name) => config.GetType().GetField(name, Any)?.GetValue(config) is true;

    private int Number(string name) => config.GetType().GetField(name, Any)?.GetValue(config) as int? ?? 0;

    private Rule ToRule(object entry) =>
        new((uint)id.GetValue(entry)!, (bool)enabled.GetValue(entry)!, Convert.ToInt32(rollRule.GetValue(entry)));

    private PropertyInfo Prop(string name) =>
        ruleType.GetProperty(name, Any) ?? throw new MissingMemberException(ruleType.Name, name);

    private static object Get(object target, string name) =>
        target.GetType().GetProperty(name, Any)?.GetValue(target)
        ?? throw new MissingMemberException(target.GetType().Name, name);
}
