using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using SteelSeriesEngine.ResourceMonitor.App.Services;
using SteelSeriesEngine.ResourceMonitor.Core.GameSense;
using SteelSeriesEngine.ResourceMonitor.Core.Hardware;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;
using SteelSeriesEngine.ResourceMonitor.Core.Models;
using SteelSeriesEngine.ResourceMonitor.Core.Orchestration;
using SteelSeriesEngine.ResourceMonitor.Core.Persistence;

namespace SteelSeriesEngine.ResourceMonitor.App.ViewModels;

public sealed record EnumOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

public sealed record SensorDisplayRow(
    string Identifier,
    string HardwareName,
    string HardwareType,
    string SensorName,
    string SensorType,
    string FormattedValue,
    string PickerLabel)
{
    public override string ToString() => PickerLabel;
}

public sealed partial class MainViewModel : ObservableObject, IAsyncDisposable
{
    private const string SystemLanguage = "";

    private static Localizer Strings => Localizer.Current;

    private readonly ConfigService _configService;
    private readonly HardwareMonitorService _hardware;
    private readonly GameSenseClient _gameSense;
    private readonly ScreenSchedulerService _scheduler;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _saveDebounceTimer;

    private bool _suppressConfigSync;
    private IReadOnlyList<SensorInfo> _latestSensors = [];
    private RenderedFrame? _lastFrame;
    private GameSenseConnectionState _connectionState = GameSenseConnectionState.Connecting;

    // Static option lists for ComboBoxes
    public IReadOnlyList<LocalizedOption<string>> LanguageOptions { get; } =
    [
        new(SystemLanguage, "Language_System"),
        new("uk", () => "Українська"),
        new("en", () => "English"),
        new("pl", () => "Polski")
    ];

    public IReadOnlyList<LocalizedOption<MetricType>> MetricOptions { get; } =
        MetricCatalog.All.Select(m => new LocalizedOption<MetricType>(m.Type, () => m.DisplayName)).ToList();

    public IReadOnlyList<LocalizedOption<LayoutTemplate>> LayoutOptions { get; } =
        CreateEnumOptions<LayoutTemplate>("Layout");

    public IReadOnlyList<LocalizedOption<SparklineStyle>> SparklineStyleOptions { get; } =
        CreateEnumOptions<SparklineStyle>("SparklineStyle");

    public IReadOnlyList<OledDeviceSpec> DeviceProfileOptions => OledDeviceSpec.All;

    public IReadOnlyList<LocalizedOption<OledRenderMode>> RenderModeOptions { get; } =
        CreateEnumOptions<OledRenderMode>("RenderMode");

    public IReadOnlyList<LocalizedOption<TemperatureUnit>> TemperatureUnitOptions { get; } =
        CreateEnumOptions<TemperatureUnit>("TemperatureUnit");

    public IReadOnlyList<EnumOption<NetworkSpeedUnit>> NetworkSpeedUnitOptions { get; } =
    [
        new(NetworkSpeedUnit.BytesPerSecond, "KB/s, MB/s"),
        new(NetworkSpeedUnit.BitsPerSecond, "Kbps, Mbps")
    ];

    public IReadOnlyList<int> DecimalPlaceOptions { get; } = [0, 1, 2];

    // Collections
    public ObservableCollection<ScreenItemViewModel> Screens { get; } = [];
    public ObservableCollection<SensorDisplayRow> FilteredSensors { get; } = [];
    public ObservableCollection<SensorDisplayRow> CustomSensorPickerItems { get; } = [];
    public ObservableCollection<LocalizedOption<string?>> GpuDeviceOptions { get; } = [CreateAutoOption()];
    public ObservableCollection<LocalizedOption<string?>> NetworkInterfaceOptions { get; } = [CreateAutoOption()];
    public ObservableCollection<LocalizedOption<string?>> StorageDriveOptions { get; } = [CreateAutoOption()];

