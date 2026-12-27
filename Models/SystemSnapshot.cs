namespace SystemWidget.Models;

public sealed class SystemSnapshot
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public bool IsElevated { get; init; }
    public CpuMetrics Cpu { get; init; } = new();
    public GpuMetrics Gpu { get; init; } = new();
    public RamMetrics Ram { get; init; } = new();
    public List<FanReading> Fans { get; init; } = new();
    public List<TempReading> Temperatures { get; init; } = new();
    public List<StorageReading> Storage { get; init; } = new();
    public List<NetworkReading> Network { get; init; } = new();
    public PowerMetrics Power { get; init; } = new();
    public SystemInfoMetrics SystemInfo { get; init; } = new();
    public List<RawSensorGroup> RawSensorGroups { get; init; } = new();
}

public sealed class PowerMetrics
{
    public float? CpuPowerW { get; set; }
    public float? GpuPowerW { get; set; }
    public float? DramPowerW { get; set; }
    public float? PsuPowerW { get; set; }
    public float PlatformOverheadW { get; set; } = 35f;
    public float? MeasuredComponentsW { get; set; }
    public float? EstimatedTotalW { get; set; }
    public bool IsFromPsuSensor { get; set; }
}

public sealed class SystemInfoMetrics
{
    public TimeSpan Uptime { get; set; }
    public int ProcessCount { get; set; }
    public int SensorCount { get; set; }
    public bool IsDriverActive { get; set; }
    public string MotherboardName { get; set; } = string.Empty;
}

public sealed class CpuMetrics
{
    public string Name { get; set; } = "Процесор";
    public float? TotalLoad { get; set; }
    public float? PackageTemp { get; set; }
    public float? PackagePower { get; set; }
    public float? AvgClockMhz { get; set; }
    public float? MaxClockMhz { get; set; }
    public List<CpuCoreMetric> Cores { get; } = new();
}

public sealed class CpuCoreMetric
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public float? Load { get; set; }
    public float? ClockMhz { get; set; }
    public float? Temp { get; set; }
}

public sealed class GpuMetrics
{
    public string Name { get; set; } = "Відеокарта";
    public float? CoreLoad { get; set; }
    public float? CoreTemp { get; set; }
    public float? HotSpotTemp { get; set; }
    public float? MemoryTemp { get; set; }
    public float? CoreClockMhz { get; set; }
    public float? MemoryClockMhz { get; set; }
    public float? PowerW { get; set; }
    public float? FanRpm { get; set; }
    public float? FanPercent { get; set; }
    public float? VramUsedMb { get; set; }
    public float? VramTotalMb { get; set; }
    public float? VramLoadPercent { get; set; }
    public bool UsedNvidiaSmiFallback { get; set; }
}

public sealed class RamMetrics
{
    public float? UsedGb { get; set; }
    public float? AvailableGb { get; set; }
    public float? TotalGb { get; set; }
    public float? LoadPercent { get; set; }
    public int? SpeedMt { get; set; }
    public string ConfigurationText { get; set; } = string.Empty;
    public float? VirtualUsedGb { get; set; }
    public float? VirtualTotalGb { get; set; }
}

public sealed class FanReading
{
    public string Name { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public float? Rpm { get; set; }
    public float? Percent { get; set; }
}

public sealed class TempReading
{
    public string Name { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public float Celsius { get; set; }
}

public sealed class StorageReading
{
    public string Name { get; set; } = string.Empty;
    public float? TempCelsius { get; set; }
    public float? LoadPercent { get; set; }
    public float? ReadMbPerSec { get; set; }
    public float? WriteMbPerSec { get; set; }
}

public sealed class NetworkReading
{
    public string Name { get; set; } = string.Empty;
    public float? DownloadKbps { get; set; }
    public float? UploadKbps { get; set; }
}

public sealed class RawSensorGroup
{
    public string HardwareName { get; set; } = string.Empty;
    public string HardwareType { get; set; } = string.Empty;
    public List<RawSensorItem> Sensors { get; } = new();
}

public sealed class RawSensorItem
{
    public string HardwareName { get; set; } = string.Empty;
    public string HardwareType { get; set; } = string.Empty;
    public string SensorName { get; set; } = string.Empty;
    public string SensorType { get; set; } = string.Empty;
    public float? Value { get; set; }
    public float? Min { get; set; }
    public float? Max { get; set; }
    public string Unit { get; set; } = string.Empty;
    public string FormattedValue { get; set; } = "—";
    public string FormattedMinMax { get; set; } = "—";
}
