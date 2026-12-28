# Owned Loot

A Dalamud plugin for FFXIV that makes [LazyLoot](https://github.com/PunishXIV/LazyLoot) skip gear you already own.

LazyLoot can greed old gear for your armoire, but it doesn't know what's already in there. Owned Loot looks through your storage and adds a Pass rule to LazyLoot for every piece you have, so it only rolls on what you're missing.

> [!WARNING]
> **This plugin is vibe coded.** The code was written by AI (Claude) from SkulledRabbit's ideas and requests. The rule, timing and saving logic has automated tests, but the parts that read your storage in the game can't be tested that way. Expect bugs, and check what it does before you trust it with loot you care about.

## Install

You need LazyLoot installed and turned on.

1. In the game, type `/xlsettings` and open **Experimental**.
2. Under **Custom Plugin Repositories**, paste this link, press **+**, then save:

   ```
   https://raw.githubusercontent.com/SkulledRabbit/OwnedLoot/main/repo.json
   ```

3. Type `/xlplugins`, search for **Owned Loot**, and install it. Updates show up there too.

If you installed it earlier from a zip as a dev plugin, turn that copy off and remove its path from **Dev Plugin Locations** first.

## First run

Type `/ownedloot` to open the window, then open each of these once per character. The game only loads their contents when you do.

- Armoire
- Glamour dresser
- Saddlebag
- Each retainer's inventory

Bags, armoury chest and equipped gear are read without any help.

### LazyLoot settings

To need upgrades and new mounts, and greed the armoire gear you're missing:

- Type `/fulf need`, then `/fulf on`.
- Turn on the rule for items when your equipped item of the same type has a higher item level, and set it to **Greed**. It starts on Pass.
- Turn off "Pass on items I can't use with current job", the flat item level cutoff, and the seal value rule.

The Owned Loot window lists any of these that still need changing. LazyLoot will also greed other old gear that isn't for the armoire.

## How it works

**1. It finds out what you own.** It reads the item lists the game already has loaded: armoire, glamour dresser (including pieces stored inside outfits), bags, armoury chest, equipped gear, saddlebags, and retainers' bags and worn gear. Items on the market board aren't counted. High quality and normal versions count as the same piece.

**2. It remembers what it can't see.** The armoire, dresser, saddlebags and retainers are only visible after you open them, so the last contents seen are saved for each character.

**3. It updates LazyLoot's item rules.** Every owned piece gets a rule set to Pass, or Do nothing if you prefer. LazyLoot keeps its settings in memory and rewrites its file whenever it saves, so editing `LazyLoot.json` while playing would be undone. Owned Loot changes the live rules instead, then has LazyLoot save them.

**4. It keeps track of which rules are its own.** Gear you no longer have loses its rule. Rules you made yourself are never changed or removed. If you change one of Owned Loot's rules or switch it off, it becomes yours and is left alone.

### When it scans

It doesn't scan on a constant timer. It scans when:

- a piece of gear enters or leaves your storage, about a second later
- you open or close the armoire, dresser, saddlebag or a retainer's inventory, with a few quick rechecks while the contents load
- you log in or change zones
- LazyLoot is turned on or updated
- you open the Owned Loot window, change a setting, or click **Scan now**

Potions, materials, durability and spiritbond changes don't trigger anything.

## Settings

| Setting | What it does |
| --- | --- |
| Keep LazyLoot updated automatically | Turn off to stop changing LazyLoot's rules. Existing rules stay. |
| Pass / Do nothing | What LazyLoot does with gear you own. Do nothing leaves the roll to you. |
| Only skip gear that can go in the armoire | Ignores all other gear. |
| Count gear in | Which places count as owning something. |
| Scan now | Scans and rechecks LazyLoot straight away. |
| Remove my rules | Hold Ctrl. Takes out every rule Owned Loot made and turns automatic updates off. |
| Forget scans | Hold Ctrl. Clears the saved scans for this character, for example after dismissing a retainer. |

## Good to know

- Item rules beat almost everything else in LazyLoot, including upgrades and the weekly lockout setting.
- If two copies of something new drop in the same chest, LazyLoot may roll on both.
- For a second copy of a ring, switch off that ring's rule in LazyLoot.
- LazyLoot shares its rules between characters. Owned Loot swaps its own when you log in.
- LazyLoot has no public way to edit its rules, so a LazyLoot update could break this. If its settings can't be recognised, Owned Loot says so and changes nothing.

## Safety and privacy

- It only reads from the game. It makes no rolls itself, sends no game commands, and never connects to the internet.
- It writes only to its own folder and to LazyLoot's settings.
- Before its first change, it copies LazyLoot's settings to `%appdata%\XIVLauncher\pluginConfigs\OwnedLoot\LazyLoot.backup.json`.
- Third-party tools are against Square Enix's terms of service. Use at your own risk.

## Uninstall

With LazyLoot turned on, hold Ctrl and click **Remove my rules**, then uninstall. Otherwise the rules stay in LazyLoot.

## Problems

[Open an issue](https://github.com/SkulledRabbit/OwnedLoot/issues) with what the Owned Loot window says and any related lines from `/xllog`.

## Build it yourself

You need the .NET 10 SDK, and XIVLauncher run at least once with Dalamud on.

```
dotnet build src -c Release
dotnet run --project tests/Tests
```

For a new version, change the number in `src/OwnedLoot.csproj`, `src/OwnedLoot.json` and `repo.json`, then replace `dist/OwnedLoot.zip`. It holds `OwnedLoot.dll`, `OwnedLoot.json` and `OwnedLoot.deps.json` from `src/bin`.
