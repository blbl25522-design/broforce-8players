using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Localisation;
using UnityEngine;
using UnityModManagerNet;

namespace ArabicLocalization
{
    public class Settings : UnityModManager.ModSettings
    {
        public bool ForceArabic = true;
        public string FontNames = "Tahoma,Arial,Segoe UI";
        public bool TranslateModManager = true;
        public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);
    }

    public static class Main
    {
        public const string Code = "ar";
        public static UnityModManager.ModEntry Mod;
        public static Settings Settings;
        public static Dictionary<string, string> Arabic = new Dictionary<string, string>();
        public static Dictionary<string, string> English;
        public static Font ArabicFont;
        static bool languageSetUp;

        public static void Log(string s) => Mod?.Logger.Log(s);

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Mod = modEntry;
            Settings = UnityModManager.ModSettings.Load<Settings>(modEntry);
            try
            {
                var path = Path.Combine(modEntry.Path, "ar.json");
                if (File.Exists(path)) Arabic = Json.ParseFlat(File.ReadAllText(path, System.Text.Encoding.UTF8));
                Log($"Arabic strings: {Arabic.Count}");
                new Harmony(modEntry.Info.Id).PatchAll(Assembly.GetExecutingAssembly());
            }
            catch (Exception e) { Log("Load failed: " + e); return false; }
            modEntry.OnGUI = OnGUI;
            modEntry.OnSaveGUI = e => Settings.Save(e);
            modEntry.OnUpdate = (e, dt) => { EnsureLanguage(); UmmTick(); };
            return true;
        }

        static bool ummPatched;
        static float ummNext;
        static void UmmTick()
        {
            if (!ummPatched)
            {
                ummPatched = true;
                try { UmmArabic.Apply(new Harmony(Mod.Info.Id + ".umm")); } catch (Exception ex) { Log("UMM translate failed: " + ex); }
            }
            if (Time.realtimeSinceStartup >= ummNext) { ummNext = Time.realtimeSinceStartup + 2f; UmmArabic.FixRuntimeTexts(); }
        }

        static void OnGUI(UnityModManager.ModEntry e)
        {
            Settings.TranslateModManager = GUILayout.Toggle(Settings.TranslateModManager, "Translate the Mod Manager window");
            Settings.ForceArabic = GUILayout.Toggle(Settings.ForceArabic, "Always use Arabic (otherwise pick it in Options > Language)");
            GUILayout.Label($"Arabic strings loaded: {Arabic.Count}. English keys seen: {English?.Count ?? 0}");
            if (GUILayout.Button("Switch to Arabic now", GUILayout.Width(220))) LanguageManager.ChangeLanguage(Code);
            if (GUILayout.Button("Dump English strings to en.json", GUILayout.Width(220))) DumpEnglish();
        }

        /// <summary>Adds "ar" to the game's language list and the Arabic font to its fallback fonts, once the manager exists.</summary>
        public static void EnsureLanguage()
        {
            if (languageSetUp || !BitCode.Singleton<LanguageManager>.InstanceExists) return;
            var lm = BitCode.Singleton<LanguageManager>.Instance;
            if (lm.Languages == null) return;
            languageSetUp = true;
            try
            {
                if (!lm.Languages.Contains(Code)) lm.Languages.Add(Code);
                CaptureEnglish(lm);
                ArabicFont = MakeFont();
                var fonts = (lm.FallbackFonts ?? new LanguageFallbackFont[0]).Where(f => f.languageCode != Code).ToList();
                fonts.Add(new LanguageFallbackFont { languageCode = Code, fallbackFont = ArabicFont });
                lm.FallbackFonts = fonts.ToArray();
                Log($"Languages: {string.Join(",", lm.Languages.ToArray())}; fallback fonts: {string.Join(",", fonts.Select(f => f.languageCode).ToArray())}; font={ArabicFont?.name}");
                if (!File.Exists(Path.Combine(Mod.Path, "en.json"))) DumpEnglish();
                if (Settings.ForceArabic || PlayerOptions.Instance?.overrideLanguage == Code) LanguageManager.ChangeLanguage(Code);
            }
            catch (Exception e) { Log("EnsureLanguage failed: " + e); }
        }

        static Font MakeFont()
        {
            var names = Settings.FontNames.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            var f = Font.CreateDynamicFontFromOSFont(names, 32);
            f.name = "ArabicFallback(" + names[0] + ")";
            // make sure the glyphs exist so the first frame isn't blank
            f.RequestCharactersInTexture(ArabicShaper.Fix("ابتثجحخدذرزسشصضطظعغفقكلمنهوي"), 32);
            return f;
        }

        /// <summary>Reads the English bank (the default language) so missing Arabic keys fall back to English.</summary>
        static void CaptureEnglish(LanguageManager lm)
        {
            if (English != null) return;
            var bank = Traverse.Create(lm).Field("stringBank").GetValue<StringLanguageBank>();
            if (bank == null)
            {
                var config = Traverse.Create(lm).Field("config").GetValue<LanguageManagerConfig>();
                if (config != null)
                    bank = Resources.Load<StringLanguageBank>(PathHelpers.GetResourcesRelativePath(Path.Combine(config.LoadDestination, "en")));
            }
            English = Banks.ToDictionary(bank);
            Log($"English keys: {English.Count}");
        }

        public static void DumpEnglish()
        {
            if (English == null) return;
            File.WriteAllText(Path.Combine(Mod.Path, "en.json"), Json.WriteFlat(English.OrderBy(k => k.Key)), System.Text.Encoding.UTF8);
            Log("Wrote en.json with " + English.Count + " strings");
        }
    }

    internal static class Banks
    {
        static readonly FieldInfo DictField = AccessTools.Field(typeof(LanguageBank<string, StringLanguageKeyValuePair>), "languageValuesDictionary");
        static readonly FieldInfo ListField = AccessTools.Field(typeof(LanguageBank<string, StringLanguageKeyValuePair>), "languageValues");
        static StringLanguageBank arabicBank;

        public static Dictionary<string, string> ToDictionary(StringLanguageBank bank)
        {
            var res = new Dictionary<string, string>();
            if (bank == null) return res;
            if (ListField.GetValue(bank) is List<StringLanguageKeyValuePair> list)
                foreach (var kv in list) if (kv != null && kv.Key != null && !res.ContainsKey(kv.Key)) res[kv.Key] = kv.Value;
            return res;
        }

        /// <summary>A StringLanguageBank holding the shaped Arabic text, English for keys not translated yet.</summary>
        public static StringLanguageBank Arabic()
        {
            if (arabicBank != null) return arabicBank;
            arabicBank = ScriptableObject.CreateInstance<StringLanguageBank>();
            UnityEngine.Object.DontDestroyOnLoad(arabicBank);
            var dict = new Dictionary<string, string>();
            if (Main.English != null) foreach (var kv in Main.English) dict[kv.Key] = kv.Value;
            foreach (var kv in Main.Arabic) if (!string.IsNullOrEmpty(kv.Value)) dict[kv.Key] = ArabicShaper.Fix(kv.Value);
            DictField.SetValue(arabicBank, dict);
            Main.Log($"Arabic bank built: {dict.Count} keys");
            return arabicBank;
        }
    }

    // ---- "ar" uses our string bank and the English sprite/material/bubble banks ----
    [HarmonyPatch(typeof(LanguageManager), "LoadStringBank")]
    static class LoadStringBank_Patch
    {
        static bool Prefix(LanguageManager __instance, string language, ref bool __result)
        {
            if (language != Main.Code) return true;
            Traverse.Create(__instance).Field("stringBank").SetValue(Banks.Arabic());
            __result = true;
            return false;
        }
    }

    [HarmonyPatch]
    static class OtherBanks_Patch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(LanguageManager), "LoadSpriteBank");
            yield return AccessTools.Method(typeof(LanguageManager), "LoadRawImageMaterialBank");
            yield return AccessTools.Method(typeof(LanguageManager), "LoadReactionBubbleConfigBank");
        }
        static void Prefix(ref string language) { if (language == Main.Code) language = "en"; }
    }

    [HarmonyPatch(typeof(LanguageManager), "SetCurrentLanguage")]
    static class SetCurrentLanguage_Patch
    {
        static void Postfix() => Main.EnsureLanguage();
    }
}

