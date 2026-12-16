using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace QuackLight;

/// <summary>
/// What .NET Framework 4.8 lacks compared with current .NET, kept in one place. The program targets the
/// framework that ships with Windows so that the download is a few hundred kilobytes instead of 66 MB.
/// </summary>
static class Compat
{
    /// <summary>HidSharp.dll travels inside the exe; hand it over when the runtime asks for it.</summary>
    [ModuleInitializer]
    internal static void LoadEmbeddedLibraries() => AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
    {
        if (new AssemblyName(e.Name).Name != "HidSharp") return null;
        using var stream = typeof(Compat).Assembly.GetManifestResourceStream("QuackLight.HidSharp.dll");
        if (stream is null) return null;
        var bytes = new byte[stream.Length];
        for (int read = 0; read < bytes.Length;) read += stream.Read(bytes, read, bytes.Length - read);
        return Assembly.Load(bytes);
    };

    /// <summary>Full path of the running exe.</summary>
    public static string ProcessPath => Assembly.GetEntryAssembly()!.Location;

    public static double Clamp(double value, double min, double max) => value < min ? min : value > max ? max : value;
    public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;

    public static IEnumerable<T[]> Chunk<T>(this IEnumerable<T> items, int size)
    {
        var chunk = new List<T>(size);
        foreach (var item in items)
        {
            chunk.Add(item);
            if (chunk.Count == size) { yield return chunk.ToArray(); chunk.Clear(); }
        }
        if (chunk.Count > 0) yield return chunk.ToArray();
    }

    /// <summary>Bytes from hex digits; throws FormatException for anything else.</summary>
    public static byte[] FromHex(string hex)
    {
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return bytes;
    }

    public static string Sha256Hex(byte[] data)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        return string.Concat(sha.ComputeHash(data).Select(b => b.ToString("X2")));
    }

    /// <summary>Moves a file over another one in a single step.</summary>
    public static void MoveOver(string from, string to)
    {
        if (File.Exists(to)) File.Replace(from, to, null); else File.Move(from, to);
    }
}

/// <summary>Keeps a property out of the JSON that is written. It is still read, so that old files keep working.</summary>
[AttributeUsage(AttributeTargets.Property)]
sealed class JsonIgnoreAttribute : Attribute { }

/// <summary>
/// Just enough JSON for the settings, the profiles and the key layout: plain classes with public
/// read-write properties of text, numbers, booleans, arrays, and text-to-text dictionaries.
/// Property names are matched without regard to case.
/// </summary>
static class Json
{
    public static T? Read<T>(string text)
    {
        int at = 0;
        object? value = Parse(text, ref at);
        SkipSpace(text, ref at);
        if (at != text.Length) throw new FormatException("text after the end of the JSON value");
        return (T?)Bind(value, typeof(T));
    }

    public static string Write(object value)
    {
        var text = new StringBuilder();
        Write(text, value, 0);
        return text.ToString();
    }

