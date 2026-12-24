using System.Windows;
using SteelSeriesEngine.ResourceMonitor.App.Services;
using SteelSeriesEngine.ResourceMonitor.App.ViewModels;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;

namespace SteelSeriesEngine.ResourceMonitor.App;

public partial class App : Application
{
    private SingleInstanceGuard? _instanceGuard;
    private MainViewModel? _viewModel;
    private TrayIconService? _trayService;
    private MainWindow? _mainWindow;
    private bool _isShuttingDown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool minimizedArg = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        // Must run before the config is loaded: a copy being replaced saves its settings on exit.
        _instanceGuard = SingleInstanceGuard.TryAcquire(
            WindowsSystemHelper.IsRunningAsAdministrator(), showExisting: !minimizedArg, out bool timedOut);
        if (_instanceGuard is null)
        {
            if (timedOut)
                MessageBox.Show(Localizer.Current["App_AlreadyRunning"], "SteelSeriesEngine.ResourceMonitor", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        ComboBoxWheelGuard.Register();

        _viewModel = new MainViewModel();
        _trayService = new TrayIconService();
        _mainWindow = new MainWindow(_viewModel);

        _viewModel.TrayStateUpdated += (paused, screenName) => _trayService.UpdateState(paused, screenName);
        _viewModel.RestartAsAdminSucceeded += () => _ = ShutdownGracefullyAsync();

        _trayService.ShowWindowRequested += () => Dispatcher.Invoke(ShowMainWindow);
        _trayService.TogglePauseRequested += () => Dispatcher.Invoke(() => _viewModel.TogglePauseCommand.Execute(null));
        _trayService.NextScreenRequested += () => Dispatcher.Invoke(() => _viewModel.NextScreenCommand.Execute(null));
        _trayService.PreviousScreenRequested += () => Dispatcher.Invoke(() => _viewModel.PreviousScreenCommand.Execute(null));
        _trayService.ExitRequested += () => Dispatcher.Invoke(() => _ = ShutdownGracefullyAsync());

        _mainWindow.Closing += (_, args) =>
        {
            if (!_isShuttingDown && _viewModel.MinimizeToTrayOnClose)
            {
                args.Cancel = true;
                _mainWindow.Hide();
                _trayService.ShowBalloon("SteelSeriesEngine.ResourceMonitor", Localizer.Current["Tray_RunningInBackground"]);
            }
            else if (!_isShuttingDown)
            {
                args.Cancel = true;
                _ = ShutdownGracefullyAsync();
            }
        };

        _instanceGuard.ShowRequested += () => Dispatcher.BeginInvoke(ShowMainWindow);
        _instanceGuard.ExitRequested += () => Dispatcher.BeginInvoke(() => _ = ShutdownGracefullyAsync());
        _instanceGuard.Listen();

        _viewModel.StartMonitoring();

        if (!_viewModel.StartMinimizedToTray && !minimizedArg)
        {
            _mainWindow.Show();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Released last, so a waiting copy starts only after settings are saved and the GameSense session is closed.
        _instanceGuard?.Dispose();
        base.OnExit(e);
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null || _isShuttingDown) return;
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private async Task ShutdownGracefullyAsync()
    {
        if (_isShuttingDown) return;
        _isShuttingDown = true;

        try
        {
            _trayService?.Dispose();
            if (_viewModel is not null)
                await _viewModel.DisposeAsync();
        }
        finally
        {
            Shutdown();
        }
    }
}
