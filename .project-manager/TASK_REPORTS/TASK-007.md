# Task Report: TASK-007 — Add Unit Tests for Settings & Power Logic

## Summary
Extracted pure formatting and power calculation helpers into `Services/MetricFormatter.cs`, added `SettingsService(string customSettingsPath)` and `AllowNamedFloatingPointLiterals` (fixing a latent `double.NaN` JSON serialization bug), and created `SystemWidget.Tests` with 12 xUnit tests.

## Outputs
- `Services/MetricFormatter.cs`
- `Services/SettingsService.cs`
- `SystemWidget.Tests/SystemWidget.Tests.csproj`
- `SystemWidget.Tests/SettingsAndMetricsTests.cs`

## Validation Evidence
- `dotnet test SystemWidget.Tests\SystemWidget.Tests.csproj -c Release --no-restore`: `Passed! - Failed: 0, Passed: 12, Skipped: 0, Total: 12, Duration: 61 ms`.
