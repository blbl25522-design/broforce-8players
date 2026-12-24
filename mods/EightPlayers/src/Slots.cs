namespace EightPlayers
{
    /// <summary>
    /// Player slot layout. The game reserves playerNum 5 (neutral: citizens, cages, mook bullets),
    /// 10 and 15 as special teams, so the 8 human slots are 0,1,2,3,4,6,7,8 and slot 5 is never used.
    /// </summary>
    public static class Slots
    {
        public const int ArraySize = 9;          // indices 0..8
        public const int MaxPlayers = 8;
        public const int ReservedSlot = 5;
        public const int Gamepads = 8;           // Rewired players 0..7 -> controller IDs 4..11
        public const int ControllerIds = 12;     // 0-3 keyboard, 4-11 gamepads

        public static readonly int[] All = { 0, 1, 2, 3, 4, 6, 7, 8 };

        public static bool IsSlot(int n) => n >= 0 && n < ArraySize && n != ReservedSlot;

        /// <summary>Order 0..7 of a slot (slot 6 -> 5). -1 if not a player slot.</summary>
        public static int Order(int slot) => !IsSlot(slot) ? -1 : (slot < ReservedSlot ? slot : slot - 1);

        /// <summary>
        /// Replaces "playerNum" before the game compares it against 4/3. Player slots become 0..7,
        /// everything else (negative stays negative, 5/10/15 become huge) keeps failing "is a player" tests.
        /// </summary>
        public static int Remap(int playerNum)
        {
            if (playerNum < 0) return playerNum;
            if (playerNum < ReservedSlot) return playerNum;
            if (playerNum == ReservedSlot) return 1000;
            if (playerNum < ArraySize) return playerNum - 1;
            return playerNum + 1000;
        }
    }
}
