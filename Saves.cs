// The game's saves, as larp keeps them (crates/larp-hle/src/modules/xgamesave.rs): under data\<title>\saves\<user>\
// <configuration>\, one folder per save ("<name>~<hash>"), holding numbered versions (v1, v2, …; the highest is the save).
// A version's "manifest" is length-prefixed strings (u32, little-endian, UTF-8): the save's name, the name the game
// shows, then its data files' names; data file i is the file "i" beside it. Darner keeps them the same way.
// The save manager's changes are made as larp makes a save: a new version is written as "v<n>.new" and renamed to
// "v<n>" when whole, so a save is never half-written; larp drops the older versions when it next reads the save. What
// is inside the data files is the game's own and isn't known, so nothing here changes it.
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
        /// <summary>The data files' names, as the manifest lists them (file i is the i-th).</summary>
        public List<string> Blobs = new List<string>();
        /// <summary>The save's folder name ("&lt;name&gt;~&lt;hash&gt;").</summary>
        public string FolderName => Path.GetFileName(Folder);
        /// <summary>What the list shows: the game's own name for it, else its name.</summary>
        public string Title => !string.IsNullOrWhiteSpace(Display) ? Display : Name;
    }

    static class Saves
    {
        static readonly Regex VersionDir = new Regex(@"^v(\d+)$", RegexOptions.IgnoreCase);

        /// <summary>Every save under data\, newest first. Empty when the game hasn't saved yet.</summary>
        public static List<SaveInfo> Find(Package pkg) => Find(pkg.DataDir);

        /// <summary>Every save under the folder <paramref name="dir"/>, newest first.</summary>
        public static List<SaveInfo> Find(string dir)
        {
            var found = new List<SaveInfo>();
            if (!Directory.Exists(dir)) return found;
            IEnumerable<string> manifests;
            try { manifests = Directory.EnumerateFiles(dir, "manifest", SearchOption.AllDirectories).ToList(); }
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
                var s = new SaveInfo { Name = parts[0], Display = parts[1], Version = dir, Folder = Path.GetDirectoryName(dir), Blobs = parts.Skip(2).ToList() };
                for (int i = 0; i < parts.Count - 2; i++)
                {
                    string f = Path.Combine(dir, i.ToString());
                    if (!File.Exists(f)) continue;
                    s.Files.Add(f);
                    s.Size += new FileInfo(f).Length;
                }
                // when it was saved, as larp tells the game: the manifest, written last
                s.Modified = File.GetLastWriteTime(manifest);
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

        // ---------------------------------------------------------------- changes (the game must not be running)

        static byte[] Manifest(string name, string display, IEnumerable<string> blobs)
        {
            var ms = new MemoryStream();
            foreach (string part in new[] { name, display }.Concat(blobs))
            {
                byte[] b = Encoding.UTF8.GetBytes(part);
                ms.Write(BitConverter.GetBytes(b.Length), 0, 4);
                ms.Write(b, 0, b.Length);
            }
            return ms.ToArray();
        }

        /// <summary>The folder name larp gives the save called <paramref name="name"/>: the name with every byte but
        /// letters, digits, - and _ written %XX, cut to 100 characters, then ~ and the name's 64-bit FNV-1a hash.</summary>
        public static string FolderNameOf(string name)
        {
            ulong h = 0xcbf29ce484222325;
            var readable = new StringBuilder();
            foreach (byte b in Encoding.UTF8.GetBytes(name))
            {
                h = (h ^ b) * 0x100000001b3;
                bool plain = b >= 'A' && b <= 'Z' || b >= 'a' && b <= 'z' || b >= '0' && b <= '9' || b == '-' || b == '_';
                readable.Append(plain ? ((char)b).ToString() : "%" + b.ToString("X2"));
            }
            string r = readable.ToString();
            return (r.Length > 100 ? r.Substring(0, 100) : r) + "~" + h.ToString("x16");
        }

        static int Highest(string folder) =>
            Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName)
                .Select(n => Regex.Match(n, @"^v(\d+)(\.new)?$", RegexOptions.IgnoreCase)).Where(m => m.Success)
                .Select(m => int.TryParse(m.Groups[1].Value, out int v) ? v : 0).DefaultIfEmpty(0).Max();

        /// <summary>Gives the save another name in the game's save list: a new version with the same data files.</summary>
        public static void Rename(SaveInfo s, string display)
        {
            if (s.Files.Count != s.Blobs.Count) throw new IOException(L.T("Some of the save's data files are missing."));
            int n = Highest(s.Folder) + 1;
            string staged = Path.Combine(s.Folder, "v" + n + ".new"), done = Path.Combine(s.Folder, "v" + n);
            if (Directory.Exists(staged)) Directory.Delete(staged, true);
            Directory.CreateDirectory(staged);
            try
            {
                for (int i = 0; i < s.Blobs.Count; i++) File.Copy(Path.Combine(s.Version, i.ToString()), Path.Combine(staged, i.ToString()));
                File.WriteAllBytes(Path.Combine(staged, "manifest"), Manifest(s.Name, display, s.Blobs));
                Directory.Move(staged, done);
            }
            catch { try { Directory.Delete(staged, true); } catch { } throw; }
        }

        /// <summary>Makes the save the newest one larp tells the game about (its manifest's time is now).</summary>
        public static void MarkNewest(SaveInfo s) => File.SetLastWriteTime(Path.Combine(s.Version, "manifest"), DateTime.Now);

        /// <summary>Puts the save (its folder, with the current version only) in a zip that Import takes.</summary>
        public static void Export(SaveInfo s, string zip)
        {
            string part = zip + ".part";
            if (File.Exists(part)) File.Delete(part);
            using (var z = System.IO.Compression.ZipFile.Open(part, System.IO.Compression.ZipArchiveMode.Create))
            {
                string v = Path.GetFileName(s.Version);
                foreach (string f in Directory.GetFiles(s.Version))
                    System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(z, f, s.FolderName + "/" + v + "/" + Path.GetFileName(f));
            }
            if (File.Exists(zip)) File.Delete(zip);
            File.Move(part, zip);
        }

        /// <summary>A save inside a zip: where its folder is in the zip, its folder's name and its current version's entries.</summary>
        public sealed class Packed
        {
            public string Path, FolderName, Name, Display;
            public List<System.IO.Compression.ZipArchiveEntry> Entries;
        }

        /// <summary>The saves in a zip (an exported save, or a backup of every save): for each save folder, its highest
        /// version whose manifest reads and whose data files are all there.</summary>
        public static List<Packed> SavesIn(System.IO.Compression.ZipArchive zip)
        {
            var found = new List<Packed>();
            var byDir = zip.Entries.Where(e => e.Name.Length > 0)
                .GroupBy(e => { string f = e.FullName.Replace('\\', '/'); int i = f.LastIndexOf('/'); return i < 0 ? "" : f.Substring(0, i); }, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            var best = new Dictionary<string, (int N, Packed P)>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in byDir)
            {
                string dir = kv.Key;
                int cut = dir.LastIndexOf('/');
                string vName = cut < 0 ? dir : dir.Substring(cut + 1), saveDir = cut < 0 ? "" : dir.Substring(0, cut);
                var m = VersionDir.Match(vName);
                if (!m.Success || saveDir.Length == 0 || !int.TryParse(m.Groups[1].Value, out int n)) continue;
                var manifest = kv.Value.FirstOrDefault(e => e.Name.Equals("manifest", StringComparison.OrdinalIgnoreCase));
                if (manifest == null || manifest.Length > 1 << 20) continue;
                List<string> parts;
                using (var st = manifest.Open()) { var ms = new MemoryStream(); st.CopyTo(ms); parts = Strings(ms.ToArray()); }
                if (parts == null || parts.Count < 2) continue;
                string folderName = saveDir.Substring(saveDir.LastIndexOf('/') + 1);
                if (!folderName.Equals(FolderNameOf(parts[0]), StringComparison.OrdinalIgnoreCase)) continue; // not this save's folder
                if (Enumerable.Range(0, parts.Count - 2).Any(i => !kv.Value.Any(e => e.Name == i.ToString()))) continue; // not whole
                if (best.TryGetValue(saveDir, out var had) && had.N >= n) continue;
                best[saveDir] = (n, new Packed { Path = saveDir, FolderName = folderName, Name = parts[0], Display = parts[1], Entries = kv.Value });
            }
            found.AddRange(best.Values.Select(b => b.P));
            return found;
        }

        /// <summary>Puts a save from a zip in the folder <paramref name="dest"/> (its save folder inside it), in place of
        /// the save there of the same name. The new one is written whole beside it first.</summary>
        public static void PutBack(Packed p, string dest)
        {
            string target = Path.Combine(dest, p.FolderName), staged = target + ".ignition-new", gone = target + ".gone";
            if (Directory.Exists(staged)) Directory.Delete(staged, true);
            string v = Path.Combine(staged, "v1");
            Directory.CreateDirectory(v);
            try
            {
                foreach (var e in p.Entries)
                {
                    if (e.Name.Contains("/") || e.Name.Contains("\\") || e.Name.Contains("..")) continue;
                    System.IO.Compression.ZipFileExtensions.ExtractToFile(e, Path.Combine(v, e.Name), true);
                }
                if (Directory.Exists(gone)) Directory.Delete(gone, true);
                if (Directory.Exists(target)) Directory.Move(target, gone); // larp also deletes a .gone folder it finds
                Directory.Move(staged, target);
                try { Directory.Delete(gone, true); } catch { }
            }
            catch { try { Directory.Delete(staged, true); } catch { } throw; }
        }

        // ---------------------------------------------------------------- saves from another launcher

        /// <summary>A folder another launcher (or larp on its own) keeps the game's saves in, and the saves in it.</summary>
        public sealed class Place
        {
            public string Name, Dir;
            public List<SaveInfo> Saves;
        }

        static string Full(string dir) { try { return Path.GetFullPath(dir).TrimEnd('\\'); } catch { return dir; } }

        /// <summary>The places other launchers keep saves, that hold any and aren't this package's own: larp's own
        /// folder (%LOCALAPPDATA%\larp\data, where larp keeps them when the launcher that starts it doesn't say where),
        /// a LARP_DATA_DIR set in Windows, and Darner's data folder.</summary>
        public static List<Place> OtherPlaces(Package pkg)
        {
            var places = new List<Place>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Full(pkg.DataDir) };
            void add(string name, Func<string> dir)
            {
                string d;
                try { d = dir(); } catch { return; }
                if (string.IsNullOrWhiteSpace(d) || !seen.Add(Full(d))) return;
                var saves = Find(d);
                if (saves.Count > 0) places.Add(new Place { Name = name, Dir = d, Saves = saves });
            }
            string local = Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            add(L.T("larp's own folder"), () => Path.Combine(local, "larp", "data"));
            add("LARP_DATA_DIR", () => Environment.GetEnvironmentVariable("LARP_DATA_DIR", EnvironmentVariableTarget.User)
                                       ?? Environment.GetEnvironmentVariable("LARP_DATA_DIR", EnvironmentVariableTarget.Machine));
            add("Darner", Darner.DataDir);
            // Ignition's other installs (each keeps its saves in its own data\)
            foreach (string other in Carry.Others(pkg.Root))
                add("Ignition: " + other, () => Path.Combine(other, "data"));
            // a fork of larp started by its own scripts keeps its saves in a folder of its own, as GimzzyLarp's in
            // %APPDATA%\GimzzyLarp\data: any folder with larp in its name there or in %LOCALAPPDATA%
            string roaming = Environment.GetEnvironmentVariable("APPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (string root in new[] { roaming, local }.Where(r => !string.IsNullOrEmpty(r)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string[] dirs;
                try { dirs = Directory.GetDirectories(root, "*larp*"); } catch { continue; }
                foreach (string d in dirs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    add(Path.GetFileName(d), () => Path.Combine(d, "data"));
            }
            return places;
        }

        /// <summary>The saves in a folder picked by hand: another launcher's folder (its data\ folder, when it has one
        /// with saves) or the folder the saves are in. Null when it holds none.</summary>
        public static Place PlaceIn(string folder)
        {
            string data = Path.Combine(folder, "data");
            var saves = Directory.Exists(data) ? Find(data) : new List<SaveInfo>();
            if (saves.Count == 0) { data = folder; saves = Find(folder); }
            return saves.Count == 0 ? null : new Place { Name = Path.GetFileName(Full(folder)), Dir = data, Saves = saves };
        }

        /// <summary>Whether two folders are the same one.</summary>
        public static bool Same(string a, string b) => string.Equals(Full(a), Full(b), StringComparison.OrdinalIgnoreCase);

        /// <summary>Where a save from elsewhere goes in this package: the same place under data\ (from the title's
        /// folder on: &lt;title&gt;\saves\&lt;user&gt;\&lt;configuration&gt;), else the folder the saves here are in, else null.</summary>
        public static string Destination(Package pkg, SaveInfo s)
        {
            var parts = Path.GetDirectoryName(s.Folder).Split('\\');
            int at = Array.FindLastIndex(parts, p => p.Equals("saves", StringComparison.OrdinalIgnoreCase));
            if (at >= 1) return Path.Combine(new[] { pkg.DataDir }.Concat(parts.Skip(at - 1)).ToArray());
            return Home(pkg);
        }

        /// <summary>Copies a save (its current version) into the folder <paramref name="dest"/>, in place of the save
        /// there of the same name. The copy is written whole beside it first; the save it was copied from stays.</summary>
        public static void CopyIn(SaveInfo s, string dest)
        {
            if (s.Files.Count != s.Blobs.Count) throw new IOException(L.T("Some of the save's data files are missing."));
            Directory.CreateDirectory(dest);
            string target = Path.Combine(dest, s.FolderName), staged = target + ".ignition-new", gone = target + ".gone";
            if (Directory.Exists(staged)) Directory.Delete(staged, true);
            string v = Path.Combine(staged, "v1");
            Directory.CreateDirectory(v);
            try
            {
                for (int i = 0; i < s.Blobs.Count; i++) File.Copy(Path.Combine(s.Version, i.ToString()), Path.Combine(v, i.ToString()));
                string manifest = Path.Combine(v, "manifest");
                File.Copy(Path.Combine(s.Version, "manifest"), manifest);
                File.SetLastWriteTime(manifest, s.Modified); // when it was saved stays as it was
                if (Directory.Exists(gone)) Directory.Delete(gone, true);
                if (Directory.Exists(target)) Directory.Move(target, gone);
                Directory.Move(staged, target);
                try { Directory.Delete(gone, true); } catch { }
            }
            catch { try { Directory.Delete(staged, true); } catch { } throw; }
        }

        /// <summary>Sends the save's folder to the Recycle Bin.</summary>
        public static void Delete(SaveInfo s) =>
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(s.Folder, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);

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
