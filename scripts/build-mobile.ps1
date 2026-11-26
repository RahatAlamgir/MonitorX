# Builds the Android app (debug APK) and copies it to dist\MonitorX.apk so the PC app can install it on the phone.
# Needs: Android Studio (for its bundled JDK) and the Android SDK. First run downloads Gradle + libraries.
$root   = Split-Path -Parent $PSScriptRoot
$mobile = Join-Path $root 'Mobile'

$jdk = 'C:\Program Files\Android\Android Studio\jbr'
if (-not (Test-Path "$jdk\bin\java.exe")) { throw "Android Studio's JDK not found at $jdk. Edit scripts\build-mobile.ps1." }
$env:JAVA_HOME = $jdk

$sdk = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { Join-Path $env:LOCALAPPDATA 'Android\Sdk' }
if (-not (Test-Path $sdk)) { throw "Android SDK not found at $sdk." }
Set-Content -Path (Join-Path $mobile 'local.properties') -Value ("sdk.dir=" + ($sdk -replace '\\', '/')) -Encoding ascii

Push-Location $mobile
try {
    # cmd /c keeps Gradle's harmless stderr warnings from being treated as errors.
    cmd /c ".\gradlew.bat assembleDebug --console=plain"
    if ($LASTEXITCODE -ne 0) { throw "Gradle build failed." }
} finally { Pop-Location }

$apk = Join-Path $mobile 'app\build\outputs\apk\debug\app-debug.apk'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
Copy-Item $apk (Join-Path $dist 'MonitorX.apk') -Force
Write-Host "Done: $dist\MonitorX.apk"
