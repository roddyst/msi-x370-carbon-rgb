using System.Text;
using Microsoft.Win32;

namespace MsiRgb;

public sealed record ProbeResult(
    string Report,
    bool ControllerResponds,
    bool SafeToWrite,
    IReadOnlyList<string> Blockers);

/// <summary>
/// MSI Mystic Light V2 controller on the FCH SMBus (8-bit 0x52 = 7-bit 0x29).
/// Register map and sequences: PROTOCOL.md, sections 2 and 6.
/// </summary>
public sealed class MysticV2
{
    private const byte A = AddressGuard.MysticAddr7;
    private const int TxDelayMs = 30;   // SMBusInitialization(drv,1) => Sleep(30) after every transaction

    private static readonly byte[] DramTypes = { 0x0B, 0x0C, 0x0E, 0x12 }; // DDR3, DDR4, LPDDR4(x), DDR5
    private static readonly byte[] ProbeRegs = { 0x70, 0x71, 0x80, 0x81, 0x82, 0x83, 0x88, 0x89, 0x8A, 0x9F, 0xE0, 0xE1, 0xE2 };

    private readonly SmbusPiix4 _bus;
    private ProbeResult? _probe;
    private bool _writesUnlocked;


    public MysticV2(SmbusPiix4 bus) => _bus = bus;

    // ------------------------------------------------------------------ read-only

    public ProbeResult Probe()
    {
        var sb = new StringBuilder();
        var blockers = new List<string>();

        string board = BoardName();
        sb.AppendLine($"Board (DMI)      : {board}");
        if (!board.Contains("7A32", StringComparison.OrdinalIgnoreCase) &&
            !board.Contains("X370 GAMING PRO CARBON", StringComparison.OrdinalIgnoreCase))
            blockers.Add("Board ist nicht MS-7A32 / X370 GAMING PRO CARBON.");

        sb.AppendLine($"PawnIO           : {PawnIO.Version()}");
        sb.AppendLine($"SMBus-Modul      : {_bus.Identity}, Basis 0x{_bus.Base:X4}, PCI 0x{_bus.PciIds:X8}");
        if (_bus.Base != 0x0B00) blockers.Add($"SMBus-Basis ist 0x{_bus.Base:X4}, erwartet 0x0B00.");

        int port = _bus.CurrentPort();
        sb.AppendLine($"FCH-SMBus-Port   : {port} (wird nicht verändert)");
        if (port != 0) blockers.Add($"Aktiver FCH-Port ist {port}, MSI nutzt Port 0. Kein Umschalten durch dieses Tool.");

        using (new GlobalLock(GlobalLock.Smbus))
        {
            // SPD scan (read-only)
            sb.AppendLine("SPD-Scan 0x50-0x57 (Byte 0..15):");
            var spdDumps = new List<byte?[]>();
            for (byte a = 0x50; a <= 0x57; a++)
            {
                var d = Dump(a, 0x00, 16);
                if (d.All(x => x is null)) { sb.AppendLine($"  0x{a:X2}: -"); continue; }
                spdDumps.Add(d);
                sb.AppendLine($"  0x{a:X2}: {Hex(d)}  (Typ 0x{d[2]:X2})");
            }

            // ACK/NACK (read direction only: Receive Byte, then Quick Read as second opinion)
            sb.AppendLine("Adress-Erkennung (Receive Byte / Quick Read, Status aus SMBHSTSTS via PawnIO):");
            for (byte a = 0x50; a <= 0x57; a++)
                sb.AppendLine($"  0x{a:X2}: {_bus.Detect(a, quickRead: false)}");
            var ackRx = _bus.Detect(A, quickRead: false);
            var ackQr = _bus.Detect(A, quickRead: true);
            sb.AppendLine($"0x{A:X2}: {ackRx}");
            if (ackQr.Kind != ackRx.Kind)
                sb.AppendLine($"  (Quick Read meldet abweichend: {ackQr})");

            // controller registers (read-only)
            sb.AppendLine($"Controller 0x{A:X2} (= 8-Bit 0x{A << 1:X2}):");
            var head = Dump(A, 0x00, 16);
            sb.AppendLine($"  Reg 00..0F: {Hex(head)}");
            var regVals = new List<byte>();
            foreach (var r in ProbeRegs)
            {
                var v = _bus.ReadByteData(A, r);
                if (v is byte b) regVals.Add(b);
                sb.AppendLine($"  Reg 0x{r:X2} = {(v is null ? "NACK/Fehler" : $"0x{v:X2}")}");
            }

            bool responds = ackRx.Kind == AckKind.Ack || ackQr.Kind == AckKind.Ack;
            if (responds && regVals.Count > 0 && regVals.All(x => x == 0xFF) && head.All(x => x is null or 0xFF))
                sb.AppendLine($"  Hinweis: 0x{A:X2} bestätigt (ACK), liest aber überall 0xFF. Der Controller ist vermutlich " +
                              "nur beschreibbar (MSI liest ihn nie), das ist kein Beleg für ein gültiges Registerlayout.");

            if (ackRx.Kind is AckKind.BusError or AckKind.Timeout or AckKind.Busy || ackQr.Kind is AckKind.BusError or AckKind.Timeout or AckKind.Busy)
                blockers.Add($"SMBus-Fehler bei der Erkennung von 0x{A:X2} ({ackRx} / {ackQr}).");
            if (!responds) blockers.Add($"0x{A:X2} antwortet nicht (NACK).");
            if (head[2] is byte t && DramTypes.Contains(t))
                blockers.Add($"0x{A:X2} Reg 0x02 = 0x{t:X2} sieht wie ein SPD-DRAM-Typ aus.");
            foreach (var s in spdDumps)
                if (head.Any(x => x is not null) && head.SequenceEqual(s))
                    blockers.Add($"0x{A:X2} liefert denselben Inhalt wie ein SPD-EEPROM.");

            bool safe = blockers.Count == 0;
            sb.AppendLine(safe ? "Ergebnis: Schreiben wäre zulässig (mit --i-know-what-im-doing)."
                               : "Ergebnis: Schreiben GESPERRT:");
            foreach (var b in blockers) sb.AppendLine("  - " + b);

            _probe = new ProbeResult(sb.ToString(), responds, safe, blockers);
            return _probe;
        }
    }

