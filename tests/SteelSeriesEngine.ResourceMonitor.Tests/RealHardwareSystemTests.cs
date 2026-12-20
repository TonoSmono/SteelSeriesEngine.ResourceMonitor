using SteelSeriesEngine.ResourceMonitor.Core.GameSense;
using SteelSeriesEngine.ResourceMonitor.Core.Hardware;
using SteelSeriesEngine.ResourceMonitor.Core.Models;
using SteelSeriesEngine.ResourceMonitor.Core.Orchestration;
using SteelSeriesEngine.ResourceMonitor.Core.Persistence;
using Xunit;
using Xunit.Abstractions;

namespace SteelSeriesEngine.ResourceMonitor.Tests;

/// <summary>
/// System integration tests running against the real local PC hardware and real SteelSeries GG / Apex Pro OLED.
/// Run explicitly with: dotnet test --filter Category=RealHardware --logger "console;verbosity=detailed"
/// </summary>
[Collection("Hardware")]
[Trait("Category", "RealHardware")]
public sealed class RealHardwareSystemTests(ITestOutputHelper output)
{
    [Fact]
    public void RealHardware_LibreHardwareMonitor_ReportsActualPcSensors()
    {
        using var hardware = new HardwareMonitorService();
        var cfg = ConfigPresets.CreateDefault();

        // Capture twice with a short delay so throughput/load deltas settle
        hardware.Initialize();
        Thread.Sleep(400);
        var snap = hardware.CaptureSnapshot(cfg);

        output.WriteLine($"Total sensors detected: {snap.AllSensors.Count}");
        output.WriteLine($"All GPUs detected: [{string.Join(", ", snap.GpuDevices)}]");
        output.WriteLine($"All Storage drives detected: [{string.Join(", ", snap.StorageDrives)}]");
        output.WriteLine($"CPU: Load={snap.CpuLoadPercent:0.#}%, Temp={snap.CpuTempC:0.#}°C, Clock={snap.CpuClockMhz:0} MHz, Power={snap.CpuPowerWatts:0.#} W");
        output.WriteLine($"Selected GPU ({snap.GpuName ?? "none"}): Load={snap.GpuLoadPercent:0.#}%, Temp={snap.GpuTempC:0.#}°C, HotSpot={snap.GpuHotSpotTempC:0.#}°C, VRAM={snap.GpuVramUsedMb:0}/{snap.GpuVramTotalMb:0} MB ({snap.GpuVramPercent:0.#}%), Power={snap.GpuPowerWatts:0.#} W, Fan={snap.GpuFanRpm:0} RPM");
        output.WriteLine($"RAM: {snap.RamUsedGb:0.0}/{snap.RamTotalGb:0.0} GB ({snap.RamPercent:0.#}%)");
        output.WriteLine($"NET ({snap.ActiveNetworkInterface ?? "none"}): DL={snap.NetworkDownloadBytesPerSec:0} B/s, UL={snap.NetworkUploadBytesPerSec:0} B/s");
        output.WriteLine($"STORAGE ({snap.ActiveStorageDrive ?? "none"}): Temp={snap.StorageTempC:0.#}°C, Activity={snap.StorageActivityPercent:0.#}%, Free={snap.StorageFreePercent:0.#}%");
        output.WriteLine($"MOBO/FAN: MoboTemp={snap.MotherboardTempC:0.#}°C, Fan={snap.PrimaryFanRpm:0} RPM");

        Assert.NotEmpty(snap.AllSensors);
        Assert.NotNull(snap.CpuLoadPercent);
        Assert.NotNull(snap.RamPercent);
    }

