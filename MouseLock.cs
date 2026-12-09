// The mouse lock: once the pointer is over the game's picture while the game's window is in front (a click into the
// game), it stays inside that picture, so it can't slip onto another screen or out of a window the game draws in.
// Another window in front (Alt+Tab, the Windows key), the game minimized or ended, or Ignition closing lets it go.
// launcher.ini's mouse_lock (on unless set to 0) and Settings turn it on or off.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Ignition
{
    static class MouseLock
    {
        /// <summary>Whether the lock is wanted; off lets the pointer go at the next tick.</summary>
        public static bool Enabled = true;

        static Timer timer;
        static Func<Process> gameOf;
        static bool clipped;

        /// <summary>Follows the game while it runs.</summary>
        public static void Start(Func<Process> game)
        {
            gameOf = game;
            if (timer != null) return; // already following it
            timer = new Timer { Interval = 100 };
            timer.Tick += (s, e) => Apply();
            timer.Start();
        }

        public static void Stop()
        {
            timer?.Dispose(); timer = null;
            gameOf = null;
            Release();
        }

        static void Apply()
        {
            IntPtr w = GetForegroundWindow();
            if (!Enabled || !QuitHotkey.GameInFront(gameOf) || IsIconic(w) || !GetClientRect(w, out RECT r) || r.Right <= 0 || r.Bottom <= 0)
            {
                Release();
                return;
            }
            var corner = new POINT();
            if (!ClientToScreen(w, ref corner)) { Release(); return; }
            var want = new RECT { Left = corner.X, Top = corner.Y, Right = corner.X + r.Right, Bottom = corner.Y + r.Bottom };
            if (!clipped)
            {
                // only once the pointer is over the picture: a click on the title bar leaves it free to move the window
                if (!GetCursorPos(out POINT p) || p.X < want.Left || p.X >= want.Right || p.Y < want.Top || p.Y >= want.Bottom) return;
            }
            // again when the window moved or changed size, or something else let the pointer go
            if (!clipped || !GetClipCursor(out RECT now) || now.Left != want.Left || now.Top != want.Top || now.Right != want.Right || now.Bottom != want.Bottom)
                clipped = ClipCursor(ref want);
        }

        static void Release()
        {
            if (!clipped) return;
            ClipCursor(IntPtr.Zero);
            clipped = false;
        }

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll")] static extern bool GetClipCursor(out RECT rect);
        [DllImport("user32.dll")] static extern bool ClipCursor(ref RECT rect);
        [DllImport("user32.dll")] static extern bool ClipCursor(IntPtr rect);
    }
}
