// The launcher's opening: what you see as the window first appears. Six of them, to compare (Settings, under
// OPENING, or Ctrl+1 to Ctrl+7 to replay one at any time):
//
//   Classic        the window fades in; the Play page's pieces slide in a little (as it always did)
//   Logo to corner the logo appears centred on black, then glides to its place top left as the page fades in
//   Scene fade-up  the art fades up from black while settling out of a slight zoom; then the controls rise in
//   Sidebar wipe   the sidebar is there at once; a soft-edged wipe sweeps the page open from its edge
//   Loading line   the logo, centred, with a thin line growing under it; then it dissolves into the page
//   Quiet          the finished page fades in, nothing moves
//   Logo + scene   the logo glides to its corner on black; then the scene fades up and the controls rise in
//
// Like the sidebar's motion, every frame is put together from finished pictures of the page (drawn once,
// before the window shows), so nothing is laid out or painted live while it plays. A click or a key skips it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Ignition
{
    sealed partial class MainForm
    {
        public static readonly string[] OpeningNames = { "Classic", "Logo to corner", "Scene fade-up", "Sidebar wipe", "Loading line", "Quiet", "Logo + scene" };
        static readonly string[] OpeningKeys = { "classic", "logo", "scene", "wipe", "loading", "quiet", "logo-scene" };
        const int Classic = 0, Logo = 1, Scene = 2, Wipe = 3, Loading = 4, Quiet = 5, LogoScene = 6;

        int opening = LogoScene; // the default, until one is picked in Settings
        OpeningPlayer intro;

        static int OpeningFromKey(string key)
        {
            int i = Array.FindIndex(OpeningKeys, k => k.Equals((key ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            return i < 0 ? LogoScene : i;
        }

        static string OpeningKey(int i) => OpeningKeys[Math.Max(0, Math.Min(OpeningKeys.Length - 1, i))];

        /// <summary>The pictures the opening is put together from, and the frame it draws into.</summary>
        sealed class OpeningPlayer : IDisposable
        {
            public int Style, W, H;
            public FrameView View;
            public GdiBitmap Frame, Scratch;
            public GdiBitmap Side, SideBare;    // the sidebar, with and without its logo
            public GdiBitmap Back;              // the page's picture alone (art and shading), at HeroAt
            public GdiBitmap Page;              // the page as it will be, every control on it
            public Point HeroAt;
            public RectangleF MarkHome;
            // the controls on the page: those that rise in one after another, and the rest (tabs, window buttons)
            public readonly List<(GdiBitmap pic, Point at, bool sprite, int dy)> Risers = new List<(GdiBitmap, Point, bool, int)>();
            public readonly List<(GdiBitmap pic, Point at, bool sprite)> Chrome = new List<(GdiBitmap, Point, bool)>();
            public int Length; // ms
            public Color Accent;

            public GdiBitmap BackBig;           // Back at twice the size, for the zoom
            GdiBitmap markHome;                 // the logo in its corner, drawn once (drawing it took most of a frame)
            Point markHomeAt;

            public void Dispose()
            {
                foreach (var b in new[] { Frame, Scratch, Side, SideBare, Back, BackBig, Page, markHome }) b?.Dispose();
                foreach (var r in Risers) r.pic.Dispose();
                foreach (var c in Chrome) c.pic.Dispose();
            }

            static float P(double t, double a, double b) => (float)Math.Max(0, Math.Min(1, (t - a) / (b - a)));
            static float E(float t) => Anim.Ease(t);
            static float EIO(float t) => t < 0.5f ? 4 * t * t * t : 1 - (float)Math.Pow(-2 * t + 2, 3) / 2;
            static byte A(float f) => (byte)Math.Round(255 * Math.Max(0, Math.Min(1, f)));

            void Black() => Frame.Fill(0, 0, W, H, Color.Black);

            /// <summary>The page's picture faded to <paramref name="alpha"/>, magnified by <paramref name="zoom"/> about its middle.</summary>
            void Art(float alpha, float zoom)
            {
                if (alpha <= 0) return;
                if (zoom <= 1.0005f) { Back.Fade(Frame.Hdc, HeroAt.X, HeroAt.Y, 0, 0, Back.Width, Back.Height, A(alpha)); return; }
                // a quick (nearest-pixel) stretch from a picture twice the size, made smoothly once before the start:
                // at these small magnifications it looks as smooth as a filtered one, at a fraction of the cost
                int sw = (int)Math.Round(BackBig.Width / zoom), sh = (int)Math.Round(BackBig.Height / zoom);
                BackBig.StretchFast(Scratch.Hdc, 0, 0, Back.Width, Back.Height, (BackBig.Width - sw) / 2, (BackBig.Height - sh) / 2, sw, sh);
                Scratch.Fade(Frame.Hdc, HeroAt.X, HeroAt.Y, 0, 0, Back.Width, Back.Height, A(alpha));
            }

            void Piece(GdiBitmap pic, Point at, bool sprite, float alpha, int dy = 0)
            {
                if (alpha <= 0) return;
                int x = HeroAt.X + at.X, y = HeroAt.Y + at.Y + dy;
                if (sprite) pic.Blend(Frame.Hdc, x, y, 0, 0, pic.Width, pic.Height, A(alpha));
                else pic.Fade(Frame.Hdc, x, y, 0, 0, pic.Width, pic.Height, A(alpha));
            }

            void ChromeIn(float alpha) { foreach (var c in Chrome) Piece(c.pic, c.at, c.sprite, alpha); }

            /// <summary>The controls rising in, the first at <paramref name="from"/> ms, each a little after the last.</summary>
            void Rise(double t, double from)
            {
                for (int i = 0; i < Risers.Count; i++)
                {
                    var r = Risers[i];
                    float e = E(P(t, from + i * 55, from + i * 55 + 460));
                    Piece(r.pic, r.at, r.sprite, e, (int)Math.Round(r.dy * (1 - e)));
                }
            }

            public static int RiseEnd(int count, int from) => from + Math.Max(0, count - 1) * 55 + 460;

            void Mark(RectangleF r, float alpha)
            {
                if (alpha <= 0) return;
                using (var g = Graphics.FromHdc(Frame.Hdc))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    Theme.DrawMark(g, r, alpha);
                }
            }

            /// <summary>The logo, fully shown, in its corner: drawn once into a picture of its own, then copied.</summary>
            void MarkAtHome()
            {
                if (markHome == null)
                {
                    var r = MarkHome;
                    int x0 = (int)Math.Floor(r.X), y0 = (int)Math.Floor(r.Y);
                    int w = (int)Math.Ceiling(r.Right) - x0 + 1, h = (int)Math.Ceiling(r.Bottom) - y0 + 1;
                    using (var b = new Bitmap(Math.Max(1, w), Math.Max(1, h), System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                    {
                        using (var g = Graphics.FromImage(b))
                        {
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            Theme.DrawMark(g, new RectangleF(r.X - x0, r.Y - y0, r.Width, r.Height), 1);
                        }
                        markHome = new GdiBitmap(b);
                    }
                    markHomeAt = new Point(x0, y0);
                }
                markHome.Blend(Frame.Hdc, markHomeAt.X, markHomeAt.Y, 0, 0, markHome.Width, markHome.Height);
            }

            /// <summary>Whether the frames at <paramref name="a"/> and <paramref name="b"/> ms are the same picture
            /// (the logo resting, nothing else moving yet): then the frame on screen stays as it is.</summary>
            public bool SameFrame(double a, double b)
            {
                bool Both(double from, double to) => a >= from && a <= to && b >= from && b <= to;
                switch (Style)
                {
                    case Logo: return Both(380, 560);
                    case LogoScene: return Both(380, 450) || Both(860, 1130);
                    default: return false;
                }
            }

            static RectangleF Lerp(RectangleF a, RectangleF b, float f) => new RectangleF(
                a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f, a.Width + (b.Width - a.Width) * f, a.Height + (b.Height - a.Height) * f);

            RectangleF Centred(float size) => new RectangleF(W / 2f - size / 2, H / 2f - size / 2, size, size);

            public float BigMark;

            /// <summary>The logo appearing in the middle, then gliding home: <paramref name="flyFrom"/> to <paramref name="flyTo"/> ms.</summary>
            void FlyingMark(double t, double flyFrom, double flyTo)
            {
                float a = P(t, 0, 380);
                if (a >= 1 && t >= flyTo) { MarkAtHome(); return; }
                var centre = Centred(BigMark * (0.92f + 0.08f * E(a)));
                Mark(Lerp(centre, MarkHome, EIO(P(t, flyFrom, flyTo))), E(a));
            }

            public void Compose(double t)
            {
                IntPtr hdc = Frame.Hdc;
                switch (Style)
                {
                    case Logo:
                    {
                        Black();
                        float page = E(P(t, 760, 1150));
                        SideBare.Fade(hdc, 0, 0, 0, 0, SideBare.Width, SideBare.Height, A(E(P(t, 760, 1060))));
                        Page.Fade(hdc, HeroAt.X, HeroAt.Y, 0, 0, Page.Width, Page.Height, A(page));
                        FlyingMark(t, 560, 1000);
                        break;
                    }
                    case Scene:
                    {
                        Black();
                        Art(E(P(t, 0, 900)), 1.06f - 0.06f * E(P(t, 0, 1300)));
                        Side.Fade(hdc, 0, 0, 0, 0, Side.Width, Side.Height, A(E(P(t, 250, 650))));
                        ChromeIn(E(P(t, 350, 750)));
                        Rise(t, 500);
                        break;
                    }
                    case Wipe:
                    {
                        Black();
                        Side.Blit(hdc, 0, 0, 0, 0, Side.Width, Side.Height);
                        int feather = Math.Max(8, Page.Width / 6);
                        float e = E(P(t, 0, 650));
                        int edge = (int)Math.Round(-feather + (Page.Width + feather) * e); // the wipe's front, in the page
                        if (edge > 0) Page.Blit(hdc, HeroAt.X, HeroAt.Y, 0, 0, Math.Min(edge, Page.Width), Page.Height);
                        const int strip = 6;
                        for (int x = Math.Max(0, edge); x < Math.Min(Page.Width, edge + feather); x += strip)
                        {
                            float f = 1 - (x - edge) / (float)feather; // 1 at the front, 0 where the feather ends
                            Page.Fade(hdc, HeroAt.X + x, HeroAt.Y, x, 0, strip, Page.Height, A(f * f));
                        }
                        break;
                    }
                    case Loading:
                    {
                        Black();
                        var m = Centred(BigMark);
                        Mark(m, E(P(t, 0, 250)));
                        int lw = (int)Math.Round(BigMark * 1.6f), lh = Math.Max(2, (int)Math.Round(BigMark / 40f));
                        int lx = W / 2 - lw / 2, ly = (int)Math.Round(m.Bottom + BigMark * 0.3f);
                        byte la = A(E(P(t, 100, 300)));
                        if (la > 0)
                        {
                            Frame.Fill(lx, ly, lw, lh, Color.FromArgb(45, 45, 48));
                            Frame.Fill(lx, ly, (int)Math.Round(lw * EIO(P(t, 150, 900))), lh, Accent);
                        }
                        // then the finished window dissolves in over it
                        float d = E(P(t, 950, 1250));
                        if (d > 0)
                        {
                            byte da = A(d);
                            Side.Fade(hdc, 0, 0, 0, 0, Side.Width, Side.Height, da);
                            Page.Fade(hdc, HeroAt.X, HeroAt.Y, 0, 0, Page.Width, Page.Height, da);
                        }
                        break;
                    }
                    case LogoScene:
                    {
                        // the logo goes to its corner first (on black), rests there a quarter of a second; then the scene fades
                        // up, and the controls rise in after it
                        Black();
                        Art(E(P(t, 1130, 1850)), 1.06f - 0.06f * E(P(t, 1130, 2150)));
                        SideBare.Fade(hdc, 0, 0, 0, 0, SideBare.Width, SideBare.Height, A(E(P(t, 1130, 1430))));
                        ChromeIn(E(P(t, 1300, 1650)));
                        Rise(t, 1450);
                        FlyingMark(t, 450, 860);
                        break;
                    }
                }
            }
        }

        /// <summary>Plays the chosen opening (the window is still clear, Opacity 0, when this is called from OnShown).</summary>
        void PlayOpening(int style)
        {
            FinishOpening();
            FinishSidebar();
            Anim.FinishAll();
            var size = ClientSize;
            if (style == Classic || size.Width <= 0 || size.Height <= 0 || WindowState == FormWindowState.Minimized)
            {
                if (Opacity < 1) Anim.FadeForm(this, 1, 240);
                AnimatePage(currentPage);
                return;
            }
            if (style == Quiet)
            {
                // everything drawn first, then the whole finished window fades in
                if (Opacity >= 1) Opacity = 0;
                Refresh();
                Anim.FadeForm(this, 1, 220);
                return;
            }

            var p = new OpeningPlayer { Style = style, W = size.Width, H = size.Height, HeroAt = hero.Location, Accent = Theme.Accent };
            try
            {
                var none = new HashSet<Control>();
                if (sidebar.Visible)
                {
                    p.Side = PaintTree(sidebar, none);
                    sidebar.HideMark = true;
                    try { p.SideBare = PaintTree(sidebar, none); } finally { sidebar.HideMark = false; }
                    p.MarkHome = sidebar.MarkBounds;
                    p.MarkHome.Offset(sidebar.Location);
                }
                else
                {
                    // a design without the sidebar: the logo goes home to the brand in its bar (left out of the page's
                    // pictures while it flies there)
                    p.Side = new GdiBitmap(1, 1);
                    p.SideBare = new GdiBitmap(1, 1);
                    p.MarkHome = brand.MarkRect;
                    p.MarkHome.Offset(brand.Left + hero.Left, brand.Top + hero.Top);
                    brand.HideMark = style == Logo || style == LogoScene;
                }
                p.BigMark = Z(112);
                using (var pieces = PieceHero())
                {
                    p.Page = pieces.Compose(none);
                    p.Back = PaintAlone(hero);
                }
                p.Scratch = new GdiBitmap(p.Back.Width, p.Back.Height);
                if (style == Scene || style == LogoScene)
                {
                    p.BackBig = new GdiBitmap(p.Back.Width * 2, p.Back.Height * 2);
                    p.Back.StretchSmooth(p.BackBig.Hdc, 0, 0, p.BackBig.Width, p.BackBig.Height, 0, 0, p.Back.Width, p.Back.Height);
                }
                var risers = new List<Control> { heroTitle, playButton, menuButton, consoleBox, heroSub, heroStatus, heroFolder };
                risers.AddRange(tiles);
                var area = new Rectangle(Point.Empty, hero.ClientSize);
                foreach (var c in risers)
                    if (c.Visible && c.Bounds.IntersectsWith(area))
                        p.Risers.Add((c is OverlayControl ? Sprite(c) : PaintTree(c, none), c.Location, c is OverlayControl, c is Tile ? Z(28) : Z(20)));
                for (int i = hero.Controls.Count - 1; i >= 0; i--) // bottom of the z-order first
                {
                    var c = hero.Controls[i];
                    if (!c.Visible || risers.Contains(c) || !c.Bounds.IntersectsWith(area)) continue;
                    p.Chrome.Add((c is OverlayControl ? Sprite(c) : PaintTree(c, none), c.Location, c is OverlayControl));
                }
                p.Length = style == Logo ? 1150 : style == Wipe ? 650 : style == Loading ? 1250
                         : style == Scene ? Math.Max(1300, OpeningPlayer.RiseEnd(p.Risers.Count, 500))
                         : Math.Max(2150, OpeningPlayer.RiseEnd(p.Risers.Count, 1450));
                p.Frame = new GdiBitmap(size.Width, size.Height);
                p.Compose(0);
                if (brand != null) brand.HideMark = false;
            }
            catch (Exception ex)
            {
                Log("opening: " + ex.Message);
                if (brand != null) brand.HideMark = false;
                p.Dispose();
                if (Opacity < 1) Anim.FadeForm(this, 1, 240);
                return;
            }

            p.View = new FrameView { Bounds = new Rectangle(Point.Empty, size), Frame = p.Frame, Cursor = Cursors.Default };
            p.View.MouseDown += (s, e) => FinishOpening();
            Controls.Add(p.View);
            p.View.BringToFront();
            p.View.Update();
            intro = p;
            Opacity = 1;
            // the live window is under the picture until the end: no need to paint it before then
            RedrawWindow(sidebar.Handle, IntPtr.Zero, IntPtr.Zero, RDW_VALIDATE | RDW_ALLCHILDREN);
            RedrawWindow(hero.Handle, IntPtr.Zero, IntPtr.Zero, RDW_VALIDATE | RDW_ALLCHILDREN);

            double start = -1, shown = 0;
            Anim.Run(() =>
            {
                if (intro != p || IsDisposed) return false;
                if (start < 0) start = Anim.Now;
                double t = Anim.Now - start;
                if (t >= p.Length) { FinishOpening(); return false; }
                if (p.SameFrame(shown, t)) return true; // nothing has moved since the last frame
                shown = t;
                p.Compose(t);
                p.View.Invalidate();
                p.View.Update();
                return true;
            });
        }

        /// <summary>Ends the opening at once: the live window shows (it looks just like the last frame).</summary>
        void FinishOpening()
        {
            var p = intro;
            if (p == null) return;
            intro = null;
            SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            Controls.Remove(p.View);
            SendMessage(Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
            RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW);
            p.View.Dispose();
            p.Dispose();
        }

        /// <summary>Plays an opening again, on the Play page (to compare them).</summary>
        void ReplayOpening(int style)
        {
            if (currentPage != tabPlay) { ShowPage(tabPlay); Anim.FinishAll(); }
            FinishSidebar();
            Refresh();
            PlayOpening(style);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (intro != null && (msg.Msg == 0x100 || msg.Msg == 0x104)) { FinishOpening(); return true; } // any key skips it
            Keys code = keyData & Keys.KeyCode;
            if ((keyData & Keys.Modifiers) == Keys.Control && code >= Keys.D1 && code < Keys.D1 + OpeningNames.Length)
            {
                ReplayOpening(code - Keys.D1);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
