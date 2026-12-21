using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.UI.Tests
{
    public class AccountRowTests
    {
        sealed class FakeAccount : IAccountService
        {
            public bool Configured { get; set; } = true;
            public bool SignedIn { get; set; } = true;
            public string AccountId => "u1";
            public string DisplayName { get; set; } = "Kaya";
            public string Role { get; set; } = "player";
            public int Avatar => 0;
            public bool ProfileLoaded { get; set; } = true;
            public bool NeedsUsername => false;
            public bool AwaitingConfirmation => false;
            public bool IsStaff => false;
            public string LastError { get; set; } = "";
            public string LastErrorKey => LastError.Length > 0 ? "account.error." + LastError : "";
            public bool DeleteWorks = true;
            public int Deletes;
            public event Action AccountChanged { add { } remove { } }

            public Task<bool> DeleteAccountAsync()
            {
                Deletes++;
                if (DeleteWorks) { SignedIn = false; LastError = ""; } else LastError = "network";
                return Task.FromResult(DeleteWorks);
            }
            public Task<bool> SignInWithEmailAsync(string email, string password) => Task.FromResult(false);
            public Task<bool> SignUpWithEmailAsync(string email, string password, string displayName) => Task.FromResult(false);
            public Task SignOutAsync() => Task.CompletedTask;
            public Task<bool> SubmitFeedbackAsync(string text, string logTail) => Task.FromResult(false);
            public Task<bool> UpdateProfileAsync(string username, int avatar) => Task.FromResult(false);
            public Task<bool> ConfirmSignUpAsync() => Task.FromResult(false);
            public Task<bool> ResendConfirmationAsync() => Task.FromResult(false);
            public Task<bool> SendPasswordResetAsync(string email) => Task.FromResult(false);
        }

        static string Key(string k) => k;

        [Test]
        public void Delete_NeedsTwoPresses_13_3_6()
        {
            var acc = new FakeAccount();
            var row = new AccountRow();
            Assert.IsNull(row.PressDelete(acc), "first press only arms");
            Assert.IsTrue(row.Armed);
            Assert.AreEqual("acc_delete_confirm", row.Note(acc, Key));
            Assert.AreEqual(0, acc.Deletes);
            Assert.IsTrue(row.PressDelete(acc).GetAwaiter().GetResult());
            Assert.AreEqual(1, acc.Deletes);
            Assert.AreEqual("acc_deleted", row.Note(acc, Key));
        }

        [Test]
        public void Delete_Disarms_WhenTheTabIsLeft()
        {
            var acc = new FakeAccount();
            var row = new AccountRow();
            row.PressDelete(acc);
            row.Disarm();
            Assert.IsNull(row.PressDelete(acc), "a new visit starts over");
            Assert.AreEqual(0, acc.Deletes);
        }

        [Test]
        public void Delete_Failure_ShowsTheServiceErrorKey()
        {
            var acc = new FakeAccount { DeleteWorks = false };
            var row = new AccountRow();
            row.PressDelete(acc);
            Assert.IsFalse(row.PressDelete(acc).GetAwaiter().GetResult());
            Assert.AreEqual("account.error.network", row.Note(acc, Key));
            Assert.IsTrue(acc.SignedIn);
        }

        [Test]
        public void Note_NameRoleAndOffline()
        {
            var row = new AccountRow();
            Assert.AreEqual("acc_title: Kaya · role_player", row.Note(new FakeAccount(), Key));
            Assert.AreEqual("acc_title: Kaya", row.Note(new FakeAccount { ProfileLoaded = false }, Key), "role only from the server profile");
            Assert.AreEqual("acc_offline", row.Note(new FakeAccount { Configured = false }, Key));
            Assert.AreEqual("acc_offline", row.Note(null, Key));
            Assert.IsNull(row.PressDelete(new FakeAccount { SignedIn = false }), "nothing to delete when signed out");
        }

        [Test]
        public void AccountTab_HasDeleteRow()
        {
            var rows = new List<SettingsRow>();
            SettingsRows.For(SettingsTab.Account, false, rows);
            Assert.IsTrue(rows.Exists(r => r.Action == AccountRow.DeleteAction));
            Assert.IsTrue(rows.Exists(r => r.Action == AccountRow.SignOutAction));
        }
    }
}
