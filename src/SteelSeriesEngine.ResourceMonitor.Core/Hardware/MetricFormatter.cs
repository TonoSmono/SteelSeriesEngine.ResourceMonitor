using System.Globalization;
using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.Core.Hardware;

public readonly record struct FormattedMetric(
    string Text,
    double? NumericValue,
    double? ProgressPercent);

public static class MetricFormatter
{
    // Values that fill a progress bar and, unless exceeded, the height of a graph
    private const double MaxTempC = 100, MaxHotSpotTempC = 110, MaxStorageTempC = 80, MaxMotherboardTempC = 80;
    private const double MaxCpuGhz = 6, MaxFanRpm = 3000;

    // No bar is drawn for power: typical limits, used by graphs only
    private const double MaxCpuWatts = 150, MaxGpuWatts = 300;

    public static FormattedMetric Resolve(
        HardwareSnapshot snapshot,
        MetricType metric,
        AppConfig config,
        string? customSensorId = null,
        int decimalPlaces = 0,
        bool compact = false)
    {
        int decimals = Math.Clamp(decimalPlaces, 0, 2);
        string numFmt = decimals == 0 ? "0" : "0." + new string('0', decimals);
        var inv = CultureInfo.InvariantCulture;

        switch (metric)
        {
            case MetricType.None:
                return new(string.Empty, null, null);

            case MetricType.CpuLoad:
                return FormatPercent(snapshot.CpuLoadPercent, numFmt);

            case MetricType.CpuTemp:
                return FormatTemperature(snapshot.CpuTempC, config.TemperatureUnit, numFmt, MaxTempC);

            case MetricType.CpuClock:
                if (!snapshot.CpuClockMhz.HasValue) return Missing();
                double ghz = snapshot.CpuClockMhz.Value / 1000.0;
                return new(
                    compact ? $"{ghz.ToString("0.0", inv)}G" : $"{ghz.ToString("0.00", inv)}GHz",
                    ghz,
                    Math.Clamp(ghz / MaxCpuGhz * 100.0, 0, 100));

            case MetricType.CpuPower:
                return FormatWatts(snapshot.CpuPowerWatts, numFmt);

            case MetricType.GpuLoad:
                return FormatPercent(snapshot.GpuLoadPercent, numFmt);

            case MetricType.GpuTemp:
                return FormatTemperature(snapshot.GpuTempC, config.TemperatureUnit, numFmt, MaxTempC);

            case MetricType.GpuHotSpotTemp:
                return FormatTemperature(snapshot.GpuHotSpotTempC, config.TemperatureUnit, numFmt, MaxHotSpotTempC);

            case MetricType.GpuVramUsed:
                if (!snapshot.GpuVramUsedMb.HasValue) return Missing();
                double vramGb = snapshot.GpuVramUsedMb.Value / 1024.0;
                double? vramPct = snapshot.GpuVramPercent;
                return new(
                    $"{vramGb.ToString(decimals == 0 ? "0.0" : numFmt, inv)}GB",
                    vramGb,
                    vramPct);

            case MetricType.GpuVramPercent:
                return FormatPercent(snapshot.GpuVramPercent, numFmt);

            case MetricType.GpuPower:
                return FormatWatts(snapshot.GpuPowerWatts, numFmt);

            case MetricType.GpuFanRpm:
                return FormatRpm(snapshot.GpuFanRpm, compact);

            case MetricType.GpuFanPercent:
                return FormatPercent(snapshot.GpuFanPercent, numFmt);

            case MetricType.RamPercent:
                return FormatPercent(snapshot.RamPercent, numFmt);

            case MetricType.RamUsedGb:
                if (!snapshot.RamUsedGb.HasValue) return Missing();
                return new(
                    $"{snapshot.RamUsedGb.Value.ToString(decimals == 0 ? "0.0" : numFmt, inv)}GB",
                    snapshot.RamUsedGb.Value,
                    snapshot.RamPercent);

            case MetricType.RamUsedTotal:
                if (!snapshot.RamUsedGb.HasValue) return Missing();
                string used = snapshot.RamUsedGb.Value.ToString("0.0", inv);
                string total = snapshot.RamTotalGb.HasValue
                    ? snapshot.RamTotalGb.Value.ToString("0", inv)
                    : "?";
                return new(
                    compact ? $"{used}/{total}G" : $"{used}/{total}GB",
                    snapshot.RamUsedGb.Value,
                    snapshot.RamPercent);

            case MetricType.NetworkDownload:
                return FormatNetworkSpeed(snapshot.NetworkDownloadBytesPerSec, config.NetworkSpeedUnit, compact);

            case MetricType.NetworkUpload:
                return FormatNetworkSpeed(snapshot.NetworkUploadBytesPerSec, config.NetworkSpeedUnit, compact);

            case MetricType.StorageTemp:
                return FormatTemperature(snapshot.StorageTempC, config.TemperatureUnit, numFmt, MaxStorageTempC);

            case MetricType.StorageActivity:
                return FormatPercent(snapshot.StorageActivityPercent, numFmt);

            case MetricType.StorageFreePercent:
                return FormatPercent(snapshot.StorageFreePercent, numFmt);

            case MetricType.MotherboardTemp:
                return FormatTemperature(snapshot.MotherboardTempC, config.TemperatureUnit, numFmt, MaxMotherboardTempC);

            case MetricType.FanRpm:
                return FormatRpm(snapshot.PrimaryFanRpm, compact);

            case MetricType.ClockTime:
                return new(snapshot.Timestamp.ToString("HH:mm:ss", inv), null, null);

            case MetricType.ClockTimeShort:
                return new(snapshot.Timestamp.ToString("HH:mm", inv), null, null);

            case MetricType.ClockDate:
                return new(snapshot.Timestamp.ToString("dd.MM.yyyy", inv), null, null);

            case MetricType.BatteryPercent:
                return FormatPercent(snapshot.BatteryPercent, numFmt);

            case MetricType.CustomSensor:
                var sensor = snapshot.FindSensor(customSensorId);
                if (sensor?.Value is null) return Missing();
                double val = sensor.Value.Value;
                double? pct = sensor.SensorType is "Load" or "Level" or "Control"
                    ? Math.Clamp(val, 0, 100)
                    : null;
                return new($"{val.ToString(numFmt, inv)}{sensor.Unit}", val, pct);

            default:
                return Missing();
        }
    }

