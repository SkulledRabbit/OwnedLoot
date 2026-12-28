# Owned Loot

A [Dalamud](https://github.com/goatcorp/Dalamud) plugin for FINAL FANTASY XIV that makes [LazyLoot](https://github.com/PunishXIV/LazyLoot) skip gear you already own. It checks your armoire, glamour dresser, bags, saddlebags and retainers, so LazyLoot only rolls on pieces you're missing.

Nothing has to be added by hand. New gear is put on the skip list about a second after you get it, and taken off again when you no longer have it.

> [!IMPORTANT]
> **This plugin is vibe coded. All of the code in this repository, and this README, was written by Claude, Anthropic's AI model.** The repository's owner came up with the idea and decided how it should behave. The rules, timing and saved files have automated tests, but reading your storage in the game can't be tested that way. If you use, review or build on this code, please do so with that in mind.

- [Install](#install)
- [Using it](#using-it)
- [How it works](#how-it-works)
- [Limits](#limits)
- [Removing it](#removing-it)
- [For developers](#for-developers)
- [Credits and licence](#credits-and-licence)

## Install

You need [XIVLauncher](https://goatcorp.github.io/) with Dalamud, and [LazyLoot](https://github.com/PunishXIV/LazyLoot).

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link, press **+**, and save:

   ```
   https://raw.githubusercontent.com/SkulledRabbit/FFXIVmods/main/repo.json
   ```

   It holds [all of my plugins](https://github.com/SkulledRabbit/FFXIVmods), and you choose which to install.
3. Type `/xlplugins`, search for **Owned Loot**, and install it.

**Installed from this plugin's own link?** That link keeps working, so you don't have to change anything. Just don't add both.

**Coming from the zip version?** Turn it off and remove it from your dev plugins first, or both will run at once. Your settings and scans are kept.

## Using it

`/ownedloot` opens the window. The first time, open each of these once on every character, because the game only loads them when you do:

- Armoire
- Glamour dresser
- Saddlebag
- Each retainer's inventory

Your bags, armoury chest and equipped gear are read without any help.

| Setting | What it does |
|---|---|
| **Keep LazyLoot updated automatically** | Turn this off to stop changing LazyLoot's rules. The ones already there stay. |
| **Pass** or **Do nothing** | What LazyLoot does with gear you own. **Do nothing** leaves the roll to you. |
| **Only skip gear that can go in the armoire** | Ignores all other gear |
| **Count gear in** | Which places count as owning something |
| **Scan now** | Scans and checks LazyLoot straight away |
| **Remove my rules** (hold Ctrl) | Takes this plugin's rules out of LazyLoot and turns automatic updates off |
| **Forget scans** (hold Ctrl) | Clears what was saved for this character, for example after dismissing a retainer |

### Setting up LazyLoot

To need upgrades and new mounts, and greed armoire gear you're missing:

1. Type `/fulf need`, then `/fulf on`.
2. In `/lazy`, turn on the rule for items when your equipped item of the same type has a higher item level, and change it from **Pass** to **Greed**.
3. Turn off **Pass on items I can't use with current job**, the item level cutoff and the seal value rule.

The Owned Loot window lists anything here that still needs changing.

## How it works

```mermaid
flowchart TD
    A[Gear changes, or a storage window opens] --> B[Wait a second for the game to catch up]
    B --> C[Read every place that is loaded]
    C --> D[Save what was seen for this character]
    D --> E[Combine it all into one list of owned gear]
    E --> F[Compare the list with LazyLoot's rules]
    F --> G[Add rules for new gear]
    F --> H[Remove rules for gear that is gone]
```

### 1. Deciding when to scan

There is no constant scanning. A scan happens when:

- a piece of gear enters or leaves your storage
- you open or close the armoire, dresser, saddlebag or a retainer's inventory
- you log in or change zones
- LazyLoot is turned on or updated
- you open the window, change a setting or press **Scan now**

Several drops at once share one scan. Potions, materials, durability and spiritbond don't cause any, which matters because the game reports those constantly in combat. After a storage window opens, it is checked once a second for about six seconds, because its contents can arrive late.

### 2. Reading what you own

Only gear is counted. High quality and normal versions are treated as the same piece.

| Place | When it can be read |
|---|---|
| Bags, armoury chest, equipped gear | Any time |
| Armoire | After you open it |
| Glamour dresser | After you open it, until you change zones |
| Saddlebags | After you open them |
| Retainers' bags and worn gear | Only while that retainer's inventory is open |

A dresser slot can hold a whole outfit, so the pieces inside it are counted one by one, and missing ones are left out. Items you have for sale on the market board aren't counted.

### 3. Remembering the rest

The last contents of the armoire, dresser, saddlebags and each retainer are saved for every character. A place that isn't loaded is never mistaken for an empty one. If a saved file is damaged, it is set aside and scanning starts over.

### 4. Updating LazyLoot

Every owned piece gets an item rule in LazyLoot, set to **Pass** by default. LazyLoot keeps its settings in memory and rewrites its whole file each time it saves, so a change made to `LazyLoot.json` while you play would be lost. This plugin changes the rules LazyLoot has loaded, then has LazyLoot save them.

LazyLoot's settings are copied once, before the first change.

### 5. Leaving your own rules alone

The plugin remembers which rules it made and only touches those.

- A rule you made yourself always wins, even for gear you own.
- If you change one of the plugin's rules or switch it off, it becomes yours. That is how you make an exception.
- LazyLoot shares its rules between characters, so the plugin swaps its own when you log in on another one.

### What it reads and writes

| Reads | Writes |
|---|---|
| The gear in your storage | Item rules in LazyLoot's settings |
| Your character's ID, to keep characters apart | Its settings and saved scans |
| LazyLoot's settings | One copy of LazyLoot's settings from before the first change |

It makes no web requests, sends nothing to the game's servers and makes no rolls itself. LazyLoot does the rolling.

## Limits

- **Big game patches break it for a while.** It has to be checked and rebuilt when Dalamud moves to a new API level.
- **LazyLoot updates can break it.** LazyLoot has no official way for other plugins to change its rules. If its settings aren't recognised, the plugin says so and changes nothing.
- **Two copies in one chest:** LazyLoot may roll on both, because you don't own either yet.
- **Second copies:** if you want two of the same ring, switch off that ring's rule in LazyLoot.
- **Skip rules beat LazyLoot's other settings**, including upgrades and the weekly lockout option.
- **Other old gear is still greeded.** LazyLoot can't tell armoire gear from the rest.
- **Changes made while the plugin is off** aren't seen until you open that storage again.

Third-party tools are against the game's terms of service. Use this at your own risk.

If something looks wrong, open an issue with what the window says and any lines about Owned Loot from `/xllog`.

## Removing it

1. With LazyLoot turned on, hold Ctrl and press **Remove my rules**. Otherwise the rules stay in LazyLoot.
2. Uninstall it in `/xlplugins`.

The copy of your old LazyLoot settings is `LazyLoot.backup.json`, in `%appdata%\XIVLauncher\pluginConfigs\OwnedLoot`.

## For developers

Building needs the .NET 10 SDK and a Dalamud installation:

```
dotnet build src -c Release
dotnet run --project tests/Tests
```

On other systems, add `-p:DalamudLibPath=/path/to/dalamud/` with the slash at the end.

| File | Contents |
|---|---|
| `Plugin.cs`, `MainWindow.cs`, `Configuration.cs` | Start-up, command, window, settings |
| `ScanSchedule.cs` | When a scan is due |
| `GameReader.cs` | Everything that reads from the game |
| `CharacterStore.cs` | Saved scans for each character |
| `RuleSync.cs` | Which rules to add, change and remove |
| `LazyLootBridge.cs` | Everything that touches LazyLoot |
| `tests/` | Automated tests, with a small stand-in for LazyLoot |

**To release a new version**, raise the number in `src/OwnedLoot.csproj`, `src/OwnedLoot.json` and `repo.json`, build it, and put `OwnedLoot.dll`, `OwnedLoot.json` and `OwnedLoot.deps.json` from `src/bin` in `dist/OwnedLoot.zip`. The workflow in `.github/workflows/build.yml` runs the tests and checks that the numbers match. [FFXIVmods](https://github.com/SkulledRabbit/FFXIVmods) picks up the new `repo.json` within about half an hour, and players then get the update in the plugin installer.

## Credits and licence

- Code and documentation written by **Claude** (Anthropic).
- [Dalamud](https://github.com/goatcorp/Dalamud), [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs) and [Lumina](https://github.com/NotAdam/Lumina), which it is built on.
- [LazyLoot](https://github.com/PunishXIV/LazyLoot), which does the rolling. Its source was used to learn how its rules work.
- [Dungeon Drip](https://github.com/Spibane/DungeonDrip), whose source was used to learn how the armoire, dresser and retainers are read.

Licensed under the [GNU AGPL v3](LICENSE). This project isn't affiliated with Square Enix, Anthropic, or the plugins named here.

FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd.
