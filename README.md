# RGB Keyboard for Ducky One 3

A small Windows tray tool for the lighting of the full-size **Ducky One 3 RGB**: colour, brightness, effects,
per-key colours and profiles. Ducky ships no software for this keyboard, and its firmware has no command for a PC
to set key colours, so this project replaces the firmware with one based on QMK and adds a desktop tool that
talks to it.

This is an independent hobby project. It is not made, endorsed or supported by Ducky. You use it at your own risk.

![The tray popup this project is modelled on](docs/design/tray-popup-mockup.png)

## What it does

- Tray popup: lights on/off, colour wheel, brightness.
- "Advanced options": every lighting effect as a tile, speed, and extra effects made for this project (pinwheel
  blades, sweeps in both directions, a scanner with adjustable tail and return speed).
- Per-key colours, painted on a picture of the keyboard.
- Profiles saved on the PC, applied from the panel or the tray menu, or automatically while a chosen app is in front.
- The keyboard lights go off when the displays switch off, the PC sleeps or shuts down, and come back afterwards.
- The lighting is stored in the keyboard, so it keeps working without the tool.

## Supported keyboards

| Keyboard | State |
|---|---|
| Ducky One 3 RGB, full-size, Nordic ISO | developed and tested on this one |
| Ducky One 3 RGB, full-size, other ISO layouts and ANSI | should work (same board); key labels in the painting view are Nordic |
| Other One 3 models (TKL, SF, Mini, non-RGB) | not supported; the setup refuses them |

## Installing

`DuckyRgbSetup.exe` is a step-by-step wizard. It finds the keyboard, guides you through putting it in update mode
(unplug, hold D + L, plug in), installs the firmware and then the tray tool. It needs no administrator rights and
no .NET installation.

Build it with `tools/build-setup.ps1` (after building the firmware, see below). The result is `dist/DuckyRgbSetup.exe`.

Removing the tool: "Installed apps" in Windows Settings. That removes the app only; the keyboard keeps its firmware.

## Going back to Ducky's firmware

Use [ducky-one3-isp](https://github.com/mdmower/ducky-one3-isp): extract the firmware image from Ducky's own
updater with `extract_fw.py`, hold D + L while plugging the keyboard in, and write the image with `isp.py flash`.
This was tested on the development keyboard before any custom firmware went on it. Ducky's firmware is proprietary
and is not part of this repository.

## Status

| Part | State |
|---|---|
| QMK firmware for the Nordic ISO board, with both ISO keys | working |
| Lighting control from the PC (colour, brightness, effect, speed) | working |
| Custom effects and their settings | working |
| Per-key colours and painting | working |
| Profiles on the PC | working |
| Lights follow the displays | working for display-off and sleep; hibernate and shutdown not yet tested |
| Profiles per app | working |
| Setup wizard: pages, app install, uninstall entry | tested |
| Setup wizard: installing the firmware | working when started from this firmware (Fn + Esc); from Ducky's firmware (D + L) not yet tested |
| Uninstall | written, not yet tested |

## The keyboard

| | |
|---|---|
| Model | Ducky One 3 RGB, 100% full-size, Nordic ISO |
| USB ID | Ducky's firmware `3233:1311`, this firmware `3233:2108`, bootloader `3233:1310` or `0416:3f00` |
| Ducky's firmware | V1.16 (`DK-V1.16-251110`) |
| Chip | Nuvoton NUC1261SG4AE, 256 KB flash |
| LEDs | per-key RGB through three MBI5042 drivers |

## What this builds on

- QMK port of the full-size ANSI board by doombadroid: [qmk/qmk_firmware#26499](https://github.com/qmk/qmk_firmware/pull/26499)
- Bootloader tools by mdmower: [ducky-one3-isp](https://github.com/mdmower/ducky-one3-isp). The wizard's
  flashing code (`app/DuckyRgb/Isp.cs`) follows that project's protocol description and safety checks.

## Safety

- The bootloader lives in a separate flash area that nothing here writes. Holding **D + L** while plugging in
  the keyboard always reaches it, whatever firmware is installed.
- The wizard writes firmware only after it has seen the keyboard identify itself as a full-size One 3 RGB, has
  recognised the chip, and has checked the chip's boot settings. It never changes those settings.
- Never build the firmware with `NUC126_CONFIG_ENABLED TRUE`: it rewrites the boot settings and disables the
  D + L recovery.
- Every firmware update resets what the keyboard has stored. Apply a profile to get the lighting back.

## Building

| Step | Command |
|---|---|
| Firmware (in WSL, after `tools/wsl-root-setup.sh` once) | `tools/wsl-build-qmk.sh nordic` |
| Tray tool for development | `dotnet build app/DuckyRgb -c Release` |
| Setup program | `tools/build-setup.ps1` |

## Layout of this repository

| Path | Content |
|---|---|
| `app/` | The Windows tool and setup wizard (C#, WPF) |
| `firmware/` | The QMK keyboard folder: the port, the Nordic keymap, the custom effects |
| `tools/` | Build scripts and small test scripts |
| `docs/` | Design and findings |
| `upstream/`, `firmware-stock/`, `build/`, `dist/` | Local only; not committed |

## Licence

GPL-2.0-or-later, like QMK and ducky-one3-isp. See `LICENSE`.
