---
title: Sounds, pop-up and indicator
nav: Sounds and indicator
description: Hear it, see it briefly, or keep an icon on screen, so you know whether you're live without looking for it.
group: Features
order: 2
---

MicMute has three ways to tell you the microphone changed. Use any of them, all three, or none. They're set per profile in **Settings ▸ (profile) ▸ Sound & display**.

## Sound effects

A short sound plays when the microphone mutes or goes live.

- **Play through.** The output device for the sounds. *System default* follows your system.
- **Volume.** For MicMute's sounds only.
- **Sounds.** Which sounds play:
  - *Match the hotkey*: push-to-talk and push-to-mute hotkeys play the push-to-talk sounds; the others play the mute and unmute sounds.
  - *Mute and unmute sounds*: every hotkey plays the mute and unmute sounds.
  - *Push-to-talk sounds*: every hotkey plays the push-to-talk sounds.

### Your own sounds

**Choose sounds…** replaces any of the four sounds with a WAV, MP3, OGG or FLAC file: *Mute*, *Unmute*, *Push-to-talk pressed* and *Push-to-talk released*. Imported sounds are shared by all profiles; each profile chooses whether to use them.

## On-screen pop-up

A small pop-up shows *Microphone Muted* or *Microphone Online* for about a second when the state changes.

- **Pop-up.** *MicMute* is a pop-up you can place anywhere on screen. On KDE Plasma, and on GNOME with the [extension](/docs/linux/#gnome-extension), you can pick *System* instead to use the desktop's built-in pop-up, which always shows in the same spot.
- **Position.** Choose **Move…**, drag the pop-up where you want it, and press **Enter** to save or **Esc** to cancel.
- **Hide over fullscreen apps.** Some games lose focus or minimize when a window appears on top. Turn this on and the pop-up stays away while a fullscreen app is in front.

Profile switches can show a pop-up too: **Settings ▸ App settings ▸ Show profile switches on screen**.

## Floating indicator

A small always-on-top icon that shows at a glance whether you're muted.

- **Show.** *Always*, *Only when muted* or *Only when live*.
- **Style.** *Dark* or *Light*.
- **Size.** In pixels; 48 by default.
- **Voice activity dot.** A green dot on the live icon lights up while your microphone picks up sound. **Minimum sound level** keeps background noise from lighting it. Not available on macOS yet.
- **Show over fullscreen games.** Keeps the indicator on top while a game fills the screen. This can cost a little performance: the desktop has to compose each frame instead of sending the game straight to the display.

### Moving and hiding it

| | Shortcut | Command |
|---|---|---|
| Show or hide | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F9</kbd> | `micmute overlay toggle` |
| Unlock to drag | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F10</kbd> | `micmute overlay unlock` |

Unlock it, drag it, then lock it again with the same shortcut. Dropping it on another display moves it there. The tray menu has both too.

Clicks go through the indicator while it's locked, so it never gets in the way of a game.

> On Linux, where the indicator can go depends on your desktop. GNOME needs the extension; most other Wayland desktops are fully supported. See [Linux setup](/docs/linux/#overlay).

### Your own icons

**Choose icons…** replaces the muted and live icons with PNG, ICO or JPEG images. Square images around 128 px look best. Like sounds, imported icons are shared by all profiles.
