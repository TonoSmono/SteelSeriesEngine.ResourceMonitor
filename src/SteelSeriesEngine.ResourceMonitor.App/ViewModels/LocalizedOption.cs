using CommunityToolkit.Mvvm.ComponentModel;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;

namespace SteelSeriesEngine.ResourceMonitor.App.ViewModels;

/// <summary>
/// ComboBox item whose label follows the UI language. Only the label changes, the item instance stays,
/// so switching the language never resets a selection. Instances live as long as the application.
/// </summary>
public sealed class LocalizedOption<T> : ObservableObject
{
    private readonly Func<string> _label;

    public T Value { get; }
    public string Label => _label();

    public LocalizedOption(T value, Func<string> label)
    {
        Value = value;
        _label = label;
        Localizer.Current.LanguageChanged += () => OnPropertyChanged(nameof(Label));
    }

    public LocalizedOption(T value, string resourceKey) : this(value, () => Localizer.Current[resourceKey])
    {
    }

    public override string ToString() => Label;
}
