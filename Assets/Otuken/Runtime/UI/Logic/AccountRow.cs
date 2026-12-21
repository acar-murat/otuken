using System.Threading.Tasks;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Settings → Account rows over <see cref="IAccountService"/>: the note line (name, role, last error) and DELETE
    /// ACCOUNT (SPEC 13.3.6), which needs a second press within the same visit of the tab so a stray tap never deletes.
    /// Engine-free so it is tested with a fake account service.
    /// </summary>
    public sealed class AccountRow
    {
        public const string DeleteAction = "account:delete";
        public const string SignOutAction = "account:signout";

        bool _armed;
        string _result = "";

        /// <summary>The next delete press is the real one.</summary>
        public bool Armed => _armed;

        /// <summary>Forget a half-done delete (tab change, panel closed).</summary>
        public void Disarm() { _armed = false; _result = ""; }

        /// <summary>Text keys and values for the note line; empty when nothing needs saying.</summary>
        public string Note(IAccountService acc, System.Func<string, string> t)
        {
            if (acc == null || !acc.Configured) return t("acc_offline");
            if (_armed) return t("acc_delete_confirm");
            if (_result.Length > 0) return t(_result);
            if (!acc.SignedIn) return acc.LastErrorKey.Length > 0 ? t(acc.LastErrorKey) : "";
            string line = t("acc_title") + ": " + acc.DisplayName;
            if (acc.ProfileLoaded) line += " · " + t("role_" + acc.Role);
            if (acc.LastErrorKey.Length > 0) line += " · " + t(acc.LastErrorKey);
            return line;
        }

        /// <summary>
        /// DELETE ACCOUNT press. The first press arms; the second calls the service. Returns the running task (null
        /// when nothing was sent). The note shows "acc_deleted" or the service's error key afterwards.
        /// </summary>
        public Task<bool> PressDelete(IAccountService acc)
        {
            if (acc == null || !acc.SignedIn) { _armed = false; return null; }
            if (!_armed) { _armed = true; _result = ""; return null; }
            _armed = false;
            return Finish(acc);
        }

        async Task<bool> Finish(IAccountService acc)
        {
            bool ok = await acc.DeleteAccountAsync();
            _result = ok ? "acc_deleted" : acc.LastErrorKey;
            return ok;
        }
    }
}
