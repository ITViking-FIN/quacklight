using Microsoft.Win32;

namespace QuackLight;

/// <summary>The few things the app remembers itself; the lighting itself lives in the keyboard.</summary>
public sealed class Settings
{
    static readonly object SaveGate = new();
    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuackLight", "settings.json");

    /// <summary>Per keyboard (Keyboard.Id): effect to return to when the lights are switched back on.</summary>
    public Dictionary<string, byte> LastEffects { get; set; } = [];

    /// <summary>The keyboard the popup showed last.</summary>
    public string Keyboard { get; set; } = "";

    // settings files from before version 1.1 have these two for the One 3; Load moves them into the dictionaries
    [JsonIgnore] public byte LastEffect { get; set; }
    [JsonIgnore] public byte PowerOffEffect { get; set; }
    public bool AdvancedOpen { get; set; }

    /// <summary>Switch the keyboard lights off while the displays are off or the PC sleeps.</summary>
    public bool FollowDisplay { get; set; } = true;

    /// <summary>Per keyboard: effect to restore after the app switched the lights off for the display.</summary>
    public Dictionary<string, byte> PowerOffEffects { get; set; } = [];

    /// <summary>Process name (without ".exe") to profile name: applied while that app is in front.</summary>
    public Dictionary<string, string> AppProfiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The lights of some keyboard are off for the display right now.</summary>
    public bool LightsAreOut => PowerOffEffects.Count > 0;

    public static Settings Load()
    {
        try
        {
            var settings = Json.Read<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
            // the file may say null, and a loaded dictionary has lost its case-insensitive comparison
            var links = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var link in settings.AppProfiles ?? []) links[link.Key] = link.Value;
            settings.AppProfiles = links;
            settings.LastEffects ??= [];
            settings.PowerOffEffects ??= [];
            if (settings.LastEffect != 0 && !settings.LastEffects.ContainsKey("one3")) settings.LastEffects["one3"] = settings.LastEffect;
            if (settings.PowerOffEffect != 0 && !settings.PowerOffEffects.ContainsKey("one3")) settings.PowerOffEffects["one3"] = settings.PowerOffEffect;
            settings.LastEffect = settings.PowerOffEffect = 0;
            return settings;
        }
        catch (Exception) { return new Settings(); }
    }

    /// <summary>Appends an unexpected error to error.log next to the settings.</summary>
    public static void LogError(Exception error)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.AppendAllText(Path.Combine(Path.GetDirectoryName(FilePath)!, "error.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {error}\n\n");
        }
        catch (Exception) { }
    }

    public void Save()
    {
        lock (SaveGate)     // called from the UI thread and from power events
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                // written beside the file and then moved over it, so a crash cannot leave half a file
                File.WriteAllText(FilePath + ".new", Json.Write(this));
                Compat.MoveOver(FilePath + ".new", FilePath);
            }
            catch (Exception) { /* not worth interrupting the user for */ }
        }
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
        if (enabled) key.SetValue(Name, $"\"{exe ?? Compat.ProcessPath}\"");
        else key.DeleteValue(Name, throwOnMissingValue: false);
    }
}
