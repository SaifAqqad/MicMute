# Linux setup

MicMute works on X11 and Wayland, with PulseAudio or PipeWire. Most of it needs no setup; this page
covers the parts where your desktop has a say.

## How hotkeys are read

Wayland doesn't let apps watch the keyboard, so MicMute offers a few ways to get hotkeys. Pick one in
**Settings ▸ App settings ▸ How hotkeys are read**:

| Method | What you get |
|---|---|
| **Automatic** (default) | X11 on X11 sessions; otherwise Direct input if it's allowed, else Desktop shortcuts. |
| **Direct input** | Every hotkey works, including single modifiers like Right Shift, left/right-specific modifiers and mouse buttons. Needs one-time access to input devices: **Settings ▸ Permissions ▸ Grant access** installs a udev rule that gives that access to the person logged in at the computer. |
| **Desktop shortcuts** | No extra permissions. Your desktop (KDE Plasma, GNOME 48+, Hyprland, …) asks you to confirm the keys. Single modifiers can't be hotkeys. |
| **X11** | X11 sessions only, no permissions. The keys also reach other apps. |
| **Off** | MicMute listens for no keys. Bind `micmute` commands in your desktop's keyboard settings instead (below). |

## Overlay

How the always-on-top overlay is drawn depends on the session:

| Session | Overlay |
|---|---|
| **X11** | A window kept above the others. It needs a compositor to be see-through. |
| **Wayland: KDE Plasma, niri, Hyprland, Sway, COSMIC, labwc, Wayfire, …** | A layer-shell surface: it stays on top and lets clicks through, on the display it was dragged to. With **Show over fullscreen games** off, it goes below fullscreen windows instead. |
| **Wayland: GNOME** | Drawn by the [GNOME extension](#gnome-extension). |
| **Other Wayland compositors** | An X11 window through XWayland. It can end up behind fullscreen games or on the wrong screen; the settings say so. |

To move it, unlock it with **Ctrl+Alt+F10** (or `micmute overlay unlock`), drag it, and lock it
again. Dropping it on another display moves it there.

## GNOME extension

GNOME on Wayland doesn't let apps draw always-on-top windows, show the system OSD or see which window is
focused. The optional [MicMute GNOME Shell extension](../gnome-extension/) fills those gaps:

* Mute and unmute feedback in GNOME's own on-screen display
* The overlay stays on top, including over fullscreen games
* Profiles can switch with the focused app

Install it from **Settings ▸ Permissions**, which offers two ways:

* **Install** gets it from GNOME Extensions. It starts right away and GNOME keeps it updated.
* **Install directly** uses the copy that comes with MicMute, so it always matches your version and
  needs nothing from extensions.gnome.org. GNOME only picks up new extensions at login, so it starts
  after you log out and back in. MicMute updates this copy when MicMute itself updates, and each update
  also takes effect at the next login.

You can also download `micmute@saifaqqad.github.io.shell-extension.zip` from
[Releases](https://github.com/SaifAqqad/MicMute/releases) and install it with
`gnome-extensions install`, then log out and back in.

## Bind MicMute to a key in your desktop

With **Off**, or to add extra keys, bind [`micmute` commands](cli.md) in your desktop's own
shortcut settings:

* **GNOME:** Settings ▸ Keyboard ▸ Keyboard Shortcuts ▸ Custom Shortcuts → `micmute toggle`
* **KDE Plasma:** System Settings ▸ Shortcuts ▸ Add New ▸ Command or Script → `micmute toggle`
* **Cinnamon:** Keyboard ▸ Shortcuts ▸ Custom Shortcuts → `micmute toggle`
* **Hyprland** (hold to talk):
  ```
  bind  = , F13, exec, micmute ptt press
  bindr = , F13, exec, micmute ptt release
  ```
* **Sway / i3** (hold to talk):
  ```
  bindsym F13 exec micmute ptt press
  bindsym --release F13 exec micmute ptt release
  ```

## Status bars

`micmute status --watch` prints a line every time the state changes. For Waybar, add a `custom/mic`
module:

```json
"custom/mic": {
  "exec": "micmute status --watch",
  "on-click": "micmute toggle"
}
```

Other tools can watch the `StateChanged` D-Bus signal instead; see [D-Bus](cli.md#d-bus-linux).
