# MicMute

Cross-platform (Windows, macOS, Linux) microphone mute app with hotkeys, push-to-talk, OSD, overlay,
profiles and integrations. C# / .NET 10, Avalonia 12 UI, NativeAOT. It succeeds the AutoHotkey app
MicMute 1.x, and must import a 1.x `config.json` once without losing settings.

## Commands

```bash
dotnet build MicMute.slnx                       # warnings are errors
dotnet test --solution MicMute.slnx             # Microsoft.Testing.Platform runner (see global.json)
dotnet format style MicMute.slnx --severity warn --verify-no-changes   # must report nothing
dotnet format whitespace MicMute.slnx           # BOM + CRLF per .editorconfig
dotnet run --project src/MicMute.App            # the app; `-- --help` lists CLI options
dotnet run --project tools/MicMute.Preview -- <dir>   # renders every settings page (light/dark) to PNGs; add --lang ar etc.
dotnet run --project tools/MicMute.Preview -- docs/images --readme   # regenerates the README screenshots
dotnet run --project tools/MicMute.Preview -- website/src/assets/docs --docs   # regenerates the docs screenshots
dotnet run --project tools/MicMute.Preview -- packaging/windows/msix/listing --store   # regenerates the Store screenshots
dotnet publish src/MicMute.App -c Release -r linux-x64 -o <dir>   # NativeAOT; must stay warning-free
python3 packaging/icon/make_icon.py             # regenerates every app icon file from code
python3 packaging/sound/make_sounds.py          # regenerates the feedback sounds (app WAVs, website MP3s)
```

Check UI changes by rendering previews and looking at the PNGs. Check AOT/trim safety with a
`dotnet publish`, since a plain build doesn't run the AOT analysis fully.

## Layout

| Project | Role |
|---|---|
| `src/MicMute.Core` | Platform-free runtime: config + 1.x migration, hotkey parser/engine, microphone controllers, actions, IPC, `MicMuteService` (root, one partial per topic). All platform access goes through interfaces in `Platform/{Audio,Input,Feedback,Shell}/`. |
| `src/MicMute.Platform.{Windows,Linux,MacOS}` | Platform implementations, in the same folders as the Core interfaces: `Audio/` (mute backend, level meter, sound player), `Input/`, `Shell/` (tray, notifications, autostart, theme, window tracking, system OSD), `Native/`. Plus Windows `Lighting/`, Linux `DBus/` and `Gnome/`. Each assembly is marked `[SupportedOSPlatform]`. |
| `src/MicMute.Integrations.{Voicemeeter,OpenRgb}` | Microphone targets and lighting integrations. |
| `src/MicMute.AuraHelper` | Out-of-process ASUS Aura Sync COM host (Windows). |
| `src/MicMute.App.ViewModels` | Settings view models. No Avalonia dependency; talks to the app through `ISettingsHost`. |
| `src/MicMute.App` | Avalonia app. `Hosting/` composition root (`AppEntry`, `AppHost.*`); `Settings/` settings window, `Pages/`, `Dialogs/` and `SettingsHost.*` (the `ISettingsHost` bridge); `Feedback/` own OSD/overlay windows; `Updates/` Velopack updater; shared `Controls/`, `Converters/`, `Styles/`, `Animations/`. |
| `src/MicMute.Cli` | `micmute-cli` shim that forwards commands to the running app. |
| `tests/MicMute.Core.Tests` | Core tests with fakes in `Fakes/`; 1.x config fixtures in `TestData/v1`. |
| `tests/MicMute.Platform.Linux.Tests` | Linux-only; PulseAudio tests skip without a sound server. |
| `tools/MicMute.Preview` | Headless renderer for the settings UI (`PreviewHost` fakes `ISettingsHost`). |
| `gnome-extension/` | Optional GNOME Shell companion (OSD, overlay, focused-window tracking). |
| `packaging/` | Linux (nfpm, desktop/metainfo, udev rule, hicolor icons), macOS (`build-app.sh`, `.icns`), Windows (Scoop/winget), icon generator. |
| `website/` | micmute.app: Astro static site with the homepage, download page and user docs (`src/content/docs/*.md`). Deployed to Cloudflare by `.github/workflows/website.yml`. |

