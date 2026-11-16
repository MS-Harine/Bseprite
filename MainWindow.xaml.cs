using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using AvalonDock.Themes;
using AvalonDock.Themes.VS;
using Bseprite.Resources;
using Bseprite.Services;
using Bseprite.Views;

namespace Bseprite
{
    public partial class MainWindow : Window
    {
        private string? _defaultLayout;

        public MainWindow()
        {
            InitializeComponent();
            StateChanged += (_, _) => UpdateMaximizedState();

            StatusPositionText.Text = Strings.Format("Status.Position", 0, 0);

            ApplyDockTheme();
            ThemeService.EffectiveThemeChanged += OnEffectiveThemeChanged;
            Closed += (_, _) => ThemeService.EffectiveThemeChanged -= OnEffectiveThemeChanged;

            InitializeMap();
            InitializeTilesets();
            InitializeHistory();

            // Snapshot the XAML-defined layout so Window > Reset Window Layout can restore it.
            Loaded += (_, _) => _defaultLayout = SaveLayout();
        }

        #region Window chrome

        private void UpdateMaximizedState()
        {
            UpdateMaximizedMargin();
            bool max = WindowState == WindowState.Maximized;
            MaximizeButton.ToolTip = Strings.Get(max ? "TitleBar.Restore" : "TitleBar.Maximize");
            MaximizeIcon.Text = max ? "" : "";
        }

        // With a custom WindowChrome, a maximized window extends past the screen edges
        // by the resize border thickness; pad the content so nothing gets clipped.
        private void UpdateMaximizedMargin()
        {
            var b = SystemParameters.WindowResizeBorderThickness;
            RootGrid.Margin = WindowState == WindowState.Maximized
                ? new Thickness(b.Left + 4, b.Top + 4, b.Right + 4, b.Bottom + 4)
                : new Thickness(0);
        }

        private void OnMinimizeClick(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

        private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

        private void OnExitClick(object sender, RoutedEventArgs e) => Close();

        #endregion

        #region Docking

        // The Fluent theme is driven by ThemeService; keep AvalonDock in the same light/dark mode.
        private void ApplyDockTheme()
        {
            bool light = ThemeService.IsLight;
            DockManager.Theme = light ? new VS2026LightTheme() : new VS2026DarkTheme();
            Themes.BrandDockColors.Apply(DockManager, light);
        }

        private void OnEffectiveThemeChanged(object? sender, EventArgs e) => ApplyDockTheme();

        // View menu: list every tool window in the layout (including hidden ones),
        // so newly added LayoutAnchorables show up without extra wiring.
        private void OnViewMenuOpened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, ViewMenu)) return;

            ViewMenu.Items.Clear();

            var anchorables = DockManager.Layout.Descendents().OfType<LayoutAnchorable>()
                .Concat(DockManager.Layout.Hidden)
                .Distinct();

            foreach (var anchorable in anchorables)
            {
                var item = new MenuItem { Header = anchorable.Title, IsCheckable = true, IsChecked = anchorable.IsVisible };
                item.Click += (_, _) =>
                {
                    if (anchorable.IsVisible) anchorable.Hide();
                    else anchorable.Show();
                };
                ViewMenu.Items.Add(item);
            }

            ViewMenu.Items.Add(new Separator());

            var statusItem = new MenuItem { Header = Strings.Get("Menu.View.StatusBar"), IsCheckable = true, IsChecked = StatusBar.Visibility == Visibility.Visible };
            statusItem.Click += (_, _) =>
                StatusBar.Visibility = StatusBar.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            ViewMenu.Items.Add(statusItem);
        }

        private string SaveLayout()
        {
            using var writer = new StringWriter();
            new XmlLayoutSerializer(DockManager).Serialize(writer);
            return writer.ToString();
        }

        private void OnResetLayoutClick(object sender, RoutedEventArgs e)
        {
            if (_defaultLayout is null) return;
            using var reader = new StringReader(_defaultLayout);
            // Contents are re-attached by ContentId, so existing controls are reused.
            new XmlLayoutSerializer(DockManager).Deserialize(reader);
        }

        #endregion

        #region Settings

        private const string SettingsContentId = "Settings";

        private void OnOpenSettingsClick(object sender, RoutedEventArgs e) => OpenSettings();

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Settings is reading a key for a shortcut: let it through untouched.
            if (Shortcuts.IsCapturing) return;

            if (HandlePanKeyDown(e))
            {
                e.Handled = true;
            }
            else if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
            {
                OpenSettings();
                e.Handled = true;
            }
            else if (HandleEscape(e) || HandleToolShortcut(e))
            {
                e.Handled = true;
            }
        }

        private void OnWindowPreviewKeyUp(object sender, KeyEventArgs e)
        {
            if (HandlePanKeyUp(e)) e.Handled = true;
        }

        // Alt+Tab etc. while holding the pan key: we'd never see the key-up.
        private void OnWindowDeactivated(object? sender, EventArgs e) => ReleasePanKey();

        // Settings open as a document tab (like VS / VS Code); reuse the tab if it's already open.
        private void OpenSettings()
        {
            var existing = DockManager.Layout.Descendents().OfType<LayoutDocument>()
                .FirstOrDefault(d => d.ContentId == SettingsContentId);
            if (existing is not null)
            {
                existing.IsActive = true;
                return;
            }

            var pane = DockManager.Layout.Descendents().OfType<LayoutDocumentPane>().FirstOrDefault();
            if (pane is null) return;

            var document = new LayoutDocument
            {
                Title = Strings.Get("Settings.Title"),
                ContentId = SettingsContentId,
                Content = new SettingsView(),
            };
            pane.Children.Add(document);
            document.IsActive = true;
        }

        #endregion

        // Not implemented yet.

        private void OnSaveProjectClick(object sender, RoutedEventArgs e) { }
        private void OnLoadProjectClick(object sender, RoutedEventArgs e) { }
        private void OnExportPngClick(object sender, RoutedEventArgs e) { }

    }
}
