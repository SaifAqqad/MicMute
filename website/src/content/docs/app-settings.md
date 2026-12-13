---
title: App settings
description: Startup, language, theme, integrations and updates, which apply to MicMute as a whole.
group: Features
order: 6
---

**Settings ▸ App settings** holds what applies to MicMute as a whole, whichever profile is in use.

## Startup

- **Launch at login.** Starts MicMute in the background when you log in. On macOS this needs macOS 13 or later.
- **Run as administrator.** **Windows** only. Lets hotkeys work while an app running as administrator is focused.
- **Start muted.** Mutes the microphone when MicMute starts and whenever the profile changes.

## Behavior

- **Show profile switches on screen.** Briefly shows the new profile's name when the profile changes.
- **Lock the mute state.** Undoes mute and unmute changes made by other apps. Their own mute buttons stop working.
- **Warn about administrator apps.** **Windows** only. A notice when an app running as administrator is in front, since hotkeys don't reach it unless MicMute runs as administrator too.
- **How hotkeys are read.** **Linux** only. See [Linux setup](/docs/linux/#how-hotkeys-are-read).

## Appearance

- **Language.** For MicMute's windows, menus and pop-ups. *Match system* follows your system's language. MicMute speaks English, Arabic, Chinese (Simplified), French, German, Italian, Japanese, Korean, Portuguese (Brazil), Russian, Spanish and Turkish.
- **Theme.** Light, dark or *Match system*, for the settings window and MicMute's pop-ups.

## Integrations

- **Voicemeeter.** **Windows** only. Control Voicemeeter strips and buses like microphones: pick one as a profile's device, or with `--mic vm:strip:0` on the command line. **Include Voicemeeter in "All microphones"** adds them to *All microphones*.
- **OpenRGB address.** Where [OpenRGB lighting actions](/docs/actions/#openrgb) connect. Also used for Aura Sync when the ASUS SDK isn't installed.

## Updates and files

- **Check for updates automatically.** Looks for a new version each time MicMute starts. See [Updates](/docs/install/#updates).
- **Settings file.** Opens the file MicMute keeps its settings in.
- **View logs.** Opens the log, which helps when something doesn't work. `micmute logs --follow` shows it live in a terminal.
- **Setup assistant.** Goes through the basics again: microphone, hotkey, feedback and startup.

## Where settings are kept

| System | Folder |
|---|---|
| Windows | `%APPDATA%\MicMute`, or next to `MicMute.exe` for the portable zip |
| macOS | `~/Library/Application Support/MicMute` |
| Linux | `~/.config/micmute` |

`micmute config path` prints the exact file. Custom sounds and icons are kept in the same folder.

## Permissions

**Settings ▸ Permissions** lists what MicMute is allowed to do on this computer, with a button for whatever's missing:

- **Windows:** whether hotkeys work in administrator apps.
- **macOS:** Input Monitoring for hotkeys, Accessibility for hotkeys that block the key.
- **Linux:** direct input access, the tray icon, the overlay and the GNOME extension.
- **Everywhere:** whether OpenRGB is reachable, and Voicemeeter or Aura Sync on Windows.
