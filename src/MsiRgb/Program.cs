using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace MsiRgb;

public sealed class Options
{
    public bool Probe, Off, Rainbow, Force, Help, Apply, Save, Calc, ListZones, InstallAutostart, UninstallAutostart, Log;
    public string Backend = "smbus";
    public string Mode = "static";
    public Rgb? Color, Target;
    public byte? Speed;
    public double? Brightness;
    public byte[]? Masks;
    public List<string> ZoneNames = new();
    public string? ModuleDir;
    public string ConfigPath = AppConfig.DefaultPath;

    public bool AnyWrite => Off || Rainbow || Apply || (Color is not null || Target is not null) && !Calc;

    public static Options Parse(string[] a)
    {
        var o = new Options();
        for (int i = 0; i < a.Length; i++)
        {
            string Next() => i + 1 < a.Length ? a[++i] : throw new ArgumentException($"{a[i]} braucht einen Wert.");
            switch (a[i].ToLowerInvariant())
            {
                case "--probe": o.Probe = true; break;
                case "--apply": o.Apply = true; break;
                case "--off": o.Off = true; break;
                case "--rainbow": o.Rainbow = true; break;
                case "--save": o.Save = true; break;
                case "--calc": o.Calc = true; break;
                case "--list-zones": o.ListZones = true; break;
                case "--install-autostart": o.InstallAutostart = true; break;
                case "--uninstall-autostart": o.UninstallAutostart = true; break;
                case "--log": o.Log = true; break;
                case "--i-know-what-im-doing": o.Force = true; break;
                case "--backend": o.Backend = Next().ToLowerInvariant(); break;
                case "--mode": o.Mode = Next().ToLowerInvariant(); break;
                case "--color": o.Color = Rgb.Parse(Next()); break;
                case "--target": o.Target = Rgb.Parse(Next()); break;
                case "--speed": o.Speed = byte.Parse(Next(), CultureInfo.InvariantCulture); break;
                case "--brightness": o.Brightness = double.Parse(Next(), CultureInfo.InvariantCulture) / 100.0; break;
                case "--zone": o.ZoneNames.AddRange(Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)); break;
                case "--masks": o.Masks = Next().Split(',').Select(x => byte.Parse(x, NumberStyles.HexNumber)).ToArray(); break;
                case "--config": o.ConfigPath = Path.GetFullPath(Next()); break;
                case "--module-dir": o.ModuleDir = Next(); break;
                case "-h": case "--help": case "/?": o.Help = true; break;
                default: throw new ArgumentException($"Unbekannte Option: {a[i]}");
            }
        }
        if (o.Backend is not ("smbus" or "sio")) throw new ArgumentException("--backend smbus|sio");
        if (o.Mode is not ("static" or "breathing" or "flashing" or "doubleflash" or "off"))
            throw new ArgumentException("--mode static|breathing|flashing|doubleflash|off");
        if (o.Masks is { Length: not 4 }) throw new ArgumentException("--masks braucht 4 Hex-Bytes, z. B. FF,FF,FF,00");
        if (o.Brightness is < 0 or > 1) throw new ArgumentException("--brightness 0..100");
        if (o.Color is not null && o.Target is not null) throw new ArgumentException("--color (roh) und --target (kalibriert) nicht zusammen.");
        if (o.Masks is not null && o.ZoneNames.Count > 0) throw new ArgumentException("--masks und --zone nicht zusammen.");
        foreach (var z in o.ZoneNames) Zones.Get(z); // validate
        return o;
    }
}

public static class Program
{
    public const string Usage = """
        msirgb - MSI X370 Gaming Pro Carbon (MS-7A32) Onboard-RGB (PawnIO)

          msirgb                                        GUI
          msirgb --probe                                nur lesen (ACK/NACK, SPD-Scan, Register)
          msirgb --list-zones                           Zonen und Masken
          msirgb --calc [--target RRGGBB]               berechnete Zonenwerte anzeigen (keine Hardware)
          msirgb --apply                    --i-know-what-im-doing   gespeichertes Profil schreiben
          msirgb --target 6A00F9 [--save]   --i-know-what-im-doing   SignalRGB-Farbe kalibriert auf alle Zonen
          msirgb --zone logo --color AA00C8 [--mode M] [--brightness 0-100] [--save] --i-know-what-im-doing
          msirgb --zone rand3,rand4 --target 6A00F9 [--save] --i-know-what-im-doing
          msirgb --off [--zone z]           --i-know-what-im-doing
          msirgb --rainbow                  --i-know-what-im-doing
          msirgb --install-autostart        --i-know-what-im-doing   geplante Aufgabe: Anmeldung + nach Standby -> --apply
          msirgb --uninstall-autostart

        Zonen: links, rand, logo, io, jrgb, rand1..rand7 (Rand-LEDs von oben nach unten)
        Modi : static | breathing | flashing | doubleflash | off
        Optionen: --config PFAD (Standard: config.json neben der EXE), --log (Ausgabe an msirgb.log anhängen),
                  --masks a,b,c,d (rohe Masken 0x80..0x83 statt --zone), --backend smbus|sio, --module-dir DIR

        Jeder Schreibbefehl führt vorher die Probe aus und bricht bei Beanstandungen ab.
        """;

