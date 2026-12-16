using System.Text.Json;
using Microsoft.Win32;

namespace QuackLight;

/// <summary>The few things the app remembers itself; the lighting itself lives in the keyboard.</summary>
public sealed class Settings
{
    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuackLight", "settings.json");

    /// <summary>Effect to return to when the lights are switched back on.</summary>
    public byte LastEffect { get; set; } = 1;
    public bool AdvancedOpen { get; set; }

    /// <summary>Switch the keyboard lights off while the displays are off or the PC sleeps.</summary>
    public bool FollowDisplay { get; set; } = true;

    /// <summary>Effect to restore after the app switched the lights off for the display; 0 = nothing to restore.</summary>
    public byte PowerOffEffect { get; set; }

    /// <summary>Process name (without ".exe") to profile name: applied while that app is in front.</summary>
    public Dictionary<string, string> AppProfiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings(); }
        catch (Exception) { return new Settings(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { /* not worth interrupting the user for */ }
    }
}

/// <summary>"Start with Windows" through the current user's Run key.</summary>
public static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "QuackLight";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string;
        }
    }

    /// <summary>Starts this program with Windows, or the given one (the wizard registers the installed copy).</summary>
    public static void Set(bool enabled, string? exe = null)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(Name, $"\"{exe ?? Environment.ProcessPath}\"");
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }
}
