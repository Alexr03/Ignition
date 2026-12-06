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
                if (at >= 0) lines[at] = key + " = " + value; else lines.Insert(end, key + " = " + value);
            }
            File.WriteAllLines(file, lines);
        }

        /// <summary>The game's options, a row of choices each: Default (the game's own) and larp's values.</summary>
        void AddGameGraphics(Action<Control> add)
        {
            string file = GameSettingsFile();
            var now = ReadSectioned(file);
            add(Note(file == null
                ? L.T("These are written into larp's settings file, which larp makes the first time the game runs: start the game once, then set them here.")
                : L.T("Read when the game starts; the F10 menu in the game changes them too. Default leaves the game's own.")));
            bool untestedShown = false;
            foreach (var o in GameOptions)
            {
                if (o.Section == "untested" && !untestedShown)
                {
                    untestedShown = true;
                    add(Note(L.T("The game's own quality settings. larp passes them on but hasn't tested what each one changes: some may change little or nothing.")));
                }
                var values = new[] { "default" }.Concat(o.Values).ToArray();
                var seg = new Segments(values.Select(v => v == "default" ? L.T("Default") : ValueNames.TryGetValue(v, out string n) ? L.T(n) : v).ToArray());
                string cur = now.TryGetValue(o.Section + "/" + o.Key, out string c) ? c : "default";
                int sel = Array.FindIndex(values, v => v.Equals(cur, StringComparison.OrdinalIgnoreCase));
                seg.Index = sel < 0 ? 0 : sel;
                seg.Enabled = file != null;
                var opt = o;
                seg.Changed += (s, e) =>
                {
                    try { WriteSectioned(GameSettingsFile() ?? file, opt.Section, opt.Key, values[seg.Index]); }
                    catch (Exception ex) { SetStatus("settings.ini: " + ex.Message, Theme.Bad); return; }
                    SetStatus(game != null ? L.T("Saved. The game uses it the next time it starts.") : L.T("Saved."), Theme.Good);
                };
                // the option's name on the left, its choices on the right, one line each
                var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Top, Height = S(44), Margin = new Padding(0, 0, 0, S(6)) };
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(190)));
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                row.Controls.Add(new Label
                {
                    Text = L.Sentence(L.T(o.Caption)), AutoSize = false, Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
                    ForeColor = Theme.Text, Font = Theme.Body, Margin = new Padding(S(1), 0, S(8), 0), UseMnemonic = false,
                }, 0, 0);
                seg.Dock = DockStyle.Fill; seg.Margin = new Padding(0, S(3), 0, S(3));
                row.Controls.Add(seg, 1, 0);
                gameOptionRows.Add(row);
                add(row);
            }
        }
    }

    /// <summary>A row of choices on one rounded track, the chosen one filled in the accent: the game's graphics options.</summary>
    sealed class Segments : Control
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
}
