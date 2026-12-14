---
title: Controllers
description: Use buttons on an Xbox, PlayStation or other game controller as a hotkey, and switch profiles when a controller connects.
group: Features
order: 2
---

MicMute can read Xbox, PlayStation, Nintendo Switch Pro and most other game controllers, over USB or Bluetooth. Their buttons can be a hotkey, alone or held together like <kbd>R1</kbd> + <kbd>✕</kbd>, and connecting a controller can switch to a profile.

## Turning it on

**Settings ▸ Controllers ▸ Use game controllers** is on by default. The page lists the controllers connected now: press a button and it lights up on the drawing of the controller, so you can see that MicMute reads it and which button is which.

Controllers are only read, never taken over. Games still get every button, so pick buttons your game doesn't need, or a combination you won't press by accident.

## A controller hotkey

Record it like any other hotkey: press **Record** in *Settings ▸ (profile) ▸ Hotkeys*, then hold the buttons you want. A controller hotkey has up to four buttons, held together in any order. It fires once all of them are down on the same controller and lets go as soon as one is released, so it works with every mode, push to talk included.

- **Buttons are named for your controller.** The hotkey shows <kbd>LB</kbd> + <kbd>A</kbd> on an Xbox controller, <kbd>L1</kbd> + <kbd>✕</kbd> on a PlayStation one and <kbd>L</kbd> + <kbd>B</kbd> on a Switch Pro Controller.
- **Any controller works.** Buttons are matched by where they sit, not by brand: a hotkey recorded as <kbd>RB</kbd> + <kbd>A</kbd> on an Xbox controller also fires with <kbd>R1</kbd> + <kbd>✕</kbd> on a DualSense.
- **A hotkey is either keys or buttons.** Keyboard keys and controller buttons can't be mixed in one hotkey. A microphone in *Separate mute and unmute* mode can have a keyboard hotkey for one and a controller hotkey for the other.
- **The bigger combination wins.** If one hotkey is <kbd>✕</kbd> and another is <kbd>R1</kbd> + <kbd>✕</kbd>, holding <kbd>R1</kbd> and pressing <kbd>✕</kbd> fires only the second.

Using a controller also counts as activity for [auto-mute when idle](/docs/behavior/#mute-when-youre-away), so MicMute doesn't mute you mid-game because the keyboard is quiet.

## Switching profiles when a controller connects

Each controller on the page has **When it connects, switch to**. Pick a profile and MicMute switches to it whenever that model of controller connects, then back to the default profile when it disconnects. It works alongside [linked apps](/docs/profiles/#switching-automatically): a profile stays in use while either its app is open or its controller is connected.

A linked controller stays on the page when it isn't connected, so you can change or remove the link. Pick **Don't switch profile** to remove it.

Controllers are matched by model, so any DualSense switches to the same profile, whichever one you pick up.

## Good to know

- **Steam.** With Steam Input on, Steam adds a virtual controller that copies the real one. MicMute skips it so buttons aren't counted twice.
- **Windows.** Xbox controllers and anything Windows treats as one are read through Xbox controller support; PlayStation, Switch and other controllers directly. Windows' Game Bar may also react to the Xbox button.
- **Linux.** Your desktop already lets you read the controllers you plug in, so this works with either hotkey method and needs no extra setup.
