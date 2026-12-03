<h1 align="center">MicMute</h1>
<p align="center">Super simple mic control with all the tweaks you could ever want — now on Windows, macOS and Linux.</p>

> **Status: early development (2.0 alpha).** The stable Windows-only app lives at
> [SaifAqqad/AHK_MicMute](https://github.com/SaifAqqad/AHK_MicMute). MicMute 2 is a C#/.NET rewrite
> that keeps every feature and imports your existing `config.json` once.

## Features (target)
* Profiles linked to apps/games, multiple microphones, "All Microphones"
* Toggle, separate mute/unmute, push-to-talk, push-to-mute and hybrid hotkeys — including single modifiers like `RShift` and mouse buttons
* Sound feedback, on-screen display and an always-on-top overlay with voice-activity indicator
* AFK auto-mute, volume lock, force microphone state
* Program / PowerShell / shell actions, ASUS Aura Sync and OpenRGB lighting, Voicemeeter (Windows)
* Full command-line and DBus control (`micmute toggle`, `micmute ptt press`, `micmute status --watch --json`, …)

## Building
Requires the .NET 10 SDK.

```bash
dotnet build
dotnet test
```

## License
[Unlicense](LICENSE) — public domain.
