using SteelSeriesEngine.ResourceMonitor.Core.GameSense;
using SteelSeriesEngine.ResourceMonitor.Core.Hardware;
using SteelSeriesEngine.ResourceMonitor.Core.Models;
using SteelSeriesEngine.ResourceMonitor.Core.Rendering;

namespace SteelSeriesEngine.ResourceMonitor.Core.Orchestration;

public sealed record RenderedFrame(
    PixelCanvas Canvas,
    OledDeviceSpec DeviceSpec,
    ScreenConfig? ActiveScreen,
    int ActiveScreenIndex,
    int EnabledScreenCount,
    double SecondsRemaining,
    HardwareSnapshot Snapshot,
    AlertStatus Alert,
    bool IsPaused,
    bool SentToDevice);

public sealed class ScreenSchedulerService : IAsyncDisposable
{
    private static readonly (int X, int Y)[] PixelShiftPattern =
    [
        (0, 0), (1, 0), (1, 1), (0, 1), (-1, 0), (0, -1)
    ];

    private readonly IHardwareMonitorService _hardware;
    private readonly IGameSenseClient _gameSense;
    private readonly OledRenderer _renderer;
    private readonly MetricHistoryStore _history;
    private readonly Lock _stateLock = new();

    private AppConfig _config;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    private int _currentScreenIndex;
    private DateTime _screenStartedUtc = DateTime.UtcNow;
    private DateTime _lastShiftUtc = DateTime.UtcNow;
    private int _shiftStep;
    private bool _alertFlashPhase;
    private bool _isPaused;
    private HardwareSnapshot? _lastLiveSnapshot;
    private HardwareSnapshot? _frozenSnapshot;
    private string? _pinnedScreenId;
    private DateTime _testAlertUntilUtc = DateTime.MinValue;

    public bool IsPaused
    {
        get { lock (_stateLock) return _isPaused; }
    }

    public string? PinnedScreenId
    {
        get { lock (_stateLock) return _pinnedScreenId; }
    }

    public RenderedFrame? LastFrame { get; private set; }
    public event Action<RenderedFrame>? FrameRendered;

    public ScreenSchedulerService(
        IHardwareMonitorService hardware,
        IGameSenseClient gameSense,
        AppConfig initialConfig,
        OledRenderer? renderer = null,
        MetricHistoryStore? history = null)
    {
        _hardware = hardware;
        _gameSense = gameSense;
        _config = initialConfig;
        _renderer = renderer ?? new OledRenderer();
        _history = history ?? new MetricHistoryStore(128);
    }

    public void Start()
    {
        lock (_stateLock)
        {
            if (_loopTask is not null && !_loopTask.IsCompleted)
                return;

            _cts = new CancellationTokenSource();
            _screenStartedUtc = DateTime.UtcNow;
            _lastShiftUtc = DateTime.UtcNow;
            _loopTask = Task.Run(() => RunLoopAsync(_cts.Token));
        }
    }

    public async Task StopAsync()
    {
        CancellationTokenSource? cts;
        Task? loop;
        lock (_stateLock)
        {
            cts = _cts;
            loop = _loopTask;
            _cts = null;
            _loopTask = null;
        }

        if (cts is not null)
        {
            await cts.CancelAsync();
            if (loop is not null)
            {
                try { await loop; } catch (OperationCanceledException) { }
            }
            cts.Dispose();
        }
    }

    public void UpdateConfig(AppConfig newConfig)
    {
        lock (_stateLock)
        {
            _config = newConfig;
        }
    }

    public void SetPaused(bool paused)
    {
        lock (_stateLock)
        {
            _isPaused = paused;
            if (!paused)
                _screenStartedUtc = DateTime.UtcNow;
        }
    }

    public void TogglePause()
    {
        lock (_stateLock)
        {
            _isPaused = !_isPaused;
            if (!_isPaused)
                _screenStartedUtc = DateTime.UtcNow;
        }
    }

    public void PinScreen(string? screenId)
    {
        lock (_stateLock)
        {
            _pinnedScreenId = screenId;
            _screenStartedUtc = DateTime.UtcNow;
        }
    }

    public void NextScreen()
    {
        lock (_stateLock)
        {
            _pinnedScreenId = null;
            var enabled = GetEnabledScreensLocked();
            if (enabled.Count == 0) return;
            _currentScreenIndex = (_currentScreenIndex + 1) % enabled.Count;
            _screenStartedUtc = DateTime.UtcNow;
        }
        _ = ForceRenderOnceAsync();
    }

