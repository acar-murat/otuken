using System;

namespace Otuken.Core
{
    /// <summary>Top-level screens.</summary>
    public enum ScreenId
    {
        Boot = 0,
        Login,
        Home,       // Sun Dais
        Play,
        Heroes,
        Stats,
        Lobby,
        Loading,
        Match,      // HUD
        Pause,
        End,
        Settings,
        Admin,
    }

    /// <summary>
    /// What App asks of the UI, and what the UI asks of App. Implemented by UI. UI never starts matches or loads
    /// scenes itself: it raises an intent and App decides.
    /// </summary>
    public interface IUiBridge
    {
        void ShowScreen(ScreenId screen);
        void ShowToast(string locKey, params object[] args);
        void SetLoading(float progress01, string locKey);

        event Action<MatchRequest> PlayRequested;
        event Action<string> HeroChangeRequested;      // hero key
        event Action PauseToggled;
        event Action LeaveMatchRequested;
        event Action QuitRequested;
    }

    /// <summary>Local player input (keyboard/mouse/gamepad via the Input System, touch controls). Implemented by UI.</summary>
    public interface IInputSource
    {
        bool Enabled { get; set; }
        /// <summary>Called once per simulation tick by Gameplay for the local unit.</summary>
        PlayerCommand ReadCommand(IUnit localUnit);
    }
}
