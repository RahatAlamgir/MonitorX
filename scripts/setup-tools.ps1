# One-time setup: downloads ffmpeg.exe (the video encoder MonitorX uses) into MonitorX\tools.
# Source: gyan.dev "essentials" build (the build linked from ffmpeg.org's Windows download page).
$ErrorActionPreference = 'Stop'
$root  = Split-Path -Parent $PSScriptRoot
$tools = Join-Path $root 'tools'
New-Item -ItemType Directory -Force $tools | Out-Null

if (Test-Path (Join-Path $tools 'ffmpeg.exe')) { Write-Host 'ffmpeg.exe is already there.'; return }

$zip = Join-Path $env:TEMP 'monitorx-ffmpeg.zip'
$tmp = Join-Path $env:TEMP 'monitorx-ffmpeg'
Write-Host 'Downloading ffmpeg (about 80 MB)…'
Invoke-WebRequest 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip' -OutFile $zip
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
Expand-Archive $zip $tmp
Copy-Item (Get-ChildItem $tmp -Recurse -Filter ffmpeg.exe | Select-Object -First 1).FullName $tools
Remove-Item $zip, $tmp -Recurse -Force
Write-Host "Installed: $tools\ffmpeg.exe"
