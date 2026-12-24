using Xunit;
using SteelSeriesEngine.ResourceMonitor.Core.Hardware;

namespace SteelSeriesEngine.ResourceMonitor.Tests;

public class NetworkAdapterNamesTests
{
    [Fact]
    public void SelectVisible_DropsFilterAndHiddenAdapters()
    {
        string[] names =
        [
            "Ethernet", "Ethernet 2", "Wi-Fi", "Підключення через локальну мережу",
            "Ethernet-QoS Packet Scheduler-0000",
            "Wi-Fi-Native WiFi Filter Driver-0000",
            "Підключення через локальну мережу-WFP 802.3 MAC Layer LightWeight Filter-0000",
            "Підключення через локальну мережу* 10",
            "Підключення через локальну мережу* 10-WFP Native MAC Layer LightWeight Filter-0000"
        ];

        Assert.Equal(["Ethernet", "Ethernet 2", "Wi-Fi", "Підключення через локальну мережу"], NetworkAdapterNames.SelectVisible(names));
    }

    [Fact]
    public void SelectVisible_KeepsUserNamesThatOnlyLookSimilar()
    {
        string[] names = ["Office-2024", "VPN * work", "Wi-Fi"];

        Assert.Equal(names, NetworkAdapterNames.SelectVisible(names));
    }
}
