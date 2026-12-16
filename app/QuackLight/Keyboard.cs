using HidSharp;

namespace QuackLight;

/// <summary>Lighting state as the firmware stores it (all values 0-255).</summary>
public record struct LightState(byte Effect, byte Brightness, byte Hue, byte Sat, byte Speed, byte ScannerTail = 255, byte ScannerReturn = 150);

public record Effect(byte Id, string Name, bool UsesColor, string Group);

/// <summary>
/// Talks to the keyboard's QMK firmware over VIA raw HID (RGB Matrix channel).
/// Writes are queued and sent from a worker thread; while a slider or the colour wheel is
/// dragged only the newest value is sent.
/// </summary>
public sealed class Keyboard : IDisposable
{
    const int Vid = 0x3233, Pid = 0x2108;
    const uint RawHidUsage = 0xFF600061;          // usage page 0xFF60, usage 0x61
    const int Report = 32;
    const byte GetProtocolVersion = 0x01, SetValue = 0x07, GetValue = 0x08, Save = 0x09;
    const byte Channel = 3;                        // id_qmk_rgb_matrix_channel
    const byte IdBrightness = 1, IdEffect = 2, IdSpeed = 3, IdColor = 4;
    const byte CustomChannel = 0, IdScannerTail = 2, IdScannerReturn = 3, IdLedColors = 4, IdFillLeds = 5;   // this firmware's own settings (keymaps/nordic/keymap.c)
    public const byte ScannerEffect = 29, PerKeyEffect = 30;
    public const int LedCount = 114;

    /// <summary>Effects in display order. Ids are the firmware's (see tools/list-effects.py).</summary>
    public static readonly Effect[] Effects =
    [
        new(1, "Solid colour", true, "Static"),
        new(30, "Per-key colours", true, "Static"),          // custom
        new(2, "Letters / modifiers", true, "Static"),
        new(3, "Gradient vertical", true, "Static"),
        new(4, "Gradient horizontal", true, "Static"),
        new(5, "Breathing", true, "Breathing"),
        new(17, "Hue breathing", true, "Breathing"),
        new(8, "Colour cycle", false, "Rainbow"),
        new(9, "Rainbow wave", false, "Rainbow"),
        new(28, "Rainbow wave, reverse", false, "Rainbow"),   // custom
        new(10, "Rainbow vertical", false, "Rainbow"),
        new(11, "Rainbow chevron", false, "Rainbow"),
        new(12, "Rainbow outside-in", false, "Rainbow"),
        new(14, "Rainbow beacon", false, "Rainbow"),
        new(15, "Rainbow pinwheels", false, "Rainbow"),
        new(26, "Pinwheel blades", false, "Rainbow"),      // custom effect, keymaps/nordic/rgb_matrix_user.inc
        new(6, "Band, saturation", true, "Wave"),
        new(7, "Sweep right", true, "Wave"),
        new(27, "Sweep left", true, "Wave"),                  // custom
        new(29, "Scanner", true, "Wave"),                     // custom
        new(13, "Dual beacon", true, "Wave"),
        new(16, "Raindrops", true, "Rain"),
        new(18, "Pixel rain", false, "Rain"),
        new(20, "Reactive simple", true, "Reactive"),
        new(21, "Reactive", true, "Reactive"),
        new(22, "Reactive wide", true, "Reactive"),
        new(19, "Typing heatmap", false, "Reactive"),
        new(25, "Solid ripple", true, "Ripple"),
        new(23, "Rainbow ripple", false, "Ripple"),
        new(24, "Rainbow multi-ripple", false, "Ripple"),
    ];

    readonly object _gate = new();
    readonly AutoResetEvent _wake = new(false);
    readonly Thread _worker;
    HidStream? _stream;
    LightState? _pending;
    LightState? _sent;             // what the keyboard is known to have; null = unknown, send everything
    bool _saveRequested, _stop;
    readonly Dictionary<int, (byte r, byte g, byte b)> _pendingLeds = [];
    (byte r, byte g, byte b)? _pendingFill;

    public Keyboard()
    {
        _worker = new Thread(Work) { IsBackground = true, Name = "keyboard" };
        _worker.Start();
    }

