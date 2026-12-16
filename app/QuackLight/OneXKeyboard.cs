using HidSharp;

namespace QuackLight;

/// <summary>
/// The Ducky One X Wireless with Ducky's own firmware, over its USB cable. It speaks the protocol of
/// Ducky's web configurator (docs/one-x-wireless.md); nothing is installed on the keyboard.
/// Only three of that protocol's commands are ever sent: read/select an effect, and the two that set
/// an effect's values. The protocol also has firmware-update commands; Request refuses everything else.
/// </summary>
public sealed class OneXKeyboard : Keyboard
{
    const int Vid = 0x3233, Pid = 0x0019;
    const uint ConfigUsage = 0x008C0001;           // usage page 0x8C, usage 1
    const byte Start = 0x66, CmdSelect = 0x05, CmdSelected = 0x06, CmdSet = 0x07, CmdPreview = 0x08, CmdDone = 0x0B;
    const byte Current = 0x66;                     // as an effect index: "the one that is showing", changes nothing
    const byte Rainbow = 21, Random = 0x80, RandomFlag = 8;
    const int Steps = 9;                           // brightness and speed run 0-9

    public override string Id => "onex";
    public override string Name => "Ducky One X Wireless";
    public override Effect[] Effects => All;

    /// <summary>
    /// Ids are the firmware's, with 0x80 added for the "random colours" variant of an effect.
    /// Look names the One 3 effect whose preview picture fits.
    /// </summary>
    static readonly Effect[] All =
    [
        new(13, "Solid colour", true, "Static", Look: 1),
        new(3, "Breathing", true, "Breathing", Look: 5),
        new(3 | Random, "Breathing, random colours", false, "Breathing", Look: 17),
        new(15, "Colour cycle", false, "Rainbow", Look: 8),
        new(Rainbow, "Rainbow wave", false, "Rainbow", Look: 9),
        new(25, "Reactive", true, "Reactive", Look: 20),
        new(25 | Random, "Reactive, random colours", false, "Reactive", Look: 19),
        new(49, "Analog reactive", true, "Reactive", Look: 21),
        new(49 | Random, "Analog reactive, random colours", false, "Reactive", Look: 19),
        new(39, "Ripple", true, "Ripple", Look: 25),
        new(39 | Random, "Ripple, random colours", false, "Ripple", Look: 23),
    ];

    int _reportLength = 65;
    byte _active;                  // firmware id of the effect that is showing; 0 = not known
    byte _palette, _direction;     // rainbow's two extra settings, kept as the keyboard has them
    byte _onBrightness = Steps;    // brightness to return to after "off" (the keyboard has no separate off)
    byte[]? _lastValues;           // values of the last set command, for Store

    protected override bool Open()
    {
        foreach (var dev in DeviceList.Local.GetHidDevices(Vid, Pid))
        {
            try
            {
                bool config = dev.GetReportDescriptor().DeviceItems.Any(i => i.Usages.GetAllValues().Contains(ConfigUsage));
                if (!config || !dev.TryOpen(out var s)) continue;
                s.ReadTimeout = 1000;
                s.WriteTimeout = 1000;
                Stream = s;
                _reportLength = dev.GetMaxOutputReportLength();
                _active = 0;
                Select(Current);                   // throws if this does not answer like a One X
                return true;
            }
            catch (Exception) { Close(); }
        }
        return false;
    }

    protected override LightState ReadState() => ToState(Select(Current));

    /// <summary>Reply to a select: [3] effect, [4] speed, [5..7] R G B, [8] brightness, [9] random flag or palette, [11] direction.</summary>
    LightState ToState(byte[] r)
    {
        Remember(r);
        byte id = r[3];
        if (id != Rainbow && r[9] == RandomFlag && All.Any(e => e.Id == (id | Random))) id |= Random;
        var (hue, sat) = ToHueSat(r[5], r[6], r[7]);
        byte brightness = r[8] == 0 ? _onBrightness : r[8];
        return new LightState(r[8] == 0 ? (byte)0 : id, Scale(brightness), hue, sat, Scale(Steps - Math.Min((int)r[4], Steps)));
    }

