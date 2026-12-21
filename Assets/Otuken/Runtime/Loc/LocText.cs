using System;
using System.Globalization;
using System.Text;

namespace Otuken.Loc
{
    /// <summary>
    /// Language-aware text helpers (engine-free): placeholder formatting, Turkish upper case (SPEC 10.6) and
    /// percentages (10.7). Numbers use a decimal comma in Turkish ("2,5 sn") and a point in English.
    /// </summary>
    public static class LocText
    {
        static readonly NumberFormatInfo TrNumbers = new NumberFormatInfo
        {
            NumberDecimalSeparator = ",", NumberGroupSeparator = ".", PercentDecimalSeparator = ",",
        };

        public static IFormatProvider NumbersFor(string language) =>
            language == LocTable.Turkish ? TrNumbers : NumberFormatInfo.InvariantInfo;

        /// <summary>
        /// Replaces <c>{n}</c> and <c>{n:format}</c> with the arguments. Unlike string.Format it never throws:
        /// missing arguments and stray braces stay as written, so a bad translation cannot crash a screen.
        /// </summary>
        public static string Format(string template, object[] args, string language)
        {
            if (string.IsNullOrEmpty(template) || args == null || args.Length == 0) return template ?? "";
            var provider = NumbersFor(language);
            var sb = new StringBuilder(template.Length + 16);
            int i = 0;
            while (i < template.Length)
            {
                char c = template[i];
                if (c == '{' && TryPlaceholder(template, i, out int index, out string fmt, out int end) && index < args.Length)
                {
                    var a = args[index];
                    if (a is IFormattable f) sb.Append(f.ToString(fmt, provider));
                    else if (a != null) sb.Append(a);
                    i = end + 1;
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        static bool TryPlaceholder(string s, int open, out int index, out string fmt, out int close)
        {
            index = 0; fmt = null; close = -1;
            int i = open + 1, digits = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') { index = index * 10 + (s[i] - '0'); i++; digits++; }
            if (digits == 0 || i >= s.Length) return false;
            if (s[i] == ':')
            {
                int start = ++i;
                while (i < s.Length && s[i] != '}' && s[i] != '{') i++;
                if (i >= s.Length || s[i] != '}') return false;
                fmt = s.Substring(start, i - start);
            }
            if (s[i] != '}') return false;
            close = i;
            return true;
        }

        /// <summary>Turkish maps i → İ and ı → I before upper-casing; never the invariant culture's i → I.</summary>
        public static string Upper(string text, string language)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            if (language == LocTable.Turkish) text = text.Replace('i', 'İ').Replace('ı', 'I');
            return text.ToUpperInvariant();
        }

        /// <summary>Lower case with the Turkish pair the other way round (I → ı, İ → i).</summary>
        public static string Lower(string text, string language)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            if (language == LocTable.Turkish) text = text.Replace('I', 'ı').Replace('İ', 'i');
            return text.ToLowerInvariant();
        }

        /// <summary>A 0..1 fraction as "%42" (Turkish) or "42%" (English).</summary>
        public static string Percent(float fraction, string language)
        {
            int p = (int)MathF.Round(fraction * 100f);
            return language == LocTable.Turkish ? "%" + p.ToString(CultureInfo.InvariantCulture) : p.ToString(CultureInfo.InvariantCulture) + "%";
        }

        public static string Normalize(string language) => language == LocTable.English ? LocTable.English : LocTable.Turkish;
    }
}
