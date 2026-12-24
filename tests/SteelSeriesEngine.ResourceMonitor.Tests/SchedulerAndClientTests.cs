using System.Net;
using System.Text;
using System.Text.Json;
using SteelSeriesEngine.ResourceMonitor.Core.GameSense;
using SteelSeriesEngine.ResourceMonitor.Core.Hardware;
using SteelSeriesEngine.ResourceMonitor.Core.Models;
using SteelSeriesEngine.ResourceMonitor.Core.Orchestration;
using SteelSeriesEngine.ResourceMonitor.Core.Persistence;
using Xunit;

namespace SteelSeriesEngine.ResourceMonitor.Tests;

public sealed class SchedulerAndClientTests
{
    [Fact]
    public async Task Scheduler_RotatesAccordingToPerScreenDuration_AndSkipsDisabled()
    {
        var cfg = new AppConfig
        {
            DeviceProfile = OledDeviceProfile.ApexPro_128x40,
            UseGlobalScreenDuration = false,
            Screens =
            [
                new ScreenConfig { Id = "s1", Name = "One", Enabled = true, DurationSeconds = 3, Layout = LayoutTemplate.TwoLines, Slots = [new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad }] },
                new ScreenConfig { Id = "s2", Name = "Disabled", Enabled = false, DurationSeconds = 2, Layout = LayoutTemplate.TwoLines, Slots = [new WidgetSlotConfig { PrimaryMetric = MetricType.GpuLoad }] },
                new ScreenConfig { Id = "s3", Name = "Three", Enabled = true, DurationSeconds = 5, Layout = LayoutTemplate.HeroSingle, Slots = [new WidgetSlotConfig { PrimaryMetric = MetricType.ClockTime }] }
            ]
        };

        var fakeHw = new FakeHardwareService();
        var fakeGs = new FakeGameSenseClient();
        await using var scheduler = new ScreenSchedulerService(fakeHw, fakeGs, cfg);

        var t0 = DateTime.UtcNow;
        var f1 = await scheduler.StepOnceAsync(t0);
        Assert.Equal("s1", f1.ActiveScreen?.Id);
        Assert.Equal(2, f1.EnabledScreenCount);

        // After 2 seconds still on s1 (duration = 3s)
        var f2 = await scheduler.StepOnceAsync(t0.AddSeconds(2));
        Assert.Equal("s1", f2.ActiveScreen?.Id);

        // After 3.5 seconds rotates directly to s3 (skipping disabled s2)
        var f3 = await scheduler.StepOnceAsync(t0.AddSeconds(3.5));
        Assert.Equal("s3", f3.ActiveScreen?.Id);

