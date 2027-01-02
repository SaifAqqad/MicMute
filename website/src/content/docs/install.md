---
title: Install MicMute
nav: Install
description: Download MicMute for Windows, macOS or Linux.
group: Get started
order: 1
---

Every release is on the [download page](/download/) and on [GitHub](https://github.com/SaifAqqad/MicMute/releases).

## Windows

Needs Windows 10 or 11 (64-bit).

The easiest way is the [Microsoft Store](https://apps.microsoft.com/detail/9n4qrr052kgz). The Store signs MicMute and keeps it up to date.

Or download the **installer** (`SaifAqqad.MicMute-win-Setup.exe`) and run it. It doesn't need admin rights, and MicMute keeps itself up to date afterwards.

You can also run MicMute directly from the **portable zip** (`micmute-<version>-win-x64.zip`). Extract it to a folder you can write to. To keep settings alongside the app, turn on [portable mode](#portable-mode).

The installer and the portable zip aren't code-signed, so Windows SmartScreen may warn you about them. Click **More info**, then **Run anyway**. The Microsoft Store version doesn't have this warning.

The Microsoft Store version can't run as administrator, so its hotkeys don't work while an app that runs as administrator is in front. If you need that, use the installer or the portable zip.

To move from the installer to the Microsoft Store version, [uninstall](#uninstall) MicMute first, then install it from the Store. It starts with a copy of your settings. Turn **Launch at login** on again in **Settings ▸ App settings**.

### winget

```powershell
winget install SaifAqqad.MicMute
```

This runs the same installer, so MicMute keeps itself up to date afterwards.

### Portable mode

1. Quit MicMute if it's running.
2. In the extracted folder, create an empty file named `portable` with no extension next to `MicMute.exe`. In PowerShell, open that folder and run `New-Item -ItemType File -Path .\portable`.
3. Start `MicMute.exe`. It saves `config.json` and any custom sounds and icons in that folder.

To bring existing Windows settings with you, copy `config.json` from `%APPDATA%\MicMute` before starting the portable copy. A `config.json` next to `MicMute.exe` also enables portable mode. Copy the `sounds` and `icons` folders too if you use custom files.

## macOS

Needs macOS 13 or later. The same app runs on Apple silicon and Intel Macs.

1. Download `micmute-<version>-osx-universal.zip` and open it.
2. Drag **MicMute** into your Applications folder.
3. Open it. macOS blocks it the first time because it isn't notarized. Go to **System Settings ▸ Privacy & Security**, scroll down and click **Open Anyway**.
4. When MicMute asks, allow **Input Monitoring** so it can see your hotkey. Also allow **Accessibility** if you want MicMute to block the hotkey from other apps.

macOS turns Input Monitoring off after every MicMute update. See [the hotkey does nothing](/docs/troubleshooting/#the-hotkey-does-nothing) to turn it back on.

### Homebrew

```bash
brew install --cask saifaqqad/tap/micmute
```

This also installs the `micmute` command. You still need to click **Open Anyway** the first time (step 3 above), or run `xattr -dr com.apple.quarantine /Applications/MicMute.app` once. Update with `brew upgrade`.

## Linux

Works on 64-bit x86, on X11 and Wayland, with PipeWire or PulseAudio. Needs glibc 2.38 or later: Ubuntu 24.04, Debian 13, RHEL 10 or anything newer.

| Download | Best for |
|---|---|
| AppImage (`SaifAqqad.MicMute.AppImage`) | Any distribution. Keeps itself up to date. |
| .deb (`micmute_<version>_amd64.deb`) | Debian, Ubuntu, Linux Mint, Pop!_OS |
| .rpm (`micmute-<version>-1.x86_64.rpm`) | Fedora, openSUSE, RHEL |
| tar.gz (`micmute-<version>-linux-x64.tar.gz`) | Placing the files yourself |

To run the AppImage:

```bash
chmod +x SaifAqqad.MicMute.AppImage
./SaifAqqad.MicMute.AppImage
```

To add it to your app menu, open it with [Gear Lever](https://flathub.org/apps/it.mijorus.gearlever). Gear Lever and [AppImageUpdate](https://github.com/AppImageCommunity/AppImageUpdate) can also update it.

To install a package:

```bash
sudo apt install ./micmute_*_amd64.deb      # Debian, Ubuntu
sudo dnf install ./micmute-*.x86_64.rpm     # Fedora
```

The packages add the `micmute` command, an app menu entry and the GNOME extension.

On Wayland, read [Linux setup](/docs/linux/) next.

### Install script

You can also install the latest version with one command:

```bash
curl -fsSL https://micmute.app/install.sh | sh
```

[The script](/install.sh) installs the .deb on Debian and Ubuntu, and the .rpm on Fedora, RHEL and openSUSE, so it asks for your password. Everywhere else, it puts the AppImage in `~/.local/bin` and adds MicMute to your app menu. To get the AppImage on any distribution:

```bash
curl -fsSL https://micmute.app/install.sh | sh -s -- --appimage
```

## Updates

The Windows installer (also when installed with winget) and the AppImage update themselves. MicMute checks for a new version when it starts, downloads it in the background, and installs it the next time it starts. To update right away, go to **Settings ▸ About**, click **Check for updates**, then **Install and restart**.

The Microsoft Store updates its version. To update right away, open the Store's **Downloads** page and check for updates.

Every other download tells you when a new version is out. Get it from the [download page](/download/) or update it with your package manager. If you used the Linux install script, run it again.

## Uninstall

| If you installed | Remove it with |
|---|---|
| From the Microsoft Store, or with the Windows installer | **Windows Settings ▸ Apps ▸ Installed apps ▸ MicMute ▸ Uninstall** |
| With winget | `winget uninstall SaifAqqad.MicMute`, or **Installed apps** as above |
| The portable zip, tar.gz or AppImage | Quit MicMute and delete its files |
| On macOS | Quit MicMute and move it to the Bin |
| With Homebrew | `brew uninstall --cask micmute` (add `--zap` to delete your settings too) |
| The .deb or .rpm | `sudo apt remove micmute`, `sudo dnf remove micmute` or `sudo zypper remove micmute` |
| The AppImage, with the Linux install script | Quit MicMute, then delete `~/.local/bin/micmute` and `~/.local/share/applications/io.github.SaifAqqad.MicMute.desktop` |

Uninstalling the Microsoft Store version also deletes its settings. With every other download, your settings stay on your computer in case you come back. To remove them too, delete the [settings folder](/docs/app-settings/#where-settings-are-kept).
