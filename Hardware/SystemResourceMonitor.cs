using LibreHardwareMonitor.Hardware;

namespace SteelSeries.SysMonitor.Hardware
{
    public static class SystemResourceMonitor
    {
        private static Computer _computer = null!;

        public static void Initialize()
        {
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMotherboardEnabled = true,
                IsMemoryEnabled = true,
                IsStorageEnabled = true,
                IsNetworkEnabled = true
            };
            _computer.Open();
        }

        public static string GetCpuUsage()
        {
            float cpuLoad = 0, cpuTemp = 0;
            foreach (var hardware in _computer.Hardware)
            {
                hardware.Update();
                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    foreach (var sensor in hardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Load && sensor.Name == "CPU Total")
                            cpuLoad = sensor.Value.GetValueOrDefault();
                        if (sensor.SensorType == SensorType.Temperature)
                        {
                            if (sensor.Name.Contains("Core"))
                                cpuTemp = sensor.Value.GetValueOrDefault();
                            else if (cpuTemp == 0 && sensor.Value.HasValue)
                                cpuTemp = sensor.Value.Value;
                        }
                    }
                }
            }
            return $"CPU: {cpuLoad:0}% 🌡{cpuTemp:0}°C";
        }

        public static string GetGpuUsage()
        {
            float gpuLoad = 0, gpuTemp = 0;

            foreach (var hardware in _computer.Hardware)
            {
                hardware.Update();
                if (hardware.HardwareType == HardwareType.GpuNvidia || hardware.HardwareType == HardwareType.GpuAmd)
                {
                    foreach (var sensor in hardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Load && sensor.Name == "GPU Core")
                            gpuLoad = sensor.Value.GetValueOrDefault();
                        if (sensor.SensorType == SensorType.Temperature && sensor.Name.Contains("Core"))
                            gpuTemp = sensor.Value.GetValueOrDefault();
                    }
                }
            }
            return $"GPU: {gpuLoad:0}% 🌡{gpuTemp:0}°C";
        }
    }
}
