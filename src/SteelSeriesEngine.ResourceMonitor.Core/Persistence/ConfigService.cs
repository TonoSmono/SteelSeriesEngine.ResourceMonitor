using System.Text.Json;
using System.Text.Json.Serialization;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;
using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.Core.Persistence;

public static class ConfigPresets
{
    public static AppConfig CreateDefault()
    {
        return new AppConfig
        {
            DeviceProfile = OledDeviceProfile.ApexPro_128x40,
            RenderMode = OledRenderMode.Bitmap,
            RefreshIntervalMs = 1000,
            UseGlobalScreenDuration = false,
            GlobalScreenDurationSeconds = 5,
            EnablePixelShift = true,
            PixelShiftIntervalMinutes = 3,
            MinimizeToTrayOnClose = true,
            TemperatureAlert = new TemperatureAlertConfig
            {
                Enabled = true,
                CpuTempThresholdC = 85,
                GpuTempThresholdC = 85,
                FlashInvert = true,
                OverrideActiveScreen = true
            },
            Screens =
            [
                new ScreenConfig
                {
                    Name = ScreenNames.Get(ScreenNames.CpuGpu),
                    NameKey = ScreenNames.CpuGpu,
                    Enabled = true,
                    DurationSeconds = 5,
                    Layout = LayoutTemplate.TwoLines,
                    ShowIcons = true,
                    ShowDividers = true,
                    Slots =
                    [
                        new WidgetSlotConfig
                        {
                            PrimaryMetric = MetricType.CpuLoad,
                            SecondaryMetric = MetricType.CpuTemp,
                            CustomLabel = "CPU",
                            ShowProgressBar = true,
                            ShowIcon = true
                        },
                        new WidgetSlotConfig
                        {
                            PrimaryMetric = MetricType.GpuLoad,
                            SecondaryMetric = MetricType.GpuTemp,
                            CustomLabel = "GPU",
                            ShowProgressBar = true,
                            ShowIcon = true
                        }
                    ]
                },
                new ScreenConfig
                {
                    Name = ScreenNames.Get(ScreenNames.RamNetwork),
                    NameKey = ScreenNames.RamNetwork,
                    Enabled = true,
                    DurationSeconds = 4,
                    Layout = LayoutTemplate.ThreeLines,
                    ShowIcons = true,
                    ShowDividers = false,
                    Slots =
                    [
                        new WidgetSlotConfig
                        {
                            PrimaryMetric = MetricType.RamUsedTotal,
                            SecondaryMetric = MetricType.RamPercent,
                            CustomLabel = "RAM",
                            ShowIcon = true
                        },
                        new WidgetSlotConfig
                        {
                            PrimaryMetric = MetricType.NetworkDownload,
                            CustomLabel = "DL",
                            ShowIcon = true
                        },
                        new WidgetSlotConfig
                        {
                            PrimaryMetric = MetricType.NetworkUpload,
                            CustomLabel = "UL",
                            ShowIcon = true
                        }
                    ]
                },
                new ScreenConfig
                {
                    Name = ScreenNames.Get(ScreenNames.CpuGraph),
                    NameKey = ScreenNames.CpuGraph,
                    Enabled = true,
                    DurationSeconds = 6,
                    Layout = LayoutTemplate.Sparkline,
                    ShowIcons = true,
                    ShowDividers = true,
                    Slots =
                    [
                        new WidgetSlotConfig
                        {
                            PrimaryMetric = MetricType.CpuLoad,
                            SecondaryMetric = MetricType.CpuTemp,
                            CustomLabel = "CPU",
                            ShowIcon = true,
                            SparklineStyle = SparklineStyle.FilledArea
                        }
                    ]
                },
                new ScreenConfig
                {
                    Name = ScreenNames.Get(ScreenNames.ClockDate),
                    NameKey = ScreenNames.ClockDate,
                    Enabled = true,
                    DurationSeconds = 4,
                    Layout = LayoutTemplate.HeroSingle,
                    ShowIcons = false,
                    ShowDividers = true,
                    Slots =
                    [
                        new WidgetSlotConfig
                        {
                            PrimaryMetric = MetricType.ClockTime,
                            SecondaryMetric = MetricType.ClockDate,
                            CustomLabel = "",
                            ShowIcon = false
                        }
                    ]
                }
            ]
        };
    }

