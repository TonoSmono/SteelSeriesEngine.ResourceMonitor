using System.Text.Json.Serialization;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;

namespace SteelSeriesEngine.ResourceMonitor.Core.Models;

public sealed class AppConfig
{
    /// <summary>Version 2 added <see cref="Language"/> and <see cref="ScreenConfig.NameKey"/>.</summary>
    public const int CurrentVersion = 2;

    public int ConfigVersion { get; set; } = 1;

    /// <summary>UI language code ("uk", "en", "pl"); null follows the system language.</summary>
    public string? Language { get; set; }

    public OledDeviceProfile DeviceProfile { get; set; } = OledDeviceProfile.ApexPro_128x40;
    public OledRenderMode RenderMode { get; set; } = OledRenderMode.Bitmap;
    public int RefreshIntervalMs { get; set; } = 1000;
    public bool UseGlobalScreenDuration { get; set; } = false;
    public int GlobalScreenDurationSeconds { get; set; } = 5;
    public TemperatureUnit TemperatureUnit { get; set; } = TemperatureUnit.Celsius;
    public NetworkSpeedUnit NetworkSpeedUnit { get; set; } = NetworkSpeedUnit.BytesPerSecond;
    public string? SelectedGpuName { get; set; }
    public string? SelectedNetworkInterface { get; set; }
    public string? SelectedStorageDrive { get; set; }
    public bool EnablePixelShift { get; set; } = true;
    public int PixelShiftIntervalMinutes { get; set; } = 3;
    public bool StartMinimizedToTray { get; set; } = false;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public TemperatureAlertConfig TemperatureAlert { get; set; } = new();
    public List<ScreenConfig> Screens { get; set; } = [];
}

public sealed class ScreenConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = Localizer.Current["Screen_New"];

    /// <summary>Key from <see cref="ScreenNames"/> while the name is a built-in one; null for user-defined names.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NameKey { get; set; }

    public bool Enabled { get; set; } = true;
    public int DurationSeconds { get; set; } = 5;
    public LayoutTemplate Layout { get; set; } = LayoutTemplate.TwoLines;
    public bool ShowIcons { get; set; } = true;
    public bool ShowDividers { get; set; } = true;
    public bool InvertColors { get; set; } = false;
    public List<WidgetSlotConfig> Slots { get; set; } = [];

    public ScreenConfig Clone() => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        Name = Localizer.Current.Format("Screen_Copy", Name),
        Enabled = Enabled,
        DurationSeconds = DurationSeconds,
        Layout = Layout,
        ShowIcons = ShowIcons,
        ShowDividers = ShowDividers,
        InvertColors = InvertColors,
        Slots = Slots.Select(s => s.Clone()).ToList()
    };
}

public sealed class WidgetSlotConfig
{
    public MetricType PrimaryMetric { get; set; } = MetricType.CpuLoad;
    public MetricType SecondaryMetric { get; set; } = MetricType.None;
    public string? CustomLabel { get; set; }
    public string? CustomSensorId { get; set; }
    public bool ShowProgressBar { get; set; } = false;
    public bool ShowIcon { get; set; } = true;
    public int DecimalPlaces { get; set; } = 0;
    public SparklineStyle SparklineStyle { get; set; } = SparklineStyle.FilledArea;

    [JsonIgnore]
    public string EffectiveLabel => string.IsNullOrWhiteSpace(CustomLabel)
        ? MetricCatalog.GetShortLabel(PrimaryMetric)
        : CustomLabel.Trim();

    public WidgetSlotConfig Clone() => new()
    {
        PrimaryMetric = PrimaryMetric,
        SecondaryMetric = SecondaryMetric,
        CustomLabel = CustomLabel,
        CustomSensorId = CustomSensorId,
        ShowProgressBar = ShowProgressBar,
        ShowIcon = ShowIcon,
        DecimalPlaces = DecimalPlaces,
        SparklineStyle = SparklineStyle
    };
}

public sealed class TemperatureAlertConfig
{
    public bool Enabled { get; set; } = true;
    public double CpuTempThresholdC { get; set; } = 85;
    public double GpuTempThresholdC { get; set; } = 85;
    public bool FlashInvert { get; set; } = true;
    public bool OverrideActiveScreen { get; set; } = true;
}

public readonly record struct OledDeviceSpec(
    OledDeviceProfile Profile,
    string DisplayName,
    string DeviceType,
    int Width,
    int Height)
{
    public string FrameKey => $"image-data-{Width}x{Height}";
    public int ByteLength => (Width * Height + 7) / 8;
    public override string ToString() => DisplayName;

    public static OledDeviceSpec FromProfile(OledDeviceProfile profile) => profile switch
    {
        OledDeviceProfile.ApexPro_128x40 => new(profile, "Apex Pro / Apex 7 / Apex 5 (128x40)", "screened-128x40", 128, 40),
        OledDeviceProfile.ArctisNovaPro_128x48 => new(profile, "Arctis Nova Pro DAC (128x48)", "screened-128x48", 128, 48),
        OledDeviceProfile.ArctisPro_128x52 => new(profile, "Arctis Pro Wireless / GameDAC (128x52)", "screened-128x52", 128, 52),
        OledDeviceProfile.Rival700_128x36 => new(profile, "Rival 700 / 710 (128x36)", "screened-128x36", 128, 36),
        _ => new(OledDeviceProfile.ApexPro_128x40, "Apex Pro / Apex 7 / Apex 5 (128x40)", "screened-128x40", 128, 40)
    };

    public static IReadOnlyList<OledDeviceSpec> All { get; } =
    [
        FromProfile(OledDeviceProfile.ApexPro_128x40),
        FromProfile(OledDeviceProfile.ArctisNovaPro_128x48),
        FromProfile(OledDeviceProfile.ArctisPro_128x52),
        FromProfile(OledDeviceProfile.Rival700_128x36)
    ];
}
