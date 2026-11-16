using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Bseprite.Resources;
using Bseprite.Services;

namespace Bseprite.Views
{
    public partial class SettingsView : UserControl
    {
        private bool _loading;
        private readonly List<ShortcutRow> _shortcutRows;
        private ShortcutRow? _capturing;

        public SettingsView()
        {
            InitializeComponent();

            _loading = true;
            ThemeComboBox.SelectedItem = ThemeComboBox.Items.OfType<ComboBoxItem>()
                .First(i => (string)i.Tag == AppSettings.Current.Theme.ToString());
            _loading = false;

            _shortcutRows = Shortcuts.All.Select(a => new ShortcutRow(a)).ToList();
            ShortcutList.ItemsSource = _shortcutRows;

            var version = Assembly.GetExecutingAssembly().GetName().Version;
            VersionText.Text = version is null ? "" : Strings.Format("Settings.Version", version.ToString(3));
        }

        private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || ThemeComboBox.SelectedItem is not ComboBoxItem { Tag: string tag }) return;

            var theme = Enum.Parse<AppTheme>(tag);
            if (theme == AppSettings.Current.Theme) return;

            AppSettings.Current.Theme = theme;
            AppSettings.Save();
            ThemeService.Apply(theme);
        }

        #region Shortcuts

        private void OnShortcutButtonClick(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not ShortcutRow row) return;
            StopCapture();
            _capturing = row;
            row.IsCapturing = true;
            Shortcuts.IsCapturing = true; // keep editor shortcuts from reacting to the key we're about to read
            ShortcutMessage.Text = "";
        }

        private void OnShortcutButtonLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext == _capturing) StopCapture();
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_capturing is not { } row) return;
            e.Handled = true; // the key is being assigned, not typed / clicked

            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape)
            {
                StopCapture();
                return;
            }

            if (Keyboard.Modifiers != ModifierKeys.None || !Shortcuts.IsAssignable(key))
            {
                // Modifier pressed on its own: wait for the real key.
                if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt) return;
                ShortcutMessage.Text = Strings.Format("Settings.Shortcut.Invalid", Shortcuts.DisplayName(key));
                return;
            }

            var swapped = Shortcuts.Assign(row.Action, key);
            StopCapture();
            ShortcutMessage.Text = swapped is { } other
                ? Strings.Format("Settings.Shortcut.Swapped", _shortcutRows.First(r => r.Action == other).Title)
                : "";
            foreach (var r in _shortcutRows) r.Refresh();
        }

        private void OnResetShortcutsClick(object sender, RoutedEventArgs e)
        {
            StopCapture();
            Shortcuts.ResetToDefaults();
            ShortcutMessage.Text = "";
            foreach (var r in _shortcutRows) r.Refresh();
        }

        private void StopCapture()
        {
            if (_capturing is not null) _capturing.IsCapturing = false;
            _capturing = null;
            Shortcuts.IsCapturing = false;
        }

        #endregion
    }
}
