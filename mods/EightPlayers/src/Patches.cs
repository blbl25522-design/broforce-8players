using System.Reflection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using Rewired;
using UnityEngine;
using Utility.Platforms.Desktop;

namespace EightPlayers
{
    // ---------- Rewired: 4 gamepad players -> 8 ----------
    internal static class RewiredPlayers
    {
        /// <summary>Clones Rewired player id 3 until ids 0..7 exist. Returns true if players were added.</summary>
        public static bool AddPlayers(Rewired.Data.UserData data)
        {
            try
            {
                int[] ids = data.GetPlayerIds();
                if (ids.Contains(Slots.Gamepads - 1))
                {
                    Main.Log("Rewired already has players: " + string.Join(", ", ids.Select(id => id + ":" + data.GetPlayerNameById(id)).ToArray()));
                    return false;
                }
                Main.Log("Rewired players before: " + string.Join(", ", ids.Select(id => id + ":" + data.GetPlayerNameById(id)).ToArray()));
                int template = Array.IndexOf(ids, 3);
                if (template < 0) { Main.Log("Rewired: player id 3 not found, not adding players."); return false; }
                int guard = 0;
                while (!data.GetPlayerIds().Contains(Slots.Gamepads - 1) && guard++ < 8)
                    data.DuplicatePlayer(template);
                Main.Log("Rewired players after: " + string.Join(", ", data.GetPlayerIds().Select(id => id + ":" + data.GetPlayerNameById(id)).ToArray()));
                return true;
            }
            catch (Exception e) { Main.Log("Rewired AddPlayers failed: " + e); return false; }
        }

        /// <summary>The mod loads after Rewired has initialised: add the players to its data and re-initialise it.</summary>
        public static void EnsureAfterInit()
        {
            var mgr = UnityEngine.Object.FindObjectOfType<InputManager_Base>();
            if (mgr == null) { Main.Log("Rewired InputManager not found yet."); return; }
            if (AddPlayers(mgr.userData) && ReInput.isReady)
            {
                ReInput.Reset();
                Main.Log("Rewired reset; players now " + ReInput.players.playerCount);
            }
            try
            {
                foreach (var pl in ReInput.players.GetPlayers(true))
                    Main.Log($"  RW player id={pl.id} name={pl.name} joysticks={pl.controllers.joystickCount} [{string.Join(",", pl.controllers.Joysticks.Select(j => j.name).ToArray())}]");
                var c = ReInput.configuration;
                Main.Log($"Rewired config: autoAssignJoysticks={c.autoAssignJoysticks} maxJoysticksPerPlayer={c.maxJoysticksPerPlayer} useXInput={c.useXInput} joysticks={ReInput.controllers.joystickCount}");
            }
            catch (Exception e) { Main.Log("config read failed: " + e.Message); }
        }

        public static string Describe()
        {
            try { return ReInput.isReady ? ReInput.players.playerCount.ToString() : "not ready"; }
            catch { return "?"; }
        }
    }

    [HarmonyPatch(typeof(InputManager_Base), "Initialize")]
    static class Rewired_Initialize_Patch
    {
        static void Prefix(InputManager_Base __instance) => RewiredPlayers.AddPlayers(__instance.userData);
    }

    // ---------- controller "users": one per controller ID 0..11 ----------
    internal static class ControllerUsers
    {
        public static bool Done;

        public static void Extend(object manager)
        {
            if (!(manager is DesktopControllerUserManagerBase)) return;
            var users = Traverse.Create(manager).Field("users").GetValue<List<DesktopControllerUserBase>>();
            if (users == null) return;
            for (int i = users.Count; i < Slots.ControllerIds; i++)
            {
                var tmpl = users.Count > 0 ? users[users.Count - 1] : null;
                DesktopControllerUserBase u = null;
                if (tmpl != null && !(tmpl is SteamControllerUser))
                {
                    var platformField = AccessTools.Field(tmpl.GetType(), "platform") ?? AccessTools.Field(tmpl.GetType(), "_platform");
                    try { u = (DesktopControllerUserBase)Activator.CreateInstance(tmpl.GetType(), platformField?.GetValue(tmpl), i); } catch { }
                }
                users.Add(u ?? new SteamControllerUser(i));
            }
            Main.Log("Controller users: " + users.Count);
        }

        /// <summary>The platform is usually created before the mod loads; extend its manager in place.</summary>
        public static void TryExtendExisting()
        {
            if (Done) return;
            var platform = SingletonMono<Utility.Platforms.Platform>.Instance;
            if (platform == null) return;
            var mgr = Traverse.Create(platform).Field("_controllerManager").GetValue();
            if (mgr == null) return;
            Extend(mgr);
            Done = true;
        }
    }

    [HarmonyPatch(typeof(DesktopControllerUserManager), MethodType.Constructor)]
    static class DesktopUsers_Patch
    {
        static void Postfix(DesktopControllerUserManager __instance) => ControllerUsers.Extend(__instance);
    }

    [HarmonyPatch(typeof(DesktopControllerUserBase), nameof(DesktopControllerUserBase.SetControllerVibration))]
    static class Vibration_Patch
    {
        public static int PadIndex(int controllerId) => controllerId >= 4 ? controllerId - 4 : controllerId;

