# Ducky One X Wireless: protocol notes

Notes from 2026-12-16. QuackLight uses this protocol since version 1.1, for colour, brightness, speed and effects
(`app/QuackLight/OneXKeyboard.cs`). Per-key colours are not used yet. Later sections correct earlier ones.

## Device

- USB `3233:0019`, product name "Ducky One X Wireless", Ducky's own firmware (no QMK or VIA).
- Interface 1 is the configuration channel: HID usage page `0x008C`, usage `0x01`, report id 0,
  64-byte input reports, output reports of the message's own length.
- Ducky's configurator is a web page (WebHID): <https://one-x.duckyhub.io>. USB only.

## How this was captured

In Chrome, on the configurator page, `HIDDevice.prototype.sendReport` was wrapped and an `inputreport`
listener added, both writing to a log. No driver or extra software. The wrapper has to be installed on
`one-x.duckyhub.io` itself; `duckyhub.io` redirects there and a page load drops it.

## Message format (as observed)

    66 <n> <command> <n-1 bytes of data> 0d 0a

`n` counts the command byte and the data. Replies use the same framing, padded with zeros to 64 bytes.

| Sent | Reply | Meaning (as far as seen) |
|---|---|---|
| `13 66` | `14 00 0d 0a 0f a2 11 "KB11C_DUCKY109_25_06_24"` | identify / firmware string |
| `15 00 05 <page>` (pages 0-5 seen) | `16 00 05 <page> ...` | reads a table, all zero on this keyboard |
| `84 66 55` | `81 66` | sent when the lighting page opens |
| `05 <index> 00` | `06 <effect> 01 <R> <G> <B> <brightness> <speed> 02 00` | read an effect's settings; index `66` is the active one |
| `08 <effect> 01 <R> <G> <B> <brightness> 00 66` | `0b 66` | set (seen for static, while dragging brightness) |
| `07 <effect> 01 <R> <G> <B> <brightness> <speed> 02 00 66` | `0b 66` | set, longer form (seen when choosing Rainbow) |
| (not captured) | `2a 07 <page 0-6> <R G B> x 18` | per-key colours, 18 keys per page |

- Brightness runs 0 to 9.
- Effect ids seen: `0d` static, `15` rainbow, `03` and `27` returned for list indexes `01` and `13`.
  The configurator lists: static, breathing, colour cycle, reactive, ripple, rainbow, analog reactive,
  custom, light off.

## Second capture: every effect chosen once in the configurator

Settings bytes after the effect id are `<variant> <R> <G> <B> <brightness> <speed> [<x> <direction>]`.

| List index (`05 <index> 00`) | Effect id | Effect (clicked top to bottom in the list, confirmed by the owner) |
|---|---|---|
| `06` | `0d` | static |
| `01` | `03` | breathing |
| `07` | `0f` | colour cycle |
| `0c` | `19` | reactive |
| `13` | `27` | ripple |
| not read | `15` | rainbow; last byte is the direction, 0 to 3 |
| `18` | `31` | analog reactive |

- Both `07` and `08` set an effect; the page uses `07` when an effect or option is chosen and `08` while a
  slider is dragged. A likely reading is "set and store" against "preview", not confirmed.
- `07 66` (no settings) was sent for "light off"; reply `0b 66`.
- Custom mode writes per-key colours:
  - `0c 66` then `0f 00 02 00` start it (replies `0d 00 01` and `10 00 01 ...`);
  - then eleven messages `11 00 0b <page 0-10> ...`, each acknowledged with `12 00 0b <page>`. The data is a
    run of five-byte entries `00 <key number> <R> <G> <B>`, eleven per message; the first message starts with
    a header (`00 55 04 03 00 00 6e`, where `6e` = 110 keys).
  - `0f 07 02 00` and `11 07 01 00 55 <n> 00 00 00 00` followed; meaning unknown.

## What the configurator's own script shows (third look)

Reading the page's JavaScript settled most of the guesses above. Corrections:

- `05 <index> 00` does not only read: it **selects** the effect with that index (firmware id minus 1, halved)
  and returns its stored values. Index `66` means "the one showing" and changes nothing. The firmware has 29
  effect slots (ids `01` to `39`, odd numbers); the configurator names only some of them.
- The values in a set command are `<effect> <speed> <R> <G> <B> <brightness> <flag>`: speed 0 (fast) to 9
  (slow), brightness 0 to 9, flag `08` = random colours (breathing, reactive, ripple, analog reactive).
  Rainbow (`15`) has nine values: `... <brightness> <palette> 02 <direction>`.
- Set command `08` is sent while dragging, `07` when a choice is made.
- "Light off" in the page sends a set command without values (`66 07 07 66`), which looks like an accident of
  its code. QuackLight uses brightness 0 for "off".
- The same protocol carries firmware-update commands (`a2`, `a5`, `e0`, `e6`, `ea`). QuackLight's driver
  (`app/QuackLight/OneXKeyboard.cs`) refuses to send anything but `05`, `07` and `08`.

## Open questions

- The exact header of the per-key write, and the `0f 07` / `11 07` messages after it.
- The difference between set commands `07` and `08`.
- Whether settings are stored at once or need a separate save command.
- Profiles (the page shows Profile 1 and Profile 2).
