using Otuken.Core;

namespace Otuken.App
{
    /// <summary>Where the app is in SPEC 8.2.1: MENU → LOADING → (waiting for peers) → PLAYING ↔ PAUSED → ENDED → MENU.</summary>
    public enum AppPhase
    {
        Menu = 0,
        Loading,          // world being built behind the loading screen
        WaitingForPeers,  // host: map built, every LAN peer has not reported loaded yet (SPEC 11.4.2)
        Playing,
        Ended,            // end screen; the finished match stays on screen until the player leaves it
    }

    /// <summary>
    /// The composition root's match flow as plain rules, kept out of the MonoBehaviour so it is tested. App feeds it
    /// what happened (world ready, peers ready, match over, screen left) and asks what to do (hold the runner, tear
    /// the match down, reopen the LAN room). Pausing never touches global time: it only holds the match runner.
    /// </summary>
    public sealed class AppFlow
    {
        public AppPhase Phase { get; private set; } = AppPhase.Menu;
        /// <summary>Role of the current (or last) match.</summary>
        public NetRole Role { get; private set; } = NetRole.Offline;
        public bool Online => Role != NetRole.Offline;
        public bool InMatch => Phase != AppPhase.Menu;
        public int MatchesStarted { get; private set; }

        /// <summary>A match was asked for (offline PLAY, or the LAN host started one): build its world.</summary>
        public void BeginLoading(NetRole role)
        {
            Phase = AppPhase.Loading;
            Role = role;
            MatchesStarted++;
        }

        /// <summary>The map is built and the match runner exists. The host then waits for its peers.</summary>
        public void WorldReady()
        {
            if (Phase != AppPhase.Loading) return;
            Phase = Role == NetRole.Host ? AppPhase.WaitingForPeers : AppPhase.Playing;
        }

        /// <summary>Host: every peer loaded or the 25 s wait passed (NetService.ReadyToSimulate).</summary>
        public void PeersReady()
        {
            if (Phase == AppPhase.WaitingForPeers) Phase = AppPhase.Playing;
        }

        public void MatchEnded()
        {
            if (Phase == AppPhase.Playing || Phase == AppPhase.WaitingForPeers) Phase = AppPhase.Ended;
        }

        public void BackToMenu()
        {
            Phase = AppPhase.Menu;
        }

        /// <summary>
        /// Hold the match runner this frame? While loading or waiting for peers, and while the offline pause menu is
        /// open (SPEC 8.2.19: offline pause freezes the simulation, online pause does not).
        /// </summary>
        public bool ShouldHold(bool uiPaused)
        {
            switch (Phase)
            {
                case AppPhase.Loading:
                case AppPhase.WaitingForPeers:
                    return true;
                case AppPhase.Playing:
                    return uiPaused && !Online;
                default:
                    return false;
            }
        }

        /// <summary>The player left the end screen (HOME, or any menu page): the finished match can go.</summary>
        public bool ShouldTearDown(ScreenId page) =>
            Phase == AppPhase.Ended && page != ScreenId.End && page != ScreenId.Match && page != ScreenId.Loading;

        /// <summary>After a LAN match the host brings everyone back to the room (NetService.ReturnToLobby).</summary>
        public bool ReturnToLobbyAfterMatch => Role == NetRole.Host;

        /// <summary>A client's match lost its host (the bridge no longer reports Client): leave to the menu.</summary>
        public bool LostHost(NetRole roleNow) => InMatch && Phase != AppPhase.Loading && Role == NetRole.Client && roleNow != NetRole.Client;
    }

    /// <summary>The local player's line for career stats (SPEC 7.7.1). Practice, tutorial and the menu demo never count.</summary>
    public static class MatchStats
    {
        public static bool Counts(MatchRequest r) => r != null && !r.Practice && !r.Tutorial && !r.MenuDemo;

        public static MatchSummary For(IMatchView match, IUnit local, int winner)
        {
            var c = local.State;
            return new MatchSummary
            {
                MapKey = match.Request != null ? match.Request.MapKey : "",
                Mode = match.Mode,
                HeroKey = c.HeroKey,
                Team = c.Team,
                Winner = winner,
                Kills = c.Kills, Deaths = c.Deaths, Assists = c.Assists, BestStreak = c.BestStreak,
                Dealt = c.Dealt, Healed = c.Healed,
                Seconds = match.Time,
            };
        }
    }
}
