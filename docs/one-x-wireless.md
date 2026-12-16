# Ducky One X Wireless: first look

Notes from 2026-12-16. Nothing here is used by QuackLight yet.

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

## Open questions

- The full list of effect ids, and what the `01` after the effect id and the trailing `02 00` mean.
- The command that writes per-key colours (only the keyboard's replies were captured).
- Whether settings are stored at once or need a separate save command.
- Profiles (the page shows Profile 1 and Profile 2).
