using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using LazyLoot;
using OwnedLoot;
using Settings = LazyLoot.Configuration;

[assembly: SupportedOSPlatform("windows7.0")]

var lazyLoot = typeof(Settings).Assembly;
var settings = (Settings)lazyLoot.GetType("LazyLoot.LazyLoot")!
    .GetField("Config", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
var items = settings.Restrictions.Items;
var managed = new HashSet<uint>();
var failures = 0;

void Check(string name, bool passed)
{
    Console.WriteLine($"{(passed ? "ok  " : "FAIL")} {name}");
    if (!passed)
        failures++;
}

LazyLootBridge Bridge() => LazyLootBridge.FromAssembly(lazyLoot, out var problem) ?? throw new Exception(problem);
SyncResult Sync(HashSet<uint> owned, int was = RuleSync.Pass, int now = RuleSync.Pass) =>
    RuleSync.Apply(Bridge(), owned, managed, was, now);
string Rules() => string.Join(" ", items.Select(i => $"{i.Id}:{(i.Enabled ? "" : "off:")}{i.RollRule}"));
void Reset(params CustomRestriction[] rules)
{
    items.Clear();
    items.AddRange(rules);
    managed.Clear();
}

CustomRestriction Rule(uint id, RollResult roll, bool enabled = true) => new() { Id = id, RollRule = roll, Enabled = enabled };

// Rules
Reset(Rule(10, RollResult.Needed));
Sync([10, 20, 30]);
Check("owned gear is passed, the player's own rule is untouched", Rules() == "10:Needed 20:Passed 30:Passed" && !managed.Contains(10));
Check("nothing changes when nothing changed", !Sync([10, 20, 30]).Changed);
Sync([10, 20, 30, 40]);
Check("new gear gets a rule", Rules().EndsWith("40:Passed"));
Sync([20, 40]);
Check("gear that is gone loses its rule, the player's stays", Rules() == "10:Needed 20:Passed 40:Passed");
items.First(i => i.Id == 20).Enabled = false;
Sync([40]);
Check("a rule the player switched off becomes theirs", Rules() == "10:Needed 20:off:Passed 40:Passed" && !managed.Contains(20));
items.First(i => i.Id == 40).RollRule = RollResult.Needed;
Sync([]);
Check("a rule the player changed becomes theirs", Rules().EndsWith("40:Needed") && managed.Count == 0);

Reset();
Sync([1, 2]);
Sync([1, 2], RuleSync.Pass, RuleSync.DoNothing);
Check("switching Pass to Do nothing updates rules", Rules() == "1:UnAwarded 2:UnAwarded");
Sync([1, 2], RuleSync.DoNothing, RuleSync.Pass);
Check("and back", Rules() == "1:Passed 2:Passed");
items.RemoveAt(0);
Sync([1, 2]);
Check("a missing rule is restored", Rules() == "2:Passed 1:Passed");
Sync([]);
Check("removing everything leaves nothing of ours", items.Count == 0 && managed.Count == 0);

Reset();
Sync([5]);
items.Add(Rule(5, RollResult.Needed));
Sync([]);
Check("a player's duplicate for the same item survives", Rules() == "5:Needed");

Reset();
var many = Enumerable.Range(1, 5000).Select(i => (uint)i).ToHashSet();
Sync(many);
var watch = Stopwatch.StartNew();
Sync(many, RuleSync.Pass, RuleSync.DoNothing);
Check($"changing 5000 rules is quick ({watch.ElapsedMilliseconds} ms)", watch.ElapsedMilliseconds < 500);

// LazyLoot connection
Reset();
Bridge().Save();
Check("saving goes through LazyLoot", Settings.Saves == 1);
Check("default settings give two hints", Bridge().SetupHints().Count == 2);
settings.FulfEnabled = settings.RestrictionLootIsJobUpgrade = true;
Check("an upgrade rule left on Pass is flagged", Bridge().SetupHints().Single().Contains("Greed"));
settings.RestrictionLootIsJobUpgradeRollState = 0;
Check("a good setup has no hints", Bridge().SetupHints().Count == 0);
Check("an unknown LazyLoot is refused", LazyLootBridge.FromAssembly(typeof(string).Assembly, out var why) == null && why != "");

// Saved scans
var file = Path.Combine(Path.GetTempPath(), $"ownedloot-{Guid.NewGuid():N}.json");
Scan? scan = null;
Check("a first scan is kept", CharacterStore.Update(ref scan, [1, 2]));
Check("an unloaded place keeps the old scan", !CharacterStore.Update(ref scan, null) && scan!.Items.Count == 2);
Check("an identical scan isn't written again", !CharacterStore.Update(ref scan, [2, 1]));
Check("an emptied place is recorded as empty", CharacterStore.Update(ref scan, []) && scan!.Items.Count == 0);
CharacterStore.Update(ref scan, [7]);
new CharacterStore { Armoire = scan, Retainers = { [ulong.MaxValue] = scan! } }.Save(file);
var loaded = CharacterStore.Load(file);
Check("scans survive a restart", loaded.Armoire!.Items.SetEquals([7u]) && loaded.Retainers.ContainsKey(ulong.MaxValue));
foreach (var (name, text) in new[] { ("cut off", "{\"Armoire\":{"), ("empty", ""), ("null", "null"), ("missing parts", "{\"Armoire\":{\"Items\":null}}") })
{
    File.WriteAllText(file, text);
    bool recovered;
    try
    {
        recovered = CharacterStore.Load(file).Armoire == null && File.Exists(file + ".damaged") && !File.Exists(file);
    }
    catch (Exception)
    {
        recovered = false;
    }

    Check($"a damaged scan file ({name}) is set aside", recovered);
}

File.Delete(file + ".damaged");

// Timing
var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
DateTime At(double seconds) => start.AddSeconds(seconds);
var schedule = new ScanSchedule();
Check("idle until asked", !schedule.Pending && !schedule.IsDue(At(86400)));
schedule.Request(At(0));
schedule.Request(At(0.9));
Check("a burst of loot shares one scan", !schedule.IsDue(At(0.9)) && schedule.IsDue(At(1)) && !schedule.Recheck);
schedule.Done(At(1));
Check("idle again afterwards", !schedule.Pending);
schedule.Request(At(10), recheck: true);
schedule.Postpone(At(11));
Check("a loading screen delays the scan", !schedule.IsDue(At(11.5)) && schedule.IsDue(At(12)) && schedule.Recheck);
schedule.Done(At(12));
schedule.WindowOpened(At(20));
var scans = 0;
for (var t = 20.0; t < 120; t += 0.1)
{
    if (!schedule.IsDue(At(t)))
        continue;
    scans++;
    schedule.Done(At(t));
}

Check("a storage window gets six looks, then idle", scans == 6 && !schedule.Pending);
schedule.Request(At(200));
schedule.Request(At(200), immediate: true);
Check("Scan now doesn't wait", schedule.IsDue(At(200)));
schedule.Cancel();
Check("logging out cancels", !schedule.Pending);

Console.WriteLine(failures == 0 ? "All passed" : $"{failures} failed");
return failures == 0 ? 0 : 1;
