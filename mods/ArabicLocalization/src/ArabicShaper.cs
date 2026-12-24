using System.Collections.Generic;
using System.Text;

namespace ArabicLocalization
{
    /// <summary>
    /// Unity 2017 draws text left-to-right and does not join Arabic letters. This converts logical Arabic text
    /// into presentation forms (U+FE70–U+FEFF), joins lam-alef, and reorders each line for left-to-right drawing,
    /// keeping runs of Latin letters, digits and {0}-style placeholders readable.
    /// </summary>
    public static class ArabicShaper
    {
        // isolated, final, initial, medial (0 = form does not exist; the letter does not join forward)
        static readonly Dictionary<char, char[]> Forms = new Dictionary<char, char[]>
        {
            { 'ء', new[] { 'ﺀ', '\0', '\0', '\0' } },           // ء
            { 'آ', new[] { 'ﺁ', 'ﺂ', '\0', '\0' } },       // آ
            { 'أ', new[] { 'ﺃ', 'ﺄ', '\0', '\0' } },       // أ
            { 'ؤ', new[] { 'ﺅ', 'ﺆ', '\0', '\0' } },       // ؤ
            { 'إ', new[] { 'ﺇ', 'ﺈ', '\0', '\0' } },       // إ
            { 'ئ', new[] { 'ﺉ', 'ﺊ', 'ﺋ', 'ﺌ' } }, // ئ
            { 'ا', new[] { 'ﺍ', 'ﺎ', '\0', '\0' } },       // ا
            { 'ب', new[] { 'ﺏ', 'ﺐ', 'ﺑ', 'ﺒ' } }, // ب
            { 'ة', new[] { 'ﺓ', 'ﺔ', '\0', '\0' } },       // ة
            { 'ت', new[] { 'ﺕ', 'ﺖ', 'ﺗ', 'ﺘ' } }, // ت
            { 'ث', new[] { 'ﺙ', 'ﺚ', 'ﺛ', 'ﺜ' } }, // ث
            { 'ج', new[] { 'ﺝ', 'ﺞ', 'ﺟ', 'ﺠ' } }, // ج
            { 'ح', new[] { 'ﺡ', 'ﺢ', 'ﺣ', 'ﺤ' } }, // ح
            { 'خ', new[] { 'ﺥ', 'ﺦ', 'ﺧ', 'ﺨ' } }, // خ
            { 'د', new[] { 'ﺩ', 'ﺪ', '\0', '\0' } },       // د
            { 'ذ', new[] { 'ﺫ', 'ﺬ', '\0', '\0' } },       // ذ
            { 'ر', new[] { 'ﺭ', 'ﺮ', '\0', '\0' } },       // ر
            { 'ز', new[] { 'ﺯ', 'ﺰ', '\0', '\0' } },       // ز
            { 'س', new[] { 'ﺱ', 'ﺲ', 'ﺳ', 'ﺴ' } }, // س
            { 'ش', new[] { 'ﺵ', 'ﺶ', 'ﺷ', 'ﺸ' } }, // ش
            { 'ص', new[] { 'ﺹ', 'ﺺ', 'ﺻ', 'ﺼ' } }, // ص
            { 'ض', new[] { 'ﺽ', 'ﺾ', 'ﺿ', 'ﻀ' } }, // ض
            { 'ط', new[] { 'ﻁ', 'ﻂ', 'ﻃ', 'ﻄ' } }, // ط
            { 'ظ', new[] { 'ﻅ', 'ﻆ', 'ﻇ', 'ﻈ' } }, // ظ
            { 'ع', new[] { 'ﻉ', 'ﻊ', 'ﻋ', 'ﻌ' } }, // ع
            { 'غ', new[] { 'ﻍ', 'ﻎ', 'ﻏ', 'ﻐ' } }, // غ
            { 'ـ', new[] { 'ـ', 'ـ', 'ـ', 'ـ' } }, // ـ tatweel
            { 'ف', new[] { 'ﻑ', 'ﻒ', 'ﻓ', 'ﻔ' } }, // ف
            { 'ق', new[] { 'ﻕ', 'ﻖ', 'ﻗ', 'ﻘ' } }, // ق
            { 'ك', new[] { 'ﻙ', 'ﻚ', 'ﻛ', 'ﻜ' } }, // ك
            { 'ل', new[] { 'ﻝ', 'ﻞ', 'ﻟ', 'ﻠ' } }, // ل
            { 'م', new[] { 'ﻡ', 'ﻢ', 'ﻣ', 'ﻤ' } }, // م
            { 'ن', new[] { 'ﻥ', 'ﻦ', 'ﻧ', 'ﻨ' } }, // ن
            { 'ه', new[] { 'ﻩ', 'ﻪ', 'ﻫ', 'ﻬ' } }, // ه
            { 'و', new[] { 'ﻭ', 'ﻮ', '\0', '\0' } },       // و
            { 'ى', new[] { 'ﻯ', 'ﻰ', '\0', '\0' } },       // ى
            { 'ي', new[] { 'ﻱ', 'ﻲ', 'ﻳ', 'ﻴ' } }, // ي
        };

