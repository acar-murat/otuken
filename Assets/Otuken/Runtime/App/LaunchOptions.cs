using System;
using System.Globalization;
using Otuken.Core;

namespace Otuken.App
{
    /// <summary>
    /// Test switches (SPEC 13.5.3): each <c>OTUKEN_NAME</c> environment variable also works as the command-line
    /// argument <c>-otuken_name=value</c> (a bare <c>-otuken_name</c> means "1"); the argument wins.
    /// <list type="bullet">
    /// <item>OTUKEN_AUTOPLAY: skip the menu and start an offline match ("1" = the saved map, or a map key).</item>
    /// <item>OTUKEN_MAP, OTUKEN_HERO, OTUKEN_DIFFICULTY (easy|normal|hard or 0-2): override the saved choice.</item>
    /// <item>OTUKEN_PRACTICE: the autoplay match is practice (bots idle, never ends).</item>
    /// <item>OTUKEN_QUIT_AFTER_MATCH: quit when the first match ends (CI smoke runs of a player build).</item>
    /// <item>OTUKEN_NO_BOOT: do not create the app at start-up (other test scenes).</item>
    /// </list>
    /// </summary>
    public sealed class LaunchOptions
    {
        public string AutoplayMap;      // null: normal menu start
        public string Map;
        public string Hero;
        public Difficulty? Difficulty;
        public bool Practice;
        public bool QuitAfterMatch;
        public bool NoBoot;

        public bool Autoplay => AutoplayMap != null;

        public static LaunchOptions FromEnvironment() =>
            Parse(Environment.GetEnvironmentVariable, Environment.GetCommandLineArgs());

        public static LaunchOptions Parse(Func<string, string> env, string[] args)
        {
            string Get(string name)
            {
                string flag = "-otuken_" + name.ToLowerInvariant();
                if (args != null)
                    foreach (var a in args)
                    {
                        if (a == null) continue;
                        if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return "1";
                        if (a.StartsWith(flag + "=", StringComparison.OrdinalIgnoreCase)) return a.Substring(flag.Length + 1);
                    }
                var v = env?.Invoke("OTUKEN_" + name.ToUpperInvariant());
                return string.IsNullOrEmpty(v) ? null : v;
            }

            var o = new LaunchOptions
            {
                Map = Get("map"),
                Hero = Get("hero"),
                Difficulty = ParseDifficulty(Get("difficulty")),
                Practice = IsOn(Get("practice")),
                QuitAfterMatch = IsOn(Get("quit_after_match")),
                NoBoot = IsOn(Get("no_boot")),
            };
            var auto = Get("autoplay");
            if (auto != null && auto != "0" && !string.Equals(auto, "false", StringComparison.OrdinalIgnoreCase))
                o.AutoplayMap = IsOn(auto) ? (o.Map ?? "") : auto;
            return o;
        }

        static bool IsOn(string v) => v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "yes", StringComparison.OrdinalIgnoreCase);

        static Difficulty? ParseDifficulty(string v)
        {
            if (string.IsNullOrEmpty(v)) return null;
            switch (v.ToLowerInvariant())
            {
                case "easy": return Core.Difficulty.Easy;
                case "normal": return Core.Difficulty.Normal;
                case "hard": return Core.Difficulty.Hard;
            }
            if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) && i >= 0 && i <= 2) return (Difficulty)i;
            return null;
        }

        /// <summary>The offline match an autoplay start asks for, from the saved settings plus the overrides.</summary>
        public MatchRequest AutoplayRequest(GameSettings saved, Func<string, GameMode> modeOfMap)
        {
            saved ??= new GameSettings();
            string map = !string.IsNullOrEmpty(AutoplayMap) ? AutoplayMap : !string.IsNullOrEmpty(Map) ? Map : saved.Map;
            var mode = modeOfMap(map);
            return new MatchRequest
            {
                MapKey = map,
                Mode = mode,
                HeroKey = !string.IsNullOrEmpty(Hero) ? Hero : saved.Hero,
                Difficulty = Difficulty ?? saved.Difficulty,
                Practice = Practice,
                AllyBots = mode == GameMode.Ffa ? 0 : MatchRules.TeamSize - 1,
                FoeBots = mode == GameMode.Ffa ? MatchRules.Ffa.Size - 1 : MatchRules.TeamSize,
            };
        }
    }
}
