# Lets your phone reach the PC app over Wi-Fi (TCP 27183 for the connection, UDP 27184 for finding the PC).
# Needs administrator rights: right-click PowerShell -> Run as administrator, then run this script.
# (If Windows already showed "Allow access?" for MonitorX and you clicked Allow, you don't need this.)
$ErrorActionPreference = 'Stop'
$exe = Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\PC\MonitorX.App.exe'

foreach ($profile in 'Private', 'Public') {
    New-NetFirewallRule -DisplayName "MonitorX ($profile)" -Direction Inbound -Action Allow -Protocol TCP -LocalPort 27183 -Profile $profile -Program $exe -ErrorAction SilentlyContinue | Out-Null
    New-NetFirewallRule -DisplayName "MonitorX discovery ($profile)" -Direction Inbound -Action Allow -Protocol UDP -LocalPort 27184 -Profile $profile -Program $exe -ErrorAction SilentlyContinue | Out-Null
}
Write-Host 'Firewall rules added for MonitorX.'
