// The Saves tab, the save manager: the game's saves as cards (the picture a save keeps, when it has one; its name, when
// it was saved and its size), with Back up now, Restore (the saves from a backup), Import (an exported save), Open folder
// and Refresh. A card opens the save's own window (SaveWindow): rename, play from it, export, delete. Nothing changes a
// save while the game runs, and every change that replaces or removes one backs every save up first.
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
        readonly PillButton backup, restore, import, openFolder, refresh;
        readonly Func<bool> gameRunning;
        readonly Action play;
        readonly StayPanel host;
        readonly SaveCards cards;
        readonly Dictionary<string, Image> pictures = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        bool loading;

        int S(float v) => (int)Math.Round(v * DeviceDpi / 96f * Theme.Zoom);

        public SavesPage(Package pkg, Action<string> log, Func<bool> gameRunning, Action play)
        {
            this.pkg = pkg; this.log = log; this.gameRunning = gameRunning; this.play = play;
            BackColor = Theme.Dialog;
            Font = Theme.Z(Theme.Body);
            DoubleBuffered = true;
            summary = new Label { AutoSize = true, ForeColor = Theme.DialogText, UseMnemonic = false, Font = Theme.Z(Theme.BodyBold) };
            empty = new Label { AutoSize = true, ForeColor = Theme.DialogText, UseMnemonic = false, Text = L.T("Looking for saves…") };
            backup = new PillButton(L.T("Back up now"), true, 9.75f);
            openFolder = new PillButton(L.T("Open folder"), false, 9.75f);
            refresh = new PillButton(L.T("Refresh"), false, 9.75f);
            restore = new PillButton(L.T("Restore…"), false, 9.75f);
            import = new PillButton(L.T("Import…"), false, 9.75f);
            backup.Click += (s, e) => BackUp();
            restore.Click += (s, e) => Restore();
            import.Click += (s, e) => Import();
            openFolder.Click += (s, e) => Open(System.IO.Directory.Exists(pkg.DataDir) ? pkg.DataDir : pkg.Root);
            refresh.Click += (s, e) => Reload();
            cards = new SaveCards(id => pictures.TryGetValue(id, out var p) ? p : null);
            cards.Picked += Manage;
            host = new StayPanel { AutoScroll = true, BackColor = Theme.Dialog };
            host.HandleCreated += (s, e) => { try { SetWindowTheme(host.Handle, Theme.Light ? "Explorer" : "DarkMode_Explorer", null); } catch { } };
            host.Controls.Add(cards);
            Controls.AddRange(new Control[] { summary, backup, restore, import, openFolder, refresh, host, empty });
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

        // ---------------------------------------------------------------- the save manager

        void Say(string text) { summary.Text = text; Arrange(); }

        bool Refused()
        {
            if (!gameRunning()) return false;
            Say(L.T("Close the game first: it may write the save while it runs."));
            return true;
        }

        /// <summary>A card clicked: the save's own window.</summary>
        void Manage(SaveInfo s)
        {
            using (var w = new SaveWindow(pkg, s, pictures.TryGetValue(s.Version, out var p) ? p : null, gameRunning))
            {
                w.ShowDialog(FindForm());
                if (w.Result == SaveWindow.Outcome.None) return;
                log?.Invoke("saves: " + (w.Result == SaveWindow.Outcome.Play ? "play from " : "changed ") + s.FolderName);
                Reload();
                if (w.Result == SaveWindow.Outcome.Play) play?.Invoke();
            }
        }

        /// <summary>Puts back the saves a backup holds, each in its own place under data\ (saves made since stay;
        /// nothing else of data\ changes). Every save is backed up first.</summary>
        void Restore()
        {
            if (Refused()) return;
            string dir = Tools.BackupDir(pkg);
            string file;
            using (var dlg = new OpenFileDialog
            {
                Title = L.T("Restore saves from a backup"), Filter = L.T("Zip files") + " (*.zip)|*.zip",
                InitialDirectory = System.IO.Directory.Exists(dir) ? dir : pkg.Root,
            })
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                file = dlg.FileName;
            }
            try
            {
                using (var zip = System.IO.Compression.ZipFile.OpenRead(file))
                {
                    var found = Saves.SavesIn(zip).Where(x => x.Path.Contains("/")).ToList();
                    if (found.Count == 0) { Say(L.T("That zip holds no backup of saves. An exported save goes in with Import.")); return; }
                    if (Dialog.Show(FindForm(), L.T("Restore saves"),
                            L.F("Put back the {0} saves from {1}? Each one replaces the save of the same name; saves made since stay. Every save is backed up first.", found.Count, System.IO.Path.GetFileName(file)),
                            new[] { L.T("Cancel"), L.T("Restore") }, 1, 0) != 1) return;
                    string root = System.IO.Path.GetFullPath(pkg.DataDir).TrimEnd('\\') + "\\";
                    Tools.BackupSaves(pkg);
                    int done = 0;
                    foreach (var save in found)
                    {
                        string parent = System.IO.Path.GetFullPath(System.IO.Path.Combine(pkg.DataDir, save.Path.Substring(0, save.Path.LastIndexOf('/')).Replace('/', '\\')));
                        if (!(parent.TrimEnd('\\') + "\\").StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; // outside data\
                        System.IO.Directory.CreateDirectory(parent);
                        Saves.PutBack(save, parent);
                        done++;
                    }
                    log?.Invoke("saves: restored " + done + " from " + file);
                    Say(L.F("Restored {0} saves.", done));
                }
            }
            catch (Exception ex) { Say(L.T("Couldn't restore the saves:") + " " + ex.Message); log?.Invoke("saves restore: " + ex.Message); }
            Reload();
        }

        /// <summary>Puts in the saves of a zip made with Export (or any zip holding a save's folder), beside the game's
        /// saves. One of the same name is replaced, after every save is backed up.</summary>
        void Import()
        {
            if (Refused()) return;
            string home = Saves.Home(pkg);
            if (home == null)
            {
                Say(Saves.Find(pkg).Count == 0 ? L.T("Save once in the game first: then Ignition knows where its saves go.")
                                               : L.T("The game keeps saves in more than one place, so Ignition can't tell where to put it. Copy it in with Open folder."));
                return;
            }
            string file;
            using (var dlg = new OpenFileDialog { Title = L.T("Import a save"), Filter = L.T("Zip files") + " (*.zip)|*.zip" })
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                file = dlg.FileName;
            }
            try
            {
                using (var zip = System.IO.Compression.ZipFile.OpenRead(file))
                {
                    var found = Saves.SavesIn(zip);
                    if (found.Count == 0) { Say(L.T("That zip holds no save.")); return; }
                    var have = new HashSet<string>(Saves.Find(pkg).Select(x => x.FolderName), StringComparer.OrdinalIgnoreCase);
                    var replaced = found.Where(x => have.Contains(x.FolderName)).ToList();
                    if (replaced.Count > 0 && Dialog.Show(FindForm(), L.T("Replace saves?"),
                            L.F("{0} of the saves in the zip replace a save you have: {1}. Every save is backed up first.", replaced.Count, string.Join(", ", replaced.Select(x => x.Display.Length > 0 ? x.Display : x.Name))),
                            new[] { L.T("Cancel"), L.T("Replace") }, 1, 0) != 1) return;
                    if (replaced.Count > 0) Tools.BackupSaves(pkg);
                    foreach (var save in found) Saves.PutBack(save, home);
                    log?.Invoke("saves: imported " + found.Count + " from " + file);
                    Say(found.Count == 1 ? L.T("Imported 1 save.") : L.F("Imported {0} saves.", found.Count));
                }
            }
            catch (Exception ex) { Say(L.T("Couldn't import:") + " " + ex.Message); log?.Invoke("saves import: " + ex.Message); }
            Reload();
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
            foreach (var b in new[] { backup, restore, import, openFolder, refresh }) b.Size = new Size(b.TextWidth + S(48), S(38)); // as the Mods tab's buttons
            // the buttons in a row at the right; the summary beside them when it fits, else on its own line under them
            int bh = backup.Height, x = W;
            foreach (var b in new[] { refresh, openFolder, import, restore, backup }) { x -= b.Width; b.Location = new Point(x, 0); x -= S(10); }
            summary.MaximumSize = new Size(W, 0);
            int top;
            if (summary.PreferredWidth <= x - S(10)) { summary.Location = new Point(0, (bh - summary.Height) / 2); top = bh + S(16); }
            else { summary.Location = new Point(0, bh + S(12)); top = summary.Text.Length > 0 ? summary.Bottom + S(14) : bh + S(16); }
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
