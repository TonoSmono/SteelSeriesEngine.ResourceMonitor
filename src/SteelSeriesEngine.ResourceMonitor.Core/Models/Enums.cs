namespace SteelSeriesEngine.ResourceMonitor.Core.Models;

public enum MetricType
{
    None = 0,

    // CPU
    CpuLoad,
    CpuTemp,
    CpuClock,
    CpuPower,

    // GPU
    GpuLoad,
    GpuTemp,
    GpuHotSpotTemp,
    GpuVramUsed,
    GpuVramPercent,
    GpuPower,
    GpuFanRpm,
    GpuFanPercent,

    // Memory
    RamPercent,
    RamUsedGb,
    RamUsedTotal,

    // Network
    NetworkDownload,
    NetworkUpload,

    // Storage
    StorageTemp,
    StorageActivity,
    StorageFreePercent,

    // Motherboard / Cooling
    MotherboardTemp,
    FanRpm,

    // System
    ClockTime,
    ClockTimeShort,
    ClockDate,
    BatteryPercent,

    // Advanced
    CustomSensor
}

public enum LayoutTemplate
{
    TwoLines = 0,
    ThreeLines = 1,
    Grid2x2 = 2,
    ProgressBars = 3,
    Sparkline = 4,
    HeroSingle = 5
}

public enum SparklineStyle
{
    FilledArea = 0,
    Line = 1,
    Bars = 2
}

public enum OledDeviceProfile
{
    ApexPro_128x40 = 0,
    ArctisNovaPro_128x48 = 1,
    ArctisPro_128x52 = 2,
    Rival700_128x36 = 3
}

public enum OledRenderMode
{
    Bitmap = 0,
    TextFallback = 1
}

public enum TemperatureUnit
{
    Celsius = 0,
    Fahrenheit = 1
}

public enum NetworkSpeedUnit
{
    BytesPerSecond = 0,
    BitsPerSecond = 1
}

public enum PixelIconType
{
    None = 0,
    Cpu,
    Gpu,
    Ram,
    Thermometer,
    NetworkDown,
    NetworkUp,
    Storage,
    Fan,
    Clock,
    Battery,
    Alert,
    Power
}