    // Live Preview & Status
    [ObservableProperty] private WriteableBitmap? _oledPreviewBitmap;
    [ObservableProperty] private int _previewDisplayWidth = 512;
    [ObservableProperty] private int _previewDisplayHeight = 160;
    [ObservableProperty] private string _activeScreenTitle = string.Empty;
    [ObservableProperty] private string _activeScreenCounter = "0 / 0";
    [ObservableProperty] private string _secondsRemainingText = "--";
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private bool _isSelectedScreenPinned;
    [ObservableProperty] private string _connectionStatusText = string.Empty;
    [ObservableProperty] private Brush _connectionStatusBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11));
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveStatusText))]
    private LocalizedText _saveStatus = new("Save_Saved");
    public string SaveStatusText => SaveStatus.ToString();
    [ObservableProperty] private bool _isAlertActive;
    [ObservableProperty] private string _alertBannerText = string.Empty;
    [ObservableProperty] private string _currentCpuTempText = "--";
    [ObservableProperty] private string _currentGpuTempText = "--";

    // Admin warning
    public bool IsAdministrator { get; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAdminWarning))]
    private bool _showDriverWarning = !PawnIoSetup.IsDriverInstalled();
    public bool CanInstallDriver { get; } = PawnIoSetup.IsBundled();
    public bool MustDownloadDriver => !CanInstallDriver;
    public bool ShowAdminWarning => !IsAdministrator && !ShowDriverWarning;

    // Editor selection
    [ObservableProperty] private ScreenItemViewModel? _selectedScreen;
    [ObservableProperty] private string _sensorSearchText = string.Empty;

    // General Settings (two-way bound)
    [ObservableProperty] private string _selectedLanguage = SystemLanguage;
    [ObservableProperty] private OledDeviceProfile _deviceProfile;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTextMode))]
    private OledRenderMode _renderMode;
    public bool IsTextMode => RenderMode == OledRenderMode.TextFallback;
    [ObservableProperty] private int _refreshIntervalMs;
    [ObservableProperty] private bool _useGlobalScreenDuration;
    [ObservableProperty] private int _globalScreenDurationSeconds;
    [ObservableProperty] private TemperatureUnit _temperatureUnit;
    [ObservableProperty] private NetworkSpeedUnit _networkSpeedUnit;
    [ObservableProperty] private LocalizedOption<string?> _selectedGpu;
    [ObservableProperty] private LocalizedOption<string?> _selectedNetworkInterface;
    [ObservableProperty] private LocalizedOption<string?> _selectedStorageDrive;
    [ObservableProperty] private bool _enablePixelShift;
    [ObservableProperty] private int _pixelShiftIntervalMinutes;
    [ObservableProperty] private bool _startMinimizedToTray;
    [ObservableProperty] private bool _minimizeToTrayOnClose;
    [ObservableProperty] private bool _startWithWindows;

    // Temperature Alert Settings
    [ObservableProperty] private bool _tempAlertEnabled;
    [ObservableProperty] private double _cpuTempThresholdC;
    [ObservableProperty] private double _gpuTempThresholdC;
    [ObservableProperty] private bool _tempAlertFlashInvert;
    [ObservableProperty] private bool _tempAlertOverrideScreen;

    public string ConfigFilePath => _configService.ConfigFilePath;

    public event Action<bool, string?>? TrayStateUpdated;
    public event Action? RestartAsAdminSucceeded;

    public MainViewModel()
    {
        _dispatcher = Application.Current.Dispatcher;
        IsAdministrator = WindowsSystemHelper.IsRunningAsAdministrator();

        _configService = new ConfigService();
        var initialConfig = _configService.Load();
        initialConfig.StartWithWindows = WindowsSystemHelper.IsStartupEnabled();
        Strings.SetLanguage(initialConfig.Language);
        ScreenNames.Localize(initialConfig);

        _selectedGpu = GpuDeviceOptions[0];
        _selectedNetworkInterface = NetworkInterfaceOptions[0];
        _selectedStorageDrive = StorageDriveOptions[0];

        _hardware = new HardwareMonitorService();
        _gameSense = new GameSenseClient();
        _scheduler = new ScreenSchedulerService(_hardware, _gameSense, initialConfig);

        _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _saveDebounceTimer.Tick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
            PersistConfigNow();
        };

        ApplyConfigToViewModel(initialConfig);
        RefreshLanguage();
        Strings.LanguageChanged += RefreshLanguage;

        _gameSense.StateChanged += OnGameSenseStateChanged;
        _scheduler.FrameRendered += OnFrameRendered;
    }

    public void StartMonitoring()
    {
        _scheduler.Start();
    }

    public AppConfig BuildCurrentConfig()
    {
        return new AppConfig
        {
            ConfigVersion = AppConfig.CurrentVersion,
            Language = AppLanguage.Normalize(SelectedLanguage),
            DeviceProfile = DeviceProfile,
            RenderMode = RenderMode,
            RefreshIntervalMs = Math.Clamp(RefreshIntervalMs, 250, 5000),
            UseGlobalScreenDuration = UseGlobalScreenDuration,
            GlobalScreenDurationSeconds = Math.Clamp(GlobalScreenDurationSeconds, 1, 300),
            TemperatureUnit = TemperatureUnit,
            NetworkSpeedUnit = NetworkSpeedUnit,
            SelectedGpuName = SelectedGpu.Value,
            SelectedNetworkInterface = SelectedNetworkInterface.Value,
            SelectedStorageDrive = SelectedStorageDrive.Value,
            EnablePixelShift = EnablePixelShift,
            PixelShiftIntervalMinutes = Math.Clamp(PixelShiftIntervalMinutes, 1, 60),
            StartMinimizedToTray = StartMinimizedToTray,
            MinimizeToTrayOnClose = MinimizeToTrayOnClose,
            StartWithWindows = StartWithWindows,
            TemperatureAlert = new TemperatureAlertConfig
            {
                Enabled = TempAlertEnabled,
                CpuTempThresholdC = Math.Clamp(CpuTempThresholdC, 40, 115),
                GpuTempThresholdC = Math.Clamp(GpuTempThresholdC, 40, 115),
                FlashInvert = TempAlertFlashInvert,
                OverrideActiveScreen = TempAlertOverrideScreen
            },
            Screens = Screens.Select(s => s.ToModel()).ToList()
        };
    }

    private void ApplyConfigToViewModel(AppConfig cfg)
    {
        _suppressConfigSync = true;
        try
        {
            SelectedLanguage = cfg.Language ?? SystemLanguage;
            ScreenNames.Localize(cfg);

            DeviceProfile = cfg.DeviceProfile;
            RenderMode = cfg.RenderMode;
            RefreshIntervalMs = cfg.RefreshIntervalMs;
            UseGlobalScreenDuration = cfg.UseGlobalScreenDuration;
            GlobalScreenDurationSeconds = cfg.GlobalScreenDurationSeconds;
            TemperatureUnit = cfg.TemperatureUnit;
            NetworkSpeedUnit = cfg.NetworkSpeedUnit;
            SelectedGpu = FindOrAddDevice(GpuDeviceOptions, cfg.SelectedGpuName);
            SelectedNetworkInterface = FindOrAddDevice(NetworkInterfaceOptions, cfg.SelectedNetworkInterface);
            SelectedStorageDrive = FindOrAddDevice(StorageDriveOptions, cfg.SelectedStorageDrive);
            EnablePixelShift = cfg.EnablePixelShift;
            PixelShiftIntervalMinutes = cfg.PixelShiftIntervalMinutes;
            StartMinimizedToTray = cfg.StartMinimizedToTray;
            MinimizeToTrayOnClose = cfg.MinimizeToTrayOnClose;
            StartWithWindows = cfg.StartWithWindows;

            TempAlertEnabled = cfg.TemperatureAlert.Enabled;
            CpuTempThresholdC = cfg.TemperatureAlert.CpuTempThresholdC;
            GpuTempThresholdC = cfg.TemperatureAlert.GpuTempThresholdC;
            TempAlertFlashInvert = cfg.TemperatureAlert.FlashInvert;
            TempAlertOverrideScreen = cfg.TemperatureAlert.OverrideActiveScreen;

            Screens.Clear();
            foreach (var screen in cfg.Screens)
                Screens.Add(new ScreenItemViewModel(screen, OnAnyConfigEdited));

            SelectedScreen = Screens.FirstOrDefault();
            UpdatePreviewDimensions(OledDeviceSpec.FromProfile(cfg.DeviceProfile));
        }
        finally
        {
            _suppressConfigSync = false;
        }
    }

    private static List<LocalizedOption<TEnum>> CreateEnumOptions<TEnum>(string keyPrefix) where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Select(v => new LocalizedOption<TEnum>(v, $"{keyPrefix}_{v}")).ToList();

    private static LocalizedOption<string?> CreateAutoOption() => new(null, "Device_Auto");

    private static LocalizedOption<string?> FindOrAddDevice(ObservableCollection<LocalizedOption<string?>> options, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return options[0];

        var option = options.FirstOrDefault(o => o.Value == name);
        if (option is null)
        {
            option = new LocalizedOption<string?>(name, () => name);
            options.Add(option);
        }
        return option;
    }

    /// <summary>Re-renders every text that is composed in code; XAML bindings and options refresh themselves.</summary>
    private void RefreshLanguage()
    {
        foreach (var screen in Screens)
            screen.RefreshLanguage();

        OnPropertyChanged(nameof(SaveStatusText));
        RefreshConnectionStatus();

        if (_lastFrame is not null)
            RefreshFrameTexts(_lastFrame);
        else
            ActiveScreenTitle = Strings["Status_Initializing"];
    }

    private void OnAnyConfigEdited()
    {
        if (_suppressConfigSync) return;

        var cfg = BuildCurrentConfig();
        _scheduler.UpdateConfig(cfg);
        _ = _scheduler.ForceRenderOnceAsync();

        SaveStatus = new("Save_Saving");
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private void PersistConfigNow()
    {
        try
        {
            var cfg = BuildCurrentConfig();
            _configService.Save(cfg);
            SaveStatus = new("Save_SavedAt", $"{DateTime.Now:HH:mm:ss}");
        }
        catch (Exception ex)
        {
            SaveStatus = new("Save_Error", ex.Message);
        }
    }

    private void OnGameSenseStateChanged(GameSenseConnectionState state, string? error)
    {
        _dispatcher.BeginInvoke(() =>
        {
            _connectionState = state;
            RefreshConnectionStatus();
        });
    }

    private void RefreshConnectionStatus()
    {
        (ConnectionStatusText, Color color) = _connectionState switch
        {
            GameSenseConnectionState.Connected => (Strings.Format("Connection_Connected", _gameSense.EndpointUrl), Color.FromRgb(34, 197, 94)),
            GameSenseConnectionState.Connecting => (Strings["Connection_Connecting"], Color.FromRgb(245, 158, 11)),
            GameSenseConnectionState.Error => (Strings.Format("Connection_Error", _gameSense.LastError ?? Strings["Connection_UnknownError"]), Color.FromRgb(239, 68, 68)),
            _ => (Strings["Connection_Disconnected"], Color.FromRgb(148, 163, 184))
        };
        ConnectionStatusBrush = new SolidColorBrush(color);
    }

    private void OnFrameRendered(RenderedFrame frame)
    {
        byte[] bgra = frame.Canvas.ToBgra32(onColor: 0xFFEAF6FF, offColor: 0xFF0A0D12);
        int width = frame.Canvas.Width;
        int height = frame.Canvas.Height;

        _dispatcher.BeginInvoke(() =>
        {
            UpdatePreviewDimensions(frame.DeviceSpec);

            if (OledPreviewBitmap is null || OledPreviewBitmap.PixelWidth != width || OledPreviewBitmap.PixelHeight != height)
            {
                OledPreviewBitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
            }

            OledPreviewBitmap.WritePixels(new Int32Rect(0, 0, width, height), bgra, width * 4, 0);

            IsPaused = frame.IsPaused;
            _lastFrame = frame;
            RefreshFrameTexts(frame);

            foreach (var s in Screens)
                s.IsCurrentlyActive = frame.ActiveScreen is not null && s.Id == frame.ActiveScreen.Id;

            IsAlertActive = frame.Alert.IsActive;
            UpdateHardwareOptionLists(frame.Snapshot);
            _latestSensors = frame.Snapshot.AllSensors;
            RefreshSensorsView();

            TrayStateUpdated?.Invoke(frame.IsPaused, ActiveScreenTitle);
        });
    }

    private void RefreshFrameTexts(RenderedFrame frame)
    {
        // Alert.Title is the Latin text drawn on the OLED; the window shows its translation.
        string alertTitle = frame.Alert.IsActive ? Strings[$"Alert_{frame.Alert.Kind}"] : string.Empty;

        ActiveScreenTitle = frame.Alert.IsActive && TempAlertOverrideScreen
            ? Strings.Format("Status_Alarm", alertTitle)
            : Screens.FirstOrDefault(s => s.Id == frame.ActiveScreen?.Id)?.Name
              ?? frame.ActiveScreen?.Name
              ?? Strings["Status_NoActiveScreens"];

        ActiveScreenCounter = frame.EnabledScreenCount > 0
            ? Strings.Format("Status_ScreenCounter", frame.ActiveScreenIndex + 1, frame.EnabledScreenCount)
            : "0 / 0";

        SecondsRemainingText = frame.IsPaused
            ? Strings["Status_Paused"]
            : IsSelectedScreenPinned
                ? Strings["Status_Pinned"]
                : frame.EnabledScreenCount <= 1
                    ? Strings["Status_Fixed"]
                    : $"{frame.SecondsRemaining:0.0} {Strings["Unit_Seconds"]}";

        AlertBannerText = frame.Alert.IsActive ? $"{alertTitle} — {frame.Alert.Detail}" : string.Empty;

        CurrentCpuTempText = frame.Snapshot.CpuTempC is > 0.1f
            ? $"{frame.Snapshot.CpuTempC.Value:0.0} °C"
            : Strings[ShowDriverWarning ? "Status_NoReadingDriver" : IsAdministrator ? "Status_NoReading" : "Status_NoReadingAdmin"];
        CurrentGpuTempText = frame.Snapshot.GpuTempC is > 0.1f
            ? $"{frame.Snapshot.GpuTempC.Value:0.0} °C"
            : Strings["Status_NoReading"];
    }

    private void UpdatePreviewDimensions(OledDeviceSpec spec)
    {
        int scale = spec.Height <= 40 ? 4 : 3;
        PreviewDisplayWidth = spec.Width * scale;
        PreviewDisplayHeight = spec.Height * scale;
    }

    private void UpdateHardwareOptionLists(HardwareSnapshot snapshot)
    {
        foreach (string gpu in snapshot.GpuDevices)
            FindOrAddDevice(GpuDeviceOptions, gpu);

        foreach (string nic in snapshot.NetworkInterfaces)
            FindOrAddDevice(NetworkInterfaceOptions, nic);

        foreach (string drive in snapshot.StorageDrives)
            FindOrAddDevice(StorageDriveOptions, drive);

        // Update custom sensor picker once or when count changes
        if (CustomSensorPickerItems.Count != snapshot.AllSensors.Count)
        {
            CustomSensorPickerItems.Clear();
            foreach (var s in snapshot.AllSensors)
            {
                string val = s.Value.HasValue ? $"{s.Value.Value:0.#}{s.Unit}" : "--";
                CustomSensorPickerItems.Add(new SensorDisplayRow(
                    s.Identifier,
                    s.HardwareName,
                    s.HardwareType,
                    s.SensorName,
                    s.SensorType,
                    val,
                    $"{s.HardwareName} / {s.SensorName} ({s.SensorType})"));
            }
        }
    }

    private void RefreshSensorsView()
    {
        string filter = SensorSearchText.Trim();
        FilteredSensors.Clear();

        foreach (var s in _latestSensors)
        {
            if (!string.IsNullOrEmpty(filter)
                && !s.HardwareName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                && !s.SensorName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                && !s.SensorType.Contains(filter, StringComparison.OrdinalIgnoreCase)
                && !s.Identifier.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string val = s.Value.HasValue ? $"{s.Value.Value:0.##} {s.Unit}".Trim() : "--";
            FilteredSensors.Add(new SensorDisplayRow(
                s.Identifier,
                s.HardwareName,
                s.HardwareType,
                s.SensorName,
                s.SensorType,
                val,
                $"{s.HardwareName} / {s.SensorName}"));
        }
    }

    // Commands — Playback
    [RelayCommand]
    private void TogglePause()
    {
        _scheduler.TogglePause();
        IsPaused = _scheduler.IsPaused;
        _ = _scheduler.ForceRenderOnceAsync();
    }

    [RelayCommand]
    private void NextScreen()
    {
        IsSelectedScreenPinned = false;
        _scheduler.NextScreen();
    }

    [RelayCommand]
    private void PreviousScreen()
    {
        IsSelectedScreenPinned = false;
        _scheduler.PreviousScreen();
    }

    [RelayCommand]
    private void TogglePinSelectedScreen()
    {
        if (IsSelectedScreenPinned)
        {
            IsSelectedScreenPinned = false;
            _scheduler.PinScreen(null);
        }
        else if (SelectedScreen is not null)
        {
            IsSelectedScreenPinned = true;
            _scheduler.PinScreen(SelectedScreen.Id);
        }
        _ = _scheduler.ForceRenderOnceAsync();
    }

    [RelayCommand]
    private void EnableGraphics() => RenderMode = OledRenderMode.Bitmap;

    // Commands — Screen management
    [RelayCommand]
    private void AddScreen()
    {
        var model = new ScreenConfig
        {
            Name = Strings.Format("Screen_Numbered", Screens.Count + 1),
            Enabled = true,
            DurationSeconds = 5,
            Layout = LayoutTemplate.TwoLines,
            ShowIcons = true,
            ShowDividers = true,
            Slots =
            [
                new WidgetSlotConfig { PrimaryMetric = MetricType.CpuLoad, SecondaryMetric = MetricType.CpuTemp, CustomLabel = "CPU", ShowProgressBar = true },
                new WidgetSlotConfig { PrimaryMetric = MetricType.RamPercent, SecondaryMetric = MetricType.RamUsedGb, CustomLabel = "RAM", ShowProgressBar = true }
            ]
        };

        var vm = new ScreenItemViewModel(model, OnAnyConfigEdited);
        Screens.Add(vm);
        SelectedScreen = vm;
        OnAnyConfigEdited();
    }

    [RelayCommand]
    private void DuplicateScreen()
    {
        if (SelectedScreen is null) return;
        var clone = SelectedScreen.ToModel().Clone();
        var vm = new ScreenItemViewModel(clone, OnAnyConfigEdited);
        int idx = Screens.IndexOf(SelectedScreen);
        Screens.Insert(idx + 1, vm);
        SelectedScreen = vm;
        OnAnyConfigEdited();
    }

    [RelayCommand]
    private void DeleteScreen()
    {
        if (SelectedScreen is null || Screens.Count <= 1) return;
        int idx = Screens.IndexOf(SelectedScreen);
        if (IsSelectedScreenPinned)
        {
            IsSelectedScreenPinned = false;
            _scheduler.PinScreen(null);
        }
        Screens.RemoveAt(idx);
        SelectedScreen = Screens[Math.Clamp(idx, 0, Screens.Count - 1)];
        OnAnyConfigEdited();
    }

    [RelayCommand]
    private void MoveScreenUp()
    {
        if (SelectedScreen is null) return;
        int idx = Screens.IndexOf(SelectedScreen);
        if (idx <= 0) return;
        Screens.Move(idx, idx - 1);
        OnAnyConfigEdited();
    }

    [RelayCommand]
    private void MoveScreenDown()
    {
        if (SelectedScreen is null) return;
        int idx = Screens.IndexOf(SelectedScreen);
        if (idx < 0 || idx >= Screens.Count - 1) return;
        Screens.Move(idx, idx + 1);
        OnAnyConfigEdited();
    }

    // Presets
    [RelayCommand]
    private void ApplyDefaultPreset() => ReplaceScreens(ConfigPresets.CreateDefault().Screens);

    [RelayCommand]
    private void ApplyMinimalPreset() => ReplaceScreens(ConfigPresets.CreateMinimalPresetScreens());

    [RelayCommand]
    private void ApplyTelemetryGridPreset() => ReplaceScreens(ConfigPresets.CreateTelemetryGridPresetScreens());

    private void ReplaceScreens(List<ScreenConfig> newScreens)
    {
        _suppressConfigSync = true;
        try
        {
            IsSelectedScreenPinned = false;
            _scheduler.PinScreen(null);
            Screens.Clear();
            foreach (var s in newScreens)
                Screens.Add(new ScreenItemViewModel(s, OnAnyConfigEdited));
            SelectedScreen = Screens.FirstOrDefault();
        }
        finally
        {
            _suppressConfigSync = false;
        }
        OnAnyConfigEdited();
    }

    // Alerts
    [RelayCommand]
    private void TestAlert()
    {
        _scheduler.TriggerTestAlert(TimeSpan.FromSeconds(4));
    }

    // Config Import / Export / Reset
    [RelayCommand]
    private void ExportConfig()
    {
        var dialog = new SaveFileDialog
        {
            Title = Strings["Dialog_ExportTitle"],
            Filter = $"{Strings["Dialog_JsonFiles"]} (*.json)|*.json",
            FileName = "steelseries-resource-monitor-config.json"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                _configService.ExportTo(BuildCurrentConfig(), dialog.FileName);
                SaveStatus = new("Save_Exported");
            }
            catch (Exception ex)
            {
                MessageBox.Show(Strings.Format("Dialog_ExportFailed", ex.Message), Strings["Dialog_ExportFailedTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    [RelayCommand]
    private void ImportConfig()
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings["Dialog_ImportTitle"],
            Filter = $"{Strings["Dialog_JsonFiles"]} (*.json)|*.json"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var imported = _configService.ImportFrom(dialog.FileName);
                imported.Language ??= AppLanguage.Normalize(SelectedLanguage);
                ApplyConfigToViewModel(imported);
                OnAnyConfigEdited();
                SaveStatus = new("Save_Imported");
            }
            catch (Exception ex)
            {
                MessageBox.Show(Strings.Format("Dialog_ImportFailed", ex.Message), Strings["Dialog_ImportFailedTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        var result = MessageBox.Show(
            Strings["Dialog_ResetConfirm"],
            Strings["Dialog_ResetTitle"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            var defaults = ConfigPresets.CreateDefault();
            defaults.Language = AppLanguage.Normalize(SelectedLanguage);
            ApplyConfigToViewModel(defaults);
            OnAnyConfigEdited();
        }
    }

    [RelayCommand]
    private void OpenDriverSite() => WindowsSystemHelper.OpenUrl(PawnIoSetup.Website);

    [RelayCommand]
    private async Task InstallDriverAsync()
    {
        var result = await PawnIoSetup.RunAsync();
        if (result == PawnIoSetupResult.NotInstalled) return;

        ShowDriverWarning = false;
        if (result == PawnIoSetupResult.RestartRequired)
            MessageBox.Show(Strings["Driver_RestartWindows"], "SteelSeriesEngine.ResourceMonitor", MessageBoxButton.OK, MessageBoxImage.Information);
        else if (IsAdministrator)
            await Task.Run(_hardware.Reload);
        // Without admin rights the banner now offers to restart elevated, which opens the driver as well.
    }

    [RelayCommand]
    private void RestartAsAdmin()
    {
        PersistConfigNow();
        if (WindowsSystemHelper.RestartAsAdministrator())
            RestartAsAdminSucceeded?.Invoke();
    }

    // Property change hooks for instant live updates
    partial void OnSelectedScreenChanged(ScreenItemViewModel? value)
    {
        if (IsSelectedScreenPinned && value is not null)
        {
            _scheduler.PinScreen(value.Id);
            _ = _scheduler.ForceRenderOnceAsync();
        }
    }

    partial void OnSensorSearchTextChanged(string value) => RefreshSensorsView();

    partial void OnSelectedLanguageChanged(string value)
    {
        Strings.SetLanguage(value);
        OnAnyConfigEdited();
    }

    partial void OnDeviceProfileChanged(OledDeviceProfile value)
    {
        UpdatePreviewDimensions(OledDeviceSpec.FromProfile(value));
        OnAnyConfigEdited();
    }
    partial void OnRenderModeChanged(OledRenderMode value) => OnAnyConfigEdited();
    partial void OnRefreshIntervalMsChanged(int value) => OnAnyConfigEdited();
    partial void OnUseGlobalScreenDurationChanged(bool value) => OnAnyConfigEdited();
    partial void OnGlobalScreenDurationSecondsChanged(int value) => OnAnyConfigEdited();
    partial void OnTemperatureUnitChanged(TemperatureUnit value) => OnAnyConfigEdited();
    partial void OnNetworkSpeedUnitChanged(NetworkSpeedUnit value) => OnAnyConfigEdited();
    partial void OnSelectedGpuChanged(LocalizedOption<string?> value) => OnAnyConfigEdited();
    partial void OnSelectedNetworkInterfaceChanged(LocalizedOption<string?> value) => OnAnyConfigEdited();
    partial void OnSelectedStorageDriveChanged(LocalizedOption<string?> value) => OnAnyConfigEdited();
    partial void OnEnablePixelShiftChanged(bool value) => OnAnyConfigEdited();
    partial void OnPixelShiftIntervalMinutesChanged(int value) => OnAnyConfigEdited();
    partial void OnStartMinimizedToTrayChanged(bool value) => OnAnyConfigEdited();
    partial void OnMinimizeToTrayOnCloseChanged(bool value) => OnAnyConfigEdited();
    partial void OnStartWithWindowsChanged(bool value)
    {
        if (!_suppressConfigSync)
            WindowsSystemHelper.SetStartupEnabled(value);
        OnAnyConfigEdited();
    }

    partial void OnTempAlertEnabledChanged(bool value) => OnAnyConfigEdited();
    partial void OnCpuTempThresholdCChanged(double value) => OnAnyConfigEdited();
    partial void OnGpuTempThresholdCChanged(double value) => OnAnyConfigEdited();
    partial void OnTempAlertFlashInvertChanged(bool value) => OnAnyConfigEdited();
    partial void OnTempAlertOverrideScreenChanged(bool value) => OnAnyConfigEdited();

    public async ValueTask DisposeAsync()
    {
        _saveDebounceTimer.Stop();
        PersistConfigNow();

        Strings.LanguageChanged -= RefreshLanguage;
        _gameSense.StateChanged -= OnGameSenseStateChanged;
        _scheduler.FrameRendered -= OnFrameRendered;

        await _scheduler.DisposeAsync();
        await _gameSense.DisposeAsync();
        _hardware.Dispose();
    }
}
