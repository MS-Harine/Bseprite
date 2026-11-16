using System.ComponentModel;
using System.Runtime.CompilerServices;
using Bseprite.Resources;
using Bseprite.Services;

namespace Bseprite.Views
{
    /// <summary>One shortcut card in Settings.</summary>
    public sealed class ShortcutRow : INotifyPropertyChanged
    {
        private bool _isCapturing;

        public ShortcutRow(ShortcutAction action)
        {
            Action = action;
            (Title, Description, Glyph) = action switch
            {
                ShortcutAction.Pan => (Strings.Get("Settings.Shortcut.Pan.Title"), Strings.Get("Settings.Shortcut.Pan.Description"), ""),
                ShortcutAction.Brush => (Strings.Get("Settings.Shortcut.Brush.Title"), Strings.Get("Settings.Shortcut.Tool.Description"), ""),
                ShortcutAction.Eraser => (Strings.Get("Settings.Shortcut.Eraser.Title"), Strings.Get("Settings.Shortcut.Tool.Description"), ""),
                _ => (Strings.Get("Settings.Shortcut.Select.Title"), Strings.Get("Settings.Shortcut.Tool.Description"), ""),
            };
        }

        public ShortcutAction Action { get; }
        public string Title { get; }
        public string Description { get; }
        public string Glyph { get; }

        public bool IsCapturing
        {
            get => _isCapturing;
            set
            {
                if (_isCapturing == value) return;
                _isCapturing = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(KeyText));
            }
        }

        public string KeyText => IsCapturing
            ? Strings.Get("Settings.Shortcut.PressKey")
            : Shortcuts.DisplayName(Shortcuts.Get(Action));

        /// <summary>Re-reads the key (after an assignment or reset).</summary>
        public void Refresh() => OnPropertyChanged(nameof(KeyText));

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
