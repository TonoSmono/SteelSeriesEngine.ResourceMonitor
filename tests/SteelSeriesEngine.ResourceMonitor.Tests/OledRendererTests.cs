using SteelSeriesEngine.ResourceMonitor.Core.Hardware;
using SteelSeriesEngine.ResourceMonitor.Core.Models;
using SteelSeriesEngine.ResourceMonitor.Core.Persistence;
using SteelSeriesEngine.ResourceMonitor.Core.Rendering;
using Xunit;

namespace SteelSeriesEngine.ResourceMonitor.Tests;

public sealed class OledRendererTests
{
    private static HardwareSnapshot CreateSampleSnapshot(float cpuTemp = 62f, float gpuTemp = 68f) => new()
    {
        Timestamp = new DateTime(2026, 12, 20, 14, 32, 5),
        CpuLoadPercent = 45f,
        CpuTempC = cpuTemp,
        CpuClockMhz = 4850f,
        CpuPowerWatts = 65f,
        GpuLoadPercent = 82f,
        GpuTempC = gpuTemp,
        GpuVramUsedMb = 6144f,
        GpuVramTotalMb = 12288f,
        GpuVramPercent = 50f,
        RamPercent = 54f,
        RamUsedGb = 17.3f,
        RamAvailableGb = 14.7f,
        NetworkDownloadBytesPerSec = 5_242_880f,
        NetworkUploadBytesPerSec = 512_000f,
        StorageTempC = 39f,
        StorageActivityPercent = 12f
    };

    [Theory]
    [InlineData(90f, 50f, "CPU 90°C (>80°C)")]
    [InlineData(50f, 90f, "GPU 90°C (>80°C)")]
    [InlineData(90f, 91f, "CPU 90°C  GPU 91°C")]
    public void AlertDetail_AddsDegreeSignOnlyToTemperatures(float cpu, float gpu, string expected)
    {
        var alert = new HardwareSnapshot { CpuTempC = cpu, GpuTempC = gpu }
            .EvaluateTemperatureAlert(new TemperatureAlertConfig { CpuTempThresholdC = 80, GpuTempThresholdC = 80 });

        Assert.Equal(expected, OledRenderer.FormatAlertDetail(alert, TemperatureUnit.Celsius));
    }

    [Theory]
    [InlineData(MetricType.RamUsedTotal, 17.3 / 32)]
    [InlineData(MetricType.RamUsedGb, 17.3 / 32)]
    [InlineData(MetricType.RamPercent, 0.54)]
    [InlineData(MetricType.GpuVramUsed, 0.5)]
    [InlineData(MetricType.CpuTemp, 0.62)]
    [InlineData(MetricType.CpuClock, 4.85 / 6)]
    [InlineData(MetricType.CpuPower, 65.0 / 150)]
    [InlineData(MetricType.NetworkDownload, 0.8)] // no known maximum: headroom above the peak
    public void Sparkline_SteadyValueFillsItsShareOfTheGraph(MetricType metric, double expectedShare)
    {
        var cfg = ConfigPresets.CreateDefault();
        var snapshot = CreateSampleSnapshot();
        var history = new MetricHistoryStore();
        for (int i = 0; i < 20; i++)
            history.AddSample(MetricFormatter.GetHistoryKey(metric), MetricFormatter.Resolve(snapshot, metric, cfg).NumericValue!.Value);
        var screen = new ScreenConfig { Layout = LayoutTemplate.Sparkline, Slots = [new WidgetSlotConfig { PrimaryMetric = metric }] };

        var canvas = new OledRenderer().RenderScreen(screen, snapshot, history, cfg, OledDeviceSpec.FromProfile(OledDeviceProfile.ApexPro_128x40),
            snapshot.EvaluateTemperatureAlert(cfg.TemperatureAlert), false);

        const int top = 11, height = 27; // inside of the graph frame
        int filled = Enumerable.Range(top, height).Count(y => canvas.GetPixelRaw(64, y));
        Assert.InRange(filled / (double)height, expectedShare - 0.05, expectedShare + 0.05);
    }

    [Theory]
    [InlineData(LayoutTemplate.TwoLines)]
    [InlineData(LayoutTemplate.ThreeLines)]
    [InlineData(LayoutTemplate.Grid2x2)]
    [InlineData(LayoutTemplate.ProgressBars)]
    [InlineData(LayoutTemplate.Sparkline)]
    [InlineData(LayoutTemplate.HeroSingle)]
    public void RenderScreen_AllLayoutsProduceNonEmptyBitmap(LayoutTemplate layout)
    {
        var cfg = ConfigPresets.CreateDefault();
        var spec = OledDeviceSpec.FromProfile(OledDeviceProfile.ApexPro_128x40);
        var renderer = new OledRenderer();
        var history = new MetricHistoryStore();
        for (int i = 0; i < 20; i++)
            history.AddSample(MetricType.CpuLoad.ToString(), 20 + i * 3);

        var screen = new ScreenConfig
        {
            Name = "Test",
            Layout = layout,
            ShowIcons = true,
            ShowDividers = true,
            Slots =
            [
                new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, SecondaryMetric = MetricType.CpuTemp, ShowProgressBar = true },
                new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, SecondaryMetric = MetricType.GpuTemp, ShowProgressBar = true },
                new WidgetSlotConfig { PrimaryMetric = MetricType.RamPercent, ShowProgressBar = true },
                new WidgetSlotConfig { PrimaryMetric = MetricType.NetworkDownload }
            ]
        };

        var snap = CreateSampleSnapshot();
        var alert = snap.EvaluateTemperatureAlert(cfg.TemperatureAlert);

        var canvas = renderer.RenderScreen(screen, snap, history, cfg, spec, alert, false);
        byte[] bytes = canvas.ToGameSenseBytes();

        Assert.Equal(640, bytes.Length);
        Assert.Contains(bytes, b => b != 0);
    }

    [Fact]
    public void EvaluateTemperatureAlert_TriggersWhenCpuExceedsThreshold()
    {
        var cfg = new TemperatureAlertConfig { Enabled = true, CpuTempThresholdC = 85, GpuTempThresholdC = 85 };
        var hotSnap = CreateSampleSnapshot(cpuTemp: 91f, gpuTemp: 70f);

        var alert = hotSnap.EvaluateTemperatureAlert(cfg);

        Assert.True(alert.IsActive);
        Assert.Contains("CPU", alert.Title);
    }
}
