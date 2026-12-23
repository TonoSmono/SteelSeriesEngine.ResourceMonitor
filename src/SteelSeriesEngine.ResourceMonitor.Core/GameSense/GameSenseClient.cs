using System.Text;
using System.Text.Json;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;
using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.Core.GameSense;

public enum GameSenseConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Error
}

public interface IGameSenseClient : IAsyncDisposable
{
    GameSenseConnectionState State { get; }
    string? EndpointUrl { get; }
    string? LastError { get; }
    event Action<GameSenseConnectionState, string?>? StateChanged;

    Task<bool> EnsureConnectedAsync(OledDeviceSpec deviceSpec, OledRenderMode renderMode, CancellationToken ct = default);
    Task<bool> SendBitmapFrameAsync(OledDeviceSpec deviceSpec, byte[] packedBytes, CancellationToken ct = default);
    Task<bool> SendTextFrameAsync(OledDeviceSpec deviceSpec, string line1, string line2, CancellationToken ct = default);
    Task SendHeartbeatAsync(CancellationToken ct = default);
    Task StopGameAsync(CancellationToken ct = default);
}

public sealed class GameSenseClient : IGameSenseClient
{
    public const string GameName = "DOTNET_RESOURCE_MONITOR";
    public const string BitmapEventName = "OLED_BITMAP_UPDATE";
    public const string TextEventName = "OLED_TEXT_UPDATE";

    private readonly HttpClient _httpClient;
    private readonly Func<string?> _addressResolver;
    private readonly SemaphoreSlim _connectLock = new(1, 1);

    private string? _baseUrl;
    private LocalizedText? _lastError;
    private OledDeviceSpec? _boundDevice;
    private OledRenderMode? _boundMode;
    private int _frameCounter;
    private DateTime _lastHeartbeatUtc = DateTime.MinValue;
    private DateTime _nextReconnectAttemptUtc = DateTime.MinValue;

    public GameSenseConnectionState State { get; private set; } = GameSenseConnectionState.Disconnected;
    public string? EndpointUrl => _baseUrl;
    /// <summary>Last error in the active UI language.</summary>
    public string? LastError => _lastError?.ToString();
    public event Action<GameSenseConnectionState, string?>? StateChanged;

