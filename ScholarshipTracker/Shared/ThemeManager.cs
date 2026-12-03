using System.Drawing;

namespace ScholarshipTracker.WinForms.Shared
{
    public static class ThemeManager
    {
        public static bool IsDarkMode { get; set; } = false;

        public static Color BrandPrimary => IsDarkMode
            ? Color.FromArgb(124, 92, 250)
            : Color.FromArgb(99, 71, 232);
        public static Color BrandPrimaryHover => IsDarkMode
            ? Color.FromArgb(109, 74, 240)
            : Color.FromArgb(79, 52, 209);
        public static Color BrandSoftBg => IsDarkMode
            ? Color.FromArgb(37, 32, 68)
            : Color.FromArgb(238, 235, 254);

        public static Color HeroPurpleBg => Color.FromArgb(56, 20, 96);
        public static Color HeroPurpleCircle => Color.FromArgb(84, 34, 134);
        public static Color HeroAccentPink => Color.FromArgb(216, 180, 254);
        public static Color HeroAccentYellow => Color.FromArgb(250, 204, 21);

        public static Color AppBg => IsDarkMode
            ? Color.FromArgb(15, 18, 36)
            : Color.FromArgb(245, 246, 250);
        public static Color SidebarBg => IsDarkMode
            ? Color.FromArgb(21, 25, 48)
            : Color.White;
        public static Color CardBg => IsDarkMode
            ? Color.FromArgb(27, 32, 60)
            : Color.White;
        public static Color InputBg => IsDarkMode
            ? Color.FromArgb(18, 22, 42)
            : Color.FromArgb(248, 249, 252);

        public static Color BorderColor => IsDarkMode
            ? Color.FromArgb(46, 54, 92)
            : Color.FromArgb(226, 230, 240);
        public static Color TextPrimary => IsDarkMode
            ? Color.FromArgb(248, 250, 252)
            : Color.FromArgb(17, 24, 39);
        public static Color TextSecondary => IsDarkMode
            ? Color.FromArgb(148, 163, 184)
            : Color.FromArgb(107, 114, 128);

        public static Color SuccessBg => IsDarkMode
            ? Color.FromArgb(20, 65, 46)
            : Color.FromArgb(220, 252, 231);
        public static Color SuccessFg => IsDarkMode
            ? Color.FromArgb(134, 239, 172)
            : Color.FromArgb(22, 101, 52);
        public static Color WarningBg => IsDarkMode
            ? Color.FromArgb(72, 52, 16)
            : Color.FromArgb(254, 243, 199);
        public static Color WarningFg => IsDarkMode
            ? Color.FromArgb(253, 224, 71)
            : Color.FromArgb(146, 64, 14);
        public static Color DangerBg => IsDarkMode
            ? Color.FromArgb(76, 24, 36)
            : Color.FromArgb(254, 226, 226);
        public static Color DangerFg => IsDarkMode
            ? Color.FromArgb(252, 165, 165)
            : Color.FromArgb(153, 27, 27);
    }
}
