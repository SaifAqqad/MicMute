---
title: Troubleshooting
description: What to check when a hotkey doesn't fire, the indicator hides, or a game won't start.
group: Reference
order: 3
---

Start with **Settings ▸ Permissions**: it shows what's missing, with a button to fix it.

## The hotkey does nothing

- **Hotkeys are paused.** Check the tray menu: **Pause hotkeys** should be off. Also check the profile's **Apps that turn off hotkeys**.
- **Windows: an app runs as administrator.** Windows doesn't pass keys from administrator apps to MicMute unless it runs as administrator too. Turn on **Settings ▸ App settings ▸ Run as administrator**.
- **macOS: after an update.** MicMute isn't notarized, so macOS turns off Input Monitoring after each update. Turn it back on in **System Settings ▸ Privacy & Security ▸ Input Monitoring**. If it's already on, remove MicMute with the **−** button, add it again and restart MicMute.
- **Linux on Wayland.** Check **Settings ▸ App settings ▸ How hotkeys are read**. With *Desktop shortcuts*, single modifiers and mouse buttons can't be hotkeys, and your desktop may be waiting for you to confirm the keys. *Direct input* supports every key. See [Linux setup](/docs/linux/#how-hotkeys-are-read).
- **Another app grabs the key first.** Try a different key, or turn on **Block keys from other apps** so only MicMute gets it.

## A controller doesn't show up or its hotkey does nothing

- Check that **Settings ▸ Controllers ▸ Use game controllers** is on, and that the controller is listed there. Press a button: it should light up.
- A controller hotkey fires only when all its buttons are held on the same controller.
- Controller buttons always reach the game too; MicMute can't block them. Pick buttons the game doesn't use.

## The hotkey also does something in my game

Turn on **Block keys from other apps** for that hotkey. If you hold <kbd>Shift</kbd> or <kbd>Ctrl</kbd> while playing, also turn on **Work with Ctrl/Alt/Shift held**, or the hotkey won't fire while they're down.

## A game's anti-cheat refuses to start, or kicks me

Some anti-cheat systems block tools that read the keyboard. Add the game to **Apps that close MicMute** in the profile's **Apps** tab: MicMute exits while the game is focused. Bind your game's own push-to-talk instead, or start MicMute again after playing.

## The floating indicator is hidden or in the wrong place

- <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F9</kbd> shows or hides it, and <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F10</kbd> unlocks it to drag. Check **Show** too: *Only when muted* hides it while you're live.
- **Behind a fullscreen game:** turn on **Show over fullscreen games**. On Linux, some Wayland desktops can't keep it on top; see [Overlay](/docs/linux/#overlay).
- **On a solid square on Linux X11:** turn on your desktop's compositing (desktop effects).

## Other apps unmute my microphone

Turn on **Settings ▸ App settings ▸ Lock the mute state**. Other apps' mute buttons stop working then.

## My microphone volume keeps changing

Turn on **Keep microphone volume fixed** in the profile's **Behavior** tab.

## "Microphone unavailable"

The microphone the profile controls isn't connected, or was renamed. Pick it again in **Settings ▸ (profile) ▸ Hotkeys ▸ Microphone**, or choose *Default microphone* to follow your system's input. `micmute devices` lists what MicMute can see.

## Reporting a problem

1. Open the log: **Settings ▸ App settings ▸ View logs**, or `micmute logs`.
2. If it says little, start MicMute with `--debug` for a detailed log and try again.
3. [Open an issue on GitHub](https://github.com/SaifAqqad/MicMute/issues/new) with your system, MicMute version (**Settings ▸ About**), what you did and what happened, and the relevant part of the log.