    public GameSenseClient(HttpClient? httpClient = null, Func<string?>? addressResolver = null)
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        _addressResolver = addressResolver ?? ReadAddressFromCoreProps;
    }

    public static string? ReadAddressFromCoreProps()
    {
        try
        {
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "SteelSeries", "SteelSeries Engine 3", "coreProps.json");

            if (!File.Exists(path))
                return null;

            string json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("address", out var address))
            {
                string? value = address.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                    return value.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                        ? value.TrimEnd('/')
                        : "http://" + value.TrimEnd('/');
            }
        }
        catch
        {
            // Handled by caller
        }
        return null;
    }

    public async Task<bool> EnsureConnectedAsync(OledDeviceSpec deviceSpec, OledRenderMode renderMode, CancellationToken ct = default)
    {
        if (State == GameSenseConnectionState.Connected
            && _boundDevice == deviceSpec
            && _boundMode == renderMode
            && !string.IsNullOrEmpty(_baseUrl))
        {
            return true;
        }

        if (DateTime.UtcNow < _nextReconnectAttemptUtc && _boundDevice == deviceSpec && _boundMode == renderMode)
            return false;

        await _connectLock.WaitAsync(ct);
        try
        {
            if (State == GameSenseConnectionState.Connected
                && _boundDevice == deviceSpec
                && _boundMode == renderMode
                && !string.IsNullOrEmpty(_baseUrl))
            {
                return true;
            }

            SetState(GameSenseConnectionState.Connecting, null);

            string? address = _addressResolver();
            if (string.IsNullOrWhiteSpace(address))
            {
                _nextReconnectAttemptUtc = DateTime.UtcNow.AddSeconds(3);
                SetState(GameSenseConnectionState.Error, new LocalizedText("GameSense_CorePropsMissing"));
                return false;
            }

            _baseUrl = address;

            // 1. Register metadata
            var metadata = new Dictionary<string, object>
            {
                ["game"] = GameName,
                ["game_display_name"] = "SteelSeriesEngine.ResourceMonitor",
                ["developer"] = "MM",
                ["deinitialize_timer_length_ms"] = 15000
            };

            if (!await PostJsonAsync($"{_baseUrl}/game_metadata", metadata, ct))
            {
                _nextReconnectAttemptUtc = DateTime.UtcNow.AddSeconds(3);
                return false;
            }

            // 2. Bind event for selected mode & device
            bool bound = renderMode == OledRenderMode.Bitmap
                ? await BindBitmapEventAsync(deviceSpec, ct)
                : await BindTextEventAsync(deviceSpec, ct);

            if (!bound)
            {
                _nextReconnectAttemptUtc = DateTime.UtcNow.AddSeconds(3);
                return false;
            }

            _boundDevice = deviceSpec;
            _boundMode = renderMode;
            _lastHeartbeatUtc = DateTime.UtcNow;
            SetState(GameSenseConnectionState.Connected, null);
            return true;
        }
        finally
        {
            _connectLock.Release();
        }
    }

    private async Task<bool> BindBitmapEventAsync(OledDeviceSpec deviceSpec, CancellationToken ct)
    {
        var blankImage = new int[deviceSpec.ByteLength];

        var bind = new Dictionary<string, object>
        {
            ["game"] = GameName,
            ["event"] = BitmapEventName,
            ["value_optional"] = true,
            ["handlers"] = new object[]
            {
                new Dictionary<string, object>
                {
                    ["device-type"] = deviceSpec.DeviceType,
                    ["zone"] = "one",
                    ["mode"] = "screen",
                    ["datas"] = new object[]
                    {
                        new Dictionary<string, object>
                        {
                            ["has-text"] = false,
                            ["image-data"] = blankImage
                        }
                    }
                }
            }
        };

        return await PostJsonAsync($"{_baseUrl}/bind_game_event", bind, ct);
    }

    private async Task<bool> BindTextEventAsync(OledDeviceSpec deviceSpec, CancellationToken ct)
    {
        var bind = new Dictionary<string, object>
        {
            ["game"] = GameName,
            ["event"] = TextEventName,
            ["value_optional"] = true,
            ["handlers"] = new object[]
            {
                new Dictionary<string, object>
                {
                    ["device-type"] = deviceSpec.DeviceType,
                    ["zone"] = "one",
                    ["mode"] = "screen",
                    ["datas"] = new object[]
                    {
                        new Dictionary<string, object>
                        {
                            ["lines"] = new object[]
                            {
                                new Dictionary<string, object>
                                {
                                    ["has-text"] = true,
                                    ["context-frame-key"] = "line1"
                                },
                                new Dictionary<string, object>
                                {
                                    ["has-text"] = true,
                                    ["context-frame-key"] = "line2"
                                }
                            }
                        }
                    }
                }
            }
        };

        return await PostJsonAsync($"{_baseUrl}/bind_game_event", bind, ct);
    }

    public async Task<bool> SendBitmapFrameAsync(OledDeviceSpec deviceSpec, byte[] packedBytes, CancellationToken ct = default)
    {
        if (!await EnsureConnectedAsync(deviceSpec, OledRenderMode.Bitmap, ct))
            return false;

        // System.Text.Json serializes byte[] as Base64; GameSense requires an integer JSON array [0..255].
        var intArray = new int[packedBytes.Length];
        for (int i = 0; i < packedBytes.Length; i++)
            intArray[i] = packedBytes[i];

        int tickValue = Interlocked.Increment(ref _frameCounter) % 100000;

        var payload = new Dictionary<string, object>
        {
            ["game"] = GameName,
            ["event"] = BitmapEventName,
            ["data"] = new Dictionary<string, object>
            {
                ["value"] = tickValue,
                ["frame"] = new Dictionary<string, object>
                {
                    [deviceSpec.FrameKey] = intArray
                }
            }
        };

        bool ok = await PostJsonAsync($"{_baseUrl}/game_event", payload, ct);
        if (ok)
        {
            _lastHeartbeatUtc = DateTime.UtcNow;
        }
        else
        {
            _boundDevice = null;
            _nextReconnectAttemptUtc = DateTime.UtcNow.AddSeconds(2);
        }
        return ok;
    }

    public async Task<bool> SendTextFrameAsync(OledDeviceSpec deviceSpec, string line1, string line2, CancellationToken ct = default)
    {
        if (!await EnsureConnectedAsync(deviceSpec, OledRenderMode.TextFallback, ct))
            return false;

        int tickValue = Interlocked.Increment(ref _frameCounter) % 100000;

        var payload = new Dictionary<string, object>
        {
            ["game"] = GameName,
            ["event"] = TextEventName,
            ["data"] = new Dictionary<string, object>
            {
                ["value"] = tickValue,
                ["frame"] = new Dictionary<string, object>
                {
                    ["line1"] = line1,
                    ["line2"] = line2
                }
            }
        };

        bool ok = await PostJsonAsync($"{_baseUrl}/game_event", payload, ct);
        if (ok)
        {
            _lastHeartbeatUtc = DateTime.UtcNow;
        }
        else
        {
            _boundDevice = null;
            _nextReconnectAttemptUtc = DateTime.UtcNow.AddSeconds(2);
        }
        return ok;
    }

    public async Task SendHeartbeatAsync(CancellationToken ct = default)
    {
        if (State != GameSenseConnectionState.Connected || string.IsNullOrEmpty(_baseUrl))
            return;

        if ((DateTime.UtcNow - _lastHeartbeatUtc).TotalSeconds < 8)
            return;

        var payload = new Dictionary<string, object> { ["game"] = GameName };
        if (await PostJsonAsync($"{_baseUrl}/game_heartbeat", payload, ct))
            _lastHeartbeatUtc = DateTime.UtcNow;
    }

    public async Task StopGameAsync(CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_baseUrl))
            return;

        try
        {
            var payload = new Dictionary<string, object> { ["game"] = GameName };
            await PostJsonAsync($"{_baseUrl}/stop_game", payload, ct);
        }
        catch
        {
            // Best-effort cleanup
        }
        finally
        {
            _boundDevice = null;
            SetState(GameSenseConnectionState.Disconnected, null);
        }
    }

    private async Task<bool> PostJsonAsync(string url, object payload, CancellationToken ct)
    {
        try
        {
            string json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync(url, content, ct);

            if (response.IsSuccessStatusCode)
                return true;

            string body = await response.Content.ReadAsStringAsync(ct);
            SetState(GameSenseConnectionState.Error, new LocalizedText("GameSense_ApiError", $"{(int)response.StatusCode}: {body}"));
            return false;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            SetState(GameSenseConnectionState.Error, new LocalizedText("GameSense_NoConnection", ex.Message));
            return false;
        }
    }

    private void SetState(GameSenseConnectionState state, LocalizedText? error)
    {
        bool changed = State != state || _lastError != error;
        State = state;
        _lastError = error;
        if (changed)
            StateChanged?.Invoke(state, LastError);
    }

    public async ValueTask DisposeAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        await StopGameAsync(cts.Token);
        _connectLock.Dispose();
    }
}
