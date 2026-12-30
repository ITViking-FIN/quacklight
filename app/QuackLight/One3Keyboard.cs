using HidSharp;

namespace QuackLight;

/// <summary>The Ducky One 3 RGB with this project's QMK firmware: VIA raw HID, RGB Matrix channel.</summary>
public sealed class One3Keyboard : Keyboard
{
    const int Vid = 0x3233, Pid = 0x2108;
    const uint RawHidUsage = 0xFF600061;          // usage page 0xFF60, usage 0x61
    const int Report = 32;
    const byte GetProtocolVersion = 0x01, SetValue = 0x07, GetValue = 0x08, Save = 0x09;
    const byte Channel = 3;                        // id_qmk_rgb_matrix_channel
    const byte IdBrightness = 1, IdEffect = 2, IdSpeed = 3, IdColor = 4;
    const byte CustomChannel = 0, IdScannerTail = 2, IdScannerReturn = 3, IdLedColors = 4, IdFillLeds = 5, IdStarInterval = 6;   // this firmware's own settings (keymaps/nordic/keymap.c)

    public override string Id => "one3";
    public override string Name => "Ducky One 3 RGB";
    public override Effect[] Effects => _firmware13 ? All : UpTo30;
    public override int LedCount => 114;
    public override bool ShowsKeyColors(byte effect) => effect is >= 30 and <= 34;
    public override byte ScannerEffect => 29;
    public override byte StarsEffect => 35;

    /// <summary>The keyboard has the firmware that came with version 1.3 or later, which added the effects from 31 on.</summary>
    volatile bool _firmware13 = true;

    /// <summary>Effects in display order. Ids are the firmware's (see tools/list-effects.py).</summary>
    static readonly Effect[] All =
    [
        new(1, "Solid colour", true, "Static"),
        new(30, "Per-key colours", true, "Static"),          // custom
        new(2, "Letters / modifiers", true, "Static"),
        new(3, "Gradient vertical", true, "Static"),
        new(4, "Gradient horizontal", true, "Static"),
        // 31 to 35: custom, firmware from version 1.3 on
        new(31, "Breathing keys", true, "Key colours in motion"),
        new(32, "Sweeping keys", true, "Key colours in motion"),
        new(33, "Twinkling keys", true, "Key colours in motion"),
        new(34, "Drifting keys", true, "Key colours in motion"),
        new(35, "Twinkle stars", false, "Stars"),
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
    static readonly Effect[] UpTo30 = [.. All.Where(e => e.Id <= 30)];

    protected override bool Open()
    {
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
                Stream = s;
                Request(GetProtocolVersion);       // throws if this is not a VIA device
                _firmware13 = Request(GetValue, CustomChannel, IdStarInterval)[0] == GetValue;
                return true;
            }
            catch (Exception) { Close(); }
        }
        return false;
    }

    protected override LightState ReadState()
    {
        byte b = Get(IdBrightness)[0], e = Get(IdEffect)[0], s = Get(IdSpeed)[0];
        var c = Get(IdColor);
        var tail = Request(GetValue, CustomChannel, IdScannerTail);
        var ret = Request(GetValue, CustomChannel, IdScannerReturn);
        byte stars = _firmware13 ? Request(GetValue, CustomChannel, IdStarInterval)[3] : (byte)15;
        return new LightState(e, b, c[0], c[1], s, tail[0] == GetValue ? tail[3] : (byte)255, ret[0] == GetValue ? ret[3] : (byte)150, stars);
    }

    protected override void SendState(LightState n, LightState? sent)
    {
        // only what differs from what the keyboard is known to have
        if (sent?.Effect != n.Effect) Set(IdEffect, n.Effect);
        if (sent?.Brightness != n.Brightness) Set(IdBrightness, n.Brightness);
        if (sent?.Speed != n.Speed) Set(IdSpeed, n.Speed);
        if (sent?.Hue != n.Hue || sent?.Sat != n.Sat) Set(IdColor, n.Hue, n.Sat);
        if (sent?.ScannerTail != n.ScannerTail) Request(SetValue, CustomChannel, IdScannerTail, n.ScannerTail);
        if (sent?.ScannerReturn != n.ScannerReturn) Request(SetValue, CustomChannel, IdScannerReturn, n.ScannerReturn);
        if (_firmware13 && sent?.StarInterval != n.StarInterval) Request(SetValue, CustomChannel, IdStarInterval, n.StarInterval);
    }

    protected override void Store() { Request(Save, Channel); Request(Save, CustomChannel); }

    protected override byte SwitchOff()
    {
        byte effect = Get(IdEffect)[0];
        if (effect != 0) Set(IdEffect, 0);         // effect 0 is "off"; not stored, so a replug brings the lights back
        return effect;
    }

    protected override void SwitchOn(byte effect)
    {
        if (Get(IdEffect)[0] == 0) Set(IdEffect, effect);
    }

    protected override bool ReadLedColors((byte r, byte g, byte b)[] leds)
    {
        for (int first = 0; first < leds.Length; first += 9)
        {
            int n = Math.Min(9, leds.Length - first);
            var reply = Request(GetValue, CustomChannel, IdLedColors, (byte)first, (byte)n);
            if (reply[0] != GetValue) return false;             // firmware without per-key colours
            for (int i = 0; i < n; i++) leds[first + i] = (reply[5 + i * 3], reply[6 + i * 3], reply[7 + i * 3]);
        }
        return true;
    }

    protected override void SendFill(byte r, byte g, byte b) => Request(SetValue, CustomChannel, IdFillLeds, r, g, b);

    protected override void SendLeds(KeyValuePair<int, (byte r, byte g, byte b)>[] leds)
    {
        foreach (var chunk in leds.Chunk(7))
        {
            byte[] packet = [SetValue, CustomChannel, IdLedColors, (byte)chunk.Length,
                .. chunk.SelectMany(l => new[] { (byte)l.Key, l.Value.r, l.Value.g, l.Value.b })];
            Request(packet);
        }
    }

    byte[] Get(byte id) => Request(GetValue, Channel, id).Skip(3).Take(2).ToArray();

    void Set(byte id, params byte[] data) => Request([SetValue, Channel, id, .. data]);

    byte[] Request(params byte[] payload)
    {
        var buf = new byte[Report + 1];           // byte 0 is the report id
        payload.CopyTo(buf, 1);
        Stream!.Write(buf);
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
            var reply = Stream.Read().Skip(1).ToArray();
            if ((reply[0] == payload[0] || reply[0] == 0xFF) && reply.Skip(1).Take(echoed - 1).SequenceEqual(payload.Skip(1).Take(echoed - 1))) return reply;
        }
        throw new TimeoutException("the keyboard did not answer");
    }
}
