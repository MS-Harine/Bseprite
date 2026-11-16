using System.Globalization;
using System.Windows;

namespace Bseprite.Resources
{
    /// <summary>Code access to the UI strings defined in Resources/Strings.xaml.</summary>
    public static class Strings
    {
        /// <summary>Returns the string for <paramref name="key"/>, or the key itself if it is missing.</summary>
        public static string Get(string key) => Application.Current.TryFindResource(key) as string ?? key;

        /// <summary>Formats a string entry that contains {0}, {1}, ... placeholders.</summary>
        public static string Format(string key, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, Get(key), args);
    }
}
