using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace EightPlayers
{
    /// <summary>
    /// Versus hero select (HeroSelectController) as a fighting-game grid:
    /// every hero on screen at once, every player moves their own coloured cursor with their own
    /// controller and picks at the same time. Duplicates allowed. Cancel un-picks.
    /// </summary>
    internal static class HeroSelect
    {
        public static bool Enabled = true;

        internal static List<HeroType> Roster = new List<HeroType>();
        internal static readonly List<SpriteSM> Cells = new List<SpriteSM>();
        internal static int Cols = 1, Rows = 1;
        internal static float CellScale = 1f, StepX, StepY;

        internal class PlayerState
        {
            public int Cursor;
            public bool Chosen;
            public Image Box;
            public bool wasUp, wasDown, wasLeft, wasRight, wasFire, wasCancel;
            public float BotTimer;
        }
        internal static readonly PlayerState[] P = new PlayerState[Slots.ArraySize];

        static readonly FieldInfo HeroDataFI = AccessTools.Field(typeof(HeroSelectController), "_heroData");
        static readonly MethodInfo FinaliseMI = AccessTools.Method(typeof(HeroSelectController), "FinaliseSelections");
        static readonly MethodInfo RemovePlayerMI = AccessTools.Method(typeof(HeroSelectController), "RemovePlayer");

        internal static void BuildRoster(HeroSelectController c)
        {
            var data = HeroDataFI.GetValue(c) as System.Collections.IDictionary;
            Roster = HeroUnlockController.heroUnlockIntervals.OrderBy(kv => kv.Key).Select(kv => kv.Value)
                .Distinct().Where(h => (int)h >= 0 && h < HeroType.Final && (data == null || data.Contains(h))).ToList();
            if (Roster.Count == 0) Roster.Add(HeroType.Rambro);
        }

        /// <summary>Lay the whole roster out as a grid in the band the 5 big portraits used.</summary>
        internal static void BuildGrid(HeroSelectController c)
        {
            foreach (var cell in Cells) if (cell != null) Object.Destroy(cell.gameObject);
            Cells.Clear(); shownTaken = new bool[0];
            var ports = c.selectionPortraits;
            var first = ports[0]; var last = ports[ports.Length - 1];
            Bounds b0 = first.GetComponent<Renderer>().bounds, b1 = last.GetComponent<Renderer>().bounds;
            float w0 = b0.size.x, h0 = b0.size.y;
            if (w0 < 1f || h0 < 1f)
            {
                w0 = Mathf.Abs(ports[1].transform.position.x - first.transform.position.x) * 0.95f;
                h0 = w0 * 1.85f;
                b0 = new Bounds(first.transform.position, new Vector3(w0, h0, 1));
                b1 = new Bounds(last.transform.position, new Vector3(w0, h0, 1));
            }
            float left = b0.min.x, right = b1.max.x, top = Mathf.Max(b0.max.y, b1.max.y), bottom = Mathf.Min(b0.min.y, b1.min.y);
            float W = right - left, H = top - bottom;
            int n = Roster.Count;

            float best = 0f;
            for (int r = 1; r <= 7; r++)
            {
                int cols = Mathf.CeilToInt(n / (float)r);
                float s = Mathf.Min(W / cols * 0.94f / w0, H / r * 0.94f / h0);
                if (s > best) { best = s; Rows = r; Cols = cols; }
            }
            CellScale = best;
            StepX = w0 * best / 0.94f; StepY = h0 * best / 0.94f;
            float cx = (left + right) / 2f, cy = (top + bottom) / 2f;

            for (int i = 0; i < n; i++)
            {
                int row = i / Cols, col = i % Cols;
                int inRow = row < Rows - 1 ? Cols : n - row * Cols;
                float x = cx + (col - (inRow - 1) / 2f) * StepX;
                float y = cy + ((Rows - 1) / 2f - row) * StepY;
                var cell = Object.Instantiate(first, first.transform.parent);
                cell.gameObject.SetActive(true);
                cell.transform.position = new Vector3(x, y, first.transform.position.z);
                cell.transform.localScale = first.transform.localScale * best;
                c.SwitchAvatarTexture(cell, Roster[i], cropped: true);
                Cells.Add(cell);
            }
            foreach (var p in ports) if (p != null) p.gameObject.SetActive(false);
            Main.Log($"Hero grid: {n} heroes, {Cols}x{Rows}, scale {best:0.00}");
        }

        internal static int Move(int cursor, int dx, int dy)
        {
            int n = Roster.Count;
            if (dx != 0) return ((cursor + dx) % n + n) % n;
            int row = cursor / Cols, col = cursor % Cols;
            for (int k = 0; k < Rows; k++)
            {
                row = ((row + dy) % Rows + Rows) % Rows;
                int idx = row * Cols + col;
                if (idx < n) return idx;
                int lastInRow = Mathf.Min(n - 1, row * Cols + Cols - 1);
                if (lastInRow >= row * Cols) return lastInRow;
            }
            return cursor;
        }

        internal static PlayerState Get(int slot)
        {
            if (P[slot] == null) P[slot] = new PlayerState { Cursor = Random.Range(0, Mathf.Max(1, Roster.Count)), BotTimer = 0.8f + 0.35f * Mathf.Max(0, Slots.Order(slot)) };
            return P[slot];
        }

        internal static void Reset()
        {
            for (int i = 0; i < P.Length; i++) P[i] = null;
        }

        internal static void EnsureBox(HeroSelectController c, int slot)
        {
            var st = Get(slot);
            if (st.Box != null) return;
            st.Box = Object.Instantiate(c.heroSelectBoxPrefab);
            st.Box.color = HeroController.GetHeroColor(slot);
            st.Box.transform.SetParent(c.canvas.transform);
            st.Box.transform.localScale = Vector3.one * CellScale;
            if (Cells.Count > 0) st.Box.transform.position = BoxTarget(slot, st);
        }

        internal static Vector3 BoxTarget(int slot, PlayerState st)
        {
            var cell = Cells[Mathf.Clamp(st.Cursor, 0, Cells.Count - 1)];
            int o = Mathf.Max(0, Slots.Order(slot));
            // fan out cursors that share a cell
            var off = new Vector3(((o % 4) - 1.5f) * StepX * 0.06f, (o < 4 ? 1f : -1f) * StepY * 0.03f, 0f);
            return cell.transform.position - Vector3.forward + off;
        }

        /// <summary>Another playing slot has already locked in the hero at this grid index.</summary>
        internal static bool TakenByOther(int index, int slot) =>
            Slots.All.Any(s => s != slot && HeroController.IsPlaying(s) && P[s] != null && P[s].Chosen && P[s].Cursor == index);

        static bool[] shownTaken = new bool[0];
        static readonly Color TakenColor = new Color(0.28f, 0.28f, 0.28f, 1f);
        /// <summary>Picked heroes are drawn dark grey (only when unique heroes are on).</summary>
        internal static void RefreshTaken()
        {
            if (shownTaken.Length != Cells.Count) shownTaken = new bool[Cells.Count];
            for (int i = 0; i < Cells.Count; i++)
            {
                bool taken = Main.Settings.UniqueHeroes && TakenByOther(i, -1);
                if (taken == shownTaken[i] || Cells[i] == null) continue;
                shownTaken[i] = taken;
                Cells[i].SetColor(taken ? TakenColor : Color.white);
            }
        }

        internal static void Choose(HeroSelectController c, int slot)
        {
            var st = Get(slot);
            if (Main.Settings.UniqueHeroes && TakenByOther(st.Cursor, slot))
            {
                Sound.GetInstance().PlaySoundEffect(c.soundHolder.attackSounds[0], 0.15f, 0.6f);
                return;
            }
            var hero = Roster[st.Cursor];
            st.Chosen = true;
            GameModeController.deathmatchHero[slot] = hero;
            if (st.Box != null)
            {
                var sel = st.Box.GetComponent<HeroSelector>();
                if (sel != null && sel.flag != null) sel.flag.material = null;
                st.Box.transform.localScale = Vector3.one * CellScale * 1.08f;
            }
            if (!Announcer.PlayHeroName(hero, 0.5f, andExplosion: true))
            {
                Sound.GetInstance().PlaySoundEffect(c.soundHolder.special2Sounds, 0.5f);
                c.Invoke("YeahSound", 0.15f);
            }
        }

        internal static void Unchoose(HeroSelectController c, int slot)
        {
            var st = Get(slot);
            st.Chosen = false;
            GameModeController.deathmatchHero[slot] = HeroType.None;
            if (st.Box != null) st.Box.transform.localScale = Vector3.one * CellScale;
            Sound.GetInstance().PlaySoundEffect(c.soundHolder.attackSounds[0], 0.3f);
        }

        internal static void ShowName(HeroSelectController c, int slot, GlowPingText ping)
        {
            c.heroNameText.text = HeroController.GetHeroName(Roster[Get(slot).Cursor]).ToLower();
            if (ping != null) ping.Ping(HeroController.GetHeroColor(slot));
        }

        internal static void Finalise(HeroSelectController c) => FinaliseMI.Invoke(c, null);
        internal static void RemovePlayer(HeroSelectController c, int slot) => RemovePlayerMI.Invoke(c, new object[] { slot });

        internal static void Cleanup()
        {
            foreach (var cell in Cells) if (cell != null) Object.Destroy(cell.gameObject);
            Cells.Clear();
            foreach (var st in P) if (st != null && st.Box != null) Object.Destroy(st.Box.gameObject);
            Reset();
        }

        // ---------------- player cards: small, one row, side by side ----------------
        static HeroSelectController cardsFor;
        static float cardsY, cardsCenterX, cardStep;
        static Vector3 cardScale;
        const float CardShrink = 0.6f;

        internal static void LayoutCards(HeroSelectController c)
        {
            var cards = c.playerCards;
            if (cards == null || cards.Length < 4 || cards[0] == null) return;
            if (cardsFor != c)
            {
                cardsFor = c;
                var rt = cards[0].image != null ? cards[0].image.rectTransform : null;
                float w = rt != null ? rt.rect.width * rt.lossyScale.x : 0f;
                float h = rt != null ? rt.rect.height * rt.lossyScale.y : 0f;
                if (w <= 0f) w = Mathf.Abs(cards[2].transform.position.x - cards[0].transform.position.x) * 0.25f;
                Vector3 p0 = cards[0].transform.position, p1 = cards[1].transform.position, p2 = cards[2].transform.position;
                float bottomY = Mathf.Min(p0.y, p1.y);
                cardsY = bottomY - h / 2f + h * CardShrink / 2f;
                cardsCenterX = (p0.x + p2.x) / 2f;
                cardStep = w * CardShrink * 1.04f;
                cardScale = cards[0].transform.localScale * CardShrink;
            }
            var active = Slots.All.Where(s => s < cards.Length && cards[s] != null && HeroController.IsPlaying(s)).ToList();
            for (int k = 0; k < active.Count; k++)
            {
                var card = cards[active[k]];
                var pos = card.transform.position;
                card.transform.position = new Vector3(cardsCenterX + (k - (active.Count - 1) / 2f) * cardStep, cardsY, pos.z);
                card.transform.localScale = cardScale;
                if (card.text != null) card.text.text = "P" + (Slots.Order(active[k]) + 1) + ": " + GameModeController.GetPlayerRoundWins(active[k]);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerProgress), "IsHeroUnlocked")]
    static class UnlockAll_Patch
    {
        public static bool Enabled = true;
        static void Postfix(HeroType heroType, ref bool __result)
        {
            if (Enabled && !__result && HeroUnlockController.heroUnlockIntervals.ContainsValue(heroType))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(HeroSelectController), "Start")]
    static class HS_Start
    {
        static void Prefix() { HeroSelect.Reset(); }

        static void Postfix(HeroSelectController __instance, GlowPingText ___heroNamePing)
        {
            HeroSelect.LayoutCards(__instance);
            if (!HeroSelect.Enabled) return;
            try
            {
                HeroSelect.BuildRoster(__instance);
                HeroSelect.BuildGrid(__instance);
                __instance.mainText.text = BitCode.Singleton<Localisation.LanguageManager>.Instance.GetLocalisedString("VERSUS_SELECTYOURBRO");
                foreach (int s in Slots.All) if (HeroController.IsPlaying(s)) HeroSelect.EnsureBox(__instance, s);
                int firstSlot = Slots.All.FirstOrDefault(s => HeroController.IsPlaying(s));
                HeroSelect.ShowName(__instance, firstSlot, ___heroNamePing);
            }
            catch (System.Exception e) { Main.Log("Hero grid failed: " + e); HeroSelect.Enabled = false; }
        }
    }

    [HarmonyPatch(typeof(HeroSelectController), "SetupPlayerCards")]
    static class HS_SetupPlayerCards
    {
        static void Postfix(HeroSelectController __instance)
        {
            HeroSelect.LayoutCards(__instance);
            if (!HeroSelect.Enabled || HeroSelect.Cells.Count == 0) return;
            foreach (int s in Slots.All) if (HeroController.IsPlaying(s)) HeroSelect.EnsureBox(__instance, s);
        }
    }

    /// <summary>The vanilla carousel setup is replaced by the grid.</summary>
    [HarmonyPatch(typeof(HeroSelectController), "SetupHeroes")]
    static class HS_SetupHeroes
    {
        static bool Prefix(HeroSelectController __instance, HeroType[] ___heroes)
        {
            if (!HeroSelect.Enabled) return true;
            if (LevelSelectionController.currentCampaign == null ||
                LevelSelectionController.CurrentLevelNum >= LevelSelectionController.currentCampaign.Length)
                AccessTools.Method(typeof(LevelSelectionController), "LoadNextVersusCampaign").Invoke(null, null);
            for (int i = 0; i < ___heroes.Length; i++) ___heroes[i] = HeroType.Rambro;
            return false;
        }
    }

    [HarmonyPatch(typeof(HeroSelectController), "UpdateSelectionBox")]
    static class HS_UpdateSelectionBox
    {
        static bool Prefix(HeroSelectController __instance)
        {
            if (!HeroSelect.Enabled || HeroSelect.Cells.Count == 0) return true;
            var flagPos = new Vector3(__instance.canvas.transform.position.x, __instance.canvas.transform.position.y, __instance.canvas.transform.position.z + 100f);
            foreach (int s in Slots.All)
            {
                var st = HeroSelect.P[s];
                if (st == null || st.Box == null) continue;
                st.Box.transform.position = Vector3.Lerp(st.Box.transform.position, HeroSelect.BoxTarget(s, st), Time.deltaTime * 20f);
                var sel = st.Box.GetComponent<HeroSelector>();
                if (sel != null && sel.flag != null) sel.flag.transform.position = flagPos;
            }
            return false;
        }
    }

    /// <summary>Simultaneous input for every player.</summary>
    [HarmonyPatch(typeof(HeroSelectController), "CheckInput")]
    static class HS_CheckInput
    {
        static readonly MethodInfo InUseMI = AccessTools.Method(typeof(InputReader), "IsControllerInUse");
        static bool InUse(int c) => (bool)InUseMI.Invoke(null, new object[] { c });

        static bool Prefix(HeroSelectController __instance, float ___delay, GlowPingText ___heroNamePing)
        {
            if (!HeroSelect.Enabled || HeroSelect.Cells.Count == 0) return true;
            var c = __instance;

            // Join only with Start (pads) or Enter (keyboard), so the join press never also picks a hero.
            int ctl = Main.Settings.JoinWithStart ? JoinStart.PressingJoin() : InputReader.GetControllerPressingFire();
            if (ctl >= 0 && !InUse(ctl))
            {
                HeroSelectController.RequestJoin(ctl, PID.MyID);
                foreach (int s in Slots.All)
                    if (HeroController.IsPlaying(s) && HeroController.playerControllerIDs[s] == ctl)
                    { var st = HeroSelect.Get(s); st.wasFire = true; st.wasCancel = true; }
            }

            bool back = Input.GetKeyDown(KeyCode.Escape);
            // Back / leave: the menu-cancel button of a player who has not picked
            ctl = InputReader.GetControllerPressingCancel();
            if (ctl >= 0 && InUse(ctl))
            {
                int slot = Slots.All.FirstOrDefault(s => HeroController.IsPlaying(s) && HeroController.playerControllerIDs[s] == ctl && HeroController.PIDS[s].IsMine);
                if (HeroController.IsPlaying(slot) && !HeroSelect.Get(slot).Chosen)
                {
                    if (HeroController.GetPlayersPlayingCount() > 2)
                    {
                        if (HeroSelect.P[slot]?.Box != null) Object.Destroy(HeroSelect.P[slot].Box.gameObject);
                        HeroSelect.P[slot] = null;
                        HeroSelect.RemovePlayer(c, slot);
                    }
                    else back = true;
                }
            }
            foreach (int s in Slots.All)
            {
                if (!HeroController.IsPlaying(s)) continue;
                var st = HeroSelect.Get(s);
                HeroSelect.EnsureBox(c, s);

                if (HeroController.UseBotBrain[s])
                {
                    if (st.Chosen) continue;
                    st.BotTimer -= Time.deltaTime;
                    if (st.BotTimer <= 0f) { st.Cursor = Random.Range(0, HeroSelect.Roster.Count); HeroSelect.Choose(c, s); }
                    continue;
                }

                int controller = HeroController.playerControllerIDs[s];
                bool up = false, down = false, left = false, right = false, fire = false, jump = false, special = false, hf = false, gesture = false, sprint = false;
                InputReader.GetInput(controller, ref up, ref down, ref left, ref right, ref fire, ref jump, ref special, ref hf, ref gesture, ref sprint);
                if (___delay > 0f) { fire = false; jump = false; special = false; }
                bool cancel = special || hf;

                if (!st.Chosen)
                {
                    int before = st.Cursor;
                    if (left && !st.wasLeft) st.Cursor = HeroSelect.Move(st.Cursor, -1, 0);
                    if (right && !st.wasRight) st.Cursor = HeroSelect.Move(st.Cursor, 1, 0);
                    if (up && !st.wasUp) st.Cursor = HeroSelect.Move(st.Cursor, 0, -1);
                    if (down && !st.wasDown) st.Cursor = HeroSelect.Move(st.Cursor, 0, 1);
                    if (st.Cursor != before)
                    {
                        Sound.GetInstance().PlaySoundEffect(c.soundHolder.attackSounds[0], 0.3f);
                        HeroSelect.ShowName(c, s, ___heroNamePing);
                    }
                    if ((fire || jump) && !st.wasFire) HeroSelect.Choose(c, s);
                }
                else if (cancel && !st.wasCancel)
                {
                    HeroSelect.Unchoose(c, s);
                }

                st.wasLeft = left; st.wasRight = right; st.wasUp = up; st.wasDown = down;
                st.wasFire = fire || jump; st.wasCancel = cancel;
            }

            if (back) { HeroSelect.Cleanup(); c.GoBackToMainMenu(); return false; }

            HeroSelect.RefreshTaken();
            var playing = Slots.All.Where(s => HeroController.IsPlaying(s)).ToList();
            if (playing.Count > 1 && playing.All(s => HeroSelect.Get(s).Chosen)) HeroSelect.Finalise(c);
            return false;
        }
    }

    /// <summary>Join during hero select into the 8 human slots (never 5).</summary>
    [HarmonyPatch(typeof(HeroSelectController), "RequestJoin")]
    static class HS_RequestJoin
    {
        static readonly MethodInfo TryAdd = AccessTools.Method(typeof(HeroSelectController), "TryAddPlayer");
        static readonly FieldInfo AllSelected = AccessTools.Field(typeof(HeroSelectController), "allPlayersHaveSelected");

        static bool Prefix(int controllerNum, PID requestee)
        {
            if (!Connect.IsHost || HeroController.GetPlayersPlayingCount() >= Slots.MaxPlayers) return false;
            var inst = SingletonNetObj<HeroSelectController>.Instance;
            if (inst != null && (bool)AllSelected.GetValue(inst)) return false;
            foreach (int s in Slots.All)
            {
                if (!HeroController.IsPlaying(s))
                {
                    TryAdd.Invoke(null, new object[] { controllerNum, s, requestee });
                    break;
                }
            }
            return false;
        }
    }

    /// <summary>Vanilla turn order over the 8 human slots (only used when the grid is off).</summary>
    [HarmonyPatch(typeof(HeroSelectController), "MoveToNextPlayer")]
    static class HS_MoveToNextPlayer
    {
        static bool Prefix(HeroSelectController __instance, ref int ___selectingPlayer, ref Image ___heroSelectBox,
            ref int ___selectionIndex, HeroType[] ___heroes, GlowPingText ___heroNamePing)
        {
            var all = Slots.All;
            if (HeroSelect.Enabled)
            {
                // grid mode: no turns; keep a valid player for the title colour
                ___selectingPlayer = all.FirstOrDefault(s => HeroController.IsPlaying(s));
                if (___heroSelectBox == null)
                {
                    ___heroSelectBox = Object.Instantiate(__instance.heroSelectBoxPrefab);
                    ___heroSelectBox.transform.SetParent(__instance.canvas.transform);
                    ___heroSelectBox.gameObject.SetActive(false);
                }
                return false;
            }

            int start = ___selectingPlayer;
            int idx = -1;
            for (int i = 0; i < all.Length; i++) if (all[i] <= start) idx = i;
            int next = -1;
            for (int k = 1; k <= all.Length; k++)
            {
                int s = all[((idx + k) % all.Length + all.Length) % all.Length];
                if (HeroController.IsPlaying(s) && GameModeController.deathmatchHero[s] == HeroType.None) { next = s; break; }
            }
            if (next < 0)
            {
                if (HeroController.NumberOfPlayers() > 1) { HeroSelect.Finalise(__instance); return false; }
                next = start >= 0 ? start : all[0];
            }
            ___selectingPlayer = next;

            if (___heroSelectBox != null) __instance.oldSelectors.Add(___heroSelectBox.GetComponent<HeroSelector>());
            ___heroSelectBox = Object.Instantiate(__instance.heroSelectBoxPrefab);
            ___heroSelectBox.color = HeroController.GetHeroColor(next);
            ___heroSelectBox.transform.SetParent(__instance.canvas.transform);
            ___heroSelectBox.transform.localScale = Vector3.one;
            string sel = BitCode.Singleton<Localisation.LanguageManager>.Instance.GetLocalisedString("VERSUS_SELECTYOURBRO");
            __instance.mainText.text = "P" + (Slots.Order(next) + 1) + " " + sel;
            ___selectionIndex = Mathf.Clamp(___selectionIndex, 0, __instance.selectionPortraits.Length - 1);
            ___heroSelectBox.transform.position = __instance.selectionPortraits[___selectionIndex].transform.position;
            __instance.heroNameText.text = HeroController.GetHeroName(___heroes[___selectionIndex]).ToLower();
            if (___heroNamePing != null) ___heroNamePing.Ping(HeroController.GetHeroColor(next));
            return false;
        }
    }

    /// <summary>Show every chosen hero (up to 8) in the end animation.</summary>
    [HarmonyPatch(typeof(HeroSelectController), "FinaliseSelections")]
    static class HS_Finalise
    {
        static bool Prefix(HeroSelectController __instance, ref bool ___allPlayersHaveSelected, List<SpriteSM> ___selectedPortraits, Image ___heroSelectBox)
        {
            if (!HeroSelect.Enabled) return true;
            ___allPlayersHaveSelected = true;
            foreach (var go in __instance.postSelectLetterBoxes) if (go != null) go.SetActive(true);
            foreach (var card in __instance.playerCards) if (card != null) card.gameObject.SetActive(false);

            var chosen = Slots.All.Where(s => HeroController.IsPlaying(s) && GameModeController.deathmatchHero[s] != HeroType.None)
                                  .Select(s => GameModeController.deathmatchHero[s]).ToList();
            var portraits = __instance.selectionPortraits;
            ___selectedPortraits.Clear();
            // portraits[0] can come back with an empty mesh after being hidden, so build every one as a fresh copy
            var template = portraits.Length > 1 && portraits[1] != null ? portraits[1] : portraits[0];
            for (int k = 0; k < chosen.Count; k++)
            {
                var src = portraits[Mathf.Min(k, portraits.Length - 1)];
                SpriteSM p = Object.Instantiate(template, template.transform.parent);
                p.transform.position = src.transform.position;
                p.transform.localScale = template.transform.localScale;
                p.gameObject.SetActive(true);
                __instance.SwitchAvatarTexture(p, chosen[k], cropped: false);
                ___selectedPortraits.Add(p);
            }
            for (int k = 0; k < portraits.Length; k++) if (portraits[k] != null) Object.Destroy(portraits[k].gameObject);
            for (int i = __instance.oldSelectors.Count - 1; i >= 0; i--) if (__instance.oldSelectors[i] != null) Object.Destroy(__instance.oldSelectors[i].gameObject);
            if (___heroSelectBox != null) Object.Destroy(___heroSelectBox.gameObject);
            HeroSelect.Cleanup();
            return false;
        }
    }
}

