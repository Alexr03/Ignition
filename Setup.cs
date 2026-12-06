// The first start: Launcher.exe on its own, with no larp next to it. It installs larp from a larp.zip put
// beside it (there already, or dropped in while this window waits), the same way an update is applied, then
// the launcher opens as usual. So Ignition can be handed on alone: larp comes from its own release.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace LarpLauncher
{
    sealed class SetupWindow : Form
    {
        readonly string folder;
        readonly Label body, status;
        readonly PillButton choose, close;
        readonly Timer recheck = new Timer { Interval = 1500 };
        FileSystemWatcher watch;
        bool installing, closing;
        string declined; // a zip the user chose not to install into a busy folder (asked once per zip)
        Point dragFrom;

        /// <summary>Whether larp was installed (the launcher opens next).</summary>
        public bool Installed { get; private set; }

        public SetupWindow(string folder)
        {
            this.folder = folder;
            Text = "Ignition";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Dialog;
            ForeColor = Color.White;
            Font = Theme.Z(Theme.Body);
            KeyPreview = true;
            DoubleBuffered = true;
            try
            {
                using (var s = typeof(SetupWindow).Assembly.GetManifestResourceStream("icon.ico"))
                    if (s != null) Icon = new Icon(s);
            }
            catch { }

            int S(float v) => (int)Math.Round(v * DeviceDpi / 96f * Theme.Zoom);
            int W = S(780), right = S(44);

            var header = new DialogHeader("Install larp") { Dock = DockStyle.Top };
            header.Height = header.PreferredHeight;
            header.CloseClicked += (s, e) => CloseNow();
            Controls.Add(header);
            Drag(header);

            int left = header.TextLeft, textW = W - left - right;
            body = new Label
            {
                Font = Theme.Z(DialogHeader.BodyFont), ForeColor = Theme.DialogText, AutoSize = false,
                Location = new Point(left, header.Height + S(18)), Size = new Size(textW, S(150)),
            };
            Controls.Add(body);
            Drag(body);
            status = new Label
            {
                Font = Theme.Z(DialogHeader.BodyFont), ForeColor = Color.White, AutoSize = false,
                Location = new Point(left, body.Bottom + S(6)), Size = new Size(textW, S(56)),
            };
            Controls.Add(status);
            Drag(status);

            int bh = S(54), y = status.Bottom + S(24);
            choose = new PillButton("CHOOSE LARP.ZIP…", true, 11f);
            close = new PillButton("CLOSE", false, 11f);
            int cw = Math.Max(S(170), choose.TextWidth + S(64)), xw = Math.Max(S(170), close.TextWidth + S(64));
            choose.Bounds = new Rectangle(W - right - cw, y, cw, bh);
            close.Bounds = new Rectangle(choose.Left - S(16) - xw, y, xw, bh);
            choose.Click += (s, e) => ChooseZip();
            close.Click += (s, e) => CloseNow();
            Controls.Add(choose);
            Controls.Add(close);
            ClientSize = new Size(W, y + bh + S(36));
            Drag(this);
            Paint += (s, e) => { using (var pen = new Pen(Theme.DialogLine)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1); };

            Waiting();
            recheck.Tick += (s, e) => { recheck.Stop(); Check(); };
        }

        void Waiting(string note = null)
        {
            body.Text = "Ignition is the launcher only; larp itself comes from its own release.\n\n"
                      + "Put larp.zip in this folder, next to " + Path.GetFileName(Application.ExecutablePath) + ", and it is installed "
                      + "from there as soon as it appears. Or choose the zip where it is.\n\n" + folder;
            status.ForeColor = note != null ? Theme.Bad : Theme.DialogText;
            status.Text = note ?? "Waiting for larp.zip…";
            choose.Enabled = close.Enabled = true;
        }

        protected override void OnLoad(EventArgs e) { Opacity = 0; base.OnLoad(e); }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.RoundCorners(Handle); }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Anim.FadeForm(this, 1, 160);
            choose.Focus();
            try
            {
                watch = new FileSystemWatcher(folder, "*.zip") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
                FileSystemEventHandler poke = (s, ev) => { try { BeginInvoke((Action)(() => { recheck.Stop(); recheck.Start(); })); } catch { } };
                watch.Created += poke; watch.Changed += poke;
                watch.Renamed += (s, ev) => poke(s, ev);
                watch.EnableRaisingEvents = true;
            }
            catch { }
            Check();
        }

        /// <summary>Looks for a larp package zip in the folder and installs the newest one found.</summary>
        void Check()
        {
            if (installing || IsDisposed) return;
            string[] zips;
            try { zips = Directory.GetFiles(folder, "*.zip").OrderByDescending(File.GetLastWriteTimeUtc).ToArray(); }
            catch { return; }
            foreach (string z in zips)
            {
                PackageUpdate u;
                try { u = PackageUpdate.Read(z); }
                catch (IOException) { status.Text = "Waiting for " + Path.GetFileName(z) + " to finish copying…"; recheck.Start(); return; }
                catch { continue; } // not a zip after all
                if (u == null) continue; // a zip, but not larp
                if (z == declined) return;
                if (!FolderIsFree() && Dialog.Show(this, "Install here?",
                        "larp's files (bin\\, scripts\\, assets\\, data\\ and more) will go into this folder, which already has other "
                        + "things in it:\n\n" + folder + "\n\nA folder of its own keeps them together: move "
                        + Path.GetFileName(Application.ExecutablePath) + " and the zip into an empty folder and start it from there.",
                        new[] { "Cancel", "Install here" }) != 1)
                {
                    declined = z;
                    return;
                }
                Install(u, keepZip: false);
                return;
            }
        }

        /// <summary>Whether the folder holds nothing but the launcher, zips and what the launcher itself writes.</summary>
        bool FolderIsFree()
        {
            string self = Path.GetFileName(Application.ExecutablePath);
            try
            {
                return Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName).All(n =>
                    n.Equals(self, StringComparison.OrdinalIgnoreCase) || n.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith(".update", StringComparison.OrdinalIgnoreCase) || n.Equals("assets", StringComparison.OrdinalIgnoreCase)
                    || n.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) || n.Equals("README.md", StringComparison.OrdinalIgnoreCase)
                    || n.Equals("LICENSE", StringComparison.OrdinalIgnoreCase) || n.Equals("LICENSE.txt", StringComparison.OrdinalIgnoreCase));
            }
            catch { return false; }
        }

        void ChooseZip()
        {
            using (var dlg = new OpenFileDialog { Title = "larp.zip", Filter = "larp package (*.zip)|*.zip" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                PackageUpdate u = null;
                try { u = PackageUpdate.Read(dlg.FileName); } catch (Exception ex) { Waiting("Couldn't read that zip: " + ex.Message); return; }
                if (u == null) { Waiting(Path.GetFileName(dlg.FileName) + " isn't a larp package (it has no bin\\larp.exe)."); return; }
                // a zip from elsewhere is left where it is; one dropped next to the launcher goes to the Recycle Bin
                bool here = string.Equals(Path.GetDirectoryName(Path.GetFullPath(dlg.FileName)), Path.GetFullPath(folder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                Install(u, keepZip: !here);
            }
        }

        void Install(PackageUpdate u, bool keepZip)
        {
            installing = true;
            choose.Enabled = close.Enabled = false;
            u.KeepZip = keepZip;
            u.KeepLauncher = true; // this launcher stays, even if the zip brings one of its own
            var at = PackageUpdate.BuiltAt(u.BuildLine);
            body.Text = "Installing larp" + (at.HasValue ? " (built " + at.Value.ToString("d MMM yyyy, HH:mm") + ")" : "")
                      + " from " + Path.GetFileName(u.ZipPath) + " into:\n\n" + folder;
            status.ForeColor = Color.White;
            status.Text = "Starting…";
            Action<string> say = text => { try { BeginInvoke((Action)(() => status.Text = text)); } catch { } };
            var pkg = new Package(folder);
            System.Threading.Tasks.Task.Run(() => u.Apply(pkg, say)).ContinueWith(t => BeginInvoke((Action)(() =>
            {
                installing = false;
                if (t.IsFaulted)
                {
                    var ex = t.Exception.GetBaseException();
                    Waiting("The install failed; nothing was left behind. " + ex.Message);
                    return;
                }
                Installed = true;
                status.Text = "Installed.";
                CloseNow();
            })));
        }

        void CloseNow()
        {
            if (installing || closing) return;
            closing = true;
            recheck.Stop();
            Anim.FadeForm(this, 0, 110, Close);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (installing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; // let the install finish (or roll back)
            base.OnFormClosing(e);
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape) { CloseNow(); return true; }
            return base.ProcessDialogKey(keyData);
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } // CS_DROPSHADOW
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

        protected override void Dispose(bool disposing)
        {
            if (disposing) { watch?.Dispose(); recheck.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
