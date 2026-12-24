using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ArabicLocalization
{
    /// <summary>Tiny reader/writer for a flat JSON object of strings: { "KEY": "value", ... }.</summary>
    internal static class Json
    {
        public static Dictionary<string, string> ParseFlat(string s)
        {
            var d = new Dictionary<string, string>();
            int i = 0;
            Skip(s, ref i);
            if (i >= s.Length || s[i] != '{') return d;
            i++;
            while (true)
            {
                Skip(s, ref i);
                if (i >= s.Length || s[i] == '}') break;
                string k = Str(s, ref i);
                Skip(s, ref i); i++; // ':'
                Skip(s, ref i);
                string v = Str(s, ref i);
                d[k] = v;
                Skip(s, ref i);
                if (i < s.Length && s[i] == ',') i++;
            }
            return d;
        }

        static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // opening quote
            while (i < s.Length && s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\') { sb.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u': sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
            i++; // closing quote
            return sb.ToString();
        }

        public static string Escape(string v)
        {
            var sb = new StringBuilder();
            foreach (char c in v)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        public static string WriteFlat(IEnumerable<KeyValuePair<string, string>> items)
        {
            var sb = new StringBuilder("{\n");
            bool first = true;
            foreach (var kv in items)
            {
                if (!first) sb.Append(",\n");
                first = false;
                sb.Append("  \"").Append(Escape(kv.Key)).Append("\": \"").Append(Escape(kv.Value ?? "")).Append('"');
            }
            return sb.Append("\n}\n").ToString();
        }
    }
}
