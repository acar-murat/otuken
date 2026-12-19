using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Otuken.Net
{
    /// <summary>
    /// Just enough JSON for room beacons: one flat object whose values are strings, numbers, booleans, null or
    /// arrays of those. Beacons come from any device on the LAN (and other engines), so parsing never throws:
    /// <see cref="TryParseObject"/> returns false on anything else.
    /// </summary>
    public static class MiniJson
    {
        public static bool TryParseObject(string json, Dictionary<string, object> into)
        {
            into.Clear();
            if (string.IsNullOrEmpty(json) || json.Length > 8192) return false;
            int i = 0;
            try
            {
                Ws(json, ref i);
                if (!Eat(json, ref i, '{')) return false;
                Ws(json, ref i);
                if (Eat(json, ref i, '}')) return true;
                while (true)
                {
                    Ws(json, ref i);
                    if (!ReadString(json, ref i, out var key)) return false;
                    Ws(json, ref i);
                    if (!Eat(json, ref i, ':')) return false;
                    Ws(json, ref i);
                    if (!ReadValue(json, ref i, true, out var value)) return false;
                    into[key] = value;
                    Ws(json, ref i);
                    if (Eat(json, ref i, ',')) continue;
                    if (Eat(json, ref i, '}')) return true;
                    return false;
                }
            }
            catch (IndexOutOfRangeException) { return false; }
        }

        static bool ReadValue(string s, ref int i, bool allowArray, out object value)
        {
            value = null;
            if (i >= s.Length) return false;
            char c = s[i];
            if (c == '"') { bool ok = ReadString(s, ref i, out var str); value = str; return ok; }
            if (c == 't' && Word(s, ref i, "true")) { value = true; return true; }
            if (c == 'f' && Word(s, ref i, "false")) { value = false; return true; }
            if (c == 'n' && Word(s, ref i, "null")) { value = null; return true; }
            if (c == '[' && allowArray)
            {
                i++;
                var list = new List<object>();
                Ws(s, ref i);
                if (Eat(s, ref i, ']')) { value = list; return true; }
                while (true)
                {
                    Ws(s, ref i);
                    if (!ReadValue(s, ref i, false, out var item)) return false;
                    list.Add(item);
                    if (list.Count > 64) return false;
                    Ws(s, ref i);
                    if (Eat(s, ref i, ',')) continue;
                    if (Eat(s, ref i, ']')) { value = list; return true; }
                    return false;
                }
            }
            if (c == '-' || (c >= '0' && c <= '9'))
            {
                int start = i;
                i++;
                while (i < s.Length && "0123456789.eE+-".IndexOf(s[i]) >= 0) i++;
                if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return false;
                value = d;
                return true;
            }
            return false;
        }

        static bool ReadString(string s, ref int i, out string str)
        {
            str = null;
            if (i >= s.Length || s[i] != '"') return false;
            i++;
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') { str = sb.ToString(); return true; }
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) return false;
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp)) return false;
                        sb.Append((char)cp);
                        i += 4;
                        break;
                    default: return false;
                }
            }
            return false;
        }

        static bool Word(string s, ref int i, string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        static bool Eat(string s, ref int i, char c)
        {
            if (i < s.Length && s[i] == c) { i++; return true; }
            return false;
        }

        static void Ws(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        /// <summary>A JSON string literal with escapes.</summary>
        public static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
