using MultiXIVLauncher.Core.Themes;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Gives the colours of a theme to every page. They are resources of the application, replaced all at once:
    /// what is already on screen follows, as long as it uses DynamicResource.
    /// </summary>
    public static class ThemeService
    {
        private static ResourceDictionary? _shown;

        /// <summary>
        /// Themes made by the player. Damaged ones are left out.
        /// </summary>
        public static IReadOnlyList<Theme> Own => ThemeList.Read(ConfigManager.Current.Themes, out _);

        /// <summary>
        /// The theme of the configuration, which is not always the one on screen: see <see cref="Show"/>.
        /// </summary>
        public static Theme Active => ThemeList.Active(ConfigManager.Current.Launcher.Theme, Own);

        /// <summary>
        /// Shows the theme of the configuration. A theme that cannot be used never stops the launcher.
        /// </summary>
        public static void ShowActive()
        {
            ThemeList.Read(ConfigManager.Current.Themes, out int ignored);
            if (ignored > 0)
                Logger.Warn($"{ignored} theme(s) of the configuration ignored: damaged, or with a name already used.");

            Theme active = Active;
            string wanted = ConfigManager.Current.Launcher.Theme;
            if (!active.Name.Equals(wanted, System.StringComparison.OrdinalIgnoreCase))
                Logger.Warn($"Unknown theme '{wanted}': '{active.Name}' is used.");

            Show(active.Colors);
        }

        /// <summary>
        /// Changes the colours on screen, without writing anything.
        /// </summary>
        public static void Show(ThemePalette colors)
        {
            ResourceDictionary next = Build(colors);
            var merged = Application.Current.Resources.MergedDictionaries;
            int index = _shown == null ? -1 : merged.IndexOf(_shown);
            // The last one wins over the default colours of LauncherStyle.xaml.
            if (index < 0)
                merged.Add(next);
            else
                merged[index] = next;
            _shown = next;
        }

        /// <summary>
        /// Saves the themes of the player and the one to use, then shows it.
        /// </summary>
        public static void Save(IReadOnlyList<Theme> own, string activeName)
        {
            ConfigManager.Current.Themes = [.. own.Select(ThemeList.ToSaved)];
            ConfigManager.Current.Launcher.Theme = activeName;
            ConfigManager.Save();
            ShowActive();
        }

        /// <summary>
        /// Makes a glow in the colour of the titles, for one element. It follows the theme.
        /// </summary>
        public static DropShadowEffect Glow(double blur, double opacity)
        {
            var glow = new DropShadowEffect { BlurRadius = blur, ShadowDepth = 0, Opacity = opacity };
            // An effect has no SetResourceReference: this is what it does.
            glow.SetValue(DropShadowEffect.ColorProperty, new DynamicResourceExtension("ColorTitle").ProvideValue(null!));
            return glow;
        }

        private static ResourceDictionary Build(ThemePalette colors)
        {
            var resources = new ResourceDictionary();
            foreach (var (name, color) in ThemeResources.Brushes(colors))
                resources[name] = Frozen(new SolidColorBrush(ToColor(color)));

            Color title = ToColor(colors.Title);
            resources["ColorTitle"] = title;
            resources["ClrBgOverlay"] = Frozen(new SolidColorBrush(ToColor(colors.Background, 0x80)));
            resources["BgGradient"] = Frozen(new LinearGradientBrush(ToColor(colors.Background), ToColor(ThemeColors.From(colors).BackgroundEnd),
                new Point(0, 0), new Point(1, 1)));
            resources["GlowEffect"] = Frozen(new DropShadowEffect { Color = title, BlurRadius = 20, ShadowDepth = 0, Opacity = 0.6 });
            return resources;
        }

        private static Color ToColor(Rgb color, byte opacity = 0xFF) => Color.FromArgb(opacity, color.R, color.G, color.B);

        private static T Frozen<T>(T value) where T : Freezable
        {
            value.Freeze();
            return value;
        }
    }
}
