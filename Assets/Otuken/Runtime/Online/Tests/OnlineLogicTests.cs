using System;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Otuken.Online.Tests
{
    public class BackendConfigTests
    {
        static string Json(string url, string key) => new JObject { ["url"] = url, ["publishable_key"] = key }.ToString();

        [Test]
        public void PublishableKey_IsAccepted_AndTheUrlLosesItsSlash()
        {
            var c = BackendConfig.Parse(Json(Kit.Url + "/", Kit.Key));
            Assert.IsNotNull(c);
            Assert.AreEqual(Kit.Url, c.Url);
            Assert.IsFalse(c.StatsUpload);
        }

        [Test]
        public void LegacyAnonJwt_IsAccepted() => Assert.IsNotNull(BackendConfig.Parse(Json(Kit.Url, Kit.Jwt("anon"))));

        [Test]
        public void AnyOtherKey_IsRefused()
        {
            Assert.IsNull(BackendConfig.Parse(Json(Kit.Url, Kit.Jwt("authenticated"))));
            Assert.IsNull(BackendConfig.Parse(Json(Kit.Url, "sb_other_0123456789abcdef")));
            Assert.IsNull(BackendConfig.Parse(Json(Kit.Url, "")));
            Assert.IsNull(BackendConfig.Parse(Json(Kit.Url, "not.a.jwt")));
        }

        [Test]
        public void MissingBrokenOrPlainHttp_IsRefused()
        {
            Assert.IsNull(BackendConfig.Parse(null));
            Assert.IsNull(BackendConfig.Parse(""));
            Assert.IsNull(BackendConfig.Parse("{broken"));
            Assert.IsNull(BackendConfig.Parse(Json("http://example.invalid", Kit.Key)));
            Assert.IsNull(BackendConfig.Parse(Json("not a url", Kit.Key)));
            Assert.IsNotNull(BackendConfig.Parse(Json("http://127.0.0.1:54321", Kit.Key)));   // local dev stack
        }
    }

    public class AuthLogicTests
    {
        [Test]
        public void TokenResponse_UsesTheRelativeLifetime()
        {
            var s = AuthSession.FromTokenResponse(Kit.Token("tok-access", "tok-refresh", 3600), 500);
            Assert.AreEqual(4100, s.ExpiresAt, 1e-6);
            Assert.IsFalse(s.NeedsRefresh(4100 - AuthSession.RefreshMargin - 1));
            Assert.IsTrue(s.NeedsRefresh(4100 - AuthSession.RefreshMargin));
            StringAssert.DoesNotContain("tok-", s.ToString());
        }

        [Test]
        public void SignUpWithoutSession_GivesNoSession()
        {
            Assert.IsNull(AuthSession.FromTokenResponse("{\"id\":\"u\",\"confirmation_sent_at\":\"x\"}", 0));
            Assert.IsNull(AuthSession.FromTokenResponse("garbage", 0));
        }

        [Test]
        public void SessionWithoutAccessToken_NeedsRefresh() =>
            Assert.IsTrue(new AuthSession { UserId = "u", RefreshToken = "r", ExpiresAt = 1e12 }.NeedsRefresh(0));

        [Test]
        public void AuthErrors_MapNewAndLegacyShapes()   // SPEC 13.2.6
        {
            Assert.AreEqual(AuthErrors.EmailNotConfirmed, AuthErrors.FromAuth(Kit.Json(400, "{\"error_code\":\"email_not_confirmed\"}")));
            Assert.AreEqual(AuthErrors.WeakPassword, AuthErrors.FromAuth(Kit.Json(422, "{\"error_code\":\"weak_password\"}")));
            Assert.AreEqual(AuthErrors.UserExists, AuthErrors.FromAuth(Kit.Json(422, "{\"error_code\":\"email_exists\"}")));
            Assert.AreEqual(AuthErrors.OtpExpired, AuthErrors.FromAuth(Kit.Json(403, "{\"error_code\":\"otp_expired\"}")));
            Assert.AreEqual(AuthErrors.RateLimit, AuthErrors.FromAuth(Kit.Json(429, "{}")));
            Assert.AreEqual(AuthErrors.RateLimit, AuthErrors.FromAuth(Kit.Json(400, "{\"error_code\":\"over_email_send_rate_limit\"}")));
            Assert.AreEqual(AuthErrors.InvalidCredentials, AuthErrors.FromAuth(Kit.Json(400, "{\"error\":\"invalid_grant\",\"error_description\":\"Invalid login credentials\"}")));
            Assert.AreEqual(AuthErrors.Network, AuthErrors.FromAuth(HttpResponse.Offline()));
            Assert.AreEqual(AuthErrors.Server, AuthErrors.FromAuth(Kit.Json(503, "")));
            Assert.AreEqual(AuthErrors.Unknown, AuthErrors.FromAuth(Kit.Json(400, "<html>")));
        }

        [Test]
        public void ProfileErrors_Map()
        {
            Assert.AreEqual(AuthErrors.NameTaken, AuthErrors.FromProfile(Kit.Json(409, "{\"code\":\"23505\"}")));
            Assert.AreEqual(AuthErrors.NameRule, AuthErrors.FromProfile(Kit.Json(400, "{\"code\":\"23514\"}")));
            Assert.AreEqual(AuthErrors.NameTooSoon, AuthErrors.FromProfile(Kit.Json(400, "{\"code\":\"P0001\",\"message\":\"once per 7 days\"}")));
        }

        [Test]
        public void NameRule_Spec13_3_3()
        {
            Assert.IsTrue(NameRule.IsValid("Bozkurt_1"));
            Assert.IsTrue(NameRule.IsValid("ŞahmaranÇĞİÖÜ"));
            Assert.IsTrue(NameRule.IsValid("abc"));
            Assert.IsTrue(NameRule.IsValid(new string('a', 20)));
            Assert.IsFalse(NameRule.IsValid("ab"));
            Assert.IsFalse(NameRule.IsValid(new string('a', 21)));
            Assert.IsFalse(NameRule.IsValid("two words"));
            Assert.IsFalse(NameRule.IsValid("dash-name"));
            Assert.IsFalse(NameRule.IsValid("ÄÄÄ"));
            Assert.IsFalse(NameRule.IsValid(null));
            Assert.IsTrue(NameRule.IsValidAvatar(0));
            Assert.IsTrue(NameRule.IsValidAvatar(63));
            Assert.IsFalse(NameRule.IsValidAvatar(64));
            Assert.IsFalse(NameRule.IsValidAvatar(-1));
        }

        [Test]
        public void StoredAccount_RoundTrips_AndRejectsIncompleteData()
        {
            var a = new StoredAccount { UserId = "u", RefreshToken = "r", DisplayName = "Ülgen", Avatar = 9 };
            var b = StoredAccount.FromJson(a.ToJson());
            Assert.AreEqual("u", b.UserId);
            Assert.AreEqual("r", b.RefreshToken);
            Assert.AreEqual("Ülgen", b.DisplayName);
            Assert.AreEqual(9, b.Avatar);
            Assert.IsNull(StoredAccount.FromJson("{\"uid\":\"u\"}"));
            Assert.IsNull(StoredAccount.FromJson(null));
        }
    }

    public class SecretStoreTests
    {
        const int FastRounds = 1000;
        string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "otuken-online-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            try { Directory.Delete(_dir, true); } catch (Exception) { }
        }

        [Test]
        public void SealOpen_RoundTrips_AndFailsForAnotherDevice()
        {
            var blob = EncryptedFileSecretStore.SecretBox.Seal("refresh-xyz", "device-a", FastRounds);
            Assert.AreEqual("refresh-xyz", EncryptedFileSecretStore.SecretBox.Open(blob, "device-a", FastRounds));
            Assert.IsNull(EncryptedFileSecretStore.SecretBox.Open(blob, "device-b", FastRounds));
            Assert.IsNull(EncryptedFileSecretStore.SecretBox.Open(new byte[10], "device-a", FastRounds));
        }

        [Test]
        public void TamperedBlob_IsRefused()
        {
            var blob = EncryptedFileSecretStore.SecretBox.Seal("refresh-xyz", "device-a", FastRounds);
            blob[40] ^= 1;
            Assert.IsNull(EncryptedFileSecretStore.SecretBox.Open(blob, "device-a", FastRounds));
        }

        [Test]
        public void SameSecretTwice_GivesDifferentFiles()
        {
            var a = EncryptedFileSecretStore.SecretBox.Seal("x", "d", FastRounds);
            var b = EncryptedFileSecretStore.SecretBox.Seal("x", "d", FastRounds);
            CollectionAssert.AreNotEqual(a, b);
        }

        [Test]
        public void FileStore_KeepsNoPlainText_AndClears()
        {
            var path = Path.Combine(_dir, "account.bin");
            var store = new EncryptedFileSecretStore(path, "device-a");
            var secret = new StoredAccount { UserId = "u", RefreshToken = "refresh-plain-marker" }.ToJson();
            store.Save(secret);
            Assert.IsFalse(Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("refresh-plain-marker"));
            Assert.AreEqual(secret, new EncryptedFileSecretStore(path, "device-a").Load());
            Assert.IsNull(new EncryptedFileSecretStore(path, "device-b").Load());
            store.Clear();
            Assert.IsFalse(File.Exists(path));
            Assert.IsNull(store.Load());
        }

        [Test]
        public void DirectoryTextStore_WritesAtomically()
        {
            var files = new DirectoryTextStore(Path.Combine(_dir, "nested"));
            Assert.IsNull(files.Read("stats.json"));
            files.Write("stats.json", "{\"a\":1}");
            files.Write("stats.json", "{\"a\":2}");
            Assert.AreEqual("{\"a\":2}", files.Read("stats.json"));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "nested", "stats.json.tmp")));
            files.Delete("stats.json");
            Assert.IsNull(files.Read("stats.json"));
        }
    }
}
