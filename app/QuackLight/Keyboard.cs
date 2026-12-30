using HidSharp;

namespace QuackLight;

/// <summary>Lighting state as the One 3's firmware stores it (all values 0-255); other keyboards are mapped to it.</summary>
public record struct LightState(byte Effect, byte Brightness, byte Hue, byte Sat, byte Speed, byte ScannerTail = 255, byte ScannerReturn = 150, byte StarInterval = 15);

/// <param name="Look">Id of the One 3 effect whose preview picture fits, when the id itself is another keyboard's.</param>
public record Effect(byte Id, string Name, bool UsesColor, string Group, byte Look = 0);

/// <summary>
/// A keyboard whose lighting this program controls. What is common is here: writes are queued and sent
/// from a worker thread, and while a slider or the colour wheel is dragged only the newest value is sent.
/// How a model is found and spoken to is in its own class (One3Keyboard, OneXKeyboard).
/// </summary>
public abstract class Keyboard : IDisposable
{
    /// <summary>Short fixed name used in the settings and in profiles.</summary>
    public abstract string Id { get; }
    public abstract string Name { get; }
    /// <summary>Effects in display order.</summary>
    public abstract Effect[] Effects { get; }
    /// <summary>Number of LEDs that can be coloured one by one; 0 if this is not supported.</summary>
    public virtual int LedCount => 0;
    /// <summary>True for effects that show the colours painted per key.</summary>
    public virtual bool ShowsKeyColors(byte effect) => false;
    public virtual byte ScannerEffect => 0;
    public virtual byte StarsEffect => 0;

    readonly object _gate = new();
    readonly AutoResetEvent _wake = new(false);
    readonly Thread _worker;
    protected HidStream? Stream;
    LightState? _pending;
    protected LightState? Sent;    // what the keyboard is known to have; null = unknown, send everything
    bool _saveRequested, _stop;
    readonly Dictionary<int, (byte r, byte g, byte b)> _pendingLeds = [];
    (byte r, byte g, byte b)? _pendingFill;

    protected Keyboard()
    {
        _worker = new Thread(Work) { IsBackground = true, Name = "keyboard" };
        _worker.Start();
    }

    // ---- what each model supplies; all of it runs under the lock with the device open ----

    /// <summary>Finds the keyboard and opens Stream. False when it is not connected.</summary>
    protected abstract bool Open();
    protected abstract LightState ReadState();
    /// <summary>Sends a state; "sent" is what the keyboard already has, if known.</summary>
    protected abstract void SendState(LightState next, LightState? sent);
    /// <summary>Stores the lighting in the keyboard.</summary>
    protected abstract void Store();
    /// <summary>Switches the lights off without storing that; returns the effect that was showing, 0 if none.</summary>
    protected abstract byte SwitchOff();
    protected abstract void SwitchOn(byte effect);
    protected virtual bool ReadLedColors((byte r, byte g, byte b)[] into) => false;
    protected virtual void SendFill(byte r, byte g, byte b) { }
    protected virtual void SendLeds(KeyValuePair<int, (byte r, byte g, byte b)>[] leds) { }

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

    bool EnsureOpen()
    {
        if (Stream is not null) return true;
        try { if (Open()) return true; } catch (Exception) { }
        Close();
        return false;
    }

    /// <summary>
    /// Throws away replies that are already waiting: Windows also queues the replies to other programs'
    /// requests here, and an old one that happens to match would be taken for the answer to a new request.
    /// </summary>
    void Drain()
    {
        Stream!.ReadTimeout = 1;
        try { for (int i = 0; i < 64; i++) Stream.Read(); }
        catch (TimeoutException) { }
        finally { Stream.ReadTimeout = 1000; }
    }

    /// <summary>Reads the current state, or null when the keyboard is not there or does not answer.</summary>
    public LightState? Read() => Try(() =>
    {
        var state = ReadState();
        Sent = state;
        return state;
    });

    /// <summary>Switches the lights off without storing that. Returns the effect that was showing, or 0 if they were off already or the keyboard is not there.</summary>
    public byte LightsOut()
    {
        byte was = 0;       // kept across the retry: if only the reply to "off" was lost, the second try reads 0
        return Try(() =>
        {
            byte effect = SwitchOff();
            if (effect != 0) was = effect;
            Sent = null;
            return was;
        }) ?? was;
    }

    /// <summary>Brings back the effect that LightsOut switched off. False when the keyboard did not answer.</summary>
    public bool LightsBack(byte effect) => Try(() =>
    {
        if (effect != 0) SwitchOn(effect);
        Sent = null;
        return true;
    }) ?? false;

    /// <summary>Reads the per-key colours (r, g, b per LED), or null when that fails or is not supported.</summary>
    public (byte r, byte g, byte b)[]? ReadLeds()
    {
        if (LedCount == 0) return null;
        var leds = new (byte, byte, byte)[LedCount];
        return Try(() => ReadLedColors(leds)) == true ? leds : null;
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
        lock (_gate) { _pending = state; if (all) Sent = null; }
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
                            if (next is { } n) { SendState(n, Sent); Sent = n; }
                            if (fill is { } f) SendFill(f.r, f.g, f.b);
                            if (leds.Length > 0) SendLeds(leds);
                            if (save) Store();
                            break;
                        }
                        catch (Exception) { Close(); }
                    }
                }
            }
        }
    }

    protected void Close()
    {
        try { Stream?.Dispose(); } catch (Exception) { }
        Stream = null;
        Sent = null;                   // a replugged keyboard is back at what it has stored
    }

    public void Dispose()
    {
        _stop = true;
        _wake.Set();
        lock (_gate) Close();
    }
}
