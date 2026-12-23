using LibreHardwareMonitor.Hardware;
using SteelSeriesEngine.ResourceMonitor.Core.Models;

namespace SteelSeriesEngine.ResourceMonitor.Core.Hardware;

public interface IHardwareMonitorService : IDisposable
{
    bool IsInitialized { get; }
    void Initialize();
    HardwareSnapshot CaptureSnapshot(AppConfig config);
}

public sealed class HardwareMonitorService : IHardwareMonitorService
{
    // LibreHardwareMonitor shares global static driver state (Ring0), so serialize Open/Update/Close globally.
    private static readonly Lock GlobalLhmLock = new();
    private readonly UpdateVisitor _visitor = new();
    private Computer? _computer;
    private bool _disposed;

    public bool IsInitialized => _computer is not null;

    public void Initialize()
    {
        lock (GlobalLhmLock)
        {
            if (_computer is not null)
                return;

            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true,
                IsMotherboardEnabled = true,
                IsControllerEnabled = true,
                IsNetworkEnabled = true,
                IsStorageEnabled = true,
                IsBatteryEnabled = true
            };

            _computer.Open();
            _computer.Accept(_visitor);
        }
    }

    /// <summary>Detects the hardware again, for example after the sensor driver was installed.</summary>
    public void Reload()
    {
        lock (GlobalLhmLock)
        {
            if (_disposed) return;
            _computer?.Close();
            _computer = null;
            Initialize();
        }
    }

    public HardwareSnapshot CaptureSnapshot(AppConfig config)
    {
        lock (GlobalLhmLock)
        {
            if (_computer is null)
                Initialize();

            _computer!.Accept(_visitor);

            var allSensors = new List<SensorInfo>(128);
            var gpuDevices = new List<string>();
            var gpuCandidates = new List<GpuCandidate>();
            var networkInterfaces = new List<string>();
            var storageDrives = new List<string>();

            float? cpuLoad = null;
            float? cpuTemp = null;
            int cpuTempPriority = int.MaxValue;
            var cpuCoreClocks = new List<float>();
            float? cpuPower = null;

            float? ramPercent = null;
            float? ramUsedGb = null;
            float? ramAvailGb = null;

            var netCandidates = new List<(string Name, float? Down, float? Up)>();
            var storageCandidates = new List<(string Name, float? Temp, float? Activity)>();

            float? moboTemp = null;
            float? primaryFanRpm = null;
            float? batteryPercent = null;

            foreach (var hw in _computer.Hardware)
            {
                CollectSensorsRecursive(hw, allSensors);

                switch (hw.HardwareType)
                {
                    case HardwareType.Cpu:
                        ReadCpu(hw, ref cpuLoad, ref cpuTemp, ref cpuTempPriority, cpuCoreClocks, ref cpuPower);
                        break;

                    case HardwareType.GpuNvidia:
                    case HardwareType.GpuAmd:
                    case HardwareType.GpuIntel:
                        gpuDevices.Add(hw.Name);
                        gpuCandidates.Add(ReadGpu(hw));
                        break;

                    case HardwareType.Memory:
                        ReadMemory(hw, ref ramPercent, ref ramUsedGb, ref ramAvailGb);
                        break;

                    case HardwareType.Network:
                        networkInterfaces.Add(hw.Name);
                        ReadNetwork(hw, netCandidates);
                        break;

                    case HardwareType.Storage:
                        storageDrives.Add(hw.Name);
                        ReadStorage(hw, storageCandidates);
                        break;

                    case HardwareType.Motherboard:
                    case HardwareType.SuperIO:
                    case HardwareType.Cooler:
                        ReadMotherboardAndFans(hw, ref moboTemp, ref primaryFanRpm);
                        break;

                    case HardwareType.Battery:
                        ReadBattery(hw, ref batteryPercent);
                        break;
                }
            }

            var bestGpu = SelectGpu(gpuCandidates, config.SelectedGpuName);

            // Pick network interface
            var chosenNet = SelectNetwork(netCandidates, config.SelectedNetworkInterface);

            // Pick storage drive
            var chosenStorage = SelectStorage(storageCandidates, config.SelectedStorageDrive);

            // Free space on system drive (or selected drive)
            float? freePercent = ReadSystemDriveFreePercent();

            float? cpuClockAvg = cpuCoreClocks.Count > 0 ? cpuCoreClocks.Average() : null;

            return new HardwareSnapshot
            {
                Timestamp = DateTime.Now,
                CpuLoadPercent = cpuLoad,
                CpuTempC = cpuTemp,
                CpuClockMhz = cpuClockAvg,
                CpuPowerWatts = cpuPower,
                GpuName = bestGpu?.Name,
                GpuLoadPercent = bestGpu?.Load,
                GpuTempC = bestGpu?.Temp,
                GpuHotSpotTempC = bestGpu?.HotSpot,
                GpuVramUsedMb = bestGpu?.VramUsedMb,
                GpuVramTotalMb = bestGpu?.VramTotalMb,
                GpuVramPercent = bestGpu?.VramPercent,
                GpuPowerWatts = bestGpu?.Power,
                GpuFanRpm = bestGpu?.FanRpm,
                GpuFanPercent = bestGpu?.FanPercent,
                RamPercent = ramPercent,
                RamUsedGb = ramUsedGb,
                RamAvailableGb = ramAvailGb,
                NetworkDownloadBytesPerSec = chosenNet.Down,
                NetworkUploadBytesPerSec = chosenNet.Up,
                ActiveNetworkInterface = chosenNet.Name,
                StorageTempC = chosenStorage.Temp,
                StorageActivityPercent = chosenStorage.Activity,
                StorageFreePercent = freePercent,
                ActiveStorageDrive = chosenStorage.Name,
                MotherboardTempC = moboTemp,
                PrimaryFanRpm = primaryFanRpm,
                BatteryPercent = batteryPercent,
                AllSensors = allSensors,
                GpuDevices = gpuDevices,
                NetworkInterfaces = NetworkAdapterNames.SelectVisible(networkInterfaces),
                StorageDrives = storageDrives
            };
        }
    }

    private static void CollectSensorsRecursive(IHardware hw, List<SensorInfo> target)
    {
        foreach (var s in hw.Sensors)
        {
            target.Add(new SensorInfo(
                s.Identifier.ToString(),
                hw.Name,
                hw.HardwareType.ToString(),
                s.Name,
                s.SensorType.ToString(),
                s.Value,
                GetUnitForSensorType(s.SensorType)));
        }

        foreach (var sub in hw.SubHardware)
            CollectSensorsRecursive(sub, target);
    }

    private static string GetUnitForSensorType(SensorType type) => type switch
    {
        SensorType.Temperature => "°C",
        SensorType.Load or SensorType.Control or SensorType.Level => "%",
        SensorType.Clock => "MHz",
        SensorType.Power => "W",
        SensorType.Fan => "RPM",
        SensorType.Voltage => "V",
        SensorType.Current => "A",
        SensorType.Data => "GB",
        SensorType.SmallData => "MB",
        SensorType.Throughput => "B/s",
        _ => string.Empty
    };

    private static void ReadCpu(
        IHardware hw,
        ref float? cpuLoad,
        ref float? cpuTemp,
        ref int tempPriority,
        List<float> coreClocks,
        ref float? cpuPower)
    {
        foreach (var s in hw.Sensors)
        {
            if (!s.Value.HasValue) continue;
            float val = s.Value.Value;

            switch (s.SensorType)
            {
                case SensorType.Load when s.Name.Equals("CPU Total", StringComparison.OrdinalIgnoreCase):
                    cpuLoad = val;
                    break;

                case SensorType.Temperature when val > 0.1f:
                    int prio = GetCpuTempPriority(s.Name);
                    if (prio < tempPriority)
                    {
                        tempPriority = prio;
                        cpuTemp = val;
                    }
                    break;

                case SensorType.Clock when s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) && val > 100:
                    coreClocks.Add(val);
                    break;

                case SensorType.Power when s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase)
                                        || s.Name.Equals("CPU Package", StringComparison.OrdinalIgnoreCase):
                    cpuPower = val;
                    break;
            }
        }
    }

    private static int GetCpuTempPriority(string name)
    {
        if (name.Equals("CPU Package", StringComparison.OrdinalIgnoreCase)) return 1;
        if (name.Contains("Tctl/Tdie", StringComparison.OrdinalIgnoreCase)) return 2;
        if (name.Contains("Core Average", StringComparison.OrdinalIgnoreCase)) return 3;
        if (name.Contains("Core Max", StringComparison.OrdinalIgnoreCase)) return 4;
        if (name.Contains("Package", StringComparison.OrdinalIgnoreCase)) return 5;
        if (name.Contains("Core", StringComparison.OrdinalIgnoreCase)) return 10;
        return 20;
    }

    private static GpuCandidate ReadGpu(IHardware hw)
    {
        var g = new GpuCandidate
        {
            Name = hw.Name,
            Priority = hw.HardwareType == HardwareType.GpuIntel ? 2 : 1
        };

        foreach (var s in hw.Sensors)
        {
            if (!s.Value.HasValue) continue;
            float val = s.Value.Value;

            switch (s.SensorType)
            {
                case SensorType.Load when s.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase)
                                       || (g.Load is null && s.Name.Contains("D3D 3D", StringComparison.OrdinalIgnoreCase)):
                    g.Load = val;
                    break;

                case SensorType.Load when s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase):
                    g.VramPercent = val;
                    break;

                case SensorType.Temperature when s.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase):
                    g.HotSpot = val;
                    break;

                case SensorType.Temperature when s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)
                                              || (g.Temp is null && val > 0.1f):
                    g.Temp = val;
                    break;

                case SensorType.SmallData when s.Name.Contains("GPU Memory Used", StringComparison.OrdinalIgnoreCase):
                    g.VramUsedMb = val;
                    break;

                case SensorType.SmallData when s.Name.Contains("GPU Memory Total", StringComparison.OrdinalIgnoreCase):
                    g.VramTotalMb = val;
                    break;

                case SensorType.Power when s.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase) || g.Power is null:
                    g.Power = val;
                    break;

                case SensorType.Fan when g.FanRpm is null || val > g.FanRpm:
                    g.FanRpm = val;
                    break;

                case SensorType.Control when s.Name.Contains("Fan", StringComparison.OrdinalIgnoreCase):
                    g.FanPercent = val;
                    break;
            }
        }

        if (g.VramPercent is null && g.VramUsedMb.HasValue && g.VramTotalMb is > 0)
            g.VramPercent = Math.Clamp(g.VramUsedMb.Value / g.VramTotalMb.Value * 100f, 0f, 100f);

        // Distinguish integrated GPUs (Intel UHD/Iris, AMD Radeon(TM) Graphics APU <= 1 GB VRAM) from discrete GPUs
        bool looksIntegrated = hw.HardwareType == HardwareType.GpuIntel
            || hw.Name.Equals("AMD Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase)
            || hw.Name.Contains("UHD Graphics", StringComparison.OrdinalIgnoreCase)
            || hw.Name.Contains("Iris", StringComparison.OrdinalIgnoreCase)
            || (g.VramTotalMb is > 0 and <= 1024f);

        g.Priority = looksIntegrated ? 2 : 1;
        return g;
    }

    private static GpuCandidate? SelectGpu(List<GpuCandidate> candidates, string? preferred)
    {
        if (candidates.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(preferred))
        {
            var match = candidates.FirstOrDefault(c =>
                c.Name.Equals(preferred, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }

        return candidates
            .OrderBy(c => c.Priority)
            .ThenByDescending(c => c.VramTotalMb ?? 0f)
            .First();
    }

    private static void ReadMemory(IHardware hw, ref float? ramPercent, ref float? ramUsedGb, ref float? ramAvailGb)
    {
        // Ignore Virtual Memory when Physical Memory exists
        if (hw.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
            return;

        foreach (var s in hw.Sensors)
        {
            if (!s.Value.HasValue) continue;
            if (s.SensorType == SensorType.Load && s.Name.Equals("Memory", StringComparison.OrdinalIgnoreCase))
                ramPercent = s.Value.Value;
            else if (s.SensorType == SensorType.Data && s.Name.Equals("Memory Used", StringComparison.OrdinalIgnoreCase))
                ramUsedGb = s.Value.Value;
            else if (s.SensorType == SensorType.Data && s.Name.Equals("Memory Available", StringComparison.OrdinalIgnoreCase))
                ramAvailGb = s.Value.Value;
        }
    }

    private static void ReadNetwork(IHardware hw, List<(string Name, float? Down, float? Up)> candidates)
    {
        float? down = null, up = null;
        foreach (var s in hw.Sensors)
        {
            if (!s.Value.HasValue || s.SensorType != SensorType.Throughput) continue;
            if (s.Name.Contains("Download", StringComparison.OrdinalIgnoreCase))
                down = s.Value.Value;
            else if (s.Name.Contains("Upload", StringComparison.OrdinalIgnoreCase))
                up = s.Value.Value;
        }
        candidates.Add((hw.Name, down, up));
    }

    private static (string? Name, float? Down, float? Up) SelectNetwork(
        List<(string Name, float? Down, float? Up)> candidates,
        string? preferred)
    {
        if (candidates.Count == 0)
            return (null, null, null);

        if (!string.IsNullOrWhiteSpace(preferred))
        {
            var match = candidates.FirstOrDefault(c =>
                c.Name.Equals(preferred, StringComparison.OrdinalIgnoreCase));
            if (match.Name is not null)
                return match;
        }

        // Prefer interface with highest current throughput, ignoring loopback/virtual if possible
        var best = candidates
            .OrderByDescending(c => (c.Down ?? 0f) + (c.Up ?? 0f))
            .ThenBy(c => c.Name.Contains("Loopback", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .First();

        return best;
    }

    private static void ReadStorage(IHardware hw, List<(string Name, float? Temp, float? Activity)> candidates)
    {
        float? temp = null, activity = null;
        foreach (var s in hw.Sensors)
        {
            if (!s.Value.HasValue) continue;
            if (s.SensorType == SensorType.Temperature && temp is null && s.Value.Value > 0.1f)
                temp = s.Value.Value;
            else if (s.SensorType == SensorType.Load && s.Name.Contains("Total Activity", StringComparison.OrdinalIgnoreCase))
                activity = s.Value.Value;
        }
        candidates.Add((hw.Name, temp, activity));
    }

    private static (string? Name, float? Temp, float? Activity) SelectStorage(
        List<(string Name, float? Temp, float? Activity)> candidates,
        string? preferred)
    {
        if (candidates.Count == 0)
            return (null, null, null);

        if (!string.IsNullOrWhiteSpace(preferred))
        {
            var match = candidates.FirstOrDefault(c =>
                c.Name.Equals(preferred, StringComparison.OrdinalIgnoreCase));
            if (match.Name is not null)
                return match;
        }

        var withMetrics = candidates.FirstOrDefault(c => c.Temp.HasValue || c.Activity.HasValue);
        return withMetrics.Name is not null ? withMetrics : candidates[0];
    }

    private static void ReadMotherboardAndFans(IHardware hw, ref float? moboTemp, ref float? primaryFanRpm)
    {
        foreach (var s in hw.Sensors)
        {
            if (!s.Value.HasValue) continue;
            if (s.SensorType == SensorType.Temperature && moboTemp is null && s.Value.Value > 1f && s.Value.Value < 120f)
                moboTemp = s.Value.Value;
            else if (s.SensorType == SensorType.Fan && s.Value.Value > 50f)
            {
                if (primaryFanRpm is null || s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase))
                    primaryFanRpm = s.Value.Value;
            }
        }

        foreach (var sub in hw.SubHardware)
            ReadMotherboardAndFans(sub, ref moboTemp, ref primaryFanRpm);
    }

    private static void ReadBattery(IHardware hw, ref float? batteryPercent)
    {
        foreach (var s in hw.Sensors)
        {
            if (s.SensorType == SensorType.Level && s.Name.Contains("Charge", StringComparison.OrdinalIgnoreCase) && s.Value.HasValue)
            {
                batteryPercent = s.Value.Value;
                break;
            }
        }
    }

    private static float? ReadSystemDriveFreePercent()
    {
        try
        {
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(sysRoot);
            if (drive.IsReady && drive.TotalSize > 0)
                return (float)(drive.AvailableFreeSpace * 100.0 / drive.TotalSize);
        }
        catch
        {
            // Ignore drive access issues
        }
        return null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        lock (GlobalLhmLock)
        {
            try { _computer?.Close(); } catch { /* ignore shutdown errors */ }
            _computer = null;
        }
    }

    private sealed class GpuCandidate
    {
        public string Name { get; set; } = string.Empty;
        public int Priority { get; set; }
        public float? Load { get; set; }
        public float? Temp { get; set; }
        public float? HotSpot { get; set; }
        public float? VramUsedMb { get; set; }
        public float? VramTotalMb { get; set; }
        public float? VramPercent { get; set; }
        public float? Power { get; set; }
        public float? FanRpm { get; set; }
        public float? FanPercent { get; set; }
    }

    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer) => computer.Traverse(this);
        public void VisitHardware(IHardware hardware)
        {
            try
            {
                hardware.Update();
            }
            catch
            {
                // Keep monitoring resilient if an individual driver/sensor throws
            }

            foreach (var sub in hardware.SubHardware)
                sub.Accept(this);
        }
        public void VisitSensor(ISensor sensor) { }
        public void VisitParameter(IParameter parameter) { }
    }
}
