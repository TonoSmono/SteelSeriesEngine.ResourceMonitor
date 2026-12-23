using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.Core.Localization;

/// <summary>
/// Built-in screen names. A preset screen stores one of these keys in <see cref="ScreenConfig.NameKey"/>
/// so its name follows the UI language; a screen without a key has a user-defined name that is never translated.
/// </summary>
public static class ScreenNames
{
    public const string CpuGpu = "CpuGpu";
    public const string RamNetwork = "RamNetwork";
    public const string CpuGraph = "CpuGraph";
    public const string ClockDate = "ClockDate";
    public const string CpuGpuClassic = "CpuGpuClassic";
    public const string Grid2x2 = "Grid2x2";
    public const string LoadBars = "LoadBars";
    public const string GpuGraph = "GpuGraph";

    public static IReadOnlyList<string> Keys { get; } =
        [CpuGpu, RamNetwork, CpuGraph, ClockDate, CpuGpuClassic, Grid2x2, LoadBars, GpuGraph];

    public static string Get(string key) => Localizer.Current[ResourceKey(key)];

    /// <summary>True if the name is still the built-in one for this key, in any supported language.</summary>
    public static bool IsBuiltIn(string key, string name) =>
        Keys.Contains(key) && AppLanguage.Supported.Any(lang => Localizer.Get(ResourceKey(key), lang) == name);

    /// <summary>Finds the key for a name written by versions that only had hard-coded Polish presets.</summary>
    public static string? FindLegacyKey(string? name) =>
        Keys.FirstOrDefault(key => Localizer.Get(ResourceKey(key), "pl") == name);

    /// <summary>Rewrites built-in names in the active language; user-defined names stay untouched.</summary>
    public static void Localize(AppConfig config)
    {
        foreach (var screen in config.Screens)
        {
            if (screen.NameKey is not null)
                screen.Name = Get(screen.NameKey);
        }
    }

    private static string ResourceKey(string key) => $"ScreenName_{key}";
}

/// <summary>Screen name being edited: it follows the UI language until the user types a different one.</summary>
public sealed class EditableScreenName(string text, string? key)
{
    public string Text { get; private set; } = text;
    public string? Key { get; private set; } = key;

    public void Rename(string text)
    {
        if (text == Text) return;
        Text = text;
        Key = null;
    }

    public void Relocalize()
    {
        if (Key is not null)
            Text = ScreenNames.Get(Key);
    }
}
