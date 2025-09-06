using System.Text;
using System.Text.Json;

namespace SteelSeries.SysMonitor.Helpers
{
    public static class Utilities
    {
        private static readonly HttpClient _httpClient = new();

        public static string GetSteelSeriesAddressFromCoreProps()
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "SteelSeries", "SteelSeries Engine 3", "coreProps.json");
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("address", out var address))
            {
                Console.WriteLine($"Connecting to: {address.GetString()}");

                return "http://" + address.GetString();
            }

            return string.Empty;
        }

        public static async Task PostJson(string url, object obj)
        {
            var payload = JsonSerializer.Serialize(obj);
            var response = await _httpClient.PostAsync(url, new StringContent(payload, Encoding.UTF8, "application/json"));
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"ERR {response.StatusCode} -> {body}");
            }
        }
    }
}