        // lam + alef variants -> (isolated, final)
        static readonly Dictionary<char, char[]> LamAlef = new Dictionary<char, char[]>
        {
            { 'آ', new[] { 'ﻵ', 'ﻶ' } },
            { 'أ', new[] { 'ﻷ', 'ﻸ' } },
            { 'إ', new[] { 'ﻹ', 'ﻺ' } },
            { 'ا', new[] { 'ﻻ', 'ﻼ' } },
        };

        static bool IsHaraka(char c) => (c >= 'ً' && c <= 'ٟ') || c == 'ٰ';
        static bool IsArabic(char c) => (c >= '؀' && c <= 'ۿ') || (c >= 'ﭐ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻿');
        static bool JoinsForward(char c) => Forms.TryGetValue(c, out var f) && f[2] != '\0';
        static bool Joins(char c) => Forms.ContainsKey(c);

        public static bool ContainsArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (c >= '؀' && c <= 'ۿ') return true;
            return false;
        }

        /// <summary>Shape and reorder every line; returns text ready for a left-to-right renderer.</summary>
        public static readonly Dictionary<string, string> LogicalOf = new Dictionary<string, string>();

        public static string Fix(string text)
        {
            if (!ContainsArabic(text)) return text;
            var shaped = Shape(text.Replace("\r\n", "\n"));
            var lines = shaped.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = Reorder(lines[i]);
            var visual = string.Join("\n", lines);
            LogicalOf[visual] = shaped;
            return visual;
        }

        /// <summary>Reorder a shaped logical string that the renderer broke at the given line starts.</summary>
        public static string ReorderLines(string shapedLogical, IList<int> lineStarts)
        {
            var parts = new List<string>();
            for (int i = 0; i < lineStarts.Count; i++)
            {
                int s = lineStarts[i];
                if (s < 0 || s > shapedLogical.Length) continue;
                int e = i + 1 < lineStarts.Count ? System.Math.Min(lineStarts[i + 1], shapedLogical.Length) : shapedLogical.Length;
                if (e < s) e = s;
                parts.Add(Reorder(shapedLogical.Substring(s, e - s).Trim(' ', '\n')));
            }
            return string.Join("\n", parts.ToArray());
        }

        /// <summary>Contextual forms in logical order.</summary>
        public static string Shape(string s)
        {
            var sb = new StringBuilder(s.Length);
            int n = s.Length;
            for (int i = 0; i < n; i++)
            {
                char c = s[i];
                if (!Forms.TryGetValue(c, out var f)) { sb.Append(c); continue; }

                char prev = PrevLetter(s, i), next = NextLetter(s, i);
                bool joinPrev = prev != '\0' && JoinsForward(prev);

                if (c == 'ل' && next != '\0' && LamAlef.ContainsKey(next))
                {
                    sb.Append(LamAlef[next][joinPrev ? 1 : 0]);
                    // keep harakat between lam and alef, skip the alef
                    int j = i + 1;
                    while (j < n && IsHaraka(s[j])) { sb.Append(s[j]); j++; }
                    i = j;
                    continue;
                }

                bool joinNext = next != '\0' && Joins(next) && f[2] != '\0';
                int form = joinPrev ? (joinNext ? 3 : 1) : (joinNext ? 2 : 0);
                char g = f[form];
                if (g == '\0') g = joinPrev && f[1] != '\0' ? f[1] : f[0];
                sb.Append(g);
            }
            return sb.ToString();
        }

