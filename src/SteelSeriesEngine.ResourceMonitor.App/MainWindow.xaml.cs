using System.Windows;
using SteelSeriesEngine.ResourceMonitor.App.ViewModels;

namespace SteelSeriesEngine.ResourceMonitor.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
