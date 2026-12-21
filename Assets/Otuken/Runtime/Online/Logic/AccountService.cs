using System;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Otuken.Core;

namespace Otuken.Online
{
    /// <summary>
    /// E-mail accounts on Supabase (SPEC 13). Pure C#: HTTP, storage and the clock are injected so the whole flow
    /// runs in EditMode tests. Without a usable <see cref="BackendConfig"/> everything reports offline and no
    /// request is ever made (SPEC 13.1.2).
    ///
    /// Never logs tokens, passwords or e-mail addresses: log lines carry status codes and error codes only.
    /// </summary>
    public sealed class AccountService : IAccountService, IMatchUploader
    {
        /// <summary>Wait this long after a refresh that got no answer before trying again.</summary>
        public const double RetryDelay = 30;

        readonly BackendConfig _config;
        readonly SupabaseApi _api;
        readonly IHttpTransport _http;
        readonly ISecretStore _store;
        readonly Func<double> _now;
        readonly Action<string> _log;

        AuthSession _session;
        Task<bool> _refreshTask;
        double _nextRefreshTry;
        // Sign-up waiting for the confirmation mail. The password stays in memory only, until confirmed (13.2.4).
        string _pendingEmail, _pendingPassword, _pendingName;

        public AccountService(BackendConfig config, IHttpTransport http, ISecretStore store, Func<double> unixNow, Action<string> log = null)
        {
            _config = config != null && config.IsValid ? config : null;
            _api = _config != null ? new SupabaseApi(_config) : null;
            _http = http;
            _store = store ?? new MemorySecretStore();
            _now = unixNow ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0);
            _log = log ?? (_ => { });
        }

        // ---- IAccountService -------------------------------------------------------------------------------

        public bool Configured => _config != null;
        public bool SignedIn => _session != null;
        public string AccountId => _session?.UserId ?? "";
        public string DisplayName { get; private set; } = "";
        public string Role { get; private set; } = "player";
        public event Action AccountChanged;

        // ---- extra state for UI / App (via the concrete type until the contract grows) ---------------------

        public int Avatar { get; private set; }
        /// <summary>The server profile was read this session (Role is only trusted after this).</summary>
        public bool ProfileLoaded { get; private set; }
        /// <summary>Signed in with no name yet: show the sign-up/name page (SPEC 13.3.1).</summary>
        public bool NeedsUsername => SignedIn && ProfileLoaded && string.IsNullOrEmpty(DisplayName);
        /// <summary>Holds a live access token (false while offline after a restore).</summary>
        public bool Connected => _session != null && _session.HasAccessToken;
        public bool AwaitingConfirmation => _pendingEmail != null;
        /// <summary>Last error code from <see cref="AuthErrors"/>; "" after success. Loc key: AuthErrors.LocKey.</summary>
        public string LastError { get; private set; } = "";
        public string LastErrorKey => AuthErrors.LocKey(LastError);

        /// <summary>Developer or higher unlocks the admin/test menu (SPEC 13.3.4); only from the server profile.</summary>
        public bool IsStaff => ProfileLoaded && (Role == "developer" || Role == "maintainer" || Role == "admin");

        // ---- start-up and upkeep ---------------------------------------------------------------------------

        /// <summary>Loads the stored session and refreshes it. Offline keeps the session for later (13.2.5).</summary>
        public async Task RestoreAsync()
        {
            try
            {
                if (!Configured || _session != null) return;
                var stored = StoredAccount.FromJson(SafeLoad());
                if (stored == null) return;
                _session = new AuthSession { UserId = stored.UserId, RefreshToken = stored.RefreshToken };
                DisplayName = stored.DisplayName;
                Avatar = stored.Avatar;
                Role = "player";
                Raise();
                if (await RefreshAsync()) await LoadProfileAsync();
            }
            catch (Exception e) { _log("restore failed: " + e.GetType().Name); }
        }

