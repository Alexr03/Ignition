// Window frame details done through Windows itself.
using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Ignition
{
    static class Native
    {
        /// <summary>Rounded corners, as Windows 11 draws them on its own windows (with the shadow following them).
        /// Windows 10 has no such option and keeps square corners.</summary>
        public static void RoundCorners(IntPtr hwnd)
        {
            int round = 2; // DWMWCP_ROUND
            try { DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int)); } catch { } // DWMWA_WINDOW_CORNER_PREFERENCE
        }

        /// <summary>The icon on the window's class too, not only on the window: some parts of Windows (Task Manager's
        /// list among them) look there.</summary>
        public static void ClassIcon(IntPtr hwnd, Icon big, Icon small)
        {
            try
            {
                if (big != null) SetClassLongPtr(hwnd, -14, big.Handle);     // GCLP_HICON
                if (small != null) SetClassLongPtr(hwnd, -34, small.Handle); // GCLP_HICONSM
            }
            catch { }
        }

        // ---- the taskbar's idea of the app: its ID, name and icon, given outright. Without them the taskbar
        // goes by the exe's path, and keeps what it once read for that path (an old name, a broken icon) until
        // Explorer restarts.
        public const string AppId = "CNF.Ignition.Launcher";

        /// <summary>The process's app ID (before any window): the taskbar groups its windows under it.</summary>
        public static void SetProcessAppId()
        {
            try { SetCurrentProcessExplicitAppUserModelID(AppId); } catch { }
        }

        /// <summary>The app ID, name, icon and the command to start it again, on a window (what the taskbar shows
        /// for it, in its right-click menu and when pinned).</summary>
        public static void SetTaskbarIdentity(IntPtr hwnd, string name, string iconPath, string exePath, string appId = AppId, string args = null)
        {
            try
            {
                var iid = typeof(IPropertyStore).GUID;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out IPropertyStore store) != 0 || store == null) return;
                try
                {
                    Set(store, 5, appId);                              // PKEY_AppUserModel_ID
                    Set(store, 2, "\"" + exePath + "\"" + (args != null ? " " + args : "")); // RelaunchCommand
                    Set(store, 4, name);                               // RelaunchDisplayNameResource
                    if (iconPath != null) Set(store, 3, iconPath);     // RelaunchIconResource
                    store.Commit();
                }
                finally { Marshal.ReleaseComObject(store); }
            }
            catch { }
        }

        static readonly Guid AppUserModelProps = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

        static void Set(IPropertyStore store, int pid, string value)
        {
            var key = new PROPERTYKEY { fmtid = AppUserModelProps, pid = pid };
            var v = new PROPVARIANT { vt = 31, p = Marshal.StringToCoTaskMemUni(value) }; // VT_LPWSTR
            try { store.SetValue(ref key, ref v); }
            finally { Marshal.FreeCoTaskMem(v.p); }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct PROPERTYKEY { public Guid fmtid; public int pid; }

        [StructLayout(LayoutKind.Explicit)]
        struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr p;
            [FieldOffset(8)] public long pad1;
            [FieldOffset(16)] public long pad2;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint i, out PROPERTYKEY key);
            void GetValue(ref PROPERTYKEY key, out PROPVARIANT v);
            void SetValue(ref PROPERTYKEY key, ref PROPVARIANT v);
            void Commit();
        }

        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        // a drive, asked whether it is a spinning disk (Tools.OnHardDisk)
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle device, uint code, byte[] inBuf, int inSize, byte[] outBuf, int outSize, out int returned, IntPtr overlapped);

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll", EntryPoint = "SetClassLongPtrW")] static extern IntPtr SetClassLongPtr(IntPtr hwnd, int index, IntPtr value);
    }
}
