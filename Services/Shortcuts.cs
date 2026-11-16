using System.Windows.Input;

namespace Bseprite.Services
{
    /// <summary>Editor actions bound to a single key (configurable in Settings).</summary>
    public enum ShortcutAction
    {
        /// <summary>Hold + drag on the map to pan.</summary>
        Pan,
        Brush,
        Eraser,
        Select,
    }

    /// <summary>Persisted key assignments (part of <see cref="AppSettings"/>).</summary>
    public sealed class ShortcutSettings
    {
        public Key Pan { get; set; } = Key.Space;
        public Key Brush { get; set; } = Key.B;
        public Key Eraser { get; set; } = Key.E;
        public Key Select { get; set; } = Key.V;
    }

    /// <summary>Reads/writes key assignments and validates new ones.</summary>
    public static class Shortcuts
    {
        public static readonly ShortcutAction[] All = Enum.GetValues<ShortcutAction>();

        /// <summary>True while Settings is waiting for a key press; editor shortcuts must stay quiet.</summary>
        public static bool IsCapturing { get; set; }

        private static ShortcutSettings Current => AppSettings.Current.Shortcuts;

        public static Key Get(ShortcutAction action) => action switch
        {
            ShortcutAction.Pan => Current.Pan,
            ShortcutAction.Brush => Current.Brush,
            ShortcutAction.Eraser => Current.Eraser,
            ShortcutAction.Select => Current.Select,
            _ => Key.None,
        };

        /// <summary>The action bound to <paramref name="key"/>, if any.</summary>
        public static ShortcutAction? Find(Key key) =>
            All.Where(a => Get(a) == key).Select(a => (ShortcutAction?)a).FirstOrDefault();

        /// <summary>
        /// Binds <paramref name="key"/> to <paramref name="action"/>. If another action already uses the key,
        /// the two swap keys; that action is returned so the UI can say so. Saves the settings.
        /// </summary>
        public static ShortcutAction? Assign(ShortcutAction action, Key key)
        {
            var previous = Get(action);
            var other = Find(key);
            if (other == action) return null;

            if (other is { } o) SetRaw(o, previous);
            SetRaw(action, key);
            AppSettings.Save();
            return other;
        }

        public static void ResetToDefaults()
        {
            AppSettings.Current.Shortcuts = new ShortcutSettings();
            AppSettings.Save();
        }

        /// <summary>Single, non-modifier keys only; keys with fixed meanings (Esc, Tab, Enter, Delete…) are reserved.</summary>
        public static bool IsAssignable(Key key) => key switch
        {
            Key.None or Key.System or Key.ImeProcessed or Key.DeadCharProcessed => false,
            Key.Escape or Key.Tab or Key.Enter or Key.Delete => false,
            Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt => false,
            Key.LWin or Key.RWin or Key.Apps or Key.CapsLock or Key.NumLock or Key.Scroll => false,
            _ => true,
        };

        /// <summary>Short label for a key as users read it (e.g. "Space", "B", "7", "[").</summary>
        public static string DisplayName(Key key) => key switch
        {
            >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
            >= Key.NumPad0 and <= Key.NumPad9 => "Num " + (char)('0' + (key - Key.NumPad0)),
            Key.OemComma => ",",
            Key.OemPeriod => ".",
            Key.OemMinus => "-",
            Key.OemPlus => "=",
            Key.OemQuestion => "/",
            Key.OemSemicolon => ";",
            Key.OemQuotes => "'",
            Key.OemOpenBrackets => "[",
            Key.OemCloseBrackets => "]",
            Key.OemPipe => "\\",
            Key.OemTilde => "`",
            Key.Back => "Backspace",
            Key.PageUp => "PgUp",
            Key.PageDown => "PgDn",
            _ => key.ToString(),
        };

        private static void SetRaw(ShortcutAction action, Key key)
        {
            switch (action)
            {
                case ShortcutAction.Pan: Current.Pan = key; break;
                case ShortcutAction.Brush: Current.Brush = key; break;
                case ShortcutAction.Eraser: Current.Eraser = key; break;
                case ShortcutAction.Select: Current.Select = key; break;
            }
        }
    }
}
