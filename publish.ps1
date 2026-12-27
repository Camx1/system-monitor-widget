param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$OutputDir = "publish"
)

$ErrorActionPreference = "Stop"

Write-Host "Building SystemWidget ($Configuration)..." -ForegroundColor Cyan
dotnet build -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build failed with exit code $LASTEXITCODE"
}

Write-Host "Publishing SystemWidget to $OutputDir..." -ForegroundColor Cyan
dotnet publish -c $Configuration -r $Runtime --self-contained false --no-restore -o $OutputDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$exe = Join-Path $OutputDir "SystemWidget.exe"
if (-not (Test-Path $exe)) {
    throw "Published executable not found at $exe"
}

$info = Get-Item $exe
Write-Host "Published successfully: $($info.FullName) ($($info.Length) bytes)" -ForegroundColor Green
