using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SystemWidget.Models;
using SystemWidget.Services;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;

namespace SystemWidget;

public partial class MainWindow : Window
{
    private const int HistoryCapacity = 60;

    private readonly SettingsService _settingsService = new();
    private readonly AutoStartService _autoStartService = new();
    private readonly WidgetSettings _settings;
    private readonly HardwareMonitorService _monitor;
    private readonly DispatcherTimer _timer;
    private readonly Queue<double> _cpuHistory = new(HistoryCapacity);
    private readonly Queue<double> _gpuHistory = new(HistoryCapacity);
    private readonly Queue<double> _ramHistory = new(HistoryCapacity);
    private readonly Queue<double> _powerHistory = new(HistoryCapacity);
    private float _peakPowerW;

    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ToolStripMenuItem? _trayAutoStartItem;
    private SystemSnapshot? _latestSnapshot;
    private bool _isSampling;
    private bool _isInitialized;
    private bool _forceExit;
    private System.Windows.Point? _dragStartPoint;
    private string? _dragSourceId;

    public MainWindow()
    {
        InitializeComponent();

        _settings = _settingsService.Load();
        WireSettingsView();
        ApplyLoadedSettings();

        _monitor = new HardwareMonitorService();
        InitializeTrayIcon();

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(_settings.RefreshIntervalMs)
        };
        _timer.Tick += async (_, _) => await RefreshMetricsAsync();
        _timer.Start();

