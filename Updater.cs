// Updating from a package zip dropped into the package's folder (larp.zip as it is published: bin\, the .cmd
// files, options.ini, README.txt, BUILD.txt at its top, or all of that inside one folder).
//
// Each file of the zip is put where this tidied folder keeps it: bin\ as it is (anything in bin\ the new build
// no longer has is removed, so no stale DLL or shader replacement is left behind), the .cmd files into scripts\
// (pointed at ..\bin\), pictures and fonts into assets\. options.ini comes new, with your values put back in;
// data\, cache\, logs\, game-dir.txt and launcher.ini are yours and never touched.
//
// It is done in three steps, so a failure leaves the folder as it was: everything is unpacked into .update\
// first; then each file it replaces is moved aside into .update-old\ and the new one moved in (a move on the
// same drive is instant); if a move fails, the old files are moved back. The zip goes to the Recycle Bin.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Ignition
{
    sealed class PackageUpdate
    {
        public string ZipPath { get; private set; }
        /// <summary>Leave the zip where it is afterwards (one chosen from elsewhere), instead of the Recycle Bin.</summary>
        public bool KeepZip { get; set; }
        /// <summary>Keep the running launcher even if the zip brings a Launcher.exe (a first install).</summary>
        public bool KeepLauncher { get; set; }
        /// <summary>The first line of the zip's BUILD.txt ("larp.exe built 2026-12-05 05:57:42; ...").</summary>
        public string BuildLine { get; private set; } = "";
        /// <summary>An update-only zip (larp's -UPDATE release, with INSTALL-UPDATE.txt): it brings larp.exe, its scripts
        /// and shader replacements but not the DLLs, DLSS, FSR or D3D12 files, so it is merged into bin\ instead of
        /// replacing it. It can't install larp where there is none.</summary>
        public bool IsPatch { get; private set; }
        /// <summary>The folder inside the zip that holds bin\ ("" when bin\ is at its top).</summary>
        string prefix;

        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        static readonly string[] UserTop = { "data", "cache", "logs", "backups", ".update", ".update-old" };
        static readonly string[] UserFiles = { "game-dir.txt", "launcher.ini", "controls.ini", "installed-mods.json" };
        static readonly string[] Pictures = { ".png", ".jpg", ".jpeg", ".bmp", ".svg", ".ico" };

        /// <summary>The zips in the package's folder that hold a larp package (bin\larp.exe), newest first.</summary>
        public static List<PackageUpdate> Find(string root)
        {
            var found = new List<PackageUpdate>();
            string[] zips;
            try { zips = Directory.GetFiles(root, "*.zip"); } catch { return found; }
            foreach (string z in zips.OrderByDescending(File.GetLastWriteTimeUtc))
            {
                var u = Read(z);
                if (u != null) found.Add(u);
            }
            return found;
        }

        /// <summary>Reads a zip's layout; null if it isn't a larp package. Throws IOException while the zip is
        /// still being copied in (it can't be opened yet).</summary>
        public static PackageUpdate Read(string zip)
        {
            using (var a = ZipFile.OpenRead(zip))
            {
                var exe = a.Entries.Where(e => Norm(e.FullName).EndsWith("bin/larp.exe", StringComparison.OrdinalIgnoreCase))
                                   .OrderBy(e => e.FullName.Length).FirstOrDefault();
                if (exe == null) return null;
                string full = Norm(exe.FullName);
                var u = new PackageUpdate { ZipPath = zip, prefix = full.Substring(0, full.Length - "bin/larp.exe".Length) };
                u.IsPatch = Path.GetFileNameWithoutExtension(zip).EndsWith("-UPDATE", StringComparison.OrdinalIgnoreCase)
                            || a.Entries.Any(e => e.Name.Equals("INSTALL-UPDATE.txt", StringComparison.OrdinalIgnoreCase));
                var build = a.Entries.FirstOrDefault(e => string.Equals(Norm(e.FullName), u.prefix + "BUILD.txt", StringComparison.OrdinalIgnoreCase));
                if (build != null)
                    using (var r = new StreamReader(build.Open())) u.BuildLine = (r.ReadLine() ?? "").Trim();
                else if (!u.IsPatch)
                {
                    // a fork of larp (as GimzzyLarpV4.0.4.zip) brings no BUILD.txt: one is written for it, named after
                    // the zip, so the old one doesn't go on naming the larp it replaced
                    u.IsFork = true;
                    u.BuildLine = ForkLine(Path.GetFileName(zip));
                }
                return u;
            }
        }

        /// <summary>A full package without a BUILD.txt: a fork of larp. Ignition writes a BUILD.txt for it (<see cref="ForkLine"/>).</summary>
        public bool IsFork { get; private set; }

        const string ForkMark = " - a larp fork without a BUILD.txt, installed by Ignition from ";

        /// <summary>The BUILD.txt line Ignition writes for a fork: "GimzzyLarpV4.0.4 - a larp fork ... from GimzzyLarpV4.0.4.zip".</summary>
        static string ForkLine(string zipName)
        {
            string name = Regex.Replace(Path.GetFileNameWithoutExtension(zipName), @"\s*\(\d+\)$", "").Trim(); // a second download's " (1)"
            return (name.Length > 0 ? name : "larp fork") + ForkMark + zipName;
        }

        /// <summary>The fork's name a BUILD.txt line Ignition wrote for a fork gives ("GimzzyLarpV4.0.4"), or null for any other line.</summary>
        public static string ForkName(string buildLine)
        {
            int i = (buildLine ?? "").IndexOf(ForkMark, StringComparison.Ordinal);
            return i > 0 ? buildLine.Substring(0, i) : null;
        }

        /// <summary>The zip a fork was installed from, as that line names it ("GimzzyLarpV4.0.4.zip"), or null. A fork from
        /// GitHub has a new release when its zip has another name.</summary>
        public static string ForkZip(string buildLine)
        {
            int i = (buildLine ?? "").IndexOf(ForkMark, StringComparison.Ordinal);
            return i > 0 ? buildLine.Substring(i + ForkMark.Length).Trim() : null;
        }

        static string Norm(string p) => p.Replace('\\', '/').TrimStart('/');

        /// <summary>When a BUILD.txt line says the build was made ("2026-12-05 05:57:42"), or null.</summary>
        public static DateTime? BuiltAt(string buildLine)
        {
            var m = Regex.Match(buildLine ?? "", @"built (\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)");
            return m.Success && DateTime.TryParse(m.Groups[1].Value, out var t) ? t : (DateTime?)null;
        }

        /// <summary>The larp version a BUILD.txt line names, or null (older builds only gave the date). The line has been
        /// "larp v1.1.6 [Windows NVIDIA / Stable] - ...", "LARP v1.1.11-amd - Windows (AMD Radeon) ..." and
        /// "Larp Community Enhanced Fork v1.1.12 (Windows NVIDIA)": the first vX.Y.Z after "larp".</summary>
        public static Version LarpVersion(string buildLine)
        {
            if (ForkName(buildLine) != null) return null; // a fork's numbers aren't larp's
            var m = Regex.Match(buildLine ?? "", @"\blarp\b.*?\b(v\d+(?:\.\d+){1,3}(?:-[a-z]+\.\d+)?)", RegexOptions.IgnoreCase);
            return m.Success ? ParseVersion(m.Groups[1].Value) : null;
        }

        /// <summary>A version as larp writes it: "v1.1.12" is 1.1.12, and a rebuild of a flavour, "v1.1.12-amd.2", is
        /// 1.1.12.2 (its zips are named larp-v1.1.12.2-windows-amd-…, so both must read the same). Null if none.</summary>
        public static Version ParseVersion(string text)
        {
            var m = Regex.Match(text ?? "", @"(\d+(?:\.\d+){1,3})(?:-[a-z]+\.(\d+))?", RegexOptions.IgnoreCase);
            if (!m.Success || !Version.TryParse(m.Groups[1].Value, out var v)) return null;
            if (m.Groups[2].Success && v.Revision < 0 && int.TryParse(m.Groups[2].Value, out int r))
                v = new Version(v.Major, v.Minor, Math.Max(0, v.Build), r);
            return v;
        }

        /// <summary>"amd" or "nvidia" from a BUILD.txt line ("[Windows AMD ...]", "v1.1.11-amd", "(Windows NVIDIA)"), or null.</summary>
        public static string LarpFlavour(string buildLine)
        {
            if (ForkName(buildLine) != null) return null;
            var m = Regex.Match(buildLine ?? "", @"\b(amd|nvidia)\b", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
        }

        /// <summary>A BUILD.txt line in a few words: "v1.1.6 (NVIDIA)", "the build of 5 Dec 2026, 05:57", or null.</summary>
        public static string Describe(string buildLine)
        {
            if (ForkName(buildLine) is string fork) return L.F("{0} (a larp fork)", fork);
            var v = LarpVersion(buildLine);
            if (v != null)
            {
                string f = LarpFlavour(buildLine);
                return "v" + v + (f == null ? "" : " (" + (f == "amd" ? "AMD" : f == "nvidia" ? "NVIDIA" : f) + ")");
            }
            var at = BuiltAt(buildLine);
            return at.HasValue ? L.F("the build of {0}", at.Value.ToString("d MMM yyyy, HH:mm", L.Culture)) : null;
        }

        /// <summary>Where a file of the package goes in the tidied folder (relative to it, with \), or null to leave
        /// it out. <paramref name="rel"/> is its path in the package, with /.</summary>
        static string Target(string rel)
        {
            string[] parts = rel.Split('/');
            string top = parts[0], name = parts[parts.Length - 1], ext = Path.GetExtension(name).ToLowerInvariant();
            if (UserTop.Contains(top, StringComparer.OrdinalIgnoreCase)) return null;
            if (parts.Length == 1)
            {
                if (UserFiles.Contains(name, StringComparer.OrdinalIgnoreCase)) return null;
                if (ext == ".cmd" || ext == ".bat") return Path.Combine("scripts", name);
                if (Pictures.Contains(ext))
                    return name.StartsWith("background", StringComparison.OrdinalIgnoreCase) ? Path.Combine("assets", "backgrounds", name)
                         : Path.Combine("assets", "logos", name);
                if (ext == ".ttf" || ext == ".otf") return Path.Combine("assets", "fonts", name);
                return name; // Launcher.exe, README.txt, BUILD.txt, options.ini, anything new
            }
            if (top.Equals("backgrounds", StringComparison.OrdinalIgnoreCase) || top.Equals("fonts", StringComparison.OrdinalIgnoreCase)
                || top.Equals("logos", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(new[] { "assets" }.Concat(parts).ToArray());
            return Path.Combine(parts); // bin\..., assets\..., scripts\..., launcher\...
        }

        /// <summary>The outcome: whether Launcher.exe itself was replaced (it takes effect at the next start).</summary>
        public sealed class Result { public bool LauncherReplaced; public int Files; }

        /// <summary>Updates the package's folder from the zip. Runs off the UI thread; <paramref name="say"/> gets
        /// short progress lines.</summary>
        public Result Apply(Package pkg, Action<string> say)
        {
            try { return ApplyCore(pkg, say); }
            finally { Cleanup(pkg.Root); } // the staging folders go, whether it worked or was rolled back
        }

        Result ApplyCore(Package pkg, Action<string> say)
        {
            string root = pkg.Root, stage = Path.Combine(root, ".update"), old = Path.Combine(root, ".update-old");
            Cleanup(root);
            Directory.CreateDirectory(stage);
            Hide(stage);
            var targets = new List<string>(); // relative paths staged
            bool newOptions = false, newReadme = false;

            // 1. unpack everything into .update\, laid out the tidy way
            say(L.T("Unpacking the update…"));
            using (var a = ZipFile.OpenRead(ZipPath))
            {
                foreach (var e in a.Entries)
                {
                    string rel = Norm(e.FullName);
                    if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    rel = rel.Substring(prefix.Length);
                    if (rel.Length == 0 || rel.EndsWith("/")) continue; // folders
                    string t = Target(rel);
                    if (t == null) continue;
                    string dest = Path.Combine(stage, t);
                    if (!Path.GetFullPath(dest).StartsWith(stage + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue; // no ..\ tricks
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    e.ExtractToFile(dest, true);
                    if (t.StartsWith("scripts" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && parts1(rel))
                        PointScriptAtBin(dest);
                    if (t.Equals("options.ini", StringComparison.OrdinalIgnoreCase)) newOptions = true;
                    if (t.Equals("README.txt", StringComparison.OrdinalIgnoreCase)) newReadme = true;
                    targets.Add(t);
                }
            }
            if (!File.Exists(Path.Combine(stage, "bin", "larp.exe"))) throw new InvalidDataException("The zip has no bin\\larp.exe.");
            if (IsPatch && !File.Exists(pkg.LarpExe))
                throw new InvalidDataException(Path.GetFileName(ZipPath) + " only updates an installed larp. Use the FULL zip to install it.");

            // your options.ini values, into the new file (its comments and any new keys come from the new one)
            if (newOptions)
            {
                var mine = Package.ReadIni(pkg.OptionsIni);
                if (mine.Count > 0) Package.WriteIni(Path.Combine(stage, "options.ini"), mine);
            }
            if (newReadme) TidyReadme(Path.Combine(stage, "README.txt"));
            if (IsFork)
            {
                File.WriteAllText(Path.Combine(stage, "BUILD.txt"), BuildLine + "\r\n", Utf8);
                targets.Add("BUILD.txt");
            }

            // 2. move the old files aside and the new ones in; on any failure, put everything back
            say(L.T("Replacing files…"));
            Directory.CreateDirectory(old);
            Hide(old);
            var movedAside = new List<string>(); // relative paths now in .update-old
            var movedIn = new List<string>();
            string self = Path.GetFullPath(typeof(PackageUpdate).Assembly.Location);
            bool launcherReplaced = false;
            try
            {
                if (IsPatch)
                {
                    // an update-only zip: each folder it brings (shader-replace\) goes as a whole, each file is replaced;
                    // what it doesn't bring (the DLLs, dlss\, fsr\, D3D12\) stays
                    string sbin = Path.Combine(stage, "bin");
                    foreach (string d in Directory.GetDirectories(sbin).Concat(Directory.GetFiles(sbin)))
                    {
                        string rel = Path.Combine("bin", Path.GetFileName(d));
                        MoveAside(root, old, rel, movedAside);
                        if (Directory.Exists(d)) Directory.Move(d, Path.Combine(root, rel)); else File.Move(d, Path.Combine(root, rel));
                        movedIn.Add(rel);
                    }
                }
                else
                {
                    // bin\ goes as a whole, so files the new build dropped don't linger
                    MoveAside(root, old, "bin", movedAside);
                    Directory.Move(Path.Combine(stage, "bin"), Path.Combine(root, "bin"));
                    movedIn.Add("bin");
                }
                foreach (string t in targets.Where(t => !t.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                {
                    string dest = Path.Combine(root, t);
                    if (string.Equals(Path.GetFullPath(dest), self, StringComparison.OrdinalIgnoreCase))
                    {
                        if (KeepLauncher) continue;
                        launcherReplaced = true;
                    }
                    if (File.Exists(dest)) MoveAside(root, old, t, movedAside); // a running exe can be moved, not overwritten
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    File.Move(Path.Combine(stage, t), dest);
                    movedIn.Add(t);
                }
            }
            catch
            {
                say(L.T("Putting the old files back…"));
                foreach (string t in movedIn.AsEnumerable().Reverse())
                    try
                    {
                        string p = Path.Combine(root, t);
                        if (Directory.Exists(p)) Directory.Delete(p, true); else if (File.Exists(p)) File.Delete(p);
                    }
                    catch { }
                foreach (string t in movedAside)
                    try
                    {
                        string from = Path.Combine(old, t), to = Path.Combine(root, t);
                        if (Directory.Exists(from)) Directory.Move(from, to); else File.Move(from, to);
                    }
                    catch { }
                throw;
            }

            // 3. the leftovers (the old Launcher.exe stays in .update-old\ while it runs; the next start clears it)
            Cleanup(root);
            if (!KeepZip)
            try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(ZipPath, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                                                                   Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
            catch { }
            return new Result { LauncherReplaced = launcherReplaced, Files = targets.Count };
        }

        static bool parts1(string rel) => rel.IndexOf('/') < 0; // a .cmd from the package's top (it points at bin\)

        static void MoveAside(string root, string old, string rel, List<string> movedAside)
        {
            string from = Path.Combine(root, rel), to = Path.Combine(old, rel);
            if (!File.Exists(from) && !Directory.Exists(from)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (Directory.Exists(from)) Directory.Move(from, to); else File.Move(from, to);
            movedAside.Add(rel);
        }

        /// <summary>Removes what an update left: .update\ and .update-old\ (whatever of it can go: an old Launcher.exe
        /// still running stays until the next start).</summary>
        public static void Cleanup(string root)
        {
            foreach (string d in new[] { ".update", ".update-old" })
            {
                string p = Path.Combine(root, d);
                if (!Directory.Exists(p)) continue;
                try { Directory.Delete(p, true); }
                catch
                {
                    foreach (string f in Directory.GetFiles(p, "*", SearchOption.AllDirectories)) try { File.Delete(f); } catch { }
                    try { Directory.Delete(p, true); } catch { }
                }
            }
        }

        static void Hide(string dir)
        {
            try { var i = new DirectoryInfo(dir); i.Attributes |= FileAttributes.Hidden; } catch { }
        }

        /// <summary>A .cmd from the package's top runs %~dp0bin\...; in scripts\ that is %~dp0..\bin\....</summary>
        static void PointScriptAtBin(string path)
        {
            string s = File.ReadAllText(path);
            File.WriteAllText(path, Regex.Replace(s, @"%~dp0bin\\", @"%~dp0..\bin\", RegexOptions.IgnoreCase), Encoding.Default);
        }

        /// <summary>The disclaimer at the end of the README (kept there when an update brings its own README).</summary>
        const string Disclaimer =
            "Disclaimer: Ignition is an unofficial, fan-made launcher. It is not affiliated with,\n" +
            "endorsed, sponsored or approved by Rockstar Games, Take-Two Interactive or Microsoft. Grand Theft\n" +
            "Auto, its names, logos and artwork, Xbox and all other trademarks and copyrighted material belong\n" +
            "to their respective owners and are used here only to identify the game. This package does not\n" +
            "include the game: it needs your own copy.";

        const string FrontEndNote =
            "Ignition is only a front end, made separately: its author made the launcher and nothing\n" +
            "else, and is not affiliated with the makers of larp, its translation layers or any other tools\n" +
            "and components it starts. Those belong to their respective authors.";

        /// <summary>The README's pointers at the .cmd files, made to say scripts\ (the rest as it comes).</summary>
        static void TidyReadme(string path)
        {
            string s = File.ReadAllText(path);
            if (!s.Contains("Disclaimer:")) s = s.TrimEnd() + "\n\n" + Disclaimer + "\n";
            if (!s.Contains("only a front end")) s = s.TrimEnd() + "\n\n" + FrontEndNote + "\n";
            if (s.Contains("scripts\\")) { File.WriteAllText(path, s, Utf8); return; }
            s = Regex.Replace(s, @"(?m)^(\d\. |   )(\S+\.cmd)( *)", m => m.Groups[1].Value + "scripts\\" + m.Groups[2].Value
                                                                   + new string(' ', Math.Max(1, m.Groups[3].Value.Length - 8)));
            int nl = s.IndexOf('\n');
            if (nl >= 0)
                s = s.Substring(0, nl + 1) + "\nLauncher.exe (Ignition) does all of the below in one window; the scripts in scripts\\ do the same without it.\n"
                    + "The launcher's pictures and fonts are in assets\\ (backgrounds\\, fonts\\, logos\\).\n" + s.Substring(nl + 1);
            File.WriteAllText(path, s, Utf8);
        }
    }
}