    static IEnumerable<PropertyInfo> Properties(Type type, bool writing = false) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetSetMethod() is not null && !(writing && p.GetCustomAttribute<JsonIgnoreAttribute>() is not null));

    // ---- text to values: Dictionary<string, object?>, List<object?>, string, double, bool, null ----

    static void SkipSpace(string s, ref int at)
    {
        while (at < s.Length && char.IsWhiteSpace(s[at])) at++;
    }

    static object? Parse(string s, ref int at)
    {
        SkipSpace(s, ref at);
        if (at >= s.Length) throw new FormatException("unexpected end of JSON");
        switch (s[at])
        {
            case '{':
            {
                var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                at++;
                SkipSpace(s, ref at);
                if (Take(s, ref at, '}')) return map;
                do
                {
                    SkipSpace(s, ref at);
                    string key = ParseString(s, ref at);
                    SkipSpace(s, ref at);
                    if (!Take(s, ref at, ':')) throw new FormatException("':' expected");
                    map[key] = Parse(s, ref at);
                    SkipSpace(s, ref at);
                } while (Take(s, ref at, ','));
                if (!Take(s, ref at, '}')) throw new FormatException("'}' expected");
                return map;
            }
            case '[':
            {
                var list = new List<object?>();
                at++;
                SkipSpace(s, ref at);
                if (Take(s, ref at, ']')) return list;
                do
                {
                    list.Add(Parse(s, ref at));
                    SkipSpace(s, ref at);
                } while (Take(s, ref at, ','));
                if (!Take(s, ref at, ']')) throw new FormatException("']' expected");
                return list;
            }
            case '"': return ParseString(s, ref at);
            default:
            {
                int start = at;
                while (at < s.Length && (char.IsLetterOrDigit(s[at]) || s[at] is '-' or '+' or '.')) at++;
                string word = s.Substring(start, at - start);
                return word switch
                {
                    "true" => true,
                    "false" => false,
                    "null" => null,
                    _ => double.Parse(word, NumberStyles.Float, CultureInfo.InvariantCulture),
                };
            }
        }
    }

    static bool Take(string s, ref int at, char c)
    {
        if (at >= s.Length || s[at] != c) return false;
        at++;
        return true;
    }

    static string ParseString(string s, ref int at)
    {
        if (!Take(s, ref at, '"')) throw new FormatException("'\"' expected");
        var text = new StringBuilder();
        while (true)
        {
            if (at >= s.Length) throw new FormatException("unfinished JSON text");
            char c = s[at++];
            if (c == '"') return text.ToString();
            if (c != '\\') { text.Append(c); continue; }
            if (at >= s.Length) throw new FormatException("unfinished JSON text");
            c = s[at++];
            switch (c)
            {
                case 'n': text.Append('\n'); break;
                case 't': text.Append('\t'); break;
                case 'r': text.Append('\r'); break;
                case 'b': text.Append('\b'); break;
                case 'f': text.Append('\f'); break;
                case 'u':
                    if (at + 4 > s.Length) throw new FormatException("unfinished JSON text");
                    text.Append((char)ushort.Parse(s.Substring(at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
                    at += 4;
                    break;
                default: text.Append(c); break;         // \" \\ \/
            }
        }
    }

    // ---- values to objects ----

    static object? Bind(object? value, Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (value is null) return null;
        if (type == typeof(string)) return value as string ?? throw new FormatException("text expected");
        if (type == typeof(bool)) return value is bool ? value : throw new FormatException("true or false expected");
        if (type.IsPrimitive)
            return value is double ? Convert.ChangeType(value, type, CultureInfo.InvariantCulture) : throw new FormatException("number expected");
        if (type.IsArray)
        {
            var list = value as List<object?> ?? throw new FormatException("list expected");
            var array = Array.CreateInstance(type.GetElementType()!, list.Count);
            for (int i = 0; i < list.Count; i++) array.SetValue(Bind(list[i], type.GetElementType()!), i);
            return array;
        }
        var map = value as Dictionary<string, object?> ?? throw new FormatException("object expected");
        object result = Activator.CreateInstance(type)!;
        if (result is IDictionary dictionary)
        {
            foreach (var pair in map) dictionary[pair.Key] = Bind(pair.Value, type.GetGenericArguments()[1]);
            return result;
        }
        foreach (var property in Properties(type))
            if (map.TryGetValue(property.Name, out var item) && Bind(item, property.PropertyType) is { } bound)
                property.SetValue(result, bound);
        return result;
    }

    // ---- objects to text ----

    static void Write(StringBuilder text, object? value, int depth)
    {
        switch (value)
        {
            case null: text.Append("null"); break;
            case string s: WriteString(text, s); break;
            case bool b: text.Append(b ? "true" : "false"); break;
            case IFormattable number when value.GetType().IsPrimitive: text.Append(number.ToString(null, CultureInfo.InvariantCulture)); break;
            case IDictionary map:
                WriteMembers(text, depth, '{', '}', map.Keys.Cast<string>().Select(key => ((string?)key, (object?)map[key])));
                break;
            case IEnumerable list:
                WriteMembers(text, depth, '[', ']', list.Cast<object?>().Select(item => ((string?)null, item)));
                break;
            default:
                WriteMembers(text, depth, '{', '}', Properties(value.GetType(), writing: true).Select(p => ((string?)p.Name, (object?)p.GetValue(value))));
                break;
        }
    }

    static void WriteMembers(StringBuilder text, int depth, char open, char close, IEnumerable<(string? name, object? value)> members)
    {
        text.Append(open);
        bool any = false;
        foreach (var (name, value) in members)
        {
            text.Append(any ? ",\n" : "\n").Append(' ', depth * 2 + 2);
            if (name is not null) { WriteString(text, name); text.Append(": "); }
            Write(text, value, depth + 1);
            any = true;
        }
        if (any) text.Append('\n').Append(' ', depth * 2);
        text.Append(close);
    }

    static void WriteString(StringBuilder text, string s)
    {
        text.Append('"');
        foreach (char c in s)
        {
            if (c is '"' or '\\') text.Append('\\').Append(c);
            else if (c < ' ') text.Append("\\u").Append(((int)c).ToString("X4"));
            else text.Append(c);
        }
        text.Append('"');
    }
}
