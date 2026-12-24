using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace ArabicLocalization
{
    /// <summary>
    /// Arabic for the Unity Mod Manager window (Ctrl+F10) and for the settings of our mods.
    /// UMM has no translation support, so its UI methods get their string literals swapped
    /// (shaped, visual-order Arabic) by a transpiler. String-switch keys and the tab names
    /// (used as switch keys) are left alone; tab captions are translated at draw time.
    /// </summary>
    internal static class UmmArabic
    {
        static readonly Dictionary<string, string> Raw = new Dictionary<string, string>
        {
            // UMM window
            ["Close"] = "إغلاق",
            ["Save"] = "حفظ",
            ["Filter:"] = "بحث:",
            ["Mod Manager "] = "مدير المودات ",
            ["Clear"] = "مسح",
            ["Reload"] = "إعادة تحميل",
            ["Options"] = "خيارات",
            ["Home page"] = "الصفحة الرئيسية",
            ["Available update"] = "تحديث متوفر",
            ["Active"] = "مفعّل",
            ["Inactive"] = "معطّل",
            ["Need restart"] = "يحتاج إعادة تشغيل",
            ["Errors"] = "أخطاء",
            ["Drag window"] = "لسحب النافذة",
            ["Hotkey (default Ctrl+F10)"] = "مفتاح الاختصار (الافتراضي Ctrl+F10)",
            ["Check updates"] = "التحقق من التحديثات",
            ["Show this window on startup"] = "إظهار هذه النافذة عند التشغيل",
            ["Window size"] = "حجم النافذة",
            ["Width "] = "العرض ",
            ["Height"] = "الارتفاع",
            ["Apply"] = "تطبيق",
            ["UI"] = "الواجهة",
            ["Font"] = "الخط",
            ["Scale"] = "التكبير",
            ["Mods Hotkeys"] = "اختصارات المودات",
            ["Hide"] = "إخفاء",
            ["Show"] = "إظهار",
            ["Open detailed log"] = "فتح السجل المفصل",
            // tabs / columns / choices
            ["Mods"] = "المودات",
            ["Logs"] = "السجل",
            ["Settings"] = "الإعدادات",
            ["Name"] = "الاسم",
            ["Version"] = "الإصدار",
            ["Requirements"] = "المتطلبات",
            ["On/Off"] = "تشغيل",
            ["Status"] = "الحالة",
            ["Disabled"] = "معطّل",
            ["Once a day"] = "مرة يوميًا",
            ["Everytime"] = "كل مرة",
            ["No"] = "لا",
            ["Yes"] = "نعم",
            // EightPlayers settings
            ["8 local players. Slots: 1-5 = game slots 0-4, 6-8 = slots 6-8 (slot 5 is the game's neutral team)."] =
                "8 لاعبين محليين. اللاعبون 1-5 في خانات اللعبة 0-4، و6-8 في الخانات 6-8 (الخانة 5 للفريق المحايد في اللعبة).",
            ["Patched {0} methods / {1} constants. Rewired players: {2}"] = "عُدّلت {0} دالة و{1} ثابتًا. لاعبو Rewired: {2}",
            ["Debug keys: F9 adds a virtual gamepad player (walks, jumps, fires by itself), F7 finishes the level"] = "مفاتيح التجربة: F9 يضيف لاعبًا بيد تحكم وهمية (يمشي ويقفز ويطلق وحده)، وF7 ينهي المرحلة",
            ["Versus: free hero choice from the whole roster (arrows)"] = "المواجهة: اختيار حر من كل الشخصيات بالأسهم",
            ["Versus: a hero picked by one player is greyed out for the others"] = "المواجهة: الشخصية التي يختارها لاعب تصير رمادية ولا يختارها غيره",
            ["Join with Start (pads) / Enter (keyboard) instead of Fire"] = "الانضمام بزر ستارت (اليد) أو Enter (الكيبورد) بدل زر الإطلاق",
            ["Player panel size with more than 4 players"] = "حجم لوحات اللاعبين عند أكثر من 4 لاعبين",
            ["Unlock every hero (not saved to your progress)"] = "فتح كل الشخصيات (لا يُحفظ في تقدّمك)",
            // ArabicLocalization settings
            ["Always use Arabic (otherwise pick it in Options > Language)"] = "استخدم العربية دائمًا (وإلا فاخترها من الخيارات ثم اللغة)",
            ["Arabic strings loaded: {0}. English keys seen: {1}"] = "النصوص العربية المحمّلة: {0}. المفاتيح الإنجليزية: {1}",
            ["Switch to Arabic now"] = "التحويل للعربية الآن",
            ["Dump English strings to en.json"] = "حفظ النصوص الإنجليزية في en.json",
            ["Translate the Mod Manager window"] = "ترجمة نافذة مدير المودات",
        };

        static Dictionary<string, string> map;
        public static Dictionary<string, string> Map
        {
            get
            {
                if (map == null)
                {
                    map = new Dictionary<string, string>();
                    foreach (var kv in Raw) map[kv.Key] = ArabicShaper.Fix(kv.Value);
                }
                return map;
            }
        }

        public static string T(string s) => s != null && Main.Settings.TranslateModManager && Map.TryGetValue(s, out var a) ? a : s;

        static readonly HashSet<string> SwitchKeys = new HashSet<string> { "Mods", "Logs", "Settings" };
        static readonly MethodInfo ToolbarOrig = AccessTools.Method(typeof(GUILayout), "Toolbar",
            new[] { typeof(int), typeof(string[]), typeof(GUIStyle), typeof(GUILayoutOption[]) });
        static readonly MethodInfo ToolbarOurs = AccessTools.Method(typeof(UmmArabic), nameof(Toolbar));
        static readonly MethodInfo TMI = AccessTools.Method(typeof(UmmArabic), nameof(T));

        public static int Toolbar(int selected, string[] texts, GUIStyle style, GUILayoutOption[] options)
            => GUILayout.Toolbar(selected, texts.Select(T).ToArray(), style, options);

        public static void Apply(Harmony harmony)
        {
            var targets = new List<MethodBase>();
            CollectMethods(typeof(UnityModManager.UI), targets);
            foreach (var name in new[] { "EightPlayers.Main", "ArabicLocalization.Main" })
            {
                var t = AccessTools.TypeByName(name);
                var m = t != null ? AccessTools.Method(t, "OnGUI") : null;
                if (m != null) targets.Add(m);
            }
            var transpiler = new HarmonyMethod(AccessTools.Method(typeof(UmmArabic), nameof(Transpiler)));
            int n = 0;
            foreach (var m in targets.Distinct())
            {
                try
                {
                    bool has = PatchProcessor.ReadMethodBody(m).Any(kv =>
                        (kv.Key == OpCodes.Ldstr && kv.Value is string s && Raw.ContainsKey(s)) ||
                        (kv.Value is MethodInfo mi && mi == ToolbarOrig));
                    if (!has) continue;
                    harmony.Patch(m, transpiler: transpiler);
                    n++;
                }
                catch (Exception e) { Main.Log("UMM translate skip " + m.DeclaringType?.Name + "." + m.Name + ": " + e.Message); }
            }
            Main.Log($"Mod Manager window: translated {n} methods");
        }

        static void CollectMethods(Type t, List<MethodBase> into)
        {
            if (t.IsGenericTypeDefinition) return;
            foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!m.IsAbstract && !m.IsGenericMethodDefinition && m.GetMethodBody() != null) into.Add(m);
            foreach (var nt in t.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)) CollectMethods(nt, into);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                var ins = list[i];
                if (ins.opcode == OpCodes.Ldstr && ins.operand is string s && Raw.ContainsKey(s))
                {
                    var next = i + 1 < list.Count ? list[i + 1] : null;
                    bool isCompare = next != null && next.operand is MethodInfo nm && nm.DeclaringType == typeof(string) && (nm.Name == "op_Equality" || nm.Name == "Equals" || nm.Name == "op_Inequality");
                    if (isCompare || SwitchKeys.Contains(s)) continue;
                    // ldstr "x" -> ldstr "x"; call T  (so the setting can turn it off live)
                    list.Insert(i + 1, new CodeInstruction(OpCodes.Call, TMI));
                    i++;
                }
                else if ((ins.opcode == OpCodes.Call || ins.opcode == OpCodes.Callvirt) && ins.operand is MethodInfo mi && mi == ToolbarOrig)
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = ToolbarOurs;
                }
            }
            return list;
        }

        /// <summary>Things UMM built before we loaded: column captions, choice arrays, mod names.</summary>
        public static void FixRuntimeTexts()
        {
            if (!Main.Settings.TranslateModManager) return;
            try
            {
                var ui = UnityModManager.UI.Instance;
                if (ui != null)
                {
                    foreach (var field in new[] { "mOriginColumns", "mColumns" })
                    {
                        if (!(AccessTools.Field(typeof(UnityModManager.UI), field)?.GetValue(ui) is IList cols)) continue;
                        foreach (var col in cols)
                        {
                            var f = AccessTools.Field(col.GetType(), "name");
                            if (f?.GetValue(col) is string s) f.SetValue(col, T(s));
                        }
                    }
                }
                foreach (var field in new[] { "mCheckUpdateStrings", "mShowOnStartStrings" })
                {
                    var f = AccessTools.Field(typeof(UnityModManager.UI), field);
                    if (f?.GetValue(null) is string[] arr) for (int i = 0; i < arr.Length; i++) arr[i] = T(arr[i]);
                }
                foreach (var me in UnityModManager.modEntries)
                {
                    var info = me.Info;
                    if (info != null && info.Id == "EightPlayers" && info.DisplayName == "8 Players (Local Co-op)")
                        info.DisplayName = "ثمانية لاعبين (8 Players)";
                    if (info != null && ArabicShaper.ContainsArabic(info.DisplayName) && !ArabicShaper.LogicalOf.ContainsKey(info.DisplayName))
                        info.DisplayName = ArabicShaper.Fix(info.DisplayName);
                }
            }
            catch (Exception e) { Main.Log("UMM runtime texts: " + e.Message); }
        }
    }
}
