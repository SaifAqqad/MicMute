---
title: First steps
description: The setup assistant, the tray icon and the settings window, in five minutes.
group: Get started
order: 2
---

## The setup assistant

The first time MicMute starts, a short setup assistant walks you through the basics. Each step can be skipped, and everything in it can be changed later in the settings.

1. **Welcome.** Language and theme.
2. **Microphone.** Pick the microphone to control. *Default microphone* follows whatever your system uses. Say something and the level bar moves, so you know it's the right one.
3. **Hotkey.** Pick how the hotkey works, then press **Record** and the keys you want. *Auto* is a good start: a quick tap mutes or unmutes, and holding it talks only while you hold. Try it right there; the state below changes as you press.
4. **GNOME extension.** Only on GNOME. Optional, but it gives you GNOME's own pop-up and an indicator that stays on top.
5. **Feedback.** Sounds, an on-screen pop-up and the floating indicator. Pick any, or none.
6. **Startup.** Whether MicMute starts when you log in, and whether it starts muted.

If MicMute needs a permission for hotkeys to work everywhere, such as Input Monitoring on macOS, an *Access* step after the first one asks for it.

You can go through it again from **Settings ▸ App settings ▸ Setup assistant ▸ Run setup**.

## The tray icon

MicMute lives in the system tray (the menu bar on macOS). The icon shows whether the microphone is muted or live.

- **Click** the icon to mute or unmute (Windows and Linux).
- **Right-click** it for the menu, or click it on macOS: mute or unmute each microphone, switch profiles, pause hotkeys, hide or move the floating indicator, and open the settings.

Closing the settings window leaves MicMute running. To quit, choose **Quit MicMute** from the tray menu.

> On GNOME without an extension, there's no tray. Install the MicMute GNOME extension (it adds a panel icon) or the AppIndicator extension. See [Linux setup](/docs/linux/#gnome-extension).

## The settings window

Open it from the tray menu, by launching MicMute again, or with `micmute settings`. On the left:

- **Profiles.** Each profile has its own microphones, hotkeys, sounds, indicator, auto-mute and actions, split into the tabs *Hotkeys*, *Sound & display*, *Behavior*, *Apps* and *Actions*. Most people only need the one called *Default*. See [Profiles](/docs/profiles/).
- **App settings.** Things that apply to MicMute as a whole: startup, language, theme, integrations, updates. See [App settings](/docs/app-settings/).
- **Permissions.** What MicMute is allowed to do on this computer, and a button for whatever's missing.
- **About.** Version, updates and links.

The card at the top of the sidebar shows the current state. Click it to mute or unmute.

Changes are saved as you make them. There's no Save button.

## Where to next

- [Hotkeys](/docs/hotkeys/): every hotkey mode, and what each key combination can be.
- [Sounds, pop-up and indicator](/docs/feedback/): know when you're live without looking.
- [Profiles](/docs/profiles/): a different setup per game or call app.
- [Command line](/docs/cli/): drive MicMute from scripts, Stream Deck or a status bar.
