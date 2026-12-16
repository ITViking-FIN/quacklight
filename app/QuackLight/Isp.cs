// SPDX-License-Identifier: GPL-2.0-or-later
//
// Client for the Ducky One 3 bootloader (Nuvoton ISP over HID, in LDROM). The protocol, the packet
// framing and the safety checks follow mdmower's ducky-one3-isp (tools/isp.py, GPL-2.0-or-later):
// https://github.com/mdmower/ducky-one3-isp
//
// The only commands that change flash are UPDATE_APROM and its data packets, and only Flash() sends
// them. UPDATE_CONFIG, ERASE_ALL and UPDATE_DATAFLASH are not implemented at all.

using System.Diagnostics;
using HidSharp;

namespace QuackLight;

public record ChipInfo(byte BootloaderVersion, uint Pdid, uint Config0, uint Config1);

public sealed class Isp : IDisposable
{
    const uint CmdConnect = 0xAE, CmdSyncPackNo = 0xA4, CmdGetFwVer = 0xA6, CmdGetDeviceId = 0xB1,
               CmdReadConfig = 0xA2, CmdRunAprom = 0xAB, CmdUpdateAprom = 0xA0, CmdData = 0x00;
    static readonly uint[] ReadOnly = [CmdConnect, CmdSyncPackNo, CmdGetFwVer, CmdGetDeviceId, CmdReadConfig, CmdRunAprom];
    const int FirstChunk = 48, Chunk = 56;       // UPDATE_APROM carries address + length + 48 bytes; data packets carry 56

    /// <summary>The chip this project's firmware is built for: NUC1261SG4AE, 256 KB flash.</summary>
    public const uint SupportedPdid = 0x01205212;
    /// <summary>Data flash base values Ducky's firmware sets on that chip.</summary>
    static readonly uint[] KnownConfig1 = [0x00033200, 0x00032800];
    /// <summary>The QMK firmware keeps its settings in flash at 0x30000..0x31FFF, so the image must end below that.</summary>
    const uint ImageLimit = 0x30000;

    /// <summary>USB ids of the bootloader: Nuvoton's own after D+L or a jump from QMK, Ducky's after a restart request from Ducky's firmware.</summary>
    static readonly (int vid, int pid)[] BootloaderIds = [(0x0416, 0x3F00), (0x3233, 0x1310)];

    readonly HidStream _stream;
    uint _expect = 2;

    Isp(HidStream stream) => _stream = stream;

    /// <summary>The keyboard's bootloader, if it is on the bus.</summary>
    public static HidDevice? Find()
    {
        foreach (var (vid, pid) in BootloaderIds)
        {
            foreach (var dev in DeviceList.Local.GetHidDevices(vid, pid))
            {
                try { if (dev.GetMaxOutputReportLength() == 65) return dev; }
                catch (Exception) { }
            }
        }
        return null;
    }

    /// <summary>
    /// Opens the bootloader. Right after it appears on the bus Windows may still be setting it up, so this
    /// keeps trying for a few seconds. Refuses if more than one keyboard is in update mode.
    /// </summary>
    public static Isp? Open(int waitSeconds = 5)
    {
        var clock = Stopwatch.StartNew();
        do
        {
            var all = BootloaderIds.SelectMany(id => DeviceList.Local.GetHidDevices(id.vid, id.pid)).ToList();
            if (all.Count > 1) throw new InvalidOperationException("More than one keyboard is in update mode. Unplug all but the one to update.");
            if (all.Count == 1 && all[0].TryOpen(out var stream)) return new Isp(stream);
            Thread.Sleep(250);
        } while (clock.Elapsed.TotalSeconds < waitSeconds);
        return null;
    }

