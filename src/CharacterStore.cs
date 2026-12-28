using System.Text.Json;

namespace OwnedLoot;

public sealed class Scan
{
    public string Name { get; set; } = string.Empty;
    public DateTime When { get; set; }
    public HashSet<uint> Items { get; set; } = [];
}

/// <summary>
/// Last known contents of the places the game only loads when they are opened, one file per character.
/// </summary>
public sealed class CharacterStore
{
    public Scan? Armoire { get; set; }
    public Scan? Dresser { get; set; }
    public Scan? Saddlebags { get; set; }
    public Dictionary<ulong, Scan> Retainers { get; set; } = [];

    /// <summary>A damaged file is set aside and scanning starts over, rather than failing on every scan.</summary>
    public static CharacterStore Load(string path)
    {
        if (!File.Exists(path))
            return new CharacterStore();

        try
        {
            if (JsonSerializer.Deserialize<CharacterStore>(File.ReadAllText(path)) is { } store && store.IsComplete())
                return store;
        }
        catch (JsonException)
        {
            // Set aside below.
        }

        File.Move(path, path + ".damaged", true);
        return new CharacterStore();
    }

    private bool IsComplete() =>
        Retainers != null && Retainers.Values.All(r => r?.Items != null)
        && Armoire is not { Items: null } && Dresser is not { Items: null } && Saddlebags is not { Items: null };

    public void Save(string path)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this));
        File.Move(temp, path, true);
    }

    /// <summary>Records a read. True when it is worth writing to disk.</summary>
    public static bool Update(ref Scan? slot, HashSet<uint>? items, string name = "")
    {
        if (items == null)
            return false;

        var now = DateTime.UtcNow;
        if (slot != null && slot.Name == name && slot.Items.SetEquals(items) && now - slot.When < TimeSpan.FromMinutes(5))
            return false;

        slot = new Scan { Name = name, When = now, Items = items };
        return true;
    }
}
