using SteelSeries.SysMonitor.Hardware;
using SteelSeries.SysMonitor.Helpers;

namespace SteelSeries.SysMonitor.Display;

public class OledController
{
    private static readonly string _gameName = "DOTNET_RESOURCE_MONITOR";
    private static readonly string _eventName = "OLED_DATA_UPDATE";
    private static string _ggAddress = string.Empty;


    public static async Task StartMonitoringAsync()
    {
        _ggAddress = Utilities.GetSteelSeriesAddressFromCoreProps();

        if (string.IsNullOrEmpty(_ggAddress))
        {
            Console.WriteLine("coreProps.json not found or SteelSeries GG API is not running");
            return;
        }

        Console.WriteLine("SteelSeries API: " + _ggAddress);

        await RegisterSteelSeriesApp();

        await RegisterAppEvent();

        SystemResourceMonitor.Initialize();

        await Task.Delay(500);

        string line1 = SystemResourceMonitor.GetCpuUsage();
        string line2 = SystemResourceMonitor.GetGpuUsage();

        Timer timer = new(async _ =>
        {
            line1 = SystemResourceMonitor.GetCpuUsage();
            line2 = SystemResourceMonitor.GetGpuUsage();
            var dataPayload = UpdatePayload(line1, line2, Random.Shared.Next());
            await Utilities.PostJson($"{_ggAddress}/game_event", dataPayload);
            Console.WriteLine($"Sent: {line1} \n {line2}");
        }, null, 0, 2000);
    }

    private static async Task RegisterSteelSeriesApp()
    {
        var metadata = new
        {
            game = _gameName,
            game_display_name = "SystemMonitor",
            developer = "MM",
            icon = ":)"
        };

        await Utilities.PostJson($"{_ggAddress}/game_metadata", metadata);

        var registerEvent = new Dictionary<string, object>()
        {
            ["game"] = _gameName,
            ["event"] = _eventName,
            ["min_value"] = 0,
            ["max_value"] = 100,
            ["icon"] = "memory"
        };

        await Utilities.PostJson($"{_ggAddress}/register_game_event", registerEvent);
    }

    private static async Task RegisterAppEvent()
    {
        var bind = new Dictionary<string, object>()
        {
            ["game"] = _gameName,
            ["event"] = _eventName,
            ["handlers"] = new object[]
            {
                new Dictionary<string, object>()
                {
                    ["device-type"] = "screened-128x40",
                    ["zone"] = "one",
                    ["mode"] = "screen",
                    ["datas"] = new object[]
                    {
                        new Dictionary<string, object>()
                        {
                            ["lines"] = new object[]
                            {
                                new Dictionary<string, object>()
                                {
                                    ["has-text"] = true,
                                    ["context-frame-key"] = "line1"
                                },
                                new Dictionary<string, object>()
                                {
                                    ["has-text"] = true,
                                    ["context-frame-key"] = "line2"
                                }
                            }
                        }
                    }
                }
            }
        };

        await Utilities.PostJson($"{_ggAddress}/bind_game_event", bind);
    }

    private static Dictionary<string, object> UpdatePayload(string line1, string line2, int value)
    {
        return new Dictionary<string, object>()
        {
            ["game"] = _gameName,
            ["event"] = _eventName,
            ["value_optional"] = "true",
            ["device-type"] = "screened-128x40",
            ["zone"] = "one",
            ["mode"] = "screen",
            ["data"] = new Dictionary<string, object>()
            {
                ["value"] = value,//value must be updated every request to update OLED display TOOD: Find way to get rid of this
                ["frame"] = new Dictionary<string, object>()
                {
                    ["line1"] = $"{line1}",
                    ["line2"] = $"{line2}"
                }
            }
        };
    }
}