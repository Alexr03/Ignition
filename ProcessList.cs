// Processes that started after a given time, through .NET's own Process class. Darner can run the game in a process
// of its own, and F1's SAVE AND RESTART leaves a PowerShell that starts darner.exe again, so Ignition looks for
// processes that came after the game. It used to read every process with its parent, first with a low-level snapshot
// (CreateToolhelp32Snapshot), then with WMI's Win32_Process: Microsoft Defender's machine-learning model took the exe
// for a trojan with either, and a build without them was clean (tested on VirusTotal).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Ignition
{
    static class ProcessList
    {
        /// <summary>The ids of the processes named <paramref name="exeName"/> ("powershell.exe", or every process when
        /// null) that started at or after <paramref name="since"/> (local time) and still run.</summary>
        public static List<int> StartedSince(DateTime since, string exeName = null)
        {
            var found = new List<int>();
            Process[] all;
            try { all = exeName == null ? Process.GetProcesses() : Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exeName)); }
            catch { return found; }
            foreach (var p in all)
                using (p)
                {
                    try { if (p.StartTime >= since) found.Add(p.Id); }
                    catch { } // another user's, or ended meanwhile
                }
            return found;
        }

        /// <summary>The full path of a process's exe, or null when Windows won't say.</summary>
        public static string ExePath(int pid)
        {
            try { using (var p = Process.GetProcessById(pid)) return p.MainModule?.FileName; }
            catch { return null; }
        }
    }
}
