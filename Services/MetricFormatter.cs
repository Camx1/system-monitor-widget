using SystemWidget.Models;

namespace SystemWidget.Services;

public static class MetricFormatter
{
    public static string FormatSpeed(float? kbps)
    {
        if (kbps == null) return "0 KB/s";
        if (kbps.Value >= 1024f)
        {
            return $"{kbps.Value / 1024f:0.0} MB/s";
        }
        return $"{kbps.Value:0} KB/s";
    }

    public static string FormatFanValue(FanReading f)
    {
        if (f.Rpm != null && f.Percent != null)
        {
            return $"{f.Rpm:0} RPM ({f.Percent:0}%)";
        }
        if (f.Rpm != null)
        {
            return $"{f.Rpm:0} RPM";
        }
        if (f.Percent != null)
        {
            return $"{f.Percent:0}%";
        }
        return "—";
    }

    public static void PopulatePowerMetrics(
        PowerMetrics target,
        float? cpuPowerW,
        float? gpuPowerW,
        float? dramPowerW,
        float? psuPowerW)
    {
        target.CpuPowerW = cpuPowerW;
        target.GpuPowerW = gpuPowerW;
        target.DramPowerW = dramPowerW;
        target.PsuPowerW = psuPowerW;
        target.IsFromPsuSensor = psuPowerW != null;

        if (cpuPowerW != null || gpuPowerW != null)
        {
            var measured = (cpuPowerW ?? 0f) + (gpuPowerW ?? 0f) + (dramPowerW ?? 0f);
            target.MeasuredComponentsW = measured;
            target.EstimatedTotalW = psuPowerW ?? (measured + target.PlatformOverheadW);
        }
        else if (psuPowerW != null)
        {
            target.MeasuredComponentsW = null;
            target.EstimatedTotalW = psuPowerW;
        }
        else
        {
            target.MeasuredComponentsW = null;
            target.EstimatedTotalW = null;
        }
    }
}
