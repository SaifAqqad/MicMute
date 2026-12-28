---
title: Troubleshooting
description: What to check when something doesn't work.
group: Reference
order: 3
---

Start with **Settings ▸ Permissions**. It shows what MicMute is missing, with a button to fix it.

## The hotkey does nothing

- Check that **Pause hotkeys** is off in the tray menu, and that the app you're in isn't under **Apps that turn off hotkeys** on the profile's **Apps** tab.
- **Windows:** keys pressed in an app running as administrator don't reach MicMute. Turn on **Run as administrator** in **Settings ▸ App settings**. The [Microsoft Store version](/docs/install/#windows) doesn't have this setting.
- **macOS:** after each MicMute update, macOS turns off Input Monitoring. Turn it back on in **System Settings ▸ Privacy & Security ▸ Input Monitoring**. If it's already on, remove MicMute with **−**, add it again, and restart MicMute.
- **Linux on Wayland:** check **How hotkeys are read** in **Settings ▸ App settings**. With *Desktop shortcuts*, your desktop may still be waiting for you to confirm the keys. See [Linux setup](/docs/linux/#how-hotkeys-are-read).
- Another app may be taking the key first. Try a different key.

## The hotkey also does something in my game

Turn on **Block keys from other apps** under the hotkey. If you hold <kbd>Shift</kbd> or <kbd>Ctrl</kbd> while you play, also turn on **Work with Ctrl/Alt/Shift held**.

## A controller hotkey does nothing

- Check that the controller is listed in **Settings ▸ Controllers**, and that its buttons light up when you press them.
- Hold all of the hotkey's buttons on the same controller.

## A game's anti-cheat won't start or kicks me

Add the game to **Apps that close MicMute** on the profile's **Apps** tab. MicMute quits while the game is in front. Use the game's own push to talk while you play.

## I can't see the floating indicator

- Press <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F9</kbd> to show it.
- Check **Show** on the **Sound & display** tab. *Only when muted* hides it while you're live.
- If it's behind a game, turn on **Show over fullscreen games**. On Linux, see [Floating indicator](/docs/linux/#floating-indicator).

## The floating indicator is on the wrong display

Press <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F10</kbd> to unlock it, drag it where you want it, and press the hotkey again. MicMute remembers a position for each display.

Version 2.0.3 and older couldn't tell displays of the same model apart on Windows and macOS, and on Linux lost track of a display that moved to another port. If the indicator is on the wrong one after updating, dragging it once fixes it.

## The voice activity dot doesn't light up

- Lower **Minimum sound level**.
- On Windows, a Bluetooth headset only lights it while another app is using the microphone. MicMute doesn't open it itself, because that would switch the headset to its low-quality call mode.
- It isn't available on macOS yet.

## Other apps unmute me, or change my volume

Turn on **Lock the mute state** in **Settings ▸ App settings**, or **Keep microphone volume fixed** on the profile's **Behavior** tab.

## "Microphone unavailable"

The microphone isn't connected, or its name changed. Pick it again on the profile's **Hotkeys** tab, or choose *Default microphone* to use whatever your system uses.

## Report a problem

1. Open the log: **Settings ▸ App settings ▸ View logs**.
2. If it doesn't say much, start MicMute with `--debug` and try again.
3. [Open an issue on GitHub](https://github.com/SaifAqqad/MicMute/issues/new). Include your system, your MicMute version (from **Settings ▸ About**), what you did, what happened, and the relevant part of the log.