        // "GamepadId % 4" -> PadIndex(GamepadId), so pads 5-8 (IDs 8-11) rumble the right Rewired player
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> ins)
        {
            var list = ins.ToList();
            for (int i = 0; i < list.Count - 1; i++)
                if (list[i].opcode == OpCodes.Ldc_I4_4 && list[i + 1].opcode == OpCodes.Rem)
                {
                    list[i] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Vibration_Patch), nameof(PadIndex))) { labels = list[i].labels };
                    list.RemoveAt(i + 1);
                    break;
                }
            return list;
        }
    }

    // ---------- never hand out slot 5 ----------
    [HarmonyPatch(typeof(HeroController), "GetNextUnusedPlayerNumber")]
    static class NextUnused_Patch
    {
        static bool Prefix(ref int __result)
        {
            __result = -1;
            foreach (int s in Slots.All) if (!HeroController.IsPlaying(s)) { __result = s; break; }
            return false;
        }
    }

    [HarmonyPatch(typeof(HeroController), nameof(HeroController.GetNthAvailableSlot))]
    static class NthAvailable_Patch
    {
        static bool Prefix(int n, ref int __result)
        {
            __result = -1;
            int k = 0;
            foreach (int s in Slots.All)
                if (!HeroController.IsPlaying(s)) { if (k == n) { __result = s; break; } k++; }
            return false;
        }
    }

    [HarmonyPatch(typeof(HeroController), "MonitorPlayerDropin")]
    static class Dropin_Patch
    {
        static bool Prefix(int playernum) => playernum != Slots.ReservedSlot;
    }

    [HarmonyPatch(typeof(HeroController), nameof(HeroController.AddLocalPlayer))]
    static class AddLocal_Patch
    {
        static bool Prefix(int playernum) => playernum != Slots.ReservedSlot;
    }

    [HarmonyPatch(typeof(HeroController), nameof(HeroController.GetDefaultPlayerName))]
    static class DefaultName_Patch
    {
        // called with slot + 1; show P1..P8
        static void Postfix(int playerID, ref string __result)
        {
            int order = Slots.Order(playerID - 1);
            if (order >= 0) __result = "P" + (order + 1);
        }
    }

    // ---------- deathmatch: slots 6-8 are players, not "> 5" special teams ----------
    [HarmonyPatch(typeof(GameModeController), nameof(GameModeController.DoesPlayerNumDamage))]
    static class Damage_Patch
    {
        static bool Prefix(int fromNum, int toNum, ref bool __result)
        {
            if (fromNum <= Slots.ReservedSlot || fromNum >= Slots.ArraySize) return true;
            var mode = GameModeController.GameMode;
            if (mode == GameMode.DeathMatch || mode == GameMode.BroDown || mode == GameMode.SuicideHorde)
            {
                __result = fromNum != toNum;
                return false;
            }
            return true;
        }
    }

    // ---------- HUD for players 5-8: stacked inside the four corners ----------
    [HarmonyPatch(typeof(PlayerHUD), "SetPosition")]
    static class HudPosition_Patch
    {
        static bool reentry;

        static readonly Dictionary<PlayerHUD, Vector3> baseScale = new Dictionary<PlayerHUD, Vector3>();
        /// <summary>HUD size: full with up to 4 players, smaller with 5-8 so the panels don't cover the screen.</summary>
        public static float WantedScale => HeroController.GetPlayersPlayingCount() > 4 ? Main.Settings.HudScale : 1f;

        public static void ApplyScale(PlayerHUD hud, float s)
        {
            if (!baseScale.TryGetValue(hud, out var b)) { b = hud.transform.localScale; baseScale[hud] = b; }
            hud.transform.localScale = b * s;
        }
        public static float CurrentScale(PlayerHUD hud) =>
            baseScale.TryGetValue(hud, out var b) && b.x != 0f ? hud.transform.localScale.x / b.x : 1f;

        static void Postfix(PlayerHUD __instance)
        {
            if (reentry) return;
            float s = WantedScale;
            ApplyScale(__instance, s);
            var tr = Traverse.Create(__instance).Field("playerNum");
            int slot = tr.GetValue<int>();
            int order = Slots.Order(slot);
            if (order < 4) return;
            int corner = order - 4;                  // P5 -> P1's corner, P6 -> P2's, ...
            try
            {
                reentry = true;
                tr.SetValue(corner);
                AccessTools.Method(typeof(PlayerHUD), "SetPosition").Invoke(__instance, null);
            }
            finally { tr.SetValue(slot); reentry = false; }
            var cam = Traverse.Create(__instance).Field("uICamera").GetValue<Camera>();
            float worldWidth = cam != null ? cam.orthographicSize * 2f * cam.aspect : 400f;
            int dir = (corner % 2 == 0) ? 1 : -1;    // left corners shift right, right corners shift left
            __instance.transform.position += new Vector3(dir * worldWidth * 0.22f * s, 0f, 0f);
        }
    }

    /// <summary>Re-lays out HUDs when the number of players crosses 4.</summary>
    [HarmonyPatch(typeof(PlayerHUD), "LateUpdate")]
    static class HudRescale_Patch
    {
        static readonly MethodInfo SetPos = AccessTools.Method(typeof(PlayerHUD), "SetPosition");
        static void Postfix(PlayerHUD __instance)
        {
            if (Mathf.Abs(HudPosition_Patch.CurrentScale(__instance) - HudPosition_Patch.WantedScale) > 0.01f)
                SetPos.Invoke(__instance, null);
        }
    }
}
