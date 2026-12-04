<h1 align="center">
  <img src="src/MicMute.App/Assets/micmute.png" width="32" height="32" />
  MicMute
</h1>
<p align="center">Super simple mic control with all the tweaks you could ever want — on Windows, macOS and Linux.</p>

> **Status: 2.0 alpha.** MicMute 2 is a C#/.NET rewrite of [AHK_MicMute](https://github.com/SaifAqqad/AHK_MicMute)
> that keeps every feature, runs on all three desktops, and imports your existing `config.json` once.

## Features
* Profiles that switch automatically with your apps and games, or exit/pause for anti-cheat games
* Control one, several or all microphones (and Voicemeeter strips/buses on Windows)
* Toggle, separate mute/unmute, push-to-talk, push-to-mute and hybrid hotkeys — including single modifiers like **Right Shift**, left/right-specific modifiers and mouse buttons
* Sound feedback on any output device, an on-screen display (or your desktop's own OSD), and an always-on-top overlay with a voice-activity indicator
* Away-from-keyboard auto-mute, a fixed microphone volume and a locked mute state
* Actions on mute/unmute: programs, shell or PowerShell scripts, RGB lighting through OpenRGB, ASUS Aura Sync
* Full command-line and D-Bus control for desktop keybindings, Stream Deck, scripts and status bars

## Install
| Platform | How |
|---|---|
| Windows | `SaifAqqad.MicMute-win-Setup.exe` from [Releases](https://github.com/SaifAqqad/MicMute/releases) (updates itself) · `scoop install micmute` (Extras) · `winget install SaifAqqad.MicMute` · or the portable zip |
| macOS 13+ | `brew install saifaqqad/tap/micmute` · or the zip from Releases. MicMute isn't notarized: open it once via **System Settings ▸ Privacy & Security ▸ Open Anyway**. |
| Linux | `SaifAqqad.MicMute.AppImage` from Releases (updates itself) · `.deb` / `.rpm` / `tar.gz` from Releases · `micmute-bin` on the AUR |

With *Check for updates* on, the Windows setup and AppImage installs download new versions in the background and install them the next time
MicMute starts (or right away from Settings ▸ About). Package-manager installs are updated by the package manager;
MicMute only tells you a new version is out.

### Coming from MicMute 1.x
Start MicMute 2 and it finds your old `config.json` (next to the exe, in Scoop's persist folder, or wherever your
1.x start-on-boot task pointed) and converts it once. The original is kept as `config.v1.backup.json`, and a
summary of anything that changed is shown in the settings window. You can also import a 1.x config on macOS or
Linux: put it at the new config location before the first start.

Config locations: `%APPDATA%\MicMute` (or next to `MicMute.exe` in portable/Scoop installs) ·
`~/Library/Application Support/MicMute` · `~/.config/micmute`.

## Linux: choosing how hotkeys work
Wayland doesn't let apps watch the keyboard globally, so MicMute offers a choice in **Settings ▸ General ▸ Hotkey method**:

| Method | What you get |
|---|---|
| **Direct input** | Every hotkey works, including single modifiers (Right Shift), left/right modifiers and mouse buttons. Needs one-time access to input devices (Settings ▸ Permissions ▸ *Grant access* installs a `uaccess` udev rule). |
| **Desktop shortcuts** | No extra permissions. Your desktop (KDE, GNOME 48+, Hyprland…) confirms the keys. No single-modifier hotkeys. |
| **X11** | X11 sessions only, no permissions; keys can't be blocked. |
| **Commands only** | Bind `micmute` commands in your desktop's keyboard settings (below). |

On GNOME, the optional [MicMute GNOME Shell extension](gnome-extension/) adds GNOME's own OSD, an overlay above
fullscreen apps, and linked-app detection.

## Command line
```bash
micmute toggle | mute | unmute [--mic <selector>]... [--quiet]
micmute ptt press | release [--mic <selector>] [--mode ptt|ptm] [--no-delay] [--timeout <ms>]
micmute profile <name> | next | previous | default | list [--json]
micmute status [--json] [--watch]        # exit code: 0 unmuted, 1 muted, 2 unavailable, 3 not running
micmute devices [--json]
micmute overlay show|hide|toggle|lock|unlock
micmute osd "Hello" [--state muted|unmuted|info]
micmute hotkeys pause|resume|toggle
micmute settings [--page general|permissions|about] | config path|open | logs [--follow] | reload | quit
```
Selectors: `default`, `all`, `1`, `2`, … (the profile's microphones), an exact device name or ID,
`vm:strip:0` / `vm:bus:1` (Voicemeeter), `name~<text>`. MicMute 1.x options (`/profile=`, `/debug`, `/logFile=`) still work.
On Windows the `micmute` command is `micmute-cli.exe`.

On Linux the same commands are on D-Bus (`io.github.SaifAqqad.MicMute`), with a `State` property and a `StateChanged` signal:
```bash
busctl --user call io.github.SaifAqqad.MicMute /io/github/SaifAqqad/MicMute io.github.SaifAqqad.MicMute Execute as 1 toggle
```

### Bind MicMute in your desktop's keyboard settings
* **GNOME:** Settings ▸ Keyboard ▸ Keyboard Shortcuts ▸ Custom Shortcuts → command `micmute toggle`
* **KDE Plasma:** System Settings ▸ Shortcuts ▸ Add New ▸ Command or Script → `micmute toggle`
* **Cinnamon:** Keyboard ▸ Shortcuts ▸ Custom Shortcuts → `micmute toggle`
* **Hyprland** (true hold-to-talk):
  ```
  bind  = , F13, exec, micmute ptt press
  bindr = , F13, exec, micmute ptt release
  ```
* **Sway/i3:** `bindsym F13 exec micmute ptt press` and `bindsym --release F13 exec micmute ptt release`
* **Waybar:** a `custom/mic` module with `"exec": "micmute status --watch"`.

## Building
Requires the .NET 10 SDK.
```bash
dotnet build MicMute.slnx
dotnet test --solution MicMute.slnx
dotnet run --project src/MicMute.App
dotnet run --project tools/MicMute.Preview -- preview/   # render the UI to PNGs
```

## License
[Unlicense](LICENSE) — public domain. Icons: [Material Design Icons](https://github.com/Templarian/MaterialDesign) (Apache 2.0).
