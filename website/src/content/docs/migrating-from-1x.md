---
title: Coming from MicMute 1.x
nav: Coming from 1.x
description: MicMute 2 brings your 1.x settings along by itself.
group: Get started
order: 3
---

MicMute 2 replaces MicMute 1.x. The first time it starts, it finds your 1.x `config.json` and converts it. It looks:

- next to the new `MicMute.exe`
- in Scoop's `persist` folder, if you installed 1.x with Scoop
- wherever 1.x started from at login

Your old file is kept as `config.v1.backup.json`.

Setup then shows what came across. Anything that needs your attention is listed under *Needs a look*. Usually that's a hotkey to record again.

If MicMute 1.x is still running, or still starts with Windows, setup offers to close it and stop it starting. Otherwise both react to the same hotkeys. Once you're happy with MicMute 2, you can delete the 1.x files.

## Import by hand

If MicMute 2 didn't find your settings:

1. Open **Settings ▸ App settings** and click **Run setup**.
2. On the first page, click **Import settings…**.
3. Pick the `config.json` from your 1.x folder.

On macOS or Linux, copy your `config.json` into MicMute 2's [settings folder](/docs/app-settings/#where-settings-are-kept) before you start it for the first time.

## What's different

- *Hybrid* mode is now called **Auto**, and it can hold to mute as well as hold to talk.
- Settings save as you change them.
- [`micmute` commands](/docs/cli/) replace the old command-line switches. The old switches still work.
- New: [muting when you're away](/docs/behavior/), [scripts and RGB lighting](/docs/actions/), and profiles that follow your apps on macOS and Linux too.
