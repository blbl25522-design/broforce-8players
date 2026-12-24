using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace EightPlayers
{
    public class Settings : UnityModManager.ModSettings
    {
        public float HudScale = 0.55f;
        public bool JoinWithStart = true;
        public bool UniqueHeroes = true;
        public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);
    }

    public static class Main
    {
        public static Settings Settings = new Settings();
        public static UnityModManager.ModEntry Mod;
        public static Harmony Harmony;
        static bool debugKeys = false;

        public static void Log(string s) => Mod?.Logger.Log(s);

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Mod = modEntry;
            try { Settings = UnityModManager.ModSettings.Load<Settings>(modEntry); } catch { Settings = new Settings(); }
            Harmony = new Harmony(modEntry.Info.Id);
            try
            {
                ErrorLog.Hook();
                ConstantPatcher.PatchAll(Harmony);
                StaticArrays.Resize();
                Harmony.PatchAll(Assembly.GetExecutingAssembly());
                UiArrays.PatchScreens(Harmony);
                RewiredPlayers.EnsureAfterInit();
                ControllerUsers.TryExtendExisting();
                Log("EightPlayers loaded: slots " + string.Join(",", Slots.All.Select(x => x.ToString()).ToArray()));
            }
            catch (Exception e)
            {
                Log("Load failed: " + e);
                return false;
            }
            modEntry.OnGUI = OnGUI;
            modEntry.OnUpdate = OnUpdate;
            modEntry.OnSaveGUI = me => Settings.Save(me);
            return true;
        }

        static void OnGUI(UnityModManager.ModEntry e)
        {
            GUILayout.Label("8 local players. Slots: 1-5 = game slots 0-4, 6-8 = slots 6-8 (slot 5 is the game's neutral team).");
            GUILayout.Label($"Patched {ConstantPatcher.PatchedMethods} methods / {ConstantPatcher.PatchedSites} constants. Rewired players: {RewiredPlayers.Describe()}");
            debugKeys = GUILayout.Toggle(debugKeys, "Debug keys: F9 adds a virtual gamepad player (walks, jumps, fires by itself), F7 finishes the level");
            HeroSelect.Enabled = GUILayout.Toggle(HeroSelect.Enabled, "Versus: free hero choice from the whole roster (arrows)");
            Settings.UniqueHeroes = GUILayout.Toggle(Settings.UniqueHeroes, "Versus: a hero picked by one player is greyed out for the others");
            Settings.JoinWithStart = GUILayout.Toggle(Settings.JoinWithStart, "Join with Start (pads) / Enter (keyboard) instead of Fire");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Player panel size with more than 4 players", GUILayout.ExpandWidth(false));
            Settings.HudScale = GUILayout.HorizontalSlider(Settings.HudScale, 0.35f, 1f, GUILayout.Width(200));
            GUILayout.Label(Mathf.RoundToInt(Settings.HudScale * 100) + "%", GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();
            UnlockAll_Patch.Enabled = GUILayout.Toggle(UnlockAll_Patch.Enabled, "Unlock every hero (not saved to your progress)");
        }

        static string overlay;
        static void OnUpdate(UnityModManager.ModEntry e, float dt)
        {
            ControllerUsers.TryExtendExisting();
            BotFlags.Tick(); JumpProbe.Tick(); ReadyGuard.Tick();
            if (overlay == null) { InputOverlay.Create(); overlay = "ok"; }
            if (debugKeys && Input.GetKeyDown(KeyCode.F9)) DebugBots.AddBot();
            if (debugKeys && Input.GetKeyDown(KeyCode.F7)) { Log("Debug: F7 level win"); GameModeController.LevelFinish(LevelResult.Success); }
        }
    }

    /// <summary>Static per-player arrays were sized 4 by the static constructors; grow them to 9.</summary>
    internal static class StaticArrays
    {
        static readonly Type[] Types = {
            typeof(HeroController), typeof(GameModeController), typeof(InputReader), typeof(HeroSelectController),
            typeof(JoinScreen), typeof(PlayerInventory), typeof(StatisticsController), typeof(LevelOverScreen)
        };

        public static void Resize()
        {
            foreach (var t in Types)
            {
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
                int size = t == typeof(InputReader) ? Slots.Gamepads : Slots.ArraySize;
                foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (!f.FieldType.IsArray || f.IsLiteral || f.FieldType.GetArrayRank() != 1) continue;
                    if (!(f.GetValue(null) is Array arr) || arr.Length != 4) continue;
                    f.SetValue(null, Grow(arr, size));
                    Main.Log($"  resized {t.Name}.{f.Name} 4 -> {size}");
                }
            }
        }

        /// <summary>Copies the array into a longer one; if all old entries are the same value (-1, NoID, ""), new ones get it too.</summary>
        public static Array Grow(Array arr, int size)
        {
            var et = arr.GetType().GetElementType();
            var res = Array.CreateInstance(et, size);
            Array.Copy(arr, res, System.Math.Min(arr.Length, size));
            object first = arr.Length > 0 ? arr.GetValue(0) : null;
            bool uniform = first != null && arr.Cast<object>().All(x => Equals(x, first));
            if (uniform)
                for (int i = arr.Length; i < size; i++) res.SetValue(first, i);
            return res;
        }
    }

    internal static class DebugBots
    {
        public static void AddBot()
        {
            try
            {
                if (!Connect.IsOffline) { Main.Log("Debug bots only work offline."); return; }
                int slot = Slots.All.FirstOrDefault(s => !HeroController.IsPlaying(s) && HeroController.players[s] == null);
                if (HeroController.IsPlaying(slot)) { Main.Log("No free slot."); return; }
                int controller = -1;
                for (int c = Slots.ControllerIds - 1; c >= 4; c--)
                    if (!HeroController.playerControllerIDs.Contains(c)) { controller = c; break; }
                if (controller < 0) { Main.Log("No free controller id."); return; }
                // A virtual gamepad (scripted input through InputReader), so the hero runs the same code as a real pad.
                VirtualPads.Add(controller, slot);
                var hs = UnityEngine.Object.FindObjectOfType<HeroSelectController>();
                if (hs != null)
                    HarmonyLib.AccessTools.Method(typeof(HeroSelectController), "TryAddPlayer").Invoke(null, new object[] { controller, slot, PID.MyID });
                else
                    HeroController.RequestJoinGame(controller, PID.MyID, "PAD " + (Slots.Order(slot) + 1));
                Main.Log($"Debug bot requested: slot {slot}, controller {controller}");
            }
            catch (Exception e) { Main.Log("AddBot failed: " + e); }
        }
    }
}
