using Dalamud.Plugin.Services;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;
using CabinetSheet = Lumina.Excel.Sheets.Cabinet;

namespace OwnedLoot;

/// <summary>
/// Read-only access to the game's storage. Every method returns null when the game doesn't have
/// that storage loaded, which must never be confused with it being empty.
/// </summary>
public sealed unsafe class GameReader
{
    private static readonly InventoryType[] Bags =
    [
        InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4,
        InventoryType.EquippedItems,
        InventoryType.ArmoryMainHand, InventoryType.ArmoryOffHand, InventoryType.ArmoryHead,
        InventoryType.ArmoryBody, InventoryType.ArmoryHands,
        InventoryType.ArmoryLegs, InventoryType.ArmoryFeets, InventoryType.ArmoryEar,
        InventoryType.ArmoryNeck, InventoryType.ArmoryWrist, InventoryType.ArmoryRings,
    ];

    private static readonly InventoryType[] Saddlebags = [InventoryType.SaddleBag1, InventoryType.SaddleBag2];

    private static readonly InventoryType[] PremiumSaddlebags =
        [InventoryType.PremiumSaddleBag1, InventoryType.PremiumSaddleBag2];

    private static readonly InventoryType[] RetainerPages =
    [
        InventoryType.RetainerPage1, InventoryType.RetainerPage2, InventoryType.RetainerPage3,
        InventoryType.RetainerPage4, InventoryType.RetainerPage5, InventoryType.RetainerPage6,
        InventoryType.RetainerPage7,
    ];

    private readonly IDataManager data;
    private readonly HashSet<uint> gear;
    private readonly (uint Row, uint Item)[] cabinet;

    public GameReader(IDataManager data)
    {
        this.data = data;
        gear = data.GetExcelSheet<Item>().Where(i => i.EquipSlotCategory.RowId != 0).Select(i => i.RowId).ToHashSet();
        cabinet = data.GetExcelSheet<CabinetSheet>()
            .Where(c => c.Item.RowId != 0).Select(c => (c.RowId, c.Item.RowId)).ToArray();
        ArmoireEligible = cabinet.Select(c => c.Item).ToHashSet();
    }

    public HashSet<uint> ArmoireEligible { get; }

    public bool IsGear(uint item) => gear.Contains(item);

    public string NameOf(uint item) =>
        data.GetExcelSheet<Item>().TryGetRow(item, out var row) ? row.Name.ExtractText() : $"Item {item}";

    public HashSet<uint>? ReadArmoire()
    {
        var ui = UIState.Instance();
        if (ui == null || !ui->Cabinet.IsCabinetLoaded())
            return null;

        var found = new HashSet<uint>();
        foreach (var (row, item) in cabinet)
        {
            if (ui->Cabinet.IsItemInCabinet(row))
                found.Add(item);
        }

        return found;
    }

    public HashSet<uint>? ReadDresser()
    {
        var mirage = MirageManager.Instance();
        if (mirage == null || !mirage->PrismBoxLoaded)
            return null;

        var outfits = data.GetExcelSheet<MirageStoreSetItem>();
        var found = new HashSet<uint>();
        var box = mirage->PrismBoxItemIds;
        for (var index = 0; index < box.Length; index++)
        {
            if (!TryBaseId(box[index], out var item))
                continue;

            if (!outfits.TryGetRow(item, out var outfit))
            {
                AddGear(found, item);
                continue;
            }

            // One dresser slot can hold a whole outfit, possibly with pieces missing.
            uint[] pieces =
            [
                outfit.MainHand.RowId, outfit.OffHand.RowId, outfit.Head.RowId, outfit.Body.RowId,
                outfit.Hands.RowId, outfit.Legs.RowId, outfit.Feet.RowId, outfit.Earrings.RowId,
                outfit.Necklace.RowId, outfit.Bracelets.RowId, outfit.Ring.RowId,
            ];
            for (var slot = 0; slot < pieces.Length; slot++)
            {
                if (pieces[slot] != 0 && mirage->IsSetSlotUnlocked((uint)index, slot))
                    AddGear(found, pieces[slot]);
            }
        }

        return found;
    }

    /// <summary>Bags, armoury chest and equipped gear.</summary>
    public HashSet<uint>? ReadBags() => ReadAll(Bags);

    public HashSet<uint>? ReadSaddlebags()
    {
        var found = ReadAll(Saddlebags);
        if (found != null && ReadAll(PremiumSaddlebags) is { } premium)
            found.UnionWith(premium);
        return found;
    }

    /// <summary>
    /// Only valid while a retainer's inventory window is open. The game's "active" retainer is really the
    /// last one selected, and it stays set afterwards, so at other times the bags may be someone else's.
    /// </summary>
    public (ulong Id, string Name, HashSet<uint> Items)? ReadRetainer()
    {
        var manager = RetainerManager.Instance();
        if (manager == null || !manager->IsReady)
            return null;

        var retainer = manager->GetActiveRetainer();
        if (retainer == null || retainer->RetainerId == 0)
            return null;

        var found = ReadAll(RetainerPages);
        if (found == null)
            return null;
        if (ReadAll([InventoryType.RetainerEquippedItems]) is { } worn)
            found.UnionWith(worn);
        return (retainer->RetainerId, retainer->NameString, found);
    }

    /// <summary>Reads a group of containers. The first one being loaded is what says the group is there.</summary>
    private HashSet<uint>? ReadAll(InventoryType[] types)
    {
        var inventory = InventoryManager.Instance();
        if (inventory == null)
            return null;

        var found = new HashSet<uint>();
        foreach (var type in types)
        {
            var container = inventory->GetInventoryContainer(type);
            if (container == null || !container->IsLoaded)
            {
                if (type == types[0])
                    return null;
                continue;
            }

            for (var slot = 0; slot < container->Size; slot++)
            {
                var entry = container->GetInventorySlot(slot);
                if (entry != null && TryBaseId(entry->ItemId, out var item))
                    AddGear(found, item);
            }
        }

        return found;
    }

    /// <summary>Folds high quality ids onto the normal item, and drops quest items.</summary>
    private static bool TryBaseId(uint raw, out uint item)
    {
        var (id, kind) = ItemUtil.GetBaseId(raw);
        item = id;
        return id != 0 && kind != ItemKind.EventItem;
    }

    private void AddGear(HashSet<uint> found, uint item)
    {
        if (gear.Contains(item))
            found.Add(item);
    }
}