    // ------------------------------------------------------------------ write gate

    /// <summary>Writes require a fresh successful probe in this process and the explicit flag.</summary>
    public void UnlockWrites(bool iKnowWhatImDoing)
    {
        if (!iKnowWhatImDoing)
            throw new InvalidOperationException("Schreibzugriffe brauchen --i-know-what-im-doing.");
        var p = Probe();
        if (!p.SafeToWrite)
            throw new InvalidOperationException("Probe hat Schreiben gesperrt:\n  " + string.Join("\n  ", p.Blockers));
        _writesUnlocked = true;
    }

    private void W(byte reg, byte val)
    {
        if (!_writesUnlocked || _probe is not { SafeToWrite: true })
            throw new InvalidOperationException("Schreiben nicht freigegeben.");
        _bus.WriteByteData(A, reg, val);
        Thread.Sleep(TxDelayMs);
    }

    private void Header(byte[] m)
    {
        W(0x70, 0); W(0x71, 0);
        W(0x80, m[0]); W(0x81, m[1]); W(0x82, m[2]); W(0x83, m[3]);
    }

    private void Commit(byte reg, byte val)
    {
        for (int i = 0; i < 3; i++) W(reg, val);
    }

    // ------------------------------------------------------------------ commands (PROTOCOL.md 6, 8)
    // Every command takes the zone mask (0x80..0x83). Writes are cumulative per zone (PROTOCOL.md 10).

