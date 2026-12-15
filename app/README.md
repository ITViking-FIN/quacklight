# Tray app

`DuckyRgb` is a Windows tray tool (C#, WPF, .NET 10) for the keyboard running this project's QMK firmware.
Click the tray icon for the popup: lights on/off, colour wheel, brightness, and under "Advanced options"
the effect and its speed. The design it follows is in [`docs/ui-design.md`](../docs/ui-design.md).

- Changes are sent while you drag. When the popup closes, the lighting is saved in the keyboard.
- The app talks to the keyboard over VIA raw HID (`Keyboard.cs`), using the HidSharp library.
- Its own settings (last effect, whether "Advanced options" is open) are in `%AppData%\DuckyRgb\settings.json`.

Build and run:

    dotnet build app/DuckyRgb -c Release
    app\DuckyRgb\bin\Release\net10.0-windows\DuckyRgb.exe

`--show` opens the popup at start.

Install for daily use (so "Start with Windows" points at a stable place):

    dotnet publish app/DuckyRgb -c Release -o "%LOCALAPPDATA%\Programs\DuckyRgb"

Profiles: a profile is a complete lighting setup (effect, its settings, and the per-key colours), saved as
one JSON file in `%AppData%\DuckyRgb\profiles`. Save and apply them in the wide panel, or apply one from the
tray icon's right-click menu.