    public static string GetHistoryKey(MetricType metric, string? customSensorId = null) =>
        metric == MetricType.CustomSensor
            ? $"custom:{customSensorId ?? string.Empty}"
            : metric.ToString();

    /// <summary>
    /// The value drawn at the top of a history graph, in the same unit as <see cref="FormattedMetric.NumericValue"/>:
    /// total memory for used memory, 100 for percentages and so on. Null if the metric has no known maximum
    /// (for example network speed), then the graph adapts to its own samples.
    /// </summary>
    public static double? GetGraphMaximum(HardwareSnapshot snapshot, MetricType metric, AppConfig config, string? customSensorId = null) => metric switch
    {
        MetricType.CpuLoad or MetricType.GpuLoad or MetricType.GpuVramPercent or MetricType.GpuFanPercent
            or MetricType.RamPercent or MetricType.StorageActivity or MetricType.StorageFreePercent
            or MetricType.BatteryPercent => 100,
        MetricType.RamUsedGb or MetricType.RamUsedTotal => snapshot.RamTotalGb,
        MetricType.GpuVramUsed => snapshot.GpuVramTotalMb / 1024.0,
        MetricType.CpuTemp or MetricType.GpuTemp => ToUnit(MaxTempC, config.TemperatureUnit),
        MetricType.GpuHotSpotTemp => ToUnit(MaxHotSpotTempC, config.TemperatureUnit),
        MetricType.StorageTemp => ToUnit(MaxStorageTempC, config.TemperatureUnit),
        MetricType.MotherboardTemp => ToUnit(MaxMotherboardTempC, config.TemperatureUnit),
        MetricType.CpuClock => MaxCpuGhz,
        MetricType.CpuPower => MaxCpuWatts,
        MetricType.GpuPower => MaxGpuWatts,
        MetricType.FanRpm or MetricType.GpuFanRpm => MaxFanRpm,
        MetricType.CustomSensor => snapshot.FindSensor(customSensorId)?.SensorType switch
        {
            "Load" or "Level" or "Control" => 100,
            "Temperature" => MaxTempC,
            "Fan" => MaxFanRpm,
            _ => null
        },
        _ => null
    };

