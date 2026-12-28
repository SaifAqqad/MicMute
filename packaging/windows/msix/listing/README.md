# Microsoft Store listing

Everything Partner Center asks for when MicMute is submitted to the Microsoft Store
(*MicMute - Microphone Mute Hotkey*, Store ID `9N4QRR052KGZ`), and the steps to submit it.

| File | Where it goes |
|---|---|
| `1-hotkeys.png` … `7-hotkeys-dark.png` | Store listings ▸ English ▸ Screenshots ▸ Desktop, in this order (3840×2160) |
| `app-tile-300.png` | Store listings ▸ English ▸ Store logos ▸ 1:1 app tile icon (300×300) |
| `MicMute_<version>.0_x64.msixupload` | Packages. Not kept here: it comes from the release run (see step 1) |

Regenerate the screenshots with
`dotnet run --project tools/MicMute.Preview -- packaging/windows/msix/listing --store`, and the tile with
`python3 packaging/icon/make_icon.py`.

## First submission

1. **Get the package.** After a stable tag's release run, download the `store-windows` artifact:
   `gh run download <run id> -n store-windows -D store`. Upload `store/MicMute_<version>.0_x64.msixupload`.
   It isn't signed; the Store signs it after certification.
2. In [Partner Center](https://partner.microsoft.com/dashboard/apps-and-games/overview), open the app and
   **Start submission**.
3. **Pricing and availability:** Markets: all. Visibility: *Public audience*, *Make this product available
   and discoverable in the Store*. Pricing: *Free*, no free trial. Release: *As soon as possible*.
4. **Properties:**
   - Category: *Utilities & tools*.
   - Privacy policy URL: `https://micmute.app/privacy/`
   - Website: `https://micmute.app`
   - Support contact info: `https://github.com/SaifAqqad/MicMute/issues`
   - System requirements: Microphone *Minimum*; Keyboard *Recommended*.
   - Product declarations: leave the defaults (installs on other drives, OneDrive backup of app data).
     Leave the accessibility box unticked unless it has been tested for that.
5. **Age ratings:** Pick the IARC category for utility and productivity apps and answer
   *No* to every content question. Users don't talk to each other, share their location or buy anything,
   and the app has no web browser. Expect 3+ / Everyone.
6. **Packages:** upload the `.msixupload`. Device families: *Windows 10/11 Desktop* only. Partner Center
   checks the identity (`SaifAlaqqad.MicMute-MicrophoneMuteHotkey`, publisher
   `CN=055C3B30-63D2-4254-BA9C-536971F83B3C`) against the reserved name; a mismatch is reported here.
7. **Store listings ▸ English (United States):** paste the text below and upload the images from the table.
8. **Submission options:**
   - Restricted capabilities: paste the `runFullTrust` justification below.
   - Notes for certification: paste the notes below.
9. **Submit for certification.** It takes about 1–3 business days, and Partner Center emails the result.

## Every later stable release

Partner Center ▸ the app ▸ **Start update** ▸ Packages: upload the new `.msixupload` and remove the old
one. Put the release's user-facing changes in *What's new in this version*. Then **Submit for
certification**. Pre-releases (tags with `-`) don't go to the Store: it needs a version ending in `.0`.

To have the release run submit it instead, create an API app once in Partner Center: *Account settings ▸
User management ▸ Microsoft Entra applications ▸ Create Microsoft Entra application*, role *Manager*, then
*Add new key*. Store the values as repository secrets and variables:

```bash
gh secret set PARTNER_CENTER_TENANT_ID     # Directory (tenant) ID
gh secret set PARTNER_CENTER_SELLER_ID     # Account settings ▸ Legal info ▸ Seller ID
gh secret set PARTNER_CENTER_CLIENT_ID     # the API app's client ID
gh secret set PARTNER_CENTER_CLIENT_SECRET # the key; shown once
gh variable set STORE_APP_ID --body 9N4QRR052KGZ
gh variable set STORE_AUTO_PUBLISH --body true
```

The `store` job then submits each stable tag's package, with *What's new in this version* taken from
`whats-new/<version>.txt` (plain text, up to 1,500 characters; a generic line if the file is missing).
Add that file before tagging. The rest of the listing stays as it is.

If that job fails, the GitHub release is unaffected. Fix the cause on `main`, then submit the same build
again (this discards a draft left in Partner Center):

```bash
gh workflow run store -f version=<version> -f run_id=<release run id>
```

## Listing text

**Product name:** MicMute - Microphone Mute Hotkey

**Short description** (shown at the top of the listing):

> Mute and unmute your microphone with one key, in every app and game. Tap to toggle, hold to talk, or
> both on one key, with a sound, a pop-up and a floating indicator so you always know when you're live.

**Description:**

```text
MicMute mutes your microphone with a hotkey that works everywhere: in meetings, voice chat, games and
recordings, whichever app has focus. It mutes the microphone itself, so every app hears the same thing.

Pick how the hotkey works. Tap it to mute or unmute, hold it for push-to-talk, or use one key for both:
a quick tap toggles, holding it talks until you let go. A short delay after releasing keeps the end of
your sentence from being cut off.

Always know when you're live. MicMute plays a distinct sound for mute, unmute and push-to-talk, shows
a small pop-up you can place anywhere, and can keep a floating microphone icon above every window,
games included, that lights up while it hears you.

Make a profile for each situation, such as gaming, meetings or streaming, each with its own hotkeys,
sounds and display. MicMute can switch profiles on its own when an app opens.

Use a controller. Bind a button or a combination on an Xbox, PlayStation or other controller, so you can
talk without letting go of it.

More:
- Mutes automatically when you step away, after a set time without keyboard, mouse, controller or voice activity.
- Keeps your microphone volume where you put it, and can undo mute changes made by other apps.
- Controls one microphone, several, or all of them, each with its own hotkeys.
- Runs a script or changes your RGB lighting through OpenRGB when the microphone is muted or goes live.
- Turns hotkeys off in the apps you choose.
- A micmute command for scripts and stream decks: micmute toggle, micmute status and more.
- Light and dark themes, and 12 interface languages.

MicMute runs in the notification area and starts at sign-in if you want it to. It collects no data:
your microphone and your keys never leave your computer. It's free and open source.
```

**Product features** (one per line in Partner Center):

```text
Mute and unmute your microphone from any app or game with one hotkey
Toggle, push-to-talk, or both on the same key
Sounds, a pop-up and a floating indicator show whether you're live
Profiles that switch on their own when an app opens
Hotkeys on Xbox, PlayStation and other controllers
Mutes automatically when you step away
Keeps your microphone volume and mute state from being changed by other apps
Scripts and OpenRGB lighting when you mute or unmute
A micmute command for scripts and stream decks
Light and dark themes in 12 languages
```

**Screenshot captions** (optional, 200 characters max):

1. Mute with any key: tap to toggle, hold to talk, or both.
2. Hear and see when you're live: sounds, a pop-up and a floating indicator.
3. Push-to-talk on your controller.
4. Switch profiles when an app opens, and step aside for games.
5. Mute automatically when you step away.
6. Run a script or light up your keyboard when you mute.
7. Light and dark themes.

**Search terms** (7 at most, 30 characters each):
`mute microphone`, `mic mute`, `push to talk`, `microphone hotkey`, `mute hotkey`, `mic toggle`, `mute button`

**Copyright and trademark info:** `Released into the public domain (Unlicense).`

## Restricted capability justification (runFullTrust)

```text
MicMute is a desktop (Win32) app packaged with MSIX, so it needs runFullTrust to run. It uses
standard Windows APIs that require full trust: Core Audio (IAudioEndpointVolume) to mute and unmute
microphones for every app, a low-level keyboard and mouse hook to detect the user's chosen hotkeys
while other apps have focus, a notification-area icon, and an always-on-top indicator window. Nothing
is recorded or sent anywhere; the app collects no data (privacy policy: micmute.app/privacy).
```

## Notes for certification

```text
No account or sign-in is needed. On first start, MicMute opens a short setup that asks for a hotkey
(press Record, then any key, for example Right Shift or F9). After that, pressing the hotkey mutes or
unmutes the default microphone, with a sound and a pop-up. The microphone state can also be changed
without a hotkey: click "Muted / Live" at the top left of the settings window, or click the
notification-area icon. MicMute keeps running in the notification area when the window is closed;
right-click its icon and choose Quit to exit. A microphone must be connected; without one, the
status reads "No microphone". Launch at login uses the package's startup task and can be turned
on in Settings > App settings. Updates come from the Store; the app does not update itself.
```