    /// <summary>
    /// Request: [0:4] command, [4:8] packet number (left 0), [8:64] payload.
    /// Reply: [0:2] sum of the request's bytes, [4:8] the device's packet number, [8:] data.
    /// </summary>
    byte[] Send(uint cmd, byte[] payload, int timeoutMs = 2000, bool write = false)
    {
        bool allowed = ReadOnly.Contains(cmd) || write && (cmd == CmdUpdateAprom || cmd == CmdData);
        if (!allowed) throw new InvalidOperationException($"bootloader command 0x{cmd:X2} is not allowed here");
        if (payload.Length > 56) throw new ArgumentException("payload too long");

        var packet = new byte[65];                        // byte 0 is the report id
        BitConverter.GetBytes(cmd).CopyTo(packet, 1);         // little-endian, as the chip expects
        payload.CopyTo(packet, 9);
        if (cmd is CmdConnect or CmdSyncPackNo) _expect = 2;
        int sum = 0;
        foreach (byte b in packet) sum += b;

        _stream.WriteTimeout = 2000;
        _stream.Write(packet);
        if (cmd == CmdRunAprom) return [];                // the chip restarts without replying

        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < timeoutMs)
        {
            _stream.ReadTimeout = Math.Max(1, timeoutMs - (int)clock.ElapsedMilliseconds);
            byte[] reply;
            try { reply = _stream.Read().Skip(1).ToArray(); }
            catch (TimeoutException) { break; }
            if (BitConverter.ToUInt32(reply, 4) != _expect) continue;     // a stale reply
            if (BitConverter.ToUInt16(reply, 0) != (sum & 0xFFFF))
                throw new IOException($"the keyboard's reply to command 0x{cmd:X2} has the wrong checksum");
            _expect += 2;
            return reply;
        }
        throw new TimeoutException($"the keyboard did not answer command 0x{cmd:X2}");
    }

    public ChipInfo Identify()
    {
        Send(CmdConnect, []);
        Send(CmdSyncPackNo, BitConverter.GetBytes(1u));
        byte version = Send(CmdGetFwVer, [])[8];
        uint pdid = BitConverter.ToUInt32(Send(CmdGetDeviceId, []), 8);
        var config = Send(CmdReadConfig, []);
        return new ChipInfo(version, pdid, BitConverter.ToUInt32(config, 8), BitConverter.ToUInt32(config, 12));
    }

    /// <summary>Reasons this firmware image must not go on this chip; empty when everything is in order.</summary>
    public static List<string> Problems(ChipInfo chip, byte[] image)
    {
        var problems = new List<string>();
        if (chip.Pdid != SupportedPdid)
            problems.Add($"This keyboard has a different chip (id 0x{chip.Pdid:X8}) than the one this firmware is built for.");
        else if (!KnownConfig1.Contains(chip.Config1))
            problems.Add($"The chip's data flash setting (0x{chip.Config1:X8}) is not one Ducky's firmware uses.");
        if ((chip.Config0 & 0x80) != 0)
            problems.Add("The chip is set to skip the bootloader at start, so a failed update could not be repeated over USB.");
        if ((chip.Config0 & 1) != 0)
            problems.Add("The chip's data flash is disabled, which Ducky's firmware never does.");
        problems.AddRange(ImageProblems(image));
        return problems;
    }

    /// <summary>Checks that the image looks like firmware for this chip family (Cortex-M0 vector table) and fits.</summary>
    public static List<string> ImageProblems(byte[] image)
    {
        var problems = new List<string>();
        if (image.Length < 0xC0) { problems.Add("The firmware image is too small to be real."); return problems; }
        if (image.Length > ImageLimit) problems.Add("The firmware image is too large.");
        uint sp = BitConverter.ToUInt32(image, 0);
        if (!(sp > 0x20000000 && sp <= 0x20005000 && sp % 4 == 0)) problems.Add("The firmware image does not start with a valid stack address.");
        foreach (int offset in new[] { 4, 8, 12 })       // reset, NMI, HardFault
        {
            uint vector = BitConverter.ToUInt32(image, offset);
            if ((vector & 1) == 0 || (vector & ~1u) >= image.Length) { problems.Add("The firmware image has an invalid start address."); break; }
        }
        if (image.Distinct().Count() <= 1) problems.Add("The firmware image is empty.");
        return problems;
    }

    /// <summary>
    /// Erases the application area and writes the image. Every reply's checksum is compared; the
    /// bootloader computes it after programming and reading back, so a match means the data is in flash.
    /// Throws on the first problem, leaving the keyboard in the bootloader so the update can be repeated.
    /// </summary>
    public void Flash(byte[] image, Action<int, int>? progress = null)
    {
        if (ImageProblems(image).Count > 0) throw new InvalidOperationException("the firmware image failed its checks");
        if (image.Length % 4 != 0)
        {
            int padded = image.Length + (4 - image.Length % 4);
            var copy = Enumerable.Repeat((byte)0xFF, padded).ToArray();
            image.CopyTo(copy, 0);
            image = copy;
        }

        Send(CmdSyncPackNo, BitConverter.GetBytes(1u));
        var first = new byte[8 + Math.Min(FirstChunk, image.Length)];
        BitConverter.GetBytes((uint)image.Length).CopyTo(first, 4);            // address stays 0
        Array.Copy(image, 0, first, 8, first.Length - 8);
        Send(CmdUpdateAprom, first, timeoutMs: 20000, write: true);            // the reply comes after the erase

        for (int offset = FirstChunk; offset < image.Length; offset += Chunk)
        {
            var chunk = new byte[Math.Min(Chunk, image.Length - offset)];
            Array.Copy(image, offset, chunk, 0, chunk.Length);
            Send(CmdData, chunk, timeoutMs: 3000, write: true);
            progress?.Invoke(Math.Min(offset + Chunk, image.Length), image.Length);
        }
    }

    /// <summary>Leaves the bootloader and starts the firmware. Writes nothing.</summary>
    public void RunFirmware()
    {
        Send(CmdConnect, []);
        Send(CmdRunAprom, []);
    }

    public void Dispose() => _stream.Dispose();
}
