using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Screen navigation rules, kept out of the widgets so they are tested: back (Esc / Android back, 8.2.28),
    /// panels over a screen (settings, lobby), pause semantics and the end-screen CHANGE HERO target.
    /// </summary>
    public sealed class UiFlow
    {
        readonly Stack<ScreenId> _panels = new Stack<ScreenId>();

        public ScreenId Page { get; private set; } = ScreenId.Boot;
        /// <summary>The Play page opens with the hero row focused (end-screen CHANGE HERO, [FIX 19.4.8]).</summary>
        public bool FocusHeroRow { get; private set; }
        public bool Online { get; set; }

        /// <summary>The top panel, or the page when no panel is open.</summary>
        public ScreenId Visible => _panels.Count > 0 ? _panels.Peek() : Page;
        public int PanelCount => _panels.Count;

        public static bool IsPanel(ScreenId s) => s == ScreenId.Settings || s == ScreenId.Lobby || s == ScreenId.Pause || s == ScreenId.Admin;

        public static bool IsMenuPage(ScreenId s) =>
            s == ScreenId.Home || s == ScreenId.Play || s == ScreenId.Heroes || s == ScreenId.Stats;

        /// <summary>Show a screen. Panels stack over the page; a page closes every panel.</summary>
        public void Show(ScreenId s, bool focusHeroRow = false)
        {
            if (IsPanel(s))
            {
                if (_panels.Count == 0 || _panels.Peek() != s) _panels.Push(s);
                return;
            }
            _panels.Clear();
            Page = s;
            FocusHeroRow = focusHeroRow && s == ScreenId.Play;
        }

        public void ClosePanel()
        {
            if (_panels.Count > 0) _panels.Pop();
        }

        public bool PanelOpen(ScreenId s)
        {
            foreach (var p in _panels) if (p == s) return true;
            return false;
        }

        public bool Paused => PanelOpen(ScreenId.Pause);

        /// <summary>What back does now. Returns false when nothing changes (home with nothing open).</summary>
        public bool Back()
        {
            if (_panels.Count > 0) { _panels.Pop(); return true; }
            if (Page == ScreenId.Match) { _panels.Push(ScreenId.Pause); return true; }
            if (Page == ScreenId.Play || Page == ScreenId.Heroes || Page == ScreenId.Stats) { Show(ScreenId.Home); return true; }
            return false;
        }

        /// <summary>End screen CHANGE HERO: the Play page with the hero row focused, never the home screen.</summary>
        public void ChangeHeroFromEnd() => Show(ScreenId.Play, focusHeroRow: true);

        /// <summary>Offline pause freezes the simulation (the match runner's own flag); online pause never does (8.2.19).</summary>
        public static bool PauseFreezesSimulation(bool online) => !online;
    }
}
