using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using SteelSeriesEngine.ResourceMonitor.Core.GameSense;
using SteelSeriesEngine.ResourceMonitor.Core.Hardware;
using SteelSeriesEngine.ResourceMonitor.Core.Models;
using SteelSeriesEngine.ResourceMonitor.Core.Orchestration;
using SteelSeriesEngine.ResourceMonitor.Core.Persistence;
using Xunit;
using Xunit.Abstractions;

namespace SteelSeriesEngine.ResourceMonitor.Tests;

[Collection("Hardware")]
[Trait("Category", "System")]
public sealed class SystemEndToEndTests(ITestOutputHelper output)
{
    [Fact]
    public async Task EndToEnd_RealHardware_To_LocalGameSenseServer_RotatesScreensAndStopsCleanly()
    {
        await using var server = new LocalGameSenseMockServer();
        server.Start();

        var cfg = new AppConfig
        {
            DeviceProfile = OledDeviceProfile.ApexPro_128x40,
            RenderMode = OledRenderMode.Bitmap,
            RefreshIntervalMs = 250,
            UseGlobalScreenDuration = false,
            EnablePixelShift = false,
            TemperatureAlert = new TemperatureAlertConfig { Enabled = false },
            Screens =
            [
                new ScreenConfig
                {
                    Id = "sys-1",
                    Name = "CPU & GPU",
                    Enabled = true,
                    DurationSeconds = 1,
                    Layout = LayoutTemplate.TwoLines,
                    Slots =
                    [
                        new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, SecondaryMetric = MetricType.CpuTemp, ShowProgressBar = true },
                        new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad, SecondaryMetric = MetricType.GpuTemp, ShowProgressBar = true }
                    ]
                },
                new ScreenConfig
                {
                    Id = "sys-2",
                    Name = "Zegar",
                    Enabled = true,
                    DurationSeconds = 1,
                    Layout = LayoutTemplate.HeroSingle,
                    Slots =
                    [
                        new WidgetSlotConfig { PrimaryMetric = MetricType.ClockTime, SecondaryMetric = MetricType.ClockDate }
                    ]
                }
            ]
        };

        using var hardware = new HardwareMonitorService();
        hardware.Initialize();
        await using var client = new GameSenseClient(addressResolver: () => server.BaseUrl);
        await using var scheduler = new ScreenSchedulerService(hardware, client, cfg);

        var seenScreenIds = new ConcurrentBag<string>();
        var twoScreensSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        HardwareSnapshot? lastSnapshot = null;
        scheduler.FrameRendered += frame =>
        {
            if (frame.ActiveScreen is not null)
                seenScreenIds.Add(frame.ActiveScreen.Id);
            lastSnapshot = frame.Snapshot;
            if (seenScreenIds.Distinct().Count() >= 2)
                twoScreensSeen.TrySetResult();
        };

        scheduler.Start();
        await Task.WhenAny(twoScreensSeen.Task, Task.Delay(5000));
        await scheduler.StopAsync();
        await client.StopGameAsync();

        // 1. Real hardware telemetry verified
        Assert.NotNull(lastSnapshot);
        Assert.NotEmpty(lastSnapshot!.AllSensors);
        Assert.NotNull(lastSnapshot.RamPercent);
        output.WriteLine($"Real sensors detected: {lastSnapshot.AllSensors.Count}, CPU Load: {lastSnapshot.CpuLoadPercent:0.#}%, RAM: {lastSnapshot.RamPercent:0.#}%");

        // 2. Full GameSense protocol lifecycle verified over real HTTP
        var paths = server.Requests.Select(r => r.Path).ToList();
        Assert.Contains("/game_metadata", paths);
        Assert.Contains("/bind_game_event", paths);
        Assert.Contains("/game_event", paths);
        Assert.Contains("/stop_game", paths);

        // 3. Validate bitmap payload sent over HTTP
        var firstEvent = server.Requests.First(r => r.Path == "/game_event");
        using var doc = JsonDocument.Parse(firstEvent.Body);
        var frameArr = doc.RootElement.GetProperty("data").GetProperty("frame").GetProperty("image-data-128x40");
        Assert.Equal(JsonValueKind.Array, frameArr.ValueKind);
        Assert.Equal(640, frameArr.GetArrayLength());

        int nonZeroPixels = frameArr.EnumerateArray().Count(e => e.GetInt32() != 0);
        Assert.True(nonZeroPixels > 10, $"Expected non-empty rendered OLED bitmap, got only {nonZeroPixels} non-zero bytes.");

        // 4. Both screens were displayed during rotation
        var distinctScreens = seenScreenIds.Distinct().ToList();
        output.WriteLine($"Screens rotated: {string.Join(", ", distinctScreens)}");
        Assert.Contains("sys-1", distinctScreens);
        Assert.Contains("sys-2", distinctScreens);
    }

    [Fact]
    public async Task EndToEnd_TextFallbackMode_SendsValidLinesOverHttp()
    {
        await using var server = new LocalGameSenseMockServer();
        server.Start();

        var cfg = ConfigPresets.CreateDefault();
        cfg.RenderMode = OledRenderMode.TextFallback;
        cfg.TemperatureAlert.Enabled = false;

        using var hardware = new HardwareMonitorService();
        hardware.Initialize();
        await using var client = new GameSenseClient(addressResolver: () => server.BaseUrl);
        await using var scheduler = new ScreenSchedulerService(hardware, client, cfg);

        var frame = await scheduler.StepOnceAsync(DateTime.UtcNow);

        Assert.True(frame.SentToDevice);
        var eventReq = server.Requests.Last(r => r.Path == "/game_event");
        using var doc = JsonDocument.Parse(eventReq.Body);
        var frameObj = doc.RootElement.GetProperty("data").GetProperty("frame");
        string line1 = frameObj.GetProperty("line1").GetString() ?? string.Empty;
        string line2 = frameObj.GetProperty("line2").GetString() ?? string.Empty;

        output.WriteLine($"Text fallback sent -> Line1: '{line1}' | Line2: '{line2}'");
        Assert.False(string.IsNullOrWhiteSpace(line1));
    }

    [Fact]
    public async Task EndToEnd_AutoReconnect_RecoversAfterServerError()
    {
        await using var server = new LocalGameSenseMockServer();
        server.Start();

        await using var client = new GameSenseClient(addressResolver: () => server.BaseUrl);
        var spec = OledDeviceSpec.FromProfile(OledDeviceProfile.ApexPro_128x40);
        var frame = new byte[640];
        frame[0] = 0xAA;

        // First call succeeds
        Assert.True(await client.SendBitmapFrameAsync(spec, frame));
        Assert.Equal(GameSenseConnectionState.Connected, client.State);

        // Simulate GG crash / HTTP 500
        server.ReturnError500 = true;
        Assert.False(await client.SendBitmapFrameAsync(spec, frame));
        Assert.Equal(GameSenseConnectionState.Error, client.State);

        // Recover server and wait past reconnect backoff (2s)
        server.ReturnError500 = false;
        await Task.Delay(2200);

        Assert.True(await client.SendBitmapFrameAsync(spec, frame));
        Assert.Equal(GameSenseConnectionState.Connected, client.State);
    }

    [Fact]
    public async Task EndToEnd_TemperatureAlert_OverridesScreenAndFlashesInvert()
    {
        await using var server = new LocalGameSenseMockServer();
        server.Start();

        var cfg = ConfigPresets.CreateDefault();
        cfg.TemperatureAlert.Enabled = true;
        cfg.TemperatureAlert.CpuTempThresholdC = 80;
        cfg.TemperatureAlert.OverrideActiveScreen = true;
        cfg.TemperatureAlert.FlashInvert = true;

        var fakeHw = new HotCpuHardwareService(92f);
        await using var client = new GameSenseClient(addressResolver: () => server.BaseUrl);
        await using var scheduler = new ScreenSchedulerService(fakeHw, client, cfg);

        var t0 = DateTime.UtcNow;
        var f1 = await scheduler.StepOnceAsync(t0);
        var f2 = await scheduler.StepOnceAsync(t0.AddMilliseconds(500));

        Assert.True(f1.Alert.IsActive);
        Assert.True(f2.Alert.IsActive);
        Assert.True(f1.SentToDevice);
        Assert.True(f2.SentToDevice);

        // Two consecutive ticks must be exact bitwise inversions due to FlashInvert
        byte[] b1 = f1.Canvas.ToGameSenseBytes();
        byte[] b2 = f2.Canvas.ToGameSenseBytes();
        Assert.Equal(640, b1.Length);
        for (int i = 0; i < b1.Length; i++)
        {
            Assert.Equal((byte)~b1[i], b2[i]);
        }
    }

    [Fact]
    public void EndToEnd_AllMetricTypes_FormatSafelyOnRealHardware()
    {
        using var hardware = new HardwareMonitorService();
        var cfg = ConfigPresets.CreateDefault();
        var snapshot = hardware.CaptureSnapshot(cfg);

        foreach (MetricType metric in Enum.GetValues<MetricType>())
        {
            var resolved = MetricFormatter.Resolve(snapshot, metric, cfg);
            Assert.NotNull(resolved.Text);
        }

        output.WriteLine($"Verified formatting of all {Enum.GetValues<MetricType>().Length} metric types on real hardware snapshot.");
    }

    private sealed class HotCpuHardwareService(float cpuTempC) : IHardwareMonitorService
    {
        public bool IsInitialized => true;
        public void Initialize() { }
        public HardwareSnapshot CaptureSnapshot(AppConfig config) => new()
        {
            Timestamp = DateTime.Now,
            CpuLoadPercent = 95f,
            CpuTempC = cpuTempC,
            GpuLoadPercent = 70f,
            GpuTempC = 68f
        };
        public void Dispose() { }
    }

    private sealed class LocalGameSenseMockServer : IAsyncDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _cts = new();
        private Task? _acceptLoop;

        public string BaseUrl { get; }
        public bool ReturnError500 { get; set; }
        public ConcurrentQueue<(string Path, string Body)> Requests { get; } = new();

        public LocalGameSenseMockServer()
        {
            int port = GetFreeTcpPort();
            BaseUrl = $"http://127.0.0.1:{port}";
            _listener.Prefixes.Add(BaseUrl + "/");
        }

        public void Start()
        {
            _listener.Start();
            _acceptLoop = Task.Run(AcceptLoopAsync);
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = await _listener.GetContextAsync();
                }
                catch
                {
                    break;
                }

                try
                {
                    using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                    string body = await reader.ReadToEndAsync();
                    Requests.Enqueue((ctx.Request.Url?.AbsolutePath ?? string.Empty, body));

                    if (ReturnError500)
                    {
                        ctx.Response.StatusCode = 500;
                        byte[] err = Encoding.UTF8.GetBytes("{\"error\":\"simulated failure\"}");
                        await ctx.Response.OutputStream.WriteAsync(err);
                    }
                    else
                    {
                        ctx.Response.StatusCode = 200;
                        byte[] ok = Encoding.UTF8.GetBytes("{}");
                        await ctx.Response.OutputStream.WriteAsync(ok);
                    }
                    ctx.Response.Close();
                }
                catch
                {
                    // Ignore client disconnect
                }
            }
        }

        private static int GetFreeTcpPort()
        {
            using var socket = new TcpListener(IPAddress.Loopback, 0);
            socket.Start();
            return ((IPEndPoint)socket.LocalEndpoint).Port;
        }

        public async ValueTask DisposeAsync()
        {
            await _cts.CancelAsync();
            try { _listener.Stop(); } catch { }
            try { _listener.Close(); } catch { }
            if (_acceptLoop is not null)
            {
                try { await _acceptLoop; } catch { }
            }
            _cts.Dispose();
        }
    }
}
