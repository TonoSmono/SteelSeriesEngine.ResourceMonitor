using System.Windows;
using SteelSeriesEngine.ResourceMonitor.App.Services;
using SteelSeriesEngine.ResourceMonitor.App.ViewModels;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;

namespace SteelSeriesEngine.ResourceMonitor.App;

public partial class App : Application
{
    private MainViewModel? _viewModel;
    private TrayIconService? _trayService;
    private MainWindow? _mainWindow;
    private bool _isShuttingDown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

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

        _viewModel.StartMonitoring();

        bool startMinimized = _viewModel.StartMinimizedToTray
                              || e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        if (!startMinimized)
        {
            _mainWindow.Show();
        }
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null) return;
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
