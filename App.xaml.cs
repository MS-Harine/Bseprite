using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using Bseprite.Services;

namespace Bseprite
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // The UI is Korean: make library strings (AvalonDock menus) and WPF text/font
            // selection follow ko-KR regardless of the Windows display language.
            var korean = CultureInfo.GetCultureInfo("ko-KR");
            CultureInfo.DefaultThreadCurrentUICulture = korean;
            Thread.CurrentThread.CurrentUICulture = korean;
            FrameworkElement.LanguageProperty.OverrideMetadata(
                typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(korean.IetfLanguageTag)));

            // Load preferences and apply the theme before the main window is created.
            AppSettings.Load();
            ThemeService.Initialize();
            base.OnStartup(e);
        }
    }
}
