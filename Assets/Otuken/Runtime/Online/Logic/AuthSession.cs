using System;
using Newtonsoft.Json.Linq;

namespace Otuken.Online
{
    /// <summary>
    /// A signed-in session. The access token lives in memory only; the refresh token and user id are persisted
    /// through <see cref="ISecretStore"/> (SPEC 13.2.5). ToString never prints tokens.
    /// </summary>
    public sealed class AuthSession
    {
        /// <summary>Refresh this many seconds before the access token runs out (SPEC 19.7.5).</summary>
        public const double RefreshMargin = 60;

        public string UserId = "";
        public string AccessToken = "";      // empty after a restore until the first refresh
        public string RefreshToken = "";
        public double ExpiresAt;             // unix seconds; 0 = unknown/none

        public bool HasAccessToken => !string.IsNullOrEmpty(AccessToken);

        public bool NeedsRefresh(double now) => !HasAccessToken || now >= ExpiresAt - RefreshMargin;

        /// <summary>
        /// Reads a GoTrue token response ({access_token, refresh_token, expires_in, expires_at, user:{id}}).
        /// Returns null when it carries no session (e.g. sign-up waiting for e-mail confirmation).
        /// </summary>
        public static AuthSession FromTokenResponse(string json, double now)
        {
            JObject o;
            try { o = JObject.Parse(json); }
            catch (Exception) { return null; }
            var access = (string)o["access_token"];
            var refresh = (string)o["refresh_token"];
            var uid = (string)o["user"]?["id"];
            if (string.IsNullOrEmpty(access) || string.IsNullOrEmpty(refresh) || string.IsNullOrEmpty(uid)) return null;
            double expiresAt = 0;
            if (o["expires_at"] != null && o["expires_at"].Type == JTokenType.Integer) expiresAt = (long)o["expires_at"];
            // Trust the relative lifetime first: the device clock may disagree with the server's.
            if (o["expires_in"] != null && (o["expires_in"].Type == JTokenType.Integer || o["expires_in"].Type == JTokenType.Float))
                expiresAt = now + (double)o["expires_in"];
            if (expiresAt <= 0) expiresAt = now + 3600;
            return new AuthSession { UserId = uid, AccessToken = access, RefreshToken = refresh, ExpiresAt = expiresAt };
        }

        public override string ToString() => "AuthSession(user set: " + (UserId.Length > 0) + ")";
    }

    /// <summary>What is kept on disk between runs. Role is never stored: it always comes from the server (19.7.14).</summary>
    public sealed class StoredAccount
    {
        public string UserId = "";
        public string RefreshToken = "";
        public string DisplayName = "";
        public int Avatar;

        public string ToJson() => new JObject
        {
            ["v"] = 1, ["uid"] = UserId, ["rt"] = RefreshToken, ["name"] = DisplayName, ["avatar"] = Avatar,
        }.ToString(Newtonsoft.Json.Formatting.None);

        public static StoredAccount FromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var o = JObject.Parse(json);
                var a = new StoredAccount
                {
                    UserId = (string)o["uid"] ?? "",
                    RefreshToken = (string)o["rt"] ?? "",
                    DisplayName = (string)o["name"] ?? "",
                    Avatar = (int?)o["avatar"] ?? 0,
                };
                return a.UserId.Length > 0 && a.RefreshToken.Length > 0 ? a : null;
            }
            catch (Exception) { return null; }
        }
    }
}
