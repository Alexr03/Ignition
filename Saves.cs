// The game's saves, as larp keeps them (crates/larp-hle/src/modules/xgamesave.rs): under data\<title>\saves\<user>\
// <configuration>\, one folder per save ("<name>~<hash>"), holding numbered versions (v1, v2, …; the highest is the save).
// A version's "manifest" is length-prefixed strings (u32, little-endian, UTF-8): the save's name, the name the game
// shows, then its data files' names; data file i is the file "i" beside it. Read only: nothing here writes a save.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Ignition
{
    sealed class SaveInfo
    {
        public string Name, Display, Folder, Version;
        public DateTime Modified;
        public long Size;
        public List<string> Files = new List<string>();
        /// <summary>What the list shows: the game's own name for it, else its name.</summary>
        public string Title => !string.IsNullOrWhiteSpace(Display) ? Display : Name;
    }

    static class Saves
    {
        static readonly Regex VersionDir = new Regex(@"^v(\d+)$", RegexOptions.IgnoreCase);

        /// <summary>Every save under data\, newest first. Empty when the game hasn't saved yet.</summary>
        public static List<SaveInfo> Find(Package pkg)
        {
            var found = new List<SaveInfo>();
            if (!Directory.Exists(pkg.DataDir)) return found;
            IEnumerable<string> manifests;
            try { manifests = Directory.EnumerateFiles(pkg.DataDir, "manifest", SearchOption.AllDirectories).ToList(); }
            catch { return found; }
            // the highest committed version of each save
            foreach (var group in manifests.Where(m => VersionDir.IsMatch(Path.GetFileName(Path.GetDirectoryName(m))))
                                           .GroupBy(m => Path.GetDirectoryName(Path.GetDirectoryName(m)), StringComparer.OrdinalIgnoreCase))
            {
                string manifest = group.OrderByDescending(m => int.Parse(VersionDir.Match(Path.GetFileName(Path.GetDirectoryName(m))).Groups[1].Value)).First();
                var s = Read(manifest);
                if (s != null) found.Add(s);
            }
            return found.OrderByDescending(s => s.Modified).ToList();
        }

        static SaveInfo Read(string manifest)
        {
            try
            {
                var parts = Strings(File.ReadAllBytes(manifest));
                if (parts == null || parts.Count < 2) return null;
                string dir = Path.GetDirectoryName(manifest);
                var s = new SaveInfo { Name = parts[0], Display = parts[1], Version = dir, Folder = Path.GetDirectoryName(dir) };
                for (int i = 0; i < parts.Count - 2; i++)
                {
                    string f = Path.Combine(dir, i.ToString());
                    if (!File.Exists(f)) continue;
                    s.Files.Add(f);
                    var fi = new FileInfo(f);
                    s.Size += fi.Length;
                    if (fi.LastWriteTime > s.Modified) s.Modified = fi.LastWriteTime;
                }
                if (s.Modified == default) s.Modified = File.GetLastWriteTime(manifest);
                return s;
            }
            catch { return null; }
        }

        static List<string> Strings(byte[] b)
        {
            var list = new List<string>();
            int at = 0;
            while (at + 4 <= b.Length)
            {
                int n = BitConverter.ToInt32(b, at);
                at += 4;
                if (n < 0 || at + n > b.Length) return null; // not a manifest after all
                list.Add(Encoding.UTF8.GetString(b, at, n));
                at += n;
            }
            return at == b.Length ? list : null;
        }

        /// <summary>The folder new saves go in (a save mod is copied there): the one folder that holds the saves, or
        /// null when the game hasn't saved yet, or when there are several (more than one configuration).</summary>
        public static string Home(Package pkg)
        {
            var homes = Find(pkg).Select(s => Path.GetDirectoryName(s.Folder)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return homes.Count == 1 ? homes[0] : null;
        }

        /// <summary>A picture kept inside the save (a JPEG or PNG among its data, as GTA V's saves had), or null.
        /// Looked for in the first 16 MB of each data file.</summary>
        public static Image Picture(SaveInfo s)
        {
            foreach (string f in s.Files.OrderBy(f => new FileInfo(f).Length))
            {
                byte[] b;
                try
                {
                    using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        b = new byte[(int)Math.Min(fs.Length, 16L << 20)];
                        int got = 0, n;
                        while (got < b.Length && (n = fs.Read(b, got, b.Length - got)) > 0) got += n;
                    }
                }
                catch { continue; }
                var img = Find(b, new byte[] { 0xFF, 0xD8, 0xFF }) ?? Find(b, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
                if (img != null) return img;
            }
            return null;
        }

        /// <summary>The first picture starting with <paramref name="sig"/> that decodes and isn't tiny (an icon).</summary>
        static Image Find(byte[] b, byte[] sig)
        {
            for (int at = IndexOf(b, sig, 0), tries = 0; at >= 0 && tries < 8; at = IndexOf(b, sig, at + 1), tries++)
            {
                try
                {
                    // GDI+ reads to the picture's own end and ignores what follows
                    var ms = new MemoryStream(b, at, b.Length - at, false);
                    using (var raw = Image.FromStream(ms, false, true))
                        if (raw.Width >= 96 && raw.Height >= 54) return new Bitmap(raw);
                }
                catch { }
            }
            return null;
        }

        static int IndexOf(byte[] b, byte[] sig, int from)
        {
            for (int i = from; i <= b.Length - sig.Length; i++)
            {
                if (b[i] != sig[0]) continue;
                int j = 1;
                while (j < sig.Length && b[i + j] == sig[j]) j++;
                if (j == sig.Length) return i;
            }
            return -1;
        }
    }
}
