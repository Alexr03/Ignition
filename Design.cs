// The launcher's look, in two choices made apart in Settings > Launcher:
//   Design  how the window is arranged, its fonts, the shape of its corners and whether labels are in capitals
//           (launcher.ini's "design": classic, showcase, dashboard or library)
//   Colors  its palette (launcher.ini's "colors": ignition, neon, terminal, daylight, amber, ember or paper)
// Any design goes with any colors. Theme reads the two put together (Current) when the launcher starts, so a change
// shows after a restart. What is drawn over the background picture keeps its own colors, so it reads on any picture.
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace Ignition
{
    sealed class Design
    {
        public string Code, Name;

        // the window, the sidebar and the cards and popups
        public Color Window, Sidebar, SidebarIdle, SidebarLine, Surface, SurfaceLine, Heading, Text, Body, Muted, Label;
        // inputs and plain (unchosen) buttons
        public Color Control, ControlHover, ControlLine, ControlLineFocus, ControlText, Disabled;
        // the chosen pill, the main button of a popup and a ticked box
        public Color Primary, PrimaryHover, OnPrimary;
        public Color Accent, AccentHover, OnAccent;
        public Color LogBack, LogText, Menu, MenuHover, MenuLine;
        // the Play button
        public Color PlayTop, PlayBottom, PlayBottomHover, PlayText, PlayBorder;
        public int PlayRim; // how strong the thin white line inside it is (0 to 255)
        /// <summary>How round corners are: 1 is the launcher's own, 0 is square, more is rounder.</summary>
        public float Round = 1f;
        /// <summary>Its font: null for Helvetica Now (or Arial), else "segoe", "bahnschrift" or "consolas".</summary>
        public string Font;
        /// <summary>Light surfaces: scroll bars and the title bar are drawn light.</summary>
        public bool Light;
        /// <summary>How the window is put together: "classic" (the sidebar, the picture beside it, the tabs top right and
        /// the Play page's layouts), or a whole arrangement of its own: "showcase" (a top bar, the picture full width, a play
        /// card bottom right and a footer), "dashboard" (the picture in a framed card, a status column, a row of
        /// shortcuts) or "library" (an icon rail, a heading, the picture as a banner and shortcut posters).</summary>
        public string Shell = "classic";
        /// <summary>Its face for big headings: null for its font's heaviest weight, or "impact" (tall and condensed).</summary>
        public string Display;
        /// <summary>Labels, buttons and section names in capitals (the classic design); else as written, in sentence case.</summary>
        public bool Caps;
        /// <summary>A design's colors when launcher.ini names none (from before the two were chosen apart).</summary>
        public string DefaultColors;
        /// <summary>The code of the colors in use (on Current).</summary>
        public string ColorsCode;

        static Design current;

        /// <summary>The design and colors chosen in launcher.ini, put together; read once when the launcher starts.</summary>
        public static Design Current
        {
            get
            {
                if (current != null) return current;
                string design = "", colors = null;
                try
                {
                    string root = Package.FindRoot();
                    if (root != null)
                    {
                        var ini = Package.ReadIni(Path.Combine(root, "launcher.ini"));
                        ini.TryGetValue("design", out design);
                        if (ini.TryGetValue("colors", out string c)) colors = c;
                    }
                }
                catch { }
                design = (design ?? "").Trim().ToLowerInvariant();
                var style = Styles.Find(d => d.Code == design);
                var palette = Palettes.Find(d => d.Code == (colors ?? "").Trim().ToLowerInvariant());
                if (style == null)
                {
                    // an older launcher.ini: "design" named the colors
                    style = Styles[0];
                    palette = palette ?? Palettes.Find(d => d.Code == design);
                }
                palette = palette ?? Palettes.Find(d => d.Code == style.DefaultColors) ?? Palettes[0];
                current = (Design)palette.MemberwiseClone();
                current.Code = style.Code; current.Name = style.Name; current.Shell = style.Shell; current.Font = style.Font;
                current.Display = style.Display; current.Round = style.Round; current.Caps = style.Caps;
                current.ColorsCode = palette.Code;
                return current;
            }
        }

        /// <summary>The designs: the window's arrangement, fonts, corners and letter case.</summary>
        public static readonly List<Design> Styles = new List<Design>
        {
            // the launcher's own: the sidebar, the picture, tabs top right; Helvetica Now; capitals
            new Design { Code = "classic", Name = "Classic", Shell = "classic", Caps = true, DefaultColors = "ignition" },
            // a front page: a top bar, the picture full width, a play card; Segoe UI, rounder
            new Design { Code = "showcase", Name = "Showcase", Shell = "showcase", Font = "segoe", Round = 1.6f, DefaultColors = "amber" },
            // a store dashboard: the picture framed beside a status column; Bahnschrift, Impact headings
            new Design { Code = "dashboard", Name = "Dashboard", Shell = "dashboard", Font = "bahnschrift", Display = "impact", Round = 1.4f, DefaultColors = "ember" },
            // a library: an icon rail, a banner, posters; Segoe UI, Impact headings, round
            new Design { Code = "library", Name = "Library", Shell = "library", Font = "segoe", Display = "impact", Round = 1.8f, DefaultColors = "paper" },
        };

        static Color C(int r, int g, int b) => Color.FromArgb(r, g, b);

        /// <summary>The colors.</summary>
        public static readonly List<Design> Palettes = new List<Design>
        {
            // the launcher's own: black, white pills, amber accent
            new Design
            {
                Code = "ignition", Name = "Ignition",
                Window = Color.Black, Sidebar = Color.Black, SidebarIdle = C(172, 172, 172), SidebarLine = C(48, 48, 48),
                Surface = C(22, 23, 27), SurfaceLine = C(58, 59, 64), Heading = Color.White, Text = Color.White, Body = C(168, 170, 176),
                Muted = C(135, 135, 135), Label = C(138, 140, 146),
                Control = C(17, 18, 21), ControlHover = C(32, 33, 38), ControlLine = C(62, 63, 68), ControlLineFocus = C(120, 120, 126),
                ControlText = C(228, 228, 232), Disabled = C(110, 110, 114),
                Primary = Color.White, PrimaryHover = C(226, 226, 226), OnPrimary = Color.Black,
                Accent = C(245, 166, 35), AccentHover = C(255, 189, 80), OnAccent = Color.Black,
                LogBack = C(12, 13, 16), LogText = C(200, 200, 204), Menu = C(17, 17, 17), MenuHover = C(42, 42, 42), MenuLine = C(40, 40, 40),
                PlayTop = C(252, 252, 252), PlayBottom = C(204, 204, 204), PlayBottomHover = C(224, 224, 224), PlayText = C(26, 26, 26),
                PlayBorder = C(96, 96, 96), PlayRim = 230,
            },
            // night-time neon: deep violet, hot pink buttons, cyan accent
            new Design
            {
                Code = "neon", Name = "Neon",
                Window = C(9, 5, 18), Sidebar = C(13, 7, 26), SidebarIdle = C(176, 160, 205), SidebarLine = C(52, 32, 84),
                Surface = C(21, 12, 38), SurfaceLine = C(72, 40, 112), Heading = Color.White, Text = Color.White, Body = C(192, 178, 218),
                Muted = C(142, 122, 172), Label = C(196, 120, 235),
                Control = C(31, 18, 54), ControlHover = C(50, 29, 84), ControlLine = C(92, 52, 142), ControlLineFocus = C(255, 64, 170),
                ControlText = C(236, 228, 248), Disabled = C(110, 96, 134),
                Primary = C(255, 46, 151), PrimaryHover = C(255, 98, 182), OnPrimary = Color.White,
                Accent = C(0, 229, 255), AccentHover = C(120, 242, 255), OnAccent = C(9, 5, 18),
                LogBack = C(12, 6, 24), LogText = C(214, 198, 240), Menu = C(21, 12, 38), MenuHover = C(52, 30, 88), MenuLine = C(72, 40, 112),
                PlayTop = C(255, 78, 176), PlayBottom = C(196, 20, 124), PlayBottomHover = C(222, 40, 146), PlayText = Color.White,
                PlayBorder = C(120, 10, 82), PlayRim = 110,
            },
            // an old green-screen terminal: black and phosphor green, amber accent
            new Design
            {
                Code = "terminal", Name = "Terminal",
                Window = Color.Black, Sidebar = C(3, 8, 5), SidebarIdle = C(80, 190, 120), SidebarLine = C(24, 70, 40),
                Surface = C(5, 11, 7), SurfaceLine = C(28, 92, 52), Heading = C(150, 255, 185), Text = C(150, 255, 185), Body = C(88, 200, 128),
                Muted = C(58, 140, 88), Label = C(64, 176, 104),
                Control = C(7, 18, 11), ControlHover = C(14, 38, 22), ControlLine = C(36, 116, 66), ControlLineFocus = C(120, 255, 160),
                ControlText = C(150, 255, 185), Disabled = C(40, 92, 60),
                Primary = C(57, 255, 136), PrimaryHover = C(150, 255, 190), OnPrimary = Color.Black,
                Accent = C(255, 182, 0), AccentHover = C(255, 210, 90), OnAccent = Color.Black,
                LogBack = Color.Black, LogText = C(110, 255, 160), Menu = C(5, 11, 7), MenuHover = C(16, 44, 26), MenuLine = C(28, 92, 52),
                PlayTop = C(57, 255, 136), PlayBottom = C(22, 184, 84), PlayBottomHover = C(40, 214, 104), PlayText = Color.Black,
                PlayBorder = C(10, 92, 42), PlayRim = 0,
            },
            // daylight: light grey and white, black buttons, orange accent
            new Design
            {
                Code = "daylight", Name = "Daylight", Light = true,
                Window = C(236, 237, 240), Sidebar = C(246, 246, 248), SidebarIdle = C(96, 100, 112), SidebarLine = C(218, 220, 226),
                Surface = C(252, 252, 253), SurfaceLine = C(218, 220, 226), Heading = C(18, 20, 26), Text = C(18, 20, 26), Body = C(84, 88, 100),
                Muted = C(128, 132, 144), Label = C(104, 108, 122),
                Control = C(241, 242, 245), ControlHover = C(229, 231, 236), ControlLine = C(204, 207, 214), ControlLineFocus = C(110, 114, 126),
                ControlText = C(30, 32, 40), Disabled = C(160, 163, 172),
                Primary = C(20, 22, 28), PrimaryHover = C(60, 64, 76), OnPrimary = Color.White,
                Accent = C(232, 96, 20), AccentHover = C(246, 130, 60), OnAccent = Color.White,
                LogBack = C(246, 247, 249), LogText = C(40, 44, 54), Menu = C(252, 252, 253), MenuHover = C(234, 236, 241), MenuLine = C(220, 222, 228),
                PlayTop = C(34, 36, 44), PlayBottom = C(10, 11, 14), PlayBottomHover = C(46, 49, 60), PlayText = Color.White,
                PlayBorder = Color.Black, PlayRim = 50,
            },
            // amber: charcoal, a warm yellow button and accent (Showcase's own)
            new Design
            {
                Code = "amber", Name = "Amber",
                Window = C(12, 12, 14), Sidebar = C(12, 12, 14), SidebarIdle = C(140, 140, 145), SidebarLine = C(40, 40, 44),
                Surface = C(22, 22, 25), SurfaceLine = C(46, 46, 51), Heading = Color.White, Text = C(236, 236, 238), Body = C(196, 196, 202),
                Muted = C(140, 140, 146), Label = C(166, 166, 172),
                Control = C(32, 32, 36), ControlHover = C(43, 43, 48), ControlLine = C(62, 62, 68), ControlLineFocus = C(255, 186, 32),
                ControlText = Color.White, Disabled = C(92, 92, 98),
                Primary = C(255, 186, 32), PrimaryHover = C(255, 202, 84), OnPrimary = C(24, 16, 0),
                Accent = C(255, 186, 32), AccentHover = C(255, 205, 96), OnAccent = C(24, 16, 0),
                LogBack = C(10, 10, 12), LogText = C(206, 206, 210), Menu = C(24, 24, 27), MenuHover = C(42, 42, 47), MenuLine = C(52, 52, 57),
                PlayTop = C(255, 198, 52), PlayBottom = C(246, 166, 10), PlayBottomHover = C(255, 182, 32), PlayText = C(26, 17, 0),
                PlayBorder = C(196, 124, 0), PlayRim = 0,
            },
            // ember: near-black, orange buttons and accent (Dashboard's own)
            new Design
            {
                Code = "ember", Name = "Ember",
                Window = C(13, 13, 13), Sidebar = C(13, 13, 13), SidebarIdle = C(130, 130, 130), SidebarLine = C(38, 38, 38),
                Surface = C(24, 24, 24), SurfaceLine = C(40, 40, 40), Heading = Color.White, Text = C(236, 236, 236), Body = C(196, 196, 196),
                Muted = C(130, 130, 130), Label = C(150, 150, 150),
                Control = C(34, 34, 34), ControlHover = C(45, 45, 45), ControlLine = C(62, 62, 62), ControlLineFocus = C(255, 136, 0),
                ControlText = Color.White, Disabled = C(86, 86, 86),
                Primary = C(255, 136, 0), PrimaryHover = C(255, 162, 52), OnPrimary = C(17, 17, 17),
                Accent = C(255, 136, 0), AccentHover = C(255, 166, 64), OnAccent = C(17, 17, 17),
                LogBack = C(10, 10, 10), LogText = C(206, 206, 206), Menu = C(26, 26, 26), MenuHover = C(44, 44, 44), MenuLine = C(52, 52, 52),
                PlayTop = C(255, 152, 24), PlayBottom = C(240, 118, 0), PlayBottomHover = C(255, 138, 10), PlayText = C(17, 17, 17),
                PlayBorder = C(176, 88, 0), PlayRim = 0,
            },
            // paper: warm off-white, black buttons, orange accent (Library's own)
            new Design
            {
                Code = "paper", Name = "Paper", Light = true,
                Window = C(244, 240, 232), Sidebar = C(17, 17, 17), SidebarIdle = C(150, 150, 150), SidebarLine = C(40, 40, 40),
                Surface = Color.White, SurfaceLine = C(226, 220, 210), Heading = C(17, 17, 17), Text = C(28, 28, 28), Body = C(70, 68, 64),
                Muted = C(124, 118, 110), Label = C(104, 98, 90),
                Control = C(244, 240, 233), ControlHover = C(235, 230, 221), ControlLine = C(214, 207, 196), ControlLineFocus = C(17, 17, 17),
                ControlText = C(17, 17, 17), Disabled = C(172, 166, 158),
                Primary = C(17, 17, 17), PrimaryHover = C(56, 56, 56), OnPrimary = Color.White,
                Accent = C(255, 150, 0), AccentHover = C(255, 174, 54), OnAccent = C(17, 17, 17),
                LogBack = C(250, 248, 244), LogText = C(40, 40, 40), Menu = Color.White, MenuHover = C(243, 239, 231), MenuLine = C(226, 220, 210),
                PlayTop = C(255, 168, 28), PlayBottom = C(250, 140, 0), PlayBottomHover = C(255, 158, 16), PlayText = C(17, 17, 17),
                PlayBorder = C(206, 112, 0), PlayRim = 0,
            },
        };
    }
}