        /// <summary>Call about once a second: refreshes the access token before it runs out (19.7.5).</summary>
        public async Task TickAsync()
        {
            try
            {
                if (_session == null || !Configured) return;
                var now = _now();
                if (!_session.NeedsRefresh(now) || now < _nextRefreshTry) return;
                if (await RefreshAsync() && !ProfileLoaded) await LoadProfileAsync();
            }
            catch (Exception e) { _log("tick failed: " + e.GetType().Name); }
        }

        /// <summary>One refresh at a time; callers arriving meanwhile share its result.</summary>
        public async Task<bool> RefreshAsync()
        {
            if (_refreshTask != null && !_refreshTask.IsCompleted) return await _refreshTask;
            _refreshTask = DoRefreshAsync();
            return await _refreshTask;
        }

        async Task<bool> DoRefreshAsync()
        {
            var s = _session;
            if (s == null || !Configured) return false;
            var r = await Send(_api.Refresh(s.RefreshToken));
            if (_session != s) return false;                      // signed out while waiting
            if (r.Ok)
            {
                var fresh = AuthSession.FromTokenResponse(r.Body, _now());
                if (fresh != null)
                {
                    _session = fresh;
                    _nextRefreshTry = 0;
                    Persist();
                    return true;
                }
            }
            else if (r.ClientError && r.Status != 408 && r.Status != 429)
            {
                // The refresh token is gone (revoked, reused, account deleted): sign out locally.
                _log("session refused, status " + r.Status);
                ClearSession(AuthErrors.SessionExpired);
                return false;
            }
            _log("refresh deferred, status " + r.Status);
            _nextRefreshTry = _now() + RetryDelay;
            return false;
        }

        // ---- sign-in flows ---------------------------------------------------------------------------------

        public async Task<bool> SignInWithEmailAsync(string email, string password)
        {
            LastError = AuthErrors.None;
            if (!Configured) { LastError = AuthErrors.Offline; return false; }
            var r = await Send(_api.SignInWithPassword(email ?? "", password ?? ""));
            if (!r.Ok)
            {
                LastError = AuthErrors.FromAuth(r);
                if (LastError == AuthErrors.EmailNotConfirmed) { _pendingEmail = email; _pendingPassword = password; }
                _log("sign-in failed: " + LastError);
                Raise();
                return false;
            }
            var s = AuthSession.FromTokenResponse(r.Body, _now());
            if (s == null) { LastError = AuthErrors.Unknown; return false; }
            await StartSessionAsync(s);
            return true;
        }

        /// <summary>
        /// True when the account was created: either signed in straight away (auto-confirm) or now
        /// <see cref="AwaitingConfirmation"/>; then call <see cref="ConfirmSignUpAsync"/> once the mail is clicked.
        /// </summary>
        public async Task<bool> SignUpWithEmailAsync(string email, string password, string displayName)
        {
            LastError = AuthErrors.None;
            if (!Configured) { LastError = AuthErrors.Offline; return false; }
            if (!string.IsNullOrEmpty(displayName) && !NameRule.IsValid(displayName)) { LastError = AuthErrors.NameRule; return false; }
            var r = await Send(_api.SignUp(email ?? "", password ?? ""));
            if (!r.Ok)
            {
                LastError = AuthErrors.FromAuth(r);
                _log("sign-up failed: " + LastError);
                return false;
            }
            _pendingName = displayName;
            var s = AuthSession.FromTokenResponse(r.Body, _now());
            if (s != null) { await StartSessionAsync(s); return true; }
            _pendingEmail = email;
            _pendingPassword = password;
            Raise();
            return true;
        }

        public Task<bool> ConfirmSignUpAsync()
        {
            if (_pendingEmail == null) { LastError = AuthErrors.NotSignedIn; return Task.FromResult(false); }
            return SignInWithEmailAsync(_pendingEmail, _pendingPassword);
        }

