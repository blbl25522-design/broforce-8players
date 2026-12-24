using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace EightPlayers
{
    /// <summary>
    /// The versus score screen rows are wide (avatar + kills + wins), so the generic "second column" from
    /// UiArrays pushes half of them off screen. Stack the rows of the players actually playing in one column
    /// at the original place instead, shrunk when more than four play.
    /// </summary>
    [HarmonyPatch(typeof(ScoreScreen), "Awake")]
    static class ScoreLayout_Awake
    {
        internal static float X;
        internal static readonly List<float> Ys = new List<float>();
        internal static Vector3 Scale = Vector3.one;
        internal static bool Ready;

        static void Postfix(ScoreScreen __instance)
        {
            Ready = false;
            var d = __instance.scoredisplays;
            if (d == null || d.Length < 5 || d[0] == null || d[3] == null) return;
            // originals were moved left by half a step, the order-4 clone sits the same distance to the right
            int slot4 = Enumerable.Range(0, d.Length).FirstOrDefault(s => Slots.Order(s) == 4);
            float right = d[slot4] != null ? d[slot4].transform.localPosition.x : d[0].transform.localPosition.x;
            X = (d[0].transform.localPosition.x + right) / 2f;
            // the scene's own rows render an empty avatar here, while copies of them work: swap 0-3 for copies
            for (int i = 0; i < 4; i++)
            {
                var orig = d[i];
                var copy = Object.Instantiate(orig.gameObject, orig.transform.parent).GetComponent<PlayerScoreDisplay>();
                copy.name = orig.name;
                copy.transform.localPosition = orig.transform.localPosition;
                copy.transform.localScale = orig.transform.localScale;
                copy.transform.SetSiblingIndex(orig.transform.GetSiblingIndex());
                d[i] = copy;
                Object.Destroy(orig.gameObject);
            }
            Ys.Clear();
            for (int i = 0; i < 4; i++) Ys.Add(d[i].transform.localPosition.y);
            Scale = d[0].transform.localScale;
            Ready = true;
        }
    }

    [HarmonyPatch(typeof(ScoreScreen), "AppearInternal")]
    static class ScoreLayout_Appear
    {
        static void Prefix(ScoreScreen __instance)
        {
            if (!ScoreLayout_Awake.Ready) return;
            var d = __instance.scoredisplays;
            var rows = Enumerable.Range(0, d.Length)
                .Where(s => s != Slots.ReservedSlot && d[s] != null && HeroController.IsPlaying(s))
                .OrderBy(Slots.Order).ToList();
            int m = rows.Count;
            if (m == 0) return;
            var ys = ScoreLayout_Awake.Ys;
            float step = ys[0] - ys[1];
            float top = ys[0];
            float s = m <= 4 ? 1f : 4f / m;
            for (int r = 0; r < m; r++)
            {
                var t = d[rows[r]].transform;
                float y = m <= 4 ? ys[r] : top + step * 0.5f * (1f - s) - step * s * r;
                t.localPosition = new Vector3(ScoreLayout_Awake.X, y, t.localPosition.z);
                t.localScale = ScoreLayout_Awake.Scale * s;
            }
        }
    }
}

namespace EightPlayers
{
    /// <summary>Vanilla creates kill lists for 4 players only; the grown array left slots 4-8 null (NRE on every versus kill).</summary>
    [HarmonyPatch(typeof(StatisticsController), "AddDeathmatchDeathObject")]
    static class DeathmatchKills_Patch
    {
        static readonly AccessTools.FieldRef<StatisticsController, List<DeathObject>[]> Lists =
            AccessTools.FieldRefAccess<StatisticsController, List<DeathObject>[]>("deathmatchDeathObjects");
        static bool Prefix(int killer, DeathObject deathObject)
        {
            var sc = SingletonNetObj<StatisticsController>.Instance;
            if (sc == null) return false;
            var lists = Lists(sc);
            if (lists == null || lists.Length < Slots.ArraySize)
            {
                var old = lists;
                lists = new List<DeathObject>[Slots.ArraySize];
                if (old != null) for (int i = 0; i < old.Length && i < Slots.ArraySize; i++) lists[i] = old[i];
                Lists(sc) = lists;
            }
            for (int i = 0; i < lists.Length; i++) if (lists[i] == null) lists[i] = new List<DeathObject>();
            if (killer >= 0 && killer < lists.Length) lists[killer].Add(deathObject);
            return false;
        }
    }
}
