// Settings for this PC's hardware: which graphics card the game runs on, what larp can use on it, and which sound
// output the game plays on. Both are Windows' own per-app settings (Hardware.cs), so they also show in Windows'
// Graphics settings and volume mixer.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Ignition
{
    partial class MainForm
    {
        /// <summary>The card larp runs on: it asks Windows for the high performance one, so the biggest card that isn't
        /// built into the processor.</summary>
        static Hardware.Card LarpCard()
        {
            var cards = Hardware.Cards();
            return cards.FirstOrDefault(c => !c.Integrated) ?? cards.FirstOrDefault();
        }

        /// <summary>The exe Windows' graphics and sound settings are kept under: the layer's own.</summary>
        string GameExe => darner ? pkg.DarnerExe : pkg.LarpExe;

        /// <summary>The graphics card section: the cards and drivers, which one the game runs on, and (larp) which
        /// upscalers and frame generators it can use on it.</summary>
        void AddPcSection(Action<Control> add)
        {
            add(SectionLabel(L.T("GRAPHICS CARD")));
            var gpus = Tools.Gpus();
            add(Note(gpus.Count == 0 ? L.T("No graphics card found.") : string.Join("\n", gpus.Select(g => g.Describe))));
            string driverWarn = Tools.DriverWarning(Tools.MainGpu(gpus));
            if (driverWarn != null) { var w = Note(driverWarn); w.ForeColor = Theme.Accent; add(w); }

            var cards = Hardware.Cards();
            if (cards.Count > 1)
            {
                // Windows names its two choices by kind; with one built-in card and one other, say which is which
                var builtIn = cards.Where(c => c.Integrated).ToList();
                var other = cards.Where(c => !c.Integrated).ToList();
                bool named = builtIn.Count == 1 && other.Count == 1;
                string[] names =
                {
                    L.T("Let Windows decide"),
                    L.T("Power saving") + (named ? ": " + builtIn[0].Shown : ""),
                    L.T("High performance") + (named ? ": " + other[0].Shown : ""),
                };
                var gpu = new Picker(names);
                string exe = GameExe;
                gpu.Index = Math.Max(0, Math.Min(2, Hardware.GpuPreference(exe)));
                gpu.Changed += (s, e) =>
                {
                    try { Hardware.SetGpuPreference(exe, gpu.Index); }
                    catch (Exception ex) { SetStatus(L.T("Windows' graphics setting: ") + ex.Message, Theme.Bad); return; }
                    Log("graphics preference for " + exe + ": " + new[] { "let Windows decide", "power saving", "high performance" }[gpu.Index]);
                    SetStatus(game != null ? L.T("Saved. The game uses it the next time it starts.") : L.T("Saved."), Theme.Good);
                    NoteGameRestart();
                };
                add(OptionRow(L.T("Game runs on"), gpu));
                add(Note(L.T("Windows' own graphics setting for the game (Settings > System > Display > Graphics).")
                         + (darner ? "" : " " + L.T("larp asks Windows for the high performance card itself, so it may use that one whatever you pick here."))));
            }
            else if (cards.Count == 1) add(Note(L.T("This PC has one graphics card, so the game runs on it.")));

            if (darner) return;
            var card = LarpCard();
            var features = Hardware.LarpFeatures(card, pkg.Bin);
            add(SectionLabel(L.T("WHAT LARP CAN USE HERE")));
            add(Note(string.Join("\n", features.Select(f => L.T(f.Name) + ": " + L.T(f.Answer)))
                     + (card == null ? "" : "\n" + L.F("Judged for {0}.", card.Shown))));
        }

        /// <summary>The sound section: the output the game plays on, as Windows' volume mixer sets it.</summary>
        void AddSoundSection(Action<Control> add)
        {
            add(SectionLabel(L.T("SOUND")));
            List<Hardware.Output> outputs;
            try { outputs = Hardware.Outputs(); }
            catch (Exception ex) { Log("sound outputs: " + ex.Message); outputs = new List<Hardware.Output>(); }
            var ini = Package.ReadIni(pkg.LauncherIni);
            string saved = ini.TryGetValue("game_audio", out string a) ? a : "";
            string savedName = ini.TryGetValue("game_audio_name", out string sn) ? sn : "";
            var ids = new List<string> { "" };
            var names = new List<string> { L.T("Windows default") };
            foreach (var o in outputs) { ids.Add(o.Id); names.Add(o.Name); }
            if (saved.Length > 0 && !ids.Contains(saved))
            {
                ids.Add(saved);
                names.Add(L.F("{0} (not connected)", savedName.Length > 0 ? savedName : L.T("Saved output")));
            }
            var pick = new Picker(names.ToArray()) { Index = Math.Max(0, ids.IndexOf(saved)) };
            pick.Changed += (s, e) =>
            {
                string id = ids[pick.Index];
                var values = new Dictionary<string, string>
                {
                    ["game_audio"] = id,
                    ["game_audio_name"] = id.Length > 0 ? names[pick.Index] : "",
                };
                // going back to the default has to be told to Windows once for each layer's exe
                if (id.Length == 0) values["game_audio_reset"] = "larp,darner";
                try { Package.WriteIni(pkg.LauncherIni, values); }
                catch (Exception ex) { Log("launcher.ini: " + ex.Message); return; }
                SetStatus(L.T("Saved."), Theme.Good);
                if (game != null) ApplyGameAudio(game);
            };
            add(OptionRow(L.T("Sound output"), pick));
            add(Note(L.T("The output GTA VI plays sound on, as the Windows volume mixer sets it. Ignition sets it every time the game starts, as soon as the game plays a sound.")));
        }

        /// <summary>Puts the game's sound on the output picked in Settings: Windows takes it once the game has opened
        /// its sound, so this tries each second for two minutes.</summary>
        void ApplyGameAudio(Process p)
        {
            Dictionary<string, string> ini;
            try { ini = Package.ReadIni(pkg.LauncherIni); } catch { return; }
            if (!ini.TryGetValue("game_audio", out string id)) return; // never picked here: Windows' own choice stands
            string layer = darner ? "darner" : "larp";
            var pending = (ini.TryGetValue("game_audio_reset", out string r) ? r : "").Split(',').Where(x => x.Length > 0).ToList();
            if (id.Length == 0 && !pending.Contains(layer)) return;
            string want = id.Length == 0 ? null : id;
            string shown = want == null ? "Windows' default" : (ini.TryGetValue("game_audio_name", out string n) && n.Length > 0 ? n : id);
            int root;
            try { root = p.Id; } catch { return; }
            void log(string line) { try { BeginInvoke((Action)(() => Log(line))); } catch { } }
            new Thread(() =>
            {
                string last = "the game made no sound";
                var until = DateTime.UtcNow.AddSeconds(120);
                while (DateTime.UtcNow < until)
                {
                    bool gone;
                    try { gone = p.HasExited; } catch { gone = true; }
                    if (gone) return;
                    foreach (int pid in GameWindow.Family(root))
                    {
                        string err;
                        try { err = Hardware.SetAppOutput(pid, want); }
                        catch (Exception ex) { err = ex.Message; }
                        if (err != null) { last = err; continue; }
                        log("sound output: " + shown);
                        if (want == null)
                            try
                            {
                                pending.Remove(layer);
                                Package.WriteIni(pkg.LauncherIni, new Dictionary<string, string> { ["game_audio_reset"] = string.Join(",", pending) });
                            }
                            catch { }
                        return;
                    }
                    Thread.Sleep(1000);
                }
                log("sound output not set: " + last);
            }) { IsBackground = true, Name = "game sound output" }.Start();
        }
    }
}