    [Fact]
    public async Task RealHardware_ApexPro_SendAllLayoutsAndAlertToLiveSteelSeriesGG()
    {
        string? ggAddress = GameSenseClient.ReadAddressFromCoreProps();
        if (string.IsNullOrWhiteSpace(ggAddress))
        {
            output.WriteLine("SteelSeries GG coreProps.json not found — skipping live Apex Pro push.");
            return;
        }

        output.WriteLine($"Connecting to LIVE SteelSeries GG API at: {ggAddress}");

        var cfg = ConfigPresets.CreateDefault();
        cfg.DeviceProfile = OledDeviceProfile.ApexPro_128x40;
        cfg.RenderMode = OledRenderMode.Bitmap;
        cfg.EnablePixelShift = false;
        cfg.TemperatureAlert.Enabled = true;
        cfg.TemperatureAlert.OverrideActiveScreen = true;
        cfg.TemperatureAlert.FlashInvert = true;

        // Prepare showcase of all 6 layouts on real Apex Pro
        cfg.Screens =
        [
            new ScreenConfig
            {
                Id = "live-2lines",
                Name = "2 Linie (CPU + GPU)",
                Enabled = true,
                DurationSeconds = 2,
                Layout = LayoutTemplate.TwoLines,
                ShowIcons = true,
                ShowDividers = true,
                Slots =
                [
                    new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, SecondaryMetric = MetricType.CpuTemp, CustomLabel = "CPU", ShowProgressBar = true, ShowIcon = true },
                    new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, SecondaryMetric = MetricType.GpuTemp, CustomLabel = "GPU", ShowProgressBar = true, ShowIcon = true }
                ]
            },
            new ScreenConfig
            {
                Id = "live-3lines",
                Name = "3 Linie (RAM + NET)",
                Enabled = true,
                DurationSeconds = 2,
                Layout = LayoutTemplate.ThreeLines,
                ShowIcons = true,
                Slots =
                [
                    new WidgetSlotConfig { PrimaryMetric = MetricType.RamUsedTotal, SecondaryMetric = MetricType.RamPercent, CustomLabel = "RAM", ShowIcon = true },
                    new WidgetSlotConfig { PrimaryMetric = MetricType.NetworkDownload, CustomLabel = "DL", ShowIcon = true },
                    new WidgetSlotConfig { PrimaryMetric = MetricType.NetworkUpload, CustomLabel = "UL", ShowIcon = true }
                ]
            },
            new ScreenConfig
            {
                Id = "live-grid",
                Name = "Siatka 2x2",
                Enabled = true,
                DurationSeconds = 2,
                Layout = LayoutTemplate.Grid2x2,
                ShowDividers = true,
                Slots =
                [
                    new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, CustomLabel = "CPU" },
                    new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, CustomLabel = "GPU" },
                    new WidgetSlotConfig { PrimaryMetric = MetricType.RamPercent, CustomLabel = "RAM" },
                    new WidgetSlotConfig { PrimaryMetric = MetricType.GpuTemp, CustomLabel = "GT" }
                ]
            },
            new ScreenConfig
            {
                Id = "live-bars",
                Name = "Paski postępu",
                Enabled = true,
                DurationSeconds = 2,
                Layout = LayoutTemplate.ProgressBars,
                Slots =
                [
                    new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, CustomLabel = "CPU" },
                    new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, CustomLabel = "GPU" },
                    new WidgetSlotConfig { PrimaryMetric = MetricType.RamPercent, CustomLabel = "RAM" }
                ]
            },
            new ScreenConfig
            {
                Id = "live-spark",
                Name = "Wykres CPU",
                Enabled = true,
                DurationSeconds = 2,
                Layout = LayoutTemplate.Sparkline,
                ShowIcons = true,
                Slots =
                [
                    new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, SecondaryMetric = MetricType.CpuTemp, CustomLabel = "CPU", SparklineStyle = SparklineStyle.FilledArea }
                ]
            },
            new ScreenConfig
            {
                Id = "live-hero",
                Name = "Zegar Hero",
                Enabled = true,
                DurationSeconds = 2,
                Layout = LayoutTemplate.HeroSingle,
                ShowDividers = true,
                Slots =
                [
                    new WidgetSlotConfig { PrimaryMetric = MetricType.ClockTime, SecondaryMetric = MetricType.ClockDate, CustomLabel = "" }
                ]
            }
        ];

        using var hardware = new HardwareMonitorService();
        hardware.Initialize();
        await using var client = new GameSenseClient();
        await using var scheduler = new ScreenSchedulerService(hardware, client, cfg);

        // Warm up sparkline history with a few samples
        var now = DateTime.UtcNow;
        foreach (var screen in cfg.Screens)
        {
            scheduler.PinScreen(screen.Id);
            var frame = await scheduler.StepOnceAsync(now);
            output.WriteLine($"Sent screen '{screen.Name}' ({screen.Layout}) -> Sent={frame.SentToDevice}, State={client.State}, Error={client.LastError ?? "none"}");
            Assert.True(frame.SentToDevice, $"Failed to push screen '{screen.Name}' to SteelSeries GG: {client.LastError}");
            Assert.Equal(GameSenseConnectionState.Connected, client.State);
            await Task.Delay(700);
            now = DateTime.UtcNow;
        }

        // Also test live Temperature Alert display (2 ticks to exercise flash invert)
        scheduler.TriggerTestAlert(TimeSpan.FromSeconds(2));
        var alertFrame1 = await scheduler.StepOnceAsync(DateTime.UtcNow);
        Assert.True(alertFrame1.Alert.IsActive);
        Assert.True(alertFrame1.SentToDevice, $"Failed to push alert frame 1: {client.LastError}");
        await Task.Delay(500);

        var alertFrame2 = await scheduler.StepOnceAsync(DateTime.UtcNow);
        Assert.True(alertFrame2.Alert.IsActive);
        Assert.True(alertFrame2.SentToDevice, $"Failed to push alert frame 2: {client.LastError}");
        output.WriteLine("Live Temperature Alert (normal + flash inverted) sent to Apex Pro OLED successfully!");

        await Task.Delay(500);
        await client.StopGameAsync();
        output.WriteLine("Stopped GameSense session cleanly.");
    }
}