    void Remember(byte[] r)
    {
        _active = r[3];
        if (r[3] == Rainbow) { _palette = r[9]; _direction = r[11]; }
        if (r[8] != 0) _onBrightness = Math.Min(r[8], (byte)Steps);
    }

    protected override void SendState(LightState n, LightState? sent)
    {
        if (_active == 0) Remember(Select(Current));
        byte effect = _active, brightness = 0;
        bool random = false;
        if (n.Effect != 0)                          // effect 0 is "off": the effect stays, at brightness 0
        {
            effect = (byte)(n.Effect & ~Random);
            random = (n.Effect & Random) != 0;
            if (effect != _active) Remember(Select((byte)((effect - 1) / 2)));
            brightness = _onBrightness = (byte)Math.Max(1, Unscale(n.Brightness));
        }
        var c = ColorWheel.FromHsv(n.Hue * 360 / 256.0, n.Sat / 255.0, 1);
        byte speed = (byte)(Steps - Unscale(n.Speed));
        _lastValues = effect == Rainbow
            ? [effect, speed, c.R, c.G, c.B, brightness, _palette, 2, _direction]
            : [effect, speed, c.R, c.G, c.B, brightness, random ? RandomFlag : (byte)0];
        Request(CmdDone, [Start, (byte)_lastValues.Length, CmdPreview, .. _lastValues, 0x66, 0x0D, 0x0A]);
    }

    /// <summary>The configurator sends the same values with this command when a choice is final.</summary>
    protected override void Store()
    {
        if (_lastValues is { } v) Request(CmdDone, [Start, (byte)v.Length, CmdSet, .. v, 0x66, 0x0D, 0x0A]);
    }

    protected override byte SwitchOff()
    {
        var r = Select(Current);
        Remember(r);
        if (r[8] == 0) return 0;
        Send(r, brightness: 0);
        return r[3];
    }

    protected override void SwitchOn(byte effect)
    {
        var r = Select(Current);
        Remember(r);
        if (r[8] == 0) Send(r, _onBrightness);
    }

    /// <summary>Sends back what the keyboard reported, with another brightness.</summary>
    void Send(byte[] r, byte brightness)
    {
        byte[] values = r[3] == Rainbow
            ? [r[3], r[4], r[5], r[6], r[7], brightness, r[9], 2, r[11]]
            : [r[3], r[4], r[5], r[6], r[7], brightness, r[9]];
        Request(CmdDone, [Start, (byte)values.Length, CmdPreview, .. values, 0x66, 0x0D, 0x0A]);
    }

    /// <summary>Makes the effect with this index (firmware id - 1, halved) the showing one and returns its values.</summary>
    byte[] Select(byte index)
    {
        var r = Request(CmdSelected, [Start, 2, CmdSelect, index, 0, 0x0D, 0x0A]);
        if (r.Length < 12) throw new IOException("short reply from the keyboard");
        return r;
    }

    byte[] Request(byte expect, byte[] message)
    {
        if (message[2] is not (CmdSelect or CmdSet or CmdPreview))
            throw new InvalidOperationException($"command 0x{message[2]:X2} is not one this program sends");
        var buf = new byte[_reportLength];        // byte 0 is the report id
        message.CopyTo(buf, 1);
        Stream!.Write(buf);
        // other programs' replies turn up here too (see One3Keyboard.Request): take the one for this command
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 1000)
        {
            var reply = Stream.Read().Skip(1).ToArray();
            if (reply.Length > 3 && reply[0] == Start && reply[2] == expect) return reply;
        }
        throw new TimeoutException("the keyboard did not answer");
    }

    static byte Scale(int step) => (byte)Math.Round(step * 255.0 / Steps);
    static int Unscale(byte value) => (int)Math.Round(value * (double)Steps / 255);

    static (byte hue, byte sat) ToHueSat(byte r, byte g, byte b)
    {
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), delta = max - min;
        if (max == 0 || delta == 0) return (0, 0);
        double hue = max == r ? 60 * ((g - b) / delta % 6) : max == g ? 60 * ((b - r) / delta + 2) : 60 * ((r - g) / delta + 4);
        if (hue < 0) hue += 360;
        return ((byte)((int)Math.Round(hue * 256 / 360) & 0xFF), (byte)Math.Round(delta / max * 255));
    }
}
