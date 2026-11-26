using System.Text;

namespace MsiRgb;

/// <summary>
/// EXPERIMENTAL backend: NCT6795/6797 RGB bank (LDN 0x12) as used by msi-rgb / OpenRGB MSIRGBController.
/// MSI's own code does NOT use this bank for MS-7A32 (PROTOCOL.md 1, 4, 5). Port 0x4E/0x4F as in MBAPI.
/// Note: even --probe has to write the config index port (0x87 0x87 enter, register index, 0xAA exit);
/// no configuration register is modified by the probe.
/// </summary>
public sealed class SioNct : IDisposable
{
    private const ushort Idx = 0x4E, Dat = 0x4F;
    private static readonly ushort[] ValidIds = { 0xD350, 0xD450 }; // NCT6795, NCT6797 (masked 0xFFF0)

    private readonly PawnIO _io;
    private bool _writesUnlocked;

    public SioNct(string? moduleDir)
    {
        _io = new PawnIO(PawnIO.FindModule("LpcIO", moduleDir));
        _io.Execute("ioctl_select_slot", new ulong[] { 1 }, 0); // slot 1 = 0x4E/0x4F
    }

    private void Out(ushort port, byte v) => _io.Execute("ioctl_pio_outb", new ulong[] { port, v }, 0);
    private byte In(ushort port) => (byte)_io.Execute("ioctl_pio_inb", new ulong[] { port }, 1)[0];

    private void Enter() { Out(Idx, 0x87); Out(Idx, 0x87); }
    private void Exit() => Out(Idx, 0xAA);

    private byte Read(byte ldn, byte reg)
    {
        Out(Idx, 0x07); Out(Dat, ldn); Thread.Sleep(10);
        Out(Idx, reg); return In(Dat);
    }

    private void Write(byte ldn, byte reg, byte val)
    {
        if (!_writesUnlocked) throw new InvalidOperationException("Schreiben nicht freigegeben.");
        Out(Idx, 0x07); Out(Dat, ldn); Thread.Sleep(10);
        Out(Idx, reg); Out(Dat, val);
    }

    private ushort ChipId()
    {
        Out(Idx, 0x20); byte hi = In(Dat);
        Out(Idx, 0x21); byte lo = In(Dat);
        return (ushort)(hi << 8 | lo);
    }

    public (string Report, bool Safe) Probe()
    {
        var sb = new StringBuilder();
        using var _ = new GlobalLock(GlobalLock.SuperIoMsi, GlobalLock.IsaBus);
        Enter();
        try
        {
            ushort id = ChipId();
            bool ok = ValidIds.Contains((ushort)(id & 0xFFF0));
            sb.AppendLine($"Super-I/O @0x4E  : Chip-ID 0x{id:X4} ({(ok ? "NCT6795/6797" : "unbekannt")})");
            if (ok)
            {
                sb.AppendLine($"  LDN09 Reg2C    : 0x{Read(0x09, 0x2C):X2}");
                foreach (byte r in new byte[] { 0xE0, 0xE4, 0xFD, 0xFE, 0xFF })
                    sb.AppendLine($"  LDN12 Reg{r:X2}    : 0x{Read(0x12, r):X2}");
            }
            return (sb.ToString(), ok);
        }
        finally { Exit(); }
    }

    public void UnlockWrites(bool iKnowWhatImDoing)
    {
        if (!iKnowWhatImDoing) throw new InvalidOperationException("Schreibzugriffe brauchen --i-know-what-im-doing.");
        if (!Probe().Safe) throw new InvalidOperationException("Kein NCT6795/6797 an 0x4E gefunden.");
        _writesUnlocked = true;
    }

    /// <summary>Static colour, sequence like OpenRGB MSIRGBController (4-bit per channel).</summary>
    public void SetColor(byte r, byte g, byte b, bool invert = false)
    {
        using var _ = new GlobalLock(GlobalLock.SuperIoMsi, GlobalLock.IsaBus);
        Enter();
        try
        {
            byte v = Read(0x09, 0x2C);
            Write(0x09, 0x2C, (byte)((v & 0b1111_0111) | 0b0001_0000));
            byte e0 = Read(0x12, 0xE0);
            if ((e0 & 0xE0) != 0xE0) Write(0x12, 0xE0, (byte)(e0 | 0xE0));
            Write(0x12, 0xE4, 0x00);                                   // enabled, no pulse/blink
            Write(0x12, 0xFF, (byte)(0b1110_0010 | (invert ? 0b0001_1100 : 0)));
            Write(0x12, 0xFD, 0x00);
            void Ch(byte first, byte c) { byte n = (byte)(c >> 4); for (byte i = 0; i < 4; i++) Write(0x12, (byte)(first + i), (byte)(n | n << 4)); }
            Ch(0xF0, r); Ch(0xF4, g); Ch(0xF8, b);
        }
        finally { Exit(); }
    }

    /// <summary>msi-rgb: 0xE4 bit0 = disable RGB subsystem.</summary>
    public void Off()
    {
        using var _ = new GlobalLock(GlobalLock.SuperIoMsi, GlobalLock.IsaBus);
        Enter();
        try { Write(0x12, 0xE4, (byte)(Read(0x12, 0xE4) | 0x01)); }
        finally { Exit(); }
    }

    public void Dispose() => _io.Dispose();
}
