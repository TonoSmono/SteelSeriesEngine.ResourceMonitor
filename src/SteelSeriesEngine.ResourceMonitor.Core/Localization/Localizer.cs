using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace SteelSeriesEngine.ResourceMonitor.Core.Localization;

/// <summary>
/// Looks up UI strings in Strings*.resx and notifies bindings when the language changes at runtime.
/// OLED output intentionally does not use this class: the pixel font only contains Latin glyphs.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    public static ResourceManager Resources { get; } =
        new("SteelSeriesEngine.ResourceMonitor.Core.Localization.Strings", typeof(Localizer).Assembly);

    /// <summary>Application-wide instance used by the UI.</summary>
    public static Localizer Current { get; } = new();

    private volatile CultureInfo _culture;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    public Localizer(string? language = null)
    {
        _culture = CultureInfo.GetCultureInfo(AppLanguage.Resolve(language));
    }

    /// <summary>Active language code, always one of <see cref="AppLanguage.Supported"/>.</summary>
    public string Language => _culture.Name;

    public string this[string key] => Get(key, _culture);

    public string Format(string key, params object?[] args) => string.Format(_culture, this[key], args);

    /// <summary>Switches the language. Null or an unknown code selects the system language.</summary>
    public void SetLanguage(string? language)
    {
        string resolved = AppLanguage.Resolve(language);
        if (resolved == Language) return;

        _culture = CultureInfo.GetCultureInfo(resolved);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        LanguageChanged?.Invoke();
    }

    /// <summary>Returns the string in a specific language, regardless of the active one.</summary>
    public static string Get(string key, string language) => Get(key, CultureInfo.GetCultureInfo(language));

    private static string Get(string key, CultureInfo culture) => Resources.GetString(key, culture) ?? key;
}

/// <summary>A message kept as key + argument, so it can be shown again after a language change.</summary>
public sealed record LocalizedText(string Key, string? Arg = null)
{
    public override string ToString() => Arg is null
        ? Localizer.Current[Key]
        : Localizer.Current.Format(Key, Arg);
}
