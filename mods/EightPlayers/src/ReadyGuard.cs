using HarmonyLib;
using UnityEngine;

namespace EightPlayers
{
    /// <summary>
    /// The round-end score screen (versus) waits until every playing slot has pressed confirm
    /// (GameModeController.stillNeedToReady). Only ScoreScreen.ShowPlayerScore clears those flags, and in some
    /// modes / player counts that coroutine never runs for a slot, so the game hangs forever.
    /// Clear a slot's flag when its controller presses fire / jump / Start, when it is no longer playing,
    /// when it is a virtual test pad, and for everybody after a timeout.
    /// </summary>
    internal static class ReadyGuard
    {
        const float Timeout = 15f;
        static GameModeController gmc;
        static readonly AccessTools.FieldRef<GameModeController, bool> Waiting =
            AccessTools.FieldRefAccess<GameModeController, bool>("waitingForAllPlayersToReady");
        static readonly AccessTools.FieldRef<GameModeController, bool> Switching =
            AccessTools.FieldRefAccess<GameModeController, bool>("switchingLevel");
        static float since = -1f, nextFind;

        internal static void Tick()
        {
            if (gmc == null)
            {
                if (Time.unscaledTime < nextFind) return;
                nextFind = Time.unscaledTime + 1f;
                gmc = Object.FindObjectOfType<GameModeController>();
                if (gmc == null) { since = -1f; return; }
            }
            var need = GameModeController.stillNeedToReady;
            if (need == null || !Waiting(gmc) || !Switching(gmc)) { since = -1f; return; }

            bool any = false;
            for (int s = 0; s < need.Length; s++) if (need[s]) { any = true; break; }
            if (!any) { since = -1f; return; }
            if (since < 0f) since = Time.unscaledTime;
            bool timedOut = Time.unscaledTime - since > Timeout;

            for (int s = 0; s < need.Length; s++)
            {
                if (!need[s]) continue;
                bool ready = timedOut || !HeroController.IsPlaying(s);
                if (!ready && s < HeroController.playerControllerIDs.Length)
                {
                    int c = HeroController.playerControllerIDs[s];
                    if (c >= 0)
                        ready = VirtualPads.IsVirtual(c)
                             || InputReader.IsControllerPressingConfirmation(c, allowStart: true)
                             || (c == 0 && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)));
                }
                if (ready)
                {
                    need[s] = false;
                    Main.Log($"Ready: slot {s}{(timedOut ? " (timeout)" : "")}");
                }
            }
        }
    }
}
