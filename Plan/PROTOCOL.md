# MonitorX wire protocol (v1)

One TCP connection, PC = server (port **27183**), phone = client.
USB: PC runs `adb reverse tcp:27183 tcp:27183`, phone connects to `127.0.0.1:27183`.
Wi-Fi: PC broadcasts UDP beacon on port **27184** every 2 s: `MONITORX1|<pcName>|<tcpPort>`.

## Frame
```
[type: 1 byte][length: 4 bytes, big-endian][payload: length bytes]     length <= 32 MiB
```
JSON payloads are UTF-8, camelCase keys.

## Message types
| # | Name | Dir | Payload |
|---|------|-----|---------|
| 1 | Hello | phone→PC | JSON `{device,model,screenWidth,screenHeight,density,appVersion,pin}` (first frame, within 5 s) |
| 2 | HelloAck | PC→phone | JSON `{ok,pcName,error}` |
| 3 | Config | PC→phone | JSON `{width,height,fps,bitrateKbps,streamOn}` |
| 4 | Video | PC→phone | `[flags:1][ptsUs:8 BE][H.264 Annex-B access unit]` flags: 1=keyframe, 2=has SPS/PPS |
| 5 | Touch | phone→PC | JSON `{action:"down"|"move"|"up",x,y}` x,y normalized 0..1 of the video frame |
| 6 | CameraFrame | phone→PC | `[rotation:1][JPEG bytes]` rotation = clockwise quarter turns (0..3) the PC must apply to show the image upright |
| 7 | CameraControl | PC→phone | JSON `{on,facing:"back"|"front",width,height,fps,quality}` |
| 8 | FileListReq | PC→phone | JSON `{path}` ("" = storage root) |
| 9 | FileListResp | phone→PC | JSON `{path,entries:[{name,isDir,size,modified}],error}` |
| 10 | FileGet | PC→phone | JSON `{path}` |
| 11 | FileData | phone→PC | `[flags:1][bytes]` flags: 1=last chunk, 2=error (bytes = UTF-8 message) |
| 12 | FilePutStart | PC→phone | JSON `{path,size}` |
| 13 | FilePutChunk | PC→phone | raw bytes |
| 14 | FilePutEnd | PC→phone | empty |
| 15 | FilePutResult | phone→PC | JSON `{ok,error}` |
| 16/17 | Ping/Pong | both | empty |
| 18 | Bye | both | empty |
| 19 | Stats | phone→PC | JSON `{fps,decodeMs,battery,dropped}` every 2 s |

## Security
Connections from loopback (USB) are trusted. Any other address must send the 6-digit pairing PIN shown on the PC in `Hello.pin`.