        _isInitialized = true;
        Loaded += async (_, _) => await RefreshMetricsAsync();
    }

    private void ApplyLoadedSettings()
    {
        Width = _settings.Width;
        Height = _settings.Height;

        if (!double.IsNaN(_settings.Left) && !double.IsNaN(_settings.Top))
        {
            var virtualWidth = SystemParameters.VirtualScreenWidth;
            var virtualHeight = SystemParameters.VirtualScreenHeight;
            if (_settings.Left >= -50 && _settings.Left < virtualWidth - 50 &&
                _settings.Top >= -50 && _settings.Top < virtualHeight - 50)
            {
                Left = _settings.Left;
                Top = _settings.Top;
            }
            else
            {
                PositionBottomRight();
            }
        }
        else
        {
            PositionBottomRight();
        }

        Topmost = _settings.AlwaysOnTop;
        TopmostBtn.IsChecked = _settings.AlwaysOnTop;

        ApplyBackgroundOpacity(_settings.Opacity);
        ApplyScale(_settings.UiScale);
        UpdateStatusText(_settings.RefreshIntervalMs);

        SettingsViewControl.SyncFromSettings(_settings, _autoStartService.IsEnabled());
        ApplyCardOrder();
        ApplyVisibilitySettings();
        UpdateResponsiveColumns();
    }

    private void WireSettingsView()
    {
        SettingsViewControl.OpacityChanged += opacity =>
        {
            ApplyBackgroundOpacity(opacity);
            _settings.Opacity = opacity;
            _settingsService.Save(_settings);
        };
        SettingsViewControl.RefreshRateChanged += ms =>
        {
            _settings.RefreshIntervalMs = ms;
            _timer.Interval = TimeSpan.FromMilliseconds(ms);
            UpdateStatusText(ms);
            _settingsService.Save(_settings);
        };
        SettingsViewControl.LockPositionChanged += locked =>
        {
            _settings.Locked = locked;
            _settingsService.Save(_settings);
        };
        SettingsViewControl.AutoStartToggled += HandleAutoStartToggle;
        SettingsViewControl.VisibilityChanged += vis =>
        {
            _settings.Visibility = vis;
            ApplyVisibilitySettings();
            _settingsService.Save(_settings);
        };
        SettingsViewControl.EnableAllRequested += () =>
        {
            _settings.Visibility = new VisibilitySettings();
            SettingsViewControl.SyncFromSettings(_settings, _autoStartService.IsEnabled());
            ApplyVisibilitySettings();
            _settingsService.Save(_settings);
        };
        SettingsViewControl.ResetRequested += () =>
        {
            _settings.Visibility = new VisibilitySettings();
            _settings.CardOrder = WidgetSettings.DefaultCardOrder();
            _settings.Opacity = 0.92;
            _settings.UiScale = 1.0;
            _settings.RefreshIntervalMs = 1000;
            _settings.Locked = false;

            ApplyBackgroundOpacity(_settings.Opacity);
            ApplyScale(_settings.UiScale);
            _timer.Interval = TimeSpan.FromMilliseconds(_settings.RefreshIntervalMs);
            UpdateStatusText(_settings.RefreshIntervalMs);
            SettingsViewControl.SyncFromSettings(_settings, _autoStartService.IsEnabled());
            ApplyCardOrder();
            ApplyVisibilitySettings();
            _settingsService.Save(_settings);
        };
        SettingsViewControl.MoveCardRequested += ShiftCard;
    }

    private void PositionBottomRight()
    {
        var area = SystemParameters.WorkArea;
        Left = Math.Max(area.Left, area.Right - Width - 18);
        Top = Math.Max(area.Top, area.Bottom - Height - 18);
    }

    private void InitializeTrayIcon()
    {
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Показати / Сховати", null, (_, _) => ToggleVisibility());
        menu.Items.Add("Поверх усіх вікон", null, (_, _) =>
        {
            Topmost = !Topmost;
            TopmostBtn.IsChecked = Topmost;
            _settings.AlwaysOnTop = Topmost;
            _settingsService.Save(_settings);
        });
        menu.Items.Add("Скинути розмір", null, (_, _) =>
        {
            Width = 480;
            Height = 680;
            ApplyScale(1.0);
            PositionBottomRight();
            SaveCurrentSettings();
        });
        _trayAutoStartItem = new WinForms.ToolStripMenuItem("Автозапуск з Windows")
        {
            Checked = _autoStartService.IsEnabled()
        };
        _trayAutoStartItem.Click += (_, _) =>
        {
            var next = !(_trayAutoStartItem.Checked);
            HandleAutoStartToggle(next);
        };
        menu.Items.Add(_trayAutoStartItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Вихід", null, (_, _) =>
        {
            _forceExit = true;
            Close();
        });

        _trayIcon = new WinForms.NotifyIcon
        {
            Text = "System Monitor Widget",
            Icon = CreateTrayIcon(),
            Visible = true,
            ContextMenuStrip = menu
        };
        _trayIcon.DoubleClick += (_, _) => ToggleVisibility();
    }

    private static Drawing.Icon CreateTrayIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/app-icon.ico"));
            if (streamInfo?.Stream != null)
            {
                return new Drawing.Icon(streamInfo.Stream);
            }
        }
        catch
        {
            // Fall back to procedural icon below
        }

        try
        {
            using var bmp = new Drawing.Bitmap(32, 32);
            using var g = Drawing.Graphics.FromImage(bmp);
            g.Clear(Drawing.Color.FromArgb(17, 21, 30));
            using var pen = new Drawing.Pen(Drawing.Color.FromArgb(56, 189, 248), 3);
            g.DrawRectangle(pen, 3, 3, 25, 25);
            using var linePen = new Drawing.Pen(Drawing.Color.FromArgb(52, 211, 153), 2.5f);
            g.DrawLines(linePen, new[]
            {
                new Drawing.Point(6, 20),
                new Drawing.Point(12, 14),
                new Drawing.Point(17, 19),
                new Drawing.Point(25, 9)
            });
            var hIcon = bmp.GetHicon();
            return Drawing.Icon.FromHandle(hIcon);
        }
        catch
        {
            return Drawing.SystemIcons.Application;
        }
    }

    private void ToggleVisibility()
    {
        if (IsVisible)
        {
            Hide();
        }
        else
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }
    }

    private async Task RefreshMetricsAsync()
    {
        if (_isSampling) return;
        _isSampling = true;

        try
        {
            var snapshot = await Task.Run(() => _monitor.CaptureSnapshot());
            _latestSnapshot = snapshot;
            RenderSnapshot(snapshot);
        }
        catch
        {
            // Keep UI alive even if a sensor read throws transiently
        }
        finally
        {
            _isSampling = false;
        }
    }

    private void RenderSnapshot(SystemSnapshot s)
    {
        AdminWarningBadge.Visibility = s.IsElevated ? Visibility.Collapsed : Visibility.Visible;

        // CPU
        CpuNameText.Text = s.Cpu.Name;
        CpuLoadText.Text = s.Cpu.TotalLoad != null ? $"{s.Cpu.TotalLoad:0}%" : "—%";
        CpuTempText.Text = s.Cpu.PackageTemp != null ? $"{s.Cpu.PackageTemp:0.#} °C" : "— °C";
        CpuTempText.Foreground = GetTempBrush(s.Cpu.PackageTemp);
        CpuClockText.Text = s.Cpu.AvgClockMhz != null
            ? $"{s.Cpu.AvgClockMhz / 1000f:0.00} / {s.Cpu.MaxClockMhz / 1000f:0.00} GHz"
            : "— MHz";
        CpuPowerText.Text = s.Cpu.PackagePower != null ? $"{s.Cpu.PackagePower:0.#} W" : "— W";

        PushHistory(_cpuHistory, s.Cpu.TotalLoad ?? 0);
        CpuSparkline.Values = _cpuHistory.ToArray();

        CpuCoresList.ItemsSource = s.Cpu.Cores.Select(c => new CoreViewItem
        {
            Label = $"C{c.Index}",
            LoadValue = c.Load ?? 0,
            Details = c.ClockMhz != null
                ? $"{c.Load ?? 0:0}% • {c.ClockMhz / 1000f:0.00}G"
                : $"{c.Load ?? 0:0}%"
        }).ToList();

        // GPU
        GpuNameText.Text = s.Gpu.Name;
        GpuLoadText.Text = s.Gpu.CoreLoad != null ? $"{s.Gpu.CoreLoad:0}%" : "—%";
        GpuTempText.Text = s.Gpu.CoreTemp != null
            ? (s.Gpu.HotSpotTemp != null
                ? $"{s.Gpu.CoreTemp:0.#}°C (HS {s.Gpu.HotSpotTemp:0.#}°)"
                : $"{s.Gpu.CoreTemp:0.#} °C")
            : "— °C";
        GpuTempText.Foreground = GetTempBrush(s.Gpu.CoreTemp);

        GpuClockText.Text = s.Gpu.CoreClockMhz != null
            ? $"{s.Gpu.CoreClockMhz:0} / {s.Gpu.MemoryClockMhz ?? 0:0} MHz"
            : "— MHz";

        var powerPart = s.Gpu.PowerW != null ? $"{s.Gpu.PowerW:0.#} W" : "— W";
        var fanPart = s.Gpu.FanRpm != null
            ? $"{s.Gpu.FanRpm:0} RPM"
            : (s.Gpu.FanPercent != null ? $"{s.Gpu.FanPercent:0}%" : "—");
        GpuPowerFanText.Text = $"{powerPart} • {fanPart}";

        if (s.Gpu.VramUsedMb != null && s.Gpu.VramTotalMb != null && s.Gpu.VramTotalMb > 0)
        {
            var usedGb = s.Gpu.VramUsedMb.Value / 1024f;
            var totalGb = s.Gpu.VramTotalMb.Value / 1024f;
            GpuVramText.Text = $"{usedGb:0.0} / {totalGb:0.0} GB";
            GpuVramBar.Value = Math.Clamp(s.Gpu.VramLoadPercent ?? (usedGb / totalGb * 100f), 0, 100);
        }
        else
        {
            GpuVramText.Text = "— / — GB";
            GpuVramBar.Value = 0;
        }

        PushHistory(_gpuHistory, s.Gpu.CoreLoad ?? 0);
        GpuSparkline.Values = _gpuHistory.ToArray();

        // RAM
        RamConfigText.Text = !string.IsNullOrWhiteSpace(s.Ram.ConfigurationText)
            ? s.Ram.ConfigurationText
            : (s.Ram.SpeedMt != null ? $"RAM @ {s.Ram.SpeedMt} MT/s" : "Системна пам'ять");
        RamLoadText.Text = s.Ram.LoadPercent != null ? $"{s.Ram.LoadPercent:0}%" : "—%";
        RamUsageText.Text = s.Ram.UsedGb != null && s.Ram.TotalGb != null
            ? $"Використано: {s.Ram.UsedGb:0.0} / {s.Ram.TotalGb:0.0} GB"
            : "Використано: — / — GB";
        RamAvailText.Text = s.Ram.AvailableGb != null
            ? $"Вільно: {s.Ram.AvailableGb:0.0} GB"
            : "Вільно: — GB";
        RamBar.Value = Math.Clamp(s.Ram.LoadPercent ?? 0, 0, 100);

        PushHistory(_ramHistory, s.Ram.LoadPercent ?? 0);
        RamSparkline.Values = _ramHistory.ToArray();

        // Fans
        var fanItems = s.Fans.Select(f => new KeyValueViewItem
        {
            Name = f.Name,
            ValueText = MetricFormatter.FormatFanValue(f)
        }).ToList();
        FansList.ItemsSource = fanItems;
        NoFansText.Visibility = fanItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Board & Storage Temps
        var tempItems = s.Temperatures
            .Take(10)
            .Select(t => new TempViewItem
            {
                Name = t.Name,
                ValueText = $"{t.Celsius:0.#}°C",
                ValueBrush = GetTempBrush(t.Celsius)
            })
            .ToList();
        BoardTempsList.ItemsSource = tempItems;

        // Storage
        StorageList.ItemsSource = s.Storage.Select(st =>
        {
            var temp = st.TempCelsius != null ? $"{st.TempCelsius:0}°C" : "—°C";
            var rw = (st.ReadMbPerSec != null || st.WriteMbPerSec != null)
                ? $" • R:{st.ReadMbPerSec ?? 0:0.0} W:{st.WriteMbPerSec ?? 0:0.0} MB/s"
                : string.Empty;
            return new KeyValueViewItem
            {
                Name = st.Name,
                Details = $"{temp}{rw}"
            };
        }).ToList();

        // Network
        NetworkList.ItemsSource = s.Network.Select(n => new KeyValueViewItem
        {
            Name = n.Name,
            Details = $"↓ {MetricFormatter.FormatSpeed(n.DownloadKbps)}  ↑ {MetricFormatter.FormatSpeed(n.UploadKbps)}"
        }).ToList();

        // System Info
        SysBoardText.Text = string.IsNullOrWhiteSpace(s.SystemInfo.MotherboardName)
            ? "Не визначено"
            : s.SystemInfo.MotherboardName;
        var up = s.SystemInfo.Uptime;
        SysUptimeText.Text = up.TotalDays >= 1
            ? $"{(int)up.TotalDays}д {up.Hours:00}:{up.Minutes:00}:{up.Seconds:00}"
            : $"{up.Hours:00}:{up.Minutes:00}:{up.Seconds:00}";
        SysProcessText.Text = s.SystemInfo.ProcessCount.ToString();
        SysSensorCountText.Text = s.SystemInfo.SensorCount.ToString();
        if (s.SystemInfo.IsDriverActive)
        {
            SysDriverText.Text = "Активний (PawnIO / Ring0)";
            SysDriverText.Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153));
        }
        else
        {
            SysDriverText.Text = s.IsElevated ? "Обмежений (HVCI)" : "Потрібні права адміна";
            SysDriverText.Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36));
        }

        // Power Consumption
        var p = s.Power;
        PowerCpuText.Text = p.CpuPowerW != null ? $"{p.CpuPowerW:0.#} W" : "— W";
        PowerGpuText.Text = p.GpuPowerW != null ? $"{p.GpuPowerW:0.#} W" : "— W";

        if (p.EstimatedTotalW != null)
        {
            var totalW = p.EstimatedTotalW.Value;
            _peakPowerW = Math.Max(_peakPowerW, totalW);

            TotalPowerText.Text = p.IsFromPsuSensor ? $"{totalW:0} W" : $"~{totalW:0} W";
            PsuPowerSourceText.Text = p.IsFromPsuSensor
                ? "Датчик блока живлення"
                : "Оцінка (CPU + GPU + платформа)";
            PowerPeakText.Text = $"{_peakPowerW:0} W";

            var dramPart = p.DramPowerW != null ? $" • DRAM: {p.DramPowerW:0.#} W" : string.Empty;
            PowerBreakdownText.Text = p.IsFromPsuSensor
                ? $"CPU + GPU: {p.MeasuredComponentsW ?? 0:0} W{dramPart}"
                : $"Компоненти: {p.MeasuredComponentsW ?? 0:0} W{dramPart} • Плата/SSD: ~{p.PlatformOverheadW:0} W";

            if (_powerHistory.Count >= HistoryCapacity)
            {
                _powerHistory.Dequeue();
            }
            _powerHistory.Enqueue(Math.Max(0, totalW));

            var scaleMax = Math.Max(150.0, Math.Ceiling(Math.Max(_peakPowerW, totalW) * 1.15 / 50.0) * 50.0);
            PowerSparkline.MaxValue = scaleMax;
            PowerSparkline.Values = _powerHistory.ToArray();
        }
        else
        {
            TotalPowerText.Text = "— W";
            PowerPeakText.Text = "— W";
            PowerBreakdownText.Text = "Немає даних про споживання";
        }

        // Raw Sensors tab (only update if visible to avoid unnecessary layout work)
        if (SensorsScroll.Visibility == Visibility.Visible)
        {
            ApplyRawSensorFilter();
        }
    }

    private void ApplyRawSensorFilter()
    {
        if (_latestSnapshot == null) return;

        var query = SensorFilterBox.Text.Trim();
        if (string.IsNullOrEmpty(query))
        {
            RawSensorsList.ItemsSource = _latestSnapshot.RawSensorGroups;
            return;
        }

        var filtered = new List<RawSensorGroup>();
        foreach (var g in _latestSnapshot.RawSensorGroups)
        {
            var matches = g.HardwareName.Contains(query, StringComparison.OrdinalIgnoreCase)
                ? g.Sensors
                : g.Sensors.Where(s =>
                    s.SensorName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    s.SensorType.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

            if (matches.Count > 0)
            {
                var copy = new RawSensorGroup
                {
                    HardwareName = g.HardwareName,
                    HardwareType = g.HardwareType
                };
                copy.Sensors.AddRange(matches);
                filtered.Add(copy);
            }
        }

        RawSensorsList.ItemsSource = filtered;
    }

    private static Brush GetTempBrush(float? celsius)
    {
        if (celsius == null) return new SolidColorBrush(Color.FromRgb(226, 232, 240));
        if (celsius.Value >= 82f) return new SolidColorBrush(Color.FromRgb(248, 113, 113));
        if (celsius.Value >= 68f) return new SolidColorBrush(Color.FromRgb(251, 191, 36));
        return new SolidColorBrush(Color.FromRgb(52, 211, 153));
    }

    private static void PushHistory(Queue<double> queue, double value)
    {
        if (queue.Count >= HistoryCapacity)
        {
            queue.Dequeue();
        }
        queue.Enqueue(Math.Clamp(value, 0, 100));
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed && !_settings.Locked)
        {
            DragMove();
        }
    }

    private void OverviewTabBtn_Click(object sender, RoutedEventArgs e)
    {
        OverviewTabBtn.IsChecked = true;
        SensorsTabBtn.IsChecked = false;
        SettingsBtn.IsChecked = false;
        OverviewScroll.Visibility = Visibility.Visible;
        SensorsScroll.Visibility = Visibility.Collapsed;
        SensorsSearchBar.Visibility = Visibility.Collapsed;
        SettingsViewControl.Visibility = Visibility.Collapsed;
    }

    private void SensorsTabBtn_Click(object sender, RoutedEventArgs e)
    {
        OverviewTabBtn.IsChecked = false;
        SensorsTabBtn.IsChecked = true;
        SettingsBtn.IsChecked = false;
        OverviewScroll.Visibility = Visibility.Collapsed;
        SensorsScroll.Visibility = Visibility.Visible;
        SensorsSearchBar.Visibility = Visibility.Visible;
        SettingsViewControl.Visibility = Visibility.Collapsed;
        ApplyRawSensorFilter();
    }

    private void SensorFilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SensorFilterBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        ApplyRawSensorFilter();
    }

    private void TopmostBtn_Click(object sender, RoutedEventArgs e)
    {
        Topmost = TopmostBtn.IsChecked == true;
        _settings.AlwaysOnTop = Topmost;
        _settingsService.Save(_settings);
    }

    private void SettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (SettingsBtn.IsChecked == true)
        {
            OverviewTabBtn.IsChecked = false;
            SensorsTabBtn.IsChecked = false;
            OverviewScroll.Visibility = Visibility.Collapsed;
            SensorsScroll.Visibility = Visibility.Collapsed;
            SensorsSearchBar.Visibility = Visibility.Collapsed;
            SettingsViewControl.Visibility = Visibility.Visible;
        }
        else
        {
            OverviewTabBtn_Click(sender, e);
        }
    }

    private void ApplyVisibilitySettings()
    {
        var v = _settings.Visibility;

        CpuCard.Visibility = ToVis(v.ShowCpuCard);
        CpuTempBlock.Visibility = ToVis(v.CpuShowTemp);
        CpuClockBlock.Visibility = ToVis(v.CpuShowClock);
        CpuPowerBlock.Visibility = ToVis(v.CpuShowPower);
        CpuMetricsRow.Visibility = ToVis(v.CpuShowTemp || v.CpuShowClock || v.CpuShowPower);
        CpuSparklineBlock.Visibility = ToVis(v.CpuShowSparkline);
        CpuCoresList.Visibility = ToVis(v.CpuShowCores);

        GpuCard.Visibility = ToVis(v.ShowGpuCard);
        GpuTempBlock.Visibility = ToVis(v.GpuShowTemp);
        GpuClockBlock.Visibility = ToVis(v.GpuShowClock);
        GpuPowerFanBlock.Visibility = ToVis(v.GpuShowPowerFan);
        GpuMetricsRow.Visibility = ToVis(v.GpuShowTemp || v.GpuShowClock || v.GpuShowPowerFan);
        GpuVramBlock.Visibility = ToVis(v.GpuShowVram);
        GpuSparklineBlock.Visibility = ToVis(v.GpuShowSparkline);

        RamCard.Visibility = ToVis(v.ShowRamCard);
        RamConfigText.Visibility = ToVis(v.RamShowConfig);
        RamUsageRow.Visibility = ToVis(v.RamShowUsageDetails);
        RamBar.Visibility = ToVis(v.RamShowBar);
        RamSparklineBlock.Visibility = ToVis(v.RamShowSparkline);

        FansBoardCard.Visibility = ToVis(v.ShowFansBoardCard);
        FansSection.Visibility = ToVis(v.FansShowFans);
        BoardTempsSection.Visibility = ToVis(v.FansShowBoardTemps);

        StorageNetworkCard.Visibility = ToVis(v.ShowStorageNetworkCard);
        StorageSection.Visibility = ToVis(v.StorageShowDrives);
        NetworkSection.Visibility = ToVis(v.StorageShowNetwork);

        SystemCard.Visibility = ToVis(v.ShowSystemCard);
        SysBoardRow.Visibility = ToVis(v.SysShowBoard);
        SysUptimeRow.Visibility = ToVis(v.SysShowUptime);
        SysProcessRow.Visibility = ToVis(v.SysShowProcesses);
        SysSensorCountRow.Visibility = ToVis(v.SysShowSensorCount);
        SysDriverRow.Visibility = ToVis(v.SysShowDriver);

        PowerCard.Visibility = ToVis(v.ShowPowerCard);
        PowerCpuBlock.Visibility = ToVis(v.PowerShowCpu);
        PowerGpuBlock.Visibility = ToVis(v.PowerShowGpu);
        PowerPeakBlock.Visibility = ToVis(v.PowerShowPeak);
        PowerMetricsRow.Visibility = ToVis(v.PowerShowCpu || v.PowerShowGpu || v.PowerShowPeak);
        PowerBreakdownText.Visibility = ToVis(v.PowerShowBreakdown);
        PowerSparklineBlock.Visibility = ToVis(v.PowerShowSparkline);

        UpdateResponsiveColumns();
    }

    private static Visibility ToVis(bool visible) =>
        visible ? Visibility.Visible : Visibility.Collapsed;

    private void ApplyCardOrder()
    {
        var dashMap = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase)
        {
            ["cpu"] = CpuCard,
            ["gpu"] = GpuCard,
            ["ram"] = RamCard,
            ["fans"] = FansBoardCard,
            ["storage"] = StorageNetworkCard,
            ["system"] = SystemCard,
            ["power"] = PowerCard
        };

        DashboardGrid.Children.Clear();
        foreach (var id in _settings.CardOrder)
        {
            if (dashMap.TryGetValue(id, out var dCard))
            {
                DashboardGrid.Children.Add(dCard);
            }
        }

        SettingsViewControl.ApplyCardOrder(_settings.CardOrder);
    }

    private void Card_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_settings.Locked || sender is not Border border) return;
        _dragStartPoint = e.GetPosition(this);
        _dragSourceId = border.Tag as string;
    }

    private void Card_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_settings.Locked ||
            e.LeftButton != MouseButtonState.Pressed ||
            _dragStartPoint == null ||
            string.IsNullOrEmpty(_dragSourceId) ||
            sender is not Border border)
        {
            return;
        }

        var currentPos = e.GetPosition(this);
        var diff = currentPos - _dragStartPoint.Value;

        if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
            Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
        {
            var data = new System.Windows.DataObject("WidgetCardId", _dragSourceId);
            DragDrop.DoDragDrop(border, data, System.Windows.DragDropEffects.Move);
            _dragStartPoint = null;
            _dragSourceId = null;
        }
    }

    private void Card_DragEnter(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent("WidgetCardId") || sender is not Border border) return;
        var sourceId = e.Data.GetData("WidgetCardId") as string;
        if (!string.Equals(sourceId, border.Tag as string, StringComparison.OrdinalIgnoreCase))
        {
            border.BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));
            border.BorderThickness = new Thickness(1.5);
        }
    }

    private void Card_DragLeave(object sender, System.Windows.DragEventArgs e)
    {
        if (sender is Border border)
        {
            RestoreCardBorder(border);
        }
    }

    private void Card_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent("WidgetCardId")
            ? System.Windows.DragDropEffects.Move
            : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void Card_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (sender is not Border targetBorder) return;
        RestoreCardBorder(targetBorder);

        if (!e.Data.GetDataPresent("WidgetCardId")) return;
        var sourceId = e.Data.GetData("WidgetCardId") as string;
        var targetId = targetBorder.Tag as string;

        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(targetId) ||
            string.Equals(sourceId, targetId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var oldIndex = _settings.CardOrder.FindIndex(x => string.Equals(x, sourceId, StringComparison.OrdinalIgnoreCase));
        var newIndex = _settings.CardOrder.FindIndex(x => string.Equals(x, targetId, StringComparison.OrdinalIgnoreCase));
        if (oldIndex < 0 || newIndex < 0) return;

        var item = _settings.CardOrder[oldIndex];
        _settings.CardOrder.RemoveAt(oldIndex);
        _settings.CardOrder.Insert(newIndex, item);

        ApplyCardOrder();
        _settingsService.Save(_settings);
    }

    private void RestoreCardBorder(Border border)
    {
        border.BorderBrush = (Brush)FindResource("CardBorderBrush");
        border.BorderThickness = new Thickness(1);
    }

    private void MoveCardUp_Click(object sender, RoutedEventArgs e) =>
        _ = sender;

    private void MoveCardDown_Click(object sender, RoutedEventArgs e) =>
        _ = sender;

    private void ShiftCard(string id, int delta)
    {
        var idx = _settings.CardOrder.FindIndex(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
        var newIdx = idx + delta;
        if (idx < 0 || newIdx < 0 || newIdx >= _settings.CardOrder.Count) return;

        (_settings.CardOrder[idx], _settings.CardOrder[newIdx]) = (_settings.CardOrder[newIdx], _settings.CardOrder[idx]);
        ApplyCardOrder();
        _settingsService.Save(_settings);
    }

    private void ScaleDownBtn_Click(object sender, RoutedEventArgs e)
    {
        ApplyScale(Math.Round(Math.Max(0.75, _settings.UiScale - 0.1), 2));
        SaveCurrentSettings();
    }

    private void ScaleUpBtn_Click(object sender, RoutedEventArgs e)
    {
        ApplyScale(Math.Round(Math.Min(1.50, _settings.UiScale + 0.1), 2));
        SaveCurrentSettings();
    }

    private void ApplyScale(double scale)
    {
        scale = Math.Clamp(scale, 0.75, 1.5);
        _settings.UiScale = scale;
        UiScaleTransform.ScaleX = scale;
        UiScaleTransform.ScaleY = scale;
        ScaleText.Text = $"Масштаб: {scale * 100:0}%";
        UpdateResponsiveColumns();
    }

    private void ApplyBackgroundOpacity(double opacity)
    {
        var alpha = (byte)Math.Clamp((int)(opacity * 255), 76, 255);
        RootBorder.Background = new SolidColorBrush(Color.FromArgb(alpha, 17, 21, 30));
    }

    private void UpdateStatusText(int ms)
    {
        StatusText.Text = $"Оновлення: {ms / 1000.0:0.0}с • Перетягуйте плитки для зміни порядку";
    }

    private void HandleAutoStartToggle(bool wantEnabled)
    {
        var (success, error) = _autoStartService.SetEnabled(wantEnabled);
        if (!success)
        {
            SettingsViewControl.SetAutoStartChecked(!wantEnabled);
            System.Windows.MessageBox.Show(
                $"Не вдалося змінити автозапуск:\n{error}",
                "System Monitor",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        SettingsViewControl.SetAutoStartChecked(wantEnabled);
        if (_trayAutoStartItem != null)
        {
            _trayAutoStartItem.Checked = wantEnabled;
        }
    }

    private void MinimizeBtn_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e)
    {
        _forceExit = true;
        Close();
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateResponsiveColumns();
        if (_isInitialized)
        {
            SaveCurrentSettings();
        }
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (_isInitialized)
        {
            SaveCurrentSettings();
        }
    }

    private void UpdateResponsiveColumns()
    {
        var effectiveWidth = ActualWidth > 0 ? ActualWidth / _settings.UiScale : Width;
        var desired = effectiveWidth switch
        {
            > 920 => 3,
            >= 560 => 2,
            _ => 1
        };

        var v = _settings.Visibility;
        var visibleCount =
            (v.ShowCpuCard ? 1 : 0) +
            (v.ShowGpuCard ? 1 : 0) +
            (v.ShowRamCard ? 1 : 0) +
            (v.ShowFansBoardCard ? 1 : 0) +
            (v.ShowStorageNetworkCard ? 1 : 0) +
            (v.ShowSystemCard ? 1 : 0) +
            (v.ShowPowerCard ? 1 : 0);

        DashboardGrid.Columns = Math.Min(desired, Math.Max(1, visibleCount));
        SettingsViewControl.SetColumns(effectiveWidth >= 560 ? 2 : 1);
    }

    private void SaveCurrentSettings()
    {
        _settings.Width = Width;
        _settings.Height = Height;
        _settings.Left = Left;
        _settings.Top = Top;
        _settingsService.Save(_settings);
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_forceExit)
        {
            SaveCurrentSettings();
        }

        _timer.Stop();
        _monitor.Dispose();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }

    private sealed class CoreViewItem
    {
        public string Label { get; init; } = string.Empty;
        public double LoadValue { get; init; }
        public string Details { get; init; } = string.Empty;
    }

    private sealed class KeyValueViewItem
    {
        public string Name { get; init; } = string.Empty;
        public string ValueText { get; init; } = string.Empty;
        public string Details { get; init; } = string.Empty;
    }

    private sealed class TempViewItem
    {
        public string Name { get; init; } = string.Empty;
        public string ValueText { get; init; } = string.Empty;
        public Brush ValueBrush { get; init; } = Brushes.White;
    }
}
