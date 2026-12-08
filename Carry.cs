// Ignition's other installs: every start notes its folder in %LOCALAPPDATA%\Ignition\installs.txt, so a new install
// (a new folder, a new copy of Ignition) can take the player's settings and saves over from the one used before, and
// Saves > Transfer saves finds the saves of the others. Installs from before this list existed are looked for near
// the new one and in Downloads, Desktop and Documents.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Ignition
{
    static class Carry
    {
        static string ListFile => Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ignition", "installs.txt");

        /// <summary>Notes this install's folder (moved to the end: the list is oldest first).</summary>
        public static void Note(string root)
        {
            try
            {
                var list = Read().Where(r => !Same(r, root)).ToList();
                list.Add(Full(root));
                Directory.CreateDirectory(Path.GetDirectoryName(ListFile));
                File.WriteAllLines(ListFile, list.Skip(Math.Max(0, list.Count - 30)));
            }
            catch { }
        }

        static List<string> Read()
        {
            try { return File.Exists(ListFile) ? File.ReadAllLines(ListFile).Select(l => l.Trim()).Where(l => l.Length > 0).ToList() : new List<string>(); }
            catch { return new List<string>(); }
        }

        static string Full(string dir) { try { return Path.GetFullPath(dir).TrimEnd('\\'); } catch { return dir; } }
        static bool Same(string a, string b) => string.Equals(Full(a), Full(b), StringComparison.OrdinalIgnoreCase);

        /// <summary>An install of larp with Ignition's own settings in it.</summary>
        static bool IsInstall(string dir) =>
            File.Exists(Path.Combine(dir, "launcher.ini")) && (File.Exists(Path.Combine(dir, "bin", "larp.exe")) || File.Exists(Path.Combine(dir, "darner", Darner.ExeName)));

        /// <summary>Ignition's other installs that are still there, the one used last first: those in the list, then
        /// ones found near <paramref name="root"/> and in Downloads, Desktop and Documents (two folders down).</summary>
        public static List<string> Others(string root)
        {
            var found = new List<string>();
            void add(string d) { if (d != null && !Same(d, root) && !found.Any(f => Same(f, d)) && IsInstall(d)) found.Add(Full(d)); }
            var listed = Read();
            for (int i = listed.Count - 1; i >= 0; i--) try { add(listed[i]); } catch { }
            var near = new List<(string dir, DateTime at)>();
            var places = new List<string>();
            try { string up = Path.GetDirectoryName(Full(root)); if (up != null) { places.Add(up); string up2 = Path.GetDirectoryName(up); if (up2 != null) places.Add(up2); } } catch { }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            places.Add(Path.Combine(home, "Downloads"));
            places.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            places.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            foreach (string p in places.Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (!Directory.Exists(p)) continue;
                    foreach (string d in new[] { p }.Concat(Sub(p)).Concat(Sub(p).SelectMany(Sub)))
                        if (!Same(d, root) && IsInstall(d) && !found.Any(f => Same(f, d)) && !near.Any(n => Same(n.dir, d)))
                            near.Add((Full(d), LastUsed(d)));
                }
                catch { }
            }
            found.AddRange(near.OrderByDescending(n => n.at).Select(n => n.dir));
            return found;
        }

        static IEnumerable<string> Sub(string dir)
        {
            try
            {
                return Directory.GetDirectories(dir).Where(d =>
                {
                    try { return (File.GetAttributes(d) & (FileAttributes.ReparsePoint | FileAttributes.System)) == 0; } catch { return false; }
                }).ToArray();
            }
            catch { return new string[0]; }
        }

        static DateTime LastUsed(string dir)
        {
            try { return new[] { "launcher.ini", "options.ini", "logs\\play.log" }.Select(f => Path.Combine(dir, f)).Where(File.Exists).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max(); }
            catch { return DateTime.MinValue; }
        }

        /// <summary>launcher.ini keys that belong to the install itself (which build, which mods' versions), not the player.</summary>
        static bool InstallKey(string key) =>
            key.Equals("layer", StringComparison.OrdinalIgnoreCase) || key.StartsWith("larp_", StringComparison.OrdinalIgnoreCase)
            || key.IndexOf("vise_version", StringComparison.OrdinalIgnoreCase) >= 0 || key.IndexOf("reshade_paused", StringComparison.OrdinalIgnoreCase) >= 0
            || key.StartsWith("shaders_", StringComparison.OrdinalIgnoreCase);

        /// <summary>For a new install: the settings (launcher.ini, options.ini, controls.ini, game-dir.txt) and the saves
        /// (data\) of the install used before, where this one has none of its own yet. Returns that install's folder, or
        /// null when there was none to take them from.</summary>
        public static string Over(Package pkg, Action<string> log)
        {
            string from = null;
            try { from = Others(pkg.Root).FirstOrDefault(); } catch { }
            if (from == null) return null;
            bool any = false;
            try
            {
                // launcher.ini: the player's choices, merged under what this install already says (its build, its layer)
                var mine = Package.ReadIni(pkg.LauncherIni);
                var theirs = Package.ReadIni(Path.Combine(from, "launcher.ini"));
                var take = theirs.Where(kv => !InstallKey(kv.Key) && !mine.ContainsKey(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
                if (take.Count > 0) { Package.WriteIni(pkg.LauncherIni, take); any = true; }
            }
            catch (Exception ex) { log?.Invoke("carry launcher.ini: " + ex.Message); }
            // the game's options and controls: the values the player set in the other install, written into this one's
            // file (a newer larp's own lines and options stay)
            foreach (string f in new[] { "options.ini", "controls.ini" })
                try
                {
                    string src = Path.Combine(from, f), dest = Path.Combine(pkg.Root, f);
                    if (!File.Exists(src)) continue;
                    var theirs = Package.ReadIni(src);
                    var mine = Package.ReadIni(dest);
                    var take = theirs.Where(kv => !mine.TryGetValue(kv.Key, out string v) || v != kv.Value).ToDictionary(kv => kv.Key, kv => kv.Value);
                    if (take.Count == 0 && File.Exists(dest)) continue;
                    if (!File.Exists(dest)) { File.Copy(src, dest); any = true; continue; }
                    Package.WriteIni(dest, take);
                    any = true;
                }
                catch (Exception ex) { log?.Invoke("carry " + f + ": " + ex.Message); }
            try
            {
                string src = Path.Combine(from, "game-dir.txt");
                if (File.Exists(src) && (!File.Exists(pkg.GameDirFile) || pkg.ReadGameDir().Length == 0)) { File.Copy(src, pkg.GameDirFile, true); any = true; }
            }
            catch (Exception ex) { log?.Invoke("carry game-dir.txt: " + ex.Message); }
            // the saves and the game's own settings in data\, when there are none here yet
            try
            {
                string src = Path.Combine(from, "data"), to = Path.Combine(pkg.Root, "data");
                bool empty = !Directory.Exists(to) || !Directory.EnumerateFiles(to, "*", SearchOption.AllDirectories).Any();
                if (empty && Directory.Exists(src))
                    foreach (string f in Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories))
                    {
                        string dest = Path.Combine(to, f.Substring(src.Length).TrimStart('\\'));
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        File.Copy(f, dest, false);
                        any = true;
                    }
            }
            catch (Exception ex) { log?.Invoke("carry data: " + ex.Message); }
            log?.Invoke(any ? "settings and saves taken over from " + from : "nothing to take over from " + from);
            return any ? from : null;
        }
    }
}
