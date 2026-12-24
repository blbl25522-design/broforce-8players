using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace EightPlayers
{
    /// <summary>Unity errors -> UMM log (the game writes no Unity log), deduplicated.</summary>
    internal static class ErrorLog
    {
        static readonly Dictionary<string, int> seen = new Dictionary<string, int>();
        static bool hooked;

        public static void Hook()
        {
            if (hooked) return;
            hooked = true;
            Application.logMessageReceived += OnLog;
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            string firstFrame = (stack ?? "").Split('\n').FirstOrDefault() ?? "";
            string key = condition + "|" + firstFrame;
            seen.TryGetValue(key, out int n);
            seen[key] = ++n;
            if (n <= 2 || n % 200 == 0)
            {
                var frames = string.Join(" <- ", (stack ?? "").Split('\n').Take(5).Select(s => s.Trim()).ToArray());
                Main.Log($"[{type} x{n}] {condition} @ {frames}");
            }
        }
    }

    /// <summary>F8: live per-player input, to diagnose controllers.</summary>
    internal class InputOverlay : MonoBehaviour
    {
        public static bool Visible;
        static GUIStyle style;

        public static void Create()
        {
            var go = new GameObject("EightPlayers.InputOverlay");
            DontDestroyOnLoad(go);
            go.AddComponent<InputOverlay>();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8)) Visible = !Visible;
        }

        void OnGUI()
        {
            if (!Visible) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, richText = true };
            var sb = new StringBuilder("<b>EightPlayers input (F8)</b>\n");
            foreach (int s in Slots.All)
            {
                if (!HeroController.IsPlaying(s)) continue;
                int c = HeroController.playerControllerIDs[s];
                bool up = false, down = false, left = false, right = false, fire = false, jump = false, special = false, hf = false, g = false, sprint = false;
                InputReader.GetInput(c, ref up, ref down, ref left, ref right, ref fire, ref jump, ref special, ref hf, ref g, ref sprint);
                var p = HeroController.players != null && s < HeroController.players.Length ? HeroController.players[s] : null;
                sb.Append($"P{Slots.Order(s) + 1} slot {s} ctl {c} bot {(HeroController.UseBotBrain[s] ? 1 : 0)} mine {(p != null && p.IsMine ? 1 : 0)} : ");
                sb.Append(Flag("L", left)).Append(Flag("R", right)).Append(Flag("U", up)).Append(Flag("D", down))
                  .Append(Flag("Fire", fire)).Append(Flag("Jump", jump)).Append(Flag("Spec", special)).Append(Flag("Melee", hf));
                if (c >= 4)
                {
                    var rp = Rewired.ReInput.players.GetPlayer(c - 4);
                    if (rp != null)
                    {
                        var names = rp.controllers.Joysticks.Select(j => j.name).ToArray();
                        sb.Append($"  rw{c - 4} [{string.Join(",", names)}]");
                    }
                }
                sb.Append('\n');
            }
            sb.Append("Joysticks: ");
            foreach (var j in Rewired.ReInput.controllers.Joysticks)
            {
                var owner = Rewired.ReInput.players.AllPlayers.FirstOrDefault(pl => pl.controllers.ContainsController(j));
                sb.Append($"{j.id}:{j.name}->{(owner != null ? owner.id.ToString() : "-")}  ");
            }
            GUI.Box(new Rect(10, 10, Screen.width - 20, 24 + 20 * 10), sb.ToString(), style);
        }

        static string Flag(string n, bool on) => on ? $"<color=lime>{n}</color> " : $"<color=grey>{n}</color> ";
    }

    /// <summary>Debug bots must not leave the bot brain switched on for a human who later takes that slot.</summary>
    internal static class BotFlags
    {
        static readonly Dictionary<int, float> added = new Dictionary<int, float>();

        public static void Added(int slot) => added[slot] = Time.realtimeSinceStartup;

        public static void Tick()
        {
            var ub = HeroController.UseBotBrain;
            if (ub == null || added.Count == 0) return;
            foreach (var kv in added.ToList())
            {
                if (Time.realtimeSinceStartup - kv.Value < 5f) continue;
                if (!HeroController.IsPlaying(kv.Key))
                {
                    if (kv.Key < ub.Length) ub[kv.Key] = false;
                    added.Remove(kv.Key);
                    Main.Log($"Bot brain cleared for free slot {kv.Key}");
                }
            }
        }
    }
}

