using System.IO;
using SystemWidget.Models;
using SystemWidget.Services;
using Xunit;

namespace SystemWidget.Tests;

public sealed class SettingsAndMetricsTests
{
    [Fact]
    public void NormalizeCardOrder_NullOrEmpty_ReturnsDefaults()
    {
        var defaults = WidgetSettings.DefaultCardOrder();

        Assert.Equal(defaults, SettingsService.NormalizeCardOrder(null));
        Assert.Equal(defaults, SettingsService.NormalizeCardOrder(new List<string>()));
    }

    [Fact]
    public void NormalizeCardOrder_RemovesDuplicatesAndInvalid_AndAppendsMissing()
    {
        var input = new List<string> { "POWER", "invalid", "gpu", "GPU", "cpu" };
        var result = SettingsService.NormalizeCardOrder(input);

        Assert.Equal(new[] { "power", "gpu", "cpu", "ram", "fans", "storage", "system" }, result);
    }

    [Fact]
    public void SettingsService_SaveAndLoad_ClampsValuesAndPreservesOrder()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"sw_test_{Guid.NewGuid():N}.json");
        try
        {
            var service = new SettingsService(tempPath);
            var settings = new WidgetSettings
            {
                Width = 9999,
                Height = 50,
                Opacity = 0.05,
                UiScale = 3.0,
                RefreshIntervalMs = 777,
                CardOrder = new List<string> { "gpu", "cpu", "power", "ram", "fans", "storage", "system" }
            };
            settings.Visibility.ShowCpuCard = false;

            service.Save(settings);
            var loaded = service.Load();

            Assert.Equal(2400, loaded.Width);
            Assert.Equal(260, loaded.Height);
            Assert.Equal(0.3, loaded.Opacity, precision: 2);
            Assert.Equal(1.5, loaded.UiScale, precision: 2);
            Assert.Equal(1000, loaded.RefreshIntervalMs);
            Assert.False(loaded.Visibility.ShowCpuCard);
            Assert.Equal("gpu", loaded.CardOrder[0]);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void SettingsService_MissingVisibilityInJson_FallsBackToDefaults()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"sw_test_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempPath, """{"Width": 500, "Height": 700}""");
            var service = new SettingsService(tempPath);
            var loaded = service.Load();

            Assert.NotNull(loaded.Visibility);
            Assert.True(loaded.Visibility.ShowCpuCard);
            Assert.True(loaded.Visibility.ShowPowerCard);
            Assert.Equal(WidgetSettings.DefaultCardOrder(), loaded.CardOrder);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Theory]
    [InlineData(null, "0 KB/s")]
    [InlineData(0f, "0 KB/s")]
    [InlineData(512f, "512 KB/s")]
    [InlineData(2048f, "2.0 MB/s")]
    public void FormatSpeed_FormatsCorrectly(float? kbps, string expected)
    {
        var prevCulture = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            Assert.Equal(expected, MetricFormatter.FormatSpeed(kbps));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = prevCulture;
        }
    }

    [Fact]
    public void FormatFanValue_HandlesRpmAndPercentCombinations()
    {
        Assert.Equal("1200 RPM (55%)", MetricFormatter.FormatFanValue(new FanReading { Rpm = 1200, Percent = 55 }));
        Assert.Equal("950 RPM", MetricFormatter.FormatFanValue(new FanReading { Rpm = 950 }));
        Assert.Equal("40%", MetricFormatter.FormatFanValue(new FanReading { Percent = 40 }));
        Assert.Equal("—", MetricFormatter.FormatFanValue(new FanReading()));
    }

    [Fact]
    public void PopulatePowerMetrics_UsesPsuSensorWhenPresent()
    {
        var power = new PowerMetrics();
        MetricFormatter.PopulatePowerMetrics(power, cpuPowerW: 45f, gpuPowerW: 120f, dramPowerW: 5f, psuPowerW: 215f);

        Assert.True(power.IsFromPsuSensor);
        Assert.Equal(170f, power.MeasuredComponentsW);
        Assert.Equal(215f, power.EstimatedTotalW);
    }

    [Fact]
    public void PopulatePowerMetrics_EstimatesWithPlatformOverheadWhenNoPsu()
    {
        var power = new PowerMetrics { PlatformOverheadW = 35f };
        MetricFormatter.PopulatePowerMetrics(power, cpuPowerW: 25f, gpuPowerW: 37f, dramPowerW: null, psuPowerW: null);

        Assert.False(power.IsFromPsuSensor);
        Assert.Equal(62f, power.MeasuredComponentsW);
        Assert.Equal(97f, power.EstimatedTotalW);
    }

    [Fact]
    public void PopulatePowerMetrics_AllNull_LeavesTotalNull()
    {
        var power = new PowerMetrics();
        MetricFormatter.PopulatePowerMetrics(power, null, null, null, null);

        Assert.Null(power.MeasuredComponentsW);
        Assert.Null(power.EstimatedTotalW);
    }
}