namespace EightPlayers
{
    /// <summary>Own colours for players 5-8 (vanilla returns white for anything past 4).</summary>
    [HarmonyPatch(typeof(HeroController), "GetHeroColor")]
    static class HeroColor_Patch
    {
        internal static readonly Color[] Extra =
        {
            new Color(0.15f, 0.85f, 0.2f, 1f),  // P5 green
            new Color(1f, 0.85f, 0f, 1f),       // P6 yellow
            new Color(0f, 0.85f, 0.85f, 1f),    // P7 cyan
            new Color(1f, 0.4f, 0.75f, 1f),     // P8 pink
        };
        static void Postfix(int playerNum, ref Color __result)
        {
            int o = Slots.Order(playerNum);
            if (o >= 4 && o < 8) __result = Extra[o - 4];
        }
    }

    [HarmonyPatch(typeof(CageTemporary), "SetPlayerColor")]
    static class CageColor_Patch
    {
        static void Postfix(CageTemporary __instance, int playerNum)
        {
            int o = Slots.Order(playerNum);
            var r = __instance.GetComponent<Renderer>();
            if (r == null) return;
            r.material.color = o >= 4 && o < 8 ? HeroColor_Patch.Extra[o - 4] : Color.white;
        }
    }
}

namespace EightPlayers
{
    /// <summary>
    /// The "everyone's heroes" shot after the last pick: vanilla is built for up to 4 big portraits that overlap.
    /// Lay every chosen hero out side by side, scaled so all of them fit on screen.
    /// </summary>
    [HarmonyPatch(typeof(HeroSelectController), "RunEndAnimation")]
    static class HS_EndAnimationLayout
    {
        static readonly Dictionary<SpriteSM, float> baseWidth = new Dictionary<SpriteSM, float>();
        static bool logged;

