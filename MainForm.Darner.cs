// Darner in the window: Settings > Translation layer (larp or Darner), the Darner section (its folder, its logs,
// NVIDIA's and AMD's files), installing and updating darner.exe from GitHub, and the choices Ignition shares with
// Darner's F1 menu.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ignition
{
    sealed partial class MainForm
    {
        // ---------------------------------------------------------------- Settings > Translation layer

        PillRadio layerLarp, layerDarner;
        Label layerNote;
        bool layerPillsSetting;
        string chosenLayer;     // launcher.ini's layer: the one Ignition starts with next (pkg.Layer until changed)
        string layerInstalling; // the layer being downloaded to switch to it, or null

        void AddLayerSection(Action<Control> add)
        {
            chosenLayer = pkg.Layer;
            add(SectionLabel(L.T("TRANSLATION LAYER")));
            layerLarp = new PillRadio("larp");
            layerDarner = new PillRadio("Darner");
            RevertLayerPills();
            layerLarp.CheckedChanged += (s, e) => { if (layerLarp.Checked && !layerPillsSetting) PickLayer("larp"); };
            layerDarner.CheckedChanged += (s, e) => { if (layerDarner.Checked && !layerPillsSetting) PickLayer("darner"); };
            add(SegmentRowOf(3, new[] { layerLarp, layerDarner }));
            layerNote = Note("");
            add(layerNote);
            UpdateLayerNote();
        }

        /// <summary>The pills as launcher.ini has it (after a switch was cancelled or failed).</summary>
        void RevertLayerPills()
        {
            if (layerLarp == null) return;
            layerPillsSetting = true;
            try { (chosenLayer == "darner" ? layerDarner : layerLarp).Checked = true; }
            finally { layerPillsSetting = false; }
        }

        void UpdateLayerNote()
        {
            if (layerNote == null) return;
            if (chosenLayer != pkg.Layer)
                layerNote.Text = L.F("Ignition starts with {0} the next time it opens.", chosenLayer == "darner" ? "Darner" : "larp");
            else if (darner)
                layerNote.Text = L.F("The game starts with {0}, from Darner's GitHub releases ({1}). Darner keeps its settings, saves and shader cache in its own folder, {2}, not in this one. Picking larp starts Ignition again with larp.",
                                     Darner.Describe(pkg), Darner.Repo, Darner.Shown(Darner.Home()));
            else
                layerNote.Text = L.F("The game starts with larp. Darner is another translation layer, made by its own authors: picking it gets darner.exe from Darner's GitHub releases ({0}) if it isn't here yet, and Ignition starts again with it. Your larp stays as it is.",
                                     Darner.Repo);
        }

        void PickLayer(string target)
        {
            if (target == chosenLayer) return;
            if (game != null || updating || layerInstalling != null)
            {
                RevertLayerPills();
                SetStatus(game != null ? L.T("Stop the game first, then pick the translation layer.") : L.T("An update is being installed. Pick the translation layer when it's done."), Theme.PictureWarn);
                return;
            }
            if (target == "darner" && !File.Exists(pkg.DarnerExe))
            {
                if (!ConfirmDarnerDownload(null)) { RevertLayerPills(); return; }
                layerInstalling = "darner";
                InstallDarner(null, update: false);
                return;
            }
            if (target == "larp" && !File.Exists(pkg.LarpExe))
            {
                if (Dialog.Show(this, L.T("Download larp?"),
                        L.T("larp isn't in this folder yet. Ignition downloads it from larp's GitHub releases and installs it here, then starts again with it. Darner stays as it is."),
                        new[] { L.T("Cancel"), L.T("Download larp") }) != 1) { RevertLayerPills(); return; }
                layerInstalling = "larp";
                DownloadLarpForLayer();
                return;
            }
            SetLayer(target);
        }

        /// <summary>Saves the layer Ignition starts with and (<paramref name="ask"/>) offers to start again with it.
        /// False when it couldn't be saved.</summary>
        bool SetLayer(string target, bool ask = true)
        {
            try { Package.WriteIni(pkg.LauncherIni, new Dictionary<string, string> { ["layer"] = target }); }
            catch (Exception ex)
            {
                Log("launcher.ini: " + ex.Message);
                SetStatus(ex.Message, Theme.Bad);
                RevertLayerPills();
                return false;
            }
            chosenLayer = target;
            RevertLayerPills();
            UpdateLayerNote();
            if (target == pkg.Layer) { SetStatus(L.F("Ignition stays with {0}.", LayerName), Theme.Good); return false; }
            if (ask) AskRestart();
            return true;
        }

        /// <summary>A download meant to switch the layer ended: switched if it got in, else the pills go back. Returns
        /// whether the layer was switched (to start Ignition again with it).</summary>
        bool LayerInstallEnded(bool installed, bool ask = true)
        {
            string target = layerInstalling;
            layerInstalling = null;
            if (target == null) return false;
            bool there = target == "darner" ? File.Exists(pkg.DarnerExe) : File.Exists(pkg.LarpExe);
            if (installed && there) return SetLayer(target, ask);
            RevertLayerPills();
            return false;
        }

        /// <summary>larp's newest release for this PC (as Settings > larp build picks it), then the usual larp update,
        /// which installs it here as a whole.</summary>
        void DownloadLarpForLayer()
        {
            string flavour = GitHub.Flavour(LarpBuildChoice), repo = LarpRepo;
            SetStatus(L.T("Looking up larp's releases on GitHub…"), Color.FromArgb(220, 220, 220));
            Task.Run(() => GitHub.FindLarp(GitHub.Releases(repo), flavour, null)).ContinueWith(t =>
            {
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (t.IsFaulted || t.Result == null)
                        {
                            string why = t.IsFaulted ? t.Exception.GetBaseException().Message : L.F("larp's GitHub page has no Windows {0} build to download.", flavour == "amd" ? "AMD" : "NVIDIA");
                            Log("larp download: " + why);
                            SetStatus(L.T("The download failed; nothing was changed."), Theme.Bad);
                            Dialog.Show(this, L.T("Download failed"), L.T("Nothing was changed.") + "\n\n" + why);
                            LayerInstallEnded(false);
                            return;
                        }
                        t.Result.Repo = repo;
                        if (!UpdateLarp(t.Result)) LayerInstallEnded(false);
                    }));
                }
                catch { }
            });
        }

        // ---------------------------------------------------------------- installing and updating darner.exe

        Darner.Offer darnerOffer, lastDarnerOffer;

        /// <summary>Asks before darner.exe is downloaded the first time.</summary>
        bool ConfirmDarnerDownload(Darner.Offer o) => Darner.Confirm(this, o);

        /// <summary>Play with no darner.exe: offers to get it.</summary>
        void OfferDarnerInstall(bool missing)
        {
            if (updating) return;
            if (!ConfirmDarnerDownload(null)) return;
            InstallDarner(null, update: false);
        }

        /// <summary>Downloads darner.exe (<paramref name="o"/>, or the newest release) into darner\. An update backs up
        /// the saves first. darner.exe can't be replaced while it runs, so not while the game does.</summary>
        void InstallDarner(Darner.Offer o, bool update)
        {
            if (updating) return;
            if (game != null)
            {
                SetStatus(L.T("Stop the game first: darner.exe can't be replaced while it runs."), Theme.Bad);
                LayerInstallEnded(false);
                return;
            }
            updating = true;
            UpdatePresence();
            playButton.Enabled = false;
            consoleBox.Enabled = false;
            var grey = Color.FromArgb(220, 220, 220);
            SetStatus(L.T("Looking up Darner's releases on GitHub…"), grey);
            Darner.Offer offer = o;
            Action<string> say = text => { try { BeginInvoke((Action)(() => SetStatus(text, grey))); } catch { } };
            Action<double> progress = p => say(L.F("Downloading {0}…", "Darner " + offer.Tag) + "  " + (int)(p * 100) + "%");
            Task.Run(() =>
            {
                if (offer == null)
                    offer = Darner.Newest(GitHub.Releases(Darner.Repo)) ?? throw new InvalidOperationException(L.T("Darner's GitHub page has no darner.exe to download."));
                if (update && darner)
                {
                    // an update never touches the saves (they are in Darner's own folder), but a copy costs little
                    say(L.T("Backing up your saves…"));
                    try { Tools.BackupSaves(pkg); }
                    catch (Exception ex) { throw new IOException(L.T("Couldn't back up your saves first, so the update was not started.") + " " + ex.Message, ex); }
                }
                say(L.F("Downloading {0}…", "Darner " + offer.Tag));
                Darner.Install(pkg, offer, progress, System.Threading.CancellationToken.None);
                return offer;
            }).ContinueWith(t =>
            {
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        updating = false;
                        UpdatePresence();
                        playButton.Enabled = true;
                        consoleBox.Enabled = game == null;
                        UpdateBackupNote();
                        if (t.IsFaulted)
                        {
                            var ex = t.Exception.GetBaseException();
                            Log("Darner install failed: " + ex);
                            SetStatus(L.T("Darner wasn't installed; nothing was changed."), Theme.Bad);
                            Dialog.Show(this, L.T("Darner wasn't installed"), L.T("Nothing was changed.") + "\n\n" + ex.Message
                                + (ex is IOException || ex is UnauthorizedAccessException ? "\n\n" + L.T("darner.exe may be open in another program.") : ""));
                            LayerInstallEnded(false);
                            return;
                        }
                        lastDarnerOffer = null;
                        if (darner && buildNote != null) buildNote.Text = Darner.Describe(pkg);
                        UpdateLayerNote();
                        UpdateShellState();
                        SetStatus(L.F("Installed {0}.", Darner.Describe(pkg)), Theme.Good);
                        LayerInstallEnded(true);
                    }));
                }
                catch { }
            });
        }

        /// <summary>For the GitHub check (off the UI thread): the newest Darner release when it is newer than the one
        /// installed (or the installed one's version is unknown), else null. Nothing while darner.exe isn't here.</summary>
        Darner.Offer FindDarnerUpdate(bool fresh)
        {
            if (!File.Exists(pkg.DarnerExe)) return null;
            var newest = Darner.Newest(GitHub.Releases(Darner.Repo, fresh));
            if (newest == null) return null;
            string mine = Darner.InstalledTag(pkg);
            return mine == null || newest.Version > Darner.TagVersion(mine) ? newest : null;
        }

        /// <summary>Asks about a new Darner the GitHub check found.</summary>
        void OfferDarnerUpdate(Darner.Offer o)
        {
            string mine = Darner.InstalledTag(pkg) ?? L.T("unknown");
            string notes = Tools.PlainNotes(o.Release.Body);
            string mb = o.Asset.Size > 0 ? " (" + Math.Max(1, (int)Math.Round(o.Asset.Size / 1048576.0)) + " MB)" : "";
            int a = Dialog.Show(this, L.F("Darner {0} is out", o.Tag),
                L.F("Yours: {0}\nNew: {1}, released {2}", mine, o.Tag, o.Release.Published.ToLocalTime().ToString("d MMM yyyy", L.Culture))
                + (notes != null ? "\n\n" + L.T("What's new:") + "\n" + notes : "")
                + "\n\n" + L.F("darner.exe{0} is downloaded from Darner's GitHub releases ({1}) and put in place of yours. Your saves are backed up first; Darner's settings and your game folder are kept. Its first start prepares every shader before the game, which takes a while.", mb, Darner.Repo),
                new[] { L.T("Skip this version"), L.T("Not now"), L.T("Download and update") }, primary: 2, cancel: 1);
            if (a == 0) RememberSkip("skip_darner", o.Version);
            if (a == 2) InstallDarner(o, update: true);
        }

        // ---------------------------------------------------------------- Settings > Darner

        bool darnerToolRunning;

        void AddDarnerSection(Action<Control> add)
        {
            add(SectionLabel(L.T("DARNER")));
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), Dock = DockStyle.Top };
            var folder = Pill(L.T("OPEN DARNER'S FOLDER"));
            folder.Click += (s, e) => OpenFolder(Darner.Home());
            var zip = Pill(L.T("ZIP LOGS"));
            zip.Margin = new Padding(S(12), 0, 0, 0);
            zip.Click += (s, e) => RunDarnerTool("zip-logs", L.T("Zipping Darner's logs…"), L.T("Darner's logs are zipped: File Explorer shows the zip to attach to a bug report."));
            row.Controls.Add(folder);
            row.Controls.Add(zip);
            add(row);
            add(Note(L.T("Darner's own settings (resolution, DLSS, frame generation, ray tracing, controls and more) are in its F1 menu in the game. Zip logs packs Darner's newest logs for a bug report.")));

            var files = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, S(6), 0, 0), Dock = DockStyle.Top };
            bool nvidia = Tools.Gpus().Any(g => g.Vendor == "nvidia");
            if (nvidia)
            {
                var dlss = Pill(L.T("GET DLSS FILES"));
                dlss.Click += (s, e) =>
                {
                    if (Dialog.Show(this, L.T("Get NVIDIA's DLSS files?"),
                            L.T("Darner downloads NVIDIA's DLSS and frame generation files (about 70 MB) from NVIDIA's own GitHub page (github.com/NVIDIA-RTX/Streamline). They are NVIDIA's, under NVIDIA's licences, and not part of Darner or Ignition."),
                            new[] { L.T("Cancel"), L.T("Download") }) == 1)
                        RunDarnerTool("get-dlss", L.T("Getting NVIDIA's DLSS files…"), L.T("NVIDIA's DLSS files are in. Turn DLSS on in F1 in the game."));
                };
                files.Controls.Add(dlss);
            }
            var fsr = Pill(L.T("GET FSR FILES"));
            if (nvidia) fsr.Margin = new Padding(S(12), 0, 0, 0);
            fsr.Click += (s, e) =>
            {
                if (Dialog.Show(this, L.T("Get AMD's FSR 3 files?"),
                        L.T("Darner downloads AMD's FSR 3 frame generation files (about 85 MB) from AMD's own GitHub page (github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK). They are AMD's, under AMD's licence, and not part of Darner or Ignition."),
                        new[] { L.T("Cancel"), L.T("Download") }) == 1)
                    RunDarnerTool("get-fsr", L.T("Getting AMD's FSR 3 files…"), L.T("AMD's FSR 3 files are in. Pick FSR 3 frame generation in F1 in the game."));
            };
            files.Controls.Add(fsr);
            add(files);
            add(Note(L.T("Started from Ignition, Darner doesn't stop to ask about these downloads, so the game runs without them until you get them here. Turning DLSS on in F1 also gets NVIDIA's files at the next start.")));
        }

        /// <summary>Runs one of darner.exe's own commands, its output into the Log tab.</summary>
        void RunDarnerTool(string command, string busy, string done, Action after = null)
        {
            if (darnerToolRunning || updating) return;
            if (!File.Exists(pkg.DarnerExe)) { OfferDarnerInstall(missing: true); return; }
            if (game != null && command != "zip-logs") { SetStatus(L.T("Stop the game first: Darner's files are in use while it runs."), Theme.PictureWarn); return; }
            var psi = new ProcessStartInfo(pkg.DarnerExe, command)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = pkg.DarnerDir,
            };
            foreach (string k in new[] { "DARNER_MENU_PLAY", "DARNER_MENU_EXE", "DARNER_MENU_CWD", "DARNER_MENU_ARGS", "DARNER_RELAUNCHED_FROM" })
                psi.EnvironmentVariables.Remove(k);
            darnerToolRunning = true;
            SetStatus(busy, Color.FromArgb(220, 220, 220));
            pending.Enqueue("darner.exe " + command);
            Task.Run(() =>
            {
                using (var p = new Process { StartInfo = psi })
                {
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) pending.Enqueue(e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) pending.Enqueue(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(15 * 60 * 1000)) { try { p.Kill(); } catch { } return -1; }
                    p.WaitForExit(); // the output to its end
                    return p.ExitCode;
                }
            }).ContinueWith(t =>
            {
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        darnerToolRunning = false;
                        try { after?.Invoke(); } catch { }
                        if (t.IsFaulted) { pending.Enqueue("darner.exe " + command + ": " + t.Exception.GetBaseException().Message); SetStatus(L.T("Darner couldn't be started. See the Log tab."), Theme.Bad); return; }
                        if (t.Result == 0) SetStatus(done, Theme.Good);
                        else SetStatus(L.F("darner.exe {0} ended with code {1}. The Log tab has what it said.", command, t.Result), Theme.Bad);
                    }));
                }
                catch { }
            });
        }

        // ---------------------------------------------------------------- the choices shared with F1

        bool darnerSynced, darnerSyncedS, darnerSyncedIntro;
        int darnerSyncedFps;

        static int NearestFpsStop(int fps)
        {
            int best = 0;
            for (int i = 1; i < FpsStops.Length; i++) if (Math.Abs(FpsStops[i] - fps) < Math.Abs(FpsStops[best] - fps)) best = i;
            return best;
        }

        /// <summary>Reads the console, the frame rate cap and the intro video from Darner's settings file into the
        /// controls (where it has them), or, with <paramref name="write"/>, puts into it those changed in Ignition since
        /// it was read: a value F1 saved that Ignition's controls can't show (a cap of 100) stays as long as it isn't
        /// changed here. Returns a line for the log, or null.</summary>
        string SyncDarnerChoices(bool write)
        {
            if (write)
            {
                int fps = FpsStops[fpsSlider.Index];
                bool intro = introBox.Checked;
                bool? s = !darnerSynced || seriesS != darnerSyncedS ? seriesS : (bool?)null;
                int? f = !darnerSynced || fps != darnerSyncedFps ? fps : (int?)null;
                bool? skip = !darnerSynced || intro != darnerSyncedIntro ? !intro : (bool?)null;
                if (s == null && f == null && skip == null) return null;
                Darner.WriteChoices(s, f, skip);
                darnerSynced = true; darnerSyncedS = seriesS; darnerSyncedFps = fps; darnerSyncedIntro = intro;
                var said = new List<string>();
                if (s != null) said.Add(Darner.ConsoleKey + "=" + (s.Value ? "series-s" : "series-x"));
                if (f != null) said.Add(Darner.FpsKey + "=" + f.Value);
                if (skip != null) said.Add(Darner.SkipIntroKey + (skip.Value ? "=1" : " (taken out)"));
                return "Darner's settings: " + string.Join(", ", said);
            }
            var c = Darner.ReadChoices();
            if (c.SeriesS.HasValue) SetConsole(c.SeriesS.Value);
            if (c.Fps.HasValue) fpsSlider.Index = NearestFpsStop(c.Fps.Value);
            if (c.SkipIntro.HasValue) introBox.Checked = !c.SkipIntro.Value;
            // where the file says nothing, Darner's own default applies: Series X, no cap, the intro video
            darnerSynced = true;
            darnerSyncedS = c.SeriesS ?? false;
            darnerSyncedFps = FpsStops[NearestFpsStop(c.Fps ?? 1000)];
            darnerSyncedIntro = !(c.SkipIntro ?? false);
            return null;
        }
    }
}
