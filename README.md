# SteelSeries.ResourceMonitor

SteelSeries.ResourceMonitor is a .NET 8 console application that monitors your system's CPU and GPU usage and temperature, and displays this information on a compatible SteelSeries device with an OLED screen (such as the Apex Pro keyboard).

## Features

- **Real-time Monitoring:** Displays CPU and GPU load and temperature.
- **SteelSeries GG Integration:** Uses the SteelSeries GameSense API to send data to your device's OLED display.
- **Cross-vendor Support:** Works with both NVIDIA and AMD GPUs.
- **Simple Setup:** No configuration required—just run the app.

## How It Works

1. Reads the SteelSeries GG API address from `coreProps.json`.
2. Registers itself as a GameSense app and event.
3. Periodically (every 2 seconds) sends updated CPU and GPU stats to the OLED display.

## Requirements

- Windows 10/11
- [.NET 8.0 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- [SteelSeries GG](https://steelseries.com/gg) running with a compatible device (e.g., Apex Pro, Apex 7, etc.)

## Usage

1. **Build or Download:** Build the solution in Visual Studio.
2. **Run SteelSeries GG:** Make sure SteelSeries GG is running and your device is connected.
3. **Start the App**

The app will automatically detect the SteelSeries API endpoint and begin sending data to your device's OLED display.

## Troubleshooting

- If you see `coreProps.json not found or SteelSeries GG API is not running`, ensure SteelSeries GG is running and your device is connected.
- The app requires access to `C:\ProgramData\SteelSeries\SteelSeries Engine 3\coreProps.json`.

## Project Structure

- `Program.cs` - Entry point.
- `Display/OledController.cs` - Handles SteelSeries API communication and data formatting.
- `Hardware/SystemResourceMonitor.cs` - Gathers system stats using LibreHardwareMonitor.
- `Helpers/Utilities.cs` - Utility functions for HTTP and file operations.

## Dependencies

- [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) - For hardware monitoring.

## License

MIT License. See [LICENSE](LICENSE) for details.
