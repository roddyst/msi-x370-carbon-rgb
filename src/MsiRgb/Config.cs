using System.Text.Json;
using System.Text.Json.Serialization;

namespace MsiRgb;

public sealed class ZoneProfile
{
    /// <summary>false = zone is not touched by --apply.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>static | breathing | flashing | doubleflash | off</summary>
    public string Mode { get; set; } = "static";
    /// <summary>RRGGBB. Raw controller value, or the SignalRGB target if Calibrated = true.</summary>
    public string Color { get; set; } = "000000";
    public double Brightness { get; set; } = 1.0;
    public bool Calibrated { get; set; }
    public byte? Speed { get; set; }
}

public sealed class AppConfig
{
    public int Version { get; set; } = 1;
    /// <summary>SignalRGB colour of the fans, used by --target / GUI "Ziel übernehmen".</summary>
    public string Target { get; set; } = "6A00F9";
    public Dictionary<string, ZoneProfile> Zones { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Calibration> Calibration { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "config.json");

    /// <summary>Measured profile from 26.11.2026 (PROMPT.md / PROTOCOL.md 10).</summary>
    public static AppConfig CreateDefault()
    {
        var c = new AppConfig { Calibration = new(MsiRgb.Calibration.Defaults(), StringComparer.OrdinalIgnoreCase) };
        c.Zones["links"] = new() { Color = "0800FF" };
        c.Zones["rand"] = new() { Color = "180088" };
        c.Zones["logo"] = new() { Color = "AA00C8" };
        c.Zones["io"] = new() { Color = "AA00C8" };
        c.Zones["jrgb"] = new() { Enabled = false, Color = "6A00F9", Calibrated = true };
        foreach (var z in MsiRgb.Zones.RandSingle)
            c.Zones[z.Name] = new() { Enabled = false, Color = "180088" };
        return c;
    }

    public static AppConfig Load(string path)
    {
        if (!File.Exists(path)) return CreateDefault();
        var c = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path), Json) ?? CreateDefault();
        // case-insensitive lookups and missing entries
        c.Zones = new(c.Zones ?? new(), StringComparer.OrdinalIgnoreCase);
        c.Calibration = new(c.Calibration ?? new(), StringComparer.OrdinalIgnoreCase);
        var d = CreateDefault();
        foreach (var (k, v) in d.Zones) c.Zones.TryAdd(k, v);
        foreach (var (k, v) in d.Calibration) c.Calibration.TryAdd(k, v);
        return c;
    }

    public void Save(string path)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, overwrite: true);
    }

    public ZoneProfile Profile(ZoneDef z) => Zones.TryGetValue(z.Name, out var p) ? p : (Zones[z.Name] = new());

    public Calibration CalibrationFor(ZoneDef z) =>
        Calibration.TryGetValue(z.CalibrationKey, out var c) ? c : new Calibration();

    /// <summary>Value actually written to the controller for this zone.</summary>
    public Rgb Output(ZoneDef z)
    {
        var p = Profile(z);
        var col = Rgb.Parse(p.Color);
        return p.Calibrated ? CalibrationFor(z).Apply(col, p.Brightness) : MsiRgb.Calibration.Scale(col, p.Brightness);
    }

    /// <summary>Set every main zone to a SignalRGB target colour via calibration.</summary>
    public void SetTarget(Rgb target)
    {
        Target = target.ToString();
        foreach (var z in MsiRgb.Zones.Main)
        {
            var p = Profile(z);
            p.Color = Target;
            p.Calibrated = true;
        }
    }
}