    public void PreviousScreen()
    {
        lock (_stateLock)
        {
            _pinnedScreenId = null;
            var enabled = GetEnabledScreensLocked();
            if (enabled.Count == 0) return;
            _currentScreenIndex = (_currentScreenIndex - 1 + enabled.Count) % enabled.Count;
            _screenStartedUtc = DateTime.UtcNow;
        }
        _ = ForceRenderOnceAsync();
    }

    public void SelectScreenById(string screenId)
    {
        lock (_stateLock)
        {
            var enabled = GetEnabledScreensLocked();
            int idx = enabled.FindIndex(s => s.Id == screenId);
            if (idx >= 0)
            {
                _currentScreenIndex = idx;
                _screenStartedUtc = DateTime.UtcNow;
            }
        }
        _ = ForceRenderOnceAsync();
    }

    public void TriggerTestAlert(TimeSpan duration)
    {
        lock (_stateLock)
        {
            _testAlertUntilUtc = DateTime.UtcNow.Add(duration);
        }
        _ = ForceRenderOnceAsync();
    }

    public async Task<RenderedFrame> StepOnceAsync(DateTime utcNow, CancellationToken ct = default)
    {
        AppConfig cfg;
        lock (_stateLock) cfg = _config;

        var snapshot = _hardware.CaptureSnapshot(cfg);

        // While paused the OLED keeps the last values; alerts and the frame's Snapshot stay live.
        HardwareSnapshot displayed;
        lock (_stateLock)
        {
            if (_isPaused)
            {
                _frozenSnapshot ??= _lastLiveSnapshot ?? snapshot;
                displayed = _frozenSnapshot;
            }
            else
            {
                _frozenSnapshot = null;
                _lastLiveSnapshot = snapshot;
                displayed = snapshot;
            }
        }

        if (ReferenceEquals(displayed, snapshot))
            RecordHistorySamples(snapshot, cfg);

        ScreenConfig? activeScreen;
        int activeIdx;
        int enabledCount;
        double secondsRemaining;
        bool isPaused;
        (int shiftX, int shiftY) shift;

        lock (_stateLock)
        {
            isPaused = _isPaused;
            var enabled = GetEnabledScreensLocked();
            enabledCount = enabled.Count;

            if (enabledCount == 0)
            {
                activeScreen = cfg.Screens.FirstOrDefault();
                activeIdx = 0;
                secondsRemaining = 0;
            }
            else if (!string.IsNullOrEmpty(_pinnedScreenId)
                     && cfg.Screens.FirstOrDefault(s => s.Id == _pinnedScreenId) is { } pinned)
            {
                activeScreen = pinned;
                activeIdx = Math.Max(0, enabled.FindIndex(s => s.Id == pinned.Id));
                secondsRemaining = GetEffectiveDurationSeconds(cfg, pinned);
            }
            else
            {
                if (_currentScreenIndex >= enabledCount)
                    _currentScreenIndex = 0;

                activeScreen = enabled[_currentScreenIndex];
                int duration = GetEffectiveDurationSeconds(cfg, activeScreen);
                double elapsed = (utcNow - _screenStartedUtc).TotalSeconds;

                if (!isPaused && enabledCount > 1 && elapsed >= duration)
                {
                    _currentScreenIndex = (_currentScreenIndex + 1) % enabledCount;
                    activeScreen = enabled[_currentScreenIndex];
                    _screenStartedUtc = utcNow;
                    duration = GetEffectiveDurationSeconds(cfg, activeScreen);
                    elapsed = 0;
                }

                activeIdx = _currentScreenIndex;
                secondsRemaining = Math.Max(0, duration - elapsed);
            }

            shift = ComputePixelShiftLocked(cfg, utcNow);
            _alertFlashPhase = !_alertFlashPhase;
        }

        var deviceSpec = OledDeviceSpec.FromProfile(cfg.DeviceProfile);
        bool isTestAlert;
        lock (_stateLock) isTestAlert = utcNow < _testAlertUntilUtc;

        var alert = isTestAlert
            ? new AlertStatus(true, "TEST ALERT!", $"CPU {cfg.TemperatureAlert.CpuTempThresholdC + 5:0}C (>{cfg.TemperatureAlert.CpuTempThresholdC:0}C)", cfg.TemperatureAlert.CpuTempThresholdC + 5, cfg.TemperatureAlert.CpuTempThresholdC, AlertKind.Test)
            : snapshot.EvaluateTemperatureAlert(cfg.TemperatureAlert);

        var screenToRender = activeScreen ?? new ScreenConfig { Name = string.Empty, Layout = LayoutTemplate.TwoLines };
        var canvas = _renderer.RenderScreen(
            screenToRender,
            displayed,
            _history,
            cfg,
            deviceSpec,
            alert,
            _alertFlashPhase,
            shift.shiftX,
            shift.shiftY);

        bool sent;
        if (cfg.RenderMode == OledRenderMode.TextFallback)
        {
            var (line1, line2) = _renderer.RenderTextFallback(screenToRender, displayed, cfg, alert);
            canvas = _renderer.RenderTextPreview(deviceSpec, line1, line2);
            sent = await _gameSense.SendTextFrameAsync(deviceSpec, line1, line2, ct);
        }
        else
        {
            byte[] packed = canvas.ToGameSenseBytes();
            sent = await _gameSense.SendBitmapFrameAsync(deviceSpec, packed, ct);
        }

        if (!sent)
            await _gameSense.SendHeartbeatAsync(ct);

        var frame = new RenderedFrame(
            canvas,
            deviceSpec,
            activeScreen,
            activeIdx,
            enabledCount,
            secondsRemaining,
            snapshot,
            alert,
            isPaused,
            sent);

        LastFrame = frame;
        FrameRendered?.Invoke(frame);
        return frame;
    }