namespace EightPlayers
{
    /// <summary>Logs what happens to a hero's jump press (temporary diagnostic).</summary>
    internal static class JumpProbe
    {
        public static bool Enabled = false;
        static int logged;
        static readonly AccessTools.FieldRef<TestVanDammeAnim, bool> bJump = AccessTools.FieldRefAccess<TestVanDammeAnim, bool>("buttonJump");
        static readonly AccessTools.FieldRef<TestVanDammeAnim, bool> bWasJump = AccessTools.FieldRefAccess<TestVanDammeAnim, bool>("wasButtonJump");
        static readonly AccessTools.FieldRef<TestVanDammeAnim, bool> bFire = AccessTools.FieldRefAccess<TestVanDammeAnim, bool>("fire");
        static readonly AccessTools.FieldRef<TestVanDammeAnim, bool> bWasFire = AccessTools.FieldRefAccess<TestVanDammeAnim, bool>("wasFire");
        static readonly System.Reflection.MethodInfo canJump = AccessTools.Method(typeof(TestVanDammeAnim), "CanJumpOffGround");

        public static void Log(string s) { if (logged++ < 150) Main.Log("[probe] " + s); }
        static readonly int[] jumps = new int[Slots.ArraySize], fires = new int[Slots.ArraySize], presses = new int[Slots.ArraySize];
        static float nextSummary;
        public static void Tick()
        {
            if (!Enabled || Time.realtimeSinceStartup < nextSummary) return;
            nextSummary = Time.realtimeSinceStartup + 10f;
            var sb = new StringBuilder("[probe] per slot jumpPress/jumped/fire:");
            bool any = false;
            foreach (int s in Slots.All) if (presses[s] + jumps[s] + fires[s] > 0) { any = true; sb.Append($" s{s}={presses[s]}/{jumps[s]}/{fires[s]}"); }
            if (any) Main.Log(sb.ToString() + $" fps={1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f):0}");
        }
        static void Count(int[] a, int p) { if (p >= 0 && p < a.Length) a[p]++; }

        [HarmonyPatch(typeof(TestVanDammeAnim), "CalculateMovement")]
        static class CalcMove
        {
            static void Prefix(TestVanDammeAnim __instance)
            {
                if (!Enabled || !__instance.IsHero) return;
                var u = __instance;
                if (bJump(u) && !bWasJump(u))
                {
                    Count(presses, u.playerNum);
                    var tr = Traverse.Create(u);
                    bool can = false; try { can = (bool)canJump.Invoke(u, null); } catch { }
                    Log($"P{u.playerNum} jump press: state={u.actionState} health={u.health} canJumpOffGround={can} ducking={tr.Field("ducking").GetValue()} " +
                        $"lastJumpAgo={Time.time - tr.Field("lastJumpTime").GetValue<float>():0.00} quicksand={tr.Field("isInQuicksand").GetValue()} frozen={tr.Field("frozenTime").GetValue()} " +
                        $"impaled={tr.Field("impaledByTransform").GetValue() != null} y={u.Y:0.0} ground={tr.Field("groundHeight").GetValue()} yI={u.yI:0.0} t={Time.frameCount}");
                }
                if (bFire(u) && !bWasFire(u)) Count(fires, u.playerNum);
                if (bFire(u) && !bWasFire(u) && u.playerNum >= 4) Log($"P{u.playerNum} fire press t={Time.frameCount} dt={Time.deltaTime:0.000}");
            }
        }

        [HarmonyPatch(typeof(TestVanDammeAnim), "Jump")]
        static class DoJump
        {
            static void Postfix(TestVanDammeAnim __instance, bool wallJump)
            { if (Enabled && __instance.IsHero) Count(jumps, __instance.playerNum); if (Enabled && __instance.IsHero && __instance.playerNum >= 4) Log($"P{__instance.playerNum} JUMPED wall={wallJump} yI={__instance.yI:0.0} t={Time.frameCount}"); }
        }

        [HarmonyPatch(typeof(TestVanDammeAnim), "CheckInput")]
        static class ChkIn
        {
            static bool last;
            static void Postfix(TestVanDammeAnim __instance)
            {
                if (!Enabled || !__instance.IsHero) return;
                bool j = bJump(__instance);
                if (j && !bWasJump(__instance)) Log($"P{__instance.playerNum} CheckInput got jump (mine={__instance.IsMine}) t={Time.frameCount}");
            }
        }
    }
}
