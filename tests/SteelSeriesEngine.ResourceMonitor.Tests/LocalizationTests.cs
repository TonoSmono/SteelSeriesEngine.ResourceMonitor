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

    [Fact]
    public void EveryEnumOptionAndPresetNameHasAString()
    {
        var keys = LoadStrings("en").Keys.ToHashSet();
        var required = Enum.GetValues<MetricType>().Select(v => $"Metric_{v}")
            .Concat(Enum.GetValues<LayoutTemplate>().Select(v => $"Layout_{v}"))
            .Concat(Enum.GetValues<SparklineStyle>().Select(v => $"SparklineStyle_{v}"))
            .Concat(Enum.GetValues<OledRenderMode>().Select(v => $"RenderMode_{v}"))
            .Concat(Enum.GetValues<TemperatureUnit>().Select(v => $"TemperatureUnit_{v}"))
            .Concat(Enum.GetValues<AlertKind>().Where(v => v != AlertKind.None).Select(v => $"Alert_{v}"))
            .Concat(ScreenNames.Keys.Select(k => $"ScreenName_{k}"));

        Assert.DoesNotContain(required, key => !keys.Contains(key));
    }

    [Fact]
    public void EveryKeyUsedInXamlHasAString()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && root.GetFiles("*.sln").Length == 0)
            root = root.Parent;
        Assert.NotNull(root);

        string xaml = File.ReadAllText(Path.Combine(root!.FullName, "src", "SteelSeriesEngine.ResourceMonitor.App", "MainWindow.xaml"));
        var used = Regex.Matches(xaml, @"\{loc:Loc (\w+)\}").Select(m => m.Groups[1].Value).ToHashSet();
        var keys = LoadStrings("en").Keys.ToHashSet();

        Assert.NotEmpty(used);
        Assert.DoesNotContain(used, key => !keys.Contains(key));
    }

    [Fact]
    public void LegacyConfig_PresetNamesFollowLanguageButUserNamesDoNot()
    {
        const string legacy = """
            { "configVersion": 1, "screens": [
              { "id": "a", "name": "Wykres CPU", "layout": "Sparkline" },
              { "id": "b", "name": "Mój ekran", "layout": "HeroSingle" } ] }
            """;

        WithTempConfig(legacy, service => WithCurrentLanguage("uk", () =>
        {
            var loaded = service.Load();
            ScreenNames.Localize(loaded);

            Assert.Equal(["Графік CPU", "Mój ekran"], loaded.Screens.Select(s => s.Name));
            Assert.Equal([ScreenNames.CpuGraph, null], loaded.Screens.Select(s => s.NameKey));
            Assert.Equal(LayoutTemplate.Sparkline, loaded.Screens[0].Layout);
        }));
    }

    [Fact]
    public void CurrentConfig_NameTypedByUserIsNotTaggedAsPreset()
    {
        // The user retyped a preset name on purpose, or edited the name in the file by hand.
        const string json = """
            { "configVersion": 2, "screens": [
              { "id": "a", "name": "Wykres CPU" },
              { "id": "b", "name": "My graph", "nameKey": "CpuGraph" } ] }
            """;

        WithTempConfig(json, service =>
        {
            var loaded = service.Load();
            Assert.All(loaded.Screens, s => Assert.Null(s.NameKey));
            Assert.Equal(["Wykres CPU", "My graph"], loaded.Screens.Select(s => s.Name));
        });
    }

    [Fact]
    public void RenamedPresetScreen_StopsFollowingLanguage()
    {
        WithCurrentLanguage("pl", () =>
        {
            var name = new EditableScreenName("Wykres CPU", ScreenNames.CpuGraph);

            Localizer.Current.SetLanguage("en");
            name.Relocalize();
            Assert.Equal("CPU Graph", name.Text);

            name.Rename("Mine");
            Localizer.Current.SetLanguage("uk");
            name.Relocalize();
            Assert.Equal("Mine", name.Text);
            Assert.Null(name.Key);
        });
    }

    [Fact]
    public void OledTextStaysAsciiInUkrainian()
    {
        WithCurrentLanguage("uk", () =>
        {
            var alerts = new TemperatureAlertConfig { CpuTempThresholdC = 80, GpuTempThresholdC = 80 };
            var texts = new[] { (90f, 90f), (90f, 50f), (50f, 90f) }
                .Select(t => new HardwareSnapshot { CpuTempC = t.Item1, GpuTempC = t.Item2 }.EvaluateTemperatureAlert(alerts))
                .SelectMany(a => new[] { a.Title, a.Detail })
                .Concat(MetricCatalog.All.Select(m => m.ShortLabel))
                .Concat(ConfigPresets.CreateDefault().Screens.SelectMany(s => s.Slots).Select(s => s.EffectiveLabel));

            Assert.All(texts, text => Assert.True(text.All(char.IsAscii), text));
        });
    }

    private static void WithCurrentLanguage(string language, Action test)
    {
        string previous = Localizer.Current.Language;
        Localizer.Current.SetLanguage(language);
        try { test(); }
        finally { Localizer.Current.SetLanguage(previous); }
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
