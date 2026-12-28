using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace OwnedLoot;

public sealed class MainWindow : Window
{
    private static readonly Vector4 Amber = new(1f, 0.75f, 0.3f, 1f);
    private static readonly Vector4 Green = new(0.45f, 0.85f, 0.5f, 1f);

    private readonly Plugin plugin;
    private string search = string.Empty;
    private HashSet<uint>? listedFrom;
    private List<(uint Id, string Name)> listed = [];

    public MainWindow(Plugin plugin) : base("Owned Loot###OwnedLoot")
    {
        this.plugin = plugin;
        Size = new Vector2(520, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void OnOpen() => plugin.RequestScan();

    public override void Draw()
    {
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(plugin.Connected ? Green : Amber, plugin.Status);
        ImGui.PopTextWrapPos();
        if (plugin.LastScan is { } last)
            ImGui.TextDisabled($"Last scan: {last.ToLocalTime():h:mm:ss tt}");
        ImGui.Separator();

        var config = plugin.Config;
        var changed = ImGui.Checkbox("Keep LazyLoot updated automatically", ref config.AutoSync);

        ImGui.TextUnformatted("When I already own it, LazyLoot should:");
        ImGui.SameLine();
        if (ImGui.RadioButton("Pass", config.SkipRule == RuleSync.Pass))
        {
            config.SkipRule = RuleSync.Pass;
            changed = true;
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("Do nothing", config.SkipRule == RuleSync.DoNothing))
        {
            config.SkipRule = RuleSync.DoNothing;
            changed = true;
        }

        changed |= ImGui.Checkbox("Only skip gear that can go in the armoire", ref config.ArmoireItemsOnly);

        ImGui.Spacing();
        ImGui.TextUnformatted("Count gear in:");
        var store = plugin.Store;
        changed |= Place("Armoire", ref config.UseArmoire, store.Armoire, "Open the armoire once to scan it.");
        changed |= Place("Glamour dresser", ref config.UseDresser, store.Dresser, "Open the dresser once to scan it.");
        changed |= ImGui.Checkbox("Bags, armoury chest and equipped", ref config.UseBags);
        Note(plugin.Bags == null ? "Not loaded yet." : $"{plugin.Bags.Count} pieces");
        changed |= Place("Saddlebags", ref config.UseSaddlebags, store.Saddlebags, "Open your saddlebag once to scan it.");
        changed |= ImGui.Checkbox("Retainers", ref config.UseRetainers);
        if (store.Retainers.Count == 0)
            Warn("Open each retainer's inventory once to scan it.");
        foreach (var retainer in store.Retainers.Values)
            ImGui.BulletText($"{retainer.Name}: {retainer.Items.Count} pieces, scanned {Ago(retainer.When)}");

        if (changed)
            plugin.SaveConfig();

        if (plugin.Hints.Count > 0 && ImGui.CollapsingHeader($"LazyLoot settings to check ({plugin.Hints.Count})###hints"))
        {
            ImGui.PushTextWrapPos(0f);
            foreach (var hint in plugin.Hints)
                ImGui.TextColored(Amber, hint);
            ImGui.PopTextWrapPos();
        }

        ImGui.Spacing();
        ImGui.BeginDisabled(!plugin.Ready);
        if (ImGui.Button("Scan now"))
            plugin.RequestScan();
        ImGui.EndDisabled();
        ImGui.SameLine();

        ImGui.BeginDisabled(!ImGui.GetIO().KeyCtrl);
        if (ImGui.Button("Remove my rules"))
            plugin.RemoveRules();
        Tip("Hold Ctrl. Takes this plugin's rules out of LazyLoot and turns automatic updates off. Your own rules stay.");
        ImGui.SameLine();
        if (ImGui.Button("Forget scans"))
            plugin.ForgetScans();
        Tip("Hold Ctrl. Clears what was scanned for this character, for example after dismissing a retainer.");
        ImGui.EndDisabled();

        DrawOwned();
    }

    private void DrawOwned()
    {
        ImGui.Separator();
        ImGui.TextUnformatted($"Owned gear ({plugin.Owned.Count})");
        ImGui.SetNextItemWidth(-1);
        var typed = ImGui.InputTextWithHint("###search", "Search", ref search, 64);

        if (typed || !ReferenceEquals(listedFrom, plugin.Owned))
        {
            listedFrom = plugin.Owned;
            listed = plugin.Owned.Select(id => (Id: id, Name: plugin.Reader.NameOf(id)))
                .Where(i => i.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        if (ImGui.BeginChild("###owned", new Vector2(0, 0), true))
        {
            var clipper = ImGui.ImGuiListClipper();
            clipper.Begin(listed.Count);
            while (clipper.Step())
            {
                for (var i = clipper.DisplayStart; i < clipper.DisplayEnd; i++)
                {
                    var (id, name) = listed[i];
                    ImGui.TextUnformatted(plugin.Config.ManagedRules.Contains(id) ? name : $"{name}  (no rule from this plugin)");
                }
            }

            clipper.End();
            clipper.Destroy();
        }

        ImGui.EndChild();
    }

    private static bool Place(string label, ref bool use, Scan? scan, string missing)
    {
        var changed = ImGui.Checkbox(label, ref use);
        if (scan == null)
            Warn(missing);
        else
            Note($"{scan.Items.Count} pieces, scanned {Ago(scan.When)}");
        return changed;
    }

    private static void Note(string text)
    {
        ImGui.SameLine();
        ImGui.TextDisabled(text);
    }

    private static void Warn(string text)
    {
        ImGui.SameLine();
        ImGui.TextColored(Amber, text);
    }

    private static void Tip(string text)
    {
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(text);
    }

    private static string Ago(DateTime when)
    {
        var age = DateTime.UtcNow - when;
        return age.TotalMinutes < 6 ? "just now"
            : age.TotalHours < 1 ? $"{age.TotalMinutes:0} min ago"
            : age.TotalDays < 1 ? $"{age.TotalHours:0} h ago"
            : $"{age.TotalDays:0} days ago";
    }
}