## How it fits together

- `AppHost` builds `PlatformServices` (optional services are null when a platform lacks them),
  loads or imports the config, and starts `MicMuteService`.
- `MicMuteService` and everything it owns run on one `EventLoopDispatcher` thread. The UI runs on
  Avalonia's thread. Marshal between them; don't touch core state from UI callbacks directly.
- The app is single-instance: a second launch or `micmute-cli` talks to the running instance over
  `Ipc/ControlChannel` (named pipe / Unix socket).
- Linux has two hotkey backends the user picks between: evdev "Direct input" (every key, incl. single
  modifiers like Right Shift; needs the udev rule) and the XDG GlobalShortcuts portal.

## Code style

Enforced by `.editorconfig` and `TreatWarningsAsErrors`:

- One top-level type per file. Split big classes into partials named `Type.topic.cs` (lowercase
  topic, e.g. `AppHost.updates.cs`), each with its own `<summary>`.
- File-scoped namespaces matching folders. Braces on every block.
- `_camelCase` instance fields. PascalCase for static fields and constants, native constants too
  (`CGSessionEventTap`, not `kCGSessionEventTap`).
- XML doc comments on types and on members whose purpose isn't obvious. Comments say why, not what.
- Calling OS-specific APIs from cross-platform code: guard with `OperatingSystem.IsX()` and put the
  call in a method marked `[SupportedOSPlatform("x")]`. Lambdas inside a guard don't inherit it
  (CA1416), so move them into the annotated method.
- NativeAOT: no reflection-based serialization. JSON goes through the source-generated
  `ConfigJsonContext` / `CommandJsonContext`.
- Files are UTF-8 with BOM and CRLF in the working tree; git stores LF (`.gitattributes`).

## Localization

- Interface text is in `src/MicMute.Core/Localization/Strings.resx` (English, also the fallback) and
  `Strings.<culture>.resx`, read through ResXLocalization. Use the generated typed keys (dots in names
  become underscores): `Localizer.Current.Get(StringsKeys.tray_quit)`, with
  `MessageArguments.FromValues(...)` for `{0}` placeholders; in XAML
  `{l:Localize {x:Static res:StringsKeys.tray_quit}}`, or `<l:Localize>` with `<l:Argument>`.
- A new string goes into `Strings.resx` and every translation. `StringTableTests` fails on missing
  or unused strings, changed placeholders, and translations that don't resolve at run time.
- Core references only ResXLocalization.Core and borrows the typed-key generator from the Avalonia
  package (see `MicMute.Core.csproj`), so it stays free of Avalonia.
- `InterfaceLanguage` lists the languages with their own names and direction (Arabic is right to
  left). `AppConfig.Language` picks one; null follows the system language. Switch it on the UI thread:
  the host then rebuilds the settings window, whose view-model text and layout direction are read once.
- Invariant globalization: `PredefinedCulturesOnly=false` lets cultures exist by name. .NET recases
  `zh-Hans` to `zh-HANS`, which matches no satellite, so Simplified Chinese ships as `zh-CN`.
- Logs, CLI output and config/migration notes stay in English.

## Config and migration

- v2 config: `AppConfig` and friends in `Core/Config`, stored by `ConfigStore`.
- 1.x import: `Migration/LegacyConfigImporter` reads AutoHotkey-written JSON leniently
  (`TolerantJson`: case-insensitive keys, numbers as strings, 0/1 booleans), and `AhkHotkeyParser`
  converts AHK hotkey strings. The original file is kept as `config.v1.backup.json`.
- Any change to config shape or import rules needs a fixture-backed test in `Migration/`.

## Releases

Releases are made by pushing a tag, not with `gh release create`:

1. Bump `<Version>` in `Directory.Build.props` (e.g. `2.0.0-alpha.3`). The release build takes its
   version from the tag; this file is what local builds and the About page show, so keep them equal.
   For a stable version, also add `packaging/windows/msix/listing/whats-new/<version>.txt`: the user-facing
   changes that affect Windows, as plain text for the Store's *What's new* (up to 1,500 characters).
