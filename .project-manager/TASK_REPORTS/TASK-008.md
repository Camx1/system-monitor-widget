# Task Report: TASK-008 — Modularize MainWindow into UserControls

## Summary
Extracted the entire Settings UI (general settings, opacity, refresh rate, lock position, autostart, and all 7 block/parameter visibility & reorder cards) from `MainWindow.xaml(.cs)` into `Controls/SettingsView.xaml` and `Controls/SettingsView.xaml.cs`, and added `<RuntimeIdentifiers>win-x64</RuntimeIdentifiers>` to `SystemWidget.csproj`.

## Outputs
- `Controls/SettingsView.xaml`
- `Controls/SettingsView.xaml.cs`
- `MainWindow.xaml`
- `MainWindow.xaml.cs`
- `SystemWidget.csproj`

## Validation Evidence
- `dotnet test SystemWidget.Tests\SystemWidget.Tests.csproj -c Release --no-restore`: `Passed! - Failed: 0, Passed: 12, Skipped: 0, Total: 12`.
- `powershell -ExecutionPolicy Bypass -File .\publish.ps1`: `Build succeeded. 0 Warning(s), 0 Error(s)`, `Published successfully: D:\антігравіті\Віжет системи\publish\SystemWidget.exe (280064 bytes)`.
