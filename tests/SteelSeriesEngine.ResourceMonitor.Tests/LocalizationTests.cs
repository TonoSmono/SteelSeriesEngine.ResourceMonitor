using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;
using SteelSeriesEngine.ResourceMonitor.Core.Models;
using SteelSeriesEngine.ResourceMonitor.Core.Persistence;
using Xunit;

namespace SteelSeriesEngine.ResourceMonitor.Tests;

public sealed class LocalizationTests
{
    [Theory]
    [InlineData("uk")]
    [InlineData("pl")]
    public void AllLanguages_HaveSameKeysAndPlaceholders(string language)
    {
        var english = LoadStrings("en");
        var translated = LoadStrings(language);

        Assert.NotEmpty(english);
        Assert.Equal(english.Keys.Order(), translated.Keys.Order());
        foreach (var (key, text) in english)
        {
            Assert.False(string.IsNullOrWhiteSpace(translated[key]), $"{language}: '{key}' is empty");
            Assert.True(Placeholders(text).SetEquals(Placeholders(translated[key])), $"{language}: placeholders differ in '{key}'");
        }
    }

    [Theory]
    [InlineData(null, "uk-UA", "uk")]
    [InlineData(null, "pl-PL", "pl")]
    [InlineData(null, "en-US", "en")]
    [InlineData(null, "de-DE", "en")]
    [InlineData("pl", "uk-UA", "pl")]
    [InlineData("UK", "en-US", "uk")]
    [InlineData("xx", "pl-PL", "pl")]
    public void Resolve_PrefersChoiceThenSystemThenEnglish(string? configured, string system, string expected) =>
        Assert.Equal(expected, AppLanguage.Resolve(configured, CultureInfo.GetCultureInfo(system)));

    [Fact]
    public void SetLanguage_ChangesStringsAndNotifiesBindings()
    {
        var localizer = new Localizer("en");
        var changed = new List<string?>();
        localizer.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.Equal("Settings", localizer["Tab_Settings"]);
        localizer.SetLanguage("uk");

        Assert.Equal("Налаштування", localizer["Tab_Settings"]);
        Assert.Contains("Item[]", changed);
    }

    [Theory]
    [InlineData("""{ "refreshIntervalMs": 750 }""", null)]
    [InlineData("""{ "refreshIntervalMs": 750, "language": "xx" }""", null)]
    [InlineData("""{ "refreshIntervalMs": 750, "language": "pl" }""", "pl")]
    public void Config_LanguageIsOptionalAndNeverDiscardsOtherSettings(string json, string? expected)
    {
        WithTempConfig(json, service =>
        {
            var loaded = service.Load();
            Assert.Equal(expected, loaded.Language);
            Assert.Equal(750, loaded.RefreshIntervalMs);
        });
    }

    [Fact]
    public void Config_LanguageSurvivesSaveAndLoad()
    {
        WithTempConfig("{}", service =>
        {
            service.Save(new AppConfig { Language = "uk" });
            Assert.Equal("uk", service.Load().Language);
        });
    }

    private static void WithTempConfig(string json, Action<ConfigService> test)
    {
        string path = Path.Combine(Path.GetTempPath(), $"ss_loc_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, json);
            test(new ConfigService(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // English is the neutral resource set; tryParents: false keeps fallback from hiding missing files.
    private static Dictionary<string, string> LoadStrings(string language)
    {
        var culture = language == AppLanguage.Fallback ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language);
        var set = Localizer.Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        Assert.NotNull(set);
        return set!.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
    }

    private static HashSet<string> Placeholders(string text) =>
        Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).ToHashSet();
}
