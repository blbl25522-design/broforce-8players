using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace EightPlayers
{
    /// <summary>
    /// Versus maps ship with 4 spawn cages. With more players, add a cage next to each original one
    /// (empty 2x3 space with ground below), and hand out spawns by player order so nobody shares.
    /// </summary>
    internal static class Spawns
    {
        static List<SpawnPoint> forList;      // Map.spawnPoints instance we extended
        static int originalCount;
        static readonly List<SpawnPoint> extra = new List<SpawnPoint>();

        static bool IsVersus
        {
            get
            {
                var m = GameModeController.GameMode;
                return m == GameMode.DeathMatch || m == GameMode.BroDown || m == GameMode.Race || m == GameMode.ExplosionRun || m == GameMode.SuicideHorde;
            }
        }

        static int PlayingCount()
        {
            int n = 0;
            foreach (int s in Slots.All) if (HeroController.IsPlaying(s)) n++;
            return n;
        }

        static void EnsureExtended()
        {
            var list = Map.spawnPoints;
            if (list == null || list.Count == 0 || ReferenceEquals(list, forList)) return;
            forList = list;
            originalCount = list.Count;
            extra.Clear();
            int need = Slots.MaxPlayers - originalCount;
            if (need <= 0 || Map.Instance == null) return;

            var used = new List<Vector2>();
            foreach (var sp in list) if (sp != null) used.Add(new Vector2(Map.GetCollumn(sp.transform.position.x), Map.GetRow(sp.transform.position.y)));
            var originals = new List<SpawnPoint>(list);
            int[] dcs = { 3, -3, 4, -4, 5, -5, 6, -6, 7, -7, 8, -8, 2, -2 };
            int[] drs = { 0, 1, -1, 2, -2, 3, -3, 4, -4 };

            for (int k = 0; k < originals.Count && extra.Count < need; k++)
            {
                var sp = originals[k];
                if (sp == null) continue;
                int c0 = Map.GetCollumn(sp.transform.position.x), r0 = Map.GetRow(sp.transform.position.y);
                bool placed = false;
                foreach (int dr in drs)
                {
                    foreach (int dc in dcs)
                    {
                        int c = c0 + dc, r = r0 + dr;
                        if (!Fits(c, r, used)) continue;
                        var go = Map.Instance.PlaceDoodad(new DoodadInfo(new GridPoint(c + Map.lastXLoadOffset, r + Map.lastYLoadOffset), DoodadType.SpawnPoint, 0));
                        var nsp = go != null ? go.GetComponent<SpawnPoint>() : null;
                        if (nsp == null) continue;
                        // Awake registered it in Map.spawnPoints; keep the original list order for originals
                        extra.Add(nsp);
                        used.Add(new Vector2(c, r));
                        placed = true;
                        break;
                    }
                    if (placed) break;
                }
            }
            Main.Log($"Spawns: map has {originalCount}, added {extra.Count} cages");
        }

        static bool Fits(int c, int r, List<Vector2> used)
        {
            foreach (var u in used) if (Mathf.Abs(u.x - c) < 3 && Mathf.Abs(u.y - r) < 3) return false;
            // cage sits at (c-1, r+1) and covers about c-1..c, r..r+2; ground below at r-1
            for (int x = c - 1; x <= c; x++)
            {
                for (int y = r; y <= r + 2; y++) if (!Map.IsBlockEmpty(x, y)) return false;
                if (!Map.IsBlockSolid(x, r - 1)) return false;
            }
            return true;
        }

        internal static SpawnPoint Pick(int playerNum)
        {
            int o = Slots.Order(playerNum);
            if (o < 0) return null;
            if (o >= originalCount && o - originalCount < extra.Count && extra[o - originalCount] != null)
                return extra[o - originalCount];
            int offset = Traverse.Create(typeof(Map)).Field("spawnPointOffset").GetValue<int>();
            var sp = Map.spawnPoints[(o + offset) % originalCount];
            return sp;
        }

        internal static bool Active(int playerNum)
            => IsVersus && Map.spawnPoints != null && Map.spawnPoints.Count > 0 && playerNum >= 0 && PrepareAndCheck();

        static bool PrepareAndCheck()
        {
            if (!ReferenceEquals(Map.spawnPoints, forList) && PlayingCount() <= Map.spawnPoints.Count) return false;
            EnsureExtended();
            return originalCount > 0;
        }
    }

    [HarmonyPatch(typeof(Map), "GetSpawnPoint")]
    static class Map_GetSpawnPoint
    {
        static bool Prefix(int playerNum, ref SpawnPoint __result)
        {
            if (!Spawns.Active(playerNum)) return true;
            __result = Spawns.Pick(playerNum);
            return __result == null;
        }
    }

    [HarmonyPatch(typeof(Map), "GetSpawnPointPosition")]
    static class Map_GetSpawnPointPosition
    {
        static bool Prefix(int playerNum, ref Vector3 __result)
        {
            if (!Spawns.Active(playerNum)) return true;
            var sp = Spawns.Pick(playerNum);
            if (sp == null) return true;
            __result = sp.transform.position;
            return false;
        }
    }
}
