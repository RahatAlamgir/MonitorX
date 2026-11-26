# MonitorX – Build Plan (my own working prompt)

Goal: turn an Android phone into a 2nd monitor for a Windows PC, over USB (auto) or Wi-Fi,
with full PC-side control (fps, resolution, bitrate, camera, on/off) and phone camera + storage access.

## Decisions (final)
- Phone app: **Kotlin**, native Android (MediaCodec hardware decode, CameraX). minSdk 26.
- PC app: **C# / .NET 10, WPF** (control panel) + core library.
- Video: PC captures screen -> **H.264** (hardware encoder via ffmpeg: nvenc/qsv/amf, fallback x264)
  -> phone hardware-decodes onto a SurfaceView. Encoder sits behind an interface so it can be swapped.
- USB: `adb reverse` + adb device watcher => phone app auto-launches and connects to localhost. No manual steps.
- Wi-Fi: PC broadcasts UDP beacon, phone discovers it; manual IP + 6-digit pairing code as backup.
- Real extended monitor needs a Windows virtual display driver (user installs once; script provided).
  Without it, MonitorX mirrors/captures a chosen existing monitor. App detects which mode is possible.
- Rules from user: many small files, proper folders, README, no giant files.

## Folder layout
```
MonitorX/
  README.md
  Plan/            PLAN.md, PROTOCOL.md
  PC/
    MonitorX.sln
    src/MonitorX.Core/        protocol, networking, adb, capture/encode, services, settings
    src/MonitorX.App/         WPF UI (views, viewmodels)
    tests/MonitorX.Core.Tests/ protocol + settings unit tests
  Mobile/
    (Gradle Android project) app/src/main/java/com/monitorx/{net,video,camera,storage,ui,util}
  scripts/         setup-tools.ps1 (ffmpeg), install-virtual-display.ps1, build-all.ps1
```

## Steps
1. Environment check (done): .NET 10 SDK, Android SDK 34-37, adb, Android Studio JBR. Missing: ffmpeg, gradle wrapper.
2. Write PROTOCOL.md: framed binary messages `[type:1][length:4 BE][payload]`.
   Types: Hello, Config, Video, Touch, CameraFrame, CameraControl, FileList, FileRequest, FileData, Ping, Bye.
3. PC Core: Protocol (codec + tests) -> Settings model (+JSON persistence) -> TCP server -> UDP beacon
   -> AdbWatcher + UsbAutoConnect -> ScreenCapture/Encoder (ffmpeg process, H.264 annex-B parser)
   -> CameraReceiver -> StorageClient.
4. PC App (WPF): device list/status, connect/disconnect, on/off, settings (resolution, fps, bitrate,
   codec/encoder, monitor choice, camera on/off), camera preview window, phone file browser.
5. Android app: Gradle project -> net (TCP client, discovery, framing) -> video (MediaCodec decoder, SurfaceView,
   fullscreen/immersive, keep-screen-on) -> camera (CameraX -> JPEG stream, controlled by PC) -> storage
   (list/download/upload, permission handling) -> ui (connect screen, status, settings-lite) -> touch events back to PC.
6. Optimize for phone: hardware decode, low-latency decoder flags, drop-late-frames, small keyframe interval,
   adaptive bitrate cap, wake lock, battery-friendly idle when PC stops streaming, no allocations in frame loop.
7. Scripts + README (structure, setup, how to use, limitations).
8. Verify: `dotnet build` + `dotnet test`; `gradlew assembleDebug`. Cannot test on a real phone here – say so honestly.

## Done-definition
Both projects build clean, unit tests pass, README explains setup, remaining manual steps clearly listed.
