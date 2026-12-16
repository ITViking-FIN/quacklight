# Tray app

`QuackLight` is a Windows tray tool (C#, WPF, .NET Framework 4.8) for the Ducky One 3 RGB running this project's QMK firmware and for the Ducky One X Wireless with its own firmware.
Click the tray icon for the popup: lights on/off, colour wheel, brightness, and under "Advanced options"
the effect and its speed. The design it follows is in [`docs/ui-design.md`](../docs/ui-design.md).

- Changes are sent while you drag. When the popup closes, the lighting is saved in the keyboard.
- `Keyboard.cs` holds what the keyboards have in common. `One3Keyboard.cs` talks VIA raw HID to the QMK firmware;
  `OneXKeyboard.cs` talks the protocol of Ducky's web configurator (see `docs/one-x-wireless.md`) and sends only its
  three lighting commands. Both use the HidSharp library. With more than one keyboard connected, the popup shows
  which one it controls; click the name to switch.
- Its own settings (last effect, whether "Advanced options" is open, lights following the displays, the
  profiles linked to apps) are in `%AppData%\QuackLight\settings.json`. Unexpected errors go to `error.log` there.

Build and run:

    dotnet build app/QuackLight -c Release
    app\QuackLight\bin\Release\net48\QuackLight.exe

`--show` opens the popup at start.

The program targets .NET Framework 4.8 because that is part of Windows, which keeps the download at about half a
megabyte; it is still written in current C# and built with the current .NET SDK. `Compat.cs` holds what the
older framework lacks, including a small JSON reader and writer, and loads HidSharp from inside the exe.

Install for daily use with the setup program (`tools/build-setup.ps1` builds `dist\QuackLightSetup.exe`); it is
the same program, which shows the wizard when its file name starts with `QuackLightSetup` or when started with
`--setup`. It installs to `%LocalAppData%\Programs\QuackLight`.

Profiles: a profile is a complete lighting setup (effect, its settings, and the per-key colours), saved as
one JSON file in `%AppData%\QuackLight\profiles`. Save and apply them in the wide panel, or apply one from the
tray icon's right-click menu.
