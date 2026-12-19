using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Otuken.Online.Tests
{
    /// <summary>Fake HTTP seam: records every request and answers from a handler. Never touches the network.</summary>
    sealed class FakeHttp : IHttpTransport
    {
        public readonly List<HttpRequest> Sent = new List<HttpRequest>();
        public Func<HttpRequest, HttpResponse> Handler = _ => HttpResponse.Offline();

        public Task<HttpResponse> SendAsync(HttpRequest request)
        {
            Sent.Add(request);
            return Task.FromResult(Handler(request));
        }

        public HttpRequest Last => Sent.Count > 0 ? Sent[Sent.Count - 1] : null;

        public int Count(string pathPart)
        {
            int n = 0;
            foreach (var r in Sent) if (r.Url.Contains(pathPart)) n++;
            return n;
        }
    }

    static class Kit
    {
        public const string Url = "https://example.invalid";
        public const string Key = "sb_publishable_test_0123456789abcdef";

        public static BackendConfig Config(bool statsUpload = false) =>
            BackendConfig.Parse(new JObject { ["url"] = Url, ["publishable_key"] = Key, ["stats_upload"] = statsUpload }.ToString());

        public static string Token(string access, string refresh, double expiresIn = 3600, string uid = "user-1") =>
            new JObject
            {
                ["access_token"] = access, ["token_type"] = "bearer", ["expires_in"] = expiresIn,
                ["refresh_token"] = refresh, ["user"] = new JObject { ["id"] = uid },
            }.ToString();

        public static string ProfileRow(string username, int avatar = 3, string role = "player") =>
            new JArray(new JObject { ["username"] = username, ["avatar"] = avatar, ["role"] = role }).ToString();

        /// <summary>An unsigned JWT with the given role claim, built at run time so no token sits in the repo.</summary>
        public static string Jwt(string role)
        {
            string Part(JObject o) => Base64Url.Encode(Encoding.UTF8.GetBytes(o.ToString()));
            return Part(new JObject { ["alg"] = "HS256", ["typ"] = "JWT" }) + "." + Part(new JObject { ["role"] = role, ["iss"] = "test" }) + ".sig";
        }

        public static HttpResponse Json(int status, string body) => new HttpResponse(status, body);
    }

    /// <summary>A backend stand-in that answers the endpoints the client uses, with rotating tokens.</summary>
    sealed class FakeBackend
    {
        public readonly FakeHttp Http = new FakeHttp();
        public int TokenSerial;
        public string Username;             // null = profile has no name yet
        public string Role = "player";
        public bool Online = true;
        public bool ConfirmRequired;
        public bool RefreshRefused;
        public int RejectNextAccessWith401; // the next N authed REST calls answer 401 once
        public string ValidAccess = "";
        public double ExpiresIn = 3600;
        public int ProfilePatchStatus = 204;
        public string ProfilePatchBody = "";
        public int UploadStatus = 201;

        public FakeBackend()
        {
            Http.Handler = Handle;
        }

        string NewToken()
        {
            TokenSerial++;
            ValidAccess = "access-" + TokenSerial;
            return Kit.Token(ValidAccess, "refresh-" + TokenSerial, ExpiresIn);
        }

        HttpResponse Handle(HttpRequest r)
        {
            if (!Online) return HttpResponse.Offline();
            var u = r.Url;
            if (u.Contains("/auth/v1/signup"))
                return ConfirmRequired ? Kit.Json(200, "{\"id\":\"user-1\"}") : Kit.Json(200, NewToken());
            if (u.Contains("grant_type=password"))
            {
                var pw = (string)JObject.Parse(r.Body)["password"];
                if (pw != "right-password") return Kit.Json(400, "{\"code\":400,\"error_code\":\"invalid_credentials\",\"msg\":\"Invalid login credentials\"}");
                if (ConfirmRequired) return Kit.Json(400, "{\"code\":400,\"error_code\":\"email_not_confirmed\",\"msg\":\"Email not confirmed\"}");
                return Kit.Json(200, NewToken());
            }
            if (u.Contains("grant_type=refresh_token"))
            {
                if (RefreshRefused) return Kit.Json(400, "{\"code\":400,\"error_code\":\"refresh_token_not_found\",\"msg\":\"Invalid Refresh Token\"}");
                var rt = (string)JObject.Parse(r.Body)["refresh_token"];
                if (rt != "refresh-" + TokenSerial) return Kit.Json(400, "{\"error_code\":\"refresh_token_already_used\"}");
                return Kit.Json(200, NewToken());
            }
            // Everything below needs a valid bearer token.
            var auth = r.Header("Authorization");
            if (RejectNextAccessWith401 > 0 && (u.Contains("/rest/") || u.Contains("/functions/")))
            {
                RejectNextAccessWith401--;
                return Kit.Json(401, "{\"code\":\"PGRST301\",\"message\":\"JWT expired\"}");
            }
            if (u.Contains("/rest/v1/feedback")) return Kit.Json(201, "");
            if (auth != "Bearer " + ValidAccess) return Kit.Json(401, "{\"message\":\"JWT expired\"}");
            if (u.Contains("/auth/v1/logout")) return Kit.Json(204, "");
            if (u.Contains("/functions/v1/delete-account")) return Kit.Json(200, "{\"ok\":true}");
            if (u.Contains("/rest/v1/profiles") && r.Method == "GET") return Kit.Json(200, Kit.ProfileRow(Username, 3, Role));
            if (u.Contains("/rest/v1/profiles") && r.Method == "PATCH")
            {
                if (ProfilePatchStatus < 300) Username = (string)JObject.Parse(r.Body)["username"];
                return Kit.Json(ProfilePatchStatus, ProfilePatchBody);
            }
            if (u.Contains("/rest/v1/match_results")) return Kit.Json(UploadStatus, "");
            return Kit.Json(404, "{}");
        }
    }
}
