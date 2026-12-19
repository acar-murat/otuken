using System;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Otuken.Online
{
    /// <summary>
    /// Backend address and client key. Never committed (SPEC 1.5.1, 13.1.3): CI writes the JSON from repository
    /// secrets into a git-ignored Resources file before the build. A missing or unusable config means offline.
    /// </summary>
    public sealed class BackendConfig
    {
        public string Url = "";              // https://<project>.supabase.co, no trailing slash
        public string PublishableKey = "";   // client key only: sb_publishable_... or a legacy anon JWT
        public string ConfirmRedirect = "";  // optional page the confirmation mail links to
        public bool StatsUpload;             // send match results to the backend (off: device-only stats)

        public bool IsValid => IsUsableUrl(Url) && IsClientKey(PublishableKey);

        /// <summary>Parses the generated config; returns null when it is missing, broken or not a client key.</summary>
        public static BackendConfig Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            JObject o;
            try { o = JObject.Parse(json); }
            catch (Exception) { return null; }
            var c = new BackendConfig
            {
                Url = ((string)o["url"] ?? "").Trim().TrimEnd('/'),
                PublishableKey = ((string)o["publishable_key"] ?? "").Trim(),
                ConfirmRedirect = ((string)o["confirm_redirect"] ?? "").Trim(),
                StatsUpload = o["stats_upload"]?.Type == JTokenType.Boolean && (bool)o["stats_upload"],
            };
            return c.IsValid ? c : null;
        }

        static bool IsUsableUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return false;
            if (u.Scheme == Uri.UriSchemeHttps) return true;
            // Plain http only for a local development stack on this machine.
            return u.Scheme == Uri.UriSchemeHttp && (u.Host == "127.0.0.1" || u.Host == "localhost");
        }

        /// <summary>
        /// Allow-list of keys made for clients. Anything else (including privileged keys) is refused, so a wrong
        /// secret in CI turns the build offline instead of shipping a key that bypasses row-level security.
        /// </summary>
        public static bool IsClientKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > 4096) return false;
            if (key.StartsWith("sb_publishable_", StringComparison.Ordinal)) return key.Length > 20;
            return JwtRole(key) == "anon";
        }

        /// <summary>The "role" claim of an unverified JWT, or null.</summary>
        public static string JwtRole(string jwt)
        {
            var parts = jwt.Split('.');
            if (parts.Length != 3) return null;
            try
            {
                var payload = JObject.Parse(Encoding.UTF8.GetString(Base64Url.Decode(parts[1])));
                return (string)payload["role"];
            }
            catch (Exception) { return null; }
        }
    }

    public static class Base64Url
    {
        public static byte[] Decode(string s)
        {
            s = s.Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2: s += "=="; break;
                case 3: s += "="; break;
            }
            return Convert.FromBase64String(s);
        }

        public static string Encode(byte[] b) =>
            Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
