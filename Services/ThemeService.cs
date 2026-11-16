using System.Windows;
using Microsoft.Win32;

namespace Bseprite.Services
{
    /// <summary>
    /// Applies the user's theme preference to the Fluent theme and tells listeners
    /// (e.g. the AvalonDock theme in MainWindow) when the effective light/dark mode changes.
    /// </summary>
    public static class ThemeService
    {
        public static event EventHandler? EffectiveThemeChanged;

        /// <summary>True when the app is currently rendered in light mode.</summary>
        public static bool IsLight { get; private set; }

        public static void Initialize()
        {
            Apply(AppSettings.Current.Theme);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            Application.Current.Exit += (_, _) => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        public static void Apply(AppTheme theme)
        {
            Application.Current.ThemeMode = theme switch
            {
                AppTheme.Light => ThemeMode.Light,
                AppTheme.Dark => ThemeMode.Dark,
                _ => ThemeMode.System,
            };
            Refresh();
        }

        private static void Refresh()
        {
            IsLight = AppSettings.Current.Theme switch
            {
                AppTheme.Light => true,
                AppTheme.Dark => false,
                _ => IsSystemLightTheme(),
            };

            // App-owned resources that have no Fluent light/dark counterpart.
            var resources = Application.Current.Resources;
            resources["CanvasBackgroundBrush"] = resources[IsLight ? "CanvasBackgroundBrushLight" : "CanvasBackgroundBrushDark"];
            resources["CanvasGridDotBrush"] = resources[IsLight ? "CanvasGridDotBrushLight" : "CanvasGridDotBrushDark"];

            EffectiveThemeChanged?.Invoke(null, EventArgs.Empty);
        }

        private static bool IsSystemLightTheme()
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v != 0;
        }

        // Only relevant when following the system: Windows light/dark switch while running.
        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General && AppSettings.Current.Theme == AppTheme.System)
                Application.Current.Dispatcher.Invoke(Refresh);
        }
    }
}
