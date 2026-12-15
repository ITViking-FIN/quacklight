# Firmware

`qmk/keyboards/ducky/one3/rgb` is the QMK keyboard folder for the Ducky One 3 RGB. It started as a copy of
doombadroid's port in [qmk/qmk_firmware#26499](https://github.com/qmk/qmk_firmware/pull/26499) at commit
`1f95dfd` and is licensed GPL-2.0-or-later like the original.

Changes made here:

- `keyboard.json`: added `LAYOUT_all`, the ANSI layout plus the two ISO keys at matrix (3,12) and (4,1).
- `keymaps/nordic`: keymap for the Nordic ISO board, with `KC_NUHS` and `KC_NUBS` on those two keys.

Build with `tools/wsl-build-qmk.sh nordic` inside WSL; the image lands in `build/`.

- `keymaps/nordic/rgb_matrix_user.inc`: custom effects, numbered after the built-in ones. Effect 26,
  "pinwheel blades", is QMK's rainbow pinwheels with three dark blades per wheel.