        // Pinning keeps s1 locked regardless of elapsed time
        scheduler.PinScreen("s1");
        var f4 = await scheduler.StepOnceAsync(t0.AddSeconds(50));
        Assert.Equal("s1", f4.ActiveScreen?.Id);
    }

    [Fact]
    public async Task Pause_FreezesDisplayedValuesButKeepsAlertsLive()
    {
        var cfg = new AppConfig
        {
            EnablePixelShift = false,
            Screens = [new ScreenConfig { Id = "s1", Layout = LayoutTemplate.TwoLines, Slots = [new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad }] }]
        };
        cfg.TemperatureAlert.FlashInvert = false;
        var hardware = new FakeHardwareService();
        await using var scheduler = new ScreenSchedulerService(hardware, new FakeGameSenseClient(), cfg);
        async Task<byte[]> Step() => (await scheduler.StepOnceAsync(DateTime.UtcNow)).Canvas.ToGameSenseBytes();

        byte[] before = await Step();
        scheduler.SetPaused(true);
        hardware.CpuLoad = 77;
        Assert.Equal(before, await Step());

        hardware.CpuTemp = 99;
        Assert.True((await scheduler.StepOnceAsync(DateTime.UtcNow)).Alert.IsActive);

        hardware.CpuTemp = 55;
        scheduler.SetPaused(false);
        Assert.NotEqual(before, await Step());
    }

    [Fact]
    public async Task TextMode_PreviewShowsTextInsteadOfGraphics()
    {
        var cfg = ConfigPresets.CreateDefault();
        cfg.EnablePixelShift = false;
        await using var scheduler = new ScreenSchedulerService(new FakeHardwareService(), new FakeGameSenseClient(), cfg);

        byte[] bitmap = (await scheduler.StepOnceAsync(DateTime.UtcNow)).Canvas.ToGameSenseBytes();
        cfg.RenderMode = OledRenderMode.TextFallback;
        byte[] text = (await scheduler.StepOnceAsync(DateTime.UtcNow)).Canvas.ToGameSenseBytes();

        Assert.Contains(text, b => b != 0);
        Assert.NotEqual(bitmap, text);
    }

    [Fact]
    public async Task GameSenseClient_SerializesBitmapAsIntegerJsonArray_NotBase64()
    {
        var requests = new List<(string Url, string Body)>();
        var handler = new StubHttpMessageHandler((req, body) =>
        {
            requests.Add((req.RequestUri!.AbsolutePath, body));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        });

        using var http = new HttpClient(handler);
        await using var client = new GameSenseClient(http, () => "http://127.0.0.1:12345");

        var spec = OledDeviceSpec.FromProfile(OledDeviceProfile.ApexPro_128x40);
        var frame = new byte[640];
        frame[0] = 240;

        bool sent = await client.SendBitmapFrameAsync(spec, frame);

        Assert.True(sent);
        var eventReq = requests.Single(r => r.Url == "/game_event");
        using var doc = JsonDocument.Parse(eventReq.Body);
        var imgProp = doc.RootElement.GetProperty("data").GetProperty("frame").GetProperty("image-data-128x40");

        Assert.Equal(JsonValueKind.Array, imgProp.ValueKind);
        Assert.Equal(640, imgProp.GetArrayLength());
        Assert.Equal(240, imgProp[0].GetInt32());
    }

    [Fact]
    public void ConfigService_RoundTripsJsonAndNormalizes()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"ss_cfg_{Guid.NewGuid():N}.json");
        try
        {
            var svc = new ConfigService(tempFile);
            var original = ConfigPresets.CreateDefault();
            original.TemperatureAlert.CpuTempThresholdC = 92;
            svc.Save(original);

            var loaded = svc.Load();
            Assert.Equal(OledDeviceProfile.ApexPro_128x40, loaded.DeviceProfile);
            Assert.Equal(92, loaded.TemperatureAlert.CpuTempThresholdC);
            Assert.Equal(original.Screens.Count, loaded.Screens.Count);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    private sealed class FakeHardwareService : IHardwareMonitorService
    {
        public float CpuLoad { get; set; } = 30;
        public float CpuTemp { get; set; } = 55;
        public bool IsInitialized => true;
        public void Initialize() { }
        public HardwareSnapshot CaptureSnapshot(AppConfig config) => new()
        {
            Timestamp = new DateTime(2026, 12, 20, 12, 0, 0),
            CpuLoadPercent = CpuLoad,
            CpuTempC = CpuTemp,
            GpuLoadPercent = 40,
            GpuTempC = 60
        };
        public void Dispose() { }
    }

    private sealed class FakeGameSenseClient : IGameSenseClient
    {
        public GameSenseConnectionState State => GameSenseConnectionState.Connected;
        public string? EndpointUrl => "http://127.0.0.1:1";
        public string? LastError => null;
        public event Action<GameSenseConnectionState, string?>? StateChanged { add { } remove { } }
        public Task<bool> EnsureConnectedAsync(OledDeviceSpec deviceSpec, OledRenderMode renderMode, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> SendBitmapFrameAsync(OledDeviceSpec deviceSpec, byte[] packedBytes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> SendTextFrameAsync(OledDeviceSpec deviceSpec, string line1, string line2, CancellationToken ct = default) => Task.FromResult(true);
        public Task SendHeartbeatAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task StopGameAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, string, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : string.Empty;
            return responder(request, body);
        }
    }
}
