using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace EightPlayers
{
    /// <summary>Join with Start (pads) or Enter (keyboard) instead of Fire, everywhere the game asks "who wants to join".</summary>
    internal static class JoinStart
    {
        public static int PressingJoin()
        {
            int c = InputReader.GetControllerPressingStart();
            if (c < 0 && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) c = 0;
            return c;
        }

        [HarmonyPatch(typeof(InputReader), nameof(InputReader.GetControllerPressingJoinGame))]
        static class JoinGame_Patch
        {
            static bool Prefix(ref int __result)
            {
                if (!Main.Settings.JoinWithStart) return true;
                __result = PressingJoin();
                return false;
            }
        }

        /// <summary>The join screen shows a Fire (X/A/square) glyph next to "Join": hide it, the text says Start.</summary>
        [HarmonyPatch(typeof(JoinScreen), "Update")]
        static class JoinScreenGlyphs
        {
            static JoinScreen done;
            static void Postfix(JoinScreen __instance)
            {
                if (done == __instance || !Main.Settings.JoinWithStart) return;
                done = __instance;
                var borders = new HashSet<Graphic>(__instance.playerDisplay.Where(p => p != null && p.BorderImage != null).Select(p => (Graphic)p.BorderImage));
                var mats = new[] { __instance.XMaterial, __instance.AMaterial }.Where(m => m != null).Select(m => m.name).ToList();
                var log = new StringBuilder("JoinScreen images:");
                int hidden = 0;
                foreach (var g in __instance.GetComponentsInChildren<Graphic>(true))
                {
                    if (g is Text || borders.Contains(g)) continue;
                    string sprite = (g as Image)?.sprite?.name ?? "";
                    string mat = g.material != null ? g.material.name : "";
                    log.Append($" [{g.name}|{sprite}|{mat}]");
                    if (g is Image img && sprite == "buttonX")
                    {
                        if (StartSprite != null) { img.sprite = StartSprite; img.preserveAspect = true; } else img.enabled = false;
                        hidden++;
                    }
                }
                foreach (var r in __instance.GetComponentsInChildren<Renderer>(true))
                {
                    string mat = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                    log.Append($" <{r.name}|{mat}>");
                }
                Main.Log(log.ToString());
                Main.Log($"JoinScreen: hid {hidden} fire glyphs");
            }

            static Sprite startSprite; static bool searched;
            static Sprite StartSprite
            {
                get
                {
                    if (searched) return startSprite;
                    searched = true;
                    var all = Resources.FindObjectsOfTypeAll<Sprite>();
                    var names = all.Select(x => x.name).Where(n => { var l = n.ToLowerInvariant(); return l.Contains("start") || l.Contains("menu") || l.Contains("option") || l.Contains("button"); }).Distinct().ToArray();
                    Main.Log("Glyph sprites: " + string.Join(", ", names));
                    startSprite = all.FirstOrDefault(x => x.name == "PS4_0001_Options") ?? all.FirstOrDefault(x => x.name == "buttonStart") ?? all.FirstOrDefault(x => x.name.ToLowerInvariant().Contains("buttonstart"))
                                  ?? all.FirstOrDefault(x => x.name.ToLowerInvariant() == "start");
                    Main.Log("Start glyph: " + (startSprite != null ? startSprite.name : "none (hiding Fire glyph)"));
                    return startSprite;
                }
            }

            static bool IsFireGlyph(string n)
            {
                n = n.ToLowerInvariant();
                return n.Contains("cross") || n.Contains("button_x") || n.Contains("button_a") || n.Contains("xbutton") || n.Contains("abutton") || n.Contains("square");
            }
        }
    }
}
