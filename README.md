<p align="center">
  <img src="src/MicMute.App/Assets/micmute.png" width="96" height="96" alt="" />
</p>

<h1 align="center">MicMute</h1>

<p align="center">
  Mute your microphone from anywhere with a hotkey, push-to-talk or a command,<br />
  and always know whether you're live. For Windows, macOS and Linux.
</p>

<p align="center">
  <a href="https://github.com/SaifAqqad/MicMute/releases"><img src="https://img.shields.io/github/v/release/SaifAqqad/MicMute?include_prereleases&label=release" alt="Latest release" /></a>
  <a href="https://github.com/SaifAqqad/MicMute/releases"><img src="https://img.shields.io/github/downloads/SaifAqqad/MicMute/total" alt="Downloads" /></a>
  <a href="https://github.com/SaifAqqad/MicMute/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/SaifAqqad/MicMute/ci.yml?branch=main&label=build" alt="Build status" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/SaifAqqad/MicMute" alt="License" /></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/settings-dark.png" />
    <img src="docs/images/settings-light.png" width="760" alt="MicMute's settings window, showing a push-to-talk hotkey set to Right Shift" />
  </picture>
</p>

> [!NOTE]
> MicMute 2 is in alpha: expect rough edges. It replaces [MicMute 1.x](https://github.com/SaifAqqad/AHK_MicMute)
> for Windows, and your 1.x settings carry over ([details](docs/migrating-from-1.x.md)).

## Features

**Hotkeys that work your way**
- Toggle, separate mute and unmute keys, push-to-talk, push-to-mute, or tap to toggle and hold to talk
- Any key combination, including a single modifier like **Right Shift**, left/right-specific modifiers and mouse buttons

**Always know if you're live**
- A sound on mute and unmute, played on the output device you choose
- An on-screen pop-up, or your desktop's own
- An always-on-top overlay that lights up when you speak

**Profiles**
- Different microphones, hotkeys and feedback for different situations
- Switch profiles automatically when an app or game is in front
- Turn hotkeys off in the apps you pick

**Stay in control**
- Mute one microphone, several or all of them (plus Voicemeeter strips and buses on Windows)
- Mute automatically when you step away from the keyboard
- Keep the microphone volume fixed, and stop other apps from changing the mute state

**Automate it**
- Run programs and scripts when you mute or unmute
- Change your RGB lighting with OpenRGB or ASUS Aura Sync
- Control everything from the [command line](docs/cli.md) (and D-Bus on Linux): desktop shortcuts, Stream Deck, scripts, status bars

Available in English, العربية, Deutsch, Español, Français, Italiano, 日本語, 한국어, Português (Brasil),
Русский, Türkçe and 简体中文.

## Download

**[Get the latest release](https://github.com/SaifAqqad/MicMute/releases)**, then pick the file for your system:

| System | File | Updates |
|---|---|---|
| **Windows** | `SaifAqqad.MicMute-win-Setup.exe` (installer) | Automatic |
| | `micmute-<version>-win-x64.zip` (portable) | Tells you when there's a new version |
| **macOS 13+** | `micmute-<version>-osx-universal.zip` (Intel and Apple silicon) | Tells you when there's a new version |
| **Linux** (x64) | `SaifAqqad.MicMute.AppImage` | Automatic |
| | `.deb`, `.rpm` or `.tar.gz` | Tells you when there's a new version |

**macOS:** MicMute isn't notarized yet. The first time, open it from
**System Settings ▸ Privacy & Security ▸ Open Anyway**.

Scoop, winget, Homebrew and AUR packages will follow with the first stable release.

## Getting started

1. Start MicMute. It lives in the system tray (the menu bar on macOS).
2. Open **Settings…** from the tray icon, pick your microphone, press **Record** and press the keys you want.
3. That's it. Press your hotkey and MicMute tells you with a sound, a pop-up and the overlay.

Set up more in each profile's tabs: **Sound & display** for feedback, **Behavior** for away-from-keyboard
muting, **Apps** for switching profiles automatically, and **Actions** for scripts and lighting.

**macOS:** allow MicMute in **System Settings ▸ Privacy & Security ▸ Input Monitoring** so hotkeys work.<br />
**Linux:** on Wayland, choose how MicMute reads hotkeys, and on GNOME add the optional extension.
See [Linux setup](docs/linux.md).

## Documentation

- [Command line and D-Bus](docs/cli.md): every command, microphone selectors and exit codes
- [Linux setup](docs/linux.md): hotkey methods, the GNOME extension, desktop keybindings, status bars
- [Coming from MicMute 1.x](docs/migrating-from-1.x.md): what carries over and where settings are kept

## Help and feedback

Found a bug or have an idea? [Open an issue](https://github.com/SaifAqqad/MicMute/issues). Logs help a lot:
**Settings ▸ App settings ▸ View logs**.

Want to fix a translation, add a language or work on the code? See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[Unlicense](LICENSE): public domain. Icons from [Material Design Icons](https://github.com/Templarian/MaterialDesign) (Apache 2.0).
