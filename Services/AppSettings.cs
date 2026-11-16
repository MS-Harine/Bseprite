using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bseprite.Services
{
    public enum AppTheme
    {
        System,
        Light,
        Dark,
    }

    /// <summary>
    /// App-wide user preferences, persisted as JSON in %LocalAppData%\Bseprite\settings.json.
    /// Add new settings as properties with sensible defaults; missing keys in older files fall back to them.
    /// </summary>
    public sealed class AppSettings
    {
        public AppTheme Theme { get; set; } = AppTheme.System;

        public ShortcutSettings Shortcuts { get; set; } = new();

        public static AppSettings Current { get; private set; } = new();

        /// <summary>Raised after settings are saved (UI that shows settings, e.g. shortcut hints, refreshes).</summary>
        public static event EventHandler? Changed;

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bseprite", "settings.json");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
        };

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions) ?? new();
                Current.Shortcuts ??= new ShortcutSettings(); // "Shortcuts": null in a hand-edited file
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Unreadable or corrupt settings: start from defaults rather than failing to launch.
                Current = new();
            }
        }

        public static void Save()
        {
            Changed?.Invoke(null, EventArgs.Empty);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOptions));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Non-fatal: the setting still applies for this session.
            }
        }
    }
}
