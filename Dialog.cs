// The launcher's popups: a dark window with the mark, a small caption over a large title, a thin line,
// grey text and round-ended buttons (the main one white), in place of Windows' message boxes.
// The Settings page reuses the pieces: PillButton, PillRadio, BoxCheck and DialogHeader.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Ignition
{
    sealed class Dialog : Form
    {
        int result;
        readonly int cancelIndex;
        readonly List<PillButton> buttons = new List<PillButton>();
        Point dragFrom;

        /// <summary>Shows a popup and returns the index of the button pressed (cancel when closed by X or Esc).</summary>
        /// <param name="waitSeconds">The main button can be pressed only after this many seconds, counted down on it.</param>
        public static int Show(IWin32Window owner, string title, string body, string[] buttonTexts = null,
                               int primary = -1, int cancel = 0, int waitSeconds = 0)
        {
            buttonTexts = buttonTexts ?? new[] { L.T("OK") };
            if (primary < 0) primary = buttonTexts.Length - 1;
            using (var d = new Dialog(title, body, buttonTexts, primary, cancel, waitSeconds))
            {
                if (owner == null) d.StartPosition = FormStartPosition.CenterScreen;
                d.ShowDialog(owner);
                return d.result;
            }
        }

        readonly Timer waitTimer;

        Dialog(string title, string body, string[] buttonTexts, int primary, int cancel, int waitSeconds = 0)
        {
            cancelIndex = result = cancel;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Dialog;
            ForeColor = Theme.Text;
            Font = Theme.Z(Theme.Body);
            KeyPreview = true;
            DoubleBuffered = true;
            Text = title;

            int S(float v) => (int)Math.Round(v * DeviceDpi / 96f * Theme.Zoom);
            int W = S(780), right = S(44);

            var header = new DialogHeader(title) { Dock = DockStyle.Top };
            header.Height = header.PreferredHeight;
            header.CloseClicked += (s, e) => CloseWith(cancelIndex);
            Controls.Add(header);
            Drag(header);

            int left = header.TextLeft;

            // buttons, bottom right, the main one white; the popup widens when longer (translated) labels need it
            var labels = new List<PillButton>();
            int bh = S(54), gap = S(16), rowWidth = -gap;
            foreach (string t in buttonTexts)
            {
                var b = new PillButton(t, labels.Count == primary, 11f);
                labels.Add(b);
                if (labels.Count - 1 == primary && waitSeconds > 0) b.Text = Theme.Case(t) + "  (" + waitSeconds + ")"; // measured with the count
                rowWidth += Math.Max(S(170), b.TextWidth + S(64)) + gap;
            }
            W = Math.Max(W, rowWidth + left + right);

            var bodyLabel = new Label
            {
                Text = body, Font = Theme.Z(DialogHeader.BodyFont), ForeColor = Theme.DialogText, AutoSize = true,
                MaximumSize = new Size(W - left - right, 0), Location = new Point(left, header.Height + S(18)),
            };
            Controls.Add(bodyLabel);
            Drag(bodyLabel);

            int y = Math.Max(header.Height + S(110), bodyLabel.Location.Y + bodyLabel.PreferredHeight + S(56));
            int x = W - right;
            for (int i = buttonTexts.Length - 1; i >= 0; i--)
            {
                int index = i;
                var b = labels[i];
                int bw = Math.Max(S(170), b.TextWidth + S(64));
                x -= bw;
                b.Bounds = new Rectangle(x, y, bw, bh);
                b.Click += (s, e) => { if (b.Enabled) CloseWith(index); };
                Controls.Add(b);
                buttons.Add(b);
                x -= gap;
            }
            ClientSize = new Size(W, y + bh + S(36));
            Drag(this);

            if (waitSeconds > 0)
            {
                // the main button waits: disabled, counting down, then pressable
                var main = labels[primary];
                string text = Theme.Case(buttonTexts[primary]);
                int left2 = waitSeconds;
                main.Enabled = false;
                waitTimer = new Timer { Interval = 1000 };
                waitTimer.Tick += (s, e) =>
                {
                    left2--;
                    if (left2 > 0) { main.Text = text + "  (" + left2 + ")"; main.Invalidate(); return; }
                    waitTimer.Stop();
                    main.Text = text;
                    main.Enabled = true;
                    main.Invalidate();
                };
                Shown += (s, e) => waitTimer.Start();
                FormClosed += (s, e) => waitTimer.Dispose();
            }

            Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.DialogLine))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };
        }

        void Drag(Control c)
        {
            c.MouseDown += (s, e) => dragFrom = Cursor.Position;
            c.MouseMove += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                var p = Cursor.Position;
                Location = new Point(Location.X + p.X - dragFrom.X, Location.Y + p.Y - dragFrom.Y);
                dragFrom = p;
            };
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } // CS_DROPSHADOW
        }

        bool closing;

        /// <summary>Fades the popup out, then closes it with <paramref name="index"/> as the answer.</summary>
        void CloseWith(int index)
        {
            if (closing) return;
            closing = true;
            result = index;
            Anim.FadeForm(this, 0, 110, Close);
        }

        protected override void OnLoad(EventArgs e) { Opacity = 0; base.OnLoad(e); }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.RoundCorners(Handle); }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Anim.FadeForm(this, 1, 160);
            // focus the primary button, so Enter presses it
            foreach (var b in buttons) if (b.Primary && b.Enabled) b.Focus();
            if (waitTimer != null) foreach (var b in buttons) if (!b.Primary) { b.Focus(); break; } // Enter can't press the waiting one
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape) { CloseWith(cancelIndex); return true; }
            if (keyData == Keys.Enter && ActiveControl is PillButton pb) { if (pb.Enabled) pb.PerformClick(); return true; }
            return base.ProcessDialogKey(keyData);
        }
    }

    /// <summary>The top of a popup or card: the mark on the left, "Ignition" in small bold over a large
    /// title, a thin line under them, and an optional thin ✕ in the corner.</summary>
    sealed class DialogHeader : Control
    {
        internal static readonly Font CaptionFont = Theme.Pick("Text Bold", 8.25f);
        internal static readonly Font TitleFont = Theme.Pick("Display Regular", 28f);
        internal static readonly Font BodyFont = Theme.Pick("Text Regular", 11.25f);
        bool closeHover;
        readonly Fader closeF;

        public bool ShowClose { get; set; } = true;
        /// <summary>False for a card under a page title of its own (the library's): only the close button is drawn.</summary>
        public bool ShowTitle { get; set; } = true;
        public event EventHandler CloseClicked;

        public DialogHeader(string title)
        {
            Text = title;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Dialog;
            closeF = new Fader(this);
        }

        float S(float v) => v * DeviceDpi / 96f * Theme.Zoom;

        // The designs with their own arrangement have a header of their own: shorter, without the big mark and the
        // "Ignition" caption, the title in the design's display font.
        static string Look => Design.Current.Shell;
        static Font lookFont;
        static Font LookFont => lookFont ?? (lookFont = Look == "showcase" ? Theme.Pick("Display Black", 20f) : Theme.Display(Look == "library" ? 27f : 23f));

        /// <summary>Where the caption, the title and the text under the header start.</summary>
        public int TextLeft => Look == "classic" ? (int)S(120) : (int)S(36);
        public int PreferredHeight => (int)S(Look == "classic" ? 136 : Look == "library" ? 100 : 86);
        Rectangle CloseRect => new Rectangle(Width - (int)S(46), (int)S(12), (int)S(34), (int)S(30));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = ShowClose && CloseRect.Contains(e.Location);
            if (over != closeHover) { closeHover = over; Cursor = over ? Cursors.Hand : Cursors.Default; closeF.To(over); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { closeHover = false; closeF.To(false); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && ShowClose && CloseRect.Contains(e.Location)) CloseClicked?.Invoke(this, EventArgs.Empty);
            base.OnMouseClick(e);
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            switch (ShowTitle ? Look : "none")
            {
                case "showcase":
                {
                    // a small mark beside the title, a line across under them
                    var mark = new RectangleF(S(34), S(26), S(32), S(32));
                    Theme.DrawMark(g, mark);
                    var f = Theme.Z(LookFont);
                    int th = TextRenderer.MeasureText(g, Text, f, Size.Empty, TextFormatFlags.NoPadding).Height;
                    TextRenderer.DrawText(g, Text, f, new Point((int)S(80), (int)(mark.Y + mark.Height / 2 - th / 2f)), Theme.Heading, TextFormatFlags.NoPadding);
                    using (var pen = new Pen(Theme.DialogLine, Math.Max(1f, S(1))))
                        g.DrawLine(pen, S(34), S(78), Width - S(34), S(78));
                    break;
                }
                case "dashboard":
                {
                    // an accent bar before the title, a line across the whole card under it
                    var f = Theme.Z(LookFont);
                    int th = TextRenderer.MeasureText(g, Text, f, Size.Empty, TextFormatFlags.NoPadding).Height;
                    float y = S(42) - th / 2f;
                    using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, S(36), S(42) - S(13), S(4), S(26));
                    TextRenderer.DrawText(g, Text, f, new Point((int)S(50), (int)y), Theme.Heading, TextFormatFlags.NoPadding);
                    using (var pen = new Pen(Theme.DialogLine, Math.Max(1f, S(1))))
                        g.DrawLine(pen, 0, S(80), Width, S(80));
                    break;
                }
                case "library":
                {
                    // a big title with a short accent stroke under it, and no line
                    var f = Theme.Z(LookFont);
                    var ts = TextRenderer.MeasureText(g, Text, f, Size.Empty, TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, Text, f, new Point(TextLeft - (int)S(1), (int)S(30)), Theme.Heading, TextFormatFlags.NoPadding);
                    using (var path = Theme.RoundedExact(new RectangleF(TextLeft, S(34) + ts.Height, S(36), S(4)), S(2)))
                    using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, path);
                    break;
                }
                case "none": break;
                default:
                {
                    var mark = new RectangleF(S(40), S(44), S(58), S(58));
                    Theme.DrawMark(g, mark);
                    TextRenderer.DrawText(g, "Ignition", Theme.Z(CaptionFont), new Point(TextLeft + (int)S(2), (int)S(40)), Theme.Heading, TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, Text, Theme.Z(TitleFont), new Point(TextLeft - (int)S(3), (int)S(56)), Theme.Heading, TextFormatFlags.NoPadding);
                    using (var pen = new Pen(Theme.DialogLine, Math.Max(1f, S(1))))
                        g.DrawLine(pen, TextLeft, S(126), Width - S(44), S(126));
                    break;
                }
            }

            if (ShowClose)
            {
                var r = CloseRect;
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, a = S(6);
                using (var pen = new Pen(Anim.Mix(Theme.Muted, Theme.Heading, closeF.Value), S(1.3f)))
                {
                    g.DrawLine(pen, cx - a, cy - a, cx + a, cy + a);
                    g.DrawLine(pen, cx - a, cy + a, cx + a, cy - a);
                }
            }
        }
    }

    /// <summary>A round-ended button: white with black bold text when primary, dark with a grey outline and
    /// white text otherwise.</summary>
    class PillButton : Control, IButtonControl
    {
        protected bool hover;
        bool primary;
        readonly Font bold, plain;
        readonly Fader hoverF, primF;
        public bool Primary { get => primary; protected set { primary = value; if (IsHandleCreated && Visible && !Instant) primF.To(value); else primF.Set(value); } }
        /// <summary>While set, a change of <see cref="Primary"/> shows at once, without its fade.</summary>
        protected static bool Instant;
        public DialogResult DialogResult { get; set; }

        public PillButton(string text, bool primary, float size = 11f)
        {
            Text = Theme.Case(text);
            this.primary = primary;
            hoverF = new Fader(this); primF = new Fader(this, 180);
            primF.Set(primary);
            bold = Theme.Pick("Display Bold", size);
            plain = Theme.Pick("Display Regular", size);
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        Font DrawFont => Theme.Z(primary ? bold : plain);

        /// <summary>Width of the label in the bolder of the two weights.</summary>
        public int TextWidth => TextRenderer.MeasureText(Text, Theme.Z(bold)).Width;

        public void NotifyDefault(bool value) { }
        public void PerformClick() => OnClick(EventArgs.Empty);

        protected override void OnMouseEnter(EventArgs e) { hover = true; hoverF.To(true); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; hoverF.To(false); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = DeviceDpi / 96f * Theme.Zoom;
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            float h = Enabled ? hoverF.Value : 0, p = primF.Value;
            using (var path = Theme.Rounded(r, r.Height / 2))
            {
                var dark = Anim.Mix(Theme.Field, Theme.FieldHover, h);
                var light = !Enabled ? Theme.Disabled : Anim.Mix(Theme.Primary, Theme.PrimaryHover, h);
                using (var b = new SolidBrush(Anim.Mix(dark, light, p))) g.FillPath(b, path);
                if (p < 0.99f)
                {
                    var line = Focused ? Theme.FieldLineFocus : Anim.Mix(Theme.FieldLine, Theme.FieldLineFocus, h);
                    using (var pen = new Pen(Color.FromArgb((int)(255 * (1 - p)), line), 1.2f * k))
                        g.DrawPath(pen, path);
                }
            }
            var text = Anim.Mix(Enabled ? Theme.FieldText : Theme.Disabled, Theme.OnPrimary, p);
            TextRenderer.DrawText(g, Text, DrawFont, Rectangle.Round(r), text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>One choice of a row of pills (the frame rate): the chosen one is white.</summary>
    sealed class PillRadio : PillButton
    {
        public PillRadio(string text, float size = 10f) : base(text, false, size) { }

        public bool Checked
        {
            get => Primary;
            set
            {
                if (Primary == value) return;
                Primary = value;
                if (value && Parent != null)
                    foreach (Control c in Parent.Controls)
                        if (c is PillRadio other && other != this) other.Checked = false;
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler CheckedChanged;

        protected override void OnClick(EventArgs e) { if (Enabled) Checked = true; base.OnClick(e); }

        /// <summary>Checks this one without the fade: for a row brought in line with a setting, or one not on screen
        /// (a fade started while the window's drawing is held back would never be drawn to its end).</summary>
        public void Jump()
        {
            Instant = true;
            try { Checked = true; } finally { Instant = false; }
        }
    }

    /// <summary>A square check box with a light outline; checked, it fills white with a dark tick.</summary>
    sealed class BoxCheck : CheckBox
    {
        bool hover;
        readonly Fader hoverF, checkF;

        public BoxCheck(string text)
        {
            Text = text;
            hoverF = new Fader(this); checkF = new Fader(this, 140);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            AutoSize = false;
            ForeColor = Theme.FieldText;
            Cursor = Cursors.Hand;
        }

        float K => DeviceDpi / 96f * Theme.Zoom;

        public override Size GetPreferredSize(Size proposed)
        {
            var t = TextRenderer.MeasureText(Text, Font);
            return new Size((int)(32 * K) + t.Width, Math.Max((int)(28 * K), t.Height + (int)(6 * K)));
        }

        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Size = GetPreferredSize(Size.Empty); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Size = GetPreferredSize(Size.Empty); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; hoverF.To(true); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; hoverF.To(false); base.OnMouseLeave(e); }

        protected override void OnCheckedChanged(EventArgs e)
        {
            if (IsHandleCreated && Visible) checkF.To(Checked); else checkF.Set(Checked);
            base.OnCheckedChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Theme.Dialog);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = K, d = 19 * k;
            var box = new RectangleF(1, (Height - d) / 2f, d, d);
            float cv = checkF.Value;
            using (var pen = new Pen(Anim.Mix(Theme.Muted, Theme.FieldText, Enabled ? hoverF.Value : 0), 1.2f * k))
                g.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height);
            if (cv > 0.01f)
            {
                using (var b = new SolidBrush(Color.FromArgb((int)(255 * cv), Enabled ? Theme.Primary : Theme.Disabled))) g.FillRectangle(b, box);
                using (var pen = new Pen(Color.FromArgb((int)(255 * cv), Theme.OnPrimary), 2f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[]
                    {
                        new PointF(box.X + d * 0.24f, box.Y + d * 0.52f),
                        new PointF(box.X + d * 0.42f, box.Y + d * 0.70f),
                        new PointF(box.X + d * 0.77f, box.Y + d * 0.32f),
                    });
            }
            var tr = new Rectangle((int)(32 * k), 0, Width - (int)(32 * k), Height);
            TextRenderer.DrawText(g, Text, Font, tr, Enabled ? ForeColor : Theme.Disabled,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Dark drop-down menus (the ⋮ menu by Play).</summary>
    sealed class DarkMenuRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Theme.Menu)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.MenuLine))
                e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            using (var b = new SolidBrush(Theme.MenuHover))
                e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? Theme.Disabled : e.Item.Tag is Color c ? c : Theme.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var pen = new Pen(Theme.MenuLine)) e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }
    }
}
