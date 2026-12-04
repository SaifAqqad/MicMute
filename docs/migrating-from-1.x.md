# Coming from MicMute 1.x

MicMute 2 picks up your 1.x settings on its own. Your profiles, hotkeys, sounds, linked apps and actions
carry over; you don't need to set anything up again.

## What happens on the first start

MicMute 2 looks for your 1.x `config.json` and converts it once. It checks:

* the folder next to the new `MicMute.exe`
* Scoop's `persist` folder, if you installed 1.x with Scoop
* wherever your 1.x *Start on boot* task pointed

Your original file is kept as `config.v1.backup.json`, so you can always go back. If anything couldn't be
carried over exactly, the settings window shows a short summary of what changed.

Once you're happy with MicMute 2, you can remove 1.x.

## Bringing a 1.x config to macOS or Linux

Copy your `config.json` to the new settings folder (below) before you start MicMute 2 for the first time.
It's converted the same way.

## Where settings are kept

| Platform | Folder |
|---|---|
| Windows | `%APPDATA%\MicMute`, or next to `MicMute.exe` for the portable zip and Scoop |
| macOS | `~/Library/Application Support/MicMute` |
| Linux | `~/.config/micmute` |

`micmute config path` prints the exact file, and `micmute config open` opens it.

## Command-line options

The 1.x options `/profile=<name>`, `/debug` and `/logFile=<path>` still work. See
[Command line](cli.md) for everything else.