namespace ArabicLocalization
{
    /// <summary>Re-wrap paragraphs: let Unity break the logical text, then reorder each line.</summary>
    [HarmonyPatch(typeof(Localisation.LocalisedText), "LanguageChanged")]
    static class LocalisedTextWrap_Patch
    {
        static void Postfix(Localisation.LocalisedText __instance)
        {
            try
            {
                if (!BitCode.Singleton<LanguageManager>.InstanceExists) return;
                if (BitCode.Singleton<LanguageManager>.Instance.CurrentLanguage != Main.Code) return;
                var t = __instance.TextObject;
                if (t == null || t.horizontalOverflow != UnityEngine.HorizontalWrapMode.Wrap) return;
                if (t.text == null || !ArabicShaper.LogicalOf.TryGetValue(t.text, out var logical)) return;
                var size = t.rectTransform.rect.size;
                if (size.x <= 1f) return;
                var gen = new UnityEngine.TextGenerator();
                gen.Populate(logical, t.GetGenerationSettings(size));
                var starts = new System.Collections.Generic.List<int>();
                foreach (var l in gen.lines) starts.Add(l.startCharIdx);
                if (starts.Count <= 1) return;
                var visual = ArabicShaper.ReorderLines(logical, starts);
                t.alignment = RightAlign(t.alignment);
                t.text = visual;
            }
            catch (System.Exception e) { Main.Log("wrap: " + e.Message); }
        }

        static UnityEngine.TextAnchor RightAlign(UnityEngine.TextAnchor a)
        {
            switch (a)
            {
                case UnityEngine.TextAnchor.UpperLeft: return UnityEngine.TextAnchor.UpperRight;
                case UnityEngine.TextAnchor.MiddleLeft: return UnityEngine.TextAnchor.MiddleRight;
                case UnityEngine.TextAnchor.LowerLeft: return UnityEngine.TextAnchor.LowerRight;
                default: return a;
            }
        }
    }

    /// <summary>Show the Arabic entry's own name in the language list whatever language is active.</summary>
    [HarmonyPatch(typeof(Localisation.LanguageManager), "GetLocalisedString")]
    static class LanguageName_Patch
    {
        static readonly string Name = ArabicShaper.Fix("العربية");
        static void Postfix(string key, ref string __result)
        {
            if (key == "LANGUAGE_NAME_" + Main.Code && (string.IsNullOrEmpty(__result) || __result == key)) __result = Name;
        }
    }
}
