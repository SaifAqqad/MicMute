<p align="center">
  <img src="src/MicMute.App/Assets/micmute.png" width="96" height="96" alt="" />
</p>

<h1 align="center">MicMute</h1>

<p align="center">
  Super simple mic control with all the tweaks you could ever want, on Windows, macOS and Linux.
</p>

<p align="center">
  <a href="https://github.com/SaifAqqad/MicMute/releases"><img src="https://img.shields.io/github/v/release/SaifAqqad/MicMute?label=release" alt="Latest release" /></a>
  <a href="https://github.com/SaifAqqad/MicMute/releases"><img src="https://img.shields.io/github/downloads/SaifAqqad/MicMute/total" alt="Downloads" /></a>
  <a href="https://github.com/SaifAqqad/MicMute/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/SaifAqqad/MicMute/ci.yml?branch=main&label=build" alt="Build status" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/SaifAqqad/MicMute" alt="License" /></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/settings-dark.png" />
    <img src="docs/images/settings-light.png" width="828" alt="MicMute's settings window, showing a push-to-talk hotkey set to Right Shift" />
  </picture>
</p>

> [!NOTE]
> MicMute 2 replaces [MicMute 1.x](https://github.com/SaifAqqad/AHK_MicMute) and
> [imports its settings](https://micmute.app/docs/migrating-from-1x/).

## Features

**Hotkeys**
- Toggle, push to talk, push to mute, separate mute and unmute keys, or Auto: tap to toggle, hold to talk (or to mute)
- Any key combination, including a single modifier like **Right Shift**, and mouse buttons

**Feedback**
- A sound on mute and unmute, on the output device you choose
- An on-screen pop-up, or your desktop's own
- An always-on-top indicator that lights up when you speak

**Profiles**
- Different microphones, hotkeys and feedback per profile
- Switch profiles when an app or game comes to the front
- Turn hotkeys off in the apps you pick

**Microphones**
- Mute one microphone, several or all of them (plus Voicemeeter strips and buses on Windows)
- Mute automatically when you step away
- Keep the microphone volume fixed, and stop other apps from changing the mute state

**Automation**
- Run programs and scripts when you mute or unmute
- Change your RGB lighting with OpenRGB or ASUS Aura Sync
- A [command line](https://micmute.app/docs/cli/) (and D-Bus on Linux) for shortcuts, Stream Deck, scripts and status bars

Available in English, العربية, Deutsch, Español, Français, Italiano, 日本語, 한국어, Português (Brasil),
Русский, Türkçe and 简体中文.

## Download

Get it from **[micmute.app/download](https://micmute.app/download/)** or the
[releases page](https://github.com/SaifAqqad/MicMute/releases). Windows 10/11, macOS 13+ and Linux (x64).

On Windows, you can also get it from the Microsoft Store:

<a href="https://get.microsoft.com/installer/download/9n4qrr052kgz?referrer=appbadge">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://get.microsoft.com/images/en-us%20dark.svg" />
    <img src="https://get.microsoft.com/images/en-us%20light.svg" width="200" alt="Download MicMute from the Microsoft Store" />
  </picture>
</a>

Or with Homebrew on macOS:

```bash
brew install --cask saifaqqad/tap/micmute
```

## Documentation

**[micmute.app/docs](https://micmute.app/docs/)** covers installing, every setting, the command line and
Linux setup.

## Help and feedback

Found a bug or have an idea? [Open an issue](https://github.com/SaifAqqad/MicMute/issues).
[CONTRIBUTING.md](CONTRIBUTING.md) says what to include, and how to translate or work on the code.

## License

[Unlicense](LICENSE): public domain. Icons from [Material Design Icons](https://github.com/Templarian/MaterialDesign) (Apache 2.0).
