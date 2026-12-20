using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.42 presets and per-song look pass. One offline check for each rule:
    /// the whole look survives a restart, Numpad Divide cycles every preset in a fixed
    /// order, a preset change keeps live words and timing controls, a new song uses the
    /// start preset, Songs.txt is ordered and skips broken lines, removed songs stay
    /// marked unused, presets are saved/reset/shown, and status/report name the preset
    /// and the saved look state.
    /// </summary>
    internal static class PresetLookPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.42 presets and per-song look pass: saved look, cycle, no clear, unused, status/report");
            CheckWholeLookRoundTrip();
            CheckPresetCycleAndMoment();
            CheckPresetChangeKeepsWordsAndControls();
            CheckStartPresetAndFirstSave();
            CheckSongsFileOrderDuplicatesBroken();
            CheckRenamedSongMarkedUnused();
            CheckPresetSavedResetShown();
            CheckStatusAndReport();
        }

        private static void CheckWholeLookRoundTrip()
        {
            var root = Temp("ll-preset-look-1-");
            var ok = false;
            try
            {
                var path = Path.Combine(root, SongStore.FileName);
                var store = new SongStore(path);
                store.SetTap("Look Band", "Look Song", 0.25, 2);
                store.SetLook("Look Band", "Look Song", "Neon", "ff8a3d",
                    "ff0000,00ff00,0000ff", false, true, 3.6, true);
                var saved = store.LastSaveOk;
                var reload = new SongStore(path);
                var entry = reload.Get("Look Band", "Look Song");
                ok = saved && reload.Count == 1 && entry.HasLook && entry.HasSavedLook &&
                     entry.Style == "Neon" && entry.Colour == "ff8a3d" &&
                     entry.Palette == "ff0000,00ff00,0000ff" &&
                     entry.HasEmphasis && !entry.Emphasis &&
                     entry.HasRecent && entry.Recent &&
                     entry.HasFitBox && Math.Abs(entry.FitBox - 3.6f) < 0.001f &&
                     entry.LocalFile && Math.Abs(entry.TapShift - 0.25) < 1e-9 && entry.Taps == 2;
            }
            finally
            {
                Cleanup(root);
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var save = Between(runtime, "private bool SaveSongLook()", "private bool HasSong()");
            var apply = Between(runtime, "private void ApplySongLook()", "private void ApplyLook(WorldStyle style");
            var okSource = save.Contains("_settings.ActivePaletteText") &&
                           save.Contains("ActiveEmphasis") && save.Contains("ActiveRecent") &&
                           save.Contains("ActiveMaxBlockWidth") &&
                           save.Contains("_songs.SetLook(") &&
                           apply.Contains("ApplySongLookOverrides(entry.Palette, entry.HasEmphasis, entry.Emphasis") &&
                           apply.Contains("entry.HasRecent, entry.Recent, entry.HasFitBox, entry.FitBox") &&
                           settings.Contains("public void ApplySongLookOverrides(") &&
                           settings.Contains("public Color[] ActivePaletteColors") &&
                           settings.Contains("public bool ActiveEmphasis") &&
                           settings.Contains("public bool ActiveRecent") &&
                           settings.Contains("public float ActiveMaxBlockWidth");
            Program.Check(ok && okSource,
                "1.156.42: style, accent colour, palette, recent-word colour, emphasis and fit box are saved for each song and reload exactly");
        }

        private static void CheckPresetCycleAndMoment()
        {
            var names = new List<string>();
            for (var i = 0; i < Presets.All.Count; i++)
            {
                names.Add(Presets.All[i].Name);
            }

            var orderOk = names.Count == 3 && names[0] == "Small" && names[1] == "Medium" && names[2] == "Large";
            var walk = PresetKind.Small;
            var seen = new HashSet<PresetKind>();
            for (var i = 0; i < names.Count; i++)
            {
                seen.Add(walk);
                walk = Presets.Next(walk);
                orderOk = orderOk && walk == (PresetKind)((i + 1) % names.Count);
            }

            orderOk = orderOk && walk == PresetKind.Small && seen.Count == names.Count;

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var key = Between(runtime, "if (Input.GetKeyDown(_settings.KeyPreset.Value))",
                "if (Input.GetKeyDown(_settings.KeyStyle.Value) ||");
            var after = Between(runtime, "private void AfterPresetChange(double now)",
                "public void TogglePanel()");
            var controller = Norm(Read("src", "LiftoffLyrics", "PresetController.cs"));
            var ok = key.Contains("_presets.Next();") && key.Contains("AfterPresetChange(now);") &&
                     after.Contains("_hintText = _presets.Label;") &&
                     after.Contains("_hintUntil = now + 1.4;") &&
                     after.Contains("SaveConfig();") &&
                     controller.Contains("Apply(Presets.Next(Current.Kind), true);") &&
                     runtime.Contains("status.Preset = PresetName;");
            Program.Check(orderOk && ok,
                "1.156.42: Numpad Divide cycles Small, Medium, Large once in a fixed order, wraps cleanly and shows the preset name on screen and in status");
        }

        private static void CheckPresetChangeKeepsWordsAndControls()
        {
            var controller = Norm(Read("src", "LiftoffLyrics", "PresetController.cs"));
            var apply = Between(controller, "public void Apply(PresetKind kind, bool announce)", "Current = preset;");
            var midair = Norm(Read("src", "LiftoffLyrics", "MidairView.cs"));
            var layout = Between(midair, "public void RefreshLayout()", "private void ReadLayout()");
            var ok = !apply.Contains("_painter.Clear()") &&
                     !apply.Contains("_midair.Rebuild()") &&
                     !apply.Contains("_midair.Clear()") &&
                     apply.Contains("_painter.RefreshTextLook();") &&
                     apply.Contains("_midair.RefreshLayout();") &&
                     layout.Length > 0 && !layout.Contains("Clear();") &&
                     apply.Contains("_rig.RebuildScale();") &&
                     !apply.Contains("Nudge") && !apply.Contains("Offset") &&
                     !apply.Contains("CueWords") && !apply.Contains("CueChars") &&
                     !apply.Contains("Dwell") && !apply.Contains("RememberTiming") &&
                     !apply.Contains("FadeSeconds") && !apply.Contains("TapShift") &&
                     controller.Contains("_settings.SetFitBoxOverride((float)preset.MaxBlockWidth);");
            Program.Check(ok,
                "1.156.42: a preset change updates the live look at once, keeps the words already on screen and never touches timing, offset or cue controls");
        }

        private static void CheckStartPresetAndFirstSave()
        {
            var root = Temp("ll-preset-look-4-");
            var freshOk = false;
            var savedOk = false;
            try
            {
                var path = Path.Combine(root, SongStore.FileName);
                var store = new SongStore(path);
                var fresh = new SongStore(path).Get("New Band", "New Song");
                freshOk = !fresh.HasLook && !fresh.HasSavedLook;
                store.SetLook("New Band", "New Song", "LED", "79c0ff",
                    PaletteCheck.DefaultPalette, true, false, 2.8, false);
                var reload = new SongStore(path);
                var entry = reload.Get("New Band", "New Song");
                savedOk = reload.Count == 1 && entry.HasSavedLook && entry.HasFitBox &&
                          Math.Abs(entry.FitBox - 2.8f) < 0.001f;
            }
            finally
            {
                Cleanup(root);
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var apply = Between(runtime, "private void ApplySongLook()", "private void ApplyLook(WorldStyle style");
            var style = Between(runtime, "private void NextStyle(double now)", "private bool CanShow");
            var colour = Between(runtime, "private void NextColour(double now)", "private void ApplySongLook()");
            var after = Between(runtime, "private void AfterPresetChange(double now)", "public void TogglePanel()");
            var emphasis = Between(runtime, "public void WindowEmphasisChanged()", "public bool WindowSongLookSaved");
            var control = Between(runtime, "case ControlSettings.EmphasisColourKey:", "case ControlSettings.RememberTimingKey:");
            var ok = freshOk && savedOk &&
                     apply.Contains("_settings.ClearSongLookOverrides();") &&
                     apply.Contains("if (!entry.HasLook || entry.Unused)") &&
                     apply.Contains("ApplyLook(_normalStyle, null);") &&
                     style.Contains("SaveSongLook();") && colour.Contains("SaveSongLook();") &&
                     after.Contains("SaveSongLook();") &&
                     emphasis.Contains("SaveSongLook();") &&
                     control.Contains("SaveSongLook();") &&
                     runtime.Contains("status.HasSavedLook = CurrentSongHasSavedLook();");
            Program.Check(ok,
                "1.156.42: a song with no saved look uses the start preset, and the first look change gives that song its own entry");
        }

        private static void CheckSongsFileOrderDuplicatesBroken()
        {
            var root = Temp("ll-preset-look-5-");
            var ok = false;
            var duplicateOk = false;
            try
            {
                var path = Path.Combine(root, SongStore.FileName);
                File.WriteAllText(path,
                    "# comment\n" + SongStore.FormatMarker + "\n" +
                    "Band B|Song B\ttap=0.20\ttaps=2\tstyle=LED\tpalette=ff0000,00ff00\temphasis=off\trecent=on\tfitbox=3.1\n" +
                    "Band A|Song A\tstyle=Neon\tcolour=ff8a3d\n" +
                    "band a|song a\tstyle=Block\n" +
                    "Broken line without tab\n" +
                    "Band C|Song C\tfitbox=999\n");
                var notes = new List<string>();
                var store = new SongStore(path, notes.Add);
                var lines = DataLines(File.ReadAllText(path));
                var keys = new List<string>();
                for (var i = 0; i < lines.Length; i++)
                {
                    keys.Add(lines[i].Split('\t')[0]);
                }

                var sorted = true;
                for (var i = 1; i < keys.Count; i++)
                {
                    sorted = sorted && StringComparer.Ordinal.Compare(keys[i - 1], keys[i]) < 0;
                }

                ok = store.Count == 2 && lines.Length == 2 && sorted &&
                     notes.Exists(n => n.Contains("bad data")) &&
                     store.Get("Band A", "Song A").Style == "Block" &&
                     store.Get("Band A", "Song A").Colour == "ff8a3d" &&
                     store.Get("Band B", "Song B").HasFitBox &&
                     !store.Get("Band C", "Song C").HasLook;

                var dupPath = Path.Combine(root, "duplicates.txt");
                File.WriteAllText(dupPath,
                    SongStore.FormatMarker + "\n" +
                    "zeta|song\tstyle=Neon\n" +
                    "alpha|song\tstyle=LED\n" +
                    "zeta|song\tcolour=ff8a3d\n");
                var dup = new SongStore(dupPath);
                var dupLines = DataLines(File.ReadAllText(dupPath));
                duplicateOk = dup.Count == 2 && dupLines.Length == 2 &&
                              dupLines[0].StartsWith("alpha|song", StringComparison.Ordinal) &&
                              dupLines[1].StartsWith("zeta|song", StringComparison.Ordinal) &&
                              dup.Get("Zeta", "Song").Style == "Neon" &&
                              dup.Get("Zeta", "Song").Colour == "ff8a3d";
            }
            finally
            {
                Cleanup(root);
            }

            Program.Check(ok && duplicateOk,
                "1.156.42: Songs.txt stays readable and ordered with one line per song, duplicates merge, and a broken line is skipped with a log note without losing the good lines");
        }

        private static void CheckRenamedSongMarkedUnused()
        {
            var root = Temp("ll-preset-look-6-");
            var ok = false;
            try
            {
                var path = Path.Combine(root, SongStore.FileName);
                var store = new SongStore(path);
                store.SetLook("Band", "Old Song", "Neon", "ff8a3d",
                    "ff0000,00ff00", true, true, 3.6, true);
                var live = new HashSet<string>(StringComparer.Ordinal)
                {
                    TitleClean.Key("Band", "New Song")
                };
                var marked = store.MarkUnusedForMissing(live);
                var reload = new SongStore(path);
                var oldEntry = reload.Get("Band", "Old Song");
                var newEntry = reload.Get("Band", "New Song");
                ok = marked == 1 && reload.Count == 1 && oldEntry.Unused && oldEntry.HasLook &&
                     !oldEntry.HasSavedLook && !newEntry.HasLook && !newEntry.HasSavedLook &&
                     File.ReadAllText(path).Contains("unused=on");
            }
            finally
            {
                Cleanup(root);
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var step = Between(runtime, "private void StepSongPicker()", "private static double SongFrameSeconds()");
            var prune = Between(runtime, "private void PruneUnusedSongLooks(List<SongInfo> songs)",
                "private void OpenSongPicker()");
            var apply = Between(runtime, "private void ApplySongLook()", "private void ApplyLook(WorldStyle style");
            var okSource = step.Contains("PruneUnusedSongLooks(songs);") &&
                           prune.Contains("_songs.MarkUnusedForMissing(live);") &&
                           apply.Contains("!entry.HasLook || entry.Unused");
            Program.Check(ok && okSource,
                "1.156.42: a renamed or removed song file keeps its Songs.txt entry marked unused, and the entry never applies to a different song");
        }

        private static void CheckPresetSavedResetShown()
        {
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var resetSettings = Between(settings, "public void ResetToDefaults()", "public void ApplyQuality()");
            var controller = Norm(Read("src", "LiftoffLyrics", "PresetController.cs"));
            var apply = Between(controller, "public void Apply(PresetKind kind, bool announce)", "Current = preset;");
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var reset = Between(runtime, "public void ResetAllSettings()",
                "// Per-song timing controls in the mouse control window.");
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var status = new ControlStatus
            {
                Preset = "Large 0.60 m",
                Palette = "ff0000,00ff00",
                FitBox = 3.6,
                HasSavedLook = true,
                EmphasisColour = false,
                MostRecentColour = true
            };
            var text = ControlProtocol.FormatStatus(status);
            ControlStatus read;
            string problem;
            var parsed = ControlProtocol.TryParseStatus(text, out read, out problem);
            var ok = settings.Contains("StartPreset = config.Bind") &&
                     resetSettings.Contains("ClearSongLookOverrides();") &&
                     resetSettings.Contains("PaletteColors = ParsePalette(Palette.Value);") &&
                     apply.Contains("_settings.StartPreset.Value = preset.Name;") &&
                     apply.Contains("_settings.WordHeight.Value = (float)preset.WordHeight;") &&
                     apply.Contains("_settings.MaxBlockWidth.Value = (float)preset.MaxBlockWidth;") &&
                     apply.Contains("_settings.MidairWordHeight.Value = (float)preset.GateWordHeight;") &&
                     reset.Contains("_presets.Apply(resetPreset, false);") &&
                     mouse.Contains("\"Word size: \" + _host.PresetName") &&
                     mouse.Contains("_host.CyclePreset();") &&
                     mouse.Contains("\"Recent word colour: \"") &&
                     mouse.Contains("\"Fit box: \"") &&
                     mouse.Contains("_runtime.WindowPalette") &&
                     form.Contains("Current preset:") && form.Contains("status.FitBox") &&
                     form.Contains("status.Palette") && form.Contains("status.HasSavedLook") &&
                     form.Contains("SendPreset(\"Small\")") && form.Contains("SendPreset(\"Medium\")") &&
                     form.Contains("SendPreset(\"Large\")") &&
                     parsed && read.Preset == "Large 0.60 m" &&
                     read.Palette == "ff0000,00ff00" &&
                     Math.Abs(read.FitBox - 3.6) < 0.001 &&
                     read.HasSavedLook && !read.EmphasisColour && read.MostRecentColour &&
                     text.Contains("preset=Large 0.60 m") && text.Contains("fit_box=3.60") &&
                     text.Contains("saved_look=on") && text.Contains("palette=ff0000,00ff00");
            Program.Check(ok,
                "1.156.42: presets are saved, reloaded, reset by the defaults reset, and F2 and the app show the current preset values");
        }

        private static void CheckStatusAndReport()
        {
            var status = new ControlStatus
            {
                Preset = "Medium 0.35 m",
                FitBox = 2.2,
                Palette = "ff8a3d,7ee787",
                HasSavedLook = true
            };
            var text = ControlProtocol.FormatStatus(status);
            ControlStatus read;
            string problem;
            var parsed = ControlProtocol.TryParseStatus(text, out read, out problem);
            var noLook = ControlProtocol.FormatStatus(new ControlStatus { Preset = "Small 0.20 m" });
            var lines = new List<string>(noLook.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries));
            lines.RemoveAll(line => line.StartsWith("saved_look=", StringComparison.Ordinal));
            ControlStatus oldRead;
            var oldOk = ControlProtocol.TryParseStatus(string.Join("\n", lines.ToArray()),
                out oldRead, out problem) && !oldRead.HasSavedLook &&
                ControlProtocol.TryParseStatus(noLook, out oldRead, out problem) &&
                !oldRead.HasSavedLook && noLook.Contains("saved_look=off");
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var report = Between(runtime, "report.Pass(\"Preset\"", "report.Pass(\"Style\"");
            var ok = parsed && read.HasSavedLook &&
                     Math.Abs(read.FitBox - 2.2) < 0.001 && read.Preset == "Medium 0.35 m" &&
                     text.Contains("preset=Medium 0.35 m") &&
                     text.Contains("fit_box=2.20") && text.Contains("saved_look=on") &&
                     oldOk &&
                     runtime.Contains("status.Preset = PresetName;") &&
                     runtime.Contains("status.HasSavedLook = CurrentSongHasSavedLook();") &&
                     runtime.Contains("status.Palette = _settings.ActivePaletteText;") &&
                     runtime.Contains("status.FitBox = _settings.ActiveMaxBlockWidth;") &&
                     report.Contains("report.Pass(\"Song look\"") &&
                     report.Contains("saved for this song") &&
                     report.Contains("no saved look; using the start preset");
            Program.Check(ok,
                "1.156.42: the status and the report show the current preset and whether this song has a saved look");
        }

        private static string[] DataLines(string text)
        {
            var raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var list = new List<string>();
            for (var i = 0; i < raw.Length; i++)
            {
                var line = raw[i].Trim();
                if (line.Length > 0 && line[0] != '#')
                {
                    list.Add(line);
                }
            }

            return list.ToArray();
        }

        private static string Temp(string prefix)
        {
            var root = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }

        private static void Cleanup(string root)
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch
            {
            }
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
