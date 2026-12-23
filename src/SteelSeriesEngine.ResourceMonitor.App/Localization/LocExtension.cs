using System.Windows.Data;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;

namespace SteelSeriesEngine.ResourceMonitor.App.Localization;

/// <summary>
/// XAML usage: <c>Text="{loc:Loc Tab_Settings}"</c>. It is a binding to the localizer's indexer,
/// so the text updates in place when the language changes. Also valid in style setters.
/// </summary>
public sealed class LocExtension : Binding
{
    public LocExtension(string key) : base($"[{key}]")
    {
        Source = Localizer.Current;
        Mode = BindingMode.OneWay;
    }
}
