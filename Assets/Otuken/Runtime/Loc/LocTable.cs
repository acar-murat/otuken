using System;
using System.Collections.Generic;
using System.Text;

namespace Otuken.Loc
{
    /// <summary>
    /// The string table: one row per key with an English and a Turkish text, read from a CSV with the header
    /// <c>key,en,tr</c> (RFC 4180 quoting). Engine-free so tests can load it without Unity.
    /// Lookup follows SPEC 10.1: current language, then English, then the key itself.
    /// </summary>
    public sealed class LocTable
    {
        public const string English = "en", Turkish = "tr";

        readonly Dictionary<string, string> _en = new Dictionary<string, string>(1024, StringComparer.Ordinal);
        readonly Dictionary<string, string> _tr = new Dictionary<string, string>(1024, StringComparer.Ordinal);

        public int Count { get; private set; }

        public void Set(string key, string en, string tr)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!_en.ContainsKey(key) && !_tr.ContainsKey(key)) Count++;
            if (!string.IsNullOrEmpty(en)) _en[key] = en; else _en.Remove(key);
            if (!string.IsNullOrEmpty(tr)) _tr[key] = tr; else _tr.Remove(key);
        }

        public bool Has(string key) => key != null && (_en.ContainsKey(key) || _tr.ContainsKey(key));

        /// <summary>The text for the language, falling back to English and then to the key.</summary>
        public string Get(string key, string language)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (language == Turkish && _tr.TryGetValue(key, out var t)) return t;
            if (_en.TryGetValue(key, out var e)) return e;
            if (language != Turkish && _tr.TryGetValue(key, out t)) return t;   // English missing: better Turkish than a key
            return key;
        }

        /// <summary>True when the language itself has the key (no fallback).</summary>
        public bool HasIn(string key, string language) =>
            key != null && (language == Turkish ? _tr.ContainsKey(key) : _en.ContainsKey(key));

        /// <summary>Parses <c>key,en,tr</c> rows. Lines starting with '#' and the header row are skipped.</summary>
        public static LocTable Parse(string csv)
        {
            var table = new LocTable();
            if (string.IsNullOrEmpty(csv)) return table;
            var row = new List<string>(3);
            int i = 0;
            if (csv[0] == '﻿') i = 1;   // byte order mark
            while (i < csv.Length)
            {
                i = ReadRow(csv, i, row);
                if (row.Count == 0 || row[0].Length == 0 || row[0][0] == '#' || row[0] == "key") continue;
                table.Set(row[0], row.Count > 1 ? row[1] : "", row.Count > 2 ? row[2] : "");
            }
            return table;
        }

        static int ReadRow(string s, int i, List<string> row)
        {
            row.Clear();
            var sb = new StringBuilder();
            bool quoted = false, any = false;
            while (i < s.Length)
            {
                char c = s[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < s.Length && s[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                        quoted = false; i++; continue;
                    }
                    sb.Append(c); i++; continue;
                }
                if (c == '"') { quoted = true; any = true; i++; continue; }
                if (c == ',') { row.Add(sb.ToString()); sb.Clear(); any = true; i++; continue; }
                if (c == '\r') { i++; continue; }
                if (c == '\n') { i++; break; }
                sb.Append(c); any = true; i++;
            }
            if (any || sb.Length > 0) row.Add(sb.ToString());
            return i;
        }
    }
}
