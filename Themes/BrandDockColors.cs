using System.Windows;
using System.Windows.Media;
using AvalonDock;
using Keys = AvalonDock.Themes.VS.Themes.ResourceKeys;

namespace Bseprite.Themes
{
    /// <summary>
    /// Re-tints the AvalonDock VS2026 theme with the brand palette defined in App.xaml.
    /// Entries go straight into <see cref="DockingManager.Resources"/>, which take precedence
    /// over the theme dictionary AvalonDock merges in.
    /// </summary>
    internal static class BrandDockColors
    {
        public static void Apply(DockingManager dock, bool light)
        {
            var accent = Brand(light ? "BrandPrimaryColor" : "BrandPrimaryBaseColor");
            var accentHover = Brand(light ? "BrandPrimaryBaseColor" : "BrandPrimaryLight1Color");
            var accentText = Brand(light ? "BrandPrimaryColor" : "BrandPrimaryLight2Color");
            var inactiveTab = Brand(light ? "BrandSecondaryLight2Color" : "BrandSecondaryDark1Color");
            var inactiveTabText = light ? Colors.Black : Colors.White;

            dock.Resources[Keys.ControlAccentColorKey] = accent;
            Set(dock, Keys.ControlAccentBrushKey, accent);

            // Focused document tab
            Set(dock, Keys.DocumentWellTabSelectedActiveBackground, accent);
            Set(dock, Keys.DocumentWellTabSelectedActiveText, Colors.White);
            Set(dock, Keys.DocumentWellTabButtonSelectedActiveGlyph, Colors.White);
            Set(dock, Keys.DocumentWellTabButtonSelectedActiveHoveredBackground, accentHover);
            Set(dock, Keys.DocumentWellTabButtonSelectedActiveHoveredGlyph, Colors.White);
            Set(dock, Keys.DocumentWellTabButtonSelectedActivePressedBackground, accentHover);
            Set(dock, Keys.DocumentWellTabButtonSelectedActivePressedGlyph, Colors.White);

            // Selected document tab while focus is elsewhere → secondary (slate)
            Set(dock, Keys.DocumentWellTabSelectedInactiveBackground, inactiveTab);
            Set(dock, Keys.DocumentWellTabSelectedInactiveText, inactiveTabText);
            Set(dock, Keys.DocumentWellTabButtonSelectedInactiveGlyph, inactiveTabText);

            // Tool windows / auto-hide tabs
            Set(dock, Keys.ToolWindowTabSelectedActiveText, accentText);
            Set(dock, Keys.AutoHideTabHoveredBorder, accent);
            Set(dock, Keys.AutoHideTabHoveredText, accentText);

            // Drag & drop docking preview
            Set(dock, Keys.PreviewBoxBorderBrushKey, accent);
            Set(dock, Keys.PreviewBoxBackgroundBrushKey, Color.FromArgb(0x40, accent.R, accent.G, accent.B));
        }

        private static Color Brand(string key) => (Color)Application.Current.Resources[key];

        private static void Set(DockingManager dock, object key, Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            dock.Resources[key] = brush;
        }
    }
}
