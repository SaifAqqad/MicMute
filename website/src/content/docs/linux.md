---
title: Linux setup
description: Hotkeys on Wayland, where the floating indicator can go, the GNOME extension, desktop keybindings and status bars.
group: Reference
order: 2
---

MicMute works on X11 and Wayland, with PipeWire or PulseAudio. Most of it needs no setup; this page covers the parts where your desktop has a say.

## How hotkeys are read

Wayland doesn't let apps watch the keyboard, so MicMute offers a few ways to get hotkeys. Pick one in **Settings ▸ App settings ▸ How hotkeys are read**:

| Method | What you get |
|---|---|
| **Automatic** (default) | X11 on X11 sessions; otherwise Direct input if it's allowed, else Desktop shortcuts. |
| **Direct input** | Every hotkey works, including single modifiers like <kbd>Right Shift</kbd>, left- or right-only modifiers and mouse buttons. Needs one-time access to input devices. |
| **Desktop shortcuts** | No extra permissions. Your desktop (KDE Plasma, GNOME 48+, Hyprland, …) asks you to confirm the keys. Single modifiers can't be hotkeys. |
| **X11** | X11 sessions only, no permissions. The keys also reach other apps. |
| **Off** | MicMute listens for no keys. Bind `micmute` commands in your desktop's keyboard settings instead ([below](#bind-micmute-to-a-key-in-your-desktop)). |

### Direct input access

**Settings ▸ Permissions ▸ Grant access** installs a udev rule that lets the person logged in at the computer read keyboards and mice. It asks for your password once. Like on X11, any app you run could then read keystrokes.

If MicMute says the rule is installed but access isn't active yet, log out and back in.

## Overlay

How the always-on-top [floating indicator](/docs/feedback/#floating-indicator) is drawn depends on the session:

| Session | Overlay |
|---|---|
| **X11** | A window kept above the others. It needs a compositor to be see-through. |
| **Wayland: KDE Plasma, niri, Hyprland, Sway, COSMIC, labwc, Wayfire, …** | A layer-shell surface: it stays on top and lets clicks through, on the display it was dragged to. With **Show over fullscreen games** off, it goes below fullscreen windows instead. |
| **Wayland: GNOME** | Drawn by the [GNOME extension](#gnome-extension). |
| **Other Wayland compositors** | An X11 window through XWayland. It can end up behind fullscreen games or on the wrong screen; the settings say so. |

To move it, unlock it with <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F10</kbd> (or `micmute overlay unlock`), drag it, and lock it again. Dropping it on another display moves it there.

## GNOME extension

GNOME on Wayland doesn't let apps draw always-on-top windows, show the system pop-up or see which window is focused. The optional MicMute GNOME Shell extension fills those gaps:

- Mute and unmute feedback in GNOME's own pop-up
- A panel icon, in place of the tray GNOME doesn't have
- The floating indicator stays on top, including over fullscreen games
- Profiles can switch with the focused app

Install it from **Settings ▸ Permissions**, which offers two ways:

- **Install** gets it from GNOME Extensions. It starts right away and GNOME keeps it updated.
- **Install directly** uses the copy that comes with MicMute, so it always matches your version and needs nothing from extensions.gnome.org. GNOME only picks up new extensions at login, so it starts after you log out and back in. MicMute updates this copy when MicMute itself updates, and each update also takes effect at the next login.

You can also download `micmute@saifaqqad.github.io.shell-extension.zip` from the [download page](/download/#os-gnome) and install it yourself, then log out and back in:

```bash
gnome-extensions install micmute@saifaqqad.github.io.shell-extension.zip
```

## Bind MicMute to a key in your desktop

With hotkeys set to **Off**, or to add extra keys, bind [`micmute` commands](/docs/cli/) in your desktop's own shortcut settings:

- **GNOME:** Settings ▸ Keyboard ▸ Keyboard Shortcuts ▸ Custom Shortcuts → `micmute toggle`
- **KDE Plasma:** System Settings ▸ Shortcuts ▸ Add New ▸ Command or Script → `micmute toggle`
- **Cinnamon:** Keyboard ▸ Shortcuts ▸ Custom Shortcuts → `micmute toggle`
- **Hyprland**, hold to talk:

  ```ini
  bind  = , F13, exec, micmute ptt press
  bindr = , F13, exec, micmute ptt release
  ```

- **Sway / i3**, hold to talk:

  ```ini
  bindsym F13 exec micmute ptt press
  bindsym --release F13 exec micmute ptt release
  ```

## Status bars

`micmute status --watch` prints a line every time the state changes. For Waybar, add a `custom/mic` module:

```json
"custom/mic": {
  "exec": "micmute status --watch",
  "on-click": "micmute toggle"
}
```

Other tools can watch the `StateChanged` D-Bus signal instead; see [D-Bus](/docs/cli/#d-bus-linux).
