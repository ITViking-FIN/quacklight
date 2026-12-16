using System.IO;
using System.Text.Json;

namespace QuackLight;

/// <summary>A complete lighting setup: the effect with its settings, and the per-key colours.</summary>
public sealed class Profile
{
    public string Name { get; set; } = "";
    public byte Effect { get; set; }
    public byte Brightness { get; set; }
    public byte Hue { get; set; }
    public byte Sat { get; set; }
    public byte Speed { get; set; }
    public byte ScannerTail { get; set; } = 255;
    public byte ScannerReturn { get; set; } = 150;

    /// <summary>Per-key colours as hex, six digits (RRGGBB) per LED, in LED order.</summary>
    public string Leds { get; set; } = "";

    [System.Text.Json.Serialization.JsonIgnore]
    public LightState State => new(Effect, Brightness, Hue, Sat, Speed, ScannerTail, ScannerReturn);

    public static Profile From(string name, LightState s, IEnumerable<(byte r, byte g, byte b)> leds) => new()
    {
        Name = name, Effect = s.Effect, Brightness = s.Brightness, Hue = s.Hue, Sat = s.Sat, Speed = s.Speed,
        ScannerTail = s.ScannerTail, ScannerReturn = s.ScannerReturn,
        Leds = string.Concat(leds.Select(l => $"{l.r:X2}{l.g:X2}{l.b:X2}")),
    };

    public (byte r, byte g, byte b)[] LedColors()
    {
        var result = new (byte, byte, byte)[Leds.Length / 6];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = (Convert.ToByte(Leds.Substring(i * 6, 2), 16), Convert.ToByte(Leds.Substring(i * 6 + 2, 2), 16),
                         Convert.ToByte(Leds.Substring(i * 6 + 4, 2), 16));
        }
        return result;
    }
}

/// <summary>Profiles are kept as one JSON file each in %AppData%\QuackLight\profiles.</summary>
public static class ProfileStore
{
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuackLight", "profiles");

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static List<Profile> All()
    {
        var list = new List<Profile>();
        if (!Directory.Exists(Folder)) return list;
        foreach (var file in Directory.EnumerateFiles(Folder, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<Profile>(File.ReadAllText(file)) is { Name.Length: > 0 } p) list.Add(p);
            }
            catch (Exception) { /* skip a file that is not a profile */ }
        }
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return list;
    }

    /// <summary>Saves the profile; one with the same name is replaced.</summary>
    public static void Save(Profile profile)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(PathFor(profile.Name), JsonSerializer.Serialize(profile, Json));
    }

    public static void Delete(Profile profile)
    {
        var path = PathFor(profile.Name);
        if (File.Exists(path)) File.Delete(path);
    }

    /// <summary>Trims a typed name to something usable; empty if nothing is left.</summary>
    public static string CleanName(string name)
    {
        name = string.Join(" ", name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return name.Length > 32 ? name[..32].TrimEnd() : name;
    }

    static string PathFor(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string([.. name.Select(c => invalid.Contains(c) || c == '.' ? '_' : c)]);
        return Path.Combine(Folder, safe.ToLowerInvariant() + ".json");
    }
}
