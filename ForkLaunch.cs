// What a fork of larp adds when its own launch script starts it (bin\launch.ps1, as GimzzyLarpV4's), done the same
// way when Ignition starts it: the switches its options.ini keys stand for, its bin\extra-env.txt, its MFG
// Unlocker set-up and its keyboard bindings. Each is passed only when the fork's launch script passes it too, so
// larp's own package, whose launch.ps1 has none of them, starts as it always has. The data and cache folders stay
// Ignition's (LARP_DATA_DIR, LARP_CACHE_DIR), so Settings, Saves and the save backups go on finding the game's files.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Ignition
{
    static class ForkLaunch
    {
        /// <summary>The installed package's bin\launch.ps1, or "" (larp's own has one too; a fork's says more).</summary>
        static string Script(Package pkg)
        {
            try { string f = Path.Combine(pkg.Bin, "launch.ps1"); return File.Exists(f) ? File.ReadAllText(f) : ""; }
            catch { return ""; }
        }

        /// <summary>Whether the fork's launch script starts the game again when it ends with this code (199: its
        /// F10 > Misc > Restart now).</summary>
        public static bool Restarts(Package pkg, int code) =>
            code == 199 && Regex.IsMatch(Script(pkg), @"ExitCode\s*-eq\s*199\b");

        /// <summary>Adds the fork's switches to <paramref name="psi"/>; returns a line for the log saying which, or null.</summary>
        public static string Apply(Package pkg, ProcessStartInfo psi)
        {
            string script = Script(pkg);
            var set = new List<string>();
            var skipped = new List<string>();
            void put(string name, string value) { psi.EnvironmentVariables[name] = value; set.Add(name + "=" + value); }
            bool uses(string name) => script.IndexOf(name, StringComparison.Ordinal) >= 0;

            if (script.Length > 0)
            {
                var opt = Package.ReadIni(pkg.OptionsIni);
                string O(string key, string dflt) => opt.TryGetValue(key, out string v) && v.Length > 0 ? v.ToLowerInvariant() : dflt;

                if (uses("LARP_SUBRENDER_WORKERS"))
                {
                    string rt = O("recording_threads", "default");
                    if (Regex.IsMatch(rt, "^[5-8]$")) put("LARP_SUBRENDER_WORKERS", rt);
                    // the fork's own fix for Intel Core Ultra freezing with 8 recording threads, when left at default
                    else if (rt == "default" && uses("Core\\(TM\\) Ultra") && CpuName().IndexOf("Core(TM) Ultra", StringComparison.OrdinalIgnoreCase) >= 0)
                        put("LARP_SUBRENDER_WORKERS", "5");
                }
                string bindings = Path.Combine(pkg.Bin, "bindings.ini");
                if (uses("LARP_MNK_BINDINGS") && O("keyboard", "on") == "on" && File.Exists(bindings)) put("LARP_MNK_BINDINGS", bindings);
                if (uses("LARP_PIPELINE_WAIT") && O("shader_wait", "full") == "skip") put("LARP_PIPELINE_WAIT", "0");
                if (uses("LARP_RAY_TRACING") && O("ray_tracing", "full") is string ray && (ray == "reduced" || ray == "off")) put("LARP_RAY_TRACING", ray);
                if (uses("LARP_GRAPHICS") && O("graphics", "default") == "ultra") put("LARP_GRAPHICS", "ultra");
                if (uses("LARP_CARD_TIMES") && O("detailed_log", "off") == "on") { put("LARP_LOG", "info,larp=trace"); put("LARP_CARD_TIMES", "1"); }

                string mfg = Path.Combine(pkg.Bin, "mfg", "MFGUnlocker.dll");
                if (uses("LARP_MFG_UNLOCKER_DLL") && File.Exists(mfg))
                {
                    put("LARP_MFG_UNLOCKER_DLL", mfg);
                    if (uses("RTX40MFG-UI.ini"))
                        try { QuietMfgMenu(Path.Combine(pkg.Bin, "RTX40MFG-UI.ini")); } catch (Exception ex) { set.Add("(RTX40MFG-UI.ini: " + ex.Message + ")"); }
                }
            }

            // bin\extra-env.txt: LARP_NAME=value lines, applied last as the fork's script does; never the data and cache
            // folders, which Ignition's Settings and Saves read
            string extra = Path.Combine(pkg.Bin, "extra-env.txt");
            if (File.Exists(extra))
            {
                string[] lines;
                try { lines = File.ReadAllLines(extra); } catch { lines = new string[0]; }
                foreach (string ln in lines)
                {
                    var m = Regex.Match(ln, @"^\s*(LARP_\w+)\s*=\s*(.*?)\s*$");
                    if (!m.Success) continue;
                    string name = m.Groups[1].Value.ToUpperInvariant();
                    if (name == "LARP_DATA_DIR" || name == "LARP_CACHE_DIR") { skipped.Add(name); continue; }
                    put(name, m.Groups[2].Value);
                }
            }

            if (set.Count == 0 && skipped.Count == 0) return null;
            return "the fork's switches: " + (set.Count > 0 ? string.Join(", ", set) : "none")
                 + (skipped.Count > 0 ? "; left out of bin\\extra-env.txt (Ignition keeps its own folders): " + string.Join(", ", skipped) : "");
        }

        /// <summary>As the fork's script does: MFG Unlocker's own Backspace menu moved to F24 (135), which keyboards
        /// lack, and its first-start menu marked as shown. The rest of the file stays.</summary>
        static void QuietMfgMenu(string ui)
        {
            var lines = File.Exists(ui)
                ? File.ReadAllLines(ui).Where(l => !Regex.IsMatch(l, @"^\s*(ToggleKey|FirstLaunchMenuShown)\s*=")).ToList()
                : new List<string>();
            if (!lines.Contains("[Overlay]")) lines.Add("[Overlay]");
            var outp = new List<string>();
            foreach (string l in lines)
            {
                outp.Add(l);
                if (l == "[Overlay]") { outp.Add("ToggleKey=135"); outp.Add("FirstLaunchMenuShown=1"); }
            }
            string text = string.Join("\r\n", outp) + "\r\n";
            if (!File.Exists(ui) || File.ReadAllText(ui) != text) File.WriteAllText(ui, text, Encoding.ASCII);
        }

        static string CpuName()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                    return (k?.GetValue("ProcessorNameString") as string ?? "").Trim();
            }
            catch { return ""; }
        }
    }
}
