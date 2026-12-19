using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Otuken.Core;

namespace Otuken.Online
{
    /// <summary>
    /// Builds the GoTrue / PostgREST / Edge Function requests (SPEC 13.1.5, 13.2.4, 13.3). Pure: no I/O.
    /// Tokens only ever go into headers or bodies, never into URLs, so a logged URL can't leak them.
    /// </summary>
    public sealed class SupabaseApi
    {
        /// <summary>Edge Function that deletes the calling auth user (SPEC 13.3.6). Profile rows cascade.</summary>
        public const string DeleteAccountFunction = "delete-account";
        /// <summary>Table for optional match uploads (user_id defaults to auth.uid(), insert-own RLS).</summary>
        public const string MatchTable = "match_results";
        public const int FeedbackTextLimit = 4000;
        public const int FeedbackLogLimit = 16000;

        readonly BackendConfig _config;

        public SupabaseApi(BackendConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        HttpRequest Make(string method, string path, string accessToken, JToken body)
        {
            var r = new HttpRequest { Method = method, Url = _config.Url + path };
            r.Headers["apikey"] = _config.PublishableKey;
            r.Headers["Content-Type"] = "application/json";
            r.Headers["Accept"] = "application/json";
            if (!string.IsNullOrEmpty(accessToken)) r.Headers["Authorization"] = "Bearer " + accessToken;
            if (body != null) r.Body = body.ToString(Formatting.None);
            return r;
        }

        static HttpRequest Minimal(HttpRequest r)
        {
            r.Headers["Prefer"] = "return=minimal";
            return r;
        }

        // ---- GoTrue ---------------------------------------------------------------------------------------

        public HttpRequest SignUp(string email, string password)
        {
            var path = "/auth/v1/signup";
            if (!string.IsNullOrEmpty(_config.ConfirmRedirect)) path += "?redirect_to=" + Uri.EscapeDataString(_config.ConfirmRedirect);
            return Make("POST", path, null, new JObject { ["email"] = email, ["password"] = password });
        }

        public HttpRequest SignInWithPassword(string email, string password) =>
            Make("POST", "/auth/v1/token?grant_type=password", null, new JObject { ["email"] = email, ["password"] = password });

        public HttpRequest Refresh(string refreshToken) =>
            Make("POST", "/auth/v1/token?grant_type=refresh_token", null, new JObject { ["refresh_token"] = refreshToken });

        /// <summary>Revokes this device's refresh token ("local" scope keeps other devices signed in).</summary>
        public HttpRequest SignOut(string accessToken) => Make("POST", "/auth/v1/logout?scope=local", accessToken, null);

        public HttpRequest Resend(string email) =>
            Make("POST", "/auth/v1/resend", null, new JObject { ["type"] = "signup", ["email"] = email });

        public HttpRequest Recover(string email) =>
            Make("POST", "/auth/v1/recover", null, new JObject { ["email"] = email });

        public HttpRequest DeleteAccount(string accessToken) =>
            Make("POST", "/functions/v1/" + DeleteAccountFunction, accessToken, new JObject());

        // ---- PostgREST ------------------------------------------------------------------------------------

        public HttpRequest GetProfile(string accessToken, string userId) =>
            Make("GET", "/rest/v1/profiles?id=eq." + Uri.EscapeDataString(userId) + "&select=username,avatar,role", accessToken, null);

        public HttpRequest UpdateProfile(string accessToken, string userId, string username, int avatar) =>
            Minimal(Make("PATCH", "/rest/v1/profiles?id=eq." + Uri.EscapeDataString(userId), accessToken,
                new JObject { ["username"] = username, ["avatar"] = avatar }));

        /// <summary>Feedback insert (SPEC 13.3.5/13.3.7). Anonymous inserts are allowed; signed in, user_id is set server-side.</summary>
        public HttpRequest Feedback(string accessToken, string kind, int rating, string text, JObject info) =>
            Minimal(Make("POST", "/rest/v1/feedback", accessToken, new JObject
            {
                ["kind"] = kind,
                ["rating"] = Math.Max(0, Math.Min(5, rating)),
                ["text"] = Clip(text, FeedbackTextLimit),
                ["info"] = info ?? new JObject(),
            }));

        /// <summary>Bulk insert of queued match results (PostgREST accepts a JSON array).</summary>
        public HttpRequest UploadMatches(string accessToken, JArray rows) =>
            Minimal(Make("POST", "/rest/v1/" + MatchTable, accessToken, rows));

        public static JObject MatchRow(MatchSummary s) => new JObject
        {
            ["map"] = s.MapKey ?? "",
            ["mode"] = CareerStats.ModeKey(s.Mode),
            ["hero"] = s.HeroKey ?? "",
            ["result"] = CareerStats.ResultKey(s),
            ["kills"] = s.Kills,
            ["deaths"] = s.Deaths,
            ["assists"] = s.Assists,
            ["best_streak"] = s.BestStreak,
            ["dealt"] = Math.Round(s.Dealt, 1),
            ["healed"] = Math.Round(s.Healed, 1),
            ["seconds"] = Math.Round(s.Seconds, 1),
        };

        public static string Clip(string s, int max)
        {
            s ??= "";
            return s.Length <= max ? s : s.Substring(0, max);
        }

        /// <summary>Profile from a PostgREST array answer, or null when there is no row.</summary>
        public static Profile ParseProfile(string json)
        {
            try
            {
                var a = JArray.Parse(json);
                if (a.Count == 0 || !(a[0] is JObject o)) return null;
                return new Profile
                {
                    Username = o["username"]?.Type == JTokenType.String ? (string)o["username"] : null,
                    Avatar = o["avatar"]?.Type == JTokenType.Integer ? (int)o["avatar"] : 0,
                    Role = o["role"]?.Type == JTokenType.String ? (string)o["role"] : "player",
                };
            }
            catch (Exception) { return null; }
        }
    }

    public sealed class Profile
    {
        public string Username;   // null = new player, send to the sign-up page (SPEC 13.3.1)
        public int Avatar;
        public string Role = "player";
    }
}
