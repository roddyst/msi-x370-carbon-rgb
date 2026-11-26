namespace MsiRgb;

/// <summary>
/// Per-zone colour calibration: out_c = 255 * clamp(gain_c * (in_c/255 * brightness)^gamma_c, 0, 1).
/// Maps a SignalRGB-style target colour to the raw value the zone needs to look the same.
/// </summary>
public sealed class Calibration
{
    public double[] Gain { get; set; } = { 1, 1, 1 };
    public double[] Gamma { get; set; } = { 1, 1, 1 };
    public string? Note { get; set; }

    public Rgb Apply(Rgb target, double brightness)
    {
        byte Ch(byte v, int i)
        {
            double x = v / 255.0 * Math.Clamp(brightness, 0, 1);
            double g = Gamma.Length > i && Gamma[i] > 0 ? Gamma[i] : 1;
            double y = (Gain.Length > i ? Gain[i] : 1) * Math.Pow(x, g);
            return (byte)Math.Round(Math.Clamp(y, 0, 1) * 255);
        }
        return new(Ch(target.R, 0), Ch(target.G, 1), Ch(target.B, 2));
    }

    /// <summary>Raw path: only brightness scaling, no calibration.</summary>
    public static Rgb Scale(Rgb c, double brightness)
    {
        double b = Math.Clamp(brightness, 0, 1);
        return new((byte)Math.Round(c.R * b), (byte)Math.Round(c.G * b), (byte)Math.Round(c.B * b));
    }

    /// <summary>
    /// Gains derived from the measured matches for SignalRGB #6A00F9 (gamma 1, so the target maps exactly):
    /// logo/io AA00C8, rand 180088, links 0800FF (provisional). Green channel was not measured (gain 1).
    /// </summary>
    public static Dictionary<string, Calibration> Defaults() => new()
    {
        ["links"] = new() { Gain = new[] { 0.0755, 1.0, 1.0241 }, Note = "vorläufig: 0800FF bei #6A00F9 noch nicht passend, Rot sehr stark; G ungemessen" },
        ["rand"] = new() { Gain = new[] { 0.2264, 1.0, 0.5462 }, Note = "#6A00F9 -> 180088 passt; G ungemessen" },
        ["logo"] = new() { Gain = new[] { 1.6038, 1.0, 0.8032 }, Note = "#6A00F9 -> AA00C8 passt (milchige Abdeckung); G ungemessen" },
        ["io"] = new() { Gain = new[] { 1.6038, 1.0, 0.8032 }, Note = "#6A00F9 -> AA00C8 passt (milchige Abdeckung); G ungemessen" },
        ["jrgb"] = new() { Note = "nicht gemessen (nichts angeschlossen)" },
    };
}
