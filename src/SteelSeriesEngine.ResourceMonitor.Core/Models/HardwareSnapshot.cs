namespace SteelSeriesEngine.ResourceMonitor.Core.Models;

public sealed record SensorInfo(
    string Identifier,
    string HardwareName,
    string HardwareType,
    string SensorName,
    string SensorType,
    float? Value,
    string Unit);

public enum AlertKind
{
    None = 0,
    CpuAndGpu,
    Cpu,
    Gpu,
    Test
}

/// <remarks>Title and Detail are drawn on the OLED and stay Latin; the window shows a translation based on Kind.</remarks>
public sealed record AlertStatus(
    bool IsActive,
    string Title,
    string Detail,
    double CurrentTempC,
    double ThresholdC,
    AlertKind Kind = AlertKind.None);

public sealed class HardwareSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;

    // CPU
    public float? CpuLoadPercent { get; init; }
    public float? CpuTempC { get; init; }
    public float? CpuClockMhz { get; init; }
    public float? CpuPowerWatts { get; init; }

    // GPU
    public string? GpuName { get; init; }
    public float? GpuLoadPercent { get; init; }
    public float? GpuTempC { get; init; }
    public float? GpuHotSpotTempC { get; init; }
    public float? GpuVramUsedMb { get; init; }
    public float? GpuVramTotalMb { get; init; }
    public float? GpuVramPercent { get; init; }
    public float? GpuPowerWatts { get; init; }
    public float? GpuFanRpm { get; init; }
    public float? GpuFanPercent { get; init; }

    // RAM
    public float? RamPercent { get; init; }
    public float? RamUsedGb { get; init; }
    public float? RamAvailableGb { get; init; }
    public float? RamTotalGb => (RamUsedGb.HasValue && RamAvailableGb.HasValue)
        ? RamUsedGb.Value + RamAvailableGb.Value
        : null;

    // Network (bytes/sec)
    public float? NetworkDownloadBytesPerSec { get; init; }
    public float? NetworkUploadBytesPerSec { get; init; }
    public string? ActiveNetworkInterface { get; init; }

    // Storage
    public float? StorageTempC { get; init; }
    public float? StorageActivityPercent { get; init; }
    public float? StorageFreePercent { get; init; }
    public string? ActiveStorageDrive { get; init; }

    // Motherboard / Fans
    public float? MotherboardTempC { get; init; }
    public float? PrimaryFanRpm { get; init; }

    // Battery
    public float? BatteryPercent { get; init; }

    // Full catalog
    public IReadOnlyList<SensorInfo> AllSensors { get; init; } = [];
    public IReadOnlyList<string> GpuDevices { get; init; } = [];
    public IReadOnlyList<string> NetworkInterfaces { get; init; } = [];
    public IReadOnlyList<string> StorageDrives { get; init; } = [];

    public SensorInfo? FindSensor(string? identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
            return null;
        return AllSensors.FirstOrDefault(s =>
            string.Equals(s.Identifier, identifier, StringComparison.OrdinalIgnoreCase));
    }

    public AlertStatus EvaluateTemperatureAlert(TemperatureAlertConfig alertConfig)
    {
        if (!alertConfig.Enabled)
            return new AlertStatus(false, string.Empty, string.Empty, 0, 0);

        bool cpuHot = CpuTempC.HasValue && CpuTempC.Value >= alertConfig.CpuTempThresholdC;
        bool gpuHot = GpuTempC.HasValue && GpuTempC.Value >= alertConfig.GpuTempThresholdC;

        if (cpuHot && gpuHot)
        {
            double maxTemp = Math.Max(CpuTempC!.Value, GpuTempC!.Value);
            return new AlertStatus(
                true,
                "TEMP ALERT!",
                $"CPU {CpuTempC.Value:0}C  GPU {GpuTempC.Value:0}C",
                maxTemp,
                Math.Min(alertConfig.CpuTempThresholdC, alertConfig.GpuTempThresholdC),
                AlertKind.CpuAndGpu);
        }

        if (cpuHot)
        {
            return new AlertStatus(
                true,
                "CPU HOT!",
                $"CPU {CpuTempC!.Value:0}C (>{alertConfig.CpuTempThresholdC:0}C)",
                CpuTempC.Value,
                alertConfig.CpuTempThresholdC,
                AlertKind.Cpu);
        }

        if (gpuHot)
        {
            return new AlertStatus(
                true,
                "GPU HOT!",
                $"GPU {GpuTempC!.Value:0}C (>{alertConfig.GpuTempThresholdC:0}C)",
                GpuTempC.Value,
                alertConfig.GpuTempThresholdC,
                AlertKind.Gpu);
        }

        return new AlertStatus(false, string.Empty, string.Empty, 0, 0);
    }
}