2. Commit, push to `main`, and wait for CI to pass on all three OSes.
3. Tag that commit and push the tag:
   `git tag -a v2.0.0-alpha.3 -m "MicMute 2.0.0-alpha.3"` then `git push origin v2.0.0-alpha.3`.
4. `.github/workflows/release.yml` builds NativeAOT for each OS, zip/tar.gz, deb/rpm (nfpm), a
   universal macOS `.app`, and the Velopack setup/AppImage/update feeds, then creates the GitHub
   release with every file attached (about 10–15 minutes; `gh run watch`). Tags containing `-`
   publish as pre-releases; `vX.Y.Z` becomes the latest release.
5. Once the release exists, add notes in the format below:
   `gh release edit <tag> --notes-file notes.md` (write `notes.md` to a scratch location, not the repo).

If any OS job fails, no release is created. Fix it and tag a new version rather than moving a
pushed tag (that needs a force-push).

### Release notes

Written for people using MicMute, not for developers. Build them from
`git log <previous tag>..<tag> --oneline`, then rewrite each change in the user's terms:

- Say what changed for the user and where to find it (*Settings ▸ Profile ▸ Sound & display*,
  the tray menu, `micmute ptt …`), not how it was done. No commit hashes, class names or file paths.
- One bullet per change, past tense for fixes ("Saving a setting no longer unmutes the
  microphone"). Merge related commits and leave out internal-only ones (tests, refactors, CI,
  version bumps).
- Prefix platform-specific bullets: **Windows**, **macOS**, **Linux**, **GNOME**, **KDE**.
- Leave out empty sections. Keep *Heads-up* for things a user has to act on or might trip over:
  config or CLI behavior that changed, a GNOME extension update (log out and back in on Wayland),
  new permissions.
- Download links point at the tag: `https://github.com/SaifAqqad/MicMute/releases/download/<tag>/<file>`.
  deb/rpm file names use the version with `-` replaced by `.` (`2.0.0-alpha.6` → `2.0.0.alpha.6`).
  Leave out the Velopack `.nupkg`, `RELEASES*` and `releases.*.json` files and the AppImage's `.zsync`:
  they're the update feeds.

```markdown
> [!NOTE]
> Pre-release: expect rough edges. Installs from the setup or AppImage update to new pre-releases on their own.

<One or two sentences on what this release is about.>

## Download

| | |
|---|---|
| **Windows** | [Microsoft Store](https://apps.microsoft.com/detail/9n4qrr052kgz) · [Installer](…/SaifAqqad.MicMute-win-Setup.exe) (updates itself) · [Portable zip](…/micmute-<v>-win-x64.zip) |
| **macOS 13+** | [Universal app](…/micmute-<v>-osx-universal.zip) · Homebrew: `brew install --cask saifaqqad/tap/micmute`. Not notarized: open it once via System Settings ▸ Privacy & Security ▸ Open Anyway. |
| **Linux** | [AppImage](…/SaifAqqad.MicMute.AppImage) (updates itself) · [.deb](…/micmute_<deb v>_amd64.deb) · [.rpm](…/micmute-<rpm v>-1.x86_64.rpm) · [tar.gz](…/micmute-<v>-linux-x64.tar.gz) |
| **GNOME extension** | [micmute@saifaqqad.github.io](…/micmute@saifaqqad.github.io.shell-extension.zip) (optional; also installable from Settings ▸ Permissions) |

Already installed from the Windows installer or the AppImage? MicMute updates itself; or use Settings ▸ About ▸ Check for updates.

## New
- …

## Changed
- …

## Fixed
- …

## Heads-up
- …

**Full changelog:** https://github.com/SaifAqqad/MicMute/compare/<previous tag>...<tag>
```

Drop the pre-release note for stable `vX.Y.Z` releases and mention Scoop and winget there once
they're updated. Leave the Microsoft Store link out of pre-releases: the Store only has stable versions,
and gets each one a few days later, after certification.

