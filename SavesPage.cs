// The Saves tab: the game's saves as cards (the picture a save keeps, when it has one; its name, when it was saved and
// its size), with Back up now, Open folder and Refresh. A card opens that save's folder. Read only: Ignition never
// changes a save here (a save mod, from the Mods tab, backs every save up before it is put in).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ignition
{
    sealed class SavesPage : Control
    {
        readonly Package pkg;
        readonly Action<string> log;
        readonly Label summary, empty;
        readonly PillButton backup, openFolder, refresh;
        readonly StayPanel host;
        readonly SaveCards cards;
        readonly Dictionary<string, Image> pictures = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        bool loading;

        int S(float v) => (int)Math.Round(v * DeviceDpi / 96f * Theme.Zoom);

        public SavesPage(Package pkg, Action<string> log)
        {
            this.pkg = pkg; this.log = log;
            BackColor = Theme.Dialog;
            Font = Theme.Z(Theme.Body);
            DoubleBuffered = true;
            summary = new Label { AutoSize = true, ForeColor = Theme.DialogText, UseMnemonic = false, Font = Theme.Z(Theme.BodyBold) };
            empty = new Label { AutoSize = true, ForeColor = Theme.DialogText, UseMnemonic = false, Text = L.T("Looking for saves…") };
            backup = new PillButton(L.T("Back up now"), true, 9.75f);
            openFolder = new PillButton(L.T("Open folder"), false, 9.75f);
            refresh = new PillButton(L.T("Refresh"), false, 9.75f);
            backup.Click += (s, e) => BackUp();
            openFolder.Click += (s, e) => Open(System.IO.Directory.Exists(pkg.DataDir) ? pkg.DataDir : pkg.Root);
            refresh.Click += (s, e) => Reload();
            cards = new SaveCards(id => pictures.TryGetValue(id, out var p) ? p : null);
            cards.Picked += s => Open(s.Folder);
            host = new StayPanel { AutoScroll = true, BackColor = Theme.Dialog };
            host.HandleCreated += (s, e) => { try { SetWindowTheme(host.Handle, Theme.Light ? "Explorer" : "DarkMode_Explorer", null); } catch { } };
            host.Controls.Add(cards);
            Controls.AddRange(new Control[] { summary, backup, openFolder, refresh, host, empty });
            // the summary sizes itself to its text: the row is placed again then
            summary.SizeChanged += (s, e) => Arrange();
        }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        static void Open(string dir) { try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true }); } catch { } }

        /// <summary>Each time the tab is shown: the saves as they are now.</summary>
        public void Opened() => Reload();

        void Reload()
        {
            if (loading || IsDisposed) return;
            if (!IsHandleCreated) CreateHandle();
            loading = true;
            refresh.Enabled = false;
            Task.Run(() => Saves.Find(pkg)).ContinueWith(t =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)(() =>
                {
                    loading = false;
                    refresh.Enabled = true;
                    var list = t.IsFaulted ? new List<SaveInfo>() : t.Result;
                    cards.Items = list;
                    summary.Text = list.Count == 0 ? "" : (list.Count == 1 ? L.T("1 save") : L.F("{0} saves", list.Count)) + "  ·  " + Tools.Size(list.Sum(s => s.Size));
                    empty.Text = list.Count > 0 ? "" : L.T("No saves yet. They show here once the game has saved.");
                    Arrange();
                    // the pictures the saves keep, one by one
                    foreach (var s in list.Where(x => !pictures.ContainsKey(x.Version)))
                    {
                        var save = s;
                        Task.Run(() => { try { return Saves.Picture(save); } catch { return null; } }).ContinueWith(p =>
                        {
                            if (IsDisposed || !IsHandleCreated) return;
                            BeginInvoke((Action)(() => { pictures[save.Version] = p.Result; cards.Invalidate(); }));
                        });
                    }
                }));
            });
        }

        void BackUp()
        {
            backup.Enabled = false;
            Task.Run(() => Tools.BackupSaves(pkg)).ContinueWith(t =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)(() =>
                {
                    backup.Enabled = true;
                    if (t.IsFaulted) { summary.Text = L.T("Couldn't back up:") + " " + t.Exception.GetBaseException().Message; log?.Invoke("saves backup: " + t.Exception.GetBaseException().Message); }
                    else summary.Text = t.Result == null ? L.T("Nothing to back up yet.") : L.F("Backed up to {0}", "backups\\" + System.IO.Path.GetFileName(t.Result));
                    Arrange();
                }));
            });
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Arrange(); }

        bool arranging;

        void Arrange()
        {
            if (arranging) return;
            arranging = true;
            try { ArrangeNow(); } finally { arranging = false; }
        }

        void ArrangeNow()
        {
            int W = Width, H = Height;
            if (W <= 0) return;
            foreach (var b in new[] { backup, openFolder, refresh }) b.Size = new Size(b.TextWidth + S(48), S(38)); // as the Mods tab's buttons
            int bh = Math.Max(backup.Height, summary.Height), x = W;
            foreach (var b in new[] { refresh, openFolder, backup }) { x -= b.Width; b.Location = new Point(x, (bh - b.Height) / 2); x -= S(10); }
            summary.MaximumSize = new Size(Math.Max(S(80), x - S(10)), 0);
            summary.Location = new Point(0, (bh - summary.Height) / 2);
            int top = bh + S(16);
            host.Bounds = new Rectangle(0, top, W, Math.Max(S(60), H - top));
            int needed = cards.HeightFor(host.ClientSize.Width);
            int cw = host.ClientSize.Width - (needed > host.ClientSize.Height ? SystemInformation.VerticalScrollBarWidth : 0);
            cards.Width = Math.Max(S(200), cw);
            cards.Height = Math.Max(1, cards.HeightFor(cards.Width));
            empty.MaximumSize = new Size(W, 0);
            empty.Location = new Point(0, top + S(4));
            empty.Visible = empty.Text.Length > 0;
            if (empty.Visible) empty.BringToFront();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) foreach (var p in pictures.Values) p?.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>The saves as cards: the save's picture (or a save icon), its name, when it was saved and its size.</summary>
    sealed class SaveCards : Control
    {
        readonly Func<string, Image> pictureOf;
        List<SaveInfo> items = new List<SaveInfo>();
        int hot = -1;
        public event Action<SaveInfo> Picked;

        public SaveCards(Func<string, Image> pictureOf)
        {
            this.pictureOf = pictureOf;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Dialog;
            Cursor = Cursors.Hand;
        }

        public List<SaveInfo> Items { get => items; set { items = value ?? new List<SaveInfo>(); hot = -1; Invalidate(); } }

        float K => DeviceDpi / 96f * Theme.Zoom;
        int Gap => (int)(16 * K);
        int Columns(int w) => Math.Max(1, (w + Gap) / ((int)(240 * K) + Gap));
        int CardW(int w) => (w - (Columns(w) - 1) * Gap) / Columns(w);
        int CardH(int w) => CardW(w) * 9 / 16 + (int)(66 * K);

        public int HeightFor(int w) => items.Count == 0 ? 0 : (items.Count + Columns(w) - 1) / Columns(w) * (CardH(w) + Gap) - Gap;

        Rectangle CardRect(int i)
        {
            int cols = Columns(Width), cw = CardW(Width), ch = CardH(Width);
            return new Rectangle(i % cols * (cw + Gap), i / cols * (ch + Gap), cw, ch);
        }

        int At(Point p) { for (int i = 0; i < items.Count; i++) if (CardRect(i).Contains(p)) return i; return -1; }

        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); int i = At(e.Location); if (i >= 0 && e.Button == MouseButtons.Left) Picked?.Invoke(items[i]); }

        static readonly Font Glyph = Theme.SystemFont("Segoe MDL2 Assets", 30f);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float k = K;
            var title = Theme.Z(Theme.BodyBold); var small = Theme.Z(Theme.Small);
            for (int i = 0; i < items.Count; i++)
            {
                var r = CardRect(i);
                if (!e.ClipRectangle.IntersectsWith(r)) continue;
                var s = items[i];
                bool h = i == hot;
                using (var path = Theme.Rounded(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 8 * k))
                using (var b = new SolidBrush(h ? Theme.FieldHover : Theme.Field))
                using (var pen = new Pen(h ? Theme.Accent : Theme.DialogLine, 1f))
                { g.FillPath(b, path); g.DrawPath(pen, path); }
                var pic = new RectangleF(r.X + 8 * k, r.Y + 8 * k, r.Width - 16 * k, (r.Width - 16 * k) * 9 / 16);
                var img = pictureOf(s.Version);
                if (img != null) ModArt.Draw(g, img, pic, 6 * k, h ? Theme.FieldHover : Theme.Field);
                else
                {
                    using (var path = Theme.Rounded(pic, 6 * k))
                    using (var b = new SolidBrush(Theme.Dialog)) g.FillPath(b, path);
                    TextRenderer.DrawText(g, "", Theme.Z(Glyph), Rectangle.Round(pic), Theme.Label,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                int tx = (int)(r.X + 10 * k), ty = (int)(pic.Bottom + 8 * k), tw = (int)(r.Width - 20 * k);
                TextRenderer.DrawText(g, s.Title, title, new Rectangle(tx, ty, tw, title.Height + 2), Theme.Heading,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                string sub = s.Modified.ToString("d MMM yyyy, HH:mm", L.Culture) + "  ·  " + Tools.Size(s.Size);
                TextRenderer.DrawText(g, sub, small, new Rectangle(tx, ty + title.Height + (int)(4 * k), tw, small.Height + 2), Theme.Label,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }
    }
}
