# Builds the PC app (Release), runs the tests, and copies everything to dist\PC.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$pc   = Join-Path $root 'PC'

dotnet test (Join-Path $pc 'tests\MonitorX.Core.Tests')
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

$out = Join-Path $root 'dist\PC'
dotnet publish (Join-Path $pc 'src\MonitorX.App') -c Release -r win-x64 --self-contained false -o $out
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

# Bring along the tools and phone app if they exist.
foreach ($f in 'tools\ffmpeg.exe', 'dist\MonitorX.apk') {
    $src = Join-Path $root $f
    if (Test-Path $src) { Copy-Item $src $out -Force }
}
Write-Host "Done: $out\MonitorX.App.exe"
