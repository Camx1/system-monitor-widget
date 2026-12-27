using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Security.Principal;
using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;
using SystemWidget.Models;

namespace SystemWidget.Services;

public sealed class HardwareMonitorService : IDisposable
{
    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer)
        {
            computer.Traverse(this);
        }

        public void VisitHardware(IHardware hardware)
        {
            hardware.Update();
            foreach (var subHardware in hardware.SubHardware)
            {
                subHardware.Accept(this);
            }
        }

        public void VisitSensor(ISensor sensor) { }

        public void VisitParameter(IParameter parameter) { }
    }

    private readonly Computer _computer;
    private readonly UpdateVisitor _visitor = new();
    private readonly bool _isElevated;
    private readonly int? _ramSpeedMt;
    private readonly string _ramConfigText;
    private readonly float? _wmiTotalRamGb;
    private bool _disposed;

    public HardwareMonitorService()
    {
        _isElevated = CheckElevated();
        (_ramSpeedMt, _ramConfigText, _wmiTotalRamGb) = QueryRamMetadata();

        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsControllerEnabled = true,
            IsNetworkEnabled = true,
            IsStorageEnabled = true,
            IsPsuEnabled = true
        };

        _computer.Open();
        _computer.Accept(_visitor);
    }

    public SystemSnapshot CaptureSnapshot()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(HardwareMonitorService));
        }

        _computer.Accept(_visitor);

        var snapshot = new SystemSnapshot
        {
            Timestamp = DateTime.Now,
            IsElevated = _isElevated
        };

        snapshot.Ram.SpeedMt = _ramSpeedMt;
        snapshot.Ram.ConfigurationText = _ramConfigText;

        var fanControls = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        var rawGroups = new List<RawSensorGroup>();
        float? dramPowerW = null;
        float? psuPowerW = null;

        foreach (var hardware in _computer.Hardware)
        {
            CollectRawSensors(hardware, rawGroups);

            switch (hardware.HardwareType)
            {
                case HardwareType.Cpu:
                    PopulateCpu(hardware, snapshot.Cpu, ref dramPowerW);
                    break;

                case HardwareType.GpuNvidia:
                case HardwareType.GpuAmd:
                case HardwareType.GpuIntel:
                    PopulateGpu(hardware, snapshot.Gpu);
                    break;

                case HardwareType.Memory:
                    PopulateRam(hardware, snapshot.Ram);
                    break;

                case HardwareType.Motherboard:
                    if (string.IsNullOrWhiteSpace(snapshot.SystemInfo.MotherboardName))
                    {
                        snapshot.SystemInfo.MotherboardName = hardware.Name;
                    }
                    PopulateBoardAndFans(hardware, snapshot, fanControls);
                    break;
                case HardwareType.SuperIO:
                case HardwareType.Cooler:
                    PopulateBoardAndFans(hardware, snapshot, fanControls);
                    break;
                case HardwareType.Psu:
                    PopulateBoardAndFans(hardware, snapshot, fanControls);
                    psuPowerW ??= ExtractPsuPower(hardware);
                    break;

                case HardwareType.Storage:
                    PopulateStorage(hardware, snapshot);
                    break;

                case HardwareType.Network:
                    PopulateNetwork(hardware, snapshot);
                    break;
            }
        }

        // Match fan % controls when names correspond
        foreach (var fan in snapshot.Fans)
        {
            if (fan.Percent == null && fanControls.TryGetValue(fan.Name, out var pct))
            {
                fan.Percent = pct;
            }
        }

        // Ensure RAM total fallback from WMI if LibreHardwareMonitor only reported partial data
        if (snapshot.Ram.TotalGb == null && _wmiTotalRamGb != null)
        {
            snapshot.Ram.TotalGb = _wmiTotalRamGb;
        }
        if (snapshot.Ram.TotalGb == null && snapshot.Ram.UsedGb != null && snapshot.Ram.AvailableGb != null)
        {
            snapshot.Ram.TotalGb = snapshot.Ram.UsedGb + snapshot.Ram.AvailableGb;
        }

        // Fallback to nvidia-smi if GPU data is missing (e.g., newer RTX 50-series GPUs)
        if (NeedsNvidiaSmiFallback(snapshot.Gpu))
        {
            TryPopulateFromNvidiaSmi(snapshot.Gpu);
        }

        // If GPU fan was reported via nvidia-smi or LHM and not yet in Fans list, add it
        if ((snapshot.Gpu.FanRpm != null || snapshot.Gpu.FanPercent != null) &&
            !snapshot.Fans.Any(f => f.Source.Contains("GPU", StringComparison.OrdinalIgnoreCase) ||
                                    f.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase)))
        {
            snapshot.Fans.Add(new FanReading
            {
                Name = "GPU Fan",
                Source = snapshot.Gpu.Name,
                Rpm = snapshot.Gpu.FanRpm,
                Percent = snapshot.Gpu.FanPercent
            });
        }

        snapshot.RawSensorGroups.AddRange(rawGroups);

        // Populate system power consumption
        snapshot.Power.CpuPowerW = snapshot.Cpu.PackagePower;
        snapshot.Power.GpuPowerW = snapshot.Gpu.PowerW;
        snapshot.Power.DramPowerW = dramPowerW;
        snapshot.Power.PsuPowerW = psuPowerW;
        snapshot.Power.IsFromPsuSensor = psuPowerW != null;

        if (snapshot.Power.CpuPowerW != null || snapshot.Power.GpuPowerW != null)
        {
            var measured = (snapshot.Power.CpuPowerW ?? 0f) +
                           (snapshot.Power.GpuPowerW ?? 0f) +
                           (snapshot.Power.DramPowerW ?? 0f);
            snapshot.Power.MeasuredComponentsW = measured;
            snapshot.Power.EstimatedTotalW = psuPowerW ?? (measured + snapshot.Power.PlatformOverheadW);
        }
        else if (psuPowerW != null)
        {
            snapshot.Power.EstimatedTotalW = psuPowerW;
        }

        snapshot.SystemInfo.Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        snapshot.SystemInfo.ProcessCount = Process.GetProcesses().Length;
        snapshot.SystemInfo.SensorCount = rawGroups.Sum(g => g.Sensors.Count);
        snapshot.SystemInfo.IsDriverActive =
            snapshot.Cpu.PackageTemp != null ||
            snapshot.Cpu.AvgClockMhz != null ||
            snapshot.Fans.Any(f => !f.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase));

        return snapshot;
    }

    private static bool NeedsNvidiaSmiFallback(GpuMetrics gpu)
    {
        return gpu.CoreTemp == null || gpu.CoreClockMhz == null || gpu.CoreLoad == null;
    }

    private static void TryPopulateFromNvidiaSmi(GpuMetrics gpu)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "nvidia-smi",
                    Arguments = "--query-gpu=name,temperature.gpu,fan.speed,clocks.current.graphics,clocks.current.memory,utilization.gpu,memory.used,memory.total,power.draw --format=csv,noheader,nounits",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            if (!process.Start())
            {
                return;
            }

            var output = process.StandardOutput.ReadLine();
            process.WaitForExit(1500);

            if (string.IsNullOrWhiteSpace(output))
            {
                return;
            }

            var parts = output.Split(',');
            if (parts.Length < 9)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(gpu.Name) || gpu.Name == "Відеокарта")
            {
                gpu.Name = parts[0].Trim();
            }

            gpu.CoreTemp ??= ParseFloat(parts[1]);
            gpu.FanPercent ??= ParseFloat(parts[2]);
            gpu.CoreClockMhz ??= ParseFloat(parts[3]);
            gpu.MemoryClockMhz ??= ParseFloat(parts[4]);
            gpu.CoreLoad ??= ParseFloat(parts[5]);
            gpu.VramUsedMb ??= ParseFloat(parts[6]);
            gpu.VramTotalMb ??= ParseFloat(parts[7]);
            gpu.PowerW ??= ParseFloat(parts[8]);

            if (gpu.VramLoadPercent == null && gpu.VramUsedMb != null && gpu.VramTotalMb > 0)
            {
                gpu.VramLoadPercent = (gpu.VramUsedMb.Value / gpu.VramTotalMb.Value) * 100f;
            }

            gpu.UsedNvidiaSmiFallback = true;
        }
        catch
        {
            // nvidia-smi not available or failed
        }
    }

    private static void PopulateCpu(IHardware hardware, CpuMetrics cpu, ref float? dramPowerW)
    {
        cpu.Name = hardware.Name;
        var coreMap = new Dictionary<int, CpuCoreMetric>();
        var coreClocks = new List<float>();

        foreach (var sensor in EnumerateAllSensors(hardware))
        {
            if (sensor.Value == null) continue;
            var val = sensor.Value.Value;

            switch (sensor.SensorType)
            {
                case SensorType.Load:
                    if (sensor.Name.Equals("CPU Total", StringComparison.OrdinalIgnoreCase))
                    {
                        cpu.TotalLoad = val;
                    }
                    else if (TryExtractCoreIndex(sensor.Name, out var coreIdx))
                    {
                        var core = GetOrCreateCore(coreMap, coreIdx);
                        core.Load = val;
                    }
                    break;

                case SensorType.Temperature:
                    if (sensor.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                    {
                        cpu.PackageTemp = val;
                    }
                    else if (cpu.PackageTemp == null && sensor.Name.Contains("Core Max", StringComparison.OrdinalIgnoreCase))
                    {
                        cpu.PackageTemp = val;
                    }
                    else if (TryExtractCoreIndex(sensor.Name, out var coreIdx))
                    {
                        var core = GetOrCreateCore(coreMap, coreIdx);
                        core.Temp = val;
                    }
                    break;

                case SensorType.Clock:
                    if (sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) &&
                        !sensor.Name.Contains("Bus", StringComparison.OrdinalIgnoreCase))
                    {
                        coreClocks.Add(val);
                        if (TryExtractCoreIndex(sensor.Name, out var coreIdx))
                        {
                            var core = GetOrCreateCore(coreMap, coreIdx);
                            core.ClockMhz = val;
                        }
                    }
                    break;

                case SensorType.Power:
                    if (sensor.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                    {
                        cpu.PackagePower = val;
                    }
                    else if (sensor.Name.Contains("DRAM", StringComparison.OrdinalIgnoreCase) ||
                             sensor.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase))
                    {
                        dramPowerW ??= val;
                    }
                    break;
            }
        }

        if (coreClocks.Count > 0)
        {
            cpu.AvgClockMhz = coreClocks.Average();
            cpu.MaxClockMhz = coreClocks.Max();
        }

        cpu.Cores.Clear();
        cpu.Cores.AddRange(coreMap.Values.OrderBy(c => c.Index));

        if (cpu.PackageTemp == null && cpu.Cores.Any(c => c.Temp != null))
        {
            cpu.PackageTemp = cpu.Cores.Where(c => c.Temp != null).Max(c => c.Temp);
        }
    }

    private static float? ExtractPsuPower(IHardware hardware)
    {
        float? fallback = null;
        foreach (var sensor in EnumerateAllSensors(hardware))
        {
            if (sensor.SensorType != SensorType.Power || sensor.Value == null) continue;
            if (sensor.Name.Contains("Total", StringComparison.OrdinalIgnoreCase) ||
                sensor.Name.Contains("Output", StringComparison.OrdinalIgnoreCase) ||
                sensor.Name.Contains("Input", StringComparison.OrdinalIgnoreCase))
            {
                return sensor.Value.Value;
            }
            fallback ??= sensor.Value.Value;
        }
        return fallback;
    }

    private static void PopulateGpu(IHardware hardware, GpuMetrics gpu)
    {
        gpu.Name = hardware.Name;

        foreach (var sensor in EnumerateAllSensors(hardware))
        {
            if (sensor.Value == null) continue;
            var val = sensor.Value.Value;

            switch (sensor.SensorType)
            {
                case SensorType.Load:
                    if (sensor.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.CoreLoad = val;
                    }
                    else if (sensor.Name.Equals("GPU Memory", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.VramLoadPercent = val;
                    }
                    break;

                case SensorType.Temperature:
                    if (sensor.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.CoreTemp = val;
                    }
                    else if (sensor.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.HotSpotTemp = val;
                    }
                    else if (sensor.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.MemoryTemp = val;
                    }
                    break;

                case SensorType.Clock:
                    if (sensor.Name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.CoreClockMhz = val;
                    }
                    else if (sensor.Name.Equals("GPU Memory", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.MemoryClockMhz = val;
                    }
                    break;

                case SensorType.Power:
                    if (sensor.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) ||
                        sensor.Name.Contains("Board", StringComparison.OrdinalIgnoreCase) ||
                        gpu.PowerW == null)
                    {
                        gpu.PowerW = val;
                    }
                    break;

                case SensorType.Fan:
                    gpu.FanRpm ??= val;
                    break;

                case SensorType.Control:
                    gpu.FanPercent ??= val;
                    break;

                case SensorType.SmallData:
                    if (sensor.Name.Equals("GPU Memory Used", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.VramUsedMb = val;
                    }
                    else if (sensor.Name.Equals("GPU Memory Total", StringComparison.OrdinalIgnoreCase))
                    {
                        gpu.VramTotalMb = val;
                    }
                    break;
            }
        }

        if (gpu.VramLoadPercent == null && gpu.VramUsedMb != null && gpu.VramTotalMb > 0)
        {
            gpu.VramLoadPercent = (gpu.VramUsedMb.Value / gpu.VramTotalMb.Value) * 100f;
        }
    }

    private static void PopulateRam(IHardware hardware, RamMetrics ram)
    {
        foreach (var sensor in EnumerateAllSensors(hardware))
        {
            if (sensor.Value == null) continue;
            var val = sensor.Value.Value;

            if (sensor.SensorType == SensorType.Data)
            {
                if (sensor.Name.Equals("Memory Used", StringComparison.OrdinalIgnoreCase))
                {
                    ram.UsedGb = val;
                }
                else if (sensor.Name.Equals("Memory Available", StringComparison.OrdinalIgnoreCase))
                {
                    ram.AvailableGb = val;
                }
                else if (sensor.Name.Equals("Virtual Memory Used", StringComparison.OrdinalIgnoreCase))
                {
                    ram.VirtualUsedGb = val;
                }
                else if (sensor.Name.Equals("Virtual Memory Available", StringComparison.OrdinalIgnoreCase))
                {
                    // Combine later if needed
                    ram.VirtualTotalGb ??= val;
                }
            }
            else if (sensor.SensorType == SensorType.Load &&
                     sensor.Name.Equals("Memory", StringComparison.OrdinalIgnoreCase))
            {
                ram.LoadPercent = val;
            }
        }

        if (ram.UsedGb != null && ram.AvailableGb != null)
        {
            ram.TotalGb = ram.UsedGb.Value + ram.AvailableGb.Value;
        }
    }

    private static void PopulateBoardAndFans(
        IHardware hardware,
        SystemSnapshot snapshot,
        Dictionary<string, float> fanControls)
    {
        foreach (var sensor in EnumerateAllSensors(hardware))
        {
            if (sensor.Value == null) continue;
            var val = sensor.Value.Value;

            switch (sensor.SensorType)
            {
                case SensorType.Fan:
                    if (val > 0 || sensor.Name.Contains("Fan", StringComparison.OrdinalIgnoreCase))
                    {
                        snapshot.Fans.Add(new FanReading
                        {
                            Name = sensor.Name,
                            Source = hardware.Name,
                            Rpm = val
                        });
                    }
                    break;

                case SensorType.Control:
                    fanControls[sensor.Name] = val;
                    break;

                case SensorType.Temperature:
                    // Filter out obvious uncalibrated/bogus readings outside reasonable range
                    if (val > -20f && val < 140f)
                    {
                        snapshot.Temperatures.Add(new TempReading
                        {
                            Name = sensor.Name,
                            Source = hardware.Name,
                            Celsius = val
                        });
                    }
                    break;
            }
        }
    }

    private static void PopulateStorage(IHardware hardware, SystemSnapshot snapshot)
    {
        var reading = new StorageReading
        {
            Name = hardware.Name
        };

        foreach (var sensor in EnumerateAllSensors(hardware))
        {
            if (sensor.Value == null) continue;
            var val = sensor.Value.Value;

            switch (sensor.SensorType)
            {
                case SensorType.Temperature:
                    reading.TempCelsius ??= val;
                    break;

                case SensorType.Load:
                    if (sensor.Name.Contains("Total Activity", StringComparison.OrdinalIgnoreCase) ||
                        sensor.Name.Contains("Used Space", StringComparison.OrdinalIgnoreCase))
                    {
                        if (sensor.Name.Contains("Total Activity", StringComparison.OrdinalIgnoreCase))
                        {
                            reading.LoadPercent = val;
                        }
                    }
                    break;

                case SensorType.Throughput:
                    if (sensor.Name.Contains("Read", StringComparison.OrdinalIgnoreCase))
                    {
                        reading.ReadMbPerSec = val / (1024f * 1024f);
                    }
                    else if (sensor.Name.Contains("Write", StringComparison.OrdinalIgnoreCase))
                    {
                        reading.WriteMbPerSec = val / (1024f * 1024f);
                    }
                    break;
            }
        }

        snapshot.Storage.Add(reading);
    }

    private static void PopulateNetwork(IHardware hardware, SystemSnapshot snapshot)
    {
        float? dl = null;
        float? ul = null;

        foreach (var sensor in EnumerateAllSensors(hardware))
        {
            if (sensor.Value == null) continue;
            if (sensor.SensorType == SensorType.Throughput)
            {
                var kbps = sensor.Value.Value / 1024f;
                if (sensor.Name.Contains("Download", StringComparison.OrdinalIgnoreCase))
                {
                    dl = kbps;
                }
                else if (sensor.Name.Contains("Upload", StringComparison.OrdinalIgnoreCase))
                {
                    ul = kbps;
                }
            }
        }

        if (dl != null || ul != null)
        {
            var dlVal = dl ?? 0f;
            var ulVal = ul ?? 0f;
            var isNoisyAdapter =
                hardware.Name.Contains("* ", StringComparison.OrdinalIgnoreCase) ||
                hardware.Name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
                hardware.Name.Contains("Loopback", StringComparison.OrdinalIgnoreCase) ||
                hardware.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase) ||
                hardware.Name.Contains("Teredo", StringComparison.OrdinalIgnoreCase) ||
                hardware.Name.Contains("Pseudo", StringComparison.OrdinalIgnoreCase);

            if (isNoisyAdapter && dlVal < 0.5f && ulVal < 0.5f)
            {
                return;
            }

            snapshot.Network.Add(new NetworkReading
            {
                Name = hardware.Name,
                DownloadKbps = dl,
                UploadKbps = ul
            });
        }
    }

    private static void CollectRawSensors(IHardware hardware, List<RawSensorGroup> groups)
    {
        var group = new RawSensorGroup
        {
            HardwareName = hardware.Name,
            HardwareType = hardware.HardwareType.ToString()
        };

        foreach (var sensor in hardware.Sensors)
        {
            group.Sensors.Add(CreateRawSensorItem(hardware, sensor));
        }

        if (group.Sensors.Count > 0)
        {
            groups.Add(group);
        }

        foreach (var sub in hardware.SubHardware)
        {
            CollectRawSensors(sub, groups);
        }
    }

    private static RawSensorItem CreateRawSensorItem(IHardware hardware, ISensor sensor)
    {
        var unit = GetUnit(sensor.SensorType);
        return new RawSensorItem
        {
            HardwareName = hardware.Name,
            HardwareType = hardware.HardwareType.ToString(),
            SensorName = sensor.Name,
            SensorType = sensor.SensorType.ToString(),
            Value = sensor.Value,
            Min = sensor.Min,
            Max = sensor.Max,
            Unit = unit,
            FormattedValue = sensor.Value != null ? FormatValue(sensor.Value.Value, unit) : "—",
            FormattedMinMax = sensor.Min != null && sensor.Max != null
                ? $"{sensor.Min.Value:0.#} / {sensor.Max.Value:0.#} {unit}".Trim()
                : "—"
        };
    }

    private static string FormatValue(float value, string unit)
    {
        return string.IsNullOrEmpty(unit)
            ? $"{value:0.##}"
            : $"{value:0.##} {unit}";
    }

    private static string GetUnit(SensorType type) => type switch
    {
        SensorType.Voltage => "V",
        SensorType.Current => "A",
        SensorType.Power => "W",
        SensorType.Clock => "MHz",
        SensorType.Temperature => "°C",
        SensorType.Load => "%",
        SensorType.Frequency => "Hz",
        SensorType.Fan => "RPM",
        SensorType.Flow => "L/h",
        SensorType.Control => "%",
        SensorType.Level => "%",
        SensorType.Factor => "",
        SensorType.Data => "GB",
        SensorType.SmallData => "MB",
        SensorType.Throughput => "B/s",
        SensorType.TimeSpan => "s",
        SensorType.Energy => "mWh",
        SensorType.Noise => "dBA",
        _ => ""
    };

    private static IEnumerable<ISensor> EnumerateAllSensors(IHardware hardware)
    {
        foreach (var sensor in hardware.Sensors)
        {
            yield return sensor;
        }

        foreach (var sub in hardware.SubHardware)
        {
            foreach (var subSensor in EnumerateAllSensors(sub))
            {
                yield return subSensor;
            }
        }
    }

    private static CpuCoreMetric GetOrCreateCore(Dictionary<int, CpuCoreMetric> map, int index)
    {
        if (!map.TryGetValue(index, out var core))
        {
            core = new CpuCoreMetric
            {
                Index = index,
                Name = $"Core #{index}"
            };
            map[index] = core;
        }
        return core;
    }

    private static bool TryExtractCoreIndex(string sensorName, out int index)
    {
        var match = Regex.Match(sensorName, @"Core\s*#(\d+)", RegexOptions.IgnoreCase);
        if (match.Success && int.TryParse(match.Groups[1].Value, out index))
        {
            return true;
        }

        index = -1;
        return false;
    }

    private static float? ParseFloat(string raw)
    {
        if (float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
        {
            return result;
        }
        return null;
    }

    private static bool CheckElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static (int? SpeedMt, string ConfigText, float? TotalGb) QueryRamMetadata()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory");
            var modules = searcher.Get().Cast<ManagementObject>().ToList();
            if (modules.Count == 0)
            {
                return (null, string.Empty, null);
            }

            long totalBytes = 0;
            int? speed = null;
            int? memType = null;

            foreach (var m in modules)
            {
                if (m["Capacity"] != null && long.TryParse(m["Capacity"].ToString(), out var cap))
                {
                    totalBytes += cap;
                }

                if (speed == null)
                {
                    var cfgSpeed = m["ConfiguredClockSpeed"]?.ToString();
                    var baseSpeed = m["Speed"]?.ToString();
                    if (int.TryParse(cfgSpeed, out var cs) && cs > 0)
                    {
                        speed = cs;
                    }
                    else if (int.TryParse(baseSpeed, out var bs) && bs > 0)
                    {
                        speed = bs;
                    }
                }

                if (memType == null && m["SMBIOSMemoryType"] != null &&
                    int.TryParse(m["SMBIOSMemoryType"].ToString(), out var mt))
                {
                    memType = mt;
                }
            }

            var totalGb = totalBytes / (1024f * 1024f * 1024f);
            var perModuleGb = totalGb / modules.Count;
            var ddrLabel = memType switch
            {
                26 => "DDR4",
                34 => "DDR5",
                24 => "DDR3",
                _ => "RAM"
            };

            var config = speed != null
                ? $"{modules.Count}×{perModuleGb:0} GB {ddrLabel} @ {speed} MT/s"
                : $"{modules.Count}×{perModuleGb:0} GB {ddrLabel}";

            return (speed, config, totalGb);
        }
        catch
        {
            return (null, string.Empty, null);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _computer.Close();
    }
}
