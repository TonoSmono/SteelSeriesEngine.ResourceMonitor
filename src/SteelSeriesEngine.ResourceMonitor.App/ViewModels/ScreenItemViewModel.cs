using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;
using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.App.ViewModels;

public sealed partial class WidgetSlotViewModel : ObservableObject
{
    private readonly Action _onChanged;
    private bool _suppressNotification;

    public int SlotIndex { get; }
    public string SlotHeader => Localizer.Current.Format("Screen_SlotHeader", SlotIndex + 1);

    [ObservableProperty] private MetricType _primaryMetric;
    [ObservableProperty] private MetricType _secondaryMetric;
    [ObservableProperty] private string _customLabel = string.Empty;
    [ObservableProperty] private string? _customSensorId;
    [ObservableProperty] private bool _showProgressBar;
    [ObservableProperty] private bool _showIcon;
    [ObservableProperty] private int _decimalPlaces;
    [ObservableProperty] private SparklineStyle _sparklineStyle;

    [ObservableProperty] private bool _supportsSecondary;
    [ObservableProperty] private bool _supportsProgressBar;
    [ObservableProperty] private bool _supportsSparklineStyle;

    public bool IsCustomSensor => PrimaryMetric == MetricType.CustomSensor;

    public WidgetSlotViewModel(int index, WidgetSlotConfig model, LayoutTemplate parentLayout, Action onChanged)
    {
        SlotIndex = index;
        _onChanged = onChanged;
        _suppressNotification = true;

        PrimaryMetric = model.PrimaryMetric;
        SecondaryMetric = model.SecondaryMetric;
        CustomLabel = model.CustomLabel ?? string.Empty;
        CustomSensorId = model.CustomSensorId;
        ShowProgressBar = model.ShowProgressBar;
        ShowIcon = model.ShowIcon;
        DecimalPlaces = model.DecimalPlaces;
        SparklineStyle = model.SparklineStyle;
        UpdateCapabilitiesForLayout(parentLayout);

        _suppressNotification = false;
    }

    public void RefreshLanguage() => OnPropertyChanged(nameof(SlotHeader));

    public void UpdateCapabilitiesForLayout(LayoutTemplate layout)
    {
        SupportsSecondary = layout is LayoutTemplate.TwoLines or LayoutTemplate.ThreeLines or LayoutTemplate.Sparkline or LayoutTemplate.HeroSingle;
        SupportsProgressBar = layout is LayoutTemplate.TwoLines or LayoutTemplate.HeroSingle;
        SupportsSparklineStyle = layout == LayoutTemplate.Sparkline;
    }

    public WidgetSlotConfig ToModel() => new()
    {
        PrimaryMetric = PrimaryMetric,
        SecondaryMetric = SecondaryMetric,
        CustomLabel = string.IsNullOrWhiteSpace(CustomLabel) ? null : CustomLabel.Trim(),
        CustomSensorId = CustomSensorId,
        ShowProgressBar = ShowProgressBar,
        ShowIcon = ShowIcon,
        DecimalPlaces = Math.Clamp(DecimalPlaces, 0, 2),
        SparklineStyle = SparklineStyle
    };

    partial void OnPrimaryMetricChanged(MetricType value)
    {
        OnPropertyChanged(nameof(IsCustomSensor));
        Notify();
    }
    partial void OnSecondaryMetricChanged(MetricType value) => Notify();
    partial void OnCustomLabelChanged(string value) => Notify();
    partial void OnCustomSensorIdChanged(string? value) => Notify();
    partial void OnShowProgressBarChanged(bool value) => Notify();
    partial void OnShowIconChanged(bool value) => Notify();
    partial void OnDecimalPlacesChanged(int value) => Notify();
    partial void OnSparklineStyleChanged(SparklineStyle value) => Notify();

    private void Notify()
    {
        if (!_suppressNotification)
            _onChanged();
    }
}

public sealed partial class ScreenItemViewModel : ObservableObject
{
    private readonly Action _onChanged;
    private readonly EditableScreenName _screenName;
    private bool _suppressNotification;