        static void Postfix(bool ____endAnimationComplete, List<SpriteSM> ___selectedPortraits, float ___originalY)
        {
            if (!HeroSelect.Enabled || ____endAnimationComplete || ___selectedPortraits == null) return;
            int n = ___selectedPortraits.Count;
            if (n == 0) return;
            // width of the view that draws the portraits
            var first = ___selectedPortraits.FirstOrDefault(x => x != null);
            if (first == null) return;
            int layer = first.gameObject.layer;
            var cam = Camera.allCameras.FirstOrDefault(c => c.orthographic && (c.cullingMask & (1 << layer)) != 0) ?? Camera.main;
            if (cam == null) return;
            float viewW = cam.orthographicSize * 2f * cam.aspect;
            float centerX = cam.transform.position.x;
            float usable = viewW * 0.92f;
            float slot = usable / n;
            for (int i = 0; i < n; i++)
            {
                var p = ___selectedPortraits[i];
                if (p == null) continue;
                if (!baseWidth.TryGetValue(p, out float w))
                {
                    // world width of the portrait per unit of localScale (measured 269.6 in game)
                    var r = p.GetComponent<Renderer>();
                    float lx = Mathf.Abs(p.transform.localScale.x);
                    w = r != null && lx > 0.0001f ? r.bounds.size.x / lx : 0f;
                    if (w < 10f || w > 2000f) w = 269.6f;
                    baseWidth[p] = w;
                }
                float scale = Mathf.Min(1.2f, slot * 1.2f / w);   // portraits have transparent margins, a little overlap is fine
                if (!logged) { logged = true; Main.Log($"End layout: n={n} viewW={viewW:0} centerX={centerX:0} portraitW={w:0} scale={scale:0.00} cam={cam.name}"); }
                float x = centerX - usable / 2f + slot * (i + 0.5f);
                // keep small portraits inside the flag band (about the middle of the view), big ones stand like vanilla
                float h = w * scale;
                float y = Mathf.Max(___originalY - 70f, cam.transform.position.y - h * 0.5f);
                var target = new Vector3(x, y, p.transform.position.z);
                p.transform.position = Vector3.Lerp(p.transform.position, target, Time.deltaTime * 8f);
                p.transform.localScale = Vector3.Lerp(p.transform.localScale, new Vector3(scale, scale, 1f), Time.deltaTime * 8f);
            }
        }
    }
}
