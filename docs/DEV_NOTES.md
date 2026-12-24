# Broforce mods — MODLOG

## Facts
- Game: D:\SteamLibrary\steamapps\common\Broforce, exe `Broforce_beta.exe`, data `Broforce_beta_Data`
- Unity 2017.4.7f1, Mono, .NET 3.5 profile. Input = Rewired (Rewired_Core.dll, obfuscated).
- Decompiled (outside repo): ~/broforce-decomp/acs (Assembly-CSharp), ilspycmd 8.2 (needs DOTNET_ROLL_FORWARD=Major)
- .NET 8 SDK installed to ~/.dotnet (user-local, via dotnet-install.ps1)
- Backup: ~/broforce-backup/{Managed,Saves}

## Loader
- Unity Mod Manager 0.34.2, Doorstop install done by hand (Console.exe needs a real console for ReadKey):
  - <game>/winhttp.dll (= winhttp_x64.dll), <game>/doorstop_config.ini
  - Managed/UnityModManager/{0Harmony.dll (2.2), dnlib.dll, UnityModManager.dll, .xml, Config.xml}
  - Config.xml = GameInfo "Broforce Beta" with GameExe Broforce_beta.exe (stock UMM profile expects Broforce.exe)
- Mods go in <game>/Mods/<Id>/Info.json + dll
- Uninstall: delete winhttp.dll + doorstop_config.ini + Managed/UnityModManager + Mods

## Mod 1: 8 local players (gamepads only)
- Player count 4 is hard-coded: `new X[4]` statics in HeroController, GameModeController, loops `i < 4`,
  `playerNum < 4 / <= 3` checks across many classes (TestVanDammeAnim etc.)
- Controller IDs: 0-3 keyboard, 4-7 gamepad = Rewired player (id-4). TOTAL_NUM_OF_CONTROL_IDS = 8.
  -> new: gamepads 4-11, Rewired players 0-7.
- Rewired: UserData.DuplicatePlayer(int) exists -> add 4 Rewired players in InputManager_Base.Initialize prefix.
- XInput hardware limit is 4 Xbox pads; extra pads must come via DirectInput/RawInput (to verify).
- PlayerHUD.SetPosition: switch on playerNum 0..3 corners -> need positions for 4..7.
- Scene-sized UI arrays (JoinScreen.playerDisplay, HeroSelectController.playerCards, LevelOverScreen.PlayerReadyText/Flag...)
- Map.GetSpawnPointPosition uses % spawnPoints.Count -> fine.

## Mod 1 result (verified 2026-12-23)
- Human slots {0,1,2,3,4,6,7,8} (5 = neutral team), IL transpiler over 154 methods / 213 sites, Slots.Remap.
- Platform controller users list extended at runtime to 12; F9 (debugKeys) adds an offline bot.
- Join screen 2x4, level shows 8 HUDs. Known: inner top/bottom HUDs overlap a little (4 HUDs > screen width),
  player bubbles over heroes only P1-P4 styled.

## Mod 2: Arabic menus (verified 2026-12-23)
- Adds "ar" to LanguageManager.Languages, own StringLanguageBank from data/ar.json (408 keys), sprite/material banks map to en.
- Font: Font.CreateDynamicFontFromOSFont(Tahoma, Arial, Segoe UI) as FallbackFont for "ar".
- ArabicShaper: presentation forms + lam-alef, tag-aware RTL reorder (keeps <color>, {0}, latin runs).
  Brackets with Arabic inside are not LTR tokens (bug seen in GIF option, fixed).
- Wrapped Text: TextGenerator on the logical string, reorder per line, right-align.
- Verified: main menu, options, Arcade/Normal/Offline, join screen, in-level HUD ("الأرواح"). en.json is a runtime dump: never ship.


## 2026-12-23 — jump / P5-8 lag root cause
- Symptom: nobody could jump; P5-8 laggy, delayed shots. F8 overlay showed Jump reaching InputReader.
- Cause: ConstantPatcher transpiler loop started at k=1, so `ldc.i4.4` at IL_0000 of PlayerInventory.ResetInventories
  was never rewritten: valueOrchestrators stayed [4] while the loop ran to 9 -> IndexOutOfRange in Awake ->
  flexPowers never created -> BroBase.Jump (player.HasFlexPower) threw NRE every press; P5-8 had null inventories
  -> exceptions every frame (PlayerHUD.LateUpdate, hero Update) = the lag.
- Fix: loop from k=0 (prev may be null). Verified: 8 players (P1 keyboard + 7 virtual pads), every jump press
  became a jump on all slots, zero exceptions.
- Debug F9 now adds a *virtual gamepad* player (scripted input injected in InputReader.GetInput) instead of BotBrain
  (BotBrain.GetInput NREs for debug bots). JumpProbe diagnostics in Diagnostics.cs, off by default.
- Camera: GetGetFollowPosition already loops 9 slots; vanilla keeps camera within 100px of the highest player,
  stuck P5-8 held it up before the fix.
- Mod Manager window translated (UmmArabic.cs: transpiler on UnityModManager.UI string literals, tab wrapper, columns).

## 2026-12-23 — round 3 (join with Start, taken heroes, group shot, HUD, stuck score screen)
- Join with Start: prefix on InputReader.GetControllerPressingJoinGame -> GetControllerPressingStart (pads) / Enter (keyboard). JoinScreen "buttonX" glyphs swapped for sprite "PS4_0001_Options" (no "buttonStart" sprite exists in the game). Verified: Z no longer joins, Enter does; OPTIONS glyph shown.
- Taken heroes: grid cells of heroes picked by another player SetColor(dark grey); Choose refuses them. Verified with 8 players.
- Group shot (HeroSelectController.RunEndAnimation postfix): view is Main Camera ortho size 144 (509 wide); portrait world width = 269.6 per unit localScale, pivot at bottom. Lay n portraits over 92% of the view, scale = min(1.2, slot*1.2/269.6), small ones centred in the flag band. selectionPortraits[0] renders an EMPTY mesh after being hidden -> FinaliseSelections now builds every portrait as an Instantiate copy. Verified 8/8 shown.
- Versus score screen hang: ScoreScreen waits on GameModeController.stillNeedToReady[slot] which only ShowPlayerScore clears by a confirm press. ReadyGuard (OnUpdate) also clears on fire/jump/Start/Enter, for non-playing slots, virtual pads, and for everybody after 15 s. Verified: timeout and P1 press both advance.
- Score rows: UiArrays' second column pushed rows off screen -> ScoreLayout stacks playing rows in one column (scale 4/n above 4). Scene rows 0-3 had empty avatars (same SpriteSM issue) -> replaced by copies in Awake postfix. Verified.
- StatisticsController.AddDeathmatchDeathObject: lists only made for 0-3 -> NRE for slots 4-8; prefix builds all 9.
- HUD shrink with >4 players (Settings.HudScale 0.55) verified in arcade.
