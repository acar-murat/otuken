using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Otuken.Online.Tests
{
    public class AccountServiceTests
    {
        // Not an address: the client never parses it, and the repo holds no e-mail addresses.
        const string Email = "player-one";
        const string Password = "right-password";

        FakeBackend _backend;
        MemorySecretStore _store;
        List<string> _logs;
        double _now;
        AccountService _account;

        [SetUp]
        public void SetUp()
        {
            _backend = new FakeBackend { Username = "Bozkurt" };
            _store = new MemorySecretStore();
            _logs = new List<string>();
            _now = 1_000_000;
            _account = New(Kit.Config());
        }

        AccountService New(BackendConfig config) => new AccountService(config, _backend.Http, _store, () => _now, _logs.Add);

        void SignIn() => Assert.IsTrue(_account.SignInWithEmailAsync(Email, Password).GetAwaiter().GetResult());

        // ---- offline (SPEC 13.1.2) ----

        [Test]
        public void NoConfig_RunsOffline_AndSendsNothing()
        {
            var a = New(null);
            Assert.IsFalse(a.Configured);
            Assert.IsFalse(a.SignInWithEmailAsync(Email, Password).GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.Offline, a.LastError);
            Assert.IsFalse(a.SubmitFeedbackAsync("text", "log").GetAwaiter().GetResult());
            a.RestoreAsync().GetAwaiter().GetResult();
            a.TickAsync().GetAwaiter().GetResult();
            Assert.IsFalse(a.SignedIn);
            Assert.AreEqual(0, _backend.Http.Sent.Count);
        }

        [Test]
        public void UnusableConfig_IsTreatedAsMissing()
        {
            var bad = new BackendConfig { Url = Kit.Url, PublishableKey = Kit.Jwt("authenticated") };
            Assert.IsFalse(New(bad).Configured);
        }

        // ---- sign-in, headers, storage ----

        [Test]
        public void SignIn_LoadsProfile_AndStoresOnlyTheRefreshToken()
        {
            _backend.Role = "admin";
            int changes = 0;
            _account.AccountChanged += () => changes++;
            SignIn();
            Assert.IsTrue(_account.SignedIn);
            Assert.AreEqual("user-1", _account.AccountId);
            Assert.AreEqual("Bozkurt", _account.DisplayName);
            Assert.AreEqual("admin", _account.Role);
            Assert.IsTrue(_account.IsStaff);
            Assert.Greater(changes, 0);
            var stored = StoredAccount.FromJson(_store.Value);
            Assert.AreEqual("refresh-1", stored.RefreshToken);
            StringAssert.DoesNotContain("access-1", _store.Value);
            StringAssert.DoesNotContain("admin", _store.Value);   // role is never kept locally (19.7.14)
        }

        [Test]
        public void SignIn_SendsTheRightRequest_WithoutBearer()
        {
            SignIn();
            var signIn = _backend.Http.Sent[0];
            Assert.AreEqual("POST", signIn.Method);
            Assert.AreEqual(Kit.Url + "/auth/v1/token?grant_type=password", signIn.Url);
            Assert.AreEqual(Kit.Key, signIn.Header("apikey"));
            Assert.AreEqual("application/json", signIn.Header("Content-Type"));
            Assert.IsNull(signIn.Header("Authorization"));
            var profile = _backend.Http.Sent[1];
            Assert.AreEqual(Kit.Url + "/rest/v1/profiles?id=eq.user-1&select=username,avatar,role", profile.Url);
            Assert.AreEqual("Bearer access-1", profile.Header("Authorization"));
        }

        [Test]
        public void WrongPassword_MapsToInvalidCredentials()
        {
            Assert.IsFalse(_account.SignInWithEmailAsync(Email, "nope").GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.InvalidCredentials, _account.LastError);
            Assert.AreEqual("account.error.invalid_credentials", AuthErrors.LocKey(_account.LastError));
            Assert.IsFalse(_account.SignedIn);
            Assert.IsNull(_store.Value);
        }

        [Test]
        public void NoSecretEverReachesALogLineOrUrl()
        {
            _backend.ConfirmRequired = true;
            _account.SignUpWithEmailAsync(Email, Password, "Bozkurt").GetAwaiter().GetResult();
            _account.SignInWithEmailAsync(Email, "nope").GetAwaiter().GetResult();
            _backend.ConfirmRequired = false;
            _account.ConfirmSignUpAsync().GetAwaiter().GetResult();
            _now += 3590;
            _account.TickAsync().GetAwaiter().GetResult();
            _backend.Online = false;
            _account.UpdateProfileAsync("Ulgen", 4).GetAwaiter().GetResult();
            _backend.Online = true;
            _account.SignOutAsync().GetAwaiter().GetResult();
            foreach (var secret in new[] { Email, Password, "access-", "refresh-", Kit.Key })
            {
                foreach (var line in _logs) StringAssert.DoesNotContain(secret, line);
                foreach (var r in _backend.Http.Sent) StringAssert.DoesNotContain(secret, r.Url);
            }
        }

        // ---- sign-up (SPEC 13.2.4) ----

        [Test]
        public void SignUp_WithConfirmation_KeepsCredentialsInMemory_ThenSetsTheName()
        {
            _backend.ConfirmRequired = true;
            _backend.Username = null;
            Assert.IsTrue(_account.SignUpWithEmailAsync(Email, Password, "Şahmaran").GetAwaiter().GetResult());
            Assert.IsTrue(_account.AwaitingConfirmation);
            Assert.IsFalse(_account.SignedIn);
            Assert.IsNull(_store.Value);

            Assert.IsFalse(_account.ConfirmSignUpAsync().GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.EmailNotConfirmed, _account.LastError);

            _backend.ConfirmRequired = false;   // the player clicked the mail
            Assert.IsTrue(_account.ConfirmSignUpAsync().GetAwaiter().GetResult());
            Assert.IsFalse(_account.AwaitingConfirmation);
            Assert.AreEqual("Şahmaran", _account.DisplayName);
            Assert.AreEqual(1, _backend.Http.Count("/rest/v1/profiles?id=eq.user-1") - 1);   // one GET, one PATCH
            var patch = _backend.Http.Sent.FindLast(r => r.Method == "PATCH");
            Assert.AreEqual("return=minimal", patch.Header("Prefer"));
            Assert.AreEqual("Şahmaran", (string)JObject.Parse(patch.Body)["username"]);
        }

        [Test]
        public void SignUp_RefusesABadNameBeforeAnyRequest()
        {
            Assert.IsFalse(_account.SignUpWithEmailAsync(Email, Password, "ab").GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.NameRule, _account.LastError);
            Assert.AreEqual(0, _backend.Http.Sent.Count);
        }

        [Test]
        public void NewPlayerWithoutName_NeedsUsername()
        {
            _backend.Username = null;
            SignIn();
            Assert.IsTrue(_account.NeedsUsername);
        }

        // ---- refresh (SPEC 13.2.5, 19.7.5) ----

        [Test]
        public void Tick_RefreshesOnlyNearExpiry_AndSavesTheRotatedToken()
        {
            SignIn();
            int before = _backend.Http.Count("grant_type=refresh_token");
            _now += 3600 - AuthSession.RefreshMargin - 5;
            _account.TickAsync().GetAwaiter().GetResult();
            Assert.AreEqual(before, _backend.Http.Count("grant_type=refresh_token"));
            _now += 10;
            _account.TickAsync().GetAwaiter().GetResult();
            Assert.AreEqual(before + 1, _backend.Http.Count("grant_type=refresh_token"));
            Assert.AreEqual("refresh-2", StoredAccount.FromJson(_store.Value).RefreshToken);
            Assert.IsTrue(_account.Connected);
        }

        [Test]
        public void RefreshRefused_SignsOutAndForgetsTheSession()
        {
            SignIn();
            _backend.RefreshRefused = true;
            _now += 3600;
            _account.TickAsync().GetAwaiter().GetResult();
            Assert.IsFalse(_account.SignedIn);
            Assert.IsNull(_store.Value);
            Assert.AreEqual(AuthErrors.SessionExpired, _account.LastError);
        }

        [Test]
        public void RefreshOffline_KeepsTheSession_AndWaitsBeforeRetrying()
        {
            SignIn();
            _backend.Online = false;
            _now += 3600;
            _account.TickAsync().GetAwaiter().GetResult();
            Assert.IsTrue(_account.SignedIn);
            Assert.IsNotNull(_store.Value);
            int tries = _backend.Http.Count("grant_type=refresh_token");
            _now += AccountService.RetryDelay - 1;
            _account.TickAsync().GetAwaiter().GetResult();
            Assert.AreEqual(tries, _backend.Http.Count("grant_type=refresh_token"));
            _backend.Online = true;
            _now += 2;
            _account.TickAsync().GetAwaiter().GetResult();
            Assert.AreEqual(tries + 1, _backend.Http.Count("grant_type=refresh_token"));
            Assert.IsTrue(_account.Connected);
        }

        [Test]
        public void Restore_RefreshesTheStoredSession_AndReadsTheRoleFromTheServer()
        {
            SignIn();
            var again = New(Kit.Config());
            _backend.Role = "developer";
            again.RestoreAsync().GetAwaiter().GetResult();
            Assert.IsTrue(again.SignedIn);
            Assert.IsTrue(again.Connected);
            Assert.AreEqual("developer", again.Role);
            Assert.AreEqual("refresh-2", StoredAccount.FromJson(_store.Value).RefreshToken);
        }

        [Test]
        public void RestoreOffline_StaysSignedIn_ButNeverTrustsAStaffRole()
        {
            _backend.Role = "admin";
            SignIn();
            _backend.Online = false;
            var again = New(Kit.Config());
            again.RestoreAsync().GetAwaiter().GetResult();
            Assert.IsTrue(again.SignedIn);
            Assert.IsFalse(again.Connected);
            Assert.AreEqual("Bozkurt", again.DisplayName);
            Assert.AreEqual("player", again.Role);
            Assert.IsFalse(again.IsStaff);
        }

        [Test]
        public void TamperedStore_StartsSignedOut()
        {
            _store.Value = "{not json";
            _account.RestoreAsync().GetAwaiter().GetResult();
            Assert.IsFalse(_account.SignedIn);
            Assert.AreEqual(0, _backend.Http.Sent.Count);
        }

        [Test]
        public void ExpiredToken_401_RefreshesOnce_AndRetries()   // SPEC 20.8.5
        {
            SignIn();
            _backend.RejectNextAccessWith401 = 1;
            Assert.IsTrue(_account.UpdateProfileAsync("Ulgen", 7).GetAwaiter().GetResult());
            Assert.AreEqual("Ulgen", _account.DisplayName);
            Assert.AreEqual(7, _account.Avatar);
            Assert.AreEqual(2, _backend.TokenSerial);
        }

        // ---- profile errors (SPEC 13.3.2) ----

        [Test]
        public void ProfileErrors_MapToNameMessages()
        {
            SignIn();
            _backend.ProfilePatchStatus = 409;
            _backend.ProfilePatchBody = "{\"code\":\"23505\",\"message\":\"duplicate key value\"}";
            Assert.IsFalse(_account.UpdateProfileAsync("Taken_1", 1).GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.NameTaken, _account.LastError);
            _backend.ProfilePatchStatus = 400;
            _backend.ProfilePatchBody = "{\"code\":\"P0001\",\"message\":\"username can be changed once a week\"}";
            Assert.IsFalse(_account.UpdateProfileAsync("Again_1", 1).GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.NameTooSoon, _account.LastError);
            Assert.AreEqual("Bozkurt", _account.DisplayName);
            Assert.IsFalse(_account.UpdateProfileAsync("Bad Name", 1).GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.NameRule, _account.LastError);
            Assert.IsFalse(_account.UpdateProfileAsync("Fine_1", 64).GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.NameRule, _account.LastError);
        }

        // ---- sign-out, delete, feedback ----

        [Test]
        public void SignOut_RevokesOnTheServer_AndClearsTheStore()
        {
            SignIn();
            _account.SignOutAsync().GetAwaiter().GetResult();
            var logout = _backend.Http.Last;
            Assert.AreEqual(Kit.Url + "/auth/v1/logout?scope=local", logout.Url);
            Assert.AreEqual("Bearer access-1", logout.Header("Authorization"));
            Assert.IsFalse(_account.SignedIn);
            Assert.AreEqual("", _account.DisplayName);
            Assert.IsNull(_store.Value);
        }

        [Test]
        public void SignOutOffline_StillSignsOutLocally()
        {
            SignIn();
            _backend.Online = false;
            _account.SignOutAsync().GetAwaiter().GetResult();
            Assert.IsFalse(_account.SignedIn);
            Assert.IsNull(_store.Value);
        }

        [Test]
        public void DeleteAccount_CallsTheEdgeFunction_AndSignsOut()   // SPEC 13.3.6, 20.8.3
        {
            SignIn();
            Assert.IsTrue(_account.DeleteAccountAsync().GetAwaiter().GetResult());
            var call = _backend.Http.Last;
            Assert.AreEqual("POST", call.Method);
            Assert.AreEqual(Kit.Url + "/functions/v1/delete-account", call.Url);
            Assert.AreEqual("Bearer access-1", call.Header("Authorization"));
            Assert.IsFalse(_account.SignedIn);
            Assert.IsNull(_store.Value);
        }

        [Test]
        public void DeleteAccountOffline_KeepsTheAccount()
        {
            SignIn();
            _backend.Online = false;
            Assert.IsFalse(_account.DeleteAccountAsync().GetAwaiter().GetResult());
            Assert.IsTrue(_account.SignedIn);
            Assert.AreEqual(AuthErrors.Network, _account.LastError);
        }

        // ---- through the Core contract (UI and App only see IAccountService) ----

        [Test]
        public void Contract_DeleteAccount_SignsOut_13_3_6()
        {
            SignIn();
            Otuken.Core.IAccountService acc = _account;
            Assert.IsTrue(acc.ProfileLoaded);
            Assert.AreEqual("Bozkurt", acc.DisplayName);
            Assert.IsFalse(acc.NeedsUsername);
            Assert.IsTrue(acc.DeleteAccountAsync().GetAwaiter().GetResult());
            Assert.IsFalse(acc.SignedIn);
            Assert.AreEqual("", acc.LastError);
            Assert.AreEqual("", acc.LastErrorKey);
        }

        [Test]
        public void Contract_ErrorKey_IsTheLocKeyOfTheCode()
        {
            SignIn();
            _backend.Online = false;
            Otuken.Core.IAccountService acc = _account;
            Assert.IsFalse(acc.DeleteAccountAsync().GetAwaiter().GetResult());
            Assert.AreEqual(AuthErrors.Network, acc.LastError);
            Assert.AreEqual("account.error.network", acc.LastErrorKey);
            Assert.IsFalse(acc.IsStaff);
            Assert.IsFalse(acc.AwaitingConfirmation);
        }

        [Test]
        public void Feedback_WorksAnonymously_AndClipsTheText()
        {
            Assert.IsTrue(_account.SubmitFeedbackAsync(new string('x', 5000), "tail").GetAwaiter().GetResult());
            var r = _backend.Http.Last;
            Assert.AreEqual(Kit.Url + "/rest/v1/feedback", r.Url);
            Assert.IsNull(r.Header("Authorization"));
            var body = JObject.Parse(r.Body);
            Assert.AreEqual(SupabaseApi.FeedbackTextLimit, ((string)body["text"]).Length);
            Assert.AreEqual("tail", (string)body["info"]["log"]);
        }
    }
}
