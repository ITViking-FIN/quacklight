namespace QuackLight;

/// <summary>A complete lighting setup: the effect with its settings, and the per-key colours.</summary>
public sealed class Profile
{
    public string Name { get; set; } = "";
    /// <summary>The keyboard model this profile is for (Keyboard.Id); effects and key colours differ between models.</summary>
    public string Keyboard { get; set; } = "one3";
    public byte Effect { get; set; }
    public byte Brightness { get; set; }
    public byte Hue { get; set; }
    public byte Sat { get; set; }
    public byte Speed { get; set; }
    public byte ScannerTail { get; set; } = 255;
    public byte ScannerReturn { get; set; } = 150;
    /// <summary>Seconds per constellation of the "Twinkle stars" effect.</summary>
    public byte StarInterval { get; set; } = 15;

    /// <summary>Per-key colours as hex, six digits (RRGGBB) per LED, in LED order.</summary>
    public string Leds { get; set; } = "";

    [JsonIgnore]
    public LightState State => new(Effect, Brightness, Hue, Sat, Speed, ScannerTail, ScannerReturn, StarInterval);

    public static Profile From(string name, Keyboard keyboard, LightState s, IEnumerable<(byte r, byte g, byte b)> leds) => new()
    {
        Name = name, Keyboard = keyboard.Id, Effect = s.Effect, Brightness = s.Brightness, Hue = s.Hue, Sat = s.Sat, Speed = s.Speed,
        ScannerTail = s.ScannerTail, ScannerReturn = s.ScannerReturn, StarInterval = s.StarInterval,
        Leds = string.Concat(leds.Select(l => $"{l.r:X2}{l.g:X2}{l.b:X2}")),
    };

    /// <summary>The file this profile was loaded from (its name need not match the profile's name).</summary>
    [JsonIgnore]
    public string? SourceFile { get; set; }

    /// <summary>The per-key colours; none if the text is not valid (a hand-edited file).</summary>
    public (byte r, byte g, byte b)[] LedColors()
    {
        try
        {
            byte[] rgb = Compat.FromHex((Leds ?? "").Substring(0, (Leds ?? "").Length / 6 * 6));
            return [.. rgb.Chunk(3).Select(c => (c[0], c[1], c[2]))];
        }
        catch (FormatException) { return []; }
    }
}

/// <summary>Profiles are kept as one JSON file each in %AppData%\QuackLight\profiles.</summary>
public static class ProfileStore
{
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuackLight", "profiles");

    public static List<Profile> All()
    {
        var list = new List<Profile>();
        if (!Directory.Exists(Folder)) return list;
        foreach (var file in Directory.EnumerateFiles(Folder, "*.json"))
        {
            try
            {
                if (Json.Read<Profile>(File.ReadAllText(file)) is { Name.Length: > 0 } p) { p.SourceFile = file; list.Add(p); }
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
        File.WriteAllText(PathFor(profile.Name), Json.Write(profile));
    }

    public static void Delete(Profile profile)
    {
        var path = profile.SourceFile ?? PathFor(profile.Name);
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
