# Tray app

`QuackLight` is a Windows tray tool (C#, WPF, .NET Framework 4.8) for the keyboard running this project's QMK firmware.
Click the tray icon for the popup: lights on/off, colour wheel, brightness, and under "Advanced options"
the effect and its speed. The design it follows is in [`docs/ui-design.md`](../docs/ui-design.md).

- Changes are sent while you drag. When the popup closes, the lighting is saved in the keyboard.
- The app talks to the keyboard over VIA raw HID (`Keyboard.cs`), using the HidSharp library.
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