    [DllImport("kernel32.dll")] private static extern bool AttachConsole(int pid);

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
            return 0;
        }

        AttachConsole(-1); // WinExe: write CLI output into the calling console (if any)
        Console.WriteLine();
        Options? o = null;
        try
        {
            o = Options.Parse(args);
            if (o.Help) { Console.WriteLine(Usage); return 0; }
            if (o.AnyWrite && !o.Force || o.InstallAutostart && !o.Force)
            {
                Console.Error.WriteLine("Schreibbefehl ohne --i-know-what-im-doing abgelehnt. Erst --probe ausführen.");
                return 3;
            }
            string r = Run(o);
            Console.WriteLine(r);
            if (o.Log) WriteLog(o, r);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("Fehler: " + e.Message);
            if (o?.Log == true) WriteLog(o, "Fehler: " + e);
            return 1;
        }
    }

    private static void WriteLog(Options o, string text)
    {
        try
        {
            var p = Path.Combine(Path.GetDirectoryName(o.ConfigPath)!, "msirgb.log");
            if (File.Exists(p) && new FileInfo(p).Length > 1_000_000) File.Delete(p);
            File.AppendAllText(p, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {string.Join(' ', Environment.GetCommandLineArgs().Skip(1))}\n{text}\n");
        }
        catch { }
    }

    public static string Run(Options o)
    {
        if (o.ListZones)
            return string.Join("\n", Zones.All.Select(z => $"{z.Name,-6} Maske {z.MaskText}  {z.Label}"));

        if (o.UninstallAutostart) return Autostart.Uninstall();

        var cfg = AppConfig.Load(o.ConfigPath);

        if (o.Calc)
        {
            if (o.Target is { } t) cfg.SetTarget(t);
            return Describe(cfg);
        }

        if (o.InstallAutostart)
        {
            if (!File.Exists(o.ConfigPath)) cfg.Save(o.ConfigPath);
            return Autostart.Install(o.ConfigPath);
        }

        if (o.Backend == "sio") return RunSio(o);

        using var bus = new SmbusPiix4(o.ModuleDir);
        var m = new MysticV2(bus);
        if (!o.AnyWrite) return m.Probe().Report;

        m.UnlockWrites(o.Force); // runs the probe again and refuses on any blocker
        var log = new StringBuilder("Geschrieben:\n");

        if (o.Apply)
        {
            log.Append(m.ApplyProfile(cfg));
        }
        else if (o.Rainbow)
        {
            m.On(Zones.AllMask); m.Rainbow();
            log.AppendLine("  alle Zonen: rainbow");
        }
        else
        {
            var targets = o.ZoneNames.Count > 0
                ? o.ZoneNames.Select(Zones.Get).ToList()
                : o.Target is not null ? Zones.Main.ToList() : null;

            if (targets is null)
            {
                // raw mask (legacy / experiments)
                var mask = o.Masks ?? Zones.AllMask;
                string mode = o.Off ? "off" : o.Mode;
                var c = Calibration.Scale(o.Color ?? new Rgb(0, 0, 0), o.Brightness ?? 1);
                m.ApplyZone(mask, mode, c, o.Speed);
                log.AppendLine($"  Maske {string.Join(",", mask.Select(b => b.ToString("X2")))}  {mode}  {c}");
            }
            else
            {
                foreach (var z in targets)
                {
                    var p = cfg.Profile(z);
                    if (o.Off) p.Mode = "off";
                    else
                    {
                        p.Mode = o.Mode;
                        if ((o.Target ?? o.Color) is { } col)
                        {
                            p.Color = col.ToString();
                            p.Calibrated = o.Target is not null;
                        }
                    }
                    if (o.Brightness is { } b) p.Brightness = b;
                    if (o.Speed is { } s) p.Speed = s;
                    p.Enabled = true;
                    var outc = cfg.Output(z);
                    m.ApplyZone(z.Mask, p.Mode, outc, p.Speed);
                    log.AppendLine($"  {z.Name,-6} Maske {z.MaskText}  {p.Mode,-11} {(p.Calibrated ? $"Ziel {p.Color} -> " : "")}{outc}");
                }
                if (o.Target is { } t && o.ZoneNames.Count == 0) cfg.Target = t.ToString();
                if (o.Save) { cfg.Save(o.ConfigPath); log.AppendLine($"Profil gespeichert: {o.ConfigPath}"); }
            }
        }
        return log.ToString();
    }

    private static string RunSio(Options o)
    {
        using var sio = new SioNct(o.ModuleDir);
        var (report, _) = sio.Probe();
        if (!o.AnyWrite) return report;
        if (o.Rainbow || o.Apply || o.Target is not null || o.ZoneNames.Count > 0 || o.Mode is not ("static" or "off"))
            throw new NotSupportedException("SIO-Backend kann nur --color (static) und --off, ohne Zonen.");
        sio.UnlockWrites(o.Force);
        if (o.Off || o.Mode == "off") sio.Off();
        else if (o.Color is { } c) sio.SetColor(c.R, c.G, c.B);
        return report + "OK (SIO).";
    }

    public static string Describe(AppConfig cfg)
    {
        var sb = new StringBuilder($"Ziel (SignalRGB): #{cfg.Target}\n");
        foreach (var z in Zones.ApplyOrder)
        {
            var p = cfg.Profile(z);
            var cal = cfg.CalibrationFor(z);
            sb.AppendLine($"  {z.Name,-6} {(p.Enabled ? "an " : "aus")} {p.Mode,-11} " +
                          $"{(p.Calibrated ? "kal." : "roh ")} {p.Color} x{p.Brightness:0.00} -> {cfg.Output(z)}" +
                          (p.Calibrated ? $"   [gain {string.Join("/", cal.Gain.Select(g => g.ToString("0.###", CultureInfo.InvariantCulture)))}, " +
                                          $"gamma {string.Join("/", cal.Gamma.Select(g => g.ToString("0.##", CultureInfo.InvariantCulture)))}]" : ""));
        }
        return sb.ToString();
    }
}
