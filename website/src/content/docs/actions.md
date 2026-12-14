---
title: Actions
description: Run a program or script, or change your RGB lighting, every time the microphone mutes or goes live.
group: Features
order: 6
---

Actions run every time a profile's microphone is muted or goes live. Add them in **Settings ▸ (profile) ▸ Actions** under **When muted** and **When live**. Each action can be turned off without deleting it.

## Run a program

Starts an app or command with arguments. Give the path to the program and, optionally, its arguments:

| Program | Arguments |
|---|---|
| `/usr/bin/notify-send` | `"Microphone ${microphone.state}"` |
| `/usr/bin/curl` | `-s -X POST http://192.168.1.20/on-air -d muted=${microphone.isMuted}` |

## Script

A few lines run by a shell. **Run with** picks the shell: PowerShell, `cmd`, `sh`, `bash`, `zsh`, `fish`, or any other program that reads a script on its standard input. The default is `cmd` on Windows and `sh` elsewhere.

```bash
# Keep the state in a file a status bar or another script can read
echo "$MICMUTE_MIC_STATE" > "$HOME/.cache/mic-state"
```

```powershell
# Light an on-air sign on your network while you're live
$live = $env:MICMUTE_MIC_ISMUTED -eq 'false'
Invoke-RestMethod -Method Post -Uri 'http://192.168.1.20/on-air' -Body @{ on = $live }
```

## Variables

In program arguments and scripts, each placeholder is replaced with its current value. Scripts also get it as an environment variable.

| Placeholder | Environment variable | Value |
|---|---|---|
| `${microphone.name}` | `MICMUTE_MIC_NAME` | The microphone's short name |
| `${microphone.fullName}` | `MICMUTE_MIC_FULLNAME` | The microphone's full device name |
| `${microphone.state}` | `MICMUTE_MIC_STATE` | `Muted` or `Online` |
| `${microphone.isMuted}` | `MICMUTE_MIC_ISMUTED` | `true` or `false` |
| `${microphone.hotkeyTriggered}` | `MICMUTE_HOTKEY_TRIGGERED` | `true` when a hotkey caused the change |

## RGB lighting

Color your keyboard, mouse or whole desk by microphone state. Pick a color for *muted* and one for *live*.

### OpenRGB

Works with the devices [OpenRGB](https://openrgb.org) supports, on every system.

1. Start OpenRGB with its **SDK server** turned on (the *SDK Server* tab, then **Start Server**).
2. Add an **OpenRGB lighting** action. MicMute lists the devices OpenRGB found.
3. Pick **All devices**, which also includes devices you connect later, or choose devices and zones.

Devices that are unplugged get their color back when they're plugged in again. If OpenRGB runs on another computer or port, set it in **Settings ▸ App settings ▸ OpenRGB address**.

### ASUS Aura Sync

**Windows** only. Colors ASUS Aura devices through Armoury Crate's Aura SDK. Without Armoury Crate, use OpenRGB instead.

### Pausing the lighting

The tray menu's **RGB lighting ▸ Pause** leaves your lighting alone until you resume it, without turning off the actions.
