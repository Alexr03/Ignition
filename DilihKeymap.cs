// larp-dilih's controls.ini: its own keymap, by situation. "[foot]" then "run = Shift | held": the action, its keys
// (comma separated, nothing for none) and how they press it (held, tap, long, toggle). [mouse] holds the mouse's
// settings. The Controls window lists the keys by situation and changes them in place: a line keeps its "how" and
// its comment, and the rest of the file stays as it is. The package ships this file; without it dilih plays with the
// same keys built in, so "Put back dilih's keys" downloads it again from the fork's repository.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Ignition
{
    static class DilihKeymap
    {
        public sealed class Binding
        {
            public string Section, Action, Keys;
            public string Id => Section + "/" + Action;
        }

        /// <summary>The situations in the keymap's order and what each is called (as dilih's own launcher names them).</summary>
        public static readonly (string Section, string Label)[] Situations =
        {
            ("general", "Everywhere"), ("foot", "On foot"), ("aim", "Aiming (right mouse held)"), ("vehicle", "Driving"),
            ("aircraft", "Flying"), ("bicycle", "Cycling"), ("swim", "Swimming"), ("parachute", "Parachute"), ("phone", "Phone"),
            ("tab_menu", "Weapon wheel (Tab held)"), ("minigame", "Minigame (U switches it)"), ("menu", "Menus and the map"),
        };

        static readonly Regex SectionLine = new Regex(@"^\s*\[\s*([A-Za-z_0-9]+)\s*\]");
        static readonly Regex KeyLine = new Regex(@"^(\s*)([A-Za-z_0-9]+)(\s*=\s*)([^|;#\r\n]*?)(\s*)(\|[^;#\r\n]*)?(\s*[;#].*)?$");

        /// <summary>The key lines of a keymap, by situation ([mouse] and lines before any section left out).</summary>
        public static List<Binding> Read(string path)
        {
            var list = new List<Binding>();
            string section = "";
            foreach (string line in File.ReadAllLines(path))
            {
                var s = SectionLine.Match(line);
                if (s.Success) { section = s.Groups[1].Value.ToLowerInvariant(); continue; }
                if (section.Length == 0 || section == "mouse") continue;
                var m = KeyLine.Match(line);
                // a key line has a "how" after "|"; settings (long_press_ms = 600) have none
                if (!m.Success || !m.Groups[6].Success) continue;
                list.Add(new Binding { Section = section, Action = m.Groups[2].Value.ToLowerInvariant(), Keys = m.Groups[4].Value.Trim() });
            }
            return list;
        }

        /// <summary>A setting of [mouse] (sensitivity, invert_y), or null.</summary>
        public static string MouseSetting(string path, string name)
        {
            string section = "";
            foreach (string line in File.ReadAllLines(path))
            {
                var s = SectionLine.Match(line);
                if (s.Success) { section = s.Groups[1].Value.ToLowerInvariant(); continue; }
                var m = KeyLine.Match(line);
                if (section == "mouse" && m.Success && m.Groups[2].Value.Equals(name, StringComparison.OrdinalIgnoreCase)) return m.Groups[4].Value.Trim();
            }
            return null;
        }

        /// <summary>Writes new keys (by <see cref="Binding.Id"/>) and [mouse] settings into the file, each line in place:
        /// its "how" and its comment stay, as does every other line.</summary>
        public static void Write(string path, IDictionary<string, string> keys, IDictionary<string, string> mouse)
        {
            var lines = File.ReadAllLines(path).ToList();
            string section = "";
            for (int i = 0; i < lines.Count; i++)
            {
                var s = SectionLine.Match(lines[i]);
                if (s.Success) { section = s.Groups[1].Value.ToLowerInvariant(); continue; }
                var m = KeyLine.Match(lines[i]);
                if (!m.Success) continue;
                string name = m.Groups[2].Value.ToLowerInvariant();
                string value = null;
                if (section == "mouse") { if (mouse != null && mouse.TryGetValue(name, out string mv)) value = mv; }
                else if (m.Groups[6].Success && keys != null && keys.TryGetValue(section + "/" + name, out string kv)) value = kv;
                if (value == null) continue;
                lines[i] = m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value + value
                           + (m.Groups[6].Success ? " " + m.Groups[6].Value : "") + m.Groups[7].Value;
            }
            File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
        }

        /// <summary>A key as Ignition captures it, in dilih's names: dilih reads larp's names (case doesn't matter)
        /// except the right-hand Shift, Ctrl and Alt, which it reads as one key with the left.</summary>
        public static string KeyName(string larpName)
        {
            switch (larpName)
            {
                case "RSHIFT": case "SHIFT": return "Shift";
                case "RCTRL": case "CTRL": return "Ctrl";
                case "RALT": case "ALT": return "Alt";
                default: return larpName;
            }
        }

        /// <summary>The action's name as the list shows it: "move_forward" as "Move forward".</summary>
        public static string ActionLabel(string action)
        {
            string s = action.Replace('_', ' ').Trim();
            return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>dilih's own controls.ini, from the fork's repository: the release installed (by its version in
        /// BUILD.txt), else the newest code.</summary>
        public static void Download(Package pkg, string path)
        {
            const string File_ = "crates/larp-hle/src/modules/gameinput/keymap.txt";
            var refs = new List<string>();
            try
            {
                var v = Regex.Match(File.Exists(pkg.BuildFile) ? File.ReadAllText(pkg.BuildFile) : "", @"\b\d+(\.\d+){1,3}\b");
                if (v.Success) refs.Add("v" + v.Value);
            }
            catch { }
            refs.Add("main");
            Exception last = null;
            foreach (string r in refs)
            {
                try
                {
                    byte[] bytes = ModCatalog.GetBytes("https://raw.githubusercontent.com/" + GitHub.DilihRepo + "/" + r + "/" + File_);
                    string text = Encoding.UTF8.GetString(bytes);
                    if (!SectionLine.IsMatch(text.Split('\n').FirstOrDefault(l => l.TrimStart().StartsWith("[")) ?? "")) throw new InvalidDataException("not a keymap");
                    File.WriteAllText(path + ".new", text.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(false));
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(path + ".new", path);
                    return;
                }
                catch (Exception ex) { last = ex; }
            }
            throw last ?? new IOException("no keymap");
        }
    }
}
