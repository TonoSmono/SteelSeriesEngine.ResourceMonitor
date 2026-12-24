using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SteelSeriesEngine.ResourceMonitor.App.Services;

/// <summary>
/// By default WPF changes the selection of a focused, closed ComboBox on mouse wheel, so scrolling the
/// settings page silently switched the device or rendering mode. Here the wheel scrolls the page instead.
/// </summary>
public static class ComboBoxWheelGuard
{
    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(ComboBox), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnPreviewMouseWheel));

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var comboBox = (ComboBox)sender;
        if (comboBox.IsDropDownOpen || e.Handled) return;

        e.Handled = true;
        if (VisualTreeHelper.GetParent(comboBox) is UIElement parent)
        {
            parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = comboBox
            });
        }
    }
}
