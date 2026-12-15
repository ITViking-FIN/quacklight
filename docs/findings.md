# Findings

## 2026-12-15: first contact

- `isp.py list` sees five HID interfaces on `3233:1311`. Interface 0 (vendor-defined) and interface 4 can be
  opened for reading and writing; the keyboard and mouse interfaces cannot, as expected on Windows.
- `isp.py version` replies `DK-V1.16-251110`.
- Stock image extracted from `Ducky_One_3_RGB_V1.16.exe` with `extract_fw.py`: 44,184 bytes,
  SHA-256 `69b8e9f6f2b6a571438f3d0b280804b4ef7d6aac91b6ec5bf60fd2998f79b331`, which matches the
  `One_3_RGB_V1.16.bin` entry in ducky-one3-isp's `firmware/SHA256SUMS`.
- The same updater is used for ANSI and ISO boards, so the stock firmware reads both layouts from one matrix.

## Upstream QMK port (ANSI), commit 1f95dfd

- Matrix 8 x 16, COL2ROW, 108 keys.
- Unused matrix positions: (3,12) (4,1) (4,12) (5,3) (5,4) (5,6) (5,7) (5,9) and row 7 columns 4 to 15.
  Candidates for the ISO keys: (3,12) for the key left of Enter, (4,1) for the key right of Left Shift.
- 114 LEDs. LED slots are `row << 4 | channel` in the MBI5042 frame. Slot 0x4c is unused in the ANSI map and is
  a candidate for an ISO-only LED.
- The port depends on the NUC126 HAL from ChibiOS-Contrib PR 454 (commit 37c06f9), which QMK has not pulled in
  yet, so it builds only with `lib/chibios-contrib` moved to that commit.
- USB ID of the port: `3233:2108`.

## 2026-12-15: bootloader rehearsal

- D + L at plug-in reaches the bootloader. `isp.py info`: LDROM FW ver 0x33, PDID 0x01205212
  (NUC1261SG4AE, 256 KB), CONFIG0 0xF7FFFF7C (boot LDROM, locked, data flash enabled), CONFIG1 0x00033200.
  This is the chip the upstream port targets.
- Dry-run flash checks pass for the stock V1.16 image and for the QMK build.
- Flashed stock V1.16 over stock: 790 packets in 6.1 s, every reply checksum matched. The keyboard restarted
  into the stock firmware and reports `DK-V1.16-251110`. The restore path is proven on this unit.
- QMK build of the unmodified ANSI port: 34,192 bytes,
  SHA-256 `8b11546ea34128c7fe04d4dae083dacc9145ab0f6776c569309f16aaff1ebd95`, `NUC126_CONFIG_ENABLED FALSE`.

## 2026-12-15: QMK on the Nordic board

- The unmodified ANSI build runs on the Nordic ISO board; only the two ISO keys were dead.
- The ISO keys are at matrix (3,12) (key left of Enter, `KC_NUHS`) and (4,1) (key right of Left Shift,
  `KC_NUBS`), as expected. Their LEDs (slots 0x3c and 0x41) were already in the port's LED map and light up.
  Enter is at (3,13) as on ANSI.
- Fn + Esc (`QK_BOOT`) enters the bootloader without unplugging; `isp.py flash --wait` picks it up.
- With `VIA_ENABLE = yes` the firmware exposes raw HID on USB interface 1 (usage page 0xFF60, usage 0x61) and
  answers VIA protocol version 13. Image size 38,500 bytes.
- `tools/via_rgb.py` reads and sets brightness, effect, speed and colour (hue, saturation) through VIA's
  RGB Matrix channel (channel 3; value ids 1 brightness, 2 effect, 3 speed, 4 colour). Setting solid colour
  (effect 1), hue 183, saturation 160, brightness 178 was read back correctly.
