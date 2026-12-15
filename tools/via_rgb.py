"""Talk to the keyboard's QMK firmware over VIA raw HID and read or set the RGB Matrix lighting.

    via_rgb.py get
    via_rgb.py set [--effect N] [--brightness 0-255] [--hue 0-255] [--sat 0-255] [--speed 0-255] [--save]

Needs the `hidapi` package (pip install hidapi).
"""
import argparse
import sys

import hid

VID, PID = 0x3233, 0x2108
USAGE_PAGE, USAGE = 0xFF60, 0x61
REPORT = 32

GET_PROTOCOL_VERSION = 0x01
CUSTOM_SET_VALUE, CUSTOM_GET_VALUE, CUSTOM_SAVE = 0x07, 0x08, 0x09
CHANNEL_RGB_MATRIX = 3
BRIGHTNESS, EFFECT, SPEED, COLOR = 1, 2, 3, 4


def open_keyboard():
    for d in hid.enumerate(VID, PID):
        if d["usage_page"] == USAGE_PAGE and d["usage"] == USAGE:
            dev = hid.device()
            dev.open_path(d["path"])
            return dev
    sys.exit("keyboard's raw HID interface not found (is the QMK firmware with VIA running?)")


def request(dev, *payload):
    msg = bytes(payload) + bytes(REPORT - len(payload))
    dev.write(b"\x00" + msg)                 # leading 0 = report id
    reply = dev.read(REPORT, 1000)
    if not reply:
        sys.exit("no reply from the keyboard")
    return bytes(reply)


def get_state(dev):
    val = lambda vid: request(dev, CUSTOM_GET_VALUE, CHANNEL_RGB_MATRIX, vid)[3:5]
    hue, sat = val(COLOR)
    return {"brightness": val(BRIGHTNESS)[0], "effect": val(EFFECT)[0], "speed": val(SPEED)[0], "hue": hue, "sat": sat}


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("get")
    s = sub.add_parser("set")
    for name in ("effect", "brightness", "hue", "sat", "speed"):
        s.add_argument(f"--{name}", type=int)
    s.add_argument("--save", action="store_true", help="store in the keyboard so it survives a replug")
    args = ap.parse_args()

    dev = open_keyboard()
    try:
        ver = request(dev, GET_PROTOCOL_VERSION)
        print(f"VIA protocol version {ver[1] << 8 | ver[2]}")
        if args.cmd == "set":
            state = get_state(dev)
            if args.effect is not None:
                request(dev, CUSTOM_SET_VALUE, CHANNEL_RGB_MATRIX, EFFECT, args.effect)
            if args.brightness is not None:
                request(dev, CUSTOM_SET_VALUE, CHANNEL_RGB_MATRIX, BRIGHTNESS, args.brightness)
            if args.speed is not None:
                request(dev, CUSTOM_SET_VALUE, CHANNEL_RGB_MATRIX, SPEED, args.speed)
            if args.hue is not None or args.sat is not None:
                hue = state["hue"] if args.hue is None else args.hue
                sat = state["sat"] if args.sat is None else args.sat
                request(dev, CUSTOM_SET_VALUE, CHANNEL_RGB_MATRIX, COLOR, hue, sat)
            if args.save:
                request(dev, CUSTOM_SAVE, CHANNEL_RGB_MATRIX)
        print(get_state(dev))
    finally:
        dev.close()


if __name__ == "__main__":
    main()
