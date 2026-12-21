namespace Otuken.Core
{
    /// <summary>
    /// The Ötüken logo and app icon images in Assets/Otuken/Resources/AppIcon (the rounded-square mark). The editor
    /// set-up turns the icon files into the player icons; the UI loads the logos with Resources.Load(Folder + name).
    /// </summary>
    public static class AppIcons
    {
        public const string Folder = "AppIcon/";
        public const string AssetDir = "Assets/Otuken/Resources/AppIcon";

        /// <summary>1024 px square icon, no alpha: default, legacy/round Android and every iOS slot are made from it.</summary>
        public const string Icon = "icon_1024";
        public const string Icon256 = "icon_256";
        public const string Icon192 = "icon_192";
        /// <summary>Android adaptive icon layers, 432 px (108 dp at xxxhdpi).</summary>
        public const string AdaptiveForeground = "fg_432";
        public const string AdaptiveBackground = "bg_432";
        /// <summary>Logo with transparent corners: top bar (small) and loading screen (large).</summary>
        public const string Logo = "logo_256";
        public const string LogoLarge = "logo_512";
        /// <summary>Round coin version of the mark, for round spots (settings).</summary>
        public const string LogoRound = "logo_round";
        /// <summary>Logo centred on a transparent square, shown on our own start-up splash.</summary>
        public const string Splash = "splash";

        /// <summary>Every image the project ships in the folder.</summary>
        public static readonly string[] All =
            { Icon, Icon256, Icon192, AdaptiveForeground, AdaptiveBackground, Logo, LogoLarge, LogoRound, Splash };

        /// <summary>Files used as player icons: imported readable and uncompressed.</summary>
        public static bool IsPlayerIcon(string name) =>
            name == Icon || name == Icon256 || name == Icon192 || name == AdaptiveForeground || name == AdaptiveBackground;

        public const float SplashHold = 1.2f, SplashFade = 0.5f;

        /// <summary>Splash opacity <paramref name="t"/> seconds (unscaled) after start: full, then a linear fade to 0.</summary>
        public static float SplashAlpha(float t)
        {
            if (t <= SplashHold) return 1f;
            float k = (t - SplashHold) / SplashFade;
            return k >= 1f ? 0f : 1f - k;
        }
    }
}
