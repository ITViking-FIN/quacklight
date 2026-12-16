# Tray popup: target design

Recorded 2026-12-15. This mock-up is the look the Windows tool should have. Source image:
[`design/tray-popup-mockup.png`](design/tray-popup-mockup.png).

![Tray popup mock-up](design/tray-popup-mockup.png)

## What it shows

A small flyout that opens above the notification area when the tray icon is clicked, with a pointer
(caret) at the bottom aimed at the icon.

| Area | Element | Behaviour |
|---|---|---|
| Header, left | Keyboard icon (purple outline) and the title (the mock-up says "RGB Keyboard"; the app says "QuackLight") | Static |
| Header, right | Pill toggle, "ON" with the knob to the right | Lights on or off |
| Header, far right | Gear icon, separated by a thin vertical line | Opens settings |
| Centre | Round colour wheel: hue around the rim, fading to white at the centre | Click or drag the ring-shaped handle to pick the colour; the handle is filled with the picked colour |
| Below the wheel | Sun icon, slider, percentage ("70%") | Brightness; the filled part of the track is purple |
| Footer | Chevron and "Advanced options", above a thin divider line | Expands the popup with further controls |

The tray icon is the same keyboard outline in the same purple.

## Visual style

- Dark panel, very dark blue-grey (about `#171A26`), large rounded corners (about 28 px at this scale), a
  faint lighter border and a soft shadow.
- Accent colour: violet (about `#8B5CF6`), used for the icon, the toggle, and the slider fill.
- Text: white for the title and the percentage, muted grey for "Advanced options". Segoe UI style.
- The colour wheel sits in a slightly recessed circular well.
- Generous padding; nothing but the essentials on the first view.

## Behaviour to build

- Changes apply live while dragging, without an Apply button.
- The popup closes when it loses focus, like the Windows volume flyout.
- The state shown (on/off, colour, brightness) is read from the keyboard when the popup opens.

## Advanced options (not designed yet)

Candidates: effect and speed, per-key painting, profiles, per-game profiles, saving to the keyboard so
the lighting survives without the PC.