    public static List<ScreenConfig> CreateMinimalPresetScreens() =>
    [
        new ScreenConfig
        {
            Name = ScreenNames.Get(ScreenNames.CpuGpuClassic),
            NameKey = ScreenNames.CpuGpuClassic,
            Enabled = true,
            DurationSeconds = 6,
            Layout = LayoutTemplate.TwoLines,
            ShowIcons = true,
            ShowDividers = true,
            Slots =
            [
                new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, SecondaryMetric = MetricType.CpuTemp, CustomLabel = "CPU", ShowProgressBar = false, ShowIcon = true },
                new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, SecondaryMetric = MetricType.GpuTemp, CustomLabel = "GPU", ShowProgressBar = false, ShowIcon = true }
            ]
        }
    ];

    public static List<ScreenConfig> CreateTelemetryGridPresetScreens() =>
    [
        new ScreenConfig
        {
            Name = ScreenNames.Get(ScreenNames.Grid2x2),
            NameKey = ScreenNames.Grid2x2,
            Enabled = true,
            DurationSeconds = 5,
            Layout = LayoutTemplate.Grid2x2,
            ShowIcons = false,
            ShowDividers = true,
            Slots =
            [
                new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, CustomLabel = "CPU" },
                new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, CustomLabel = "GPU" },
                new WidgetSlotConfig { PrimaryMetric = MetricType.CpuTemp, CustomLabel = "CT" },
                new WidgetSlotConfig { PrimaryMetric = MetricType.GpuTemp, CustomLabel = "GT" }
            ]
        },
        new ScreenConfig
        {
            Name = ScreenNames.Get(ScreenNames.LoadBars),
            NameKey = ScreenNames.LoadBars,
            Enabled = true,
            DurationSeconds = 5,
            Layout = LayoutTemplate.ProgressBars,
            ShowIcons = false,
            ShowDividers = false,
            Slots =
            [
                new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, CustomLabel = "CPU", ShowProgressBar = true },
                new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, CustomLabel = "GPU", ShowProgressBar = true },
                new WidgetSlotConfig { PrimaryMetric = MetricType.RamPercent, CustomLabel = "RAM", ShowProgressBar = true }
            ]
        },
        new ScreenConfig
        {
            Name = ScreenNames.Get(ScreenNames.GpuGraph),
            NameKey = ScreenNames.GpuGraph,
            Enabled = true,
            DurationSeconds = 6,
            Layout = LayoutTemplate.Sparkline,
            ShowIcons = true,
            ShowDividers = true,
            Slots =
            [
                new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, SecondaryMetric = MetricType.GpuTemp, CustomLabel = "GPU", SparklineStyle = SparklineStyle.Bars }
            ]
        }
    ];
}

public sealed class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ConfigFilePath { get; }

    public ConfigService(string? customPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customPath))
        {
            ConfigFilePath = customPath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            ConfigFilePath = Path.Combine(appData, "SteelSeriesEngine.ResourceMonitor", "config.json");

            // One-time seamless migration from legacy folder if present
            string legacyPath = Path.Combine(appData, "SteelSeries.SysMonitor", "config.json");
            if (!File.Exists(ConfigFilePath) && File.Exists(legacyPath))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ConfigFilePath)!);
                    File.Copy(legacyPath, ConfigFilePath);
                }
                catch
                {
                    // Ignore migration I/O issues
                }
            }
        }
    }

    public AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigFilePath))
            {
                var defaults = ConfigPresets.CreateDefault();
                Save(defaults);
                return defaults;
            }

            string json = File.ReadAllText(ConfigFilePath);
            var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            if (loaded is null)
                return ConfigPresets.CreateDefault();

            Migrate(loaded);
            Normalize(loaded);
            return loaded;
        }
        catch
        {
            return ConfigPresets.CreateDefault();
        }
    }

    public void Save(AppConfig config)
    {
        Normalize(config);
        string? dir = Path.GetDirectoryName(ConfigFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(ConfigFilePath, json);
    }

    public void ExportTo(AppConfig config, string destinationPath)
    {
        Normalize(config);
        string json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(destinationPath, json);
    }

    public AppConfig ImportFrom(string sourcePath)
    {
        string json = File.ReadAllText(sourcePath);
        var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions)
                     ?? throw new InvalidDataException(Localizer.Current["Dialog_InvalidConfig"]);
        Migrate(loaded);
        Normalize(loaded);
        return loaded;
    }

    /// <summary>
    /// Configs older than version 2 store preset names as plain Polish text. Tag exact matches once,
    /// so they follow the UI language; every other name is treated as user-defined.
    /// </summary>
    private static void Migrate(AppConfig config)
    {
        if (config.ConfigVersion >= 2 || config.Screens is null) return;

        foreach (var screen in config.Screens)
            screen.NameKey ??= ScreenNames.FindLegacyKey(screen.Name);
    }

    public static void Normalize(AppConfig config)
    {
        config.ConfigVersion = AppConfig.CurrentVersion;
        config.Language = AppLanguage.Normalize(config.Language);
        config.RefreshIntervalMs = Math.Clamp(config.RefreshIntervalMs, 250, 5000);
        config.GlobalScreenDurationSeconds = Math.Clamp(config.GlobalScreenDurationSeconds, 1, 300);
        config.PixelShiftIntervalMinutes = Math.Clamp(config.PixelShiftIntervalMinutes, 1, 60);
        config.TemperatureAlert ??= new TemperatureAlertConfig();
        config.TemperatureAlert.CpuTempThresholdC = Math.Clamp(config.TemperatureAlert.CpuTempThresholdC, 40, 115);
        config.TemperatureAlert.GpuTempThresholdC = Math.Clamp(config.TemperatureAlert.GpuTempThresholdC, 40, 115);

        if (config.Screens is null || config.Screens.Count == 0)
            config.Screens = ConfigPresets.CreateDefault().Screens;

        foreach (var screen in config.Screens)
        {
            screen.Id = string.IsNullOrWhiteSpace(screen.Id) ? Guid.NewGuid().ToString("N") : screen.Id;
            screen.Name = string.IsNullOrWhiteSpace(screen.Name) ? Localizer.Current["Screen_Fallback"] : screen.Name;
            if (screen.NameKey is not null && !ScreenNames.IsBuiltIn(screen.NameKey, screen.Name))
                screen.NameKey = null;
            screen.DurationSeconds = Math.Clamp(screen.DurationSeconds, 1, 300);
            screen.Slots ??= [];

            int required = MetricCatalog.GetRequiredSlotCount(screen.Layout);
            while (screen.Slots.Count < required)
                screen.Slots.Add(new WidgetSlotConfig { PrimaryMetric = MetricType.None });
        }
    }
}