    private static double ToUnit(double tempC, TemperatureUnit unit) =>
        unit == TemperatureUnit.Fahrenheit ? tempC * 9.0 / 5.0 + 32.0 : tempC;

    private static FormattedMetric Missing() => new("--", null, null);

    private static FormattedMetric FormatPercent(float? value, string numFmt)
    {
        if (!value.HasValue) return Missing();
        double v = Math.Clamp(value.Value, 0, 100);
        return new($"{v.ToString(numFmt, CultureInfo.InvariantCulture)}%", v, v);
    }

    private static FormattedMetric FormatTemperature(float? tempC, TemperatureUnit unit, string numFmt, double maxBarC)
    {
        if (!tempC.HasValue || tempC.Value <= 0.1f) return Missing();
        double val = ToUnit(tempC.Value, unit);
        string suffix = unit == TemperatureUnit.Fahrenheit ? "°F" : "°C";
        double pct = Math.Clamp(tempC.Value / maxBarC * 100.0, 0, 100);
        return new($"{val.ToString(numFmt, CultureInfo.InvariantCulture)}{suffix}", val, pct);
    }

    private static FormattedMetric FormatWatts(float? watts, string numFmt)
    {
        if (!watts.HasValue) return Missing();
        return new($"{watts.Value.ToString(numFmt, CultureInfo.InvariantCulture)}W", watts.Value, null);
    }

    private static FormattedMetric FormatRpm(float? rpm, bool compact)
    {
        if (!rpm.HasValue) return Missing();
        string text = compact
            ? $"{rpm.Value:0}R"
            : $"{rpm.Value:0}RPM";
        return new(text, rpm.Value, Math.Clamp(rpm.Value / MaxFanRpm * 100.0, 0, 100));
    }

    private static FormattedMetric FormatNetworkSpeed(float? bytesPerSec, NetworkSpeedUnit unit, bool compact)
    {
        if (!bytesPerSec.HasValue) return Missing();
        var inv = CultureInfo.InvariantCulture;
        double raw = Math.Max(0, bytesPerSec.Value);

        if (unit == NetworkSpeedUnit.BitsPerSecond)
        {
            double bps = raw * 8.0;
            if (bps >= 1_000_000.0)
            {
                double mbps = bps / 1_000_000.0;
                return new(
                    compact ? $"{mbps.ToString("0.0", inv)}Mb" : $"{mbps.ToString("0.0", inv)}Mbps",
                    mbps,
                    null);
            }
            double kbps = bps / 1_000.0;
            return new(
                compact ? $"{kbps.ToString("0", inv)}Kb" : $"{kbps.ToString("0", inv)}Kbps",
                kbps / 1000.0,
                null);
        }

        if (raw >= 1024.0 * 1024.0)
        {
            double mb = raw / (1024.0 * 1024.0);
            return new(
                compact ? $"{mb.ToString("0.0", inv)}M" : $"{mb.ToString("0.0", inv)}MB/s",
                mb,
                null);
        }

        double kb = raw / 1024.0;
        return new(
            compact ? $"{kb.ToString("0", inv)}K" : $"{kb.ToString("0", inv)}KB/s",
            kb / 1024.0,
            null);
    }
}
