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

Download the **installer** (`SaifAqqad.MicMute-win-Setup.exe`) and run it. It doesn't need admin rights, and MicMute keeps itself up to date afterwards.

If you'd rather not install anything, use the **portable zip** (`micmute-<version>-win-x64.zip`) instead. It keeps its settings next to `MicMute.exe`.

MicMute isn't code-signed yet, so Windows SmartScreen may warn you about it. Click **More info**, then **Run anyway**.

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

Works on 64-bit x86, on X11 and Wayland, with PipeWire or PulseAudio.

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

## Updates

The Windows installer and the AppImage update themselves. MicMute checks for a new version when it starts, downloads it in the background, and installs it the next time it starts. To update right away, go to **Settings ▸ About**, click **Check for updates**, then **Install and restart**.

Every other download tells you when a new version is out. Get it from the [download page](/download/) or update it with your package manager.

## Uninstall

| If you installed | Remove it with |
|---|---|
| With the Windows installer | **Windows Settings ▸ Apps ▸ Installed apps ▸ MicMute ▸ Uninstall** |
| The portable zip, tar.gz or AppImage | Quit MicMute and delete its files |
| On macOS | Quit MicMute and move it to the Bin |
| With Homebrew | `brew uninstall --cask micmute` (add `--zap` to delete your settings too) |
| The .deb or .rpm | `sudo apt remove micmute` or `sudo dnf remove micmute` |

Your settings stay on your computer in case you come back. To remove them too, delete the [settings folder](/docs/app-settings/#where-settings-are-kept).
