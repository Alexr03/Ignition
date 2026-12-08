// larp.exe as Windows lists it. The exe has no version information and no icon, so Task Manager, the taskbar and
// Alt+Tab named the game "larp.exe" with a blank icon. Before each start Ignition writes a description ("Grand Theft
// Auto VI") and the game's logo into the exe's resources, the way any program carries its own. The file keeps its
// name: NVIDIA's shader heap setting (larp.exe nv-profile) is kept for that name, and larp finds its folders by it.
// Only the resources change; the program is the same. A larp update brings a plain larp.exe, which gets them again.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Ignition
{
    static class ExeIdentity
    {
        public const string Description = GameWindow.Name;

        /// <summary>Whether the exe already carries the game's description.</summary>
        public static bool Has(string exe)
        {
            try { return FileVersionInfo.GetVersionInfo(exe).FileDescription == Description; }
            catch { return false; }
        }

        /// <summary>Gives <paramref name="exe"/> the game's description and the icon in <paramref name="icoPath"/>, unless it
        /// has them. The change is made on a copy, which then takes the exe's place, so a failure leaves the exe as it was.
        /// Returns null when it was done (or not needed), else why not.</summary>
        public static string Ensure(string exe, string icoPath)
        {
            if (!File.Exists(exe)) return "no " + Path.GetFileName(exe);
            // done, unless the exe still has an icon group of its own beside the logo (written by an older Ignition,
            // which left a newer larp's own icon in, and Windows showed that one)
            if (Has(exe) && Existing(exe, RT_GROUP_ICON).TrueForAll(g => g.Lang == Lang && g.Name is int n && n == 1)) return null;
            if (icoPath == null || !File.Exists(icoPath)) return "no icon to give it";
            string temp = exe + ".ignition-tmp", old = exe + ".ignition-old";
            try
            {
                File.Copy(exe, temp, true);
                Write(temp, File.ReadAllBytes(icoPath));
                if (FileVersionInfo.GetVersionInfo(temp).FileDescription != Description) return "Windows didn't keep the description";
                File.Replace(temp, exe, old, true);
                try { File.Delete(old); } catch { }
                return null;
            }
            catch (Exception ex) { return ex.Message; }
            finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
        }

        const int RT_ICON = 3, RT_GROUP_ICON = 14, RT_VERSION = 16;
        const ushort Lang = 0x0409; // US English, as the version block's translation says

        static void Write(string exe, byte[] ico)
        {
            // the .ico: its 6-byte header, then 16 bytes for each image (size, colors, planes, bits, length, offset)
            if (ico.Length < 6 || BitConverter.ToUInt16(ico, 2) != 1) throw new InvalidDataException("not an icon file");
            int count = BitConverter.ToUInt16(ico, 4);
            // icons the exe carries itself (a newer larp's own): Windows shows the first group it finds, which was
            // theirs, so they are taken out
            var old = Existing(exe, RT_GROUP_ICON);
            old.AddRange(Existing(exe, RT_ICON));
            old.AddRange(Existing(exe, RT_VERSION)); // its own name and version, read before the game's otherwise
            IntPtr h = BeginUpdateResource(exe, false);
            if (h == IntPtr.Zero) throw new IOException("can't open " + Path.GetFileName(exe) + " for its resources (" + Marshal.GetLastWin32Error() + ")");
            bool ok = false;
            try
            {
                foreach (var (type, name, lang) in old)
                {
                    // what is written next anyway (the group 1, the images 1 to count, in US English) is replaced by it
                    if (lang == Lang && name is int id && (type == RT_ICON ? id >= 1 && id <= count : id == 1)) continue;
                    bool gone = name is string s ? UpdateResource(h, (IntPtr)type, s, lang, null, 0)
                                                 : UpdateResource(h, (IntPtr)type, (IntPtr)(int)name, lang, null, 0);
                    if (!gone) throw new IOException("Windows refused to take out an icon (" + Marshal.GetLastWin32Error() + ")");
                }
                // the group: the same header, then 14 bytes for each image, its resource number in place of the offset
                var group = new MemoryStream();
                group.Write(ico, 0, 6);
                for (int i = 0; i < count; i++)
                {
                    int at = 6 + i * 16;
                    int length = BitConverter.ToInt32(ico, at + 8), offset = BitConverter.ToInt32(ico, at + 12);
                    if (offset < 0 || length <= 0 || offset + length > ico.Length) throw new InvalidDataException("a damaged icon file");
                    var image = new byte[length];
                    Buffer.BlockCopy(ico, offset, image, 0, length);
                    Update(h, RT_ICON, i + 1, image);
                    group.Write(ico, at, 12);
                    group.Write(BitConverter.GetBytes((ushort)(i + 1)), 0, 2);
                }
                Update(h, RT_GROUP_ICON, 1, group.ToArray());
                Update(h, RT_VERSION, 1, VersionBlock());
                ok = true;
            }
            finally
            {
                if (!EndUpdateResource(h, !ok) && ok) throw new IOException("Windows couldn't write the resources (" + Marshal.GetLastWin32Error() + ")");
            }
        }

        /// <summary>The resources of one type in an exe: their names (a number or a string) and languages.</summary>
        static System.Collections.Generic.List<(int Type, object Name, ushort Lang)> Existing(string exe, int type)
        {
            var found = new System.Collections.Generic.List<(int, object, ushort)>();
            IntPtr m = LoadLibraryEx(exe, IntPtr.Zero, 0x2 | 0x20); // LOAD_LIBRARY_AS_DATAFILE | AS_IMAGE_RESOURCE
            if (m == IntPtr.Zero) return found;
            try
            {
                var names = new System.Collections.Generic.List<object>();
                EnumResourceNames(m, (IntPtr)type, (mod, t, n, l) =>
                {
                    long v = n.ToInt64();
                    names.Add((v >> 16) == 0 ? (object)(int)v : Marshal.PtrToStringUni(n));
                    return true;
                }, IntPtr.Zero);
                foreach (object n in names)
                {
                    EnumResLangProc add = (mod, t, nm, lang, l) => { found.Add((type, n, lang)); return true; };
                    if (n is string s) EnumResourceLanguages(m, (IntPtr)type, s, add, IntPtr.Zero);
                    else EnumResourceLanguages(m, (IntPtr)type, (IntPtr)(int)n, add, IntPtr.Zero);
                }
            }
            finally { FreeLibrary(m); }
            return found;
        }

        delegate bool EnumResNameProc(IntPtr module, IntPtr type, IntPtr name, IntPtr param);
        delegate bool EnumResLangProc(IntPtr module, IntPtr type, IntPtr name, ushort lang, IntPtr param);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr m);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool EnumResourceNames(IntPtr m, IntPtr type, EnumResNameProc proc, IntPtr param);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool EnumResourceLanguages(IntPtr m, IntPtr type, IntPtr name, EnumResLangProc proc, IntPtr param);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool EnumResourceLanguages(IntPtr m, IntPtr type, string name, EnumResLangProc proc, IntPtr param);

        static void Update(IntPtr h, int type, int name, byte[] data)
        {
            if (!UpdateResource(h, (IntPtr)type, (IntPtr)name, Lang, data, (uint)data.Length))
                throw new IOException("Windows refused a resource (" + Marshal.GetLastWin32Error() + ")");
        }

        // ---------------------------------------------------------------- the version block (VS_VERSIONINFO)

        static byte[] VersionBlock()
        {
            var strings = new[]
            {
                // .NET's reader takes a block only with the company and the version in it
                ("CompanyName", "larp"),
                ("FileDescription", Description),
                ("FileVersion", "1.0.0.0"),
                ("ProductName", Description),
                ("ProductVersion", "1.0.0.0"),
                ("InternalName", "larp"),
                ("OriginalFilename", "larp.exe"),
                ("Comments", "larp, with the game's name and icon set by Ignition"),
            };
            var entries = new MemoryStream();
            foreach (var (k, v) in strings) Append(entries, Block(k, Str(v), 1, v.Length + 1, null));
            byte[] stringTable = Block("040904B0", null, 1, 0, entries.ToArray());
            byte[] stringInfo = Block("StringFileInfo", null, 1, 0, stringTable);
            byte[] translation = Block("Translation", new byte[] { 0x09, 0x04, 0xB0, 0x04 }, 0, 4, null);
            byte[] varInfo = Block("VarFileInfo", null, 1, 0, translation);
            var children = new MemoryStream();
            Append(children, stringInfo);
            Append(children, varInfo);
            return Block("VS_VERSION_INFO", Fixed(), 0, 52, children.ToArray());
        }

        /// <summary>VS_FIXEDFILEINFO: version 1.0.0.0, an application for Windows.</summary>
        static byte[] Fixed()
        {
            var m = new MemoryStream();
            foreach (uint v in new uint[] { 0xFEEF04BD, 0x00010000, 0x00010000, 0, 0x00010000, 0, 0x3F, 0, 0x00040004, 1, 0, 0, 0 })
                m.Write(BitConverter.GetBytes(v), 0, 4);
            return m.ToArray();
        }

        static byte[] Str(string s) => Encoding.Unicode.GetBytes(s + "\0");

        /// <summary>One block: its length, its value's length (in characters for text), its type (1 text, 0 binary),
        /// its key, its value and its children, each part starting on 4 bytes.</summary>
        static byte[] Block(string key, byte[] value, ushort type, int valueLength, byte[] children)
        {
            var m = new MemoryStream();
            m.Write(new byte[6], 0, 6);
            byte[] k = Str(key);
            m.Write(k, 0, k.Length);
            Pad(m);
            if (value != null) { m.Write(value, 0, value.Length); }
            if (children != null) { Pad(m); m.Write(children, 0, children.Length); }
            byte[] b = m.ToArray();
            BitConverter.GetBytes((ushort)b.Length).CopyTo(b, 0);
            BitConverter.GetBytes((ushort)valueLength).CopyTo(b, 2);
            BitConverter.GetBytes(type).CopyTo(b, 4);
            return b;
        }

        static void Append(MemoryStream m, byte[] block) { Pad(m); m.Write(block, 0, block.Length); }
        static void Pad(MemoryStream m) { while (m.Length % 4 != 0) m.WriteByte(0); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr BeginUpdateResource(string file, bool deleteExisting);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateResource(IntPtr h, IntPtr type, IntPtr name, ushort lang, byte[] data, uint size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool UpdateResource(IntPtr h, IntPtr type, string name, ushort lang, byte[] data, uint size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool EndUpdateResource(IntPtr h, bool discard);
    }
}
