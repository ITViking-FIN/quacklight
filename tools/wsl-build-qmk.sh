#!/bin/bash
# Run as the normal user inside WSL Debian.
# Fetches the Ducky One 3 RGB QMK port (qmk/qmk_firmware#26499), moves ChibiOS-Contrib to the
# commit that has the NUC126 HAL, and builds keymap $1 (default: default) of keyboard $2.
set -euo pipefail
KEYMAP="${1:-default}"
KEYBOARD="${2:-ducky/one3/rgb}"
# this project's fork of doombadroid's port (https://github.com/doombadroid/qmk_firmware); the commit is tagged quacklight-1.0a there
PORT_REPO=https://github.com/ITViking-FIN/qmk_firmware
PORT_COMMIT=1f95dfdf014c20c0e7cd174b18c5adec09d71b01
CONTRIB_COMMIT=37c06f92dc3bcfd8bea652c22566e8998b1e5beb
WORK="$HOME/ducky"
REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"     # this repository, wherever it is checked out
OUT_WIN="$REPO/build"

mkdir -p "$WORK" "$OUT_WIN"
cd "$WORK"
if [ ! -d qmk_firmware/.git ]; then
    git clone --filter=blob:none --no-checkout "$PORT_REPO" qmk_firmware
fi
cd qmk_firmware
if [ "$(git rev-parse HEAD 2>/dev/null || true)" != "$PORT_COMMIT" ]; then
    git fetch -q origin "$PORT_COMMIT"
    git checkout -q "$PORT_COMMIT"
fi
git submodule update --init --recursive --filter=blob:none -q
(
    cd lib/chibios-contrib
    if ! git merge-base --is-ancestor "$CONTRIB_COMMIT" HEAD 2>/dev/null; then
        git fetch -q https://github.com/ChibiOS/ChibiOS-Contrib "$CONTRIB_COMMIT" || \
            git fetch -q https://github.com/ChibiOS/ChibiOS-Contrib
        git checkout -q "$CONTRIB_COMMIT"
    fi
    echo "chibios-contrib at $(git rev-parse --short HEAD)"
)

# our keyboard files replace the port's
cp -r "$REPO/firmware/qmk/keyboards/." keyboards/

if [ ! -x "$WORK/venv/bin/qmk" ]; then
    python3 -m venv "$WORK/venv"
    "$WORK/venv/bin/pip" install -q --upgrade pip
    "$WORK/venv/bin/pip" install -q qmk
    "$WORK/venv/bin/pip" install -q -r requirements.txt
fi
export PATH="$WORK/venv/bin:$PATH"

make -j"$(nproc)" "$KEYBOARD:$KEYMAP" SKIP_GIT=yes 2>&1 | tail -25
BIN="$(echo "$KEYBOARD" | tr / _)_$KEYMAP.bin"
ls -l "$BIN"
sha256sum "$BIN"
cp "$BIN" "$OUT_WIN/"
echo "copied to $OUT_WIN/$BIN"
