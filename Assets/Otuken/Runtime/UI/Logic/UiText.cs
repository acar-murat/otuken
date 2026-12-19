using System.Globalization;
using System.Text;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// String lookup for every screen. Uses <see cref="ILocalizer"/> from <see cref="Services"/> when Loc is
    /// registered; otherwise the key itself comes back (SPEC 10.1 lookup ends at the key), with arguments appended
    /// so nothing is lost while Loc is missing.
    /// </summary>
    public static class UiText
    {
        static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public static ILocalizer Localizer => Services.TryGet<ILocalizer>(out var l) ? l : null;

        public static string Language => Localizer?.Language ?? "tr";

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            var l = Localizer;
            return l != null ? l.T(key) : key;
        }

        public static string T(string key, params object[] args)
        {
            if (string.IsNullOrEmpty(key)) return "";
            var l = Localizer;
            return l != null ? l.T(key, args) : Fallback(key, args);
        }

        /// <summary>Key passthrough with the arguments appended: "feed.takedown Kaya".</summary>
        public static string Fallback(string key, object[] args)
        {
            if (args == null || args.Length == 0) return key;
            var sb = new StringBuilder(key);
            foreach (var a in args) sb.Append(' ').Append(System.Convert.ToString(a, CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>Upper case with Turkish rules when the language is Turkish (i → İ, ı → I), never invariant (10.6).</summary>
        public static string Upper(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var l = Localizer;
            if (l != null) return l.Upper(text);
            return UpperFor(text, "tr");
        }

        public static string UpperFor(string text, string language) =>
            language == "en" ? text.ToUpper(CultureInfo.GetCultureInfo("en-US")) : text.ToUpper(Tr);

        /// <summary>"%42" in Turkish, "42%" in English (10.7).</summary>
        public static string Percent(float fraction01)
        {
            var l = Localizer;
            return l != null ? l.Percent(fraction01) : PercentFor(fraction01, "tr");
        }

        public static string PercentFor(float fraction01, string language)
        {
            int p = (int)System.MathF.Round(fraction01 * 100f);
            return language == "en" ? p + "%" : "%" + p;
        }
    }
}
