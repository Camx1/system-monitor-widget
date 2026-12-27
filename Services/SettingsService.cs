using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SystemWidget.Services;

public sealed class WidgetSettings
{
    public double Left { get; set; } = double.NaN;
    public double Top { get; set; } = double.NaN;
    public double Width { get; set; } = 480;
    public double Height { get; set; } = 680;
    public bool AlwaysOnTop { get; set; } = true;
    public double Opacity { get; set; } = 0.92;
    public double UiScale { get; set; } = 1.0;
    public int RefreshIntervalMs { get; set; } = 1000;
    public bool Locked { get; set; } = false;
    public List<string> CardOrder { get; set; } = DefaultCardOrder();
    public VisibilitySettings Visibility { get; set; } = new();

    public static List<string> DefaultCardOrder() =>
        new() { "cpu", "gpu", "ram", "fans", "storage", "system", "power" };
}

public sealed class VisibilitySettings
{
    // CPU
    public bool ShowCpuCard { get; set; } = true;
    public bool CpuShowTemp { get; set; } = true;
    public bool CpuShowClock { get; set; } = true;
    public bool CpuShowPower { get; set; } = true;
    public bool CpuShowSparkline { get; set; } = true;
    public bool CpuShowCores { get; set; } = true;

    // GPU
    public bool ShowGpuCard { get; set; } = true;
    public bool GpuShowTemp { get; set; } = true;
    public bool GpuShowClock { get; set; } = true;
    public bool GpuShowPowerFan { get; set; } = true;
    public bool GpuShowVram { get; set; } = true;
    public bool GpuShowSparkline { get; set; } = true;

    // RAM
    public bool ShowRamCard { get; set; } = true;
    public bool RamShowConfig { get; set; } = true;
    public bool RamShowUsageDetails { get; set; } = true;
    public bool RamShowBar { get; set; } = true;
    public bool RamShowSparkline { get; set; } = true;

    // Fans & Board
    public bool ShowFansBoardCard { get; set; } = true;
    public bool FansShowFans { get; set; } = true;
    public bool FansShowBoardTemps { get; set; } = true;

    // Storage & Network
    public bool ShowStorageNetworkCard { get; set; } = true;
    public bool StorageShowDrives { get; set; } = true;
    public bool StorageShowNetwork { get; set; } = true;

    // System Info
    public bool ShowSystemCard { get; set; } = true;
    public bool SysShowBoard { get; set; } = true;
    public bool SysShowUptime { get; set; } = true;
    public bool SysShowProcesses { get; set; } = true;
    public bool SysShowSensorCount { get; set; } = true;
    public bool SysShowDriver { get; set; } = true;

    // Power
    public bool ShowPowerCard { get; set; } = true;
    public bool PowerShowCpu { get; set; } = true;
    public bool PowerShowGpu { get; set; } = true;
    public bool PowerShowPeak { get; set; } = true;
    public bool PowerShowBreakdown { get; set; } = true;
    public bool PowerShowSparkline { get; set; } = true;
}

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    private readonly string _settingsPath;

    public SettingsService()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SystemWidget",
            "settings.json"))
    {
    }

    public SettingsService(string customSettingsPath)
    {
        _settingsPath = customSettingsPath;
    }

    public WidgetSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var loaded = JsonSerializer.Deserialize<WidgetSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    loaded.Width = Math.Clamp(loaded.Width, 300, 2400);
                    loaded.Height = Math.Clamp(loaded.Height, 260, 1600);
                    loaded.Opacity = Math.Clamp(loaded.Opacity, 0.3, 1.0);
                    loaded.UiScale = Math.Clamp(loaded.UiScale, 0.75, 1.5);
                    if (loaded.RefreshIntervalMs is not (500 or 1000 or 2000))
                    {
                        loaded.RefreshIntervalMs = 1000;
                    }
                    loaded.Visibility ??= new VisibilitySettings();
                    loaded.CardOrder = NormalizeCardOrder(loaded.CardOrder);
                    return loaded;
                }
            }
        }
        catch
        {
            // Ignore corrupted settings and fall back to defaults
        }

        return new WidgetSettings();
    }

    public static List<string> NormalizeCardOrder(List<string>? saved)
    {
        var defaults = WidgetSettings.DefaultCardOrder();
        var validSet = new HashSet<string>(defaults, StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        if (saved != null)
        {
            foreach (var id in saved)
            {
                if (validSet.Contains(id) && !result.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    result.Add(id.ToLowerInvariant());
                }
            }
        }

        foreach (var id in defaults)
        {
            if (!result.Contains(id, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(id);
            }
        }

        return result;
    }

    public void Save(WidgetSettings settings)
    {
        try
        {
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsPath, json);
        }
        catch
        {
            // Ignore disk write failures
        }
    }
}