    public void SetColor(byte[] m, Rgb c)
    {
        using var _ = new GlobalLock(GlobalLock.Smbus);
        Header(m); W(0x88, c.R); W(0x89, c.G); Commit(0x8A, c.B);
    }

    public void Control(byte[] m, byte val)
    {
        using var _ = new GlobalLock(GlobalLock.Smbus);
        Header(m); W(0x88, 0); W(0x89, 0); W(0x8A, 0); Commit(0x9F, val);
    }

    public void On(byte[] m) => Control(m, 2);
    public void Off(byte[] m) => Control(m, 0);

    /// <summary>MSI default: val 2, speed 13.</summary>
    public void Breathing(byte[] m, byte speed = 13)
    {
        using var _ = new GlobalLock(GlobalLock.Smbus);
        Header(m); W(0xE0, 0); W(0xE1, speed); Commit(0x90, 2);
    }

    /// <summary>MSI default: val 2, E1 50, E2 100.</summary>
    public void Flashing(byte[] m, byte p1 = 50, byte p2 = 100)
    {
        using var _ = new GlobalLock(GlobalLock.Smbus);
        Header(m); W(0xE0, 0); W(0xE1, p1); W(0xE2, p2); Commit(0x91, 2);
    }

    /// <summary>MSI default: val 2, E0 2, E1 50, E2 25, E3 0, E5 100.</summary>
    public void DoubleFlash(byte[] m, byte p1 = 50, byte p2 = 25, byte p3 = 100)
    {
        using var _ = new GlobalLock(GlobalLock.Smbus);
        Header(m); W(0xE0, 2); W(0xE1, p1); W(0xE2, p2); W(0xE3, 0); W(0xE5, p3); Commit(0x99, 2);
    }

    /// <summary>MSI: masks 0, E1 3, 0x95 <- 0 (global effect).</summary>
    public void Rainbow()
    {
        using var _ = new GlobalLock(GlobalLock.Smbus);
        Header(new byte[4]); W(0xE1, 3); Commit(0x95, 0);
    }

    /// <summary>One zone with mode and colour (colour already calibrated/scaled).</summary>
    public void ApplyZone(byte[] m, string mode, Rgb c, byte? speed)
    {
        switch (mode)
        {
            case "off": Off(m); return;
            case "static": On(m); SetColor(m, c); return;
            case "breathing": On(m); SetColor(m, c); Breathing(m, speed ?? 13); return;
            case "flashing": On(m); SetColor(m, c); Flashing(m, speed ?? 50); return;
            case "doubleflash": On(m); SetColor(m, c); DoubleFlash(m, speed ?? 50); return;
            default: throw new ArgumentException($"Unbekannter Modus '{mode}'.");
        }
    }

    /// <summary>Writes the whole profile in Zones.ApplyOrder. Returns a log of what was written.</summary>
    public string ApplyProfile(AppConfig cfg)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var z in Zones.ApplyOrder)
        {
            var p = cfg.Profile(z);
            if (!p.Enabled) continue;
            var outc = cfg.Output(z);
            ApplyZone(z.Mask, p.Mode, outc, p.Speed);
            sb.AppendLine($"  {z.Name,-6} Maske {z.MaskText}  {p.Mode,-11} {(p.Calibrated ? $"Ziel {p.Color} -> " : "")}{outc}");
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------------ helpers

    private byte?[] Dump(byte addr, byte start, int n)
    {
        var d = new byte?[n];
        for (int i = 0; i < n; i++) d[i] = _bus.ReadByteData(addr, (byte)(start + i));
        return d;
    }

    private static string Hex(byte?[] d) => string.Join(" ", d.Select(x => x is null ? "--" : $"{x:X2}"));

    public static string BoardName()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
        return $"{k?.GetValue("BaseBoardManufacturer")} {k?.GetValue("BaseBoardProduct")}".Trim();
    }
}
