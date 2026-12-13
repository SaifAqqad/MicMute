---
title: Install MicMute
nav: Install
description: Download MicMute for Windows, macOS or Linux, and keep it up to date.
group: Get started
order: 1
---

MicMute is free and needs no account. Every release is on the [download page](/download/) and on [GitHub](https://github.com/SaifAqqad/MicMute/releases). Pick the file for your system below.

## Windows

Windows 10 and 11, 64-bit.

| File | Use it when |
|---|---|
| **Installer** (`SaifAqqad.MicMute-win-Setup.exe`) | Recommended. Updates automatically. |
| **Portable zip** (`micmute-<version>-win-x64.zip`) | You'd rather keep it in a folder of your choice. Settings are kept next to `MicMute.exe`. |

The installer needs no administrator rights and starts MicMute when it finishes. MicMute isn't code-signed yet, so Windows SmartScreen may say it doesn't recognize the app: choose **More info ▸ Run anyway**.

The command-line tool, `micmute-cli.exe`, sits next to `MicMute.exe`. See [Command line](/docs/cli/).

> Coming from MicMute 1.x? Your settings are imported on the first start. See [Coming from MicMute 1.x](/docs/migrating-from-1x/).

## macOS

macOS 13 Ventura or later, on Apple silicon or Intel (one universal app).

1. Download `micmute-<version>-osx-universal.zip` and open it.
2. Move **MicMute** to your Applications folder.
3. Open it. macOS refuses the first time because MicMute isn't notarized. Go to **System Settings ▸ Privacy & Security**, scroll down and choose **Open Anyway**.
4. Allow **Input Monitoring** when MicMute asks, so it can see your hotkey. Allow **Accessibility** too if you want hotkeys that block the key from other apps.

macOS asks for these permissions again after every update. If a hotkey stops working after updating, open **Settings ▸ Permissions** in MicMute: it says what's missing. If the switch is already on in System Settings, remove MicMute from the list with the **−** button and add it again.

The command-line tool is the app itself: `/Applications/MicMute.app/Contents/MacOS/MicMute`.

## Linux

64-bit x86. Works on X11 and Wayland, with PipeWire or PulseAudio.

| File | Use it when |
|---|---|
| **AppImage** (`SaifAqqad.MicMute.AppImage`) | Any distribution. Updates automatically. |
| **.deb** (`micmute_<version>_amd64.deb`) | Debian, Ubuntu, Linux Mint, Pop!_OS |
| **.rpm** (`micmute-<version>-1.x86_64.rpm`) | Fedora, openSUSE, RHEL and friends |
| **tar.gz** (`micmute-<version>-linux-x64.tar.gz`) | You want to place the files yourself. |

For the AppImage, make it executable and run it:

```bash
chmod +x SaifAqqad.MicMute.AppImage
./SaifAqqad.MicMute.AppImage
```

To give the AppImage an app menu entry and icon, open it with [Gear Lever](https://flathub.org/apps/it.mijorus.gearlever). MicMute still updates itself, so you don't need to set up updates in Gear Lever.

For a package, install it with your package manager:

```bash
sudo apt install ./micmute_*_amd64.deb      # Debian, Ubuntu
sudo dnf install ./micmute-*.x86_64.rpm     # Fedora
```

The packages put the `micmute` command on your path, add MicMute to your app menu, and bring the GNOME extension and the input-access rule with them. The rule stays off until you turn it on in **Settings ▸ Permissions**.

On Wayland, a few things depend on your desktop: how hotkeys are read, where the overlay can go, and whether GNOME needs the extension. [Linux setup](/docs/linux/) covers them.

## Updates

The Windows installer and the AppImage update automatically: MicMute checks for a new version each time it starts, downloads it in the background and installs it the next time it starts. To update right away, open **Settings ▸ About ▸ Check for updates**, then **Install and restart**.

The portable zip, the tar.gz, the macOS app and the Linux packages tell you when a new version is out. Download it from the [download page](/download/), or update with your package manager.

Scoop, winget, Homebrew and AUR packages follow with the stable 2.0 release.

To stop the automatic check, turn off **Settings ▸ App settings ▸ Check for updates automatically**.

## Uninstall

| Installed with | Remove it with |
|---|---|
| Windows installer | **Settings ▸ Apps ▸ Installed apps ▸ MicMute ▸ Uninstall** |
| Portable zip, tar.gz, AppImage | Quit MicMute and delete its files |
| macOS app | Quit MicMute and move it to the Bin |
| .deb / .rpm | `sudo apt remove micmute` or `sudo dnf remove micmute` |

Your settings stay behind in case you come back. [Where settings are kept](/docs/app-settings/#where-settings-are-kept) lists the folder to delete for a clean slate.
