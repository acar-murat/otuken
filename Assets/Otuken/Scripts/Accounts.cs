using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace Otuken
{
    /// <summary>
    /// Reads Resources/backend.txt (exported from backend.cfg) for Supabase URL and publishable/anon key.
    /// Falls back cleanly to offline mode and GitHub issue URLs if missing.
    /// </summary>
    public static class Backend
    {
        public const string Repo = "https://github.com/acar-murat/otuken";
        static bool loaded;
        public static string Url { get; private set; } = "";
        public static string AnonKey { get; private set; } = "";

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            var ta = Resources.Load<TextAsset>("backend");
            if (ta == null) return;
            foreach (var raw in ta.text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("url=", StringComparison.OrdinalIgnoreCase))
                    Url = StripQuotes(line.Substring(4)).TrimEnd('/');
                else if (line.StartsWith("anon_key=", StringComparison.OrdinalIgnoreCase))
                    AnonKey = StripQuotes(line.Substring(9));
            }
        }

        static string StripQuotes(string s)
        {
            s = s.Trim();
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
                return s.Substring(1, s.Length - 2);
            return s;
        }

        public static bool Configured
        {
            get { EnsureLoaded(); return !string.IsNullOrEmpty(Url) && !string.IsNullOrEmpty(AnonKey); }
        }

        public static string Rest(string table) { EnsureLoaded(); return Url + "/rest/v1/" + table; }

        public static void ApplyHeaders(UnityWebRequest req, string accessToken = "")
        {
            EnsureLoaded();
            req.SetRequestHeader("apikey", AnonKey);
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Prefer", "return=minimal");
            if (!string.IsNullOrEmpty(accessToken))
                req.SetRequestHeader("Authorization", "Bearer " + accessToken);
        }

        public static string FeedbackIssueUrl(string kind, int rating, string text, string info)
        {
            string first = !string.IsNullOrEmpty(text) ? text.Split('\n')[0] : ("rating " + rating);
            if (first.Length > 60) first = first.Substring(0, 60);
            string title = $"[{kind}] {first}";
            string body = $"{text}\n\nRating: {rating}/5\n\n---\n{info}";
            if (body.Length > 1800) body = body.Substring(0, 1800);
            return $"{Repo}/issues/new?title={UnityWebRequest.EscapeURL(title)}&body={UnityWebRequest.EscapeURL(body)}";
        }
    }

    /// <summary>
    /// Supabase Auth (Google/Apple OAuth PKCE with PC loopback or mobile auth-relay Edge Function,
    /// plus Email/Password sign-up, confirmation link/code, and password reset) and player profiles/roles.
    /// Ported from scripts/accounts.gd (including commit b557cbd and a738e7e).
    /// </summary>
    public sealed class Accounts : MonoBehaviour
    {
        public const int LoopbackPort = 53682;
        const string ConfirmedPage = "https://github.com/acar-murat/otuken/blob/godot/docs/EMAIL_CONFIRMED.md";
        static readonly string[] Roles = { "player", "developer", "maintainer", "admin" };
        static readonly Regex NameRegex = new Regex(@"^[A-Za-z0-9_ÇĞİÖŞÜçğıöşü]{3,20}$");

        public static Accounts Inst { get; private set; }

        public string Access = "", Refresh = "", UserId = "", Email = "", Username = "", Role = "player";
        public int Avatar;
        public string Status = "", Notice = "", Provider = "", PendingEmail = "";
        public bool Busy, NewPlayer, ProfileReady;
        public Action OnChanged;

        TcpListener loopback;
        string verifier = "", relayNonce = "", pendingPw = "", newPwAfterVerify = "";
        float waitUntil, relayNext;
        bool relayBusy;

        static string SavePath => Path.Combine(Application.persistentDataPath, "account.json");

        public static bool SignedIn => Inst != null && !string.IsNullOrEmpty(Inst.Access);

        public static bool HasRole(string atLeast)
        {
            if (Environment.GetEnvironmentVariable("OTUKEN_ADMIN") == "1") return true;
            if (Inst == null || string.IsNullOrEmpty(Inst.Access)) return false;
            int myIdx = Array.IndexOf(Roles, Inst.Role);
            int reqIdx = Array.IndexOf(Roles, atLeast);
            return myIdx >= 0 && reqIdx >= 0 && myIdx >= reqIdx;
        }

        public static bool ValidName(string s) => !string.IsNullOrEmpty(s) && NameRegex.IsMatch(s);

        void Awake()
        {
            Inst = this;
            LoadSaved();
            if (!string.IsNullOrEmpty(Refresh) && Backend.Configured)
            {
                Busy = true;
                StartCoroutine(TokenGrant("refresh_token", new Dictionary<string, object> { ["refresh_token"] = Refresh }));
            }
        }

        void OnDestroy() => StopLoopback();

        void LoadSaved()
        {
            try
            {
                if (!File.Exists(SavePath)) return;
                var d = MiniJson.Parse(File.ReadAllText(SavePath)) as Dictionary<string, object>;
                if (d == null) return;
                if (d.TryGetValue("refresh", out var r) && r != null) Refresh = r.ToString();
                if (d.TryGetValue("username", out var u) && u != null) Username = u.ToString();
                if (d.TryGetValue("avatar", out var a) && a != null) Avatar = Convert.ToInt32(a);
            }
            catch { }
        }

        void SaveLocal()
        {
            try
            {
                File.WriteAllText(SavePath, MiniJson.Stringify(new Dictionary<string, object>
                {
                    ["refresh"] = Refresh, ["username"] = Username, ["avatar"] = Avatar
                }));
            }
            catch { }
        }

        public void SignInOAuth(string provider)
        {
            if (!Backend.Configured)
            {
                Status = Loc.T("acc_no_backend");
                OnChanged?.Invoke();
                return;
            }
            Provider = provider;
            verifier = RandomVerifier(64);
            string challenge = Base64UrlSha256(verifier);
            StopLoopback();
            waitUntil = Time.unscaledTime + 300f;

            // Phones (or OTUKEN_RELAY=1): use auth-relay Edge Function + rpc/take_code polling (commit b557cbd)
            if (Application.isMobilePlatform || Environment.GetEnvironmentVariable("OTUKEN_RELAY") == "1")
            {
                relayNonce = RandomVerifier(32).Replace(".", "a").Replace("~", "b");
                relayNext = 0f;
                string rd = $"{Backend.Url}/functions/v1/auth-relay?n={relayNonce}";
                OpenAuthorize(provider, rd, challenge);
                return;
            }

            try
            {
                loopback = new TcpListener(IPAddress.Loopback, LoopbackPort);
                loopback.Start();
            }
            catch
            {
                loopback = null;
                Status = Loc.T("acc_failed");
                OnChanged?.Invoke();
                return;
            }
            OpenAuthorize(provider, $"http://127.0.0.1:{LoopbackPort}/cb", challenge);
        }

        void OpenAuthorize(string provider, string redirect, string challenge)
        {
            string url = $"{Backend.Url}/auth/v1/authorize?provider={provider}&redirect_to={UnityWebRequest.EscapeURL(redirect)}&code_challenge={challenge}&code_challenge_method=s256";
            if (Environment.GetEnvironmentVariable("OTUKEN_NO_BROWSER") == "1")
                Debug.Log("[OTUKEN] authorize " + url);
            else
                Application.OpenURL(url);
            Status = Loc.T("acc_browser");
            OnChanged?.Invoke();
        }

        public void Cancel()
        {
            relayNonce = "";
            StopLoopback();
            Status = "";
            Provider = "";
            OnChanged?.Invoke();
        }

        void StopLoopback()
        {
            if (loopback != null)
            {
                try { loopback.Stop(); } catch { }
                loopback = null;
            }
        }

        public void SignOut()
        {
            PendingEmail = ""; pendingPw = ""; Notice = ""; Status = "";
            NewPlayer = false; ProfileReady = false;
            Access = ""; Refresh = ""; UserId = ""; Email = ""; Role = "player";
            SaveLocal();
            OnChanged?.Invoke();
        }

        void Update()
        {
            if (!string.IsNullOrEmpty(relayNonce))
                PollRelay();

            if (loopback == null) return;
            if (Time.unscaledTime > waitUntil) { Cancel(); return; }
            if (!loopback.Pending()) return;

            try
            {
                using (var client = loopback.AcceptTcpClient())
                using (var stream = client.GetStream())
                {
                    client.ReceiveTimeout = 1500;
                    var buf = new byte[4096];
                    int n = stream.Read(buf, 0, buf.Length);
                    string req = n > 0 ? Encoding.UTF8.GetString(buf, 0, n) : "";
                    string firstLine = req.Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
                    string code = QueryParam(firstLine, "code");
                    string err = QueryParam(firstLine, "error_description");
                    if (string.IsNullOrEmpty(err)) err = QueryParam(firstLine, "error");

                    string msg = !string.IsNullOrEmpty(code) ? Loc.T("acc_back_to_game") : Loc.T("acc_failed");
                    string html = $"<html><head><meta name='viewport' content='width=device-width'></head><body style='font-family:sans-serif;background:#0b181a;color:#f0e6d1;text-align:center;padding-top:20vh'><h1 style='letter-spacing:.2em'>ÖTÜKEN</h1><p>{msg}</p></body></html>";
                    byte[] body = Encoding.UTF8.GetBytes(html);
                    byte[] hdr = Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                    stream.Write(hdr, 0, hdr.Length);
                    stream.Write(body, 0, body.Length);

                    if (string.IsNullOrEmpty(code) && string.IsNullOrEmpty(err)) return;
                    StopLoopback();
                    if (string.IsNullOrEmpty(code))
                    {
                        Status = Loc.T("acc_failed") + (!string.IsNullOrEmpty(err) ? $" ({err})" : "");
                        OnChanged?.Invoke();
                        return;
                    }
                    Busy = true; Status = ""; OnChanged?.Invoke();
                    StartCoroutine(TokenGrant("pkce", new Dictionary<string, object> { ["auth_code"] = code, ["code_verifier"] = verifier }));
                }
            }
            catch { }
        }

        void PollRelay()
        {
            if (Time.unscaledTime > waitUntil) { Cancel(); return; }
            if (relayBusy || Time.unscaledTime < relayNext) return;
            relayNext = Time.unscaledTime + 1.5f;
            StartCoroutine(PollRelayRoutine(relayNonce));
        }

        IEnumerator PollRelayRoutine(string nonce)
        {
            relayBusy = true;
            byte[] payload = Encoding.UTF8.GetBytes(MiniJson.Stringify(new Dictionary<string, object> { ["n"] = nonce }));
            using (var req = new UnityWebRequest(Backend.Url + "/rest/v1/rpc/take_code", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("apikey", Backend.AnonKey);
                req.SetRequestHeader("Content-Type", "application/json");
                yield return req.SendWebRequest();
                relayBusy = false;
                if (string.IsNullOrEmpty(relayNonce) || req.responseCode != 200) yield break;
                var parsed = MiniJson.Parse(req.downloadHandler.text);
                if (parsed is string got && !string.IsNullOrEmpty(got))
                {
                    relayNonce = "";
                    StartCoroutine(TokenGrant("pkce", new Dictionary<string, object> { ["auth_code"] = got, ["code_verifier"] = verifier }));
                }
            }
        }

        static string QueryParam(string requestLine, string key)
        {
            var parts = requestLine.Split(' ');
            if (parts.Length < 2) return "";
            string q = parts[1];
            int idx = q.IndexOf('?');
            if (idx < 0) return "";
            foreach (var kv in q.Substring(idx + 1).Split('&'))
                if (kv.StartsWith(key + "=", StringComparison.Ordinal))
                    return UnityWebRequest.UnEscapeURL(kv.Substring(key.Length + 1));
            return "";
        }

        public void EmailSignUp(string em, string pw)
        {
            em = (em ?? "").Trim().ToLowerInvariant();
            StartCoroutine(AuthRequest("/signup?redirect_to=" + UnityWebRequest.EscapeURL(ConfirmedPage),
                new Dictionary<string, object> { ["email"] = em, ["password"] = pw },
                (code, d) =>
                {
                    if (code == 200) { PendingEmail = em; pendingPw = pw; Notice = Loc.Tf("em_sent", em); }
                    else SetEmailError(code, d);
                }));
        }

        public void EmailSignIn(string em, string pw)
        {
            em = (em ?? "").Trim().ToLowerInvariant();
            PendingEmail = em; pendingPw = pw;
            StartCoroutine(TokenGrant("password", new Dictionary<string, object> { ["email"] = em, ["password"] = pw }));
        }

        public void ConfirmedSignIn() => EmailSignIn(PendingEmail, pendingPw);

        public void EmailVerify(string code, string kind = "email", string newPw = "")
        {
            newPwAfterVerify = kind == "recovery" ? newPw : "";
            StartCoroutine(AuthRequest("/verify",
                new Dictionary<string, object> { ["type"] = kind, ["email"] = PendingEmail, ["token"] = (code ?? "").Trim() },
                (c, d) => { newPwAfterVerify = ""; SetEmailError(c, d); }));
        }

        public void EmailResend()
        {
            StartCoroutine(AuthRequest("/resend",
                new Dictionary<string, object> { ["type"] = "signup", ["email"] = PendingEmail },
                (c, d) => { if (c == 200) Notice = Loc.Tf("em_sent", PendingEmail); else SetEmailError(c, d); }));
        }

        public void EmailForgot(string em)
        {
            em = (em ?? "").Trim().ToLowerInvariant();
            StartCoroutine(AuthRequest("/recover?redirect_to=" + UnityWebRequest.EscapeURL(ConfirmedPage),
                new Dictionary<string, object> { ["email"] = em },
                (c, d) => { if (c == 200) { PendingEmail = em; Notice = Loc.Tf("em_reset_sent", em); } else SetEmailError(c, d); }));
        }

        IEnumerator TokenGrant(string grant, Dictionary<string, object> body)
        {
            yield return AuthRequest("/token?grant_type=" + grant, body, (code, d) =>
            {
                Status = grant == "pkce" ? Loc.T("acc_failed") : "";
                if (grant == "refresh_token" && code >= 400 && code < 500) { Refresh = ""; SaveLocal(); }
                else if (grant == "refresh_token" && code == 0) Status = Loc.T("acc_offline_now");
                else if (grant == "password") SetEmailError(code, d);
            });
        }

        IEnumerator AuthRequest(string path, Dictionary<string, object> body, Action<long, Dictionary<string, object>> onFail)
        {
            Busy = true; Status = ""; Notice = ""; OnChanged?.Invoke();
            byte[] payload = Encoding.UTF8.GetBytes(MiniJson.Stringify(body));
            using (var req = new UnityWebRequest(Backend.Url + "/auth/v1" + path, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                Backend.ApplyHeaders(req);
                yield return req.SendWebRequest();
                var d = MiniJson.Parse(req.downloadHandler.text) as Dictionary<string, object>;
                if (req.responseCode != 200 || d == null || !d.ContainsKey("access_token"))
                {
                    Busy = false;
                    onFail?.Invoke(req.responseCode, d);
                    OnChanged?.Invoke();
                    yield break;
                }
                yield return GotSession(d);
            }
        }

        IEnumerator GotSession(Dictionary<string, object> d)
        {
            pendingPw = ""; PendingEmail = "";
            Access = d["access_token"]?.ToString() ?? "";
            if (d.TryGetValue("refresh_token", out var rt) && rt != null) Refresh = rt.ToString();
            if (d.TryGetValue("user", out var uv) && uv is Dictionary<string, object> ud)
            {
                if (ud.TryGetValue("id", out var idv) && idv != null) UserId = idv.ToString();
                if (ud.TryGetValue("email", out var emv) && emv != null) Email = emv.ToString();
            }
            Status = "";
            SaveLocal();

            if (!string.IsNullOrEmpty(newPwAfterVerify))
            {
                string pw = newPwAfterVerify;
                newPwAfterVerify = "";
                byte[] pwBytes = Encoding.UTF8.GetBytes(MiniJson.Stringify(new Dictionary<string, object> { ["password"] = pw }));
                using (var preq = new UnityWebRequest(Backend.Url + "/auth/v1/user", "PUT"))
                {
                    preq.uploadHandler = new UploadHandlerRaw(pwBytes);
                    preq.downloadHandler = new DownloadHandlerBuffer();
                    Backend.ApplyHeaders(preq, Access);
                    yield return preq.SendWebRequest();
                    if (preq.responseCode == 200) Notice = Loc.T("em_pw_changed");
                }
            }
            yield return LoadProfileRoutine();
        }

        IEnumerator LoadProfileRoutine()
        {
            using (var req = UnityWebRequest.Get(Backend.Rest("profiles") + "?id=eq." + UserId + "&select=username,avatar,role"))
            {
                Backend.ApplyHeaders(req, Access);
                yield return req.SendWebRequest();
                Busy = false;
                var list = MiniJson.Parse(req.downloadHandler.text) as List<object>;
                if (req.responseCode == 200 && list != null && list.Count > 0 && list[0] is Dictionary<string, object> row)
                {
                    ProfileReady = true;
                    NewPlayer = !row.TryGetValue("username", out var un) || un == null || string.IsNullOrEmpty(un.ToString());
                    if (!NewPlayer)
                    {
                        Username = row["username"].ToString();
                        Settings.PlayerName = Username;
                    }
                    if (row.TryGetValue("avatar", out var av) && av != null) Avatar = Convert.ToInt32(av);
                    Settings.Avatar = Avatar;
                    Settings.Save();
                    if (row.TryGetValue("role", out var rv) && rv != null) Role = rv.ToString();
                    SaveLocal();
                }
                else Status = Loc.T("acc_failed");
                OnChanged?.Invoke();
            }
        }

        public void SaveAvatar(int a)
        {
            Avatar = a;
            SaveLocal();
            if (!string.IsNullOrEmpty(Access))
                StartCoroutine(PatchProfile(new Dictionary<string, object> { ["avatar"] = a }, null));
        }

        public void ClaimName(string n, Action<bool> done = null)
        {
            if (!ValidName(n))
            {
                Status = Loc.T("acc_name_rule");
                OnChanged?.Invoke();
                done?.Invoke(false);
                return;
            }
            if (string.IsNullOrEmpty(Access) || (n == Username && !NewPlayer))
            {
                Settings.PlayerName = n;
                Settings.Save();
                done?.Invoke(true);
                return;
            }
            Busy = true; Status = ""; OnChanged?.Invoke();
            StartCoroutine(PatchProfile(new Dictionary<string, object> { ["username"] = n, ["avatar"] = Avatar }, (ok, msg) =>
            {
                Busy = false;
                if (ok)
                {
                    Username = n; NewPlayer = false;
                    Settings.PlayerName = n; Settings.Save(); SaveLocal(); Status = "";
                }
                else if (msg.Contains("once a week")) Status = Loc.T("acc_name_week");
                else if (msg.Contains("duplicate") || msg.Contains("unique")) Status = Loc.T("acc_name_taken");
                else Status = msg.Contains("check") ? Loc.T("acc_name_rule") : Loc.T("acc_failed");
                OnChanged?.Invoke();
                done?.Invoke(ok);
            }));
        }

        IEnumerator PatchProfile(Dictionary<string, object> fields, Action<bool, string> done)
        {
            byte[] payload = Encoding.UTF8.GetBytes(MiniJson.Stringify(fields));
            using (var req = new UnityWebRequest(Backend.Rest("profiles") + "?id=eq." + UserId, "PATCH"))
            {
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                Backend.ApplyHeaders(req, Access);
                yield return req.SendWebRequest();
                done?.Invoke(req.responseCode >= 200 && req.responseCode < 300, req.downloadHandler.text ?? "");
            }
        }

        public void SendFeedback(string kind, int rating, string text, string version, Action<bool, bool> done)
        {
            string info = $"Unity {Application.unityVersion} | {SystemInfo.operatingSystem} | {SystemInfo.deviceModel} | v{version}";
            if (!Backend.Configured)
            {
                Application.OpenURL(Backend.FeedbackIssueUrl(kind, rating, text, info));
                done?.Invoke(true, true);
                return;
            }
            StartCoroutine(SendFeedbackRoutine(kind, rating, text, version, info, done));
        }

        IEnumerator SendFeedbackRoutine(string kind, int rating, string text, string version, string info, Action<bool, bool> done)
        {
            var body = new Dictionary<string, object>
            {
                ["kind"] = kind, ["rating"] = rating, ["message"] = text,
                ["version"] = version, ["platform"] = NetManager.Platform, ["device"] = info
            };
            if (!string.IsNullOrEmpty(UserId)) body["user_id"] = UserId;
            byte[] payload = Encoding.UTF8.GetBytes(MiniJson.Stringify(body));
            using (var req = new UnityWebRequest(Backend.Rest("feedback"), "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                Backend.ApplyHeaders(req, Access);
                yield return req.SendWebRequest();
                done?.Invoke(req.responseCode >= 200 && req.responseCode < 300, false);
            }
        }

        void SetEmailError(long code, Dictionary<string, object> d)
        {
            string ec = d != null && d.TryGetValue("error_code", out var ecv) && ecv != null ? ecv.ToString() : "";
            string msg = "";
            if (d != null)
            {
                if (d.TryGetValue("msg", out var m1) && m1 != null) msg = m1.ToString();
                else if (d.TryGetValue("error_description", out var m2) && m2 != null) msg = m2.ToString();
                else if (d.TryGetValue("message", out var m3) && m3 != null) msg = m3.ToString();
            }
            switch (ec)
            {
                case "email_not_confirmed": Status = Loc.T("em_not_confirmed"); Notice = ""; break;
                case "invalid_credentials": Status = Loc.T("em_bad_login"); break;
                case "weak_password": Status = Loc.T("em_weak"); break;
                case "email_address_invalid":
                case "validation_failed": Status = Loc.T("em_invalid"); break;
                case "user_already_exists":
                case "email_exists": Status = Loc.T("em_exists"); break;
                case "otp_expired": Status = Loc.T("em_code_bad"); break;
                case "over_email_send_rate_limit":
                case "over_request_rate_limit": Status = Loc.T("em_slow"); break;
                case "same_password": Status = Loc.T("em_same_pw"); break;
                default:
                    Status = code == 0 ? Loc.T("acc_offline_now") : Loc.T("acc_failed") + (!string.IsNullOrEmpty(msg) ? $" ({msg})" : "");
                    break;
            }
        }

        static string RandomVerifier(int len)
        {
            const string A = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~";
            var bytes = new byte[len];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var sb = new StringBuilder(len);
            for (int i = 0; i < len; i++) sb.Append(A[bytes[i] % A.Length]);
            return sb.ToString();
        }

        static string Base64UrlSha256(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.ASCII.GetBytes(input));
                return Convert.ToBase64String(hash).Replace('+', '-').Replace('/', '_').TrimEnd('=');
            }
        }
    }
}
