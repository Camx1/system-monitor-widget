# Project Discovery Report

## 1. Classification
- **Type**: `PARTIAL`
- **Project Purpose**: Standalone, resizable, frameless Windows desktop hardware monitoring widget (`SystemWidget`) showing real-time CPU, GPU, RAM, fans/motherboard temperatures, storage/network activity, system info, and estimated/measured total system power consumption (W).
- **Technology Stack**:
  - C# / WPF (.NET 8, `net8.0-windows`, `UseWPF`, `UseWindowsForms` for system tray `NotifyIcon`)
  - `LibreHardwareMonitorLib` `0.9.6` + `PawnIO` `2.2.0` (WHQL-signed driver compatible with Windows HVCI)
  - `System.Management` `10.0.2` (WMI `Win32_PhysicalMemory` metadata)
  - `nvidia-smi` CLI fallback for NVIDIA RTX 50-series telemetry
  - Windows Task Scheduler (`schtasks.exe`) for UAC-free autostart

## 2. Verified Facts vs. Assumptions
### Verified Facts (Observed in Files / Tool Output)
- Project manifest: `SystemWidget.csproj` targeting `net8.0-windows`, referencing `LibreHardwareMonitorLib 0.9.6` and `System.Management 10.0.2`, with `app.manifest` (`requireAdministrator`).
- Source structure:
  - `App.xaml`, `App.xaml.cs` (dark glass theme, styles, unhandled exception handler)
  - `MainWindow.xaml` (63,682 bytes), `MainWindow.xaml.cs` (38,772 bytes) — responsive 1/2/3-column dashboard, All Sensors explorer, Settings view, Drag & Drop + `▲`/`▼` card reordering, tray integration
  - `Controls/SparklineControl.cs` — lightweight custom WPF sparkline renderer
  - `Models/SystemSnapshot.cs` — snapshot, CPU/GPU/RAM/Power/SystemInfo/RawSensor models
  - `Services/HardwareMonitorService.cs` — sensor polling, WMI RAM metadata, `nvidia-smi` fallback, idle virtual/Bluetooth adapter filtering
  - `Services/SettingsService.cs` — JSON persistence in `%LocalAppData%\SystemWidget\settings.json` (`VisibilitySettings`, `CardOrder`, window geometry, opacity, scale, refresh rate)
  - `Services/AutoStartService.cs` — Task Scheduler `SystemWidgetAutoStart` (`/SC ONLOGON /RL HIGHEST`)
- Verified host hardware: `12th Gen Intel(R) Core(TM) i5-12400F`, `NVIDIA GeForce RTX 5070 Ti`, `2×8 GB Kingston DDR4 @ 3200 MT/s`, `ASUSTeK PRIME B660-PLUS D4`, Windows HVCI active (`SecurityServicesRunning = 2`).
- Build verified: `dotnet build -c Release --no-restore` and `dotnet publish -c Release -r win-x64 --self-contained false --no-restore` succeeded with 0 errors and 0 warnings.
- No `.git` repository, no automated test project, and no CI/CD configuration exist in the workspace.
- Multiple incremental publish directories exist (`publish`, `publish_v2`, `publish_v3`, `publish_v4`, `publish_v5`) due to file locks when publishing while an elevated instance was running.

### Assumptions (Needs User Clarification)
- User may want to consolidate `publish_v2`–`publish_v5` into a single `publish/` directory once the running instance is closed.
- User may want Git version control initialized for future changes.
- User may want additional features later (e.g., temperature/load alerts, custom color themes, or automated tests).

## 3. Architecture & Main Modules
- **Presentation (`MainWindow.xaml`, `MainWindow.xaml.cs`, `Controls/SparklineControl.cs`, `App.xaml`)**: Frameless transparent `WindowChrome` with `DispatcherTimer` polling, adaptive `UniformGrid` layout, scale transform (`0.75x–1.5x`), and `NotifyIcon` tray menu.
- **Monitoring (`Services/HardwareMonitorService.cs`, `Models/SystemSnapshot.cs`)**: Encapsulates `LibreHardwareMonitor.Hardware.Computer` with recursive `SubHardware` traversal, WMI RAM configuration lookup, and `nvidia-smi` fallback.
- **Persistence & OS Integration (`Services/SettingsService.cs`, `Services/AutoStartService.cs`)**: LocalAppData JSON settings and Task Scheduler autostart.

## 4. Functionality Status
- **Completed**:
  - Real-time monitoring for CPU, GPU, RAM, Fans/Board Temps, Storage/Network, System Info, Total Power (W), and All Sensors explorer.
  - Resizable window with responsive 1/2/3-column reflow and UI scaling (`A-`/`A+`).
  - Per-block and per-parameter visibility checkboxes in Settings.
  - Tile reordering via Drag & Drop and `▲`/`▼` buttons.
  - Windows autostart via Task Scheduler and system tray integration.
- **Incomplete / Missing**:
  - Release directory consolidation (`publish_v2`–`publish_v5` cleanup).
  - Git repository initialization (`.gitignore`).
  - Automated unit tests (`SettingsService` normalization, power math, formatting).
  - Modularization of `MainWindow.xaml` / `MainWindow.xaml.cs` into smaller UserControls/ViewModels.
- **Known Bugs / Technical Debt**:
  - `MainWindow.xaml` (~63 KB) and `MainWindow.xaml.cs` (~38 KB) are monolithic; adding more cards/settings will be easier after splitting into UserControls.
  - Publishing while the elevated widget is running locks `publish\*.dll`, requiring a separate output folder or closing the widget first.
- **Testing & CI Status**: Manual build/publish verification only; no automated test suite or CI pipeline.

## 5. Risks & Unresolved Questions
- **Risks**:
  - Target machines without `PawnIO` installed and with HVCI enabled will fall back to limited sensors (no Ring0 CPU temps/clocks).
  - Monolithic `MainWindow` increases regression risk on future UI edits.
- **Unresolved Questions**:
  1. Should we clean up `publish_v2`–`publish_v5` and keep a single `publish/` folder (once the running widget is closed)?
  2. Should we initialize a Git repository with a `.gitignore`?
  3. Are there new features desired next (e.g., threshold alerts, profiles, or unit tests/refactoring)?
