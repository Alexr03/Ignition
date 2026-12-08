// The game's window as Windows shows it. The game names its window after its codename, "Americas", and larp's and
// Darner's exes carry no icon, so the taskbar and Alt+Tab showed "Americas" with a blank icon. While the game runs,
// this gives the window the game's name (keeping what follows the codename: larp adds its frame rate to the title
// it first read, and keeps doing so) and the game's symbol logo as its icon. larp.exe itself carries the game's name and
// icon (ExeIdentity.cs), which the taskbar and Task Manager read; Darner's exe doesn't, so its window is also given a
// taskbar identity of its own. larp also writes its frame rate after the title each second; unless Settings > Launcher
// keeps it, that part goes again as soon as it's there (KeepTitleClean).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Ignition
{
    static class GameWindow
    {
        public const string Codename = "Americas";
        public const string Name = "Grand Theft Auto VI";
        const string AppId = "CNF.Ignition.GrandTheftAutoVI";

        /// <summary>Watches the windows of <paramref name="game"/> and of the processes it starts, on a thread of its own,
        /// until it ends. <paramref name="log"/> is called once, off the UI thread, when a window was renamed.</summary>
        public static void Watch(Process game, string logoPng, string launcherExe, bool taskbarIdentity, Action<string> log)
        {
            int root;
            try { root = game.Id; } catch { return; }
            var t = new Thread(() => Run(game, root, logoPng, launcherExe, taskbarIdentity, log)) { IsBackground = true, Name = "game window", Priority = ThreadPriority.BelowNormal };
            t.Start();
        }

        static void Run(Process game, int root, string logoPng, string launcherExe, bool taskbarIdentity, Action<string> log)
        {
            Icon big = null, small = null;
            string ico = null;
            var dressed = new HashSet<IntPtr>();
            var watch = Stopwatch.StartNew();
            try
            {
                ico = Tools.GameIcon(logoPng);
                // .NET Framework skips the .ico's PNG-held 256: 48 is the largest it takes
                if (ico != null) { big = new Icon(ico, 48, 48); small = new Icon(ico, 16, 16); }
            }
            catch { }
            bool said = false;
            try
            {
                while (!Ended(game))
                {
                    var pids = Family(root);
                    foreach (var hwnd in Windows(pids))
                    {
                        string title = Text(hwnd);
                        // only the game's own window: titled with its codename (larp's console and Darner's shader
                        // window are left as they are)
                        if (!title.StartsWith(Codename, StringComparison.Ordinal)) continue;
                        string named = Name + title.Substring(Codename.Length);
                        SendMessageTimeout(hwnd, WM_SETTEXT, IntPtr.Zero, named, SMTO_ABORTIFHUNG, 250, out _);
                        // a mod (or the game) giving the window an icon of its own later: the logo goes back on
                        if (!dressed.Add(hwnd))
                        {
                            if (big != null && SendMessageTimeout(hwnd, WM_GETICON, (IntPtr)1, IntPtr.Zero, SMTO_ABORTIFHUNG, 250, out IntPtr now) != IntPtr.Zero && now != big.Handle)
                            {
                                SendMessageTimeout(hwnd, WM_SETICON, (IntPtr)1, big.Handle, SMTO_ABORTIFHUNG, 250, out _);
                                if (small != null) SendMessageTimeout(hwnd, WM_SETICON, IntPtr.Zero, small.Handle, SMTO_ABORTIFHUNG, 250, out _);
                            }
                        }
                        else
                        {
                            if (big != null) SendMessageTimeout(hwnd, WM_SETICON, (IntPtr)1, big.Handle, SMTO_ABORTIFHUNG, 250, out _);
                            if (small != null) SendMessageTimeout(hwnd, WM_SETICON, IntPtr.Zero, small.Handle, SMTO_ABORTIFHUNG, 250, out _);
                            if (taskbarIdentity)
                            {
                                // no relaunch icon: the taskbar then shows the window's own (an .ico path there came out blank)
                                Native.SetTaskbarIdentity(hwnd, Name, null, launcherExe, AppId, Tools.PlayArg);
                                // the taskbar reads a window's identity as the window is shown: one shown already is shown
                                // again (once, as it first appears). A window in front stays in front (SW_SHOW activates
                                // it; SW_SHOWNA would leave it behind, without the keyboard and mouse)
                                if (IsWindowVisible(hwnd))
                                {
                                    bool front = GetForegroundWindow() == hwnd;
                                    ShowWindowAsync(hwnd, 0); // SW_HIDE
                                    ShowWindowAsync(hwnd, front ? 5 : 8); // SW_SHOW, SW_SHOWNA
                                }
                            }
                            if (!said) { said = true; log?.Invoke("game window: \"" + title + "\" shown as " + Name + (ico != null ? ", with its logo" : "")); }
                        }
                    }
                    // quickly at first, so the name is in before larp first reads the title for its frame rate
                    Thread.Sleep(watch.Elapsed.TotalSeconds < 90 ? 100 : 1000);
                }
            }
            catch (Exception ex) { log?.Invoke("game window: " + ex.Message); }
            finally
            {
                Thread.Sleep(2000); // the window is gone with the process; the icons can go now
                big?.Dispose(); small?.Dispose();
            }
        }

        /// <summary>Settings > Launcher: whether the frame rate larp adds to the game window's title stays there.</summary>
        public static volatile bool ShowTitleStats;

        static IntPtr titleHook;
        static WinEventProc titleProc; // kept, or the collector frees the callback Windows still calls
        static Process titleGame;
        static HashSet<int> titleFamily = new HashSet<int>();
        static DateTime familyRead;
        static readonly Regex Stats = new Regex(@"\s\|\s.*\b(fps|ms/frame)\b", RegexOptions.IgnoreCase);

        /// <summary>While <paramref name="game"/> runs: the frame rate larp writes after the title each second
        /// (" | larp-dilih 60 fps 16.7 ms/frame …") goes again as soon as it's there, unless <see cref="ShowTitleStats"/>.
        /// Called on the UI thread, whose message loop the hook needs.</summary>
        public static void KeepTitleClean(Process game)
        {
            StopTitleHook();
            titleGame = game;
            try { titleFamily = Family(game.Id); familyRead = DateTime.UtcNow; } catch { return; }
            titleProc = OnTitleChanged;
            titleHook = SetWinEventHook(EVENT_OBJECT_NAMECHANGE, EVENT_OBJECT_NAMECHANGE, IntPtr.Zero, titleProc, 0, 0,
                                        WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        }

        static void StopTitleHook()
        {
            if (titleHook != IntPtr.Zero) { UnhookWinEvent(titleHook); titleHook = IntPtr.Zero; }
            titleGame = null;
        }

        static void OnTitleChanged(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != 0 || hwnd == IntPtr.Zero) return; // OBJID_WINDOW: the window's own title
            var game = titleGame;
            if (game == null || Ended(game)) { StopTitleHook(); return; }
            if (ShowTitleStats) return;
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (!titleFamily.Contains((int)pid))
            {
                // Darner can start the game in a process of its own: the family is read again, at most each second
                if ((DateTime.UtcNow - familyRead).TotalSeconds < 1) return;
                try { titleFamily = Family(game.Id); familyRead = DateTime.UtcNow; } catch { return; }
                if (!titleFamily.Contains((int)pid)) return;
            }
            string title = Text(hwnd);
            if (!title.StartsWith(Name, StringComparison.Ordinal) && !title.StartsWith(Codename, StringComparison.Ordinal)) return;
            var m = Stats.Match(title);
            if (!m.Success) return;
            string clean = title.Substring(0, m.Index).TrimEnd();
            // setting a title waits for the game's window thread: never on the UI thread
            ThreadPool.QueueUserWorkItem(_ => SendMessageTimeout(hwnd, WM_SETTEXT, IntPtr.Zero, clean, SMTO_ABORTIFHUNG, 250, out IntPtr _));
        }

        const uint EVENT_OBJECT_NAMECHANGE = 0x800C, WINEVENT_OUTOFCONTEXT = 0x0000, WINEVENT_SKIPOWNPROCESS = 0x0002;
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")]
        static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

        static bool Ended(Process p)
        {
            try { return p.HasExited; } catch { return true; }
        }

        /// <summary>The process and every process under it (Darner can run the game in one of its own).</summary>
        internal static HashSet<int> Family(int root)
        {
            var set = new HashSet<int> { root };
            var parents = new List<(int Pid, int Parent)>();
            IntPtr snap = CreateToolhelp32Snapshot(2, 0); // TH32CS_SNAPPROCESS
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return set;
            try
            {
                var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
                for (bool ok = Process32First(snap, ref e); ok; ok = Process32Next(snap, ref e))
                    parents.Add(((int)e.th32ProcessID, (int)e.th32ParentProcessID));
            }
            finally { CloseHandle(snap); }
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (var (pid, parent) in parents)
                    if (set.Contains(parent) && pid != parent && set.Add(pid)) grew = true;
            }
            return set;
        }

        static List<IntPtr> Windows(HashSet<int> pids)
        {
            var found = new List<IntPtr>();
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out uint pid);
                if (pids.Contains((int)pid) && GetWindow(h, 4) == IntPtr.Zero) found.Add(h); // GW_OWNER: top-level only
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>The window's text, read without a message (InternalGetWindowText): a busy title thread can't hold
        /// us up.</summary>
        static string Text(IntPtr hwnd)
        {
            var sb = new StringBuilder(512);
            int n = InternalGetWindowText(hwnd, sb, sb.Capacity);
            return n > 0 ? sb.ToString(0, n) : "";
        }

        const int WM_SETTEXT = 0x000C, WM_SETICON = 0x0080, WM_GETICON = 0x007F;
        const uint SMTO_ABORTIFHUNG = 0x0002;

        delegate bool EnumProc(IntPtr hwnd, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int InternalGetWindowText(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr hwnd, int msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")]
        static extern IntPtr SendMessageTimeout(IntPtr hwnd, int msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32First(IntPtr snap, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32Next(IntPtr snap, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    }
}
