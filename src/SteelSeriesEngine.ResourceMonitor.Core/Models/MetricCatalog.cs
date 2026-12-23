using SteelSeriesEngine.ResourceMonitor.Core.Localization;

namespace SteelSeriesEngine.ResourceMonitor.Core.Models;

public sealed record MetricDescriptor(
    MetricType Type,
    string Category,
    string ShortLabel,
    PixelIconType Icon,
    bool SupportsPercentageBar,
    bool SupportsHistory)
{
    public string DisplayName => Localizer.Current[$"Metric_{Type}"];
    public override string ToString() => DisplayName;
}

public static class MetricCatalog
{
    public static IReadOnlyList<MetricDescriptor> All { get; } =
    [
        new(MetricType.None, "None", "", PixelIconType.None, false, false),

        // CPU
        new(MetricType.CpuLoad, "CPU", "CPU", PixelIconType.Cpu, true, true),
        new(MetricType.CpuTemp, "CPU", "CPU", PixelIconType.Thermometer, true, true),
        new(MetricType.CpuClock, "CPU", "CLK", PixelIconType.Cpu, false, true),
        new(MetricType.CpuPower, "CPU", "PWR", PixelIconType.Power, false, true),

        // GPU
        new(MetricType.GpuLoad, "GPU", "GPU", PixelIconType.Gpu, true, true),
        new(MetricType.GpuTemp, "GPU", "GPU", PixelIconType.Thermometer, true, true),
        new(MetricType.GpuHotSpotTemp, "GPU", "HOT", PixelIconType.Thermometer, true, true),
        new(MetricType.GpuVramUsed, "GPU", "VRM", PixelIconType.Gpu, false, true),
        new(MetricType.GpuVramPercent, "GPU", "VRM", PixelIconType.Gpu, true, true),
        new(MetricType.GpuPower, "GPU", "GPW", PixelIconType.Power, false, true),
        new(MetricType.GpuFanRpm, "GPU", "FAN", PixelIconType.Fan, false, true),
        new(MetricType.GpuFanPercent, "GPU", "FAN", PixelIconType.Fan, true, true),

        // RAM
        new(MetricType.RamPercent, "Memory", "RAM", PixelIconType.Ram, true, true),
        new(MetricType.RamUsedGb, "Memory", "RAM", PixelIconType.Ram, true, true),
        new(MetricType.RamUsedTotal, "Memory", "RAM", PixelIconType.Ram, true, false),

        // Network
        new(MetricType.NetworkDownload, "Network", "DL", PixelIconType.NetworkDown, false, true),
        new(MetricType.NetworkUpload, "Network", "UL", PixelIconType.NetworkUp, false, true),

        // Storage
        new(MetricType.StorageTemp, "Storage", "SSD", PixelIconType.Storage, true, true),
        new(MetricType.StorageActivity, "Storage", "DSK", PixelIconType.Storage, true, true),
        new(MetricType.StorageFreePercent, "Storage", "FRE", PixelIconType.Storage, true, false),

        // Motherboard / Cooling
        new(MetricType.MotherboardTemp, "Cooling", "MOB", PixelIconType.Thermometer, true, true),
        new(MetricType.FanRpm, "Cooling", "FAN", PixelIconType.Fan, false, true),

        // System
        new(MetricType.ClockTime, "System", "CLK", PixelIconType.Clock, false, false),
        new(MetricType.ClockTimeShort, "System", "CLK", PixelIconType.Clock, false, false),
        new(MetricType.ClockDate, "System", "DAT", PixelIconType.Clock, false, false),
        new(MetricType.BatteryPercent, "System", "BAT", PixelIconType.Battery, true, false),

        // Custom
        new(MetricType.CustomSensor, "Advanced", "SNS", PixelIconType.Cpu, false, true)
    ];

    private static readonly Dictionary<MetricType, MetricDescriptor> ByType = All.ToDictionary(x => x.Type);

    public static MetricDescriptor Get(MetricType type) =>
        ByType.TryGetValue(type, out var desc) ? desc : ByType[MetricType.None];

    public static string GetShortLabel(MetricType type) => Get(type).ShortLabel;
    public static PixelIconType GetIcon(MetricType type) => Get(type).Icon;

    public static int GetRequiredSlotCount(LayoutTemplate layout) => layout switch
    {
        LayoutTemplate.TwoLines => 2,
        LayoutTemplate.ThreeLines => 3,
        LayoutTemplate.Grid2x2 => 4,
        LayoutTemplate.ProgressBars => 3,
        LayoutTemplate.Sparkline => 1,
        LayoutTemplate.HeroSingle => 1,
        _ => 2
    };

    public static string GetLayoutDisplayName(LayoutTemplate layout) => Localizer.Current[$"Layout_{layout}"];
}
