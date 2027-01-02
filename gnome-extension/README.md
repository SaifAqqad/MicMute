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

In **Settings ▸ Permissions**, choose **Install** to have MicMute install and update the extension. Log out and back in after installation and each update.

## Install from source

```bash
dotnet msbuild src/MicMute.Platform.Linux -t:PrepareGnomeExtension -p:GnomePackageDir="$PWD/dist/micmute/share/micmute@saifaqqad.github.io"
gnome-extensions pack --force --extra-source=icons dist/micmute/share/micmute@saifaqqad.github.io
gnome-extensions install --force micmute@saifaqqad.github.io.shell-extension.zip
```

Log out and back in (Wayland), then enable it:

```bash
gnome-extensions enable micmute@saifaqqad.github.io
```

## Releases

The Linux build sets `version-name` from the app version. The release workflow attaches the same zip to every GitHub release.
