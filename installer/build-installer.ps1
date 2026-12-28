param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDir = Split-Path -Parent $scriptDir
$stageDir = Join-Path $scriptDir "stage"
$redistPawnIo = Join-Path $scriptDir "redist\PawnIO_setup.exe"
$issPath = Join-Path $scriptDir "SystemWidget.iss"

if (-not (Test-Path $redistPawnIo)) {
    throw "Missing $redistPawnIo. Download official PawnIO_setup.exe first."
}

if (Test-Path $stageDir) {
    Remove-Item -Recurse -Force $stageDir
}

Write-Host "Publishing self-contained $Runtime build..." -ForegroundColor Cyan
dotnet publish (Join-Path $rootDir "SystemWidget.csproj") `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $stageDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$isccCandidates = @(
    (Get-Command iscc -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) }

$iscc = $isccCandidates | Select-Object -First 1
if (-not $iscc) {
    throw "Inno Setup 6 (ISCC.exe) not found."
}

Write-Host "Compiling installer with $iscc..." -ForegroundColor Cyan
& $iscc $issPath
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE"
}

$outExe = Join-Path $scriptDir "output\SystemMonitor-Setup-1.0.0.exe"
if (-not (Test-Path $outExe)) {
    throw "Installer output not found at $outExe"
}

$info = Get-Item $outExe
$sizeMb = [Math]::Round($info.Length / 1MB, 2)
Write-Host "Installer built successfully: $($info.FullName) ($sizeMb MB)" -ForegroundColor Green
