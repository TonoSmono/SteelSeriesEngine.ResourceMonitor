using System.Globalization;

namespace SteelSeriesEngine.ResourceMonitor.Core.Localization;

/// <summary>Supported UI languages, identified by two-letter ISO codes.</summary>
public static class AppLanguage
{
    public const string Fallback = "en";

    public static IReadOnlyList<string> Supported { get; } = ["uk", "en", "pl"];

    /// <summary>Returns a supported code, or null (= follow the system) for missing and unknown values.</summary>
    public static string? Normalize(string? code)
    {
        string? trimmed = code?.Trim().ToLowerInvariant();
        return trimmed is not null && Supported.Contains(trimmed) ? trimmed : null;
    }

    /// <summary>Resolves the configured language: explicit choice, then system language, then English.</summary>
    public static string Resolve(string? configured, CultureInfo? systemCulture = null) =>
        Normalize(configured)
        ?? Normalize((systemCulture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName)
        ?? Fallback;
}
