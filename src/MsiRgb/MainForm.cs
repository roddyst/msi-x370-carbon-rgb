using System.Globalization;

namespace MsiRgb;

/// <summary>Per-zone GUI with live preview, calibration and profile storage.</summary>
public sealed class MainForm : Form
{
    private readonly string _configPath = AppConfig.DefaultPath;
    private AppConfig _cfg;

    // hardware session (kept open for live preview)
    private SmbusPiix4? _bus;
    private MysticV2? _dev;
    private bool _unlocked;
    private readonly SemaphoreSlim _hw = new(1, 1);
    private readonly Dictionary<string, CancellationTokenSource> _pending = new();

    private readonly CheckBox _force = new() { Text = "Ich weiß, was ich tue", AutoSize = true };
    private readonly CheckBox _live = new() { Text = "Live-Vorschau", AutoSize = true, Enabled = false };
    private readonly CheckBox _showSingles = new() { Text = "Rand-LEDs einzeln", AutoSize = true };
    private readonly TextBox _target = new() { Width = 70 };
    private readonly Label _state = new() { AutoSize = true, Text = "nicht verbunden", Padding = new Padding(0, 6, 0, 0) };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font(FontFamily.GenericMonospace, 9f) };
    private readonly TableLayoutPanel _grid = new() { AutoSize = true, ColumnCount = 10, Dock = DockStyle.Top, Padding = new Padding(6) };
    private readonly List<ZoneRow> _rows = new();
    private bool _loading;

    public MainForm()
    {
        Text = "MSI X370 Carbon RGB (MS-7A32)";
        Width = 1100; Height = 760;
        _cfg = AppConfig.Load(_configPath);

        var probe = Btn("Probe", async () => Log(await Hw(d => d.Probe().Report, needUnlock: false)));
        var unlock = Btn("Schreiben freigeben", async () =>
        {
            if (!_force.Checked) { Log("Erst 'Ich weiß, was ich tue' anhaken."); return; }
            Log(await Hw(d => { d.UnlockWrites(true); _unlocked = true; return "Schreiben freigegeben (Probe OK)."; }, needUnlock: false));
            UpdateState();
        });
        var apply = Btn("Profil anwenden", async () => Log("Geschrieben:\n" + await Hw(d => d.ApplyProfile(_cfg))));
        var off = Btn("Alles aus", async () => Log(await Hw(d => { d.Off(Zones.AllMask); return "Alle Zonen aus."; })));
        var save = Btn("Speichern", () => { _cfg.Save(_configPath); Log($"Gespeichert: {_configPath}"); return Task.CompletedTask; });
        var load = Btn("Neu laden", () => { _cfg = AppConfig.Load(_configPath); RefreshRows(); Log("Profil geladen."); return Task.CompletedTask; });
        var defaults = Btn("Messwerte (Standard)", () => { _cfg = AppConfig.CreateDefault(); RefreshRows(); Log("Standardprofil (Messung 26.11.) geladen, noch nicht gespeichert."); return Task.CompletedTask; });
        var useTarget = Btn("Ziel auf alle Zonen", () =>
        {
            try { _cfg.SetTarget(Rgb.Parse(_target.Text)); } catch (Exception e) { Log(e.Message); return Task.CompletedTask; }
            RefreshRows();
            foreach (var r in _rows.Where(r => Zones.Main.Contains(r.Zone))) QueueLive(r);
            Log(Program.Describe(_cfg));
            return Task.CompletedTask;
        });
        var autoOn = Btn("Autostart an", () => Run(() =>
        {
            if (!_force.Checked) return "Erst 'Ich weiß, was ich tue' anhaken.";
            _cfg.Save(_configPath);
            return Autostart.Install(_configPath);
        }));
        var autoOff = Btn("Autostart aus", () => Run(Autostart.Uninstall));

        var bar1 = Flow(probe, _force, unlock, _live, _state);
        var bar2 = Flow(new Label { Text = "SignalRGB-Ziel #", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, _target, useTarget,
                        apply, off, save, load, defaults, autoOn, autoOff, _showSingles);

        BuildGrid();
        _showSingles.CheckedChanged += (_, _) => { foreach (var r in _rows.Where(r => r.Zone.Name.StartsWith("rand") && r.Zone.Name != "rand")) r.SetVisible(_showSingles.Checked); };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 430 };
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(_grid);
        split.Panel1.Controls.Add(scroll);
        split.Panel2.Controls.Add(_log);
        Controls.Add(split);
        Controls.Add(bar2);
        Controls.Add(bar1);

        RefreshRows();
        FormClosed += (_, _) => _bus?.Dispose();
        Shown += async (_, _) => Log(await Hw(d => d.Probe().Report, needUnlock: false));
    }

    // ------------------------------------------------------------------ layout

    private static FlowLayoutPanel Flow(params Control[] c)
    {
        var f = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 4, 6, 0), WrapContents = true };
        f.Controls.AddRange(c);
        return f;
    }

    private Button Btn(string text, Func<Task> action)
    {
        var b = new Button { Text = text, AutoSize = true };
        b.Click += async (_, _) =>
        {
            b.Enabled = false;
            try { await action(); }
            catch (Exception e) { Log("Fehler: " + e.Message); }
            finally { b.Enabled = true; }
        };
        return b;
    }

    private void BuildGrid()
    {
        string[] heads = { "Zone", "Farbe", "Hex", "kalibriert", "Helligkeit", "", "Modus", "Ausgabe", "", "" };
        foreach (var h in heads) _grid.Controls.Add(new Label { Text = h, AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        foreach (var z in Zones.ApplyOrder)
        {
            var r = new ZoneRow(this, z);
            r.AddTo(_grid);
            if (z.Name.StartsWith("rand") && z.Name != "rand") r.SetVisible(false);
            _rows.Add(r);
        }
    }

    private void RefreshRows()
    {
        _loading = true;
        _target.Text = _cfg.Target;
        foreach (var r in _rows) r.Load(_cfg);
        _loading = false;
    }

    private void UpdateState()
    {
        _state.Text = _unlocked ? "Schreiben freigegeben" : _dev is null ? "nicht verbunden" : "verbunden (nur lesen)";
        _live.Enabled = _unlocked;
    }

    private void Log(string s) =>
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {s.Replace("\n", Environment.NewLine)}{Environment.NewLine}");

    // ------------------------------------------------------------------ hardware

    private async Task<string> Hw(Func<MysticV2, string> f, bool needUnlock = true)
    {
        if (needUnlock && !_unlocked) return "Schreiben nicht freigegeben ('Ich weiß, was ich tue' + 'Schreiben freigeben').";
        await _hw.WaitAsync();
        try
        {
            return await Task.Run(() =>
            {
                if (_dev is null)
                {
                    _bus = new SmbusPiix4(null);
                    _dev = new MysticV2(_bus);
                }
                return f(_dev);
            });
        }
        catch (Exception e) { return "Fehler: " + e.Message; }
        finally
        {
            _hw.Release();
            UpdateState();
        }
    }

    private async Task Run(Func<string> f)
    {
        try { Log(await Task.Run(f)); } catch (Exception e) { Log("Fehler: " + e.Message); }
    }

    /// <summary>Debounced live write of a single zone.</summary>
    internal void QueueLive(ZoneRow r)
    {
        if (_loading || !_live.Checked || !_unlocked) return;
        if (_pending.Remove(r.Zone.Name, out var old)) old.Cancel();
        var cts = new CancellationTokenSource();
        _pending[r.Zone.Name] = cts;
        _ = Task.Delay(300, cts.Token).ContinueWith(async t =>
        {
            if (t.IsCanceled) return;
            var p = _cfg.Profile(r.Zone);
            var outc = _cfg.Output(r.Zone);
            string res = await Hw(d =>
            {
                d.ApplyZone(r.Zone.Mask, p.Enabled ? p.Mode : "off", outc, p.Speed);
                return $"live {r.Zone.Name}: {(p.Enabled ? p.Mode : "off")} {outc}";
            });
            BeginInvoke(new Action(() => Log(res)));
        }, TaskScheduler.Default);
    }

    internal async Task SendZone(ZoneRow r)
    {
        var p = _cfg.Profile(r.Zone);
        var outc = _cfg.Output(r.Zone);
        Log(await Hw(d => { d.ApplyZone(r.Zone.Mask, p.Mode, outc, p.Speed); return $"{r.Zone.Name}: {p.Mode} {outc}"; }));
    }

    internal AppConfig Cfg => _cfg;
    internal bool Loading => _loading;

    // ------------------------------------------------------------------ one row per zone

    internal sealed class ZoneRow
    {
        private readonly MainForm _f;
        public ZoneDef Zone { get; }
        private readonly CheckBox _en;
        private readonly Button _swatch = new() { Width = 40, Height = 22, FlatStyle = FlatStyle.Flat };
        private readonly TextBox _hex = new() { Width = 64 };
        private readonly CheckBox _cal = new() { AutoSize = true };
        private readonly TrackBar _bright = new() { Minimum = 0, Maximum = 100, TickFrequency = 10, Width = 140, AutoSize = false, Height = 26 };
        private readonly Label _brightVal = new() { AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        private readonly ComboBox _mode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
        private readonly Label _out = new() { AutoSize = true, Padding = new Padding(0, 6, 0, 0), Font = new Font(FontFamily.GenericMonospace, 9f) };
        private readonly Panel _outSwatch = new() { Width = 30, Height = 20, BorderStyle = BorderStyle.FixedSingle };
        private readonly Button _calBtn = new() { Text = "Kal…", AutoSize = true };
        private readonly Button _send = new() { Text = "Senden", AutoSize = true };
        private Control[] All => new Control[] { _en, _swatch, _hex, _cal, _bright, _brightVal, _mode, Pair(_outSwatch, _out), _calBtn, _send };
        private Control? _pair;

        public ZoneRow(MainForm f, ZoneDef z)
        {
            _f = f; Zone = z;
            _en = new CheckBox { Text = z.Name, AutoSize = true };
            new ToolTip().SetToolTip(_en, $"{z.Label}  Maske {z.MaskText}");
            _mode.Items.AddRange(new object[] { "static", "breathing", "flashing", "doubleflash", "off" });

            _swatch.Click += (_, _) =>
            {
                using var d = new ColorDialog { Color = _swatch.BackColor, FullOpen = true };
                if (d.ShowDialog(f) == DialogResult.OK) _hex.Text = $"{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}";
            };
            _hex.TextChanged += (_, _) => Changed();
            _en.CheckedChanged += (_, _) => Changed();
            _cal.CheckedChanged += (_, _) => Changed();
            _bright.ValueChanged += (_, _) => Changed();
            _mode.SelectedIndexChanged += (_, _) => Changed();
            _calBtn.Click += (_, _) => { using var d = new CalibrationDialog(f, this); d.ShowDialog(f); };
            _send.Click += async (_, _) => await f.SendZone(this);
        }

        private Control Pair(Control a, Control b)
        {
            if (_pair is not null) return _pair;
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            p.Controls.Add(a); p.Controls.Add(b);
            return _pair = p;
        }

        public void AddTo(TableLayoutPanel g) { foreach (var c in All) g.Controls.Add(c); }
        public void SetVisible(bool v) { foreach (var c in All) c.Visible = v; }

        public void Load(AppConfig cfg)
        {
            var p = cfg.Profile(Zone);
            _en.Checked = p.Enabled;
            _hex.Text = p.Color;
            _cal.Checked = p.Calibrated;
            _bright.Value = (int)Math.Round(Math.Clamp(p.Brightness, 0, 1) * 100);
            _mode.SelectedItem = p.Mode;
            UpdateOutput();
        }

        private void Changed()
        {
            if (_f.Loading) { UpdateOutput(); return; }
            var p = _f.Cfg.Profile(Zone);
            p.Enabled = _en.Checked;
            p.Calibrated = _cal.Checked;
            p.Brightness = _bright.Value / 100.0;
            p.Mode = (string?)_mode.SelectedItem ?? "static";
            try { p.Color = Rgb.Parse(_hex.Text).ToString(); _hex.BackColor = SystemColors.Window; }
            catch { _hex.BackColor = Color.MistyRose; return; }
            UpdateOutput();
            _f.QueueLive(this);
        }

        public void UpdateOutput()
        {
            _brightVal.Text = $"{_bright.Value}%";
            try
            {
                var c = Rgb.Parse(_hex.Text);
                _swatch.BackColor = Color.FromArgb(c.R, c.G, c.B);
                var o = _f.Cfg.Output(Zone);
                _out.Text = $"-> {o}";
                _outSwatch.BackColor = Color.FromArgb(o.R, o.G, o.B);
            }
            catch { _out.Text = "-> ?"; }
        }

        /// <summary>Calibration changed (shared key): refresh and preview.</summary>
        public void CalibrationChanged() { UpdateOutput(); _f.QueueLive(this); }
    }

    // ------------------------------------------------------------------ calibration dialog

    private sealed class CalibrationDialog : Form
    {
        public CalibrationDialog(MainForm f, ZoneRow row)
        {
            var key = row.Zone.CalibrationKey;
            Text = $"Kalibrierung '{key}'" + (key != row.Zone.Name ? $" (gilt auch für {row.Zone.Name})" : "");
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; StartPosition = FormStartPosition.CenterParent;
            if (!f.Cfg.Calibration.TryGetValue(key, out var cal)) f.Cfg.Calibration[key] = cal = new Calibration();

            var t = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, Padding = new Padding(10) };
            t.Controls.Add(new Label()); foreach (var h in new[] { "R", "G", "B" }) t.Controls.Add(new Label { Text = h, AutoSize = true });

            NumericUpDown Num(double v, double min, double max, int dec, Action<double> set)
            {
                var n = new NumericUpDown { DecimalPlaces = dec, Minimum = (decimal)min, Maximum = (decimal)max, Increment = dec >= 3 ? 0.01m : 0.05m, Value = (decimal)Math.Clamp(v, min, max), Width = 80 };
                n.ValueChanged += (_, _) =>
                {
                    set((double)n.Value);
                    foreach (var r in f._rows.Where(r => r.Zone.CalibrationKey == key)) r.CalibrationChanged();
                };
                return n;
            }

            t.Controls.Add(new Label { Text = "Gain", AutoSize = true });
            for (int i = 0; i < 3; i++) { int k = i; t.Controls.Add(Num(cal.Gain[k], 0, 8, 4, v => cal.Gain[k] = v)); }
            t.Controls.Add(new Label { Text = "Gamma", AutoSize = true });
            for (int i = 0; i < 3; i++) { int k = i; t.Controls.Add(Num(cal.Gamma[k], 0.2, 5, 2, v => cal.Gamma[k] = v)); }

            var info = new Label
            {
                AutoSize = true, MaximumSize = new Size(380, 0),
                Text = "Ausgabe = 255 · Gain · (Eingang/255 · Helligkeit)^Gamma, je Kanal.\n" +
                       "Wirkt nur bei Zonen mit 'kalibriert'. Mit Live-Vorschau sofort sichtbar.\n" +
                       (cal.Note is null ? "" : "Notiz: " + cal.Note),
            };
            t.Controls.Add(info); t.SetColumnSpan(info, 4);
            var ok = new Button { Text = "Schließen", DialogResult = DialogResult.OK, AutoSize = true };
            t.Controls.Add(ok);
            AcceptButton = ok;
            Controls.Add(t);
        }
    }
}