        public async Task<bool> ResendConfirmationAsync()
        {
            if (!Configured || _pendingEmail == null) return false;
            var r = await Send(_api.Resend(_pendingEmail));
            LastError = r.Ok ? AuthErrors.None : AuthErrors.FromAuth(r);
            return r.Ok;
        }

        public async Task<bool> SendPasswordResetAsync(string email)
        {
            if (!Configured) { LastError = AuthErrors.Offline; return false; }
            var r = await Send(_api.Recover(email ?? ""));
            LastError = r.Ok ? AuthErrors.None : AuthErrors.FromAuth(r);
            return r.Ok;
        }

        public void CancelSignUp()
        {
            _pendingEmail = _pendingPassword = _pendingName = null;
            Raise();
        }

        async Task StartSessionAsync(AuthSession s)
        {
            _session = s;
            _nextRefreshTry = 0;
            _pendingEmail = _pendingPassword = null;
            Role = "player";
            ProfileLoaded = false;
            Persist();
            Raise();
            await LoadProfileAsync();
            var name = _pendingName;
            _pendingName = null;
            if (ProfileLoaded && string.IsNullOrEmpty(DisplayName) && NameRule.IsValid(name))
                await UpdateProfileAsync(name, Avatar);
        }

        /// <summary>Revokes this device's session on the server when reachable; always signs out locally.</summary>
        public async Task SignOutAsync()
        {
            var s = _session;
            if (s != null && s.HasAccessToken && Configured)
            {
                var r = await Send(_api.SignOut(s.AccessToken));
                if (!r.Ok) _log("sign-out not confirmed, status " + r.Status);
            }
            _pendingEmail = _pendingPassword = _pendingName = null;
            ClearSession(AuthErrors.None);
        }

        /// <summary>DELETE ACCOUNT (SPEC 13.3.6, store requirement): the Edge Function deletes the auth user.</summary>
        public async Task<bool> DeleteAccountAsync()
        {
            LastError = AuthErrors.None;
            if (!Configured) { LastError = AuthErrors.Offline; return false; }
            if (_session == null) { LastError = AuthErrors.NotSignedIn; return false; }
            var r = await SendAuthedAsync(t => _api.DeleteAccount(t));
            if (!r.Ok)
            {
                LastError = r.Status == 401 ? AuthErrors.SessionExpired : AuthErrors.FromAuth(r);
                _log("delete account failed, status " + r.Status);
                return false;
            }
            _log("account deleted");
            ClearSession(AuthErrors.None);
            return true;
        }

        // ---- profile ---------------------------------------------------------------------------------------

        public async Task<bool> LoadProfileAsync()
        {
            if (_session == null || !Configured) return false;
            var uid = _session.UserId;
            var r = await SendAuthedAsync(t => _api.GetProfile(t, uid));
            if (!r.Ok || _session == null || _session.UserId != uid) return false;
            var p = SupabaseApi.ParseProfile(r.Body) ?? new Profile();
            DisplayName = p.Username ?? "";
            Avatar = p.Avatar;
            Role = p.Role;
            ProfileLoaded = true;
            Persist();
            Raise();
            return true;
        }

        /// <summary>Changes name and avatar. Errors: name_rule, name_taken, name_once_a_week (SPEC 13.3.2-13.3.3).</summary>
        public async Task<bool> UpdateProfileAsync(string username, int avatar)
        {
            LastError = AuthErrors.None;
            if (!Configured) { LastError = AuthErrors.Offline; return false; }
            if (_session == null) { LastError = AuthErrors.NotSignedIn; return false; }
            if (!NameRule.IsValid(username) || !NameRule.IsValidAvatar(avatar)) { LastError = AuthErrors.NameRule; return false; }
            var uid = _session.UserId;
            var r = await SendAuthedAsync(t => _api.UpdateProfile(t, uid, username, avatar));
            if (!r.Ok)
            {
                LastError = AuthErrors.FromProfile(r);
                _log("profile update failed: " + LastError);
                return false;
            }
            DisplayName = username;
            Avatar = avatar;
            Persist();
            Raise();
            return true;
        }

