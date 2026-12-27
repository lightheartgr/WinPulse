# Rebuilds WinPulse (.NET Framework 4.8 - zero extra runtime needed on Windows 10/11 & IoT LTSC!)
# and produces a pure, standalone single-EXE installer: dist\WinPulse-Setup-1.2.1.exe
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host "1/3 Building WinPulse (.NET 4.8 - single exe)..." -ForegroundColor Cyan
$stageApp = "$root\Setup\stage-app"
if (Test-Path $stageApp) { Remove-Item $stageApp -Recurse -Force }
dotnet build "$root\WinPulse.csproj" -c Release -o $stageApp -p:DebugType=none -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw "WinPulse build failed." }

# Remove unneeded XML/config noise if any, keep WinPulse.exe + WinPulse.exe.config + Assets\WinPulse.ico
Get-ChildItem $stageApp -Filter '*.pdb' -ErrorAction SilentlyContinue | Remove-Item -Force

Write-Host "2/3 Packing payload.zip..." -ForegroundColor Cyan
$zipPath = "$root\Setup\payload.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageApp, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host "3/3 Building pure single-file WinPulse-Setup-1.3.1.exe..." -ForegroundColor Cyan
$setupOut = "$root\Setup\publish"
if (Test-Path $setupOut) { Remove-Item $setupOut -Recurse -Force }
dotnet build "$root\Setup\WinPulseSetup.csproj" -c Release -o $setupOut -p:DebugType=none -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw "WinPulseSetup build failed." }

$distDir = "$root\dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
Get-ChildItem "$distDir\WinPulse-*.exe" -ErrorAction SilentlyContinue | Remove-Item -Force
$outSetup = "$distDir\WinPulse-Setup-1.3.1.exe"
$outPortable = "$distDir\WinPulse-Portable-1.3.1.exe"
Copy-Item "$setupOut\WinPulseSetup.exe" $outSetup -Force
Copy-Item "$stageApp\WinPulse.exe" $outPortable -Force

$fiSetup = Get-Item $outSetup
$fiPort  = Get-Item $outPortable
Write-Host "`nDONE! Standalone single-EXE binaries created (zero extra runtime needed!):" -ForegroundColor Green
Write-Host "  Setup:    $($fiSetup.FullName) ($([math]::Round($fiSetup.Length/1KB, 1)) KB)" -ForegroundColor White
Write-Host "  Portable: $($fiPort.FullName) ($([math]::Round($fiPort.Length/1KB, 1)) KB)" -ForegroundColor White
