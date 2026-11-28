# DQM3 Randomizer

*by **wizzy***

Randomizer for **Dragon Quest Monsters: The Dark Prince** (Steam PC version).
Wild monsters, recruits, starter, synthesis, skills, items, stats, sizes:
every seed gives you a different game.

> 🇫🇷 *[Version française](README.fr.md)*

### ⬇️ [Download the latest version](../../releases/latest)
Get **DQM3-Randomizer-v1.0.zip** from the release page (not "Source code"): the mod DLL is inside, in the `Mods` folder.

### 💬 [Join the Discord community](https://discord.gg/RPmyrrx4re)
Share your seeds and teams, race your friends, get help with installation and report bugs.

---

## Features

| Option | What it does |
|---|---|
| **Wild monsters** | Every monster on the map becomes another species, including species normally only obtainable through synthesis. Level, stats and scout chance stay those of the area. Also visible on the map. |
| **Recruiting** | The recruited monster joins your party as another species. |
| **Starter** | Your very first monster is random (requires a new game). |
| **Synthesis** | Every recipe gives a random species, of any rank. Every species remains obtainable. |
| **Skills** | Every species gets random skills (recruits, synthesis, enemies). |
| **Items** | Chests, ground items and monster drops can contain any item. Key story items are never changed. |
| **Full random stats** | Every stat of every wild monster is rolled between 1 and 999. Recruited monsters keep them. |
| **Random size** | Every wild monster gets a random size, visible on the map and the same in battle. |

Combinable rules: **keep rank**, **keep family**, **include bosses**.

---

## Screenshots

<p align="center">
  <img src="screenshots/desert-giant-dragons.jpg" width="100%" alt="Giant dragons in the desert">
  <br><i>Random sizes: giant dragons roaming the desert</i>
</p>

<table>
  <tr>
    <td width="50%"><img src="screenshots/meadow.jpg" alt="Randomized monsters in a meadow"></td>
    <td width="50%"><img src="screenshots/candy-land.jpg" alt="Randomized monsters in the candy land"></td>
  </tr>
  <tr>
    <td width="50%"><img src="screenshots/volcano.jpg" alt="Randomized monster in the volcano"></td>
    <td width="50%"><img src="screenshots/starry-night.jpg" alt="Randomized monster under the starry sky"></td>
  </tr>
  <tr>
    <td colspan="2" align="center"><img src="screenshots/factory.jpg" width="50%" alt="Randomized monsters in the factory"></td>
  </tr>
</table>
<p align="center"><i>Every monster in these screenshots was randomized — none of them normally live there.</i></p>

- **Seed**: same seed + same options = exactly the same game. Perfect for racing a friend on the same run.
- **Control panel in English and French** (FR / EN switch in the top right corner).
- **Spoiler**: the mod writes a full spoiler log (names in your game's language), searchable from the panel.
- **Nothing is changed on disk**: everything happens in memory, every time the game starts. To uninstall, just delete the DLL.

---

## Installation (players)

### Requirements
1. **Dragon Quest Monsters: The Dark Prince** on Steam (PC).
2. **[MelonLoader](https://github.com/LavaGang/MelonLoader/releases) 0.7.x** installed on the game, then **start the game once** (MelonLoader sets up its files on first launch).
3. **[Python 3.10+](https://www.python.org/downloads/)** for the control panel (check *Add Python to PATH* during installation).

### Steps
1. Download the latest version from the **Releases** tab of this repository.
2. Copy `DQM3Randomizer.dll` into the game's `Mods` folder
   (default: `C:\Program Files (x86)\Steam\steamapps\common\DRAGON QUEST MONSTERS 3\Mods`).
3. Extract the rest of the zip anywhere you like, then double-click **`run_randomizer.bat`**.
   The panel opens in your browser: `http://127.0.0.1:8282`.
4. Pick your options and seed, click **Randomize**, then start the game.

> The panel finds the game on its own (Steam libraries). If it can't, create a `game_path.txt`
> file next to `app.py` containing the game folder, on a single line.

### When does the randomization happen?
As soon as you load your save and enter **any area** (even a town — no need to be somewhere
with monsters), the mod randomizes everything and writes the spoiler log.

### Viewing the spoiler
Once you're in game, click the **Reload** button **in the control panel** to display the spoiler
(what each monster became, recipes, drops…). This button only refreshes the panel — you don't need
to reload anything in the game, and the randomizer works even if you never open the spoiler.

### Changing options
Click **Randomize** in the panel, then **restart the game**: the mod only reads the options at startup.

---

## Good to know

- The starter and monsters already in your save keep their skills; chests you already opened stay empty.
- Tutorial monsters, bosses and scripted battles are not changed (except strong field monsters with the *Include bosses* option).
- A species only appears in the wild at a level where the game normally spawns it: an X-rank in the first area can be weak… or very strong, depending on your options.
- Tested with MelonLoader 0.7.3. A game update may break the mod.

---

## Building from source

Requirements: **.NET SDK 8**, MelonLoader installed on the game and the game started once.

```
build_mod.bat
```

The script builds `src/DQM3Randomizer` and copies the DLL into the game's `Mods` folder.
If the game is not in the default Steam folder, put its path in `game_path.txt`
or build manually:

```
dotnet build src\DQM3Randomizer\DQM3Randomizer.csproj -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\DRAGON QUEST MONSTERS 3"
```

### Project layout
```
app.py                    Control panel (NiceGUI): options, seed, spoiler
run_randomizer.bat        Starts the panel
build_mod.bat             Builds the mod
src/DQM3Randomizer/       MelonLoader mod (C#)
  RandomizerCore.cs       All the randomization logic
  MonsterDatabase.cs      Reads the game's tables (species, ranks, families, names)
  SpoilerLog.cs           Text + JSON spoiler log
  ConfigBridge.cs         Reads the config written by the panel
  Patches/                Harmony hooks (encounters, sizes, recruiting, starter)
```

### How it works
The panel writes `Mods/DQM3Randomizer_config.json`. When the game starts, the mod reads this config,
then, once the game has loaded its tables, edits those tables in memory (enemies, species, recipes,
items…) based on the seed. A few Harmony hooks handle what doesn't go through the tables (size on
the map, recruits, starter). All data comes from the game itself at runtime: no game file is
redistributed or modified.

---

## Bug reports & contact

Found a bug or have a suggestion? Post it in the **[community Discord server](https://discord.gg/RPmyrrx4re)**
(#bug-reports), reach me directly on **Discord: `wizzyyy9`**, or open an [issue](../../issues) on this repository.

To help me fix it quickly, please send:
- your log file: `MelonLoader\Latest.log` in the game folder,
- your **seed** and the options you enabled,
- what happened, and when (on the map, in battle, while recruiting…).

---

## Disclaimer

**Unofficial** fan mod, not affiliated with Square Enix. *Dragon Quest* and all related names,
characters and content belong to their respective owners. This repository contains no game data
or game files. Back up your save before playing with mods.

Inspired by [dqmj2-randomizer](https://github.com/Wire0n-misc/dqmj2-randomizer).

## License

Code released under the [MIT license](LICENSE) © 2026 wizzy — you're free to reuse and modify it,
as long as you keep the copyright notice. The license only covers this project's code, not the game.
