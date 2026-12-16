"""Generate the app's key layout (app/QuackLight/layout.json) from the firmware's keyboard.json.

    python gen-layout.py

Each key gets a label, one or more rectangles in key units, and the LED indices under it.
The firmware layout is ANSI-shaped; this applies the Nordic ISO differences:
  - Left Shift is 1.25 wide (the ISO key sits next to it).
  - Enter is the tall ISO key; the ANSI backslash key does not exist and its LED belongs to Enter.
The four LEDs without a key (under the space bar) are assigned to the space bar.
"""
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parent.parent
kb = root / "firmware/qmk/keyboards/ducky/one3/rgb"
info = json.loads((kb / "keyboard.json").read_text())
keys = info["layouts"]["LAYOUT_all"]["layout"]
leds = info["rgb_matrix"]["layout"]

keymap = (kb / "keymaps/nordic/keymap.c").read_text()
layer0 = re.search(r"\[0\] = LAYOUT_all\((.*?)\),\s*\[1\]", keymap, re.S).group(1)
codes = [c.strip() for c in layer0.replace("\n", " ").split(",") if c.strip()]
assert len(codes) == len(keys), (len(codes), len(keys))

LABELS = {
    "KC_ESC": "Esc", "KC_PSCR": "PrtSc", "KC_SCRL": "ScrLk", "KC_PAUS": "Pause", "KC_CALC": "Calc", "KC_MUTE": "Mute",
    "KC_VOLD": "Vol-", "KC_VOLU": "Vol+", "KC_GRV": "§", "KC_MINS": "+", "KC_EQL": "´", "KC_BSPC": "Backspace",
    "KC_INS": "Ins", "KC_HOME": "Home", "KC_PGUP": "PgUp", "KC_NUM": "Num", "KC_PSLS": "/", "KC_PAST": "*", "KC_PMNS": "-",
    "KC_TAB": "Tab", "KC_LBRC": "Å", "KC_RBRC": "¨", "KC_DEL": "Del", "KC_END": "End", "KC_PGDN": "PgDn", "KC_PPLS": "+",
    "KC_CAPS": "Caps", "KC_SCLN": "Ö", "KC_QUOT": "Ä", "KC_NUHS": "'", "KC_ENT": "Enter", "KC_LSFT": "Shift",
    "KC_NUBS": "<", "KC_COMM": ",", "KC_DOT": ".", "KC_SLSH": "-", "KC_RSFT": "Shift", "KC_UP": "↑", "KC_PENT": "Ent",
    "KC_LCTL": "Ctrl", "KC_LGUI": "Win", "KC_LALT": "Alt", "KC_SPC": "", "KC_RALT": "AltGr", "KC_RGUI": "Win",
    "MO(1)": "Fn", "KC_RCTL": "Ctrl", "KC_LEFT": "←", "KC_DOWN": "↓", "KC_RGHT": "→", "KC_PDOT": ",",
}


def label(code):
    if code in LABELS:
        return LABELS[code]
    m = re.fullmatch(r"KC_(F\d+|[A-Z0-9])", code)
    if m:
        return m.group(1)
    m = re.fullmatch(r"KC_P(\d)", code)
    if m:
        return m.group(1)
    raise SystemExit(f"no label for {code}")


by_matrix = {}
for i, led in enumerate(leds):
    if "matrix" in led:
        by_matrix.setdefault(tuple(led["matrix"]), []).append(i)
keyless = [i for i, led in enumerate(leds) if "matrix" not in led]

out = []
for key, code in zip(keys, codes):
    m = tuple(key["matrix"])
    if code == "KC_BSLS":                      # not present on the ISO board
        continue
    rect = [key["x"], key["y"], key.get("w", 1), key.get("h", 1)]
    rects, key_leds = [rect], list(by_matrix.get(m, []))
    if code == "KC_LSFT":
        rect[2] = 1.25
    elif code == "KC_ENT":
        rects = [[13.5, 2.25, 1.5, 1], [13.75, 2.25, 1.25, 2]]    # overlapping, so they draw as one L shape
        key_leds += by_matrix.get((2, 13), [])
    elif code == "KC_SPC":
        key_leds += keyless
    out.append({"label": label(code), "rects": rects, "leds": sorted(key_leds)})

used = sorted(i for k in out for i in k["leds"])
assert used == list(range(len(leds))), "every LED must belong to exactly one key"
target = root / "app/QuackLight/layout.json"
target.write_text(json.dumps({"ledCount": len(leds), "keys": out}, ensure_ascii=False, indent=None, separators=(",", ":")).replace('},{', '},\n{'), encoding="utf-8", newline="\n")
print(f"{len(out)} keys, {len(leds)} LEDs -> {target}")
