# SteelSeriesEngine.ResourceMonitor

A **.NET 10 (WPF)** Windows desktop application with System Tray support that monitors system telemetry and renders customizable layouts directly onto the OLED display of compatible SteelSeries devices (default: **Apex Pro `128×40`**) via the SteelSeries GG (GameSense) API.

This is a fork of [mmadej20/SteelSeriesEngine.ResourceMonitor](https://github.com/mmadej20/SteelSeriesEngine.ResourceMonitor) that adds English, Ukrainian and Polish interface languages, a package with the PawnIO setup and a number of fixes.

## Features

- **Interface Languages**: English, Ukrainian and Polish, switched in Settings without a restart (system language by default).
- **Graphical Editor with 1:1 Live OLED Preview**: Every layout, metric, or style change immediately updates both the in-app pixel-perfect preview and the physical OLED display.
- **Unlimited Rotating Screens**: Add, duplicate, reorder, enable/disable screens, configure per-screen or global rotation intervals, pause rotation, or pin the currently edited screen.
- **6 Crisp 1-bit Bitmap OLED Layouts (`image-data-128x40`)**:
  - `Two Lines (Classic)` — optional progress bars and dual metrics per line
  - `Three Lines (Compact)`
  - `2×2 Grid` — 4 metrics at a glance
  - `Progress Bars` — up to 3 graphical bars with labels and values
  - `Sparkline Graph` — real-time history chart (filled area, line, or bars)
  - `Hero / Clock` — large high-contrast value or clock with date/secondary metric
- **Rich Hardware Telemetry (`LibreHardwareMonitorLib 0.9.6`)**:
  - **CPU**: load, temperature, clock speed, package power
  - **GPU (NVIDIA / AMD / Intel)**: core load, core & HotSpot temperature, VRAM usage, power draw, fan RPM/% (automatically prioritizes discrete GPUs over integrated graphics, with manual GPU selector in Settings)
  - **Memory (RAM)**: usage %, used GB, used/total GB
  - **Network**: download/upload speed (`KB/s & MB/s` or `Kbps & Mbps`) with interface selection
  - **Storage**: drive temperature, activity %, free space %
  - **Motherboard / Cooling**: fan RPM, motherboard temperature
  - **System**: clock, date, battery level
  - **Custom Sensor**: pick any sensor exposed by LibreHardwareMonitor from the live Sensor Inspector
- **Temperature Alerts**: Configurable CPU/GPU °C thresholds, automatic alert screen override on OLED, optional flashing color inversion, and a built-in alert test button.
- **OLED Protection & Ergonomics**: Periodic Pixel Shift (±1 px), text fallback mode, support for additional SteelSeries OLED resolutions (`128×48`, `128×52`, `128×36`), System Tray minimization, Start with Windows, JSON export/import, and quick presets.
- **Non-Elevated Startup**: Starts normally without forcing UAC; displays an in-app banner with a one-click *Restart as Administrator* action when elevated privileges are needed for full CPU temperature / fan sensor access.

## Requirements

- Windows 10 / 11 (x64); the PawnIO driver needs Windows 10 version 1809 or later
- [SteelSeries GG](https://steelseries.com/gg) running with an OLED-equipped device (e.g., Apex Pro, Apex 7, Apex 5, Arctis Nova Pro), with *Resource Monitor* switched on in the Engine apps list (the entry appears after the first start)

| Component | Needed for | `-standalone.zip` | Lightweight `.zip` |
|---|---|---|---|
| [.NET 10.0 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) (x64) | starting the app | included | install separately |
| [PawnIO](https://pawnio.eu/) driver 2.2.0 (optional) | CPU temperature, CPU power, motherboard temperature and fan speeds | setup included, start it with *Install PawnIO* in the app | install separately |
| Administrator rights (optional) | reading the PawnIO sensors | *Restart as Administrator* in the app | *Restart as Administrator* in the app |

Without PawnIO and administrator rights the app still shows CPU load, GPU, RAM and network data; unavailable values are displayed as `--`.

## Download & Installation

Download the latest release from the [Releases](https://github.com/TonoSmono/SteelSeriesEngine.ResourceMonitor/releases) page:

- **`*-win-x64-standalone.zip`** — everything included: self-contained executable (no .NET runtime installation required) and the official PawnIO setup, started with the *Install PawnIO* button in the app
- **`*-win-x64.zip`** — lightweight executable without either (requires .NET 10 Desktop Runtime; install PawnIO separately for CPU temperature)
- **`SHA256SUMS.txt`** — SHA-256 checksums of both archives

Configuration is saved automatically to `%AppData%\SteelSeriesEngine.ResourceMonitor\config.json`.

## Project Structure

- `src/SteelSeriesEngine.ResourceMonitor.Core` — hardware monitoring (`LibreHardwareMonitorLib 0.9.6`), 1-bit pixel OLED rendering engine, GameSense HTTP client, screen rotation scheduler, and JSON config persistence.
- `src/SteelSeriesEngine.ResourceMonitor.App` — WPF desktop GUI (`.NET 10`), dark SteelSeries-inspired theme, vector icon, live preview, and System Tray integration.
- `tests/SteelSeriesEngine.ResourceMonitor.Tests` — unit, end-to-end system, and live hardware integration tests (`xUnit`).

## Building & Testing from Source

```powershell
# Build and run unit + system E2E tests (without pushing to a live keyboard)
dotnet test SteelSeriesEngine.ResourceMonitor.sln --filter "Category!=RealHardware"

# Run live hardware tests (reads PC sensors & sends sample layouts to connected Apex Pro)
dotnet test SteelSeriesEngine.ResourceMonitor.sln --filter "Category=RealHardware" --logger "console;verbosity=detailed"

# Build both release packages into publish/dist (downloads the official PawnIO setup and checks its SHA-256)
powershell -ExecutionPolicy Bypass -File scripts/package.ps1

# Launch the GUI application
dotnet run --project src/SteelSeriesEngine.ResourceMonitor.App/SteelSeriesEngine.ResourceMonitor.App.csproj
```

## Security & Antivirus Note (Windows Defender)

The legacy `v0.0.1` build used `LibreHardwareMonitorLib 0.9.4`, which bundled the old `WinRing0` kernel driver (`CVE-2020-14979`) commonly flagged by Windows Defender as `VulnerableDriver:WinNT/Winring0` or `Trojan:Win32/Vigorf.A`. Starting with **`v1.0.0`**, this project uses **`LibreHardwareMonitorLib 0.9.6`** (removing the vulnerable `WinRing0` driver in favor of PawnIO support). All source code is open, and release packages are built with `scripts/package.ps1` and published with SHA-256 checksums.

## Disclaimer

This is an independent, unofficial open-source project and is **not** affiliated with, endorsed by, sponsored by, or officially connected to **SteelSeries ApS** in any way. **SteelSeries**, **SteelSeries GG**, **GameSense**, **Apex**, **Arctis**, and **Rival** are registered trademarks or trademarks of **SteelSeries ApS** (and/or its parent company GN Group). All other product names, logos, and brands (including NVIDIA, AMD, Intel, and Microsoft Windows) are the property of their respective owners and are used strictly for compatibility and identification purposes via the publicly documented SteelSeries GameSense SDK.

## License

MIT License — see [LICENSE.txt](LICENSE.txt) for details.
