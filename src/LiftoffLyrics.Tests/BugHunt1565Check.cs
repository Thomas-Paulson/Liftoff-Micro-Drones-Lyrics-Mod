using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.5 bug-hunt checks for the companion app, user files, offsets and logs:
    /// status defaults, placement overlay persistence, atomic notice memory, key
    /// normalization, silent bad song lines, stale recording offsets on clear, log
    /// privacy and atomic uninstall restore.
    /// </summary>
    internal static class BugHunt1565Check
    {
        public static void Run()
        {
            Program.Section("1.156.5 bug hunt: status defaults, files, offsets, logs, uninstall restore");
            StatusDefaults();
            PlacementOverlaySaved();
            NoticeMemoryAtomic();
            UserFilesAndKeys();
            OnlineLookupKeepsUserFile();
            SettingsDefaultsReported();
            OffsetClampAndClear();
            LogsKeepLyricTextOut();
            UninstallRestoresAtomically();
        }

        private static void StatusDefaults()
        {
            var text = ControlProtocol.FormatStatus(new ControlStatus())
                .Replace("look_quality=Normal", "look_quality=Ultra")
                .Replace("plate=on", "plate=maybe")
                .Replace("shadow=on", "shadow=")
                .Replace("hud_docking=on", "hud_docking=bad")
                .Replace("occlusion_docking=on", "occlusion_docking=");
            ControlStatus parsed;
            string problem;
            var ok = ControlProtocol.TryParseStatus(text, out parsed, out problem) &&
                     parsed.LookQuality == ControlSettings.LookQualityDefault &&
                     parsed.Plate == ControlSettings.PlateDefault &&
                     parsed.Shadow == ControlSettings.ShadowDefault &&
                     parsed.HudDocking == ControlSettings.HudDockingDefault &&
                     parsed.OcclusionDocking == ControlSettings.OcclusionDockingDefault &&
                     parsed.Plate && parsed.Shadow && parsed.HudDocking && parsed.OcclusionDocking;
            var explicitOff = ControlProtocol.TryParseStatus(
                ControlProtocol.FormatStatus(new ControlStatus
                {
                    Plate = false, Shadow = false, HudDocking = false, OcclusionDocking = false,
                    LookQuality = "High"
                }), out parsed, out problem) &&
                !parsed.Plate && !parsed.Shadow && !parsed.HudDocking && !parsed.OcclusionDocking &&
                parsed.LookQuality == "High";
            Program.Check(ok && explicitOff,
                "a blank or bad status value falls back to the shipped default (on for plate, shadow, HUD and occlusion docking, Normal for look quality), while explicit off values still read as before");
        }

        private static void PlacementOverlaySaved()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var block = Between(runtime, "case ControlSettings.PlacementOverlayKey:",
                "case ControlSettings.GhostLineKey:");
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            Program.Check(block.Contains("_settings.PlacementDebugOnStart.Value = setting.BoolValue;") &&
                          settings.Contains("PlacementDebugOnStart = config.Bind") &&
                          runtime.Contains("_placementDebugOn = settings.PlacementDebugOnStart.Value;"),
                "the companion app's placement overlay switch is saved in config and read back at the next start");
        }

        private static void NoticeMemoryAtomic()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-bughunt-1565-notice-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var ok = false;
            try
            {
                var path = LegacyNoticeGate.StatePath(root);
                LegacyNoticeGate.Save(path, "first");
                var first = LegacyNoticeGate.ReadSaved(path);
                LegacyNoticeGate.Save(path, "second");
                var second = LegacyNoticeGate.ReadSaved(path);
                ok = first == "first" && second == "second" &&
                     !File.Exists(path + ".tmp");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var source = Norm(Read("src", "LiftoffLyrics.Core", "LegacyNoticeState.cs"));
            var save = Between(source, "public static void Save(string statePath, string signature)",
                "private static void AppendFile(");
            Program.Check(ok && save.Contains("FileResilience.WriteAtomic(statePath, signature ?? string.Empty, out error)") &&
                          !save.Contains("File.WriteAllText(statePath"),
                "the companion app's old-timing notice memory is saved through a temp file, so closing it mid-save never leaves a half-written state file");
        }

        private static void UserFilesAndKeys()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-bughunt-1565-files-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var ok = false;
            try
            {
                var longTitle = new string('x', 320);
                var songPath = Path.Combine(root, SongStore.FileName);
                var songsText =
                    "# Liftoff Lyrics - what you chose for each song.\r\n" +
                    SongStore.FormatMarker + "\r\n" +
                    "  Daft   Punk | Get   Lucky  \tstyle=Neon\r\n" +
                    "daft punk|get lucky\tstyle=Neon\tcolour=ff8a3d\r\n" +
                    "Beyonc\u00e9|Don't [Stop] The Music\tstyle=Block\tcolour=112233\r\n" +
                    "Long Artist|" + longTitle + "\ttap=-1.25\ttaps=2\tstyle=LED\r\n" +
                    "bad artist\tgarbage\r\n" +
                    "Daft Punk|Get Lucky\tstyle=LED\tcolour=aabbcc"; // no trailing newline
                File.WriteAllText(songPath, songsText, new UTF8Encoding(true));
                var notes = new List<string>();
                var songs = new SongStore(songPath, notes.Add);
                var daft = songs.Get("Daft Punk", "Get Lucky");
                var unicode = songs.Get("Beyonc\u00e9", "Don't [Stop] The Music");
                var longEntry = songs.Get("Long Artist", longTitle);
                var badReported = notes.Exists(n => n.Contains("bad data")) &&
                                  Directory.GetFiles(root, "Songs.txt.bad-*").Length > 0;

                var offsetPath = Path.Combine(root, NudgeFile.FileName);
                var offsetText =
                    "# Liftoff Lyrics - your timing shift per recording, in seconds.\r\n" +
                    NudgeFile.FormatMarker + "\r\n" +
                    "  Daft   Punk | Get   Lucky  \t0.25\r\n" +
                    "DAFT PUNK|GET LUCKY\t-1.75\r\n" +
                    "Beyonc\u00e9|Don't [Stop] The Music\t2.50\r\n" +
                    "Long Artist|" + longTitle + "\t3.25\r\n" +
                    "not a valid line\r\n" +
                    "Beyonc\u00e9|Don't [Stop] The Music|240\t4.25"; // no trailing newline
                File.WriteAllText(offsetPath, offsetText, new UTF8Encoding(true));
                var offsetNotes = new List<string>();
                var offsets = new NudgeFile(offsetPath, offsetNotes.Add);
                var offsetBadReported = offsetNotes.Exists(n => n.Contains("bad data")) &&
                                        Directory.GetFiles(root, "LyricOffsets.txt.bad-*").Length > 0;

                var sameOffset = Math.Abs(offsets.Get("Daft Punk", "Get Lucky") + 1.75) < 1e-9 &&
                                 Math.Abs(offsets.Get("Daft Punk", "Get Lucky", 240.0) + 1.75) < 1e-9 &&
                                 Math.Abs(offsets.Get("Beyonc\u00e9", "Don't [Stop] The Music") - 2.50) < 1e-9 &&
                                 Math.Abs(offsets.Get("Beyonc\u00e9", "Don't [Stop] The Music", 240.0) - 4.25) < 1e-9 &&
                                 Math.Abs(offsets.Get("Long Artist", longTitle) - 3.25) < 1e-9;
                ok = daft.Style == "LED" && daft.Colour == "aabbcc" &&
                     unicode.Style == "Block" && unicode.Colour == "112233" &&
                     Math.Abs(longEntry.TapShift + 1.25) < 1e-9 && longEntry.Taps == 2 &&
                     badReported && offsetBadReported && sameOffset;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(ok,
                "Songs.txt and LyricOffsets.txt with a BOM, CRLF, odd spacing, mixed case, duplicates, no final newline, unicode, an apostrophe or bracket and a very long title load the same keys; bad lines are skipped, reported and backed up");
        }

        private static void OnlineLookupKeepsUserFile()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-bughunt-1565-online-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var ok = false;
            try
            {
                var userPath = LyricCache.PathFor(root, "User Artist", "User Song");
                var userText = "[00:01.00]my own words stay here\n";
                File.WriteAllText(userPath, userText);
                var candidate = new LyricCandidate
                {
                    Id = "lrclib #1", Artist = "User Artist", Title = "User Song",
                    Duration = 180.0, Timed = true, Lines = 1, Source = "lrclib.net",
                    Text = "[00:01.00]downloaded words\n"
                };
                var wroteSet = LyricCache.WriteSet(root, "User Artist", "User Song", candidate, 180.0, true);
                var marked = LyricCache.MarkWordChecked(root, "User Artist", "User Song", userText, false);
                var preserved = !wroteSet && !marked && File.ReadAllText(userPath) == userText;

                var freshPath = LyricCache.PathFor(root, "Online Artist", "Online Song");
                var onlineOk = LyricCache.WriteSet(root, "Online Artist", "Online Song", candidate, 180.0, true) &&
                               File.Exists(freshPath) &&
                               LyricCache.WriteSet(root, "Online Artist", "Online Song", candidate, 181.0, true);
                ok = preserved && onlineOk;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(ok,
                "a downloaded lyric set and a word-timing mark never overwrite a hand-made lyric file with the same name, while an online cache file can still be replaced");
        }

        private static void SettingsDefaultsReported()
        {
            var check = Norm(Read("src", "LiftoffLyrics", "SettingsCheck.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var ok = check.Contains("not Small, Medium, Large or Off. Medium is used.") &&
                     check.Contains("settings.StartPreset.Value = Presets.Default.Name;") &&
                     check.Contains("' is not Normal or Tricks. Normal is used.") &&
                     check.Contains("' is not Neon, Channel, LED, Block, Metal or Off. LED is used.") &&
                     check.Contains("Last picked song: the value was bad and was cleared.") &&
                     !settings.Contains("StartStyle.Value = WorldStyles.Name(cleanStyle);") &&
                     !settings.Contains("TextMode.Value = cleanMode;") &&
                     !settings.Contains("RememberedSong.Value = cleanSong;");
            Program.Check(ok,
                "blank or bad Start preset, Text mode, Word style and song picker memory values are put back to their shipped defaults by SettingsCheck and reported, not silently cleaned in the Settings constructor");
        }

        private static void OffsetClampAndClear()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-bughunt-1565-offsets-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var ok = false;
            try
            {
                var path = Path.Combine(root, NudgeFile.FileName);
                var store = new NudgeFile(path);
                store.Set("Clamp Artist", "Huge Song", 9999.0);
                store.Set("Clamp Artist", "Low Song", -9999.0);
                store.Set("Clamp Artist", "Negative Song", -47.5);
                store.Set("Clear Artist", "Clear Song", 270.0, 0.75);
                store.Set("Clear Artist", "Clear Song", 240.0, -0.50);
                var reopened = new NudgeFile(path);
                var stable = Math.Abs(reopened.Get("Clamp Artist", "Huge Song") - NudgeFile.MaxOffsetSeconds) < 1e-9 &&
                             Math.Abs(reopened.Get("Clamp Artist", "Low Song") + NudgeFile.MaxOffsetSeconds) < 1e-9 &&
                             Math.Abs(reopened.Get("Clamp Artist", "Negative Song") + 47.5) < 1e-9 &&
                             Math.Abs(reopened.Get("Clear Artist", "Clear Song", 270.0) - 0.75) < 1e-9 &&
                             Math.Abs(reopened.Get("Clear Artist", "Clear Song", 240.0) + 0.50) < 1e-9;
                reopened.Clear("Clear Artist", "Clear Song");
                var after = new NudgeFile(path);
                var cleared = Math.Abs(after.Get("Clear Artist", "Clear Song")) < 1e-9 &&
                              !after.HasRecording("Clear Artist", "Clear Song", 270.0) &&
                              !after.HasRecording("Clear Artist", "Clear Song", 240.0) &&
                              !File.ReadAllText(path).Contains("clear artist|clear song");
                ok = stable && cleared;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(ok,
                "offsets stay the same across reloads, a huge or negative offset clamps to the documented limit, and clearing a song removes its song key and every recording key");
        }

        private static void LogsKeepLyricTextOut()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var cue = Between(runtime, "_log.Info(\"Cue: line \"", ");");
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var prediction = Norm(Read("src", "LiftoffLyrics", "PredictionRuntime.cs"));
            var noText = !cue.Contains("timed.Text") &&
                         cue.Contains("word(s)") &&
                         !prediction.Contains("\"Line seen: \" + Trim(text)") &&
                         !prediction.Contains("\"Line placed well: \" + Trim(text)") &&
                         prediction.Contains("\"Line seen: \" + (text ?? string.Empty).Length + \" chars\"") &&
                         !painter.Contains("NoteEvent(\"Tricks air word: \" + word)") &&
                         !painter.Contains("NoteEvent(\"Word refused: \" + word") &&
                         !painter.Contains("NoteEvent(\"Word replaced: \" + (best.Text") &&
                         !painter.Contains("LogWord((hit.Fallback ? \"Fallback word: \" : \"Placed word: \") + word +") &&
                         !painter.Contains("LogWord(\"Split word: \" + word +") &&
                         !painter.Contains("LogAccept(\"Diag: fallback try \" + tryIndex + \" word=\" + word +") &&
                         !painter.Contains("NoteEvent(\"Long line break: line \" + (lineIndex + 1) + \" at '\" + plan.BreakWord") &&
                         !painter.Contains("NoteEvent(\"Long line second part: '\" + token.Text") &&
                         !painter.Contains("NoteEvent(\"Long line second part: '\" + (tokens[start].Text") &&
                         !painter.Contains("NoteEvent(\"Word faded: \" + (patch.Text ?? string.Empty) +") &&
                         !painter.Contains("NoteEvent(\"Word faded: \" + (trim.Text ?? string.Empty) +") &&
                         !painter.Contains("NoteEvent(\"Chorus phrase in front: \" + text)") &&
                         painter.Contains("NoteEvent(\"Word faded: \" + (patch.Text ?? string.Empty).Length");
            Program.Check(noText,
                "cue, prediction, placed word, refused word, faded word, split word and long-line logs carry indexes, counts and lengths instead of lyric line or word text");

            var root = Path.Combine(Path.GetTempPath(), "ll-bughunt-1565-logs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var safe = false;
            try
            {
                var blocker = Path.Combine(root, "blocked-plugin-folder");
                File.WriteAllText(blocker, "not a folder");
                var blockedWriter = new BugReportWriter(blocker);
                string blockedPath = string.Empty;
                string blockedError = string.Empty;
                var blockedOk = false;
                try
                {
                    blockedOk = !blockedWriter.Write(new BugReportFacts(), "Song", DateTime.Now,
                                    out blockedPath, out blockedError) &&
                                !string.IsNullOrEmpty(blockedError);
                }
                catch
                {
                    blockedOk = false;
                }

                var pluginFolder = Path.Combine(root, "plugin");
                var logsFolder = Path.Combine(pluginFolder, "logs");
                Directory.CreateDirectory(logsFolder);
                var oldReport = Path.Combine(logsFolder, "report-old.txt");
                File.WriteAllText(oldReport, "old");
                File.SetAttributes(oldReport, FileAttributes.ReadOnly);
                var writer = new BugReportWriter(pluginFolder);
                string path = string.Empty;
                string error = string.Empty;
                var wrote = false;
                try
                {
                    wrote = writer.Write(new BugReportFacts(), "Song", DateTime.Now, out path, out error);
                }
                catch
                {
                    wrote = false;
                }

                safe = blockedOk && wrote && !string.IsNullOrEmpty(path) && File.Exists(path);
            }
            finally
            {
                try
                {
                    var oldReport = Path.Combine(root, "plugin", "logs", "report-old.txt");
                    if (File.Exists(oldReport))
                    {
                        File.SetAttributes(oldReport, FileAttributes.Normal);
                    }
                }
                catch
                {
                }

                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(safe,
                "a blocked report folder or a read-only old report never throws and the new report is still written");
        }

        private static void UninstallRestoresAtomically()
        {
            var uninstall = Norm(Read("Uninstall.ps1"));
            var block = Between(uninstall, "function Restore-FileAtomic", "try {\n    foreach ($backup in $validBackups)");
            var install = Norm(Read("Install.ps1"));
            Program.Check(block.Contains("[System.IO.File]::Copy($Source, $temp, $true)") &&
                          block.Contains("[System.IO.File]::Replace($temp, $Destination, $null)") &&
                          block.Contains("[System.IO.File]::Move($temp, $Destination)") &&
                          block.Contains("[System.IO.FileAttributes]::Normal") &&
                          !block.Contains("[System.IO.File]::Copy($temp, $Destination") &&
                          uninstall.Contains("Restore-FileAtomic $entry.Backup $dest") &&
                          !uninstall.Contains("Copy-Item -LiteralPath $entry.Backup -Destination $dest -Force") &&
                          install.Contains("[System.IO.File]::Replace($temp, $dest, $null)") &&
                          !install.Contains("[System.IO.File]::Copy($temp, $dest, $true)"),
                "Uninstall restores and install replaces each backed-up file through a temp file and an atomic replace, never a direct copy, and clears read-only before writing");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            var b = text.IndexOf(end, a + start.Length, StringComparison.Ordinal);
            return b < 0 ? text.Substring(a) : text.Substring(a, b - a);
        }
    }
}
