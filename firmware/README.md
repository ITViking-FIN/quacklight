# Firmware

`qmk/keyboards/ducky/one3/rgb` is the QMK keyboard folder for the Ducky One 3 RGB. It started as a copy of
doombadroid's port in [qmk/qmk_firmware#26499](https://github.com/qmk/qmk_firmware/pull/26499) (kept in this project's fork, <https://github.com/ITViking-FIN/qmk_firmware>, tag `quacklight-1.0a`) at commit
`1f95dfd` and is licensed GPL-2.0-or-later like the original.

Changes made here:

- `keyboard.json`: added `LAYOUT_all`, the ANSI layout plus the two ISO keys at matrix (3,12) and (4,1).
- `keymaps/nordic/keymap.c`: keymap for the Nordic ISO board, with `KC_NUHS` and `KC_NUBS` on those two keys,
  and the project's own settings over VIA's custom channel (scanner tail and return speed, per-key colours, time per constellation),
  stored in the keyboard's EEPROM.
- `keymaps/nordic/rgb_matrix_user.inc`: custom effects, numbered after the built-in ones (26 pinwheel blades,
  27 sweep left, 28 colour cycle right to left, 29 scanner, 30 per-key colours, 31 to 34 the per-key colours breathing, sweeping, twinkling and drifting,
  35 twinkle stars).
- `keymaps/nordic/constellations.h`: the star shapes for "twinkle stars".
- `keymaps/nordic/config.h`, `rules.mk`: VIA, the custom effects and the EEPROM block for the settings.
- `dip.c`: one weak hook, `via_custom_value_command_user`, so that a keymap can add custom values. Everything
  else in the port is unchanged.

There is deliberately no command that restarts the keyboard into its bootloader from the PC: a firmware update
needs someone at the keyboard (Fn + Esc, or D + L while plugging in).

Build with `tools/wsl-build-qmk.sh nordic` inside WSL; the image lands in `build/`. QMK compiles the build date
into the image, so the checksum changes from day to day with unchanged sources.
