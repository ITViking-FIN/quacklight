# Ducky One 3 RGB (Nordic ISO): PC-controlled lighting

Goal: control the RGB lighting of a full-size **Ducky One 3 RGB, Nordic ISO layout** from Windows with a small
tray tool. Ducky ships no software for this model, and the stock firmware has no command for a PC to set key
colours, so this project replaces the firmware with a QMK port and adds a desktop tool that talks to it.

This is an independent hobby project. It is not made, endorsed or supported by Ducky.

## Status

| Step | State |
|---|---|
| Identify the keyboard and confirm the flash tool talks to it | done |
| Extract a verified stock v1.16 image for restoring | done |
| Build the upstream QMK port (full-size ANSI) | done |
| Test restore: bootloader via D+L, flash stock over stock | done |
| Flash QMK, map the two extra ISO keys and their LEDs | done |
| Nordic ISO keyboard definition | done |
| PC lighting control over VIA raw HID (colour, brightness, effect, speed) | done |
| Per-key colours from the PC (painting in the app) | first version, in testing |
| Windows tray tool: on/off, colour, brightness, effect, speed | working |

## The keyboard

| | |
|---|---|
| Model | Ducky One 3 RGB, 100% full-size, Nordic ISO |
| USB ID (stock firmware) | `3233:1311`, bootloader `3233:1310` or `0416:3f00` |
| Stock firmware | V1.16 (`DK-V1.16-251110`) |
| Chip | Nuvoton NUC1261SG4AE, 256 KB flash |
| LEDs | per-key RGB through three MBI5042 drivers |

## What this builds on

- QMK port of the full-size ANSI board by doombadroid: [qmk/qmk_firmware#26499](https://github.com/qmk/qmk_firmware/pull/26499)
- Bootloader tools by mdmower: [ducky-one3-isp](https://github.com/mdmower/ducky-one3-isp)

In the ANSI port the matrix positions row 3 / column 12 and row 4 / column 1 are unused. Those are the expected
places for the two keys an ISO board adds (the key left of Enter and the key right of Left Shift). Testing on the board confirmed both.

## Safety

- The bootloader lives in a separate flash area (LDROM) that none of these tools write. Holding **D + L** while
  plugging in the keyboard always reaches it, whatever firmware is installed.
- Before any custom firmware is flashed, the restore is tested: enter the bootloader, flash stock over stock.
- Never build with `NUC126_CONFIG_ENABLED TRUE`: it rewrites CONFIG0 and disables the D + L recovery.
- Every flash resets the keyboard's stored settings.

## Layout of this repository

| Path | Content |
|---|---|
| `docs/` | Notes and findings |
| `firmware/` | Our keyboard definition and firmware changes (to come) |
| `app/` | The Windows tool (to come) |
| `upstream/` | Local clones of the projects above; not committed |
| `firmware-stock/` | Ducky's proprietary firmware image; not committed |

Ducky's firmware is proprietary and is never committed here. Extract it yourself from Ducky's updater with
`extract_fw.py` from ducky-one3-isp.
