---
title: Command line
description: Mute, push to talk, switch profiles and read the state from a terminal, a script, a desktop shortcut or a status bar.
group: Reference
order: 1
---

Everything MicMute does can be triggered from a terminal, a script, a desktop keybinding, a stream controller button or a status bar. Commands go to the running MicMute; if it isn't running, it's started in the background first. Add `--no-start` to skip that.

| System | Command |
|---|---|
| Windows | `micmute-cli.exe`, next to `MicMute.exe` |
| macOS | `/Applications/MicMute.app/Contents/MacOS/MicMute` |
| Linux | `micmute` |

The examples below write `micmute`; use the command for your system.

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

```
Headset Microphone: muted
```

`--quiet` skips the sound and pop-up for this change.

### Push to talk from outside MicMute

`ptt press` and `ptt release` give you real hold-to-talk from any tool that can run one command on key down and another on key up. `--mode ptm` makes it push to mute. `--timeout <ms>` releases on its own if the release never arrives, and `--no-delay` skips the microphone's *Delay after releasing*.

`ptt auto press` and `ptt auto release` work like a hotkey in [Auto](/docs/hotkeys/#auto) mode: a quick tap mutes or unmutes, and holding does the microphone's *When held* action until the release.

### Status

`micmute status` prints the current state and sets its exit code, so scripts can branch on it:

| Exit code | Meaning |
|---|---|
| 0 | Unmuted |
| 1 | Muted |
| 2 | No microphone available |
| 3 | MicMute isn't running |

```bash
if micmute status --no-start > /dev/null; then echo "You're live"; fi
```

`--watch` keeps running and prints a line on every change, which suits status bars. `--json` prints machine-readable output.

### Choosing microphones

`--mic` picks which microphones a command acts on. Repeat it to pick several.

| Selector | Means |
|---|---|
| `default` | The system's default microphone |
| `all` | Every microphone |
| `1`, `2`, … | The profile's first, second, … microphone |
| `name~<text>` | Any microphone whose name contains the text |
| an exact name or ID | That device. `micmute devices` lists them. |
| `vm:strip:0`, `vm:bus:1` | A Voicemeeter strip or bus (**Windows**) |

```bash
micmute mute --mic "name~USB" --mic 2
```

## Launch options

```bash
micmute --profile <name>     # start with this profile
micmute --background         # start without opening any window
micmute --config <path>      # use a specific config file
micmute --log-file <path>    # also write the log to a file
micmute --debug              # debug menu and verbose log
```

MicMute 1.x's `/profile=<name>`, `/debug` and `/logFile=<path>` still work.

## D-Bus (Linux)

On Linux the same commands are available on the session bus as `io.github.SaifAqqad.MicMute`, with a `State` property and a `StateChanged` signal:

```bash
busctl --user call io.github.SaifAqqad.MicMute /io/github/SaifAqqad/MicMute \
  io.github.SaifAqqad.MicMute Execute as 1 toggle
```

For ready-made keybindings and status bar setups, see [Linux setup](/docs/linux/#bind-micmute-to-a-key-in-your-desktop).
