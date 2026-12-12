using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace EnvSecrets.Desktop.Localization;

/// <summary>
/// Loads RESX strings and notifies bindings when the language changes.
/// Missing keys fall back to English and then to the key itself.
/// </summary>
public sealed class LocalizationService : INotifyPropertyChanged
{
    private readonly Dictionary<string, string> _english;
    private readonly Dictionary<string, string> _spanish;
    private Dictionary<string, string> _current;

    /// <summary>Creates the service from the compiled RESX resources.</summary>
    public LocalizationService()
    {
        _english = Load("EnvSecrets.Desktop.Localization.Messages.resources");
        _spanish = Load("EnvSecrets.Desktop.Localization.Messages.es-MX.resources");
        _current = _spanish;
        Culture = new CultureInfo("es-MX");
    }

    /// <summary>Raised when the language changes. A null property name refreshes every binding.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Active culture.</summary>
    public CultureInfo Culture { get; private set; }

    /// <summary>Returns the translation for a stable key.</summary>
    public string this[string key] => Translate(key);

    /// <summary>Returns the translation for a stable key.</summary>
    public string Translate(string key)
    {
        if (_current.TryGetValue(key, out var value))
        {
            return value;
        }

        if (_english.TryGetValue(key, out value))
        {
            return value;
        }

        return key;
    }

    /// <summary>Switches between es-MX and en-US without restarting.</summary>
    public void SetLanguage(string cultureName)
    {
        var spanish = cultureName.StartsWith("es", StringComparison.OrdinalIgnoreCase);
        _current = spanish ? _spanish : _english;
        Culture = new CultureInfo(spanish ? "es-MX" : "en-US");
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }

    private static Dictionary<string, string> Load(string resourceName)
    {
        var stream = typeof(LocalizationService).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        using (stream)
        using (var reader = new ResourceReader(stream))
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (System.Collections.DictionaryEntry entry in reader)
            {
                if (entry.Key is string key && entry.Value is string value)
                {
                    values[key] = value;
                }
            }

            return values;
        }
    }
}

/// <summary>Binding source for localized strings.</summary>
public static class Loc
{
    /// <summary>Active localization service. The composition root assigns it before the window opens.</summary>
    public static LocalizationService Current { get; set; } = new();
}
