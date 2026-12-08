// The Crash tab's knowledge: what an exit code (or a crash offset from crashes.log) usually means and what helps,
// and the common problems people bring from other launchers, as "problem: solution". Taken from larp's own
// troubleshooting notes and what the launcher itself knows; every text goes through L.T.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Ignition
{
    static class CrashHelp
    {
        public const string FluxerUrl = "https://fluxer.gg/AIsq2bg7";

        public sealed class Entry
        {
            public uint[] Codes = new uint[0];      // exit codes (as unsigned 32-bit)
            public uint[] Offsets = new uint[0];    // +0x… offsets in the game image (crashes.log)
            public string Name, Fix;
            public string Link, LinkText;           // a download or page the fix needs, shown as a link under it
            public string Layer;                    // "larp" or "darner" when it is about that translation layer only
        }

        static readonly Entry[] Entries =
        {
            new Entry { Layer = "larp", Codes = new[] { 0x887A0005u, 0x887A0006u, 0x887A0007u }, Name = "The graphics card stopped responding (DXGI device removed, hung or reset).",
                Fix = "NVIDIA: the driver's shader heap is too small. Make it bigger with NVIDIA Profile Inspector (download it with the link below):\n1. Unzip it and start nvidiaProfileInspector.exe.\n2. Top left, click New and name the profile cnf.\n3. Right of the search box, click the sort icon (three lines) and tick all the boxes.\n4. Search the settings for 0x001abc0f and change 0x00000000 to 0x40000000.\n5. Click Apply changes.\n6. In the top bar, click Add application (the green button), browse to the game and choose game_scarlett_master.exe, then OK.\n7. Click Add application again and choose bin\\larp.exe in your larp folder, then OK.\n8. Top right, click Apply changes.\nAMD or little video memory: play as Series S, set the stream budget to 2500 MB, and clear the shader cache once.",
                Link = "https://github.com/Orbmu2k/nvidiaProfileInspector/releases/download/v3.0.2.3/nvidiaProfileInspector.zip", LinkText = "Download NVIDIA Profile Inspector" },
            new Entry { Layer = "larp", Codes = new[] { 0xC0000005u }, Name = "Access violation: the game or a driver read memory it may not.",
                Fix = "Update larp (Settings > Updates > Check now), then clear the shader cache (Settings > Game) so shaders are made again by the new build. On AMD RX 9000 cards this was a driver compiler crash fixed in newer larp builds. Remove mods from mods\\ to rule them out." },
            new Entry { Layer = "larp", Codes = new[] { 0xC0000409u }, Name = "The game stopped itself (stack buffer check or an intentional abort, often \"WaterTarget: no host copy of the texture\").",
                Fix = "Laptops and PCs with built-in graphics: in Windows Settings > System > Display > Graphics, add bin\\larp.exe and set it to High performance. Cards with 8 GB or less: play as Series S and set the stream budget to 2000–2500 MB. Let Windows manage the page file size, on an SSD with free space." },
            new Entry { Layer = "larp", Codes = new[] { 0x80000003u }, Name = "An assertion in the game (a breakpoint).",
                Fix = "Open data\\7952987A\\crashes.log and find the +0x… number after the game's dll on the last crash; type that number here (for example +0x3e42541) for the exact cause." },
            new Entry { Layer = "larp", Codes = new[] { 0xC000001Du }, Name = "Illegal instruction: the processor lacks an instruction larp needs.",
                Fix = "larp needs a processor with AVX2 (Intel Haswell / AMD Zen or newer). Older processors can't run it." },
            new Entry { Layer = "larp", Codes = new[] { 0xC0000135u, 0xC0000142u }, Name = "A DLL is missing or failed to start.",
                Fix = "bin\\ is incomplete: install the FULL larp zip again (Settings > Updates, or drop the zip next to Ignition.exe). Install the latest Microsoft Visual C++ Redistributable (x64), then restart Windows." },
            new Entry { Codes = new[] { 0xC0000017u, 0x8007000Eu, 0xC000012Du }, Name = "Out of memory.",
                Fix = "The game reserves far more than your RAM: set the page file to System managed (Win+R, SystemPropertiesPerformance.exe > Advanced > Virtual memory) on an SSD with free space. Close browsers and other heavy programs, and play as Series S." },
            new Entry { Layer = "larp", Codes = new[] { 0xC00000FDu, 0xC0000374u }, Name = "Stack overflow or heap corruption inside the game.",
                Fix = "Update larp and clear the shader cache. Remove mods from mods\\. If it keeps happening at the same place, copy a bug report (Log tab) and ask in larp's Fluxer server." },
            new Entry { Codes = new[] { 0xE06D7363u }, Name = "An unhandled C++ exception, usually in a graphics driver.",
                Fix = "Update your graphics driver to the newest one, then clear the shader cache once." },
            new Entry { Layer = "larp", Codes = new[] { 101u }, Name = "larp stopped on an internal error (a Rust panic).",
                Fix = "The Log tab shows a line with \"panic\" and the reason. Update larp; if it stays, copy a bug report (Log tab) and post it in larp's Fluxer server." },
            new Entry { Layer = "larp", Codes = new[] { 1u }, Name = "larp printed an error and quit before the game started.",
                Fix = "Read the first lines of the Log tab: usually the game folder is wrong (no game_scarlett_master.exe), options.ini has a bad value, or bin\\shader-replace is missing (install the FULL zip again)." },
            new Entry { Layer = "larp", Codes = new[] { 0xFFFFFFFFu, 0x40010004u, 0xC000013Au }, Name = "The game was ended from outside (Force stop, Task Manager, or its console closed).",
                Fix = "Not a crash. Closing it this way loses the pipelines compiled in that run, so the next start compiles them again: close the game with its own close button or Stop." },
            new Entry { Layer = "larp", Codes = new[] { 0x887A0001u, 0x887A0004u, 0x80070057u }, Name = "Direct3D refused a call (invalid call, unsupported, or invalid argument).",
                Fix = "Your card may lack DirectX 12 Ultimate features (ray tracing, mesh shaders, shader model 6.6): GTX 10 and 16 series cards aren't supported. Otherwise update the driver and clear the shader cache." },

            // offsets from data\7952987A\crashes.log
            new Entry { Offsets = new[] { 0x3e42541u }, Name = "Crash a few seconds after the title screen: a game file is missing.",
                Fix = "Your game folder lacks data\\ttdb\\graphics\\ttdb_graphics.ttpf (34,411,776 bytes). Copy it in from a complete copy of the game and check the game folder in Settings." },
            new Entry { Layer = "larp", Offsets = new[] { 0x247af2du }, Name = "Crash at start after changing the resolution.",
                Fix = "Delete the resolution = … line in data\\7952987A\\settings.ini. Keep the console's own output size and change the upscaler's scale in the game's F10 menu instead; for ultrawide use an ultrawide mod." },
            new Entry { Layer = "larp", Offsets = new[] { 0x2219650u }, Name = "Crash during the boot screens as Series S.",
                Fix = "Series S doesn't support native 1080p (upscaler_scale = 1.0). In data\\7952987A\\settings.ini set upscaler_scale to quality or performance, or play as Series X." },
            new Entry { Offsets = new[] { 0x2237178u, 0x2237320u }, Name = "Crash within a second: the game's packages couldn't be opened.",
                Fix = "appdata0.rpf is missing, damaged or renamed, or game_scarlett_master.exe isn't in the same folder as the .rpf files. Put them together and pick that folder in Settings." },
            new Entry { Offsets = new[] { 0x1ce6e13u, 0x29defb1u }, Name = "Crash during boot or the first minutes of loading: a damaged game file.",
                Fix = "An .rpf file was cut short or filled with zeros by an interrupted copy (often story000_restofworld.rpf or levels.rpf). Copy those files again from your original." },
            new Entry { Layer = "larp", Offsets = new[] { 0x4dcbc9du }, Name = "Crash about 15 seconds in: no usable audio output.",
                Fix = "Update larp (newer builds keep running without sound). Setting Spatial sound once on your playback device (Windows Settings > System > Sound > your device) fixed it for others." },
            new Entry { Layer = "larp", Offsets = new[] { 0x2215c35u, 0x23cf683u }, Name = "Freeze for 30 seconds, then a crash: the game's hang watchdog.",
                Fix = "Usually the first heavy shader compiling or a slow disk. Start again: what was compiled is kept, so the next start gets further. Keep the game and cache\\ on an SSD." },

            // Darner's own answers, from its README's advice
            new Entry { Layer = "darner", Codes = new[] { 0x887A0005u, 0x887A0006u, 0x887A0007u }, Name = "The graphics card stopped responding (DXGI device removed, hung or reset).",
                Fix = "Update your graphics driver. In F1 in the game: play as Series S, keep RAY TRACING off, and set MEMORY > VIDEO MEMORY LIMIT a little under your card's size. Then clear the shader cache once (Settings > Game)." },
            new Entry { Layer = "darner", Codes = new[] { 0xC0000005u }, Name = "Access violation: the game or a driver read memory it may not.",
                Fix = "Update Darner (Settings > Updates > Check now), then clear the shader cache (Settings > Game) so shaders are made again by the new version. If it stays, press ZIP LOGS (Settings > Game) and ask in Darner's Discord server with the zip." },
            new Entry { Layer = "darner", Codes = new[] { 0xC0000409u }, Name = "The game stopped itself (stack buffer check or an intentional abort).",
                Fix = "Laptops and PCs with two graphics cards: pick the fast one in F1 > PICTURE > GPU. Cards with 8 GB or less: play as Series S and set VIDEO MEMORY LIMIT in F1 a little under your card's size. Let Windows manage the page file size, on an SSD with free space." },
            new Entry { Layer = "darner", Codes = new[] { 0x80000003u }, Name = "An assertion in the game (a breakpoint).",
                Fix = "Open crashes.log (where it is, is at the top of this page) and find the +0x… number after the game's dll on the last crash; type that number here (for example +0x3e42541) for the exact cause." },
            new Entry { Layer = "darner", Codes = new[] { 0xC0000135u, 0xC0000142u }, Name = "A DLL is missing or failed to start.",
                Fix = "darner.exe may be damaged or held back by antivirus: delete darner\\darner.exe next to Ignition.exe and press Play, and Ignition downloads it again. Install the latest Microsoft Visual C++ Redistributable (x64), then restart Windows." },
            new Entry { Layer = "darner", Codes = new[] { 0xC00000FDu, 0xC0000374u }, Name = "Stack overflow or heap corruption inside the game.",
                Fix = "Update Darner and clear the shader cache. If it keeps happening at the same place, press ZIP LOGS (Settings > Game) and ask in Darner's Discord server with the zip." },
            new Entry { Layer = "darner", Codes = new[] { 101u }, Name = "Darner stopped on an internal error (a Rust panic).",
                Fix = "The Log tab shows a line with \"panic\" and the reason. Update Darner; if it stays, press ZIP LOGS (Settings > Game) and post the zip in Darner's Discord server." },
            new Entry { Layer = "darner", Codes = new[] { 0xFFFFFFFFu, 0x40010004u, 0xC000013Au }, Name = "The game was ended from outside (Force stop or Task Manager).",
                Fix = "Not a crash. Close the game with its own close button, Alt+F4 or Stop instead, so it can finish writing what it keeps." },
            new Entry { Layer = "darner", Codes = new[] { 0x887A0001u, 0x887A0004u, 0x80070057u }, Name = "Direct3D refused a call (invalid call, unsupported, or invalid argument).",
                Fix = "Update your graphics driver and clear the shader cache once (Settings > Game). In F1, turn RAY TRACING off. If it stays, press ZIP LOGS and ask in Darner's Discord server with the zip." },
            new Entry { Layer = "darner", Offsets = new[] { 0x2215c35u, 0x23cf683u }, Name = "Freeze for 30 seconds, then a crash: the game's hang watchdog.",
                Fix = "Usually the first heavy shader compiling or a slow disk. Start again: what was compiled is kept, so the next start gets further. Keep the game and Darner's shader cache on an SSD (F1 > TOOLS > SHADER CACHE FOLDER moves it)." },
        };

        /// <summary>What the typed text names: an exit code (decimal, negative or 0x… hex, "exit -1073741819") or a
        /// crash offset ("+0x3e42541"). Null when it is no code at all; the entry is null when the code isn't known.</summary>
        public static bool TryLookUp(string text, bool darner, out string normalized, out Entry entry)
        {
            string layer = darner ? "darner" : "larp";
            var Entries = CrashHelp.Entries.Where(e => e.Layer == null || e.Layer == layer).ToArray();
            entry = null; normalized = null;
            text = (text ?? "").Trim();
            if (text.Length == 0) return false;

            var off = Regex.Match(text, @"\+\s*0x([0-9a-f]{1,8})\b", RegexOptions.IgnoreCase);
            if (off.Success && uint.TryParse(off.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint o))
            {
                normalized = "+0x" + o.ToString("x");
                entry = Entries.FirstOrDefault(e => e.Offsets.Contains(o));
                return true;
            }
            uint code;
            var hex = Regex.Match(text, @"0x([0-9a-f]{1,8})\b", RegexOptions.IgnoreCase);
            var dec = Regex.Match(text, @"(-?\d{1,11})\b");
            if (hex.Success) code = uint.Parse(hex.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            else if (Regex.IsMatch(text, @"^[0-9a-f]{8}$", RegexOptions.IgnoreCase) && Regex.IsMatch(text, "[a-f]", RegexOptions.IgnoreCase)) code = uint.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            else if (dec.Success && long.TryParse(dec.Groups[1].Value, out long d) && d >= int.MinValue && d <= uint.MaxValue) code = unchecked((uint)d);
            else return false;
            normalized = (code > 0xFFFF ? "0x" + code.ToString("X8") + " (" + unchecked((int)code) + ")" : code.ToString(CultureInfo.InvariantCulture));
            entry = Entries.FirstOrDefault(e => e.Codes.Contains(code));
            return true;
        }

        /// <summary>Common problems with the chosen translation layer.</summary>
        public static (string Problem, string Solution)[] Common(bool darner) => darner ? DarnerCommon : LarpCommon;

        /// <summary>Common problems with Darner, from its README's quick advice.</summary>
        static readonly (string Problem, string Solution)[] DarnerCommon =
        {
            ("Where are Darner's settings?",
             "Press F1 in the game: resolution, DLSS, frame generation, ray tracing, controls and more are there. SAVE AND RESTART starts the game again with them, and Ignition follows it. The console and frame rate cap set in Ignition are the same ones F1 has."),
            ("The game is slow",
             "Press F2 in the game (WHAT LIMITS FPS). If it says the card (GPU): turn RAY TRACING off in F1, then lower RESOLUTION or use DLSS Quality or Performance, then try Series S. If it says the CPU: Series S helps the most."),
            ("Stutter in the first minutes of a new Darner version",
             "Darner prepares the shaders at the first start of each new version, and F1 > TOOLS > PRELOAD SHADERS does it again. Keep the game and Darner's shader cache on an SSD."),
            ("Stutters or crashes with an 8 GB card",
             "Play as Series S, keep RAY TRACING off, and set F1 > MEMORY > VIDEO MEMORY LIMIT a little under your card's size."),
            ("The picture is broken after an update",
             "Clear the shader cache (Settings > Game, or F1 > TOOLS > CLEAR SHADER CACHE). If it's still broken, use RESET ALL TO PLAY DEFAULTS in F1."),
            ("The game is too dark",
             "In F1, raise LIGHT ESTIMATE to 1, or use GRAY SHADOW LIFT."),
            ("The game runs on the wrong graphics card",
             "Pick your fast card in F1 > PICTURE > GPU. The play log's \"host device on the card\" line says which card Darner chose."),
            ("My larp saves aren't in Darner",
             "Darner keeps its own data folder. Copy the saves and storage folders from data\\7952987A\\ in the larp folder into data\\7952987A\\ in Darner's data folder, never settings.ini or temp\\."),
            ("Reporting a problem",
             "Press ZIP LOGS (Settings > Game) after the run that went wrong and attach the zip File Explorer shows. Say which graphics card, Windows version and Darner version you used."),
            ("The Play button says Choose a folder",
             "Pick the folder that holds game_scarlett_master.exe, together with its .rpf files."),
        };

        /// <summary>Common problems with larp, for people coming from other launchers or the .cmd scripts.</summary>
        static readonly (string Problem, string Solution)[] LarpCommon =
        {
            ("Pipelines compile again every time I start the game",
             "Close the game with its own close button, Alt+F4 or Stop here, not Task Manager: larp writes what it compiled when it closes. Always start from the same folder (cache\\ lives in it), keep antivirus cleanup away from cache\\, and expect one full compile after a graphics driver or a larp update that changes shaders."),
            ("I used the .cmd scripts or another launcher before",
             "Put Ignition.exe in the same folder as bin\\ and options.ini. Ignition reads the same game-dir.txt, options.ini and controls.ini, so nothing needs setting again, and the scripts keep working beside it."),
            ("Moving to a new larp folder lost my progress or my compiled shaders",
             "Copy data\\ (saves), cache\\ (compiled shaders) and game-dir.txt from the old folder into the new one."),
            ("Saves copied from Darner or VIctory start a new game or crash",
             "Copy only the saves and storage folders into data\\7952987A\\, never settings.ini or temp\\. Delete data\\7952987A\\settings.ini if you copied it."),
            ("The controller or keyboard doesn't respond at the title screen",
             "Wait until the pipeline counter at the top has finished: input is held until then. Close Steam and DS4Windows; larp reads Xbox, DualShock 4 and DualSense pads itself."),
            ("My key bindings are ignored",
             "Edit them with Edit controls in Settings: controls.ini must sit next to options.ini, and only newer larp builds read it. The Log tab says whether controls.ini was loaded."),
            ("The game runs on my laptop's built-in graphics",
             "Windows Settings > System > Display > Graphics: add bin\\larp.exe and set it to High performance."),
            ("Stutter every few seconds, or long loads",
             "Keep the game and the larp folder on an SSD, let Windows manage the page file, and close browsers and overlays. The first runs are slow while shaders are translated."),
            ("Windows Defender flags larp.exe",
             "A false positive: larp is unsigned and patches the game in memory. Its source is public on GitHub if you'd rather build it yourself."),
            ("My GTX 10 or 16 series card doesn't work",
             "The game needs DirectX 12 Ultimate (ray tracing, mesh shaders, shader model 6.6). Those cards don't have it."),
            ("How do I play full screen?",
             "Press Alt+Enter in the game for borderless full screen."),
            ("I'm stuck in first-person view",
             "Press F7, or set first_person = off in data\\7952987A\\settings.ini."),
            ("The Play button says Choose a folder",
             "Pick the folder that holds game_scarlett_master.exe, together with its .rpf files."),
        };
    }
}
