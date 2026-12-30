# QuackLight

**A lightweight Windows system tray app for real-time RGB control of Ducky keyboards.**

Click the tray icon, pick a colour or an effect, and the keyboard changes as you do it. QuackLight is a single
program of about half a megabyte: no account, no background service, and nothing else to install.

It works with two keyboards:

- **Ducky One 3 RGB** (full-size): colour, brightness, effects, per-key colours and profiles. Ducky ships no software
  for this keyboard, and its firmware has no command for a PC to set key colours, so QuackLight replaces the firmware
  with one based on QMK. The setup wizard guides you through it, and Ducky's own firmware can be put back.
- **Ducky One X Wireless:** colour, brightness, effects and profiles over its USB cable, with the firmware it already has.

![The tray popup: on/off switch, colour wheel and brightness](docs/tray-popup.png)

"Advanced options" opens the wide panel, here with a One 3 RGB: all the effects, speed, profiles and the key painter.

![The advanced panel: lighting effects, profiles and a picture of the keyboard with a random colour on every key](docs/advanced-panel.png)

## Highlights

- **Full RGB control from the PC:** colour wheel, brightness, speed and lighting effects (35 on the One 3, 11 on the One X), from a small tray popup.
- **Per-key colours** (One 3): paint the keys on a picture of the keyboard, or give every key a random colour with one click.
- **Two keyboards:** the One 3 RGB (with this project's firmware) and the One X Wireless (as it is), switched in the popup.
- **Profiles:** save complete lighting setups and switch between them from the panel or the tray menu.
- **App-aware:** link a profile to an app; it applies while that app is in front, and the previous lighting returns afterwards.
- **Follows the screen:** the keyboard goes dark when the displays switch off or the PC sleeps, and lights up again with them.
- **Twinkle stars** (One 3): real constellations fade in, hold and fade out, one after another, at an interval you choose.
- **Extra effects:** your key colours breathing, sweeping, twinkling or drifting, pinwheel blades, sweeps in both directions, and a KITT-style scanner with adjustable tail and return speed.
- **Stored in the keyboard:** the lighting keeps working on any PC, without the tool running.
- **Step-by-step installer:** one exe of about half a megabyte, no administrator rights, nothing else to install; it also updates the keyboard's firmware.
- **Reversible:** Ducky's own firmware can be put back at any time.

This is an independent hobby project. It is not made, endorsed or supported by Ducky. You use it at your own risk.

## Supported keyboards

| Keyboard | State |
|---|---|
| Ducky One 3 RGB, full-size, Nordic ISO | developed and tested on this one |
| Ducky One 3 RGB, full-size, other ISO layouts and ANSI | should work (same board); key labels in the painting view are Nordic |
| Ducky One X Wireless | colour, brightness, speed and 11 effects over the USB cable; no firmware change; no per-key colours yet. Tested on one keyboard (Nordic ISO). Notes on its protocol: [`docs/one-x-wireless.md`](docs/one-x-wireless.md) |
| Other One 3 models (TKL, SF, Mini, non-RGB) | not supported; the setup refuses them when it sees them in normal mode |

## Installing

`QuackLightSetup.exe` is a step-by-step wizard. It finds the keyboard, guides you through putting it in update mode
(unplug, hold D + L, plug in), installs the firmware and then the tray tool. It needs no administrator rights and
nothing else installed: it runs on the .NET Framework 4.8 that is part of Windows 10 (version 1903 and later)
and Windows 11.

Download `QuackLightSetup.exe` from the [releases page](https://github.com/ITViking-FIN/quacklight/releases).
The program is not code-signed, so Windows SmartScreen will show "Windows protected your PC" the first time:
choose "More info", then "Run anyway". Each release lists the file's SHA-256 so that you can check the download
(`Get-FileHash QuackLightSetup.exe` in PowerShell).

Updating from an earlier version: run the new setup over the old one. On a One 3, let it install the firmware too when
the release notes say there is a new one (version 1.3 has: "Twinkle stars" and the moving key colours need it; without
it, the tool simply does not offer them). Save your lighting as a profile first, because new firmware resets what is
stored in the keyboard.

To build it yourself, use `tools/build-setup.ps1` (after building the firmware, see below). The result is `dist/QuackLightSetup.exe`.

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
| Lights follow the displays | working for display-off and sleep; hibernate not yet tested. At shutdown the firmware goes dark by itself when the PC stops talking to it |
| Profiles per app | working |
| Setup wizard: pages, app install, uninstall entry | tested |
| Setup wizard: installing the firmware | working, from Ducky's firmware (D + L) and from this firmware (Fn + Esc) |
| Uninstall | working |
| One X Wireless: colour, brightness, speed, effects, profiles | working |
| One X Wireless: per-key colours, rainbow palette and direction | not yet |

## Features for the future

Ideas for later versions, without a schedule:

- **One X Wireless, per-key colours:** painting single keys, as on the One 3.
- **One X Wireless, more effects:** the rainbow's palette and direction, and more of the effects built into the keyboard.
- **More keyboards:** possibly models from other makers.

## The keyboard

| | |
|---|---|
| Model | Ducky One 3 RGB, 100% full-size, Nordic ISO |
| USB ID | Ducky's firmware `3233:1311`, this firmware `3233:2108`, bootloader `3233:1310` or `0416:3f00` |
| Ducky's firmware | V1.16 (`DK-V1.16-251110`) |
| Chip | Nuvoton NUC1261SG4AE, 256 KB flash |
| LEDs | per-key RGB through three MBI5042 drivers |

## Safety

- The bootloader lives in a separate flash area that nothing here writes. Holding **D + L** while plugging in
  the keyboard always reaches it, whatever firmware is installed.
- The wizard writes firmware only after it has recognised the chip and checked the chip's boot settings; it never
  changes those settings. Normally it has also seen the keyboard identify itself as a full-size One 3 RGB first.
  A keyboard that is already in update mode when the wizard starts cannot say which model it is: the wizard then
  asks you to confirm the model yourself, and the chip check alone does not tell One 3 models apart. Do not
  confirm for any other keyboard.
- If an installation fails part-way, the keyboard stays in update mode and the wizard offers to try again; it
  never starts an incomplete firmware.
- Never build the firmware with `NUC126_CONFIG_ENABLED TRUE`: it rewrites the boot settings and disables the
  D + L recovery.
- Every firmware update resets what the keyboard has stored. Apply a profile to get the lighting back.

## Building

| Step | Command |
|---|---|
| Firmware (in WSL, after `tools/wsl-root-setup.sh` once) | `tools/wsl-build-qmk.sh nordic` |
| Tray tool for development (needs the .NET SDK) | `dotnet build app/QuackLight -c Release` |
| Setup program | `tools/build-setup.ps1` |

## Layout of this repository

| Path | Content |
|---|---|
| `app/` | The Windows tool and setup wizard (C#, WPF) |
| `firmware/` | The QMK keyboard folder: the port, the Nordic keymap, the custom effects |
| `tools/` | Build scripts and small test scripts |
| `docs/` | Design and findings |
| `upstream/`, `firmware-stock/`, `build/`, `dist/` | Local only; not committed |

## Credits

QuackLight exists because of other people's work. Code from these projects is included in, or built into, what
this repository produces:

| Project | Used for | Licence |
|---|---|---|
| [QMK Firmware](https://github.com/qmk/qmk_firmware) | The keyboard firmware is a QMK build | GPL-2.0-or-later |
| [QMK port for the Ducky One 3 RGB](https://github.com/qmk/qmk_firmware/pull/26499) by doombadroid | The keyboard support in `firmware/qmk/keyboards/ducky/one3/rgb` is this port, with the ISO layout, the Nordic keymap and the extra effects added | GPL-2.0-or-later |
| [ChibiOS](https://www.chibios.org) and [ChibiOS-Contrib](https://github.com/ChibiOS/ChibiOS-Contrib) | The real-time system and Nuvoton chip support under QMK | GPL-3.0 / Apache-2.0 (per file) |
| [ducky-one3-isp](https://github.com/mdmower/ducky-one3-isp) by mdmower | The bootloader protocol and safety checks: the wizard's flashing code (`app/QuackLight/Isp.cs`) is a C# port of its `isp.py` | GPL-2.0-or-later |
| [HidSharp](https://www.zer7.com/software/hidsharp) by James F. Bellinger | USB HID access in the Windows tool | Apache-2.0 |
| [PolySharp](https://github.com/Sergio0694/PolySharp) by Sergio Pedri | Build-time compatibility types for .NET Framework | MIT |
| [VIA](https://www.caniusevia.com) | The protocol the tool uses to talk to the firmware | |

The tray popup follows a design by the project's owner, described in `docs/ui-design.md`.

## Licence

The source code in this repository is GPL-2.0-or-later, like QMK and ducky-one3-isp. See `LICENSE`.

The released setup program also contains ChibiOS (GPL-3.0) and HidSharp (Apache-2.0), so as a whole it is
distributed under GPL-3.0. `THIRD-PARTY-NOTICES.md` lists every component; the licence texts are in
`LICENSES/` and are installed next to the program.
