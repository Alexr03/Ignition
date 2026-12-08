// Small pieces drawn over the picture for the designs with their own arrangement (Design.Shell): a chip (a rounded
// label, with a dot or a badge), a two-way switch and the launcher's name beside its logo.
using System;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Ignition
{
    /// <summary>A rounded label: an optional colored dot or filled badge before the text, and an arrow after it when it
    /// can be clicked.</summary>
    sealed class Chip : OverlayControl
    {
        static readonly Font TextFont = Theme.Pick("Text Medium", 8.25f);
        static readonly Font BadgeFont = Theme.Pick("Text Bold", 7f);
        const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

        string badge;
        Color? dot;
        public string Badge { get => badge; set { badge = value; Invalidate(); } }
        public Color? Dot { get => dot; set { dot = value; Invalidate(); } }
        public Color Fill { get; set; } = Color.FromArgb(150, 12, 12, 14);
        public Color Line { get; set; } = Color.FromArgb(46, 255, 255, 255);
        public Color Ink { get; set; } = Color.White;
        public Color BadgeFill { get; set; } = Theme.Accent;
        public Color BadgeInk { get; set; } = Theme.OnAccent;
        /// <summary>Capitals with a little space between letters (the library's chips).</summary>
        public bool Caps { get; set; }
        bool clickable;
        public bool Clickable { get => clickable; set { clickable = value; Cursor = value ? Cursors.Hand : Cursors.Default; Invalidate(); } }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        float K => DeviceDpi / 96f * Theme.Zoom;
        string Shown => Caps ? Text.ToUpper(L.Culture) : Text;
        Font Face => Theme.Z(Caps ? BadgeFont : TextFont);

        public Size Preferred(Graphics g)
        {
            float k = K;
            int w = (int)(12 * k);
            if (dot.HasValue) w += (int)(14 * k);
            if (!string.IsNullOrEmpty(badge)) w += TextRenderer.MeasureText(g, badge, Theme.Z(BadgeFont), Size.Empty, Flags).Width + (int)(20 * k);
            w += Caps ? TabButton.SpacedWidth(g, Shown, Face, 0.8f * k) : TextRenderer.MeasureText(g, Shown, Face, Size.Empty, Flags).Width;
            if (clickable) w += (int)(18 * k);
            w += (int)(12 * k);
            return new Size(w, (int)(28 * k));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = K, hv = clickable ? hoverF.Value : 0;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = Theme.RoundedExact(r, r.Height / 2))
            {
                if (Fill.A > 0)
                    using (var b = new SolidBrush(Anim.Mix(Fill, Color.FromArgb(Math.Min(255, Fill.A + 40), Anim.Mix(Fill, Color.White, 0.12f)), hv)))
                        g.FillPath(b, path);
                if (Line.A > 0)
                    using (var pen = new Pen(Anim.Mix(Line, Color.FromArgb(Math.Min(255, Line.A + 70), Line), hv), 1f))
                        g.DrawPath(pen, path);
            }
            float x = 12 * k;
            if (!string.IsNullOrEmpty(badge))
            {
                var bf = Theme.Z(BadgeFont);
                var bs = TextRenderer.MeasureText(g, badge, bf, Size.Empty, Flags);
                var br = new RectangleF(4 * k, 4 * k, bs.Width + 14 * k, Height - 8 * k);
                using (var path = Theme.RoundedExact(br, br.Height / 2))
                using (var b = new SolidBrush(BadgeFill)) g.FillPath(b, path);
                TextRenderer.DrawText(g, badge, bf, Rectangle.Round(br), BadgeInk, Flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                x = br.Right + 8 * k;
            }
            if (dot.HasValue)
            {
                float d = 7 * k;
                using (var b = new SolidBrush(dot.Value)) g.FillEllipse(b, x, Height / 2f - d / 2, d, d);
                x += d + 7 * k;
            }
            var face = Face;
            var tr = new Rectangle((int)x, 0, Width - (int)x, Height);
            if (Caps) TabButton.DrawSpaced(g, Shown, face, new Rectangle(tr.X, 0, TabButton.SpacedWidth(g, Shown, face, 0.8f * k), Height), Ink, 0.8f * k);
            else TextRenderer.DrawText(g, Shown, face, tr, Ink, Flags | TextFormatFlags.VerticalCenter);
            if (clickable)
            {
                float ax = Width - 16 * k + 2 * k * hv, ay = Height / 2f, a = 3.5f * k;
                using (var pen = new Pen(Ink, 1.4f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLine(pen, ax - a * 1.6f, ay, ax + a * 0.4f, ay);
                    g.DrawLines(pen, new[] { new PointF(ax - a * 0.6f, ay - a), new PointF(ax + a * 0.4f, ay), new PointF(ax - a * 0.6f, ay + a) });
                }
            }
        }
    }

    /// <summary>Two choices side by side on a dark track, the chosen one white (the console, on the showcase's play card).</summary>
    sealed class SegmentSwitch : OverlayControl
    {
        static readonly Font Face = Theme.Pick("Text Bold", 9f);
        readonly string[] choices;
        int index, hot = -1;
        public event EventHandler Changed;

        public SegmentSwitch(params string[] choices) { this.choices = choices; Cursor = Cursors.Hand; }

        public int Index { get => index; set { if (index == value) return; index = value; Invalidate(); } }

        int At(Point p) => Math.Max(0, Math.Min(choices.Length - 1, p.X * choices.Length / Math.Max(1, Width)));

        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; base.OnEnabledChanged(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            int i = At(e.Location);
            if (i == index) return;
            index = i;
            Invalidate();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = DeviceDpi / 96f * Theme.Zoom;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = Theme.RoundedExact(r, 10 * k))
            using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
            using (var pen = new Pen(Color.FromArgb(30, 255, 255, 255), 1f))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            float w = (r.Width - 8 * k) / choices.Length;
            for (int i = 0; i < choices.Length; i++)
            {
                var seg = new RectangleF(r.X + 4 * k + i * w, r.Y + 4 * k, w, r.Height - 8 * k);
                bool on = i == index;
                if (on || i == hot && Enabled)
                    using (var path = Theme.RoundedExact(seg, 7 * k))
                    using (var b = new SolidBrush(on ? (Enabled ? Color.White : Color.FromArgb(150, 150, 150)) : Color.FromArgb(24, 255, 255, 255)))
                        g.FillPath(b, path);
                var c = on ? Color.FromArgb(17, 17, 17) : Enabled ? Color.FromArgb(205, 205, 210) : Color.FromArgb(120, 120, 120);
                TextRenderer.DrawText(g, choices[i], Theme.Z(Face), Rectangle.Round(seg), c,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>The launcher's logo with its name, "Ignition", beside it (or the logo alone, in the library's rail).</summary>
    sealed class BrandMark : OverlayControl
    {
        static readonly Font NameFont = Theme.Pick("Display Black", 13f);
        const string Name = "Ignition";
        public bool MarkOnly { get; set; }
        public Color Ink { get; set; } = Color.White;
        /// <summary>Leaves the logo out (while the opening draws it on its way to this place).</summary>
        public bool HideMark { get; set; }

        /// <summary>Where the logo is drawn, in the control.</summary>
        public RectangleF MarkRect => new RectangleF(0, 0, Height, Height);

        public int PreferredWidth(Graphics g)
        {
            if (MarkOnly) return Height;
            float k = DeviceDpi / 96f * Theme.Zoom;
            return Height + (int)(10 * k) + TextRenderer.MeasureText(g, Name, Theme.Z(NameFont), Size.Empty, TextFormatFlags.NoPadding).Width + 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (!HideMark) Theme.DrawMark(g, MarkRect);
            if (MarkOnly) return;
            float k = DeviceDpi / 96f * Theme.Zoom;
            var nf = Theme.Z(NameFont);
            TextRenderer.DrawText(g, Name, nf, new Rectangle(Height + (int)(10 * k), 0, Width, Height), Ink,
                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }
}

namespace Ignition
{
    /// <summary>The Settings card's groups as a row (showcase: pills; library: outlined filters) or a column (dashboard:
    /// a list with an accent bar), the group in view marked. A click asks for that group.</summary>
    sealed class SectionNav : Control
    {
        static readonly Font Face = Theme.Pick("Text Medium", 9.75f);
        static readonly Font BoldFace = Theme.Pick("Text Bold", 9.75f);
        const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        readonly string[] items;
        readonly string look;
        int current, hot = -1;
        public event Action<int> Picked;

        public SectionNav(string look, params string[] items)
        {
            this.look = look; this.items = look == "classic" ? items.Select(t => t.ToUpper(L.Culture)).ToArray() : items; // classic pills are in capitals
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Dialog;
            Cursor = Cursors.Hand;
        }

        public bool Vertical => look == "dashboard";
        public int Current { get => current; set { if (current == value) return; current = value; Invalidate(); } }

        float K => DeviceDpi / 96f * Theme.Zoom;
        /// <summary>Where the items start: lined up with the card's body.</summary>
        public int Inset { get; set; }

        Rectangle[] Boxes(Graphics g)
        {
            float k = K;
            var r = new Rectangle[items.Length];
            if (Vertical)
            {
                int y = (int)(16 * k), h = (int)(40 * k);
                for (int i = 0; i < items.Length; i++, y += h + (int)(4 * k))
                    r[i] = new Rectangle((int)(16 * k), y, Width - (int)(32 * k), h);
                return r;
            }
            int x = Inset, bh = (int)((look == "classic" ? 40 : 32) * k), top = (Height - bh) / 2;
            for (int i = 0; i < items.Length; i++)
            {
                int w = TextRenderer.MeasureText(g, items[i], Theme.Z(BoldFace), Size.Empty, Flags).Width + (int)((look == "classic" ? 44 : 30) * k);
                r[i] = new Rectangle(x, top, w, bh);
                x += w + (int)(8 * k);
            }
            return r;
        }

        int At(Point p)
        {
            using (var g = CreateGraphics())
            {
                var b = Boxes(g);
                for (int i = 0; i < b.Length; i++) if (b[i].Contains(p)) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = At(e.Location);
            if (h != hot) { hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = At(e.Location);
            if (e.Button != MouseButtons.Left || i < 0) return;
            Current = i;
            Picked?.Invoke(i);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = K;
            var boxes = Boxes(g);
            if (Vertical)
                using (var pen = new Pen(Theme.DialogLine, Math.Max(1f, k))) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            for (int i = 0; i < items.Length; i++)
            {
                var b = boxes[i];
                bool on = i == current, hv = i == hot;
                var font = Theme.Z(on ? BoldFace : Face);
                Color ink = on ? Theme.Heading : hv ? Anim.Mix(Theme.Muted, Theme.Heading, 0.6f) : Theme.Muted;
                switch (look)
                {
                    case "dashboard":
                        if (on || hv)
                            using (var br = new SolidBrush(Color.FromArgb(on ? 22 : 12, Theme.Heading))) g.FillRectangle(br, b);
                        if (on) using (var br = new SolidBrush(Theme.Accent)) g.FillRectangle(br, b.X, b.Y, 3 * k, b.Height);
                        TextRenderer.DrawText(g, items[i], font, new Rectangle(b.X + (int)(16 * k), b.Y, b.Width - (int)(20 * k), b.Height), ink, Flags | TextFormatFlags.EndEllipsis);
                        break;
                    case "library":
                        using (var path = Theme.RoundedExact(new RectangleF(b.X + 0.5f, b.Y + 0.5f, b.Width - 1, b.Height - 1), b.Height / 2f))
                        {
                            if (on) using (var br = new SolidBrush(Theme.Accent)) g.FillPath(br, path);
                            else using (var pen = new Pen(hv ? Theme.Muted : Theme.DialogLine, Math.Max(1f, k))) g.DrawPath(pen, path);
                        }
                        TextRenderer.DrawText(g, items[i], font, b, on ? Theme.OnAccent : ink, Flags | TextFormatFlags.HorizontalCenter);
                        break;
                    case "classic": // as the classic design's pills: white when picked, an outline otherwise
                        using (var path = Theme.RoundedExact(new RectangleF(b.X + 0.5f, b.Y + 0.5f, b.Width - 1, b.Height - 1), b.Height / 2f))
                        {
                            using (var br = new SolidBrush(on ? Theme.Primary : hv ? Theme.FieldHover : Theme.Field)) g.FillPath(br, path);
                            if (!on) using (var pen = new Pen(hv ? Theme.FieldLineFocus : Theme.FieldLine, 1.2f * k)) g.DrawPath(pen, path);
                        }
                        TextRenderer.DrawText(g, items[i], font, b, on ? Theme.OnPrimary : Theme.FieldText, Flags | TextFormatFlags.HorizontalCenter);
                        break;
                    default: // showcase
                        if (on || hv)
                            using (var path = Theme.RoundedExact(new RectangleF(b.X, b.Y, b.Width, b.Height), b.Height / 2f))
                            using (var br = new SolidBrush(Color.FromArgb(on ? 34 : 16, Theme.Heading))) g.FillPath(br, path);
                        TextRenderer.DrawText(g, items[i], font, b, ink, Flags | TextFormatFlags.HorizontalCenter);
                        break;
                }
            }
        }
    }
}