    public async Task ForceRenderOnceAsync()
    {
        try
        {
            await StepOnceAsync(DateTime.UtcNow, _cts?.Token ?? CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            // Prevent fire-and-forget UI triggers from crashing the app
        }
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        _hardware.Initialize();

        while (!ct.IsCancellationRequested)
        {
            int intervalMs;
            lock (_stateLock) intervalMs = Math.Clamp(_config.RefreshIntervalMs, 250, 5000);

            try
            {
                await StepOnceAsync(DateTime.UtcNow, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                // Keep monitoring loop resilient
            }

            try
            {
                await Task.Delay(intervalMs, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void RecordHistorySamples(HardwareSnapshot snapshot, AppConfig config)
    {
        // Always track key telemetry metrics so sparklines have warm data immediately
        RecordMetric(snapshot, MetricType.CpuLoad, null, config);
        RecordMetric(snapshot, MetricType.CpuTemp, null, config);
        RecordMetric(snapshot, MetricType.GpuLoad, null, config);
        RecordMetric(snapshot, MetricType.GpuTemp, null, config);
        RecordMetric(snapshot, MetricType.RamPercent, null, config);
        RecordMetric(snapshot, MetricType.NetworkDownload, null, config);
        RecordMetric(snapshot, MetricType.NetworkUpload, null, config);

        foreach (var screen in config.Screens)
        {
            foreach (var slot in screen.Slots)
            {
                if (slot.PrimaryMetric != MetricType.None)
                    RecordMetric(snapshot, slot.PrimaryMetric, slot.CustomSensorId, config);
                if (slot.SecondaryMetric != MetricType.None)
                    RecordMetric(snapshot, slot.SecondaryMetric, slot.CustomSensorId, config);
            }
        }
    }

    private void RecordMetric(HardwareSnapshot snapshot, MetricType type, string? customSensorId, AppConfig config)
    {
        var resolved = MetricFormatter.Resolve(snapshot, type, config, customSensorId);
        if (resolved.NumericValue.HasValue)
        {
            string key = MetricFormatter.GetHistoryKey(type, customSensorId);
            _history.AddSample(key, resolved.NumericValue.Value);
        }
    }

    private List<ScreenConfig> GetEnabledScreensLocked() =>
        _config.Screens.Where(s => s.Enabled).ToList();

    private static int GetEffectiveDurationSeconds(AppConfig config, ScreenConfig screen) =>
        config.UseGlobalScreenDuration
            ? Math.Clamp(config.GlobalScreenDurationSeconds, 1, 300)
            : Math.Clamp(screen.DurationSeconds, 1, 300);

    private (int X, int Y) ComputePixelShiftLocked(AppConfig config, DateTime utcNow)
    {
        if (!config.EnablePixelShift)
            return (0, 0);

        if ((utcNow - _lastShiftUtc).TotalMinutes >= config.PixelShiftIntervalMinutes)
        {
            _lastShiftUtc = utcNow;
            _shiftStep = (_shiftStep + 1) % PixelShiftPattern.Length;
        }

        return PixelShiftPattern[_shiftStep];
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }
}
