using System.Globalization;

namespace MsiRgb;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Parse(string s)
    {
        s = s.Trim().TrimStart('#');
        if (s.Length != 6 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v))
            throw new FormatException($"Farbe '{s}' ist kein RRGGBB-Hexwert.");
        return new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public override string ToString() => $"{R:X2}{G:X2}{B:X2}";
}

/// <summary>
/// Zone = combination of the mask registers 0x80..0x83. Map measured on MS-7A32 (PROTOCOL.md 10).
/// </summary>
public sealed record ZoneDef(string Name, string Label, byte M80, byte M81, byte M82, byte M83, string CalibrationKey)
{
    public byte[] Mask => new[] { M80, M81, M82, M83 };
    public string MaskText => $"{M80:X2},{M81:X2},{M82:X2},{M83:X2}";
}

public static class Zones
{
    /// <summary>Main zones in apply order. Writes are cumulative, so later zones overwrite overlaps.</summary>
    public static readonly ZoneDef[] Main =
    {
        new("links", "Unten links (0x80)", 0xFF, 0x00, 0x00, 0x00, "links"),
        new("rand",  "Rand / Hintergrund (0x81 Bits 01-40)", 0x00, 0x7F, 0x00, 0x00, "rand"),
        new("logo",  "Logo unten rechts (0x81 Bit 80)", 0x00, 0x80, 0x00, 0x00, "logo"),
        new("io",    "I/O-Blende (0x82)", 0x00, 0x00, 0xFF, 0x00, "io"),
        new("jrgb",  "JRGB-Header (0x83, vermutet)", 0x00, 0x00, 0x00, 0xFF, "jrgb"),
    };

    /// <summary>Single edge LEDs, top to bottom (bit 01 = top). Calibration shared with "rand".</summary>
    public static readonly ZoneDef[] RandSingle = Enumerable.Range(0, 7)
        .Select(i => new ZoneDef($"rand{i + 1}", $"Rand LED {i + 1} (0x81 Bit {1 << i:X2})", 0x00, (byte)(1 << i), 0x00, 0x00, "rand"))
        .ToArray();

    /// <summary>Apply order: links, rand, rand1..7 (override single LEDs), logo, io, jrgb.</summary>
    public static IEnumerable<ZoneDef> ApplyOrder =>
        Main.Take(2).Concat(RandSingle).Concat(Main.Skip(2));

    public static IEnumerable<ZoneDef> All => ApplyOrder;

    public static ZoneDef Get(string name) =>
        All.FirstOrDefault(z => z.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"Unbekannte Zone '{name}'. Bekannt: {string.Join(", ", All.Select(z => z.Name))}");

    public static readonly byte[] AllMask = { 0xFF, 0xFF, 0xFF, 0xFF };
}
