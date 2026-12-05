using System.Collections.Generic;
using System.Text;

namespace Ironclad.Core
{
    /// <summary>
    /// A handful of named strings as one text, for the Google Play Games saved game on Android (it holds one blob;
    /// iCloud's key-value store on iPhone keeps names itself). One "name TAB value" line each, names in order so the
    /// same contents always give the same text.
    /// </summary>
    public static class CloudBox
    {
        public static string Write(IDictionary<string, string> box)
        {
            var keys = new List<string>(box.Keys);
            keys.Sort(string.CompareOrdinal);
            var sb = new StringBuilder();
            foreach (var k in keys) sb.Append(Escape(k)).Append('\t').Append(Escape(box[k] ?? "")).Append('\n');
            return sb.ToString();
        }

        public static void Read(string text, IDictionary<string, string> into)
        {
            into.Clear();
            if (string.IsNullOrEmpty(text)) return;
            foreach (var line in text.Split('\n'))
            {
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                into[Unescape(line.Substring(0, tab))] = Unescape(line.Substring(tab + 1));
            }
        }

        static string Escape(string s)
        {
            if (s.IndexOfAny(Special) < 0) return s;
            return s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\t", "\\t").Replace("\r", "\\r");
        }

        static readonly char[] Special = { '\\', '\n', '\t', '\r' };

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char n = s[++i];
                sb.Append(n == 'n' ? '\n' : n == 't' ? '\t' : n == 'r' ? '\r' : n);
            }
            return sb.ToString();
        }
    }
}