- Velopack pack ID is `SaifAqqad.MicMute`; the app updates itself from the `releases.<channel>.json`
  assets on GitHub. Pre-release builds also pick up pre-releases; stable builds only stable ones.
  Portable and package-manager installs only get a "new version" notice, except winget's default
  installer, which is the Velopack setup.
- The AppImage also carries standard AppImage update information (`gh-releases-zsync|…|latest|…`)
  for AppImageUpdate and Gear Lever, plus a `.zsync` asset. `packaging/linux/embed-update-info.sh`
  writes it into vpk's AppImage runtime before `vpk pack`, so Velopack's update packages keep it.
- Scoop: `micmute2` in ScoopInstaller/Extras (`micmute` there is 1.x), mirrored in
  `packaging/windows/micmute2.json`. Its bot follows stable releases through `checkver`/`autoupdate`.
  It persists `config.json` next to the exe, which Scoop keeps as a hard link: a portable config is
  saved in place (`ConfigStore.WriteInPlace`), never replaced. 2.0.0 still replaced it, so its
  manifest leaves `persist` out.
- winget is updated by hand for stable releases
  (the three-file manifest in `packaging/windows/winget/`: Velopack setup by default, portable
  zip as an alternative; PR to `microsoft/winget-pkgs` with `wingetcreate`, which fills the hashes).
- Microsoft Store: MSIX package `SaifAlaqqad.MicMute-MicrophoneMuteHotkey` (Store ID `9N4QRR052KGZ`),
  built from the same binaries by `packaging/windows/msix/build-msix.ps1` (manifest and generated
  logos next to it; listing text, screenshots and submission steps in `listing/`). The release run keeps
  the `.msixbundle`/`.msixupload` as the `store-windows` workflow artifact only, never on the GitHub release. The Store signs it after certification and
  needs a four-part version ending in 0, so only stable tags go there. Upload by hand in Partner Center
  (*Start update ▸ Packages*, then *Submit for certification*) until the `store` job is switched on
  with the repository variable `STORE_AUTO_PUBLISH=true` and the `PARTNER_CENTER_*` secrets.
  Certification takes 1–3 days. In the app everything Store-specific checks `WindowsPackage.IsPackaged`
  (settings in the package's LocalState, a startup task instead of the Run key, no Velopack or update
  checks); setup, portable, Scoop and winget installs must behave exactly as before.
- Homebrew: the cask is in `SaifAqqad/homebrew-tap`. Its hourly workflow follows the latest release,
  tests the cask and commits it, so releases need nothing. GitHub disables scheduled workflows after
  60 days without a commit there (it emails first).
- Identifiers: reverse-DNS `io.github.SaifAqqad.MicMute` (Linux, macOS bundle), `SaifAqqad.MicMute`
  (Windows/Velopack/winget), GNOME extension `micmute@saifaqqad.github.io`.
- Icon files are generated by `packaging/icon/make_icon.py`; edit the script, not the outputs.
- Feedback sounds (`Core/Resources/Sounds`, `website/public/sounds`) are generated by
  `packaging/sound/make_sounds.py`: a two-note chime for mute/unmute, a short blip for push-to-talk.

## Website

- Changing or adding user-facing functionality also updates the docs in `website/src/content/docs/`,
  and the homepage (`website/src/pages/index.astro`) when the change affects what it shows or claims:
  the feature sections, the platforms table, or the interactive settings-window replica
  (`website/src/components/AppWindow.astro`, which copies the app's own pages and wording).
- Docs are written for people using MicMute, in the same voice as the release notes: settings by
  their path in the app (*Settings ▸ Profile ▸ Sound & display*), no class names or file paths.
- Check it from `website/`: `npm run dev` to look at it, `npm run check` and `npm run build` before
  committing. The site deploys on pushes to `main` that touch `website/`, and again after each release
  so the download links and version follow the latest one.

## Repo rules

- The repo is public. Commit in focused batches with clear messages; don't name other projects or
  sources in commits or code.
- `docs/PLAN.md` is private planning notes and is gitignored. Don't commit it.
- Use the `.slnx` solution, not `.sln`.
- Run `dotnet format style … --verify-no-changes` and the tests before committing; CI builds and
  tests on Windows, Linux and macOS.
