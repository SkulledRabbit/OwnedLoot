using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Game.Inventory.InventoryEventArgTypes;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace OwnedLoot;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/ownedloot";

    private static readonly string[] RetainerWindows = ["InventoryRetainer", "InventoryRetainerLarge"];

    /// <summary>Armoire, dresser, saddlebag and retainer windows. Their contents only load when opened.</summary>
    private static readonly string[] StorageWindows =
    [
        "Cabinet", "CabinetWithdraw", "MiragePrismPrismBox", "InventoryBuddy", .. RetainerWindows,
    ];

    [PluginService] private static IDalamudPluginInterface Pi { get; set; } = null!;
    [PluginService] private static ICommandManager Commands { get; set; } = null!;
    [PluginService] private static IFramework Framework { get; set; } = null!;
    [PluginService] private static IClientState Client { get; set; } = null!;
    [PluginService] private static IPlayerState Player { get; set; } = null!;
    [PluginService] private static ICondition Condition { get; set; } = null!;
    [PluginService] private static IDataManager Data { get; set; } = null!;
    [PluginService] private static IGameInventory Inventory { get; set; } = null!;
    [PluginService] private static IAddonLifecycle Addons { get; set; } = null!;
    [PluginService] private static IGameGui Gui { get; set; } = null!;
    [PluginService] private static IPluginLog Log { get; set; } = null!;

    private readonly WindowSystem windows = new("OwnedLoot");
    private readonly MainWindow window;
    private readonly ScanSchedule schedule = new();
    private ulong character;

    // After switching characters the game may still hold the last character's storage. Not trusted
    // until it has been seen unloaded, or its window has been opened.
    private bool distrustArmoire;
    private bool distrustSaddlebags;

    /// <summary>Stays set until a sync finishes, so a failed one is tried again on the next scan.</summary>
    private bool syncNeeded;

    public Plugin()
    {
        Config = Pi.GetPluginConfig() as Configuration ?? new Configuration();
        RequestScan();
        Reader = new GameReader(Data);
        window = new MainWindow(this);
        windows.AddWindow(window);

        Pi.UiBuilder.Draw += windows.Draw;
        Pi.UiBuilder.OpenMainUi += window.Toggle;
        Pi.UiBuilder.OpenConfigUi += window.Toggle;
        Commands.AddHandler(Command, new CommandInfo((_, _) => window.Toggle())
        {
            HelpMessage = "Open Owned Loot. Makes LazyLoot skip gear you already own.",
        });

        Inventory.InventoryChangedRaw += OnInventoryChanged;
        Addons.RegisterListener(AddonEvent.PostSetup, StorageWindows, OnStorageOpened);
        Addons.RegisterListener(AddonEvent.PreFinalize, StorageWindows, OnStorageClosed);
        Client.TerritoryChanged += OnZoneChanged;
        Client.Login += OnLogin;
        Client.Logout += OnLogout;
        Pi.ActivePluginsChanged += OnPluginsChanged;
        Framework.Update += OnUpdate;
    }

    public Configuration Config { get; }
    public GameReader Reader { get; }
    public CharacterStore Store { get; private set; } = new();
    public HashSet<uint>? Bags { get; private set; }
    public HashSet<uint> Owned { get; private set; } = [];
    public IReadOnlyList<string> Hints { get; private set; } = [];
    public string Status { get; private set; } = "Waiting for a character.";
    public bool Connected { get; private set; }
    public DateTime? LastScan { get; private set; }
    public bool Ready => character != 0 && Bags != null;

    private string StorePath => Path.Combine(Pi.ConfigDirectory.FullName, $"{character}.json");

    public void Dispose()
    {
        Framework.Update -= OnUpdate;
        Pi.ActivePluginsChanged -= OnPluginsChanged;
        Client.Logout -= OnLogout;
        Client.Login -= OnLogin;
        Client.TerritoryChanged -= OnZoneChanged;
        Addons.UnregisterListener(OnStorageOpened, OnStorageClosed);
        Inventory.InventoryChangedRaw -= OnInventoryChanged;
        Commands.RemoveHandler(Command);
        Pi.UiBuilder.Draw -= windows.Draw;
        Pi.UiBuilder.OpenMainUi -= window.Toggle;
        Pi.UiBuilder.OpenConfigUi -= window.Toggle;
        windows.RemoveAllWindows();
    }

    public void SaveConfig()
    {
        Pi.SavePluginConfig(Config);
        RequestScan();
    }

    public void ForgetScans() => Try(() =>
    {
        if (character == 0)
            return;
        Store = new CharacterStore();
        Store.Save(StorePath);
        RequestScan();
    });

    /// <summary>Takes every rule this plugin made back out of LazyLoot and stops syncing.</summary>
    public void RemoveRules() => Try(() =>
    {
        Config.AutoSync = false;
        Pi.SavePluginConfig(Config);
        if (!Sync(new HashSet<uint>()))
            Status += " The rules were not removed. Turn LazyLoot on and try again.";
    });

    /// <summary>Scans on the next frame and rechecks LazyLoot's rules and settings.</summary>
    public void RequestScan() => schedule.Request(DateTime.UtcNow, recheck: true, immediate: true);

    /// <summary>
    /// Only a piece of gear arriving, leaving or being swapped matters. The game also reports every
    /// durability and spiritbond tick on worn gear, which would otherwise mean scanning through combat.
    /// </summary>
    private void OnInventoryChanged(IReadOnlyCollection<InventoryEventArgs> events)
    {
        foreach (var e in events)
        {
            var isSame = e is InventoryItemChangedArgs same && same.OldItemState.BaseItemId == same.Item.BaseItemId;
            if (isSame)
                continue;

            var gearInvolved = Reader.IsGear(e.Item.BaseItemId)
                               || (e is InventoryItemChangedArgs swap && Reader.IsGear(swap.OldItemState.BaseItemId));
            if (!gearInvolved)
                continue;

            // Retainer bags can only be read while their window is open, so don't wait for it to close.
            schedule.Request(DateTime.UtcNow, immediate: RetainerOpen());
            return;
        }
    }

    private static bool RetainerOpen() =>
        RetainerWindows.Any(name => Gui.GetAddonByName(name) is { IsReady: true, IsVisible: true });

    private void OnStorageOpened(AddonEvent type, AddonArgs args)
    {
        if (args.AddonName is "Cabinet" or "CabinetWithdraw")
            distrustArmoire = false;
        else if (args.AddonName == "InventoryBuddy")
            distrustSaddlebags = false;
        schedule.WindowOpened(DateTime.UtcNow);
    }

    private void OnStorageClosed(AddonEvent type, AddonArgs args) => schedule.Request(DateTime.UtcNow);

    private void OnZoneChanged(uint zone) => schedule.Request(DateTime.UtcNow, recheck: true);

    private void OnLogin() => schedule.Request(DateTime.UtcNow, recheck: true);

    private void OnLogout(int type, int code)
    {
        schedule.Cancel();
        Bags = null;
        Owned = [];
        Status = "Waiting for a character.";
    }

    /// <summary>Raised from whichever thread loaded the plugin, so hand over to the game's.</summary>
    private void OnPluginsChanged(IActivePluginsChangedEventArgs args)
    {
        if (args.AffectedInternalNames.Contains("LazyLoot"))
            Framework.RunOnTick(() => schedule.Request(DateTime.UtcNow, recheck: true));
    }

    private void OnUpdate(IFramework framework)
    {
        if (!schedule.Pending)
            return;
        var now = DateTime.UtcNow;
        if (!schedule.IsDue(now))
            return;

        Try(() =>
        {
            if (!Client.IsLoggedIn)
                schedule.Cancel();
            else if (TryScan())
                schedule.Done(now);
            else
                schedule.Postpone(now);
        });
    }

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            schedule.Cancel();
            Status = $"Something went wrong: {e.GetBaseException().Message}";
            Log.Error(e, "Owned Loot failed");
        }
    }

    /// <summary>False when the game isn't ready to be read yet.</summary>
    private bool TryScan()
    {
        if (!Player.IsLoaded || Player.ContentId == 0)
            return false;

        // Storage is half-loaded during zone changes.
        if (Condition[ConditionFlag.BetweenAreas] || Condition[ConditionFlag.BetweenAreas51])
            return false;

        if (character != Player.ContentId)
        {
            distrustArmoire = distrustSaddlebags = character != 0;
            Bags = null;
            // Load before switching over, so a failed load can't mix two characters.
            var next = Path.Combine(Pi.ConfigDirectory.FullName, $"{Player.ContentId}.json");
            Pi.ConfigDirectory.Create();
            Store = CharacterStore.Load(next);
            character = Player.ContentId;
        }

        Bags = Reader.ReadBags();
        if (Bags == null)
            return false;

        Scan();
        var owned = CollectOwned();
        syncNeeded |= schedule.Recheck;
        if (!owned.SetEquals(Owned))
        {
            Owned = owned;
            syncNeeded = true;
        }

        LastScan = DateTime.UtcNow;
        if (!syncNeeded)
            return true;

        if (Config.AutoSync)
            Sync(Owned);
        else
            CheckConnection();
        syncNeeded = false;
        return true;
    }

    private void Scan()
    {
        var slot = Store.Armoire;
        var changed = CharacterStore.Update(ref slot, Trusted(Reader.ReadArmoire(), ref distrustArmoire));
        Store.Armoire = slot;

        slot = Store.Dresser;
        changed |= CharacterStore.Update(ref slot, Reader.ReadDresser());
        Store.Dresser = slot;

        slot = Store.Saddlebags;
        changed |= CharacterStore.Update(ref slot, Trusted(Reader.ReadSaddlebags(), ref distrustSaddlebags));
        Store.Saddlebags = slot;

        if (RetainerOpen() && Reader.ReadRetainer() is { } retainer)
        {
            slot = Store.Retainers.GetValueOrDefault(retainer.Id);
            changed |= CharacterStore.Update(ref slot, retainer.Items, retainer.Name);
            Store.Retainers[retainer.Id] = slot!;
        }

        if (changed)
            Store.Save(StorePath);
    }

    private static HashSet<uint>? Trusted(HashSet<uint>? items, ref bool distrust)
    {
        if (items == null)
            distrust = false;
        return distrust ? null : items;
    }

    private HashSet<uint> CollectOwned()
    {
        var owned = new HashSet<uint>();
        if (Config.UseBags && Bags != null)
            owned.UnionWith(Bags);
        if (Config.UseArmoire && Store.Armoire != null)
            owned.UnionWith(Store.Armoire.Items);
        if (Config.UseDresser && Store.Dresser != null)
            owned.UnionWith(Store.Dresser.Items);
        if (Config.UseSaddlebags && Store.Saddlebags != null)
            owned.UnionWith(Store.Saddlebags.Items);
        if (Config.UseRetainers)
        {
            foreach (var retainer in Store.Retainers.Values)
                owned.UnionWith(retainer.Items);
        }

        if (Config.ArmoireItemsOnly)
            owned.IntersectWith(Reader.ArmoireEligible);
        return owned;
    }

    private LazyLootBridge? CheckConnection()
    {
        var bridge = LazyLootBridge.TryConnect(Pi, out var problem);
        Connected = bridge != null;
        Hints = bridge?.SetupHints() ?? [];
        Status = bridge == null
            ? problem
            : $"Connected to LazyLoot. {Config.ManagedRules.Count} skip rules in place.";
        return bridge;
    }

    /// <summary>False when LazyLoot couldn't be reached.</summary>
    private bool Sync(IReadOnlySet<uint> owned)
    {
        var bridge = CheckConnection();
        if (bridge == null)
            return false;

        BackUpOnce();
        var before = Config.ManagedRules.ToHashSet();
        var result = RuleSync.Apply(bridge, owned, Config.ManagedRules, Config.ManagedRuleValue, Config.SkipRule);
        var valueChanged = Config.ManagedRuleValue != Config.SkipRule;
        Config.ManagedRuleValue = Config.SkipRule;

        // Ours first: if the game dies in between, a rule we list but LazyLoot lacks is simply re-added.
        if (valueChanged || !before.SetEquals(Config.ManagedRules))
            Pi.SavePluginConfig(Config);
        if (!result.Changed)
            return true;

        bridge.Save();
        Log.Information("LazyLoot rules: {Added} added, {Removed} removed, {Updated} updated",
            result.Added, result.Removed, result.Updated);
        Status = $"Connected to LazyLoot. {Config.ManagedRules.Count} skip rules in place.";
        return true;
    }

    /// <summary>Keeps a copy of LazyLoot's settings from before this plugin first changed them.</summary>
    private void BackUpOnce()
    {
        var source = Path.Combine(Pi.ConfigFile.DirectoryName!, "LazyLoot.json");
        var backup = Path.Combine(Pi.ConfigDirectory.FullName, "LazyLoot.backup.json");
        if (File.Exists(backup) || !File.Exists(source))
            return;
        Pi.ConfigDirectory.Create();
        File.Copy(source, backup);
    }
}