    public string Id { get; }

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private int _durationSeconds;
    [ObservableProperty] private LayoutTemplate _layout;
    [ObservableProperty] private bool _showIcons;
    [ObservableProperty] private bool _showDividers;
    [ObservableProperty] private bool _invertColors;
    [ObservableProperty] private bool _isCurrentlyActive;

    public ObservableCollection<WidgetSlotViewModel> Slots { get; } = [];

    public string LayoutDisplayName => MetricCatalog.GetLayoutDisplayName(Layout);
    public string SummaryLine => $"{LayoutDisplayName}  •  {DurationSeconds}{Localizer.Current["Unit_Seconds"]}";

    public ScreenItemViewModel(ScreenConfig model, Action onChanged)
    {
        Id = string.IsNullOrWhiteSpace(model.Id) ? Guid.NewGuid().ToString("N") : model.Id;
        _onChanged = onChanged;
        _suppressNotification = true;

        _screenName = new EditableScreenName(model.Name, model.NameKey);
        Name = model.Name;
        Enabled = model.Enabled;
        DurationSeconds = Math.Clamp(model.DurationSeconds, 1, 300);
        Layout = model.Layout;
        ShowIcons = model.ShowIcons;
        ShowDividers = model.ShowDividers;
        InvertColors = model.InvertColors;

        int required = MetricCatalog.GetRequiredSlotCount(model.Layout);
        for (int i = 0; i < Math.Max(required, model.Slots.Count); i++)
        {
            var slotModel = i < model.Slots.Count
                ? model.Slots[i]
                : new WidgetSlotConfig { PrimaryMetric = MetricType.None };
            if (i < required)
                Slots.Add(new WidgetSlotViewModel(i, slotModel, model.Layout, onChanged));
        }

        _suppressNotification = false;
    }

    public ScreenConfig ToModel() => new()
    {
        Id = Id,
        Name = string.IsNullOrWhiteSpace(Name) ? Localizer.Current["Screen_Fallback"] : Name.Trim(),
        NameKey = _screenName.Key,
        Enabled = Enabled,
        DurationSeconds = Math.Clamp(DurationSeconds, 1, 300),
        Layout = Layout,
        ShowIcons = ShowIcons,
        ShowDividers = ShowDividers,
        InvertColors = InvertColors,
        Slots = Slots.Select(s => s.ToModel()).ToList()
    };

    /// <summary>Updates texts after a language change; the owner saves the config once for all screens.</summary>
    public void RefreshLanguage()
    {
        _suppressNotification = true;
        _screenName.Relocalize();
        Name = _screenName.Text;
        _suppressNotification = false;

        OnPropertyChanged(nameof(LayoutDisplayName));
        OnPropertyChanged(nameof(SummaryLine));
        foreach (var slot in Slots)
            slot.RefreshLanguage();
    }

    partial void OnNameChanged(string value)
    {
        _screenName.Rename(value);
        Notify();
    }
    partial void OnEnabledChanged(bool value) => Notify();
    partial void OnDurationSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(SummaryLine));
        Notify();
    }

    partial void OnLayoutChanged(LayoutTemplate value)
    {
        if (_suppressNotification)
            return;

        int required = MetricCatalog.GetRequiredSlotCount(value);
        while (Slots.Count < required)
        {
            var defaultMetric = Slots.Count switch
            {
                0 => MetricType.CpuLoad,
                1 => MetricType.GpuLoad,
                2 => MetricType.RamPercent,
                _ => MetricType.NetworkDownload
            };
            Slots.Add(new WidgetSlotViewModel(Slots.Count, new WidgetSlotConfig { PrimaryMetric = defaultMetric }, value, _onChanged));
        }
        while (Slots.Count > required)
            Slots.RemoveAt(Slots.Count - 1);

        foreach (var slot in Slots)
            slot.UpdateCapabilitiesForLayout(value);

        OnPropertyChanged(nameof(LayoutDisplayName));
        OnPropertyChanged(nameof(SummaryLine));
        Notify();
    }

    partial void OnShowIconsChanged(bool value) => Notify();
    partial void OnShowDividersChanged(bool value) => Notify();
    partial void OnInvertColorsChanged(bool value) => Notify();

    private void Notify()
    {
        if (!_suppressNotification)
            _onChanged();
    }
}
