using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SystemWidget.Services;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using UserControl = System.Windows.Controls.UserControl;

namespace SystemWidget.Controls;

public partial class SettingsView : UserControl
{
    private bool _suppressEvents = true;

    public event Action<double>? OpacityChanged;
    public event Action<int>? RefreshRateChanged;
    public event Action<bool>? LockPositionChanged;
    public event Action<bool>? AutoStartToggled;
    public event Action? EnableAllRequested;
    public event Action? ResetRequested;
    public event Action<VisibilitySettings>? VisibilityChanged;
    public event Action<string, int>? MoveCardRequested;

    public SettingsView()
    {
        InitializeComponent();
        _suppressEvents = false;
    }

    public void SyncFromSettings(WidgetSettings settings, bool isAutoStartEnabled)
    {
        _suppressEvents = true;
        try
        {
            OpacitySlider.Value = settings.Opacity;
            OpacityValueText.Text = $"{settings.Opacity * 100:0}%";
            UpdateRateButtons(settings.RefreshIntervalMs);
            LockPositionCheck.IsChecked = settings.Locked;
            AutoStartCheck.IsChecked = isAutoStartEnabled;

            var v = settings.Visibility;
            ChkShowCpuCard.IsChecked = v.ShowCpuCard;
            ChkCpuTemp.IsChecked = v.CpuShowTemp;
            ChkCpuClock.IsChecked = v.CpuShowClock;
            ChkCpuPower.IsChecked = v.CpuShowPower;
            ChkCpuSparkline.IsChecked = v.CpuShowSparkline;
            ChkCpuCores.IsChecked = v.CpuShowCores;

            ChkShowGpuCard.IsChecked = v.ShowGpuCard;
            ChkGpuTemp.IsChecked = v.GpuShowTemp;
            ChkGpuClock.IsChecked = v.GpuShowClock;
            ChkGpuPowerFan.IsChecked = v.GpuShowPowerFan;
            ChkGpuVram.IsChecked = v.GpuShowVram;
            ChkGpuSparkline.IsChecked = v.GpuShowSparkline;

            ChkShowRamCard.IsChecked = v.ShowRamCard;
            ChkRamConfig.IsChecked = v.RamShowConfig;
            ChkRamUsage.IsChecked = v.RamShowUsageDetails;
            ChkRamBar.IsChecked = v.RamShowBar;
            ChkRamSparkline.IsChecked = v.RamShowSparkline;

            ChkShowFansBoardCard.IsChecked = v.ShowFansBoardCard;
            ChkFansList.IsChecked = v.FansShowFans;
            ChkBoardTemps.IsChecked = v.FansShowBoardTemps;

            ChkShowStorageNetworkCard.IsChecked = v.ShowStorageNetworkCard;
            ChkStorageList.IsChecked = v.StorageShowDrives;
            ChkNetworkList.IsChecked = v.StorageShowNetwork;

            ChkShowSystemCard.IsChecked = v.ShowSystemCard;
            ChkSysBoard.IsChecked = v.SysShowBoard;
            ChkSysUptime.IsChecked = v.SysShowUptime;
            ChkSysProcesses.IsChecked = v.SysShowProcesses;
            ChkSysSensorCount.IsChecked = v.SysShowSensorCount;
            ChkSysDriver.IsChecked = v.SysShowDriver;

            ChkShowPowerCard.IsChecked = v.ShowPowerCard;
            ChkPowerCpu.IsChecked = v.PowerShowCpu;
            ChkPowerGpu.IsChecked = v.PowerShowGpu;
            ChkPowerPeak.IsChecked = v.PowerShowPeak;
            ChkPowerBreakdown.IsChecked = v.PowerShowBreakdown;
            ChkPowerSparkline.IsChecked = v.PowerShowSparkline;
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    public void SetAutoStartChecked(bool isChecked)
    {
        _suppressEvents = true;
        try
        {
            AutoStartCheck.IsChecked = isChecked;
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    public void SetColumns(int columns)
    {
        SettingsCardsGrid.Columns = Math.Max(1, columns);
    }

    public void ApplyCardOrder(IReadOnlyList<string> cardOrder)
    {
        var map = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase)
        {
            ["cpu"] = SetCpuCard,
            ["gpu"] = SetGpuCard,
            ["ram"] = SetRamCard,
            ["fans"] = SetFansBoardCard,
            ["storage"] = SetStorageNetworkCard,
            ["system"] = SetSystemCard,
            ["power"] = SetPowerCard
        };

        SettingsCardsGrid.Children.Clear();
        foreach (var id in cardOrder)
        {
            if (map.TryGetValue(id, out var card))
            {
                SettingsCardsGrid.Children.Add(card);
            }
        }
    }

    private void UpdateRateButtons(int ms)
    {
        var active = new SolidColorBrush(Color.FromArgb(120, 56, 189, 248));
        var normal = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255));
        Rate500Btn.Background = ms == 500 ? active : normal;
        Rate1000Btn.Background = ms == 1000 ? active : normal;
        Rate2000Btn.Background = ms == 2000 ? active : normal;
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || OpacityValueText == null) return;
        OpacityValueText.Text = $"{e.NewValue * 100:0}%";
        OpacityChanged?.Invoke(e.NewValue);
    }