        // ---- feedback --------------------------------------------------------------------------------------

        public Task<bool> SubmitFeedbackAsync(string text, string logTail) =>
            SubmitFeedbackAsync("other", 0, text, new JObject { ["log"] = SupabaseApi.Clip(logTail, SupabaseApi.FeedbackLogLimit) });

        /// <summary>False when offline: the caller keeps its local copy / opens the issue page (SPEC 13.3.7).</summary>
        public async Task<bool> SubmitFeedbackAsync(string kind, int rating, string text, JObject info)
        {
            if (!Configured) { LastError = AuthErrors.Offline; return false; }
            HttpResponse r = _session != null
                ? await SendAuthedAsync(t => _api.Feedback(t, kind, rating, text, info))
                : await Send(_api.Feedback(null, kind, rating, text, info));
            if (!r.Ok) _log("feedback not sent, status " + r.Status);
            return r.Ok;
        }

        // ---- match uploads (IMatchUploader) ----------------------------------------------------------------

        public bool UploadsEnabled => Configured && _config.StatsUpload;
        public bool CanUpload => UploadsEnabled && Connected;

        public async Task<UploadResult> UploadMatchesAsync(JArray rows)
        {
            if (!CanUpload || rows == null || rows.Count == 0) return UploadResult.Retry;
            var r = await SendAuthedAsync(t => _api.UploadMatches(t, rows));
            if (r.Ok) return UploadResult.Sent;
            if (r.NoAnswer || r.ServerError || r.Status == 401 || r.Status == 408 || r.Status == 429) return UploadResult.Retry;
            _log("match upload refused, status " + r.Status);
            return UploadResult.Rejected;
        }

        // ---- plumbing --------------------------------------------------------------------------------------

        /// <summary>
        /// Sends with a fresh access token. A 401 forces one refresh and one retry, so a session open longer than
        /// the token lifetime still works (SPEC 20.8.5).
        /// </summary>
        async Task<HttpResponse> SendAuthedAsync(Func<string, HttpRequest> build)
        {
            if (_session == null) return new HttpResponse(401, "");
            if (_session.NeedsRefresh(_now())) await RefreshAsync();
            if (_session == null) return new HttpResponse(401, "");
            if (!_session.HasAccessToken) return HttpResponse.Offline();
            var r = await Send(build(_session.AccessToken));
            if (r.Status == 401 && _session != null && await RefreshAsync() && _session != null)
                r = await Send(build(_session.AccessToken));
            return r;
        }

        async Task<HttpResponse> Send(HttpRequest request)
        {
            try { return await _http.SendAsync(request) ?? HttpResponse.Offline(); }
            catch (Exception e)
            {
                _log("request failed: " + e.GetType().Name);
                return HttpResponse.Offline();
            }
        }

        void ClearSession(string error)
        {
            _session = null;
            _nextRefreshTry = 0;
            try { _store.Clear(); } catch (Exception) { }
            DisplayName = "";
            Avatar = 0;
            Role = "player";
            ProfileLoaded = false;
            LastError = error;
            Raise();
        }

        void Persist()
        {
            if (_session == null) return;
            try
            {
                _store.Save(new StoredAccount
                {
                    UserId = _session.UserId, RefreshToken = _session.RefreshToken, DisplayName = DisplayName, Avatar = Avatar,
                }.ToJson());
            }
            catch (Exception e) { _log("could not save session: " + e.GetType().Name); }
        }

        string SafeLoad()
        {
            try { return _store.Load(); }
            catch (Exception) { return null; }
        }

        void Raise()
        {
            try { AccountChanged?.Invoke(); }
            catch (Exception e) { _log("AccountChanged handler threw " + e.GetType().Name); }
        }
    }
}
