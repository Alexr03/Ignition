// Darner's settings as Ignition shows them in Settings: the rows of Darner's in-game F1 menu that a player sets
// (crates/darner-gpu/src/host/menu.rs, ITEMS; Darner v2026.12.04.01), with the same values, presets and links
// between rows, read from and written to the same file, darner-settings.txt (Darner.ReadSettings, WriteSettings).
// The menu's test rows (its ADVANCED page), its tools and the rows whose choices depend on the PC (the graphics
// card, the folders) stay in F1. Ignition's own console switch, frame rate and intro video are rows of F1 too
// (DARNER_MENU_CONSOLE, DARNER_MENU_FPS, DARNER_SKIP_BINK): MainForm.SyncDarnerChoices keeps those.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Ignition
{
    static class DarnerSettings
    {
        public const string Console = "DARNER_MENU_CONSOLE", Preset = "DARNER_MENU_PRESET", Ultra = "DARNER_MENU_ULTRA",
            XRes = "DARNER_MENU_RES", Aspect = "DARNER_ASPECT", SRes = "DARNER_MENU_S_RES", SOut = "DARNER_MENU_S_OUT",
            Dlss = "DARNER_MENU_DLSS", Rt = "DARNER_MENU_RT", Reflex = "DARNER_REFLEX", FrameGen = "DARNER_MENU_FRAMEGEN",
            FgType = "DARNER_MENU_FG_TYPE";

        /// <summary>One row: its file key, its caption (in capitals, as Ignition's other captions), the section it is
        /// shown in, its (stored value, shown name) choices in F1's order, and what it is when the file says nothing.</summary>
        public sealed class Setting
        {
            public string Key, Caption, Section, Note;
            public (string Value, string Name)[] Values;
            /// <summary>The value with no line in the file (Darner's own default); null: not set ("") where the row lists
            /// it, else the first listed.</summary>
            public string Unset;
            /// <summary>A preset sets it, and a change by hand makes the preset Custom.</summary>
            public bool InPresets;
            /// <summary>Shown as a dropdown (many choices or long names), else a row of segments.</summary>
            public bool Picker;
            /// <summary>Shown for one console only: "x", "s", or null for both.</summary>
            public string Console;
            public bool Lists(string v) => Values.Any(x => x.Value == v);
        }

        static readonly (string, string)[] OffOn = { ("", "Off"), ("1", "On") };
        static readonly (string, string)[] OnOff = { ("1", "On"), ("", "Off") };
        static readonly (string, string)[] Effect = { ("", "On"), ("1", "Off") };

        static Setting R(string section, string key, string caption, (string, string)[] values, string unset = null,
                         bool presets = false, bool picker = false, string console = null, string note = null) =>
            new Setting { Section = section, Key = key, Caption = caption, Values = values, Unset = unset, InPresets = presets,
                          Picker = picker, Console = console, Note = note };

        /// <summary>The rows, in the order Settings shows them. The values are F1's; Unset is what a start without the
        /// line has (Darner's own default: apps/darner/src/play.rs SETTINGS and the code that reads each switch).</summary>
        public static readonly Setting[] Rows =
        {
            // ---- picture (Settings > Graphics)
            R("picture", Preset, "PRESET", new[] { ("custom", "Custom"), ("ultra", "Ultra performance"), ("low", "Low"), ("medium", "Medium"),
                ("high", "High"), ("veryhigh", "Very high"), ("max", "Max") }, picker: true),
            R("picture", XRes, "RESOLUTION", new[] { ("1440", "2560×1440"), ("1080to1440", "1920×1080 to 2560×1440"), ("4k", "3840×2160") },
                presets: true, picker: true, console: "x"),
            R("picture", Aspect, "ASPECT RATIO", new[] { ("", "16:9"), ("16:10", "16:10 (2304×1440)"), ("21:9", "21:9 (3440×1440)"),
                ("32:9", "32:9 (5120×1440)"), ("4:3", "4:3 (1920×1440)") }, picker: true, console: "x"),
            R("picture", SRes, "RESOLUTION", new[] { ("720", "1280×720 (the game's)"), ("626", "1113×626"), ("540", "960×540"),
                ("360", "640×360 (arms flicker)") }, presets: true, picker: true, console: "s"),
            R("picture", SOut, "PICTURE SIZE", new[] { ("", "1920×1080 (the game's)"), ("1440", "2560×1440"), ("4k", "3840×2160") },
                picker: true, console: "s"),
            R("picture", Dlss, "DLSS / FSR 4", new[] { ("quality", "Quality"), ("balanced", "Balanced"), ("performance", "Performance"),
                ("ultraperformance", "Ultra performance"), ("dlaa", "DLAA (native)"), ("off", "Off") }, presets: true, picker: true),
            R("picture", "DARNER_DLSS_PRESET", "DLSS MODEL", new[] { ("", "Default"), ("auto", "Auto"), ("k", "K"), ("j", "J"), ("m", "M"), ("l", "L") }),
            R("picture", Rt, "RAY TRACING", new[] { ("off", "Off"), ("software", "Software"), ("hardware", "Hardware") }, presets: true),
            R("picture", Reflex, "NVIDIA REFLEX", new[] { ("", "Off"), ("on", "On"), ("boost", "Boost") }),
            R("picture", "DARNER_SHARPEN", "SHARPENING", new[] { ("0", "Off"), ("0.05", "0.05"), ("0.1", "0.1"), ("0.15", "0.15"), ("0.2", "0.2"),
                ("0.25", "0.25"), ("0.3", "0.3"), ("0.35", "0.35"), ("0.4", "0.4"), ("0.45", "0.45"), ("0.5", "0.5"), ("0.55", "0.55"),
                ("0.6", "0.6"), ("0.65", "0.65"), ("0.7", "0.7"), ("0.75", "0.75"), ("0.8", "0.8"), ("0.85", "0.85"), ("0.9", "0.9"),
                ("0.95", "0.95"), ("1", "1.0"), ("1.1", "1.1"), ("1.2", "1.2"), ("1.3", "1.3"), ("1.4", "1.4"), ("1.5", "1.5"), ("1.6", "1.6"),
                ("1.7", "1.7"), ("1.8", "1.8"), ("1.9", "1.9"), ("2", "2.0 (max)") }, unset: "0", picker: true),
            R("picture", "DARNER_SHARPENER", "SHARPENER", new[] { ("", "NIS"), ("cas", "CAS") }),
            // ---- frame generation
            R("framegen", FrameGen, "FRAME GENERATION", new[] { ("0", "Off"), ("2", "2×"), ("3", "3×"), ("4", "4×"), ("5", "5×"), ("6", "6×") }),
            R("framegen", FgType, "FRAME GEN TYPE", new[] { ("auto", "Auto"), ("dlss", "DLSS"), ("fsr", "FSR 3"), ("fsr4", "FSR 4") }),
            R("framegen", "DARNER_MOVIE_GATE", "PAUSED IN VIDEOS", OffOn),
            // ---- lighting
            R("lighting", "DARNER_AMBIENT", "LIGHT ESTIMATE", new[] { ("0.8", "0.8"), ("1", "1"), ("0.5", "0.5"), ("", "Off") }, unset: "0.8", presets: true),
            R("lighting", "DARNER_AMBIENT_SPECULAR", "REFLECTION ESTIMATE", OnOff, presets: true),
            R("lighting", "DARNER_AMBIENT_AIR", "FOG CAP", new[] { ("0.5", "0.5"), ("0.6", "0.6"), ("0.75", "0.75"), ("1", "1"), ("1.5", "1.5"),
                ("2", "2"), ("", "None") }, unset: "1", presets: true, picker: true),
            R("lighting", "DARNER_SHADOW_LIFT", "GRAY SHADOW LIFT", new[] { ("0", "Off"), ("0.03", "10%"), ("0.06", "20%"), ("0.09", "30%"),
                ("0.12", "40%"), ("0.15", "50%"), ("0.18", "60%"), ("0.21", "70%"), ("0.24", "80%"), ("0.27", "90%"), ("0.3", "100%") },
                unset: "0", picker: true),
            R("lighting", "DARNER_EXPOSURE", "EXPOSURE", new[] { ("-1", "−1 EV"), ("-0.5", "−0.5 EV"), ("0", "Off"), ("0.5", "+0.5 EV"), ("1", "+1 EV") },
                unset: "0"),
            R("lighting", "DARNER_PROBE_NEUTRAL", "NEUTRAL PROBE LIGHT", new[] { ("0.3", "On"), ("0", "Off") }, unset: "0"),
            R("lighting", "DARNER_WATER_LIGHT", "WATER LIGHT", OffOn),
            R("lighting", "DARNER_PAINTED_EVERY", "REPAINTED TEXTURES", new[] { ("", "Off"), ("1", "Every frame"), ("4", "Every 4 frames") },
                presets: true),
            R("lighting", "DARNER_LEAVE_OUT", "FACE RELOCATION AND HEAT HAZE", new[] { ("02384a60fda6f2d0,731a39171b568298", "Left out"),
                ("", "Run (slower)") }, unset: "02384a60fda6f2d0,731a39171b568298"),
            // ---- screen effects
            R("effects", "DARNER_NO_VIGNETTE", "VIGNETTE", Effect),
            R("effects", "DARNER_NO_AIM_VIGNETTE", "AIM AND SPEED VIGNETTE", Effect),
            R("effects", "DARNER_NO_SCREEN_GRADIENT", "DARK SCREEN EDGES", Effect),
            R("effects", "DARNER_NO_SCREEN_OVERLAY", "SCREEN OVERLAY", Effect),
            R("effects", "DARNER_NO_LENS_FLARE", "LENS FLARE", Effect),
            R("effects", "DARNER_NO_DOF", "DEPTH OF FIELD", Effect),
            // ---- memory
            R("memory", "DARNER_TEXTURE_QUALITY", "TEXTURE QUALITY", new[] { ("", "Full"), ("high", "High"), ("medium", "Medium"), ("half", "Half"),
                ("low", "Low") }, presets: true),
            R("memory", "DARNER_VRAM_BUDGET_MB", "VIDEO MEMORY LIMIT", new[] { ("", "Auto"), ("4096", "4 GB"), ("6144", "6 GB"), ("8192", "8 GB"),
                ("10240", "10 GB"), ("12288", "12 GB") }),
            // ---- display
            R("display", "DARNER_FULLSCREEN", "FULLSCREEN", OffOn),
            R("display", "DARNER_HDR", "HDR", OffOn),
            R("display", "DARNER_FPS_LINE", "FPS AT THE TOP", new[] { ("1", "On"), ("0", "Off") }, unset: "1"),
            R("display", "DARNER_PANEL", "STATS PANEL (F3)", new[] { ("0", "Off"), ("1", "On") }, unset: "0"),
            R("display", "DARNER_ADVISOR", "WHAT LIMITS FPS (F2)", new[] { ("0", "Off"), ("1", "On") }, unset: "0"),
            R("display", "DARNER_HUD_SIDE", "FPS AND STATS CORNER", new[] { ("left", "Top left"), ("right", "Top right"), ("bottom-left", "Bottom left"),
                ("bottom-right", "Bottom right") }, unset: "left"),
            // ---- controls (Settings > Game)
            R("controls", "DARNER_CONTROLS", "INPUT", new[] { ("", "Auto"), ("keyboard", "Keyboard"), ("gamepad", "Controller"), ("dualsense", "DualSense") }),
            R("controls", "DARNER_MNK", "MOUSE AND KEYBOARD", OffOn),
            R("controls", "DARNER_MOUSE_CAPTURE", "MOUSE CAPTURE", OffOn),
            R("controls", "DARNER_VEHICLE_AUTO_CENTER", "VEHICLE AUTO-CENTER", OffOn),
            R("controls", "DARNER_KEY_STICK_MENU", "MAP KEY SPEED", new[] { ("0.25", "0.25"), ("0.4", "0.4"), ("", "0.5"), ("0.75", "0.75"), ("1", "1") }),
            R("controls", "DARNER_IME_ENGLISH", "ENGLISH KEYBOARD", OffOn),
        };

        public static Setting Row(string key) => Rows.FirstOrDefault(r => r.Key == key);

        /// <summary>The rows each preset sets (menu.rs PRESETS); "custom" sets none.</summary>
        public static readonly Dictionary<string, (string Key, string Value)[]> Presets = new Dictionary<string, (string, string)[]>
        {
            ["ultra"] = new[] { (Console, "series-s"), (SRes, "540"), (XRes, "1080to1440"), (Dlss, "performance"), (Rt, "off"), ("DARNER_AMBIENT", ""),
                ("DARNER_AMBIENT_SPECULAR", ""), ("DARNER_AMBIENT_AIR", ""), ("DARNER_PAINTED_EVERY", ""), ("DARNER_TEXTURE_QUALITY", "low") },
            ["low"] = new[] { (Console, "series-s"), (SRes, "540"), (XRes, "1080to1440"), (Dlss, "performance"), (Rt, "off"), ("DARNER_AMBIENT", "0.8"),
                ("DARNER_AMBIENT_SPECULAR", "1"), ("DARNER_AMBIENT_AIR", "1"), ("DARNER_PAINTED_EVERY", ""), ("DARNER_TEXTURE_QUALITY", "half") },
            ["medium"] = new[] { (Console, "series-s"), (SRes, "720"), (XRes, "1080to1440"), (Dlss, "quality"), (Rt, "off"), ("DARNER_AMBIENT", "0.8"),
                ("DARNER_AMBIENT_SPECULAR", "1"), ("DARNER_AMBIENT_AIR", "1"), ("DARNER_PAINTED_EVERY", ""), ("DARNER_TEXTURE_QUALITY", "half") },
            ["high"] = new[] { (Console, "series-x"), (XRes, "1080to1440"), (SRes, "720"), (Dlss, "quality"), (Rt, "off"), ("DARNER_AMBIENT", "0.8"),
                ("DARNER_AMBIENT_SPECULAR", "1"), ("DARNER_AMBIENT_AIR", "1"), ("DARNER_PAINTED_EVERY", ""), ("DARNER_TEXTURE_QUALITY", "medium") },
            ["veryhigh"] = new[] { (Console, "series-x"), (XRes, "1440"), (SRes, "720"), (Dlss, "dlaa"), (Rt, "software"), ("DARNER_AMBIENT", "0.8"),
                ("DARNER_AMBIENT_SPECULAR", "1"), ("DARNER_AMBIENT_AIR", "1"), ("DARNER_PAINTED_EVERY", ""), ("DARNER_TEXTURE_QUALITY", "") },
            ["max"] = new[] { (Console, "series-x"), (XRes, "4k"), (SRes, "720"), (Dlss, "dlaa"), (Rt, "hardware"), ("DARNER_AMBIENT", "0.8"),
                ("DARNER_AMBIENT_SPECULAR", "1"), ("DARNER_AMBIENT_AIR", "1"), ("DARNER_PAINTED_EVERY", "4"), ("DARNER_TEXTURE_QUALITY", "") },
        };

        /// <summary>The Series S scene sizes and the DLSS mode of each (menu.rs S_MODES).</summary>
        static readonly (string Size, string Mode)[] SModes = { ("720", "quality"), ("626", "balanced"), ("540", "performance"), ("360", "ultraperformance") };

        static string Saved(Dictionary<string, string> f, string key) => f.TryGetValue(key, out string v) ? v : null;

        /// <summary>The F1 preset in the file: a valid DARNER_MENU_PRESET, else an older file's DARNER_MENU_ULTRA=1.</summary>
        public static string PresetOf(Dictionary<string, string> f)
        {
            string p = Saved(f, Preset);
            if (p != null && Row(Preset).Lists(p)) return p;
            return Saved(f, Ultra) == "1" ? "ultra" : "custom";
        }

        public static bool SeriesS(Dictionary<string, string> f) => PresetOf(f) == "ultra" || Saved(f, Console) == "series-s";

        /// <summary>What F1 shows for a row with the file <paramref name="f"/> (as apps/darner/src/play.rs turns the
        /// file into the menu's values at a start): the saved value, else Darner's own default.</summary>
        public static string Current(Setting r, Dictionary<string, string> f)
        {
            string saved = Saved(f, r.Key);
            bool ultra = PresetOf(f) == "ultra";
            switch (r.Key)
            {
                case Preset: return PresetOf(f);
                case XRes: return saved != null && r.Lists(saved) ? saved : "1440";
                case Dlss:
                case SRes:
                {
                    string dlss = Saved(f, Dlss);
                    if (dlss == null || !Row(Dlss).Lists(dlss)) dlss = "quality";
                    string sres = ultra ? "540" : Saved(f, SRes);
                    var size = SModes.FirstOrDefault(x => x.Size == sres);
                    if (size.Size == null) size = SModes.FirstOrDefault(x => x.Mode == dlss);
                    string s = size.Size ?? "720";
                    if (r.Key == SRes) return s;
                    if (ultra) dlss = "performance";
                    if (SeriesS(f) && dlss != "off") dlss = SModes.First(x => x.Size == s).Mode;
                    return dlss;
                }
                case SOut: return saved != null && r.Lists(saved) ? saved : "";
                case FrameGen:
                {
                    if (saved == null) return "0";
                    if (!int.TryParse(saved, out int n) || n < 1 || n > 6) return "0";
                    return n == 1 ? "2" : n.ToString();
                }
                case FgType: return saved != null && r.Lists(saved) ? saved : "auto";
                case Rt:
                    if (saved != null && r.Lists(saved)) return saved;
                    return Saved(f, "DARNER_HW_RT") == "1" ? "hardware" : Saved(f, "DARNER_BVH_BUILDER") == "1" ? "software" : "off";
                case Reflex: return saved == "on" || saved == "boost" ? saved : "";
                case "DARNER_VEHICLE_AUTO_CENTER": return saved == "1" ? "1" : "";
            }
            if (saved != null) return saved;
            if (r.Unset != null) return r.Unset;
            // no line: F1 shows the row as not set, which is a choice of its own where the row lists it
            return r.Lists("") ? "" : r.Values[0].Value;
        }

        /// <summary>The lines a change of <paramref name="r"/> to <paramref name="value"/> writes, as F1 makes them: a
        /// preset sets its rows; a row a preset sets makes the preset Custom; on Series S the scene size and DLSS's mode
        /// are one choice (menu.rs match_series_s). Also returns a note for the player, or null.</summary>
        public static List<KeyValuePair<string, string>> Change(Setting r, string value, Dictionary<string, string> f, out string note)
        {
            note = null;
            var set = new List<KeyValuePair<string, string>>();
            void Put(string k, string v) { set.RemoveAll(x => x.Key == k); set.Add(new KeyValuePair<string, string>(k, v)); }
            if (r.Key == Preset)
            {
                Put(Preset, value);
                if (Presets.TryGetValue(value, out var rows)) foreach (var (k, v) in rows) Put(k, v);
                if (Saved(f, Ultra) == "1" && value != "ultra") Put(Ultra, "0"); // an older file's ULTRA PERFORMANCE
                return set;
            }
            Put(r.Key, value);
            if (r.InPresets && PresetOf(f) != "custom")
            {
                Put(Preset, "custom");
                if (Saved(f, Ultra) == "1") Put(Ultra, "0");
            }
            // the console as it is once these lines are in (leaving ULTRA PERFORMANCE can leave Series S)
            var after = new Dictionary<string, string>(f, StringComparer.Ordinal);
            foreach (var kv in set) after[kv.Key] = kv.Value;
            bool s = SeriesS(after);
            if (s && r.Key == Dlss)
            {
                if (value == "dlaa") { Put(Dlss, "quality"); Put(SRes, "720"); note = "Series S has no DLAA: Quality is used."; }
                else Put(SRes, SModes.FirstOrDefault(x => x.Mode == value).Size ?? "720");
            }
            else if (s && r.Key == SRes)
            {
                bool off = Current(Row(Dlss), after) == "off";
                if (!(off && value == "720")) Put(Dlss, SModes.First(x => x.Size == value).Mode);
            }
            return set;
        }

        /// <summary>The lines the console switch writes: the console, a preset left (as F1 does), and on Series S no
        /// DLAA (menu.rs match_series_s).</summary>
        public static List<KeyValuePair<string, string>> ChangeConsole(bool seriesS, Dictionary<string, string> f)
        {
            var set = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(Console, seriesS ? "series-s" : "series-x") };
            if (SeriesS(f) != seriesS && PresetOf(f) != "custom")
            {
                set.Add(new KeyValuePair<string, string>(Preset, "custom"));
                if (Saved(f, Ultra) == "1") set.Add(new KeyValuePair<string, string>(Ultra, "0"));
            }
            if (seriesS && Saved(f, Dlss) == "dlaa")
            {
                set.Add(new KeyValuePair<string, string>(Dlss, "quality"));
                set.Add(new KeyValuePair<string, string>(SRes, "720"));
            }
            return set;
        }
    }
}
