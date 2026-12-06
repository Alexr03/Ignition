// Small animation helpers: one ~60 fps timer drives every running animation, so nothing ticks when the
// launcher is idle. Fader eases a 0..1 value (hover, selection) and repaints its control; Anim.Slide eases
// a control in from an offset to where the layout put it; Anim.FadeForm fades a window in or out.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace LarpLauncher
{
    static class Anim
    {
        static readonly Timer timer = new Timer { Interval = 15 };
        static readonly List<Func<bool>> running = new List<Func<bool>>();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static readonly Dictionary<Control, Action> slides = new Dictionary<Control, Action>();

        static Anim()
        {
            timer.Tick += (s, e) =>
            {
                for (int i = running.Count - 1; i >= 0; i--)
                {
                    bool more;
                    try { more = running[i](); } catch { more = false; }
                    if (!more) running.RemoveAt(i);
                }
                if (running.Count == 0) timer.Stop();
            };
        }

        public static double Now => clock.Elapsed.TotalMilliseconds;

        /// <summary>Runs <paramref name="step"/> every frame until it returns false.</summary>
        public static void Run(Func<bool> step)
        {
            running.Add(step);
            if (!timer.Enabled) timer.Start();
        }

        /// <summary>Ease-out cubic: fast at first, settling gently.</summary>
        public static float Ease(float t) { t = Math.Max(0f, Math.Min(1f, t)); float u = 1 - t; return 1 - u * u * u; }

        public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
            (int)Math.Round(a.A + (b.A - a.A) * t), (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));

        /// <summary>Moves a control from (dx, dy) away to where it is now, after <paramref name="delay"/> ms.
        /// The layout stays the layout: the control ends exactly where it was put.</summary>
        public static void Slide(Control c, int dx, int dy, int ms = 260, int delay = 0, Action whenDone = null)
        {
            Finish(c);
            var home = c.Location;
            c.Location = new Point(home.X + dx, home.Y + dy);
            double start = Now + delay;
            bool done = false;
            Action finish = () => { if (done) return; done = true; c.Location = home; slides.Remove(c); whenDone?.Invoke(); };
            slides[c] = finish;
            Run(() =>
            {
                if (done || c.IsDisposed) return false;
                float t = (float)((Now - start) / ms);
                if (t >= 1) { finish(); return false; }
                float e = Ease(t);
                c.Location = new Point(home.X + (int)Math.Round(dx * (1 - e)), home.Y + (int)Math.Round(dy * (1 - e)));
                return true;
            });
        }

        /// <summary>Puts a sliding control where it is headed at once (before a new layout).</summary>
        public static void Finish(Control c) { if (slides.TryGetValue(c, out var f)) f(); }

        public static void FinishAll() { foreach (var f in new List<Action>(slides.Values)) f(); }

        /// <summary>Fades a window's opacity to <paramref name="to"/>, then calls <paramref name="then"/>.</summary>
        public static void FadeForm(Form f, double to, int ms, Action then = null)
        {
            double from = f.Opacity, start = Now;
            Run(() =>
            {
                if (f.IsDisposed) return false;
                float t = (float)((Now - start) / ms);
                f.Opacity = from + (to - from) * Ease(t);
                if (t < 1) return true;
                f.Opacity = to;
                then?.Invoke();
                return false;
            });
        }
    }

    /// <summary>A still picture of a control, slid in its place: moving one picture is far cheaper than moving
    /// a page full of live controls, which all lay out and repaint on every frame.</summary>
    sealed class SnapshotView : Control
    {
        readonly GdiBitmap image;

        public SnapshotView(Bitmap picture)
        {
            image = new GdiBitmap(picture);
            picture.Dispose();
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var r = e.ClipRectangle;
            GdiBitmap.WithHdc(e.Graphics, (hdc, ox, oy) => image.Blit(hdc, r.X + ox, r.Y + oy, r.X, r.Y, r.Width, r.Height));
        }

        protected override void Dispose(bool disposing) { if (disposing) image.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Shows a picture someone else keeps up to date (the sidebar's opening, frame by frame).</summary>
    sealed class FrameView : Control
    {
        public GdiBitmap Frame;

        public FrameView() => SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);

        protected override void OnPaint(PaintEventArgs e)
        {
            var r = e.ClipRectangle;
            if (Frame != null) GdiBitmap.WithHdc(e.Graphics, (hdc, ox, oy) => Frame.Blit(hdc, r.X + ox, r.Y + oy, r.X, r.Y, r.Width, r.Height));
            base.OnPaint(e);
        }
    }

    /// <summary>A value that eases toward 0 or 1 (hover, pressed, selected) and repaints its control.</summary>
    sealed class Fader
    {
        readonly Control owner;
        readonly int ms;
        readonly Func<Rectangle> area;
        float from, to;
        double start;
        bool active;

        public Fader(Control owner, int ms = 150) { this.owner = owner; this.ms = ms; }

        /// <summary>A fader that repaints only part of its control (a sidebar row, say).</summary>
        public Fader(Control owner, Func<Rectangle> area, int ms = 150) : this(owner, ms) { this.area = area; }

        void Repaint() { if (area != null) owner.Invalidate(area()); else owner.Invalidate(); }

        public float Value { get; private set; }

        /// <summary>Eases toward on (1) or off (0).</summary>
        public void To(bool on)
        {
            float target = on ? 1f : 0f;
            if (target == to && (active || Value == target)) return;
            from = Value; to = target; start = Anim.Now;
            if (!active)
            {
                active = true;
                Anim.Run(Step);
            }
        }

        /// <summary>Jumps straight to on or off.</summary>
        public void Set(bool on) { Value = to = on ? 1f : 0f; active = false; Repaint(); }

        bool Step()
        {
            if (!active || owner.IsDisposed) { active = false; return false; }
            float t = (float)((Anim.Now - start) / ms);
            Value = from + (to - from) * Anim.Ease(t);
            if (t >= 1) { Value = to; active = false; }
            Repaint();
            return active;
        }
    }
}
