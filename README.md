# Broforce: 8 Players local co-op (+ optional Arabic)

Two **separate** [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) mods for Broforce:

| Mod | What it does | Download |
|---|---|---|
| **8 Players (Local Co-op)** | Up to 8 players on one PC, in English like the base game | `EightPlayers-1.0.0.zip` |
| **Arabic Localization** *(optional)* | Full Arabic for the game's menus and HUD, and for the Mod Manager window | `ArabicLocalization-1.0.0.zip` |

You don't need the Arabic mod to use 8 Players. Install only the zips you want from the [Releases](../../releases) page.

![All 8 heroes in the group shot](docs/screenshots/group-picture.jpg)

## 8 Players: features
- **Up to 8 local players**: keyboard plus up to 8 gamepads. Works in Arcade/Campaign and Versus (Deathmatch etc.).
- **Join with Start**: press Start (Options on PlayStation pads) or Enter on the keyboard. Fire no longer joins, so a late joiner doesn't pick a hero by accident. You can turn this off.
- **Full hero roster in Versus**: every hero is unlocked and laid out in one grid; move with the arrows.
- **Unique heroes**: a hero someone has picked is greyed out and nobody else can take it. You can turn this off.
- **Group shot fits everyone**: all chosen heroes stand side by side on the flag, not just 4.
- **Compact player HUD**: with more than 4 players the corner panels shrink so they don't cover the screen. The size is a slider.
- More spawn cages, its own colour for each of players 5–8, and a one-column score screen for 8 players.
- **No stuck "Ready" screen**: any player can press Fire, Jump or Start to ready up, and after 15 seconds the round continues anyway.

![Hero select](docs/screenshots/hero-select.jpg) ![Arcade with 8 players](docs/screenshots/arcade-8-players.jpg)

## Arabic Localization: features
- Arabic for all menus, HUD texts and results, with correct right-to-left letter joining. The fallback font is Tahoma.
- Translates the Unity Mod Manager window and the 8 Players settings too.

![Join screen in Arabic](docs/screenshots/join-with-start.jpg)

## Install
1. Install **Unity Mod Manager** (0.23 or newer; tested with 0.34.2) for Broforce.
2. Either:
   - drag the zip onto the UMM installer's **Mods** tab, or
   - unzip it into `Broforce/Mods/`, so that you get `Broforce/Mods/EightPlayers/EightPlayers.dll`.
3. Start the game. Open the mod settings with **Ctrl+F10**.
   - *Tip:* to stop the UMM window from popping up at every start, untick **Show on start** in its Settings tab.

## Settings (8 Players)
- **Join with Start** (pads) / Enter (keyboard) instead of Fire. Default: on.
- **Unique heroes in Versus**. Default: on.
- **Player panel size** with more than 4 players. Default: 0.55.
- **Debug keys**. Default: off.
  - F9 adds a virtual gamepad player that walks, jumps and fires by itself, for testing without 8 pads.
  - F7 finishes the level.

## Known limits
- **Local play only.** Online play with more than 4 players is not supported.
- **Testing:** tested with a keyboard plus 7 virtual pads. Reports from real 8-pad setups are welcome; please open an issue and include `Broforce_beta_Data/Managed/UnityModManager/Log.txt`.
- **Game version:** built against Broforce build 3148 (Dec 2023).
  - After a game update, the patch list may need regenerating: run `tools/IlScan` on your `Assembly-CSharp.dll`.

## Build from source
1. Install the .NET SDK and own the game. No game files are in this repository.
2. Build each mod:
   ```
   cd mods/EightPlayers
   dotnet build -c Release -p:GameDir="C:\Path\To\Broforce"
   ```
   - The build copies the mod into `GameDir\Mods`.
   - Add `-p:Deploy=false` to skip that copy.
3. If you need to regenerate the patch list, run:
   ```
   dotnet run --project tools/IlScan -- "<Broforce>\Broforce_beta_Data\Managed\Assembly-CSharp.dll" mods/EightPlayers/src/PatchTargets.g.cs
   ```
   This rewrites `PatchTargets.g.cs`, the list of game methods whose hard-coded "4 players" limits get patched.

How it works and what was found along the way: [docs/DEV_NOTES.md](docs/DEV_NOTES.md).

## Credits
- **Broforce** by Free Lives / Devolver Digital. This is an unofficial fan mod, not affiliated with them.
- **Unity Mod Manager** by newman55. **Harmony** by Andreas Pardeike.

## License
MIT, see [LICENSE](LICENSE). This covers the mods' own code and translations only.

---

## بالعربي

مودان **منفصلان** للعبة Broforce:
- **8 Players**: حتى 8 لاعبين على نفس الجهاز، والقوائم بالإنجليزي مثل اللعبة الأصلية.
- **Arabic Localization** (اختياري): تعريب كامل للقوائم والواجهة ولنافذة المودات.

من لا يريد التعريب يحمّل ملف `EightPlayers` فقط. ومن يريده يحمّل الملفين معاً.

**التثبيت:**
1. ثبّت Unity Mod Manager.
2. فكّ الضغط داخل `Broforce/Mods/`.
3. افتح إعدادات المودات بـ **Ctrl+F10**.

**الانضمام:** بزر **ستارت** (Options في يد البلايستيشن)، أو بزر **Enter** من الكيبورد.
