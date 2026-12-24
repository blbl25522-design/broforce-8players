using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace EightPlayers
{
    /// <summary>
    /// Debug: virtual gamepads. F9 joins a player on an unused controller id whose input is scripted here,
    /// at the InputReader level, so the hero goes through exactly the code a real pad uses.
    /// Pattern (per pad, offset): walk right, jump, fire, walk left, jump, special.
    /// </summary>
    internal static class VirtualPads
    {
        static readonly Dictionary<int, int> padToSlot = new Dictionary<int, int>();
        public static int Count => padToSlot.Count;

        public static void Add(int controller, int slot) { padToSlot[controller] = slot; Main.Log($"Virtual pad {controller} -> slot {slot}"); }
        public static bool IsVirtual(int controller) => padToSlot.ContainsKey(controller);

        static void Fill(int controller, ref bool up, ref bool down, ref bool left, ref bool right, ref bool fire, ref bool jump, ref bool special)
        {
            float t = (Time.time + controller * 0.37f) % 4f;
            right = t < 1.2f;
            jump = (t > 0.5f && t < 0.8f) || (t > 2.6f && t < 2.9f);
            fire = t > 1.3f && t < 1.9f;
            left = t > 2.0f && t < 3.2f;
            special = t > 3.5f && t < 3.6f && HeroSelect.Cells.Count == 0; // never cancel a pick in hero select
            up = down = false;
        }

        [HarmonyPatch(typeof(InputReader), nameof(InputReader.GetInput))]
        static class Inject
        {
            static bool Prefix(int controllerNum, ref bool up, ref bool down, ref bool left, ref bool right, ref bool fire, ref bool buttonJump, ref bool special, ref bool highFive, ref bool buttonGesture, ref bool sprint)
            {
                if (!padToSlot.ContainsKey(controllerNum)) return true;
                highFive = buttonGesture = sprint = false;
                Fill(controllerNum, ref up, ref down, ref left, ref right, ref fire, ref buttonJump, ref special);
                return false;
            }
        }
    }
}
