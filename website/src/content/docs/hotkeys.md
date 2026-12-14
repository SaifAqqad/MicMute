---
title: Hotkeys
description: Toggle, push to talk, push to mute, Auto, or separate keys for mute and unmute, and which keys can be a hotkey.
group: Features
order: 1
---

Hotkeys live in **Settings ▸ (profile) ▸ Hotkeys**. Each microphone in a profile has its own mode and its own keys. You can try every mode on the [home page](/#features) without installing anything.

## Modes

| Mode | What the hotkey does |
|---|---|
| **Toggle** | Press once to mute, press again to unmute. |
| **Push to talk** | Muted until you hold the hotkey. |
| **Push to mute** | Live until you hold the hotkey. |
| **Auto** | A quick tap mutes or unmutes and stays that way. Holding the hotkey only lasts until you let go. |
| **Separate mute and unmute** | One hotkey mutes, another unmutes. Pressing mute twice keeps it muted. |

### Auto

Auto puts toggle and push-to-talk on one key. A press shorter than a fifth of a second is a tap; anything longer is a hold.

**When held** decides what a hold does:

- **Unmute** (the default): starts muted. Hold the hotkey to talk and it mutes again when you let go; tap it to stay live until the next tap.
- **Mute**: starts live. Hold the hotkey to mute and it goes live again when you let go; tap it to stay muted until the next tap.

### Delay after releasing

Push to talk, push to mute and Auto can wait a moment after you let go before switching back. With push to talk, that keeps the microphone live for the end of your last word. 100 ms is a good start.

## Recording a hotkey

Press **Record**, then the keys you want. **Enter** saves, **Esc** cancels. Recording stops on its own three seconds after the last key, and a hotkey has at most five keys.

What a hotkey can be:

- **A single key**, including a modifier on its own: <kbd>Right Shift</kbd>, <kbd>Right Ctrl</kbd>, <kbd>F13</kbd>, <kbd>Pause</kbd>. A modifier on its own keeps its side, so <kbd>Right Shift</kbd> doesn't fire on <kbd>Left Shift</kbd>.
- **Modifiers and a key**: <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>M</kbd>. In a combination a modifier works from either side. Two modifiers can go with at most one other key; three or four modifiers need exactly one.
- **Two plain keys**, the first held while you press the second, like <kbd>F1</kbd> + <kbd>F2</kbd>.
- **Mouse buttons**: middle click and the side buttons (*Mouse 4*, *Mouse 5*), alone or with modifiers.
- **Controller buttons**: up to four buttons held together, like <kbd>R1</kbd> + <kbd>✕</kbd> or <kbd>LB</kbd> + <kbd>Y</kbd>. See [Controllers](/docs/controllers/).

Modifiers are shown with your system's names: *Win* on Windows, *Super* on Linux, *Command* and *Option* on macOS.

> On Linux, what a hotkey can be depends on how hotkeys are read. With *Desktop shortcuts*, single modifiers and mouse buttons aren't available, and the settings tell you so when you record one. See [Linux setup](/docs/linux/#how-hotkeys-are-read).

## Hotkey options

**Work with Ctrl/Alt/Shift held.** The hotkey still triggers while you hold other modifier keys, like <kbd>Shift</kbd> to sprint in a game. Off by default.

**Block keys from other apps.** Only MicMute gets the keys, so they don't also type or do something in the focused app. On by default. Turn it off when the key should keep its normal job too. Blocking needs extra access on macOS (Accessibility) and Linux (Direct input).

## More than one microphone

**Add another microphone** at the bottom of the Hotkeys tab controls a second device in the same profile, with its own mode and hotkey. A headset could use Auto on <kbd>Right Shift</kbd> while a desk mic toggles on <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>M</kbd>.

To give one microphone a second hotkey, add it again and pick the same device: each entry keeps its own mode and hotkey, so a keyboard key can toggle the microphone while a controller button works as push-to-talk.

Pick **All microphones** as the device to mute every input at once. It takes the place of every other device in the profile. On Windows, Voicemeeter strips and buses can be controlled like microphones; see [App settings](/docs/app-settings/#integrations).

## Pausing hotkeys

**Pause hotkeys** in the tray menu stops every hotkey until you turn it back on. `micmute hotkeys pause`, `resume` and `toggle` do the same from a script.

To turn hotkeys off only while certain apps are focused, add them to **Apps that turn off hotkeys** in the profile's *Apps* tab. See [Games and anti-cheat](/docs/profiles/#games-and-anti-cheat).

If a hotkey doesn't fire, see [Troubleshooting](/docs/troubleshooting/#the-hotkey-does-nothing).
