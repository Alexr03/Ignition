// The quit hotkey: while the game runs, a key combination (Alt+F4 unless changed in Settings) pressed in the game's
// window closes it the gentle way, as Stop does, so larp writes the pipelines it compiled before it ends. Only watched
// while the game runs, and only taken from the game's own window: the same keys elsewhere do what they always do.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Ignition
{
    static class QuitHotkey
    {
        public const string Default = "Alt+F4";

        /// <summary>launcher.ini's "Alt+F4" as keys: a key with Control, Alt and Shift. Keys.None for "off" or nonsense.</summary>
        public static Keys Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Trim().Equals("off", StringComparison.OrdinalIgnoreCase)) return Keys.None;
            Keys mods = Keys.None, key = Keys.None;
            foreach (string part in text.Split('+').Select(p => p.Trim()))
            {
                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase)) mods |= Keys.Control;
                else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase)) mods |= Keys.Alt;
                else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase)) mods |= Keys.Shift;
                else if (part.Length == 1 && char.IsDigit(part[0])) key = Keys.D0 + (part[0] - '0'); // "5" is the 5 key
                else if (!char.IsDigit(part[0]) && Enum.TryParse(part, true, out Keys k) && (k & Keys.Modifiers) == 0 && !IsModifierKey(k)
                         && k != Keys.LButton && k != Keys.RButton && k != Keys.MButton && k != Keys.XButton1 && k != Keys.XButton2) key = k;
                else return Keys.None;
            }
            return key == Keys.None ? Keys.None : key | mods;
        }

        /// <summary>Keys as launcher.ini keeps them and Settings shows them: "Alt+F4", "Ctrl+Shift+Q", or "off".</summary>
        public static string Format(Keys keys)
        {
            Keys key = keys & Keys.KeyCode;
            if (key == Keys.None) return "off";
            string s = "";
            if ((keys & Keys.Control) != 0) s += "Ctrl+";
            if ((keys & Keys.Alt) != 0) s += "Alt+";
            if ((keys & Keys.Shift) != 0) s += "Shift+";
            string name = key >= Keys.D0 && key <= Keys.D9 ? ((int)key - (int)Keys.D0).ToString() : key.ToString();
            return s + name;
        }

        public static bool IsModifierKey(Keys k) =>
            k == Keys.ControlKey || k == Keys.LControlKey || k == Keys.RControlKey || k == Keys.Menu || k == Keys.LMenu || k == Keys.RMenu
            || k == Keys.ShiftKey || k == Keys.LShiftKey || k == Keys.RShiftKey || k == Keys.LWin || k == Keys.RWin;

        // ---- the watch: a low-level keyboard hook on the launcher's own thread, set only while the game runs

        static IntPtr hook;
        static HookProc proc; // kept referenced: the hook calls it for as long as it is set
        static (Keys Keys, Action Pressed)[] bindings = new (Keys, Action)[0];
        static Func<Process> gameOf;
        static Control invoker;

        /// <summary>Watches for each binding's keys while the game runs; its action runs on the UI thread when they are
        /// pressed in the game's window (and the game doesn't see them). The quit keys and the hide-cursor keys.</summary>
        public static void Start((Keys Keys, Action Pressed)[] binds, Func<Process> game, Control ui)
        {
            Stop();
            binds = binds.Where(b => (b.Keys & Keys.KeyCode) != Keys.None && b.Pressed != null).ToArray();
            if (binds.Length == 0) return;
            bindings = binds; gameOf = game; invoker = ui;
            proc = Hook;
            using (var me = Process.GetCurrentProcess())
            using (var module = me.MainModule)
                hook = SetWindowsHookEx(13, proc, GetModuleHandle(module.ModuleName), 0); // WH_KEYBOARD_LL
        }

        public static void Stop()
        {
            if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
            bindings = new (Keys, Action)[0]; gameOf = null; invoker = null;
        }

        static IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                int msg = (int)wParam;
                if (code >= 0 && (msg == 0x100 || msg == 0x104)) // WM_KEYDOWN, WM_SYSKEYDOWN
                {
                    var key = (Keys)Marshal.ReadInt32(lParam);
                    foreach (var b in bindings)
                        if (key == (b.Keys & Keys.KeyCode) && Modifiers() == (b.Keys & Keys.Modifiers) && GameInFront(gameOf))
                        {
                            var ui = invoker;
                            if (ui != null && ui.IsHandleCreated) ui.BeginInvoke(b.Pressed);
                            return (IntPtr)1; // taken: the game doesn't get it
                        }
                }
            }
            catch { }
            return CallNextHookEx(hook, code, wParam, lParam);
        }

        static Keys Modifiers()
        {
            Keys m = Keys.None;
            if (GetAsyncKeyState(0x11) < 0) m |= Keys.Control; // VK_CONTROL
            if (GetAsyncKeyState(0x12) < 0) m |= Keys.Alt;     // VK_MENU
            if (GetAsyncKeyState(0x10) < 0) m |= Keys.Shift;   // VK_SHIFT
            return m;
        }

        /// <summary>Whether the game's window is the one in front.</summary>
        public static bool GameInFront(Func<Process> gameOf)
        {
            var game = gameOf?.Invoke();
            if (game == null) return false;
            GetWindowThreadProcessId(GetForegroundWindow(), out int pid);
            try { return pid != 0 && pid == game.Id; } catch { return false; }
        }

        delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc fn, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    }

    /// <summary>The hide-cursor hotkey: pressed in the game, the mouse pointer is hidden while the game's window is in
    /// front, and pressed again it shows. Windows' own pointers are swapped for a blank one (the game is another process,
    /// so its pointer can't be hidden any other way) and put back the moment another window comes to the front, the game
    /// ends, Ignition closes, or Ignition starts after a crash left them blank.</summary>
    static class HiddenCursor
    {
        public const string Default = "Ctrl+H";
        static readonly uint[] Kinds = { 32512, 32513, 32514, 32515, 32516, 32640, 32641, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650, 32651 };
        static bool wanted, blank;
        static Timer timer;
        static Func<Process> gameOf;

        /// <summary>Marks that Windows' pointers are blank, so a crash can be undone at the next start.</summary>
        static string Marker => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ignition", "cursor-hidden");

        /// <summary>Follows the game while it runs: the pointer stays as it is until the keys are pressed.</summary>
        public static void Start(Func<Process> game)
        {
            gameOf = game;
            if (timer != null) return; // already following it (new keys set while the game runs)
            timer = new Timer { Interval = 200 };
            timer.Tick += (s, e) => Apply();
            timer.Start();
        }

        public static void Stop()
        {
            timer?.Dispose(); timer = null;
            wanted = false; gameOf = null;
            Show();
        }

        public static void Toggle() { wanted = !wanted; Apply(); }

        static void Apply()
        {
            if (wanted && QuitHotkey.GameInFront(gameOf)) Hide(); else Show();
        }

        static void Hide()
        {
            if (blank) return;
            try { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Marker)); System.IO.File.WriteAllText(Marker, ""); } catch { }
            var and = Enumerable.Repeat((byte)0xFF, 32 * 4).ToArray(); var xor = new byte[32 * 4];
            foreach (uint kind in Kinds)
            {
                IntPtr c = CreateCursor(IntPtr.Zero, 0, 0, 32, 32, and, xor); // SetSystemCursor takes it over
                if (c != IntPtr.Zero && !SetSystemCursor(c, kind)) DestroyCursor(c);
            }
            blank = true;
        }

        /// <summary>Puts Windows' own pointers back, if Ignition blanked them (now, or before a crash).</summary>
        public static void Show()
        {
            if (!blank && !System.IO.File.Exists(Marker)) return;
            SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); // SPI_SETCURSORS: the pointers of the user's scheme again
            blank = false;
            try { System.IO.File.Delete(Marker); } catch { }
        }

        [DllImport("user32.dll")] static extern IntPtr CreateCursor(IntPtr inst, int x, int y, int w, int h, byte[] and, byte[] xor);
        [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);
        [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr cursor, uint id);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, IntPtr pv, uint winIni);
    }

    /// <summary>A pill showing a key combination; clicked, it takes the next one pressed (Esc keeps the old one,
    /// Backspace or Delete turns it off). Alt+F4 pressed here is taken too, rather than closing Ignition.</summary>
    sealed class HotkeyButton : PillButton
    {
        Keys keys;
        bool listening;
        public event EventHandler Changed;
        public Func<string, Size> Fit; // sizes the pill to a text, as the page's other pills

        public HotkeyButton(Keys keys) : base(QuitHotkey.Format(keys), false, 9.75f) { this.keys = keys; ShowKeys(); }

        public Keys Keys { get => keys; set { keys = value; listening = false; ShowKeys(); } }

        void ShowKeys()
        {
            Text = Theme.Case(listening ? L.T("Press the keys…") : keys == Keys.None ? L.T("Off") : QuitHotkey.Format(keys));
            if (Fit != null) Size = Fit(Text);
            Invalidate();
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); listening = true; ShowKeys(); }
        protected override void OnLostFocus(EventArgs e) { if (listening) { listening = false; ShowKeys(); } base.OnLostFocus(e); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!listening) return base.ProcessCmdKey(ref msg, keyData);
            Keys key = keyData & Keys.KeyCode;
            if (QuitHotkey.IsModifierKey(key)) return true; // wait for the key itself
            listening = false;
            if (key == Keys.Escape) { ShowKeys(); return true; }
            keys = key == Keys.Back || key == Keys.Delete ? Keys.None : keyData;
            ShowKeys();
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }
    }
}
