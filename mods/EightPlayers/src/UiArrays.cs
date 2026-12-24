using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace EightPlayers
{
    /// <summary>
    /// Menus keep one scene object per player in arrays of length 4 (join panels, hero cards, ready flags).
    /// Before such a screen wakes up, every 4-long array field is grown to 9 by cloning the existing entries
    /// into a second row; the clone in reserved slot 5 is shrunk to nothing.
    /// </summary>
    internal static class UiArrays
    {
        static readonly string[] Screens = {
            "JoinScreen", "HeroSelectController", "NewHeroSelectController", "LevelOverScreen", "ScoreScreen",
            "CutSceneReadyPanel", "TabScreen", "NewCustomCampaignMenu"
        };

        public static void PatchScreens(Harmony h)
        {
            var prefix = new HarmonyMethod(AccessTools.Method(typeof(UiArrays), nameof(Prefix)));
            foreach (var name in Screens)
            {
                var t = AccessTools.TypeByName(name);
                if (t == null) continue;
                var m = AccessTools.DeclaredMethod(t, "Awake") ?? AccessTools.DeclaredMethod(t, "Start") ?? AccessTools.DeclaredMethod(t, "OnEnable");
                if (m == null) { Main.Log("  no Awake/Start on " + name); continue; }
                h.Patch(m, prefix: prefix);
            }
        }

        static void Prefix(object __instance)
        {
            try { Extend(__instance); } catch (Exception e) { Main.Log("UiArrays failed on " + __instance + ": " + e); }
        }

        public static void Extend(object target)
        {
            for (var t = target.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!f.FieldType.IsArray || !(f.GetValue(target) is Array arr) || arr.Length != 4) continue;
                    var et = f.FieldType.GetElementType();
                    Array grown;
                    if (typeof(Component).IsAssignableFrom(et) || et == typeof(GameObject)) grown = CloneObjects(arr, et);
                    else if (et == typeof(Color)) grown = MoreColors((Color[])arr);
                    else grown = StaticArrays.Grow(arr, Slots.ArraySize);
                    f.SetValue(target, grown);
                    Main.Log($"  {t.Name}.{f.Name} ({et.Name}) 4 -> {grown.Length}");
                }
        }

        static GameObject Go(object o) => o is GameObject g ? g : (o as Component)?.gameObject;

        static Array CloneObjects(Array arr, Type et)
        {
            var res = Array.CreateInstance(et, Slots.ArraySize);
            Array.Copy(arr, res, 4);
            var g0 = Go(arr.GetValue(0)); var g1 = Go(arr.GetValue(1));
            if (g0 == null) return res;
            Vector3 step = g1 != null ? g1.transform.localPosition - g0.transform.localPosition : Vector3.zero;
            bool vertical = Mathf.Abs(step.y) > Mathf.Abs(step.x);
            float size = vertical ? Width(g0) : Height(g0);
            const float gap = 8f;
            // vertical list -> second column (originals move left, clones go right); horizontal row -> second row
            Vector3 shift = vertical ? new Vector3((size + gap) * 0.5f, 0f, 0f) : new Vector3(0f, -(size + gap) * 0.5f, 0f);
            for (int i = 0; i < 4; i++) { var g = Go(arr.GetValue(i)); if (g != null) g.transform.localPosition -= shift; }
            for (int slot = 4; slot < Slots.ArraySize; slot++)
            {
                int order = Slots.Order(slot);
                var src = Go(arr.GetValue(order >= 4 ? order - 4 : 3));
                if (src == null) continue;
                var clone = UnityEngine.Object.Instantiate(src, src.transform.parent);
                clone.name = src.name + "_slot" + slot;
                clone.transform.localPosition = src.transform.localPosition + shift * 2f;
                if (slot == Slots.ReservedSlot) { clone.transform.localScale = Vector3.zero; clone.SetActive(false); }
                var comp = et == typeof(GameObject) ? null : clone.GetComponent(et);
                if (comp != null)
                    foreach (var name in new[] { "index", "playerNum", "playerIndex" })
                    {
                        var fi = AccessTools.Field(et, name);
                        if (fi != null && fi.FieldType == typeof(int)) fi.SetValue(comp, slot);
                    }
                res.SetValue(et == typeof(GameObject) ? (object)clone : comp, slot);
            }
            return res;
        }

        static float Width(GameObject g)
        {
            var rt = g.transform as RectTransform;
            if (rt != null) return rt.rect.width * rt.localScale.x;
            var r = g.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.size.x / Mathf.Max(0.0001f, g.transform.lossyScale.x) * g.transform.localScale.x : 100f;
        }

        static float Height(GameObject g)
        {
            var rt = g.transform as RectTransform;
            if (rt != null) return rt.rect.height * rt.localScale.y;
            var r = g.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.size.y / Mathf.Max(0.0001f, g.transform.lossyScale.y) * g.transform.localScale.y : 40f;
        }

        static Color[] MoreColors(Color[] c)
        {
            var extra = new[] { new Color(1f, 0.55f, 0f), Color.gray, new Color(0.6f, 0.2f, 1f), new Color(0f, 1f, 0.8f), new Color(1f, 0.4f, 0.8f) };
            var res = new Color[Slots.ArraySize];
            for (int i = 0; i < res.Length; i++) res[i] = i < 4 ? c[i] : extra[i - 4];
            return res;
        }
    }
}
