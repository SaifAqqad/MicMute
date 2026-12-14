---
title: Profiles
description: A different microphone, hotkey and feedback for each game or call app, switched automatically when you open it.
group: Features
order: 4
---

A profile holds everything in the profile tabs: microphones and hotkeys, sounds, pop-up and indicator, auto-mute, linked apps and actions. Most people only need the one called *Default*. Make more when one setup doesn't fit everything: push to talk for a game, toggle and auto-mute for meetings.

## Managing profiles

Profiles are listed in the settings sidebar. The one marked *In use* is active right now.

- **New profile** at the bottom of the list adds one.
- On a profile's page, edit the name at the top to rename it. The buttons beside it **duplicate** or **delete** the profile, or **make it the default**: the profile used when no linked app is open.

## Switching automatically

In a profile's **Apps** tab, add the apps that should switch to it under **Apps that switch to this profile**. Opening one of them switches to the profile; closing it switches back to the default profile.

**Add app** lists the apps running now. If an app isn't running, type its process name (like `discord` or `steam`) and press **Enter**.

**Only count apps with a visible window** ignores minimized and background apps, so a launcher sitting in the tray doesn't switch the profile.

A game controller can switch profiles too: pick the profile under **When it connects, switch to** in *Settings ▸ Controllers*. See [Controllers](/docs/controllers/#switching-profiles-when-a-controller-connects).

> On GNOME on Wayland, switching by app needs the [GNOME extension](/docs/linux/#gnome-extension), which tells MicMute which window is focused.

## Switching by hand

- The tray menu's **Profile** submenu.
- `micmute profile <name>`, `micmute profile next` or `micmute profile previous` from a script or a desktop shortcut. See [Command line](/docs/cli/).

[App settings](/docs/app-settings/) can show each switch on screen, and mute on every switch with **Start muted**.

## Games and anti-cheat

Also in the **Apps** tab:

- **Apps that turn off hotkeys.** Hotkeys do nothing while one of these apps is focused. Useful for an app that already uses your hotkey.
- **Apps that close MicMute.** For games whose anti-cheat blocks hotkey tools: MicMute exits when one of these apps is focused. Start it again after you're done playing.
