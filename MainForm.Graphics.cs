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
        /// <summary>What a value of an option is called: a render or grass distance as a percentage of the game's own.</summary>
        static string ValueName(LarpSettings.Option o, string v) =>
            v == "default" ? L.T("Default")
            : (o.Key == "lod_scale" || o.Key == "grass_lod") && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) ? (d * 100).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " %"
            : ValueNames.TryGetValue(v, out string n) ? L.T(n) : v;

        static readonly Dictionary<string, string> ValueNames = new Dictionary<string, string>
        {
            ["off"] = "Off", ["on"] = "On", ["boost"] = "Boost", ["dlss"] = "DLSS", ["fsr"] = "FSR",
            ["quality"] = "Quality", ["balanced"] = "Balanced", ["performance"] = "Performance", ["ultra performance"] = "Ultra perf.",
            ["full"] = "Full", ["1 level down"] = "1 level down", ["2 levels down"] = "2 levels down",
            ["low"] = "Low", ["medium"] = "Medium", ["high"] = "High", ["ultra"] = "Ultra",
            ["native"] = "Native", ["ultra quality"] = "Ultra quality", ["centered"] = "Centered", ["screen edges"] = "Screen edges",
            ["dittosr"] = "DittoSR", ["mvfg"] = "MVFG", ["ditto"] = "Ditto",
        };

        readonly List<Control> gameOptionRows = new List<Control>();
        /// <summary>Locks larp's graphics settings while the game runs, and reads them again after (null without them).</summary>
        Action<bool> gameGraphicsRunning;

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

        /// <summary>The notes under a group's title.</summary>
        static string GroupNote(string group, bool tested)
        {
            switch (group)
            {
                case "picture": return "Options larp knows work. Default leaves the game's own.";
                case "framegen": return "Frame generation adds frames between the game's own: smoother, with a little more delay.";
                case "distance": return "How far away things keep their detail, as a part of the game's own distance.";
                case "quality": return "The game's own quality levels.";
                case "shadows": return "The game itself has no Off for sun shadows, light shadows and ray tracing: Low is the least it does. Lowest sets every one of them to Low and switches the others off.";
                case "reflections": return "The game has no Off for reflections and mirrors either: Low is the least. Water reflections can be switched off.";
                case "effects": return tested ? "Motion blur is the game's own." : null;
                case "textures": return tested ? "Texture detail lowers what larp asks the card for: less video memory, softer textures." : "The game's own texture settings.";
                default: return null;
            }
        }

        /// <summary>larp's graphics options (LarpSettings), group by group as Darner's: a preset and auto-detect first,
        /// then a row of choices each (Default, the game's own, and larp's values), and a Lowest button on the groups
        /// where less work is a choice.</summary>
        void AddGameGraphics(Action<Control> add)
        {
            string file = GameSettingsFile();
            var now = ReadSectioned(file);
            var segs = new Dictionary<string, (IChoice Seg, string[] Values)>();
            // what this PC can't run is marked in the upscaler and frame generator lists
            var features = Hardware.LarpFeatures(LarpCard(), pkg.Bin);
            bool showing = false;
            string[] presets = { "default", "low", "medium", "high", "ultra" };
            var presetSeg = new Segments(presets.Select(v => v == "default" ? L.T("Default") : L.T(ValueNames[v])).Concat(new[] { L.T("Custom") }).ToArray());
            presetSeg.Enabled = file != null;

            void ShowPreset()
            {
                int at = Array.FindIndex(presets, p => LarpSettings.Options.All(o =>
                {
                    string want = LarpSettings.PresetValue(p, o);
                    if (want == null) return true;
                    var x = segs[o.Key];
                    return x.Values[x.Seg.Index].Equals(want, StringComparison.OrdinalIgnoreCase);
                }));
                presetSeg.Index = at < 0 ? presets.Length : at;
                presetSeg.Invalidate();
            }
            void Saved()
            {
                SetStatus(game != null ? L.T("Saved. The game uses it the next time it starts.") : L.T("Saved."), Theme.Good);
                NoteGameRestart();
            }
            // several options at once, the rows following
            bool SetMany(IEnumerable<KeyValuePair<string, string>> values)
            {
                try
                {
                    showing = true;
                    foreach (var kv in values)
                    {
                        var o = LarpSettings.Options.First(x => x.Key == kv.Key);
                        var x2 = segs[o.Key];
                        int i = Array.FindIndex(x2.Values, v => v.Equals(kv.Value, StringComparison.OrdinalIgnoreCase));
                        if (i < 0) continue;
                        x2.Seg.Index = i;
                        WriteSectioned(GameSettingsFile() ?? file, o.Section, o.Key, x2.Values[i]);
                    }
                }
                catch (Exception ex) { SetStatus("settings.ini: " + ex.Message, Theme.Bad); return false; }
                finally { showing = false; }
                ShowPreset();
                return true;
            }

            // every control of this section, locked while the game runs: larp's F10 menu saves the file as it read it at
            // start (crates/larp-hle/src/settings/menu.rs), which would undo a change made here meanwhile
            var locked = new List<Control>();
            void Lockable(Control c) { c.Enabled = file != null; locked.Add(c); }

            add(SectionLabel(L.T("PRESET")));
            add(Note(file == null
                ? L.T("These are written into larp's settings file, which larp makes the first time the game runs: start the game once, then set them here.")
                : L.T("Read when the game starts. While it runs they are locked here: change them in its F10 menu, which saves them too. Default leaves the game's own.")));
            presetSeg.Changed += (s, e) =>
            {
                if (presetSeg.Index >= presets.Length) { ShowPreset(); return; } // Custom: what the options below say
                string preset = presets[presetSeg.Index];
                if (SetMany(LarpSettings.Options.Select(o => new KeyValuePair<string, string>(o.Key, LarpSettings.PresetValue(preset, o))).Where(kv => kv.Value != null))) Saved();
            };
            Lockable(presetSeg);
            add(OptionRow(L.T("Preset"), presetSeg));
            add(Note(L.T("A preset sets texture detail and the game's quality levels, which are among the untested settings below.")));
            var auto = Pill(L.T("AUTO-DETECT FOR THIS PC"));
            Lockable(auto);
            auto.Click += (s, e) =>
            {
                if (Dialog.Show(this, L.T("Auto-detect larp's settings?"),
                        L.T("Ignition looks at this PC (graphics card, video memory, screen) and picks the resolution, the upscaler and its mode, Reflex, texture detail and a preset for it. They replace the settings you set, your own included."),
                        new[] { L.T("Cancel"), L.T("Auto-detect") }) != 1) return;
                var screen = System.Windows.Forms.Screen.FromControl(this).Bounds;
                var (values, why) = LarpSettings.Detect(LarpSettings.DetectCard(), screen.Width, screen.Height);
                Log("auto-detect: " + why);
                if (SetMany(values)) { SetStatus(L.T("Picked settings for this PC. The Log tab says what and why."), Theme.Good); NoteGameRestart(); }
            };
            add(auto);

            // larp's own split: the options whose effect it read in the game's code first, then those it passes on
            // untested (larp_game::settings, Page::Picture and Page::Untested)
            foreach (bool tested in new[] { true, false })
            {
                if (!tested)
                {
                    add(SectionLabel(L.T("UNTESTED GAME SETTINGS")));
                    add(Note(L.T("larp puts these into the game's own settings when it starts, but larp's authors haven't confirmed the game uses them: many may change nothing, render distance and shadows included. For more frames, lower the resolution or the upscaler mode, or texture detail, above.")));
                }
                foreach (var (group, title) in LarpSettings.Groups)
                {
                    var mine = LarpSettings.Options.Where(x => x.Group == group && (x.Section == "picture") == tested).ToList();
                    if (mine.Count == 0) continue;
                    add(SectionLabel(L.T(title)));
                    string note = GroupNote(group, tested);
                    if (note != null) add(Note(L.T(note)));
                    var lowered = mine.Select(o => new KeyValuePair<string, string>(o.Key, LarpSettings.Lowest(o))).Where(kv => kv.Value != null).ToList();
                    if (LarpSettings.LowestGroups.Contains(group) && lowered.Count > 0)
                    {
                        var lowest = Pill(group == "shadows" ? L.T("OFF / LOWEST") : L.T("LOWEST"));
                        Lockable(lowest);
                        lowest.Click += (s, e) => { if (SetMany(lowered)) Saved(); };
                        add(lowest);
                    }
                    foreach (var o in mine)
                    {
                        var values = new[] { "default" }.Concat(o.Values).ToArray();
                        bool notHere(string v) => Hardware.LarpCan(features, o.Key, v) == false;
                        var names = values.Select(v => ValueName(o, v) + (notHere(v) ? " (" + L.T("not on this PC") + ")" : "")).ToArray();
                        // a switch for a few short values, a dropdown for the rest and for a list with values marked
                        IChoice seg = values.Length > 5 || o.Key == "upscaler_mode" || o.Key == "upscaler_sharpening" || values.Any(notHere)
                            ? (IChoice)new Picker(names) : new Segments(names);
                        string cur = now.TryGetValue(o.Section + "/" + o.Key, out string c) ? c : "default";
                        int sel = Array.FindIndex(values, v => v.Equals(cur, StringComparison.OrdinalIgnoreCase));
                        seg.Index = sel < 0 ? 0 : sel;
                        Lockable((Control)seg);
                        var opt = o;
                        segs[o.Key] = (seg, values);
                        seg.Changed += (s, e) =>
                        {
                            if (showing) return;
                            ShowPreset();
                            try { WriteSectioned(GameSettingsFile() ?? file, opt.Section, opt.Key, values[seg.Index]); }
                            catch (Exception ex) { SetStatus("settings.ini: " + ex.Message, Theme.Bad); return; }
                            Saved();
                        };
                        var row = OptionRow(L.Sentence(L.T(o.Caption)), (Control)seg);
                        gameOptionRows.Add(row);
                        add(row);
                    }
                }
            }

            // locked while the game runs; after it, what F10 saved meanwhile shows here
            gameGraphicsRunning = running =>
            {
                string f = GameSettingsFile();
                foreach (var c in locked) c.Enabled = !running && f != null;
                if (running || f == null) return;
                var read = ReadSectioned(f);
                showing = true;
                try
                {
                    foreach (var o in LarpSettings.Options)
                    {
                        var x = segs[o.Key];
                        string cur = read.TryGetValue(o.Section + "/" + o.Key, out string v) ? v : "default";
                        int i = Array.FindIndex(x.Values, val => val.Equals(cur, StringComparison.OrdinalIgnoreCase));
                        x.Seg.Index = i < 0 ? 0 : i;
                        ((Control)x.Seg).Invalidate();
                    }
                }
                finally { showing = false; }
                ShowPreset();
            };
            if (game != null) gameGraphicsRunning(true);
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
