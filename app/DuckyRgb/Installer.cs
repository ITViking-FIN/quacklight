using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using HidSharp;
using Microsoft.Win32;

namespace DuckyRgb;

public enum KeyboardKind { None, Stock, Qmk, Bootloader, OtherModel }

/// <summary>What is plugged in, as far as the wizard can tell from USB.</summary>
public record KeyboardSeen(KeyboardKind Kind, string Detail = "");

/// <summary>Everything the wizard does outside its window: finding the keyboard, installing and removing the app.</summary>
public static class Installer
{
    public const string ProductName = "RGB Keyboard for Ducky One 3";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DuckyRgb";

    public static readonly string InstallDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "DuckyRgb");
    public static readonly string InstalledExe = Path.Combine(InstallDir, "DuckyRgb.exe");
    static readonly string Shortcut = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), "RGB Keyboard.lnk");

    const int DuckyVid = 0x3233, QmkPid = 0x2108, One3RgbPid = 0x1311;
    /// <summary>Other One 3 models (Ducky's firmware). This project's firmware is not for them.</summary>
    static readonly Dictionary<int, string> OtherModels = new()
    {
        [0x1011] = "One 3 (non-RGB)", [0x8011] = "One 3 TKL", [0x8311] = "One 3 TKL RGB", [0x5311] = "One 3 SF RGB", [0x6311] = "One 3 Mini RGB",
    };

    /// <summary>The firmware image built into this program, or null if it was built without one.</summary>
    public static byte[]? Firmware()
    {
        using var stream = typeof(Installer).Assembly.GetManifestResourceStream("DuckyRgb.firmware.bin");
        if (stream is null) return null;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    public static string FirmwareId(byte[] image) => Convert.ToHexString(SHA256.HashData(image))[..12].ToLowerInvariant();

    public static KeyboardSeen Detect()
    {
        if (Isp.Find() is not null) return new(KeyboardKind.Bootloader);
        foreach (var dev in DeviceList.Local.GetHidDevices(DuckyVid))
        {
            if (dev.ProductID == QmkPid) return new(KeyboardKind.Qmk);
            if (dev.ProductID == One3RgbPid)
            {
                string version = "";
                try { version = dev.GetSerialNumber() ?? ""; } catch (Exception) { }      // e.g. "DK-V1.16-251110"
                return new(KeyboardKind.Stock, version.Length >= 8 && version.StartsWith("DK-") ? version[3..8] : "");
            }
            if (OtherModels.TryGetValue(dev.ProductID, out string? model)) return new(KeyboardKind.OtherModel, model);
        }
        return new(KeyboardKind.None);
    }

    /// <summary>Copies this program to its install folder and registers it. Returns the installed exe.</summary>
    public static string InstallApp(bool startWithWindows)
    {
        StopRunningCopies();
        string self = Environment.ProcessPath ?? throw new InvalidOperationException("cannot find this program's file");
        string sourceDir = Path.GetDirectoryName(self)!;
        Directory.CreateDirectory(InstallDir);

        if (!Path.GetFullPath(sourceDir).Equals(Path.GetFullPath(InstallDir), StringComparison.OrdinalIgnoreCase))
        {
            foreach (string old in Directory.GetFiles(InstallDir)) File.Delete(old);
            if (File.Exists(Path.Combine(sourceDir, "DuckyRgb.dll")))
            {
                // a development build: the program is several files
                foreach (string file in Directory.GetFiles(sourceDir)) File.Copy(file, Path.Combine(InstallDir, Path.GetFileName(file)), true);
            }
            else
            {
                File.Copy(self, InstalledExe, true);     // the released single-file program
            }
        }

        CreateShortcut();
        using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            key.SetValue("DisplayName", ProductName);
            key.SetValue("DisplayVersion", typeof(Installer).Assembly.GetName().Version?.ToString(3) ?? "");
            key.SetValue("Publisher", "ITViking-FIN (open source, not affiliated with Ducky)");
            key.SetValue("InstallLocation", InstallDir);
            key.SetValue("DisplayIcon", InstalledExe);
            key.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        using (var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
        {
            if (startWithWindows) run.SetValue("DuckyRgb", $"\"{InstalledExe}\"");
            else run.DeleteValue("DuckyRgb", false);
        }
        return InstalledExe;
    }

    /// <summary>Removes the app from this PC. The keyboard and its firmware are not touched.</summary>
    public static void Uninstall()
    {
        var answer = System.Windows.MessageBox.Show(
            $"Remove {ProductName} from this PC?\n\nThe keyboard keeps its firmware and the lighting stored in it. " +
            "Saved profiles are kept in your AppData folder.", ProductName,
            System.Windows.MessageBoxButton.OKCancel, System.Windows.MessageBoxImage.Question);
        if (answer != System.Windows.MessageBoxResult.OK) return;

        StopRunningCopies();
        Autostart.Set(false);
        try { File.Delete(Shortcut); } catch (Exception) { }
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        // this program cannot delete its own running file: a short-lived command prompt does it afterwards
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{InstallDir}\"")
        {
            CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath(),
        });
    }

    static void StopRunningCopies()
    {
        int me = Environment.ProcessId;
        foreach (var p in Process.GetProcessesByName("DuckyRgb"))
        {
            try { if (p.Id != me) { p.Kill(); p.WaitForExit(5000); } }
            catch (Exception) { }
            finally { p.Dispose(); }
        }
    }

    static void CreateShortcut()
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null) return;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic link = shell.CreateShortcut(Shortcut);
            link.TargetPath = InstalledExe;
            link.WorkingDirectory = InstallDir;
            link.Description = "RGB Keyboard";
            link.Save();
        }
        catch (Exception) { /* a missing shortcut is not worth failing the install for */ }
    }

    /// <summary>
    /// Test run of the update path that writes nothing: restart the keyboard into its bootloader,
    /// read the chip's identity, run the wizard's checks, and start the firmware again.
    /// </summary>
    public static string ProbeBootloader()
    {
        var log = new StringBuilder();
        try
        {
            log.AppendLine($"before: {Detect()}");
            using (var keyboard = new Keyboard()) log.AppendLine($"jump request sent: {keyboard.JumpToBootloader()}");
            log.AppendLine($"bootloader appeared: {WaitFor(k => k.Kind == KeyboardKind.Bootloader, 10)}");
            using (var isp = Isp.Open())
            {
                if (isp is null) { log.AppendLine("could not open the bootloader"); return log.ToString(); }
                var chip = isp.Identify();
                log.AppendLine($"chip: {chip}  (pdid 0x{chip.Pdid:X8}, config0 0x{chip.Config0:X8}, config1 0x{chip.Config1:X8})");
                var image = Firmware();
                log.AppendLine(image is null ? "no firmware built in" : $"firmware built in: {image.Length} bytes, id {FirmwareId(image)}");
                var problems = image is null ? [] : Isp.Problems(chip, image);
                log.AppendLine(problems.Count == 0 ? "checks: all passed" : "checks: " + string.Join(" | ", problems));
                isp.RunFirmware();
            }
            log.AppendLine($"firmware came back: {WaitFor(k => k.Kind == KeyboardKind.Qmk, 15)}");
        }
        catch (Exception ex) { log.AppendLine($"error: {ex.GetType().Name}: {ex.Message}"); }
        return log.ToString();
    }

    public static bool WaitFor(Func<KeyboardSeen, bool> condition, int seconds)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            if (condition(Detect())) return true;
            Thread.Sleep(250);
        }
        return false;
    }
}
