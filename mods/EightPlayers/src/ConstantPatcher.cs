using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace EightPlayers
{
    /// <summary>
    /// Rewrites the hard-coded "4 players" constants in the methods listed by tools/IlScan (PatchTargets.g.cs).
    /// The same rules are used by the scanner:
    ///   PNUM : playerNum compared to 4/3        -> Slots.Remap(playerNum) compared to 8/7
    ///   COUNT: GetPlayersPlayingCount() vs 4     -> vs 8
    ///   ARR  : new T[4] in player classes        -> new T[9]   (InputReader: 8 gamepads)
    ///   LOOP : for (i = 0; i < 4; i++) in player classes -> i < 9 (InputReader: i < 8)
    ///   IR8  : InputReader compares against 8 (controller ID count) -> 12
    /// </summary>
    internal static class ConstantPatcher
    {
        static readonly HashSet<string> Whitelist = new HashSet<string> {
            "HeroController","GameModeController","JoinScreen","PlayerInventory","HeroSelectController",
            "NewHeroSelectController","TabScreen","CutSceneReadyPanel","LevelOverScreen","ScoreScreen",
            "StatisticsController","InputReader","FlexController","PauseMenu","Player"
        };
        static readonly Regex RxPlayerNum = new Regex("playernum", RegexOptions.IgnoreCase);
        static readonly MethodInfo RemapMethod = AccessTools.Method(typeof(Slots), nameof(Slots.Remap));

        public static int PatchedMethods, PatchedSites;

        public static void PatchAll(Harmony harmony)
        {
            var asm = typeof(HeroController).Assembly;
            var module = typeof(HeroController).Module;
            bool sameBuild = module.ModuleVersionId.ToString().Equals(PatchTargets.Mvid, StringComparison.OrdinalIgnoreCase);
            if (!sameBuild)
                Main.Log("WARNING: Assembly-CSharp differs from the scanned build; resolving targets by name.");
            var transpiler = new HarmonyMethod(AccessTools.Method(typeof(ConstantPatcher), nameof(Transpiler)));

            foreach (var row in PatchTargets.Methods)
            {
                int token = unchecked((int)(uint)Convert.ToUInt32(row[0]));
                string typeName = (string)row[1], name = (string)row[2];
                int paramCount = Convert.ToInt32(row[3]);
                MethodBase m = null;
                try
                {
                    if (sameBuild) m = module.ResolveMethod(token);
                    if (m == null || m.Name != name)
                    {
                        var t = asm.GetType(typeName);
                        m = t?.GetMethods(AccessTools.all).Cast<MethodBase>().Concat(t.GetConstructors(AccessTools.all))
                              .FirstOrDefault(x => x.Name == name && x.GetParameters().Length == paramCount && x.DeclaringType == t);
                    }
                    if (m == null) { Main.Log($"  target not found: {typeName}::{name}"); continue; }
                    if (m.IsConstructor && m.IsStatic) continue; // static arrays are resized in StaticArrays
                    harmony.Patch(m, transpiler: transpiler);
                    PatchedMethods++;
                }
                catch (Exception e)
                {
                    Main.Log($"  failed {typeName}::{name}: {e.GetType().Name}: {e.Message}");
                }
            }
            Main.Log($"Constant patcher: {PatchedMethods} methods, {PatchedSites} sites rewritten.");
        }

        static string RootTypeName(Type t) { while (t.DeclaringType != null) t = t.DeclaringType; return t.Name; }

        static int? IntValue(CodeInstruction ci)
        {
            if (ci.opcode == OpCodes.Ldc_I4_3) return 3;
            if (ci.opcode == OpCodes.Ldc_I4_4) return 4;
            if (ci.opcode == OpCodes.Ldc_I4_8) return 8;
            if (ci.opcode == OpCodes.Ldc_I4_S) return Convert.ToInt32(ci.operand);
            if (ci.opcode == OpCodes.Ldc_I4) return Convert.ToInt32(ci.operand);
            return null;
        }

        static readonly HashSet<OpCode> Compares = new HashSet<OpCode> {
            OpCodes.Blt, OpCodes.Blt_S, OpCodes.Bge, OpCodes.Bge_S, OpCodes.Bgt, OpCodes.Bgt_S, OpCodes.Ble, OpCodes.Ble_S,
            OpCodes.Clt, OpCodes.Cgt, OpCodes.Beq, OpCodes.Beq_S, OpCodes.Bne_Un, OpCodes.Bne_Un_S, OpCodes.Ceq,
            OpCodes.Blt_Un, OpCodes.Blt_Un_S, OpCodes.Bge_Un, OpCodes.Bge_Un_S, OpCodes.Bgt_Un, OpCodes.Bgt_Un_S,
            OpCodes.Ble_Un, OpCodes.Ble_Un_S, OpCodes.Clt_Un, OpCodes.Cgt_Un };

        static bool IsPlayerNumLoad(CodeInstruction p, MethodBase m)
        {
            if ((p.opcode == OpCodes.Ldfld || p.opcode == OpCodes.Ldsfld) && p.operand is FieldInfo f) return RxPlayerNum.IsMatch(f.Name);
            if ((p.opcode == OpCodes.Call || p.opcode == OpCodes.Callvirt) && p.operand is MethodInfo mi)
                return mi.Name == "get_playerNum" || mi.Name == "get_PlayerNum";
            int idx = -1;
            if (p.opcode == OpCodes.Ldarg_0) idx = 0; else if (p.opcode == OpCodes.Ldarg_1) idx = 1;
            else if (p.opcode == OpCodes.Ldarg_2) idx = 2; else if (p.opcode == OpCodes.Ldarg_3) idx = 3;
            else if (p.opcode == OpCodes.Ldarg_S || p.opcode == OpCodes.Ldarg) idx = Convert.ToInt32(p.operand);
            if (idx < 0) return false;
            if (!m.IsStatic) idx--;
            var ps = m.GetParameters();
            return idx >= 0 && idx < ps.Length && RxPlayerNum.IsMatch(ps[idx].Name ?? "");
        }

        static bool IsCountCall(CodeInstruction p) =>
            (p.opcode == OpCodes.Call || p.opcode == OpCodes.Callvirt) && p.operand is MethodInfo mi &&
            mi.DeclaringType == typeof(HeroController) &&
            (mi.Name == "GetPlayersPlayingCount" || mi.Name == "GetLocalPlayerCount" || mi.Name == "GetPlayersAliveCount");

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var list = instructions.ToList();
            string root = RootTypeName(__originalMethod.DeclaringType);
            bool wl = Whitelist.Contains(root);
            bool inputReader = root == "InputReader";

            // index of the instruction carrying each label, to tell loop back-edges from forward branches
            var labelPos = new Dictionary<Label, int>();
            for (int i = 0; i < list.Count; i++) foreach (var l in list[i].labels) labelPos[l] = i;

            for (int k = 0; k < list.Count - 1; k++)
            {
                var v = IntValue(list[k]);
                if (v != 3 && v != 4 && v != 8) continue;
                var prev = k > 0 ? list[k - 1] : null; var next = list[k + 1];
                bool cmp = Compares.Contains(next.opcode);
                int? newValue = null; bool insertRemap = false;

                if (v == 8) { if (inputReader && cmp) newValue = Slots.ControllerIds; }
                else if (cmp && prev != null && IsPlayerNumLoad(prev, __originalMethod)) { newValue = v == 4 ? Slots.MaxPlayers : Slots.MaxPlayers - 1; insertRemap = true; }
                else if (v == 4 && cmp && prev != null && IsCountCall(prev)) newValue = Slots.MaxPlayers;
                else if (wl && v == 4 && next.opcode == OpCodes.Newarr) newValue = inputReader ? Slots.Gamepads : Slots.ArraySize;
                else if (wl && v == 4 && (next.opcode == OpCodes.Blt || next.opcode == OpCodes.Blt_S)
                         && next.operand is Label lb && labelPos.TryGetValue(lb, out int target) && target < k)
                    newValue = inputReader ? Slots.Gamepads : Slots.ArraySize;

                if (newValue == null) continue;
                var replacement = new CodeInstruction(OpCodes.Ldc_I4, newValue.Value);
                replacement.labels.AddRange(list[k].labels);
                replacement.blocks.AddRange(list[k].blocks);
                if (insertRemap)
                {
                    // ... playerNum ; call Remap ; ldc 8 ; compare
                    var call = new CodeInstruction(OpCodes.Call, RemapMethod);
                    call.labels.AddRange(list[k].labels);
                    replacement.labels.Clear();
                    list[k] = replacement;
                    list.Insert(k, call);
                    k++;
                    labelPos.Clear();
                    for (int i = 0; i < list.Count; i++) foreach (var l in list[i].labels) labelPos[l] = i;
                }
                else list[k] = replacement;
                PatchedSites++;
            }
            return list;
        }
    }
}
