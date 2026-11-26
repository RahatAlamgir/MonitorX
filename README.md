# MonitorX – use your Android phone as a 2nd monitor

* **PC app** (Windows, C# / .NET 10, WPF): captures a screen, encodes it with hardware H.264, streams it to the phone, and gives you all the controls.
* **Phone app** (Android, Kotlin): decodes the video with the phone's hardware decoder, shows it full screen, sends touch back, and shares its camera and storage with the PC.
* **Connection:** USB (automatic) or Wi-Fi.

## What you can do

| Feature | How |
|---|---|
| USB auto monitor | Plug the phone in → the PC app sets up the tunnel, installs/opens the phone app, and the screen becomes a monitor. |
| Wi-Fi | Open MonitorX on the phone; the PC shows up in the list. Enter the 6-digit pairing code shown in the PC app. |
| Display controls (PC) | On/Off, resolution, FPS (15–120), quality/bitrate, which screen to send, encoder (Auto/Nvidia/Intel/AMD/Software), capture method, touch → mouse. |
| Phone camera (PC) | Camera ON/OFF, front/back, resolution, FPS, JPEG quality, live preview window. |
| Phone storage (PC) | Browse folders, download and upload files. |

## Folder structure

```
MonitorX/
  README.md
  Plan/                         PLAN.md (how this was planned), PROTOCOL.md (the wire format)
  scripts/                      setup-tools.ps1, build-mobile.ps1, build-pc.ps1, install-virtual-display.ps1
  PC/
    MonitorX.slnx
    src/MonitorX.Core/          no UI; everything that can be tested
      Protocol/                 frame codec, message records, video packet
      Net/                      TCP server, phone session (+ file transfer), UDP discovery beacon
      Usb/                      adb locator/client/parser, USB auto-connector
      Video/                    monitor list, ffmpeg args, encoder, H.264 parser, stream controller
      Input/                    touch → Windows mouse
      Settings/                 StreamSettings, JSON store, presets
      Engine/                   MonitorXEngine – ties it all together
    src/MonitorX.App/           WPF UI
      Views/                    MainWindow, CameraWindow, FilesWindow
      ViewModels/               Main, Settings, Files view-models
      Infrastructure/           ViewModelBase, RelayCommand
    tests/MonitorX.Core.Tests/  35 tests (protocol, parser, settings, adb parsing, networking)
  Mobile/                       Android project (Gradle)
    app/src/main/java/com/monitorx/phone/
      net/                      Link (the connection), framing, discovery
      video/                    VideoDecoder (MediaCodec), DisplayController
      camera/                   CameraX → JPEG streamer
      storage/                  file list / download / upload
      ui/                       MainActivity (connect), DisplayActivity (the monitor)
      util/                     Prefs, H.264 helpers
  tools/                        ffmpeg.exe goes here (created by setup-tools.ps1)
  dist/                         build output: MonitorX.apk, PC/
```

## First-time setup

1. **ffmpeg** (video encoder) – one time: `.\scripts\setup-tools.ps1`
2. **Phone app** – `.\scripts\build-mobile.ps1` (makes `dist\MonitorX.apk`). The PC app installs it on your phone automatically when you plug it in.
3. **Phone**: Settings → About phone → tap *Build number* 7 times → Developer options → turn on **USB debugging**.
4. **PC app** – `dotnet run --project PC\src\MonitorX.App` (or `.\scripts\build-pc.ps1` for a published copy in `dist\PC`).
5. Plug in the phone and tap **Allow** on the “Allow USB debugging?” prompt.
6. *(Optional, for a true extended screen)* `.\scripts\install-virtual-display.ps1` – see below.

## Real 2nd monitor vs. mirror

Windows only treats the phone as an *extra screen* if a **virtual display driver** is installed. MonitorX does not ship one (it is a driver and needs admin approval), so:

* **With** a virtual display installed: the new screen shows up in Windows Display settings; MonitorX picks it automatically (“Automatic”) and you can drag windows onto your phone.
* **Without** one: MonitorX sends a screen you already have (pick it under *Screen to send*), so the phone mirrors it.

## Using it

* The PC app applies setting changes automatically ~0.5 s after you stop moving a control.
* Battery tip: 1280 × 720 at 30–60 FPS and 4–8 Mbps looks sharp on most phones and is much gentler on the battery than 1080p120.
* *Capture = DesktopDuplication* is faster than *Gdi* on most PCs but its screen numbering can differ from Windows' – if it shows the wrong screen, switch back to Gdi.
* Phone camera and storage need permission on the phone: the camera asks the first time; for files tap **Allow file access** on the phone's start screen.

## Optimisations for the phone

* Hardware H.264 decode straight to the screen (no copies, no software rendering), low-latency decoder flags, frames shown the instant they decode.
* If the phone or link falls behind, old frames are dropped and decoding resumes at the next keyframe (1 per second) – the picture never lags further and further behind.
* PC encodes with the GPU (NVENC / Quick Sync / AMF) with zero-latency settings, falling back automatically to software x264.
* Screen display ON/OFF pauses all streaming; the screen refresh rate is matched to the stream FPS; screen stays awake only while connected.
* Resolution can match the phone's shape so nothing is stretched or wasted.

## Honest limits (v1)

* **Tested here:** PC side builds, 35 automated tests pass (including a fake phone talking to the real server); Android app builds into an APK. **Not tested on a real phone and a real PC display yet** – the first run on your hardware is the real test, so expect some tuning.
* About one frame (≈16 ms at 60 FPS) of extra delay comes from detecting where each H.264 picture ends.
* Android only. The phone app must stay open (it *is* the monitor). Camera streams as JPEG, not as a Windows webcam device.
* Touch is a single pointer acting as a left-click/drag; no multi-touch gestures yet.
* USB mode relies on `adb` from the Android SDK (found automatically in `%LOCALAPPDATA%\Android\Sdk\platform-tools`).
