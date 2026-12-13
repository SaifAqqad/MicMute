---
title: Auto-mute and volume
nav: Auto-mute and volume
description: Mute automatically when you step away, and stop other apps from changing your microphone volume.
group: Features
order: 4
---

These are in **Settings ▸ (profile) ▸ Behavior**, so each profile can have its own.

## Mute when you're away

Turn on **Mute automatically on idle** and MicMute mutes the microphone after a while without activity. It doesn't unmute on its own when you come back.

- **Mute after.** How long without activity before muting.
- **Activity to watch.**
  - *Keyboard and mouse*: any key press or mouse movement counts.
  - *Voice*: you talking counts. **Minimum voice level** keeps background noise from counting as talking.
  - *Keyboard, mouse and voice*: either one counts.
- **Show a countdown.** The [floating indicator](/docs/feedback/#floating-indicator) counts down the last 10 seconds before it mutes, so you can move the mouse or say something to stop it.

Watching your voice uses the microphone's level, which isn't available on macOS yet.

## Keep microphone volume fixed

**Keep microphone volume fixed** stops other apps, and their automatic gain control, from changing your microphone volume. Some call apps nudge it up and down while you talk; with this on, it stays where you set it.

## Lock the mute state

Turn on **Settings ▸ App settings ▸ Lock the mute state** to undo mute and unmute changes made by other apps. Only MicMute can mute or unmute then; the mute buttons in other apps stop working.

## Start muted

**Settings ▸ App settings ▸ Start muted** mutes the microphone when MicMute starts and whenever the profile changes.