    /// <summary>
    /// Runs a request sequence under the lock. A handle that went stale (replug, sleep) only shows when
    /// it is used, so a failure closes it and the sequence is tried once more on a fresh one.
    /// Returns null when the keyboard is not there or does not answer.
    /// </summary>
    T? Try<T>(Func<T> requests) where T : struct
    {
        lock (_gate)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (!EnsureOpen()) return null;
                    Drain();
                    return requests();
                }
                catch (Exception) { Close(); }
            }
            return null;
        }
    }

    /// <summary>
    /// Throws away replies that are already waiting: Windows also queues the replies to other programs'
    /// requests here, and an old one that happens to match would be taken for the answer to a new request.
    /// </summary>
    void Drain()
    {
        _stream!.ReadTimeout = 1;
        try { for (int i = 0; i < 64; i++) _stream.Read(); }
        catch (TimeoutException) { }
        finally { _stream.ReadTimeout = 1000; }
    }

    /// <summary>Reads the current state, or null when the keyboard is not there or does not answer.</summary>
    public LightState? Read() => Try(() =>
    {
        byte b = Get(IdBrightness)[0], e = Get(IdEffect)[0], s = Get(IdSpeed)[0];
        var c = Get(IdColor);
        var tail = Request(GetValue, CustomChannel, IdScannerTail);
        var ret = Request(GetValue, CustomChannel, IdScannerReturn);
        var state = new LightState(e, b, c[0], c[1], s, tail[0] == GetValue ? tail[3] : (byte)255, ret[0] == GetValue ? ret[3] : (byte)150);
        _sent = state;
        return state;
    });

    /// <summary>Switches the lights off without storing that. Returns the effect that was showing, or 0 if they were off already or the keyboard is not there.</summary>
    public byte LightsOut()
    {
        byte was = 0;       // kept across the retry: if only the reply to "off" was lost, the second try reads 0
        return Try(() =>
        {
            byte effect = Get(IdEffect)[0];
            if (effect != 0) { was = effect; Set(IdEffect, 0); }
            _sent = null;
            return was;
        }) ?? was;
    }

    /// <summary>Brings back the effect that LightsOut switched off. False when the keyboard did not answer.</summary>
    public bool LightsBack(byte effect) => Try(() =>
    {
        if (effect != 0 && Get(IdEffect)[0] == 0) Set(IdEffect, effect);
        _sent = null;
        return true;
    }) ?? false;

    /// <summary>Reads the per-key colours (r, g, b per LED), or null when that fails.</summary>
    public (byte r, byte g, byte b)[]? ReadLeds(int count)
    {
        var leds = new (byte, byte, byte)[count];
        return Try(() =>
        {
            for (int first = 0; first < count; first += 9)
            {
                int n = Math.Min(9, count - first);
                var reply = Request(GetValue, CustomChannel, IdLedColors, (byte)first, (byte)n);
                if (reply[0] != GetValue) return false;             // firmware without per-key colours
                for (int i = 0; i < n; i++) leds[first + i] = (reply[5 + i * 3], reply[6 + i * 3], reply[7 + i * 3]);
            }
            return true;
        }) == true ? leds : null;
    }

    /// <summary>Queues colours for single LEDs.</summary>
    public void SetLeds(IEnumerable<int> leds, byte r, byte g, byte b)
    {
        lock (_gate) foreach (int led in leds) _pendingLeds[led] = (r, g, b);
        _wake.Set();
    }

    /// <summary>Queues one colour for all LEDs.</summary>
    public void FillLeds(byte r, byte g, byte b)
    {
        lock (_gate) { _pendingLeds.Clear(); _pendingFill = (r, g, b); }
        _wake.Set();
    }

    /// <summary>Queues a state to send. Only the newest queued state is sent.</summary>
    /// <param name="all">Send every value, not only what differs from what was sent last: for when the
    /// lighting may have been changed on the keyboard itself (Fn keys) since.</param>
    public void Apply(LightState state, bool all = false)
    {
        lock (_gate) { _pending = state; if (all) _sent = null; }
        _wake.Set();
    }

    /// <summary>Stores the current lighting in the keyboard so it survives a replug.</summary>
    public void SaveToKeyboard()
    {
        lock (_gate) _saveRequested = true;
        _wake.Set();
    }

    void Work()
    {
        while (true)
        {
            _wake.WaitOne();
            if (_stop) return;
            while (true)
            {
                LightState? next; bool save;
                (byte r, byte g, byte b)? fill; KeyValuePair<int, (byte r, byte g, byte b)>[] leds;
                lock (_gate)
                {
                    next = _pending; _pending = null; save = _saveRequested; _saveRequested = false;
                    fill = _pendingFill; _pendingFill = null; leds = [.. _pendingLeds]; _pendingLeds.Clear();
                }
                if (next is null && !save && fill is null && leds.Length == 0) break;
                lock (_gate)
                {
                    // as in Try: a stale handle fails on first use, so try once more on a fresh one
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        try
                        {
                            if (!EnsureOpen()) break;
                            if (next is { } n)
                            {
                                // only what differs from what the keyboard is known to have
                                if (_sent?.Effect != n.Effect) Set(IdEffect, n.Effect);
                                if (_sent?.Brightness != n.Brightness) Set(IdBrightness, n.Brightness);
                                if (_sent?.Speed != n.Speed) Set(IdSpeed, n.Speed);
                                if (_sent?.Hue != n.Hue || _sent?.Sat != n.Sat) Set(IdColor, n.Hue, n.Sat);
                                if (_sent?.ScannerTail != n.ScannerTail) Request(SetValue, CustomChannel, IdScannerTail, n.ScannerTail);
                                if (_sent?.ScannerReturn != n.ScannerReturn) Request(SetValue, CustomChannel, IdScannerReturn, n.ScannerReturn);
                                _sent = n;
                            }
                            if (fill is { } f) Request(SetValue, CustomChannel, IdFillLeds, f.r, f.g, f.b);
                            foreach (var chunk in leds.Chunk(7))
                            {
                                byte[] packet = [SetValue, CustomChannel, IdLedColors, (byte)chunk.Length,
                                    .. chunk.SelectMany(l => new[] { (byte)l.Key, l.Value.r, l.Value.g, l.Value.b })];
                                Request(packet);
                            }
                            if (save) { Request(Save, Channel); Request(Save, CustomChannel); }
                            break;
                        }
                        catch (Exception) { Close(); }
                    }
                }
            }
        }
    }

    bool EnsureOpen()
    {
        if (_stream is not null) return true;
        foreach (var dev in DeviceList.Local.GetHidDevices(Vid, Pid))
        {
            try
            {
                if (dev.GetMaxOutputReportLength() != Report + 1) continue;
                bool raw = dev.GetReportDescriptor().DeviceItems
                    .Any(i => i.Usages.GetAllValues().Contains(RawHidUsage));
                if (!raw || !dev.TryOpen(out var s)) continue;
                s.ReadTimeout = 1000;
                s.WriteTimeout = 1000;
                _stream = s;
                Request(GetProtocolVersion);       // throws if this is not a VIA device
                return true;
            }
            catch (Exception) { Close(); }
        }
        return false;
    }

    byte[] Get(byte id) => Request(GetValue, Channel, id).Skip(3).Take(2).ToArray();

    void Set(byte id, params byte[] data) => Request([SetValue, Channel, id, .. data]);

    byte[] Request(params byte[] payload)
    {
        var buf = new byte[Report + 1];           // byte 0 is the report id
        payload.CopyTo(buf, 1);
        _stream!.Write(buf);
        // Windows hands every program that has the keyboard open a copy of every reply, so replies to
        // another program's requests (VIA, a script) turn up here too. Take only the reply that repeats
        // this request's first bytes, and drop the others.
        // A get or set repeats command, channel and value id (a get of LED colours also its range);
        // firmware that does not know the request answers with 0xFF as the first byte.
        int echoed = payload[0] is SetValue or GetValue ? Math.Min(payload.Length, payload[0] == GetValue ? 5 : 3)
                   : payload[0] == Save ? Math.Min(2, payload.Length) : 1;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 1000)
        {
            var reply = _stream.Read().Skip(1).ToArray();
            if ((reply[0] == payload[0] || reply[0] == 0xFF) && reply.Skip(1).Take(echoed - 1).SequenceEqual(payload.Skip(1).Take(echoed - 1))) return reply;
        }
        throw new TimeoutException("the keyboard did not answer");
    }

    void Close()
    {
        try { _stream?.Dispose(); } catch (Exception) { }
        _stream = null;
        _sent = null;                  // a replugged keyboard is back at what it has stored
    }

    public void Dispose()
    {
        _stop = true;
        _wake.Set();
        lock (_gate) Close();
    }
}
