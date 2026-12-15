"""List the RGB Matrix effects a QMK build contains, with the ids VIA uses for them.

    python3 list-effects.py <qmk_firmware dir> <keyboard dir, e.g. keyboards/ducky/one3/rgb>

Effect ids are positions in QMK's effect list, counting only the animations enabled in keyboard.json.
"""
import json
import re
import sys
from pathlib import Path

qmk, kb = Path(sys.argv[1]), Path(sys.argv[2])
info = json.loads((qmk / kb / "keyboard.json").read_text())
enabled = {k.upper() for k, v in info["rgb_matrix"].get("animations", {}).items() if v}
enabled.add("SOLID_COLOR")                     # always built in
anim = qmk / "quantum/rgb_matrix/animations"
order = re.findall(r'#include "(\w+\.h)"', (anim / "rgb_matrix_effects.inc").read_text())

n, seen = 1, set()
for header in order:
    for name in re.findall(r"^RGB_MATRIX_EFFECT\((\w+)\)", (anim / header).read_text(), re.M):
        if name in enabled:
            print(n, name)
            n += 1
        seen.add(name)
print("enabled but not found:", sorted(enabled - seen))
