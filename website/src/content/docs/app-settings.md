---
title: App settings
description: Settings that apply to MicMute as a whole, whichever profile is in use.
group: Features
order: 7
---

Open **Settings ▸ App settings**.

## Startup

- **Launch at login** starts MicMute in the background when you log in.
- **Run as administrator** (Windows) lets your hotkeys work while an app that runs as administrator is in front. The Microsoft Store version doesn't have it.
- **Start muted** mutes the microphone when MicMute starts and whenever the profile changes.

## Behavior

- **Show profile switches on screen** shows the new profile's name when it changes.
- **Lock the mute state** undoes mute changes made by other apps. Their mute buttons stop working.
- **Warn about administrator apps** (Windows) tells you when an app running as administrator is in front, since your hotkeys can't reach it.
- **How hotkeys are read** (Linux): see [Linux setup](/docs/linux/#how-hotkeys-are-read).

## Appearance

- **Language**: English, Arabic, Chinese (Simplified), French, German, Italian, Japanese, Korean, Portuguese (Brazil), Russian, Spanish or Turkish. *Match system* follows your system.
- **Theme**: light, dark, or *Match system*.

## Integrations

- **Voicemeeter** (Windows) lets you pick Voicemeeter strips and buses as a profile's microphone. **Include Voicemeeter in "All microphones"** adds them to *All microphones*.
- **OpenRGB address** is where [OpenRGB actions](/docs/actions/#openrgb) connect.

## Updates and files

- **Check for updates automatically** looks for a new version when MicMute starts. The Microsoft Store version doesn't have it, because the Store updates it. See [Updates](/docs/install/#updates).
- **Settings file** opens the file MicMute keeps your settings in.
- **View logs** opens the log. It helps when something isn't working.
- **Setup assistant ▸ Run setup** goes through [setup](/docs/getting-started/#setup) again.

## Where settings are kept

| System | Folder |
|---|---|
| Windows | `%APPDATA%\MicMute`, or next to `MicMute.exe` when [portable mode](/docs/install/#portable-mode) is enabled |
| Windows, from the Microsoft Store | `%LOCALAPPDATA%\Packages\SaifAlaqqad.MicMute-MicrophoneMuteHotkey_74seyw2pab6k0\LocalState` |
| macOS | `~/Library/Application Support/MicMute` |
| Linux | `~/.config/micmute` |

Your own sounds and icons are in the same folder.
