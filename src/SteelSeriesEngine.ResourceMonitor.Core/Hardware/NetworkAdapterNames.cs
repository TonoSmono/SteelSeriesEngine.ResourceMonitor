using System.Text.RegularExpressions;

namespace SteelSeriesEngine.ResourceMonitor.Core.Hardware;

/// <summary>
/// Windows also reports service entries as adapters: one per network filter ("Ethernet-QoS Packet Scheduler-0000")
/// and hidden virtual adapters ("Local Area Connection* 10"). They only repeat or never carry traffic.
/// </summary>
public static partial class NetworkAdapterNames
{
    public static List<string> SelectVisible(IReadOnlyCollection<string> names) =>
        [.. names.Where(name => !HiddenAdapter().IsMatch(name) && !IsFilterOfAnother(name, names))];

    private static bool IsFilterOfAnother(string name, IReadOnlyCollection<string> names) =>
        FilterSuffix().IsMatch(name)
        && names.Any(other => name.Length > other.Length + 1 && name.StartsWith(other + "-", StringComparison.Ordinal));

    [GeneratedRegex(@"\* \d+$")]
    private static partial Regex HiddenAdapter();

    [GeneratedRegex(@"-\d{4}$")]
    private static partial Regex FilterSuffix();
}
