// The game's own graphics options in Settings > Graphics: written into larp's settings file, data\<title id>\
// settings.ini, which larp makes with every option at "default" the first time the game runs and reads when it
// starts. The [picture] options are ones larp knows work; the [untested] ones (shadows, ray tracing, reflections …)
// are the game's own quality settings, which larp passes on without knowing what each changes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Ignition
{
    partial class MainForm
    {
        static readonly string[] Quality = { "low", "medium", "high", "ultra" };
        // section, key, the caption (in capitals, as the other captions), and the values larp takes
        static readonly (string Section, string Key, string Caption, string[] Values)[] GameOptions =
        {
            ("picture", "resolution", "RESOLUTION", new[] { "3840x2160", "2560x1440", "1920x1080", "1280x720" }),
            ("picture", "upscaler", "UPSCALER", new[] { "off", "dlss", "fsr" }),
            ("picture", "upscaler_mode", "UPSCALER MODE", new[] { "quality", "balanced", "performance", "ultra performance" }),
            ("picture", "upscaler_sharpening", "SHARPENING", new[] { "off", "0.2", "0.5", "0.8", "1" }),
            ("picture", "frame_generation", "FRAME GENERATION", new[] { "off", "2x", "3x", "4x" }),
            ("picture", "reflex", "NVIDIA REFLEX", new[] { "off", "on", "boost" }),
            ("picture", "texture_detail", "TEXTURE DETAIL", new[] { "full", "1 level down", "2 levels down" }),
            ("untested", "directional_shadow_quality", "SUN SHADOWS", Quality),
            ("untested", "local_shadow_quality", "LIGHT SHADOWS", Quality),
            ("untested", "bvh_quality", "RAY TRACING", Quality),
            ("untested", "reflection_quality", "REFLECTIONS", Quality),
            ("untested", "global_illumination_quality", "GLOBAL ILLUMINATION", Quality),
            ("untested", "lighting_quality", "LIGHTING", Quality),
            ("untested", "volumetrics_quality", "FOG AND LIGHT SHAFTS", Quality),
            ("untested", "water_quality", "WATER", Quality),
            ("untested", "particle_quality", "PARTICLES", Quality),
        };

        static readonly Dictionary<string, string> ValueNames = new Dictionary<string, string>
        {
            ["off"] = "Off", ["on"] = "On", ["boost"] = "Boost", ["dlss"] = "DLSS", ["fsr"] = "FSR",
            ["quality"] = "Quality", ["balanced"] = "Balanced", ["performance"] = "Performance", ["ultra performance"] = "Ultra perf.",
            ["full"] = "Full", ["1 level down"] = "1 level down", ["2 levels down"] = "2 levels down",
            ["low"] = "Low", ["medium"] = "Medium", ["high"] = "High", ["ultra"] = "Ultra",
        };

        readonly List<Control> gameOptionRows = new List<Control>();

        /// <summary>larp's settings file: data\&lt;title id&gt;\settings.ini, or where it will be (null before the first run).</summary>
        string GameSettingsFile()
        {
            try
            {
                if (!Directory.Exists(pkg.DataDir)) return null;
                var dirs = Directory.GetDirectories(pkg.DataDir)
                    .Where(d => Path.GetFileName(d).Length == 8 && (File.Exists(Path.Combine(d, "settings.ini")) || Directory.Exists(Path.Combine(d, "storage"))))
                    .ToList();
                var withFile = dirs.FirstOrDefault(d => File.Exists(Path.Combine(d, "settings.ini")));
                var dir = withFile ?? dirs.FirstOrDefault();
                return dir == null ? null : Path.Combine(dir, "settings.ini");
            }
            catch { return null; }
        }

        static Dictionary<string, string> ReadSectioned(string file)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (file == null || !File.Exists(file)) return d;
            string sec = "";
            foreach (var raw in File.ReadAllLines(file))
            {
                var t = raw.Trim();
                if (t.StartsWith("[") && t.EndsWith("]")) { sec = t.Substring(1, t.Length - 2).Trim(); continue; }
                if (t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                int eq = t.IndexOf('=');
                if (eq < 0) continue;
                string v = t.Substring(eq + 1).Split(';', '#')[0].Trim();
                d[sec + "/" + t.Substring(0, eq).Trim()] = v;
            }
            return d;
        }

        /// <summary>Sets one option, keeping the file's other lines and comments.</summary>
        static void WriteSectioned(string file, string section, string key, string value)
        {
            var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
            int head = lines.FindIndex(l => l.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase));
            if (head < 0) { lines.Add(""); lines.Add("[" + section + "]"); lines.Add(key + " = " + value); }
            else
            {
                int end = lines.FindIndex(head + 1, l => l.Trim().StartsWith("["));
                if (end < 0) end = lines.Count;
                int at = -1;
                for (int i = head + 1; i < end; i++)
                {
                    var t = lines[i].Trim();
                    int eq = t.IndexOf('=');
                    if (t.Length > 0 && t[0] != ';' && t[0] != '#' && eq > 0 && t.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) { at = i; break; }
                }
                if (at >= 0) lines[at] = key + " = " + value;
                else
                {
                    while (end > head + 1 && lines[end - 1].Trim().Length == 0) end--; // before the blank lines at its end
                    lines.Insert(end, key + " = " + value);
                }
            }
            File.WriteAllLines(file, lines);
        }

        /// <summary>The option's name on the left, its choices on the right, one line.</summary>
        TableLayoutPanel OptionRow(string name, Control seg)
        {
            var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Top, Height = S(44), Margin = new Padding(0, 0, 0, S(6)) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(190)));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.Controls.Add(new Label
            {
                Text = name, AutoSize = false, Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
                ForeColor = Theme.Text, Font = Theme.Body, Margin = new Padding(S(1), 0, S(8), 0), UseMnemonic = false,
            }, 0, 0);
            seg.Dock = DockStyle.Fill; seg.Margin = new Padding(0, S(3), 0, S(3));
            row.Controls.Add(seg, 1, 0);
            return row;
        }

        /// <summary>The game's options, a row of choices each: Default (the game's own) and larp's values.</summary>
        void AddGameGraphics(Action<Control> add)
        {
            string file = GameSettingsFile();
            var now = ReadSectioned(file);
            add(Note(file == null
                ? L.T("These are written into larp's settings file, which larp makes the first time the game runs: start the game once, then set them here.")
                : L.T("Read when the game starts; the F10 menu in the game changes them too. Default leaves the game's own.")));
            // the preset first: it sets the quality settings (and texture detail) together
            var segs = new Dictionary<string, (IChoice Seg, string[] Values)>();
            string[] presets = { "default", "low", "medium", "high", "ultra" };
            var presetSeg = new Segments(presets.Select(v => v == "default" ? L.T("Default") : L.T(ValueNames[v])).Concat(new[] { L.T("Custom") }).ToArray());
            presetSeg.Enabled = file != null;
            string PresetValue(string preset, (string Section, string Key, string Caption, string[] Values) o) =>
                preset == "default" ? "default"
                : o.Section == "untested" ? preset
                : o.Key == "texture_detail" ? (preset == "low" ? "2 levels down" : preset == "medium" ? "1 level down" : "full")
                : null; // left as it is
            void ShowPreset()
            {
                int at = Array.FindIndex(presets, p => GameOptions.All(o =>
                {
                    string want = PresetValue(p, o);
                    if (want == null) return true;
                    var x = segs[o.Key];
                    return x.Values[x.Seg.Index].Equals(want, StringComparison.OrdinalIgnoreCase);
                }));
                presetSeg.Index = at < 0 ? presets.Length : at;
                presetSeg.Invalidate();
            }
            presetSeg.Changed += (s, e) =>
            {
                if (presetSeg.Index >= presets.Length) { ShowPreset(); return; } // Custom: what the options below say
                string preset = presets[presetSeg.Index];
                try
                {
                    foreach (var o in GameOptions)
                    {
                        string want = PresetValue(preset, o);
                        if (want == null) continue;
                        var x = segs[o.Key];
                        x.Seg.Index = Math.Max(0, Array.IndexOf(x.Values, want));
                        WriteSectioned(GameSettingsFile() ?? file, o.Section, o.Key, want);
                    }
                }
                catch (Exception ex) { SetStatus("settings.ini: " + ex.Message, Theme.Bad); return; }
                SetStatus(game != null ? L.T("Saved. The game uses it the next time it starts.") : L.T("Saved."), Theme.Good); NoteGameRestart();
            };
            add(OptionRow(L.T("Preset"), presetSeg));

            bool untestedShown = false;
            foreach (var o in GameOptions)
            {
                if (o.Section == "untested" && !untestedShown)
                {
                    untestedShown = true;
                    add(Note(L.T("The game's own quality settings. larp passes them on but hasn't tested what each one changes: some may change little or nothing.")));
                }
                var values = new[] { "default" }.Concat(o.Values).ToArray();
                var names = values.Select(v => v == "default" ? L.T("Default") : ValueNames.TryGetValue(v, out string n) ? L.T(n) : v).ToArray();
                // a dropdown for the options with many values, a switch for the rest
                IChoice seg = o.Key == "resolution" || o.Key == "upscaler_mode" || o.Key == "upscaler_sharpening"
                    ? (IChoice)new Picker(names) : new Segments(names);
                string cur = now.TryGetValue(o.Section + "/" + o.Key, out string c) ? c : "default";
                int sel = Array.FindIndex(values, v => v.Equals(cur, StringComparison.OrdinalIgnoreCase));
                seg.Index = sel < 0 ? 0 : sel;
                ((Control)seg).Enabled = file != null;
                var opt = o;
                segs[o.Key] = (seg, values);
                seg.Changed += (s, e) =>
                {
                    ShowPreset();
                    try { WriteSectioned(GameSettingsFile() ?? file, opt.Section, opt.Key, values[seg.Index]); }
                    catch (Exception ex) { SetStatus("settings.ini: " + ex.Message, Theme.Bad); return; }
                    SetStatus(game != null ? L.T("Saved. The game uses it the next time it starts.") : L.T("Saved."), Theme.Good); NoteGameRestart();
                };
                var row = OptionRow(L.Sentence(L.T(o.Caption)), (Control)seg);
                gameOptionRows.Add(row);
                add(row);
            }
            ShowPreset();
        }
    }

    /// <summary>A row of choices on one rounded track, the chosen one filled in the accent: the game's graphics options.</summary>
    /// <summary>A choice among values: a row of segments or a dropdown.</summary>
    interface IChoice { int Index { get; set; } event EventHandler Changed; }

    sealed class Segments : Control, IChoice
    {
        static readonly System.Drawing.Font Face = Theme.Pick("Text Medium", 8.75f);
        static readonly System.Drawing.Font Bold = Theme.Pick("Text Bold", 8.75f);
        readonly string[] items;
        int index, hot = -1;
        readonly Fader slide;
        float from;
        public event EventHandler Changed;

        public Segments(string[] items)
        {
            this.items = items;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Dialog;
            Cursor = Cursors.Hand;
            slide = new Fader(this, 180);
        }

        public int Index { get => index; set { from = index; index = value; Invalidate(); } }

        float Cell => (Width - S(8)) / (float)items.Length;
        float S(float v) => v * DeviceDpi / 96f * Theme.Zoom;
        int At(System.Drawing.Point p) => Math.Max(0, Math.Min(items.Length - 1, (int)((p.X - S(4)) / Cell)));

        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            int i = At(e.Location);
            if (i == index) return;
            from = index; index = i;
            slide.Set(false); slide.To(true); // the fill slides from the old choice to the new one
            Invalidate();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = new System.Drawing.RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = Theme.RoundedExact(r, r.Height / 2))
            using (var b = new System.Drawing.SolidBrush(Theme.Field))
            using (var pen = new System.Drawing.Pen(Theme.DialogLine, 1f))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            float w = Cell, top = S(4), h = Height - S(8);
            if (hot >= 0 && hot != index && Enabled)
                using (var path = Theme.RoundedExact(new System.Drawing.RectangleF(S(4) + hot * w, top, w, h), h / 2))
                using (var b = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(22, Theme.Heading))) g.FillPath(b, path);
            float t = slide.Value, x = S(4) + (from + (index - from) * (t <= 0 ? 1 : t)) * w;
            using (var path = Theme.RoundedExact(new System.Drawing.RectangleF(x, top, w, h), h / 2))
            using (var b = new System.Drawing.SolidBrush(Enabled ? Theme.Accent : Theme.Muted)) g.FillPath(b, path);
            for (int i = 0; i < items.Length; i++)
            {
                var cell = System.Drawing.Rectangle.Round(new System.Drawing.RectangleF(S(4) + i * w, top, w, h));
                bool on = i == index;
                var ink = on ? Theme.OnAccent : !Enabled ? Theme.Muted : i == hot ? Theme.Heading : Theme.DialogText;
                TextRenderer.DrawText(g, items[i], Theme.Z(on ? Bold : Face), cell, ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>A dropdown on the settings card, in the design's colors: the chosen value and an arrow; a click opens the
    /// list.</summary>
    sealed class Picker : Control, IChoice
    {
        static readonly System.Drawing.Font Face = Theme.Pick("Text Medium", 9.25f);
        readonly string[] items;
        int index;
        ToolStripDropDown popup;
        bool open, hover;
        double closedAt = -1000;
        public event EventHandler Changed;

        public Picker(string[] items)
        {
            this.items = items;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Dialog;
            Cursor = Cursors.Hand;
        }

        public int Index { get => index; set { index = value; Invalidate(); } }
        float K => DeviceDpi / 96f * Theme.Zoom;

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            if (open) { popup?.Close(); return; }
            if (Anim.Now - closedAt < 250) return;
            popup?.Dispose();
            float k = K;
            var list = new ChoiceList(items, index, (int)(14 * k)) { Font = Theme.Z(Face) };
            list.Size = new System.Drawing.Size(Width, list.HeightFor(k));
            list.Picked += i =>
            {
                popup.Close();
                if (i != index) { index = i; Invalidate(); Changed?.Invoke(this, EventArgs.Empty); }
            };
            var host = new ToolStripControlHost(list) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = list.Size };
            popup = new ToolStripDropDown { Padding = Padding.Empty, Margin = Padding.Empty, DropShadowEnabled = false, AutoSize = false, Size = list.Size };
            popup.Items.Add(host);
            popup.Closed += (s, ev) => { open = false; closedAt = Anim.Now; Invalidate(); };
            open = true; Invalidate();
            popup.Show(this, new System.Drawing.Point(0, Height + (int)(4 * k)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float k = K;
            var r = new System.Drawing.RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = Theme.RoundedExact(r, r.Height / 2))
            using (var b = new System.Drawing.SolidBrush(hover || open ? Theme.FieldHover : Theme.Field))
            using (var pen = new System.Drawing.Pen(open ? Theme.Accent : Theme.DialogLine, 1f))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            var ink = Enabled ? Theme.Heading : Theme.Muted;
            TextRenderer.DrawText(g, items.Length > 0 ? items[index] : "", Theme.Z(Face),
                new System.Drawing.Rectangle((int)(16 * k), 0, Width - (int)(48 * k), Height), ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            float ax = Width - 22 * k, ay = Height / 2f, a = 4 * k;
            using (var pen = new System.Drawing.Pen(Enabled ? Theme.Text : Theme.Muted, 1.6f * k) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
                g.DrawLines(pen, new[] { new System.Drawing.PointF(ax - a, ay - a / 2), new System.Drawing.PointF(ax, ay + a / 2), new System.Drawing.PointF(ax + a, ay - a / 2) });
        }
    }

    /// <summary>A slider over a few stops (the frame rates), the value written at its right end.</summary>
    sealed class StopSlider : Control
    {
        static readonly System.Drawing.Font Face = Theme.Pick("Text Bold", 9.25f);
        readonly string[] labels;
        int index;
        bool drag, hover;
        public event EventHandler Changed;

        public StopSlider(string[] labels)
        {
            this.labels = labels;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Dialog;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public int Index { get => index; set { index = Math.Max(0, Math.Min(labels.Length - 1, value)); Invalidate(); } }
        float K => DeviceDpi / 96f * Theme.Zoom;
        float ValueWidth => 96 * K;
        float TrackLeft => 10 * K;
        float TrackRight => Width - ValueWidth - 14 * K;
        float X(int i) => TrackLeft + (TrackRight - TrackLeft) * i / Math.Max(1, labels.Length - 1);

        void Pick(int x)
        {
            int i = (int)Math.Round((x - TrackLeft) / Math.Max(1f, TrackRight - TrackLeft) * (labels.Length - 1));
            i = Math.Max(0, Math.Min(labels.Length - 1, i));
            if (i == index) return;
            index = i; Invalidate();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (Enabled && e.Button == MouseButtons.Left) { drag = true; Focus(); Pick(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) Pick(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int to = e.KeyCode == Keys.Left ? index - 1 : e.KeyCode == Keys.Right ? index + 1 : index;
            if (Enabled && to != index && to >= 0 && to < labels.Length) { index = to; Invalidate(); Changed?.Invoke(this, EventArgs.Empty); }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float k = K, cy = Height / 2f, th = 4 * k;
            using (var path = Theme.RoundedExact(new System.Drawing.RectangleF(TrackLeft, cy - th / 2, TrackRight - TrackLeft, th), th / 2))
            using (var b = new System.Drawing.SolidBrush(Theme.Field)) g.FillPath(b, path);
            float x = X(index);
            var accent = Enabled ? Theme.Accent : Theme.Muted;
            using (var path = Theme.RoundedExact(new System.Drawing.RectangleF(TrackLeft, cy - th / 2, Math.Max(th, x - TrackLeft), th), th / 2))
            using (var b = new System.Drawing.SolidBrush(accent)) g.FillPath(b, path);
            for (int i = 0; i < labels.Length; i++) // the stops
                using (var b = new System.Drawing.SolidBrush(i <= index ? accent : Theme.DialogLine))
                    g.FillEllipse(b, X(i) - 2 * k, cy - 2 * k, 4 * k, 4 * k);
            float r = (hover || drag ? 10 : 9) * k;
            using (var b = new System.Drawing.SolidBrush(accent)) g.FillEllipse(b, x - r, cy - r, r * 2, r * 2);
            using (var b = new System.Drawing.SolidBrush(Theme.Dialog)) g.FillEllipse(b, x - r / 2.6f, cy - r / 2.6f, r / 1.3f, r / 1.3f);
            TextRenderer.DrawText(g, labels[index], Theme.Z(Face),
                new System.Drawing.Rectangle((int)(Width - ValueWidth), 0, (int)ValueWidth, Height), Enabled ? Theme.Heading : Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }
}
