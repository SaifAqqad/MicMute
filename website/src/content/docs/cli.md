---
title: Command line
description: Control MicMute from a terminal, a script, a desktop shortcut or a status bar.
group: Reference
order: 1
---

Commands go to the MicMute that's running. If it isn't running, the command starts it in the background first. Add `--no-start` to stop that.

| System | Command |
|---|---|
| Windows | `micmute-cli.exe`, next to `MicMute.exe` |
| Windows, from the Microsoft Store | `micmute` |
| macOS | `/Applications/MicMute.app/Contents/MacOS/MicMute` |
| Linux | `micmute` |

This page writes `micmute`. Use the command for your system.

## Commands

```bash
micmute toggle | mute | unmute [--mic <selector>]... [--quiet]
micmute ptt press | release [--mic <selector>] [--mode ptt|ptm] [--no-delay] [--timeout <ms>]
micmute ptt auto press | release [--mic <selector>]
micmute profile <name> | next | previous | default | list [--json]
micmute devices [--json]
micmute status [--json] [--watch]
micmute overlay show | hide | toggle | lock | unlock
micmute osd "Hello" [--state muted|unmuted|info]
micmute hotkeys pause | resume | toggle
micmute settings [--page hotkeys|feedback|automation|actions|global|permissions|about]
micmute config path | open
micmute logs [--follow]
micmute reload | quit
```

`micmute --help` lists them all.

### Mute and unmute

```bash
micmute toggle
```

`--quiet` skips the sound and pop-up.

### Push to talk

Run `micmute ptt press` when a key goes down and `micmute ptt release` when it comes up. Any tool that can run a command on key press and release can do this.

- `--mode ptm` makes it push to mute.
- `--timeout <ms>` releases by itself if the release never comes.
- `--no-delay` skips the microphone's **Delay after releasing**.

`micmute ptt auto press` and `release` work like a hotkey in [Auto](/docs/hotkeys/#auto) mode.

### Status

`micmute status` prints the state and exits with a code you can check in scripts:

| Exit code | Meaning |
|---|---|
| 0 | Live |
| 1 | Muted |
| 2 | No microphone |
| 3 | MicMute isn't running |

```bash
if micmute status --no-start > /dev/null; then echo "You're live"; fi
```

`--watch` keeps running and prints a line on every change. `--json` prints JSON.

### Pick microphones

`--mic` chooses which microphones a command acts on. Repeat it to choose several.

| Selector | Means |
|---|---|
| `default` | Your system's default microphone |
| `all` | Every microphone |
| `1`, `2`, … | The profile's first, second, … microphone |
| `name~<text>` | Microphones whose name contains the text |
| A name or ID | That device. `micmute devices` lists them. |
| `vm:strip:0`, `vm:bus:1` | A Voicemeeter strip or bus (Windows) |

```bash
micmute mute --mic "name~USB" --mic 2
```

## Launch options

```bash
micmute --profile <name>     # start with this profile
micmute --background         # start without opening a window
micmute --config <path>      # use another settings file
micmute --log-file <path>    # also write the log to a file
micmute --debug              # detailed log and a debug menu
```

MicMute 1.x's `/profile=<name>`, `/debug` and `/logFile=<path>` still work.

## D-Bus (Linux)

The same commands are on the session bus as `io.github.SaifAqqad.MicMute`, with a `State` property and a `StateChanged` signal:

```bash
busctl --user call io.github.SaifAqqad.MicMute /io/github/SaifAqqad/MicMute \
  io.github.SaifAqqad.MicMute Execute as 1 toggle
```

For key bindings and status bars, see [Linux setup](/docs/linux/#bind-micmute-to-a-key-in-your-desktop).
