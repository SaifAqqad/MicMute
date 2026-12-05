# Contributing to MicMute

Thanks for helping out! Bug reports, translations and pull requests are all welcome.

## Reporting a bug

Open an [issue](https://github.com/SaifAqqad/MicMute/issues) and include:

* your OS and version (and on Linux, the desktop and whether it's Wayland or X11)
* the MicMute version (Settings ▸ About)
* what you did, what you expected and what happened
* the log: **Settings ▸ App settings ▸ View logs**, or `micmute logs`

## Translating

Interface text lives in `src/MicMute.Core/Localization/`: `Strings.resx` is English, and each language
has a `Strings.<language>.resx` next to it. To fix a translation, edit that language's file. To add a
language, copy `Strings.resx` to `Strings.<language>.resx`, translate the `<value>` entries, and add the
language to `InterfaceLanguage.cs`. Keep `{0}`-style placeholders as they are; the tests check them.

## Building

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet build MicMute.slnx
dotnet test --solution MicMute.slnx
dotnet run --project src/MicMute.App
```

To look at the settings window without running the app, render every page to PNGs (light and dark):

```bash
dotnet run --project tools/MicMute.Preview -- preview/
dotnet run --project tools/MicMute.Preview -- preview-ar/ --lang ar
```

Release builds are NativeAOT. To check a change doesn't break that, publish once:

```bash
dotnet publish src/MicMute.App -c Release -r linux-x64 -o publish/
```

## Project layout

| Folder | What's in it |
|---|---|
| `src/MicMute.Core` | Everything that isn't platform-specific: settings and 1.x import, hotkeys, microphones, actions, commands |
| `src/MicMute.Platform.*` | Windows, macOS and Linux implementations (audio, input, tray, on-screen display, …) |
| `src/MicMute.Integrations.*` | Voicemeeter and OpenRGB |
| `src/MicMute.App`, `src/MicMute.App.ViewModels` | The app and its settings window |
| `src/MicMute.Cli` | `micmute-cli`, which sends commands to the running app |
| `gnome-extension/` | The optional GNOME Shell extension |
| `packaging/` | Linux, macOS and Windows packaging, and the icon generator |

The three platform projects share their folder names, and those match the interfaces in
`src/MicMute.Core/Platform/` that they implement:

| Folder | What's in it |
|---|---|
| `Audio/` | Muting and reading microphones, the input level meter, playing sounds |
| `Input/` | Reading keys for hotkeys |
| `Shell/` | Tray icon, notifications, autostart, theme, focused-window tracking, system pop-ups |
| `Feedback/` (Core only) | On-screen display, overlay, notifications and lighting interfaces |
| `Native/`, `*/Interop/` | OS API declarations |

### Where to find things

| To change… | Look in |
|---|---|
| How muting behaves (toggle, push-to-talk, hybrid, volume lock) | `MicMute.Core/Microphones/MicrophoneController.cs` |
| What happens on a hotkey, tray click, profile switch or CLI command | `MicMute.Core/MicMuteService.*.cs` (one file per topic) |
| How a real microphone is muted | `MicMute.Core/Platform/Audio/IAudioBackend.cs`, implemented in `MicMute.Platform.*/Audio/`; Voicemeeter in `MicMute.Integrations.Voicemeeter` |
| Hotkey matching and parsing | `MicMute.Core/Hotkeys/` (key capture per OS is in `MicMute.Platform.*/Input/`) |
| The settings window | `MicMute.App/Settings/` (`SettingsWindow`, `Pages/`, `Dialogs/`) for the views, `MicMute.App.ViewModels` for their logic |
| How the settings window talks to the running app | `MicMute.App/Settings/SettingsHost.*.cs` |
| MicMute's own on-screen display and overlay | `MicMute.App/Feedback/` (the system pop-ups are in `MicMute.Platform.*/Shell/`, GNOME's in `MicMute.Platform.Linux/Gnome/` and `gnome-extension/`) |
| Shared controls, converters and styles | `MicMute.App/Controls/`, `Converters/`, `Styles/` |
| Startup and wiring everything together | `MicMute.App/Hosting/AppHost.*.cs` |
| Updates | `MicMute.App/Updates/Updater.cs` |
| Lighting | `MicMute.Integrations.OpenRgb`, `MicMute.Platform.Windows/Lighting/` and `MicMute.AuraHelper` (ASUS Aura) |
| Settings file and 1.x import | `MicMute.Core/Config/`, `MicMute.Core/Migration/` |
| Command-line options and `micmute-cli` | `MicMute.Core/Commands/`, `MicMute.Core/Ipc/`, `MicMute.Cli` |

## Pull requests

* Keep each pull request to one change, with a clear description of what it does for users.
* Builds treat warnings as errors. Before pushing, run the tests and:
  ```bash
  dotnet format style MicMute.slnx --severity warn --verify-no-changes
  ```
* Code style is set in `.editorconfig`: one type per file, file-scoped namespaces, braces on every block.
* New interface text goes into `Strings.resx` and every translation.
* Changes to the settings format or the 1.x import need a test in `tests/MicMute.Core.Tests/Migration`.

CI builds and tests every pull request on Windows, macOS and Linux.
