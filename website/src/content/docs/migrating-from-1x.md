---
title: Coming from MicMute 1.x
nav: Coming from 1.x
description: MicMute 2 brings your 1.x profiles, hotkeys, sounds, linked apps and actions along on its own.
group: Get started
order: 3
---

MicMute 2 replaces MicMute 1.x and imports its settings on the first start.

## What happens on the first start

MicMute 2 looks for your 1.x `config.json` and converts it once. It checks:

- the folder next to the new `MicMute.exe`
- Scoop's `persist` folder, if you installed 1.x with Scoop
- wherever your 1.x *Start on boot* task pointed

Your original file is kept as `config.v1.backup.json`, so you can always go back. The setup assistant then opens with a summary of what came along. If anything couldn't be carried over exactly, it's listed under *Needs a look*: usually a hotkey that needs recording again.

If MicMute 1.x is still running or still starts with Windows, the assistant offers to close it and stop it starting. Both react to the same hotkeys otherwise. Its files stay where they are; once you're happy with MicMute 2, you can delete them.

## Importing by hand

If MicMute 2 didn't find your settings, open the setup assistant (**Settings ▸ App settings ▸ Setup assistant ▸ Run setup**) and choose **Import settings…** on the first page. Pick the `config.json` from your 1.x folder.

## Bringing a 1.x config to macOS or Linux

Copy your `config.json` to MicMute 2's [settings folder](/docs/app-settings/#where-settings-are-kept) before you start it for the first time. It's converted the same way.

## What's different

- **Hotkey modes have new names.** *Hybrid* is now *Auto*, and it can hold to mute as well as hold to talk.
- **Settings save as you go.** There's no Save button.
- **Command line.** [`micmute` commands](/docs/cli/) replace the old switches, which still work.
- **New things to try:** [auto-mute when you're away](/docs/behavior/), [scripts and RGB lighting](/docs/actions/) on every change, and profiles that follow the app you're using on macOS and Linux too.
