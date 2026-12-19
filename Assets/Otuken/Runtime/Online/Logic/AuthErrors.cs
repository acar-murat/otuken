using System;
using Newtonsoft.Json.Linq;

namespace Otuken.Online
{
    /// <summary>
    /// Turns backend answers into short error codes (SPEC 13.2.6, 13.3.2). UI shows Loc key "account.error.&lt;code&gt;".
    /// </summary>
    public static class AuthErrors
    {
        public const string None = "";
        public const string Offline = "offline";               // backend not configured
        public const string Network = "network";               // no answer
        public const string Server = "server";                 // 5xx
        public const string InvalidCredentials = "invalid_credentials";
        public const string EmailNotConfirmed = "email_not_confirmed";
        public const string WeakPassword = "weak_password";
        public const string UserExists = "user_already_exists";
        public const string OtpExpired = "otp_expired";
        public const string RateLimit = "rate_limit";
        public const string SessionExpired = "session_expired";
        public const string NotSignedIn = "not_signed_in";
        public const string NameTaken = "name_taken";
        public const string NameRule = "name_rule";
        public const string NameTooSoon = "name_once_a_week";
        public const string Unknown = "unknown";

        public static string LocKey(string code) => string.IsNullOrEmpty(code) ? "" : "account.error." + code;

        /// <summary>Maps a GoTrue error (new {error_code, msg} or legacy {error, error_description}).</summary>
        public static string FromAuth(HttpResponse r)
        {
            if (r.NoAnswer) return Network;
            if (r.ServerError) return Server;
            if (r.Status == 429) return RateLimit;
            string code = null, text = null;
            try
            {
                var o = JObject.Parse(r.Body);
                code = (string)o["error_code"] ?? (string)o["error"];
                text = (string)o["msg"] ?? (string)o["error_description"] ?? (string)o["message"];
            }
            catch (Exception) { }
            switch (code)
            {
                case "invalid_credentials": return InvalidCredentials;
                case "email_not_confirmed": return EmailNotConfirmed;
                case "weak_password": return WeakPassword;
                case "user_already_exists":
                case "email_exists": return UserExists;
                case "otp_expired": return OtpExpired;
                case "over_request_rate_limit":
                case "over_email_send_rate_limit":
                case "over_sms_send_rate_limit": return RateLimit;
                case "refresh_token_not_found":
                case "refresh_token_already_used":
                case "session_not_found":
                case "session_expired": return SessionExpired;
            }
            // Older servers only send prose.
            var t = (text ?? "").ToLowerInvariant();
            if (t.Contains("invalid login credentials")) return InvalidCredentials;
            if (t.Contains("email not confirmed")) return EmailNotConfirmed;
            if (t.Contains("already registered")) return UserExists;
            if (t.Contains("password should be")) return WeakPassword;
            if (t.Contains("rate limit")) return RateLimit;
            return Unknown;
        }

        /// <summary>Maps a PostgREST profile update error ({code, message}).</summary>
        public static string FromProfile(HttpResponse r)
        {
            if (r.NoAnswer) return Network;
            if (r.ServerError) return Server;
            string code = null, text = null;
            try
            {
                var o = JObject.Parse(r.Body);
                code = (string)o["code"];
                text = (string)o["message"];
            }
            catch (Exception) { }
            if (code == "23505") return NameTaken;          // unique violation
            if (code == "23514") return NameRule;           // check constraint (length, charset, avatar range)
            var t = (text ?? "").ToLowerInvariant();
            if (code == "P0001" && (t.Contains("week") || t.Contains("7 day"))) return NameTooSoon;   // guard_role()
            if (r.Status == 401) return SessionExpired;
            return Unknown;
        }
    }
}
