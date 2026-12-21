using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Otuken.Core
{
    /// <summary>
    /// The composition root's registry. App registers one implementation per interface at boot; modules look
    /// services up by interface. No module may register another module's interface.
    /// </summary>
    public static class Services
    {
        static readonly Dictionary<Type, object> Map = new Dictionary<Type, object>();

        public static void Register<T>(T implementation) where T : class
        {
            if (implementation == null) throw new ArgumentNullException(nameof(implementation));
            Map[typeof(T)] = implementation;
        }

        public static void Unregister<T>(T implementation) where T : class
        {
            if (Map.TryGetValue(typeof(T), out var o) && ReferenceEquals(o, implementation)) Map.Remove(typeof(T));
        }

        public static T Get<T>() where T : class
        {
            if (Map.TryGetValue(typeof(T), out var o)) return (T)o;
            throw new InvalidOperationException("Service not registered: " + typeof(T).Name);
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            if (Map.TryGetValue(typeof(T), out var o)) { service = (T)o; return true; }
            service = null;
            return false;
        }

        public static void Clear() => Map.Clear();
    }

    /// <summary>Sound and music. Implemented by Audio; also listens to IMatchEvents.SoundRequested.</summary>
    public interface IAudioService
    {
        void Play(SoundCue cue);
        void PlayLine(string heroKey, string lineId, Vector3 position);   // hero voice lines (+ subtitles via event)
        void SetMusic(string stateId);                                    // "menu", "match", "victory", "defeat", "" = stop
        void SetListener(Transform listener);
        event Action<string, string> SubtitleShown;                       // hero key, loc key
    }

    /// <summary>Visual effects and screen feedback. Implemented by Vfx; also listens to IMatchEvents.FxRequested.</summary>
    public interface IVfxService
    {
        void Play(FxCue cue);
        void Shake(Vector3 at, float amount, float radius);
        void HurtFlash(float amount);
    }

    /// <summary>Text in Turkish (default) and English. Implemented by Loc.</summary>
    public interface ILocalizer
    {
        string Language { get; }                       // "tr" or "en"
        void SetLanguage(string language);
        /// <summary>Missing Turkish keys fall back to English, then to the key itself.</summary>
        string T(string key);
        string T(string key, params object[] args);
        string Upper(string text);                     // Turkish-aware (i -> İ)
        string Percent(float value);                   // "%42" in Turkish, "42%" in English
        event Action LanguageChanged;
    }

    /// <summary>Player settings. Implemented by Settings. Defaults live in <see cref="GameSettings"/>.</summary>
    public interface ISettingsService
    {
        GameSettings Current { get; }
        void Change(Action<GameSettings> edit);        // edits, clamps, saves and raises Changed
        void Apply();                                  // push graphics, audio and input settings to the engine
        bool IsMobile { get; }
        event Action<GameSettings> Changed;
    }

    /// <summary>Signed-in account state. Implemented by Online (Supabase over HTTPS).</summary>
    public interface IAccountService
    {
        bool Configured { get; }
        bool SignedIn { get; }
        string AccountId { get; }
        string DisplayName { get; }
        string Role { get; }                           // "player", "admin" ...
        Task<bool> SignInWithEmailAsync(string email, string password);
        Task<bool> SignUpWithEmailAsync(string email, string password, string displayName);
        Task SignOutAsync();
        Task<bool> SubmitFeedbackAsync(string text, string logTail);
        event Action AccountChanged;

        /// <summary>Avatar index from the profile (0..51).</summary>
        int Avatar { get; }
        /// <summary>The server profile was read this session; <see cref="Role"/> is only trusted after this.</summary>
        bool ProfileLoaded { get; }
        /// <summary>Signed in without a name yet: the UI asks for one (SPEC 13.3.1).</summary>
        bool NeedsUsername { get; }
        /// <summary>A sign-up waits for its confirmation mail (SPEC 13.2.4).</summary>
        bool AwaitingConfirmation { get; }
        /// <summary>Developer or higher (from the server profile): unlocks the admin/test menu (SPEC 13.3.4).</summary>
        bool IsStaff { get; }
        /// <summary>Error code of the last failed call, "" after a success. Stable ids, never shown as is.</summary>
        string LastError { get; }
        /// <summary>Loc key for <see cref="LastError"/> ("account.error.&lt;code&gt;"), "" when there is none.</summary>
        string LastErrorKey { get; }

        /// <summary>Deletes the account on the server and signs out (SPEC 13.3.6, store requirement).</summary>
        Task<bool> DeleteAccountAsync();
        /// <summary>Changes name and avatar (name rules and once-a-week limit, SPEC 13.3.2-13.3.3).</summary>
        Task<bool> UpdateProfileAsync(string username, int avatar);
        /// <summary>Signs in once the confirmation link was opened.</summary>
        Task<bool> ConfirmSignUpAsync();
        Task<bool> ResendConfirmationAsync();
        Task<bool> SendPasswordResetAsync(string email);
    }

    /// <summary>Career statistics on the device (and backend when signed in). Implemented by Online.</summary>
    public interface IStatsStore
    {
        void Record(MatchSummary summary);
        int Matches { get; }
        int Wins { get; }
        string ExportJson();
    }

    /// <summary>
    /// Bot brains. Implemented by AI. Gameplay attaches every bot unit and asks for a command each tick; the
    /// brain thinks at 20 Hz (every 3rd tick, staggered by unit index) and repeats move/fire/alt in between.
    /// </summary>
    public interface IBotController
    {
        void Attach(IUnit unit, BotProfile profile);
        void Detach(IUnit unit);
        void Reset();
        /// <summary>Called once per simulation tick, before commands are read.</summary>
        void Tick(int tick, float dt, IMatchView match);
        bool TryGetCommand(IUnit unit, out PlayerCommand cmd);
    }
}
