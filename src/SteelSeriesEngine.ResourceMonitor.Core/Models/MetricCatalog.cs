namespace SteelSeriesEngine.ResourceMonitor.Core.Models;

public sealed record MetricDescriptor(
    MetricType Type,
    string Category,
    string DisplayName,
    string ShortLabel,
    PixelIconType Icon,
    bool SupportsPercentageBar,
    bool SupportsHistory)
{
    public override string ToString() => DisplayName;
}

public static class MetricCatalog
{
    public static IReadOnlyList<MetricDescriptor> All { get; } =
    [
        new(MetricType.None, "Brak", "— Brak —", "", PixelIconType.None, false, false),

        // CPU
        new(MetricType.CpuLoad, "CPU", "CPU — Obciążenie (%)", "CPU", PixelIconType.Cpu, true, true),
        new(MetricType.CpuTemp, "CPU", "CPU — Temperatura", "CPU", PixelIconType.Thermometer, true, true),
        new(MetricType.CpuClock, "CPU", "CPU — Taktowanie (GHz)", "CLK", PixelIconType.Cpu, false, true),
        new(MetricType.CpuPower, "CPU", "CPU — Pobór mocy (W)", "PWR", PixelIconType.Power, false, true),

        // GPU
        new(MetricType.GpuLoad, "GPU", "GPU — Obciążenie (%)", "GPU", PixelIconType.Gpu, true, true),
        new(MetricType.GpuTemp, "GPU", "GPU — Temperatura rdzenia", "GPU", PixelIconType.Thermometer, true, true),
        new(MetricType.GpuHotSpotTemp, "GPU", "GPU — Temperatura HotSpot", "HOT", PixelIconType.Thermometer, true, true),
        new(MetricType.GpuVramUsed, "GPU", "GPU — Użycie VRAM (GB)", "VRM", PixelIconType.Gpu, false, true),
        new(MetricType.GpuVramPercent, "GPU", "GPU — Użycie VRAM (%)", "VRM", PixelIconType.Gpu, true, true),
        new(MetricType.GpuPower, "GPU", "GPU — Pobór mocy (W)", "GPW", PixelIconType.Power, false, true),
        new(MetricType.GpuFanRpm, "GPU", "GPU — Wentylator (RPM)", "FAN", PixelIconType.Fan, false, true),
        new(MetricType.GpuFanPercent, "GPU", "GPU — Wentylator (%)", "FAN", PixelIconType.Fan, true, true),

        // RAM
        new(MetricType.RamPercent, "Pamięć RAM", "RAM — Użycie (%)", "RAM", PixelIconType.Ram, true, true),
        new(MetricType.RamUsedGb, "Pamięć RAM", "RAM — Użyte (GB)", "RAM", PixelIconType.Ram, true, true),
        new(MetricType.RamUsedTotal, "Pamięć RAM", "RAM — Użyte / Całkowite (GB)", "RAM", PixelIconType.Ram, true, false),

        // Network
        new(MetricType.NetworkDownload, "Sieć", "Sieć — Pobieranie (DL)", "DL", PixelIconType.NetworkDown, false, true),
        new(MetricType.NetworkUpload, "Sieć", "Sieć — Wysyłanie (UL)", "UL", PixelIconType.NetworkUp, false, true),

        // Storage
        new(MetricType.StorageTemp, "Dyski", "Dysk — Temperatura", "SSD", PixelIconType.Storage, true, true),
        new(MetricType.StorageActivity, "Dyski", "Dysk — Aktywność (%)", "DSK", PixelIconType.Storage, true, true),
        new(MetricType.StorageFreePercent, "Dyski", "Dysk — Wolne miejsce (%)", "FRE", PixelIconType.Storage, true, false),

        // Motherboard / Cooling
        new(MetricType.MotherboardTemp, "Płyta / Chłodzenie", "Płyta główna — Temperatura", "MOB", PixelIconType.Thermometer, true, true),
        new(MetricType.FanRpm, "Płyta / Chłodzenie", "Wentylator — Obroty (RPM)", "FAN", PixelIconType.Fan, false, true),

        // System
        new(MetricType.ClockTime, "System", "Zegar (HH:mm:ss)", "CLK", PixelIconType.Clock, false, false),
        new(MetricType.ClockTimeShort, "System", "Zegar (HH:mm)", "CLK", PixelIconType.Clock, false, false),
        new(MetricType.ClockDate, "System", "Data (dd.MM.yyyy)", "DAT", PixelIconType.Clock, false, false),
        new(MetricType.BatteryPercent, "System", "Bateria (%)", "BAT", PixelIconType.Battery, true, false),

        // Custom
        new(MetricType.CustomSensor, "Zaawansowane", "Własny sensor (LHM)", "SNS", PixelIconType.Cpu, false, true)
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

    public static string GetLayoutDisplayName(LayoutTemplate layout) => layout switch
    {
        LayoutTemplate.TwoLines => "2 linie (Klasyczny)",
        LayoutTemplate.ThreeLines => "3 linie (Kompaktowy)",
        LayoutTemplate.Grid2x2 => "Siatka 2x2 (4 kafelki)",
        LayoutTemplate.ProgressBars => "Paski postępu (do 3)",
        LayoutTemplate.Sparkline => "Wykres historii (Sparkline)",
        LayoutTemplate.HeroSingle => "Duża wartość / Zegar (Hero)",
        _ => layout.ToString()
    };
}