        static char PrevLetter(string s, int i) { for (int j = i - 1; j >= 0; j--) { if (IsHaraka(s[j])) continue; return Forms.ContainsKey(s[j]) ? s[j] : '\0'; } return '\0'; }
        static char NextLetter(string s, int i) { for (int j = i + 1; j < s.Length; j++) { if (IsHaraka(s[j])) continue; return Forms.ContainsKey(s[j]) ? s[j] : '\0'; } return '\0'; }

        static bool IsStrongLtr(char c) => char.IsLetterOrDigit(c) && !IsArabic(c);

        enum Kind { Rtl, Ltr, Open, Close }

        struct Token { public Kind Kind; public string Text; public string Tag; public int Pair; }

        static readonly System.Text.RegularExpressions.Regex TagRx =
            new System.Text.RegularExpressions.Regex(@"^<(/?)([a-zA-Z]+)(=[^>]*)?>");

        /// <summary>
        /// Visual order for an RTL paragraph: runs are laid out right to left; Latin/digit runs keep their inner order.
        /// Unity rich-text tags are re-paired so spans stay valid after reversal; {0} placeholders stay intact.
        /// </summary>
        public static string Reorder(string s)
        {
            var toks = new List<Token>();
            int i = 0, n = s.Length;
            while (i < n)
            {
                char c = s[i];
                if (c == '<')
                {
                    var m = TagRx.Match(s.Substring(i));
                    if (m.Success)
                    {
                        toks.Add(new Token { Kind = m.Groups[1].Value == "/" ? Kind.Close : Kind.Open, Text = m.Value, Tag = m.Groups[2].Value.ToLowerInvariant(), Pair = -1 });
                        i += m.Length; continue;
                    }
                }
                if (c == '{' || c == '[')
                {
                    int end = s.IndexOf(c == '{' ? '}' : ']', i);
                    if (end > i && !ContainsArabic(s.Substring(i, end - i + 1))) { toks.Add(new Token { Kind = Kind.Ltr, Text = s.Substring(i, end - i + 1) }); i = end + 1; continue; }
                }
                if (IsStrongLtr(c))
                {
                    int j = i, lastStrong = i;
                    while (j < n && !IsArabic(s[j]) && s[j] != '<' && s[j] != '{')
                    {
                        if (IsStrongLtr(s[j])) lastStrong = j;
                        j++;
                    }
                    toks.Add(new Token { Kind = Kind.Ltr, Text = s.Substring(i, lastStrong - i + 1) });
                    i = lastStrong + 1;
                    continue;
                }
                toks.Add(new Token { Kind = Kind.Rtl, Text = Mirror(c).ToString() });
                i++;
            }
            // pair tags in logical order
            var stack = new List<int>();
            for (int t = 0; t < toks.Count; t++)
            {
                if (toks[t].Kind == Kind.Open) stack.Add(t);
                else if (toks[t].Kind == Kind.Close)
                    for (int k = stack.Count - 1; k >= 0; k--)
                        if (toks[stack[k]].Tag == toks[t].Tag)
                        {
                            var tk = toks[t]; tk.Pair = stack[k]; toks[t] = tk;
                            stack.RemoveAt(k); break;
                        }
            }
            var sb = new StringBuilder(n);
            for (int t = toks.Count - 1; t >= 0; t--)
            {
                var tk = toks[t];
                if (tk.Kind == Kind.Open) sb.Append("</").Append(tk.Tag).Append('>');
                else if (tk.Kind == Kind.Close) sb.Append(tk.Pair >= 0 ? toks[tk.Pair].Text : "<" + tk.Tag + ">");
                else sb.Append(tk.Text);
            }
            return sb.ToString();
        }

        static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '«': return '»';
                case '»': return '«';
                case '>': return '<';
                case '<': return '>';
                case '?': return '؟';
                default: return c;
            }
        }
    }
}
