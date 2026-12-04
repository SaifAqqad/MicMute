# MicMute GNOME Shell extension

Optional companion for [MicMute](https://github.com/SaifAqqad/MicMute) on GNOME (45+). GNOME on
Wayland doesn't let apps draw always-on-top windows, show the system OSD or see which window is
focused, so this extension does those parts for the app:

* **Native OSD** — mute/unmute feedback uses GNOME's own on-screen display.
* **Overlay** — the always-on-top microphone indicator, including over fullscreen games. Unlock it
  (Ctrl+Alt+F10 or `micmute overlay unlock`) to drag it.
* **Linked apps & auto-exit** — reports the focused window and visible windows to MicMute.
* **Panel indicator** — only shown when no tray host (AppIndicator extension) is available.

The extension talks to the app over the session bus (`io.github.SaifAqqad.MicMute` /
`io.github.SaifAqqad.MicMute.Shell`). It does nothing while MicMute isn't running.

## Install from source

```bash
cd gnome-extension
gnome-extensions pack --force --extra-source=icons micmute@saifaqqad.github.io
gnome-extensions install --force micmute@saifaqqad.github.io.shell-extension.zip
```

Log out and back in (Wayland), then enable it:

```bash
gnome-extensions enable micmute@saifaqqad.github.io
```

## Publishing to extensions.gnome.org

1. Bump `version-name` in `metadata.json` and add the new GNOME release to `shell-version` once
   it's stable (never a future one).
2. Pack as above, then check the zip with [Shexli](https://pypi.org/project/shexli/), the
   analyzer extensions.gnome.org recommends:

   ```bash
   pip install -U shexli
   shexli "$PWD/micmute@saifaqqad.github.io.shell-extension.zip"
   ```

3. Upload the zip at <https://extensions.gnome.org/upload/>. Updates go through the same form.

The release workflow attaches the same zip to every GitHub release.