    private void RateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents) return;
        if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out var ms))
        {
            UpdateRateButtons(ms);
            RefreshRateChanged?.Invoke(ms);
        }
    }

    private void LockPositionCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents) return;
        LockPositionChanged?.Invoke(LockPositionCheck.IsChecked == true);
    }

    private void AutoStartCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents) return;
        AutoStartToggled?.Invoke(AutoStartCheck.IsChecked == true);
    }

    private void EnableAllBtn_Click(object sender, RoutedEventArgs e)
    {
        EnableAllRequested?.Invoke();
    }

    private void ResetSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        ResetRequested?.Invoke();
    }

    private void VisibilityCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents) return;

        var v = new VisibilitySettings
        {
            ShowCpuCard = ChkShowCpuCard.IsChecked == true,
            CpuShowTemp = ChkCpuTemp.IsChecked == true,
            CpuShowClock = ChkCpuClock.IsChecked == true,
            CpuShowPower = ChkCpuPower.IsChecked == true,
            CpuShowSparkline = ChkCpuSparkline.IsChecked == true,
            CpuShowCores = ChkCpuCores.IsChecked == true,

            ShowGpuCard = ChkShowGpuCard.IsChecked == true,
            GpuShowTemp = ChkGpuTemp.IsChecked == true,
            GpuShowClock = ChkGpuClock.IsChecked == true,
            GpuShowPowerFan = ChkGpuPowerFan.IsChecked == true,
            GpuShowVram = ChkGpuVram.IsChecked == true,
            GpuShowSparkline = ChkGpuSparkline.IsChecked == true,

            ShowRamCard = ChkShowRamCard.IsChecked == true,
            RamShowConfig = ChkRamConfig.IsChecked == true,
            RamShowUsageDetails = ChkRamUsage.IsChecked == true,
            RamShowBar = ChkRamBar.IsChecked == true,
            RamShowSparkline = ChkRamSparkline.IsChecked == true,

            ShowFansBoardCard = ChkShowFansBoardCard.IsChecked == true,
            FansShowFans = ChkFansList.IsChecked == true,
            FansShowBoardTemps = ChkBoardTemps.IsChecked == true,

            ShowStorageNetworkCard = ChkShowStorageNetworkCard.IsChecked == true,
            StorageShowDrives = ChkStorageList.IsChecked == true,
            StorageShowNetwork = ChkNetworkList.IsChecked == true,

            ShowSystemCard = ChkShowSystemCard.IsChecked == true,
            SysShowBoard = ChkSysBoard.IsChecked == true,
            SysShowUptime = ChkSysUptime.IsChecked == true,
            SysShowProcesses = ChkSysProcesses.IsChecked == true,
            SysShowSensorCount = ChkSysSensorCount.IsChecked == true,
            SysShowDriver = ChkSysDriver.IsChecked == true,

            ShowPowerCard = ChkShowPowerCard.IsChecked == true,
            PowerShowCpu = ChkPowerCpu.IsChecked == true,
            PowerShowGpu = ChkPowerGpu.IsChecked == true,
            PowerShowPeak = ChkPowerPeak.IsChecked == true,
            PowerShowBreakdown = ChkPowerBreakdown.IsChecked == true,
            PowerShowSparkline = ChkPowerSparkline.IsChecked == true
        };

        VisibilityChanged?.Invoke(v);
    }

    private void MoveCardUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            MoveCardRequested?.Invoke(id, -1);
        }
    }

    private void MoveCardDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            MoveCardRequested?.Invoke(id, +1);
        }
    }
}
