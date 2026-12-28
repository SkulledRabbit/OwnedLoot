# Owned Loot

A Dalamud plugin that makes [LazyLoot](https://github.com/PunishXIV/LazyLoot) skip gear you already own.

It looks through your armoire, glamour dresser, bags, armoury chest, equipped gear, saddlebags and retainers, and keeps a matching Pass rule in LazyLoot's item list for each piece it finds.

> **Status:** the rule, timing and saving logic is tested automatically. Reading storage in the game is not.

## Install

1. Download `OwnedLoot.zip` and unzip it somewhere permanent, such as `Documents\OwnedLoot`.
2. In the game, type `/xlsettings` and open **Experimental**.
3. Under **Dev Plugin Locations**, paste the full path to `plugin\OwnedLoot.dll`, press **+**, then save.
4. Type `/xlplugins`, open **Dev Tools > Installed Dev Plugins**, and enable **Owned Loot**.

To update, turn the plugin off, replace the files in the `plugin` folder, and turn it back on.

## First run

Type `/ownedloot`, then open each of these once per character. The game only loads them when you do.

- Armoire
- Glamour dresser
- Saddlebag
- Each retainer's inventory

The window also lists LazyLoot settings that would stop it from greeding armoire pieces you're missing.

## How it works

- It scans when gear enters or leaves your storage, when you open or close a storage window, when you log in or change zones, when LazyLoot is turned on, and when you open the plugin's window or change a setting. Otherwise it does nothing.
- New gear gets its rule about a second after it reaches your bags. Gear you no longer have loses its rule.
- Your own LazyLoot item rules always win. They are never changed or removed.
- To make an exception, switch that item's rule off in LazyLoot, or change it.

## Good to know

- Skip rules beat everything else in LazyLoot, including upgrades and the weekly lockout setting.
- If two copies of something new drop in the same chest, LazyLoot may roll on both.
- For a second copy of a ring, switch off that ring's rule in LazyLoot.
- LazyLoot shares its rules between characters. They are swapped when you log in.
- LazyLoot has no public way to edit its rules, so this plugin reaches into its live settings. If a LazyLoot update changes how they are stored, the plugin says so and changes nothing.
- Before its first change, it copies LazyLoot's settings to `%appdata%\XIVLauncher\pluginConfigs\OwnedLoot\LazyLoot.backup.json`.
- It only reads from the game. It sends nothing to the game's servers or anywhere else.
- Third-party tools are against Square Enix's terms of service. Use at your own risk.

## Uninstall

Hold Ctrl and click **Remove my rules** first, with LazyLoot turned on. Otherwise the rules stay in LazyLoot.

## Build

You need the .NET 10 SDK, and XIVLauncher run at least once with Dalamud on.

```
dotnet build src -c Release
dotnet run --project tests/Tests
```
