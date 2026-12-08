// Darner (github.com/tyr0nsur/Darner), the second translation layer Ignition can start the game with. Ignition keeps
// it in darner\darner.exe beside bin\ (one file, from Darner's GitHub releases) and starts it as
// `darner.exe play "<game>\game_scarlett_master.exe"`. Darner keeps everything else of its own (settings, saves,
// caches, logs, NVIDIA's files) in its own folder, %LOCALAPPDATA%\darner, found here the way Darner finds it
// (crates/darner-core/src/config.rs and folders.rs). Its in-game F1 menu saves into darner-settings.txt there, and a
// saved value wins over the command line, so Ignition's own few choices (the console, the frame rate cap, the intro
// video) are written into that file too, and read back from it, so the two always agree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Ignition
{
    static class Darner
    {
        public const string Repo = "tyr0nsur/Darner";
        /// <summary>Darner's own Discord server (its GitHub repository's link), for help with Darner.</summary>
        public const string DiscordInvite = "https://discord.gg/P767J8X5Qd";
        public const string ExeName = "darner.exe";
        const string SettingsName = "darner-settings.txt";

        // the F1 menu's keys Ignition sets (apps/darner/src/play.rs, crates/darner-gpu/src/host/menu.rs)
        public const string ConsoleKey = "DARNER_MENU_CONSOLE", FpsKey = "DARNER_MENU_FPS", SkipIntroKey = "DARNER_SKIP_BINK",
            SkipScenesKey = "DARNER_SKIP_TO_IIS";
        const string PresetKey = "DARNER_MENU_PRESET", UltraKey = "DARNER_MENU_ULTRA";
        static readonly string[] Presets = { "custom", "ultra", "low", "medium", "high", "veryhigh", "max" };

        static string Env(string name)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(v) ? null : v;
        }

        static string LocalAppData => Env("LOCALAPPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        /// <summary>`KEY=value` lines, as Darner reads its files: both sides trimmed, the last of a key wins.</summary>
        static Dictionary<string, string> Lines(string file, bool menu)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            string text;
            try { text = File.Exists(file) ? File.ReadAllText(file) : ""; }
            catch { return d; }
            foreach (string line in text.Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                if (k.StartsWith("#")) continue;
                if (menu)
                {
                    // the settings file: quote marks around a value aren't part of it; only DARNER_ names count
                    v = v.Trim('"', '\'', '`').Trim();
                    if (!Regex.IsMatch(k, "^DARNER_[A-Z0-9_]+$")) continue;
                }
                d[k] = v;
            }
            return d;
        }

        /// <summary>%LOCALAPPDATA%\darner\folders.txt: the folders picked in F1 (TOOLS), and a move still to be done.</summary>
        static Dictionary<string, string> Picked() => Lines(Path.Combine(LocalAppData, "darner", "folders.txt"), menu: false);

        static string PickedValue(string key) => Picked().TryGetValue(key, out string v) && v.Length > 0 ? v : null;

        /// <summary>DARNER_HOME set in Windows (not one a Darner start put there from folders.txt).</summary>
        static string HomeFromWindows => Env("DARNER_HOME_PICKED") == "1" ? null : Env("DARNER_HOME");

        static string defaultHome;

        /// <summary>Darner's own folder: DARNER_HOME set in Windows, else the one picked in F1, else %LOCALAPPDATA%\darner
        /// (or %USERPROFILE%\AppData\LocalLow\darner, where Darner goes when the first can't be written).</summary>
        public static string Home()
        {
            string home = HomeFromWindows ?? PickedValue("DARNER_HOME");
            if (home != null) return home;
            if (defaultHome != null) return defaultHome;
            string local = Path.Combine(LocalAppData, "darner");
            string profile = Env("USERPROFILE") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string low = Path.Combine(profile, "AppData", "LocalLow", "darner");
            return defaultHome = Directory.Exists(low) && !Writable(local) ? low : local;
        }

        static bool Writable(string dir)
        {
            if (!Directory.Exists(dir)) return true; // made at the first start, under a folder that can be written
            string probe = Path.Combine(dir, ".ignition-write-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            try { File.WriteAllBytes(probe, new byte[0]); File.Delete(probe); return true; }
            catch { return false; }
        }

        /// <summary>Where Darner keeps its shaders: DARNER_CACHE_DIR, else the cache folder picked in F1, else cache\ in its folder.</summary>
        public static string CacheDir() =>
            Env("DARNER_CACHE_DIR") is string set && Env("DARNER_CACHE_DIR_PICKED") != "1" ? set
            : PickedValue("DARNER_CACHE_DIR") ?? Path.Combine(Home(), "cache");

        /// <summary>Where Darner keeps the game's saves and settings: DARNER_DATA_DIR, else data\ in its folder.</summary>
        public static string DataDir() => Env("DARNER_DATA_DIR") ?? Path.Combine(Home(), "data");

        public static string LogsDir() => Path.Combine(Home(), "logs");

        /// <summary>A path as it is shown and logged: the user's own folders by their variable (%LOCALAPPDATA%\darner),
        /// so a log pasted into a bug report doesn't carry the user name.</summary>
        public static string Shown(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            foreach (var (name, dir) in new[] { ("%LOCALAPPDATA%", LocalAppData), ("%USERPROFILE%", Env("USERPROFILE")) })
            {
                if (string.IsNullOrEmpty(dir)) continue;
                string d = dir.TrimEnd('\\');
                if (path.Equals(d, StringComparison.OrdinalIgnoreCase)) return name;
                if (path.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase)) return name + path.Substring(d.Length);
            }
            return path;
        }

        public static string SettingsFile() => Path.Combine(Home(), SettingsName);

        /// <summary>The settings file to change: while a Darner folder picked in F1 still waits to be moved, the old
        /// one's (the move copies it over, and never over a file already in the new folder).</summary>
        static string SettingsFileToWrite()
        {
            string from = HomeFromWindows == null ? PickedValue("MOVE_HOME_FROM") : null;
            return from != null && Directory.Exists(from) ? Path.Combine(from, SettingsName) : SettingsFile();
        }

        // ---------------------------------------------------------------- the choices Ignition shares with F1

        /// <summary>What Darner's settings file says about Ignition's choices; null where it says nothing (Darner's
        /// default then applies: Series X, no frame rate cap, the intro video).</summary>
        public sealed class Choices
        {
            public bool? SeriesS;
            public int? Fps;
            public bool? SkipIntro;
            /// <summary>F1's ULTRA PERFORMANCE preset: plays as a Series S whatever the console row says.</summary>
            public bool Ultra;
        }

        public static Choices ReadChoices()
        {
            var s = ReadSettings();
            var c = new Choices();
            string preset = s.TryGetValue(PresetKey, out string p) && Presets.Contains(p) ? p : null;
            c.Ultra = preset != null ? preset == "ultra" : s.TryGetValue(UltraKey, out string u) && u == "1";
            if (c.Ultra) c.SeriesS = true;
            else if (s.TryGetValue(ConsoleKey, out string con)) c.SeriesS = con == "series-s"; // an empty one reads as Series X
            if (s.TryGetValue(FpsKey, out string f) && int.TryParse(f, out int fps) && fps >= 1 && fps <= 1000) c.Fps = fps;
            // Darner skips the opening movies for DARNER_SKIP_BINK=1 or all, and the opening scenes for DARNER_SKIP_TO_IIS=1
            // or all (darner-hle bink.rs, darner-loader scenes.rs): either one means the intro doesn't play
            bool skips(string k) => s.TryGetValue(k, out string v) && (v.Trim() == "1" || v.Trim().Equals("all", StringComparison.OrdinalIgnoreCase));
            if (s.ContainsKey(SkipIntroKey) || s.ContainsKey(SkipScenesKey)) c.SkipIntro = skips(SkipIntroKey) || skips(SkipScenesKey);
            return c;
        }

        /// <summary>Puts Ignition's choices into Darner's settings file (only those given), as F1 saves them. A console
        /// that a preset didn't pick makes the preset Custom (under ULTRA PERFORMANCE it would play as a Series S).</summary>
        public static void WriteChoices(bool? seriesS, int? fps, bool? skipIntro)
        {
            var set = new List<KeyValuePair<string, string>>();
            if (seriesS.HasValue) set.AddRange(DarnerSettings.ChangeConsole(seriesS.Value, ReadSettings()));
            if (fps.HasValue) set.Add(new KeyValuePair<string, string>(FpsKey, Math.Max(1, Math.Min(1000, fps.Value)).ToString()));
            if (skipIntro.HasValue)
            {
                set.Add(new KeyValuePair<string, string>(SkipIntroKey, skipIntro.Value ? "1" : null)); // no line: the intro plays
                if (!skipIntro.Value) set.Add(new KeyValuePair<string, string>(SkipScenesKey, null)); // nor one that skips the scenes
            }
            if (set.Count == 0) return;
            WriteSettings(set);
        }

        /// <summary>The settings file as Darner reads it: its DARNER_ names, the last of each.</summary>
        public static Dictionary<string, string> ReadSettings() => Lines(SettingsFileToWrite(), menu: true);

        /// <summary>Puts <paramref name="set"/> into Darner's settings file the way its F1 menu saves
        /// (crates/darner-gpu/src/host/menu.rs, merged_settings): every other DARNER_ line kept in its place, a changed
        /// one's old lines taken out and its new one added at the end. An empty value is written as an empty line
        /// ("not set", which overrides Darner's own default), except for a DARNER_MENU_ row that doesn't list it; a
        /// null value leaves no line at all.</summary>
        public static void WriteSettings(IList<KeyValuePair<string, string>> set)
        {
            if (set.Count == 0) return;
            string file = SettingsFileToWrite();
            var kept = new List<KeyValuePair<string, string>>();
            if (File.Exists(file))
                foreach (string raw in File.ReadAllText(file).Split('\n'))
                {
                    int eq = raw.IndexOf('=');
                    if (eq < 0) continue;
                    string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                    if (k.StartsWith("VICTORY_")) k = "DARNER_" + k.Substring("VICTORY_".Length); // the name before the rename
                    if (!k.StartsWith("DARNER_")) continue;
                    kept.Add(new KeyValuePair<string, string>(k, v));
                }
            foreach (var kv in set)
            {
                kept.RemoveAll(x => x.Key == kv.Key);
                if (kv.Value == null) continue;
                if (kv.Value.Length == 0 && kv.Key.StartsWith("DARNER_MENU_")
                    && (DarnerSettings.Row(kv.Key) == null || !DarnerSettings.Row(kv.Key).Lists(""))) continue;
                kept.Add(kv);
            }
            var sb = new StringBuilder("# Saved by the F1 menu; applied over the play settings at every start (an empty value: unset).\r\n");
            foreach (var kv in kept) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
            string text = sb.ToString();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var info = new FileInfo(file);
            if (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                File.WriteAllText(file, text, new UTF8Encoding(false)); // a link: written through, as Darner does
                return;
            }
            // beside it first, then in its place: a full disk never leaves it empty
            string part = file + ".ignition";
            File.WriteAllText(part, text, new UTF8Encoding(false));
            if (info.Exists) File.Replace(part, file, null);
            else File.Move(part, file);
        }

        // ---------------------------------------------------------------- releases

        public sealed class Offer
        {
            public GitHub.Release Release;
            public GitHub.Asset Asset;
            public string Tag;
            public Version Version;
            public string Repo = Darner.Repo;
        }

        static readonly Regex ReleaseTag = new Regex(@"^v?(\d{4})\.(\d{1,2})\.(\d{1,2})\.(\d{1,3})$");

        /// <summary>The version a release tag names (v2026.12.04.01), or null for a test build (v2026.12.02.03-test)
        /// or any other tag.</summary>
        public static Version TagVersion(string tag)
        {
            var m = ReleaseTag.Match((tag ?? "").Trim());
            if (!m.Success) return null;
            try { return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value)); }
            catch { return null; }
        }

        /// <summary>The newest release that is no test and has darner.exe, or null.</summary>
        public static Offer Newest(List<GitHub.Release> releases)
        {
            Offer best = null;
            foreach (var r in releases)
            {
                if (r.Prerelease) continue;
                var v = TagVersion(r.Tag);
                var a = r.Assets.FirstOrDefault(x => string.Equals(x.Name, ExeName, StringComparison.OrdinalIgnoreCase) && x.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
                if (v == null || a == null) continue;
                if (best == null || v > best.Version) best = new Offer { Release = r, Asset = a, Tag = r.Tag.Trim(), Version = v };
            }
            return best;
        }

        /// <summary>The release tag of the installed darner.exe, read from the exe itself (each build carries its tag,
        /// "v2026.12.04.01", in its overlay text), so it is known however darner.exe got there; else the tag Ignition
        /// wrote when it installed it; else null.</summary>
        public static string InstalledTag(Package pkg)
        {
            try
            {
                if (!File.Exists(pkg.DarnerExe)) return null;
                string own = ExeTag(pkg.DarnerExe);
                if (own != null) return own;
                if (!File.Exists(pkg.DarnerVersionFile)) return null;
                string t = (File.ReadAllLines(pkg.DarnerVersionFile).FirstOrDefault() ?? "").Trim();
                return TagVersion(t) != null ? t : null;
            }
            catch { return null; }
        }

        static readonly Regex EmbeddedTag = new Regex(@"v(\d{4}\.\d{1,2}\.\d{1,2}\.\d{1,3})\n \| Darner", RegexOptions.CultureInvariant);
        static string exeTagFor; static DateTime exeTagTime; static long exeTagSize; static string exeTag;

        /// <summary>The tag inside darner.exe ("v2026.12.04.01"), or null. Read once for each version of the file.</summary>
        static string ExeTag(string exe)
        {
            var fi = new FileInfo(exe);
            lock (EmbeddedTag)
            {
                if (exeTagFor == exe && exeTagTime == fi.LastWriteTimeUtc && exeTagSize == fi.Length) return exeTag;
                string found = null;
                // Latin-1 keeps one character per byte, so the regex sees the exe's text as it is
                var m = EmbeddedTag.Match(Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(exe)));
                if (m.Success && TagVersion(m.Groups[1].Value) != null) found = "v" + m.Groups[1].Value;
                exeTagFor = exe; exeTagTime = fi.LastWriteTimeUtc; exeTagSize = fi.Length; exeTag = found;
                return found;
            }
        }

        /// <summary>"Darner v2026.12.04.01", or "Darner" for a darner.exe of unknown version.</summary>
        public static string Describe(Package pkg) => "Darner" + (InstalledTag(pkg) is string t ? " " + t : "");

        /// <summary>Downloads the release's darner.exe and puts it in darner\ (over an older one, which must not be
        /// running). Runs off the UI thread.</summary>
        public static void Install(Package pkg, Offer o, Action<double> progress, CancellationToken cancel)
        {
            // named after its version in the downloads folder: every release's file is darner.exe
            var named = new GitHub.Asset { Name = "darner-" + o.Tag + ".exe", Url = o.Asset.Url, Size = o.Asset.Size };
            string file = GitHub.Download(named, progress, cancel);
            try
            {
                using (var f = File.OpenRead(file))
                    if (f.Length < 1 << 20 || f.ReadByte() != 'M' || f.ReadByte() != 'Z')
                        throw new InvalidDataException(L.T("The download isn't darner.exe, so Ignition didn't change anything."));
                cancel.ThrowIfCancellationRequested();
                Directory.CreateDirectory(pkg.DarnerDir);
                string part = pkg.DarnerExe + ".new";
                File.Copy(file, part, true);
                if (File.Exists(pkg.DarnerExe)) File.Replace(part, pkg.DarnerExe, null);
                else File.Move(part, pkg.DarnerExe);
                File.WriteAllText(pkg.DarnerVersionFile, o.Tag + "\r\n", new UTF8Encoding(false));
            }
            finally
            {
                try { File.Delete(pkg.DarnerExe + ".new"); } catch { }
                try { File.Delete(file); } catch { }
            }
        }

        /// <summary>Whether Windows lists graphics cards and none is NVIDIA's (unknown counts as having one).</summary>
        static bool NoNvidia()
        {
            try { var g = Tools.Gpus(); return g.Count > 0 && !g.Any(x => x.Vendor == "nvidia"); }
            catch { return false; }
        }

        /// <summary>Asks before darner.exe is downloaded the first time: what it is, where it comes from, what it needs.</summary>
        public static bool Confirm(System.Windows.Forms.IWin32Window owner, Offer o)
        {
            string size = o != null && o.Asset.Size > 0 ? " (" + Math.Max(1, (int)Math.Round(o.Asset.Size / 1048576.0)) + " MB)" : "";
            return Dialog.Show(owner, L.T("Download Darner?"),
                L.F("Darner is another translation layer, made by its own authors. Ignition downloads darner.exe{0} from Darner's GitHub releases ({1}) into the darner folder here.", size, Repo)
                + "\n\n" + L.F("Darner keeps its settings, saves and shader cache in its own folder ({0}). It needs an NVIDIA RTX graphics card, 32 GB of RAM and an SSD. Its first start prepares every shader before the game, which takes a while.", Shown(Home()))
                + (NoNvidia() ? "\n\n" + L.T("This PC has no NVIDIA graphics card, so Darner may not run on it.") : ""),
                new[] { L.T("Cancel"), L.T("Download Darner") }) == 1;
        }

        // ---------------------------------------------------------------- F1's SAVE AND RESTART

        /// <summary>The processes a process started that still run (their ids), by name. F1's SAVE AND RESTART ends
        /// darner.exe after starting a PowerShell that starts darner.exe again a few seconds later.</summary>
        public static List<int> Children(int parent, string exeName)
        {
            var found = new List<int>();
            IntPtr snap = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return found;
            try
            {
                var e = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W)) };
                for (bool ok = Process32FirstW(snap, ref e); ok; ok = Process32NextW(snap, ref e))
                    if (e.th32ParentProcessID == (uint)parent && string.Equals(e.szExeFile, exeName, StringComparison.OrdinalIgnoreCase))
                        found.Add((int)e.th32ProcessID);
            }
            finally { CloseHandle(snap); }
            return found;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32W
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snap, ref PROCESSENTRY32W e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snap, ref PROCESSENTRY32W e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    }
}
