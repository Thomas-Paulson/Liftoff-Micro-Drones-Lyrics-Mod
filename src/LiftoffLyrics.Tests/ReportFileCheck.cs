using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    internal static class ReportFileCheck
    {
        public static void Run()
        {
            Program.Section("fault report and safe settings");
            var root = Path.Combine("testout", "report-check");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            FullReport(root);
            EventRing();
            TrimOld(root);
            SizeCap(root);
            CorruptSettings(root);
            OldSettings(root);
            Wiring();
        }

        private static void FullReport(string root)
        {
            var facts = new BugReportFacts
            {
                Reason = "report key",
                When = "2026-12-16 12:34:56",
                PluginVersion = "1.50.0",
                SongTitle = "Test Song",
                SongArtist = "Test Artist",
                AudioSource = "Spotify, Windows media session, position live",
                Timing = "Clock: player position live; lyric source: lrclib.net; fit: good",
                Style = "Neon",
                Size = "Medium",
                FrameProfile = "min 9.000 ms, avg 11.200 ms, worst 14.800 ms; words avg 8.0, max 12",
                Placed = 14,
                Refused = 2,
                Split = 3,
                Faded = 5,
                Dropped = 1
            };
            facts.Settings.Add("1 - General / Settings version = 1");
            facts.Settings.Add("1 - General / Word height (m) = 0.35");
            facts.Settings.Add("4 - Look / Word style (Neon, Channel, LED, Block or Off) = Neon");
            facts.Settings.Add("1 - General / Profile frames = True");
            facts.Events.Add("12:34:50.000 Song: Test Artist - Test Song");
            facts.Events.Add("12:34:55.500 Placed word: hello");

            var page = BugReport.Build(facts);
            var sections = page.Contains(BugReport.SectionSong) &&
                           page.Contains(BugReport.SectionLook) &&
                           page.Contains(BugReport.SectionSettings) &&
                           page.Contains(BugReport.SectionProfile) &&
                           page.Contains(BugReport.SectionCounts) &&
                           page.Contains(BugReport.SectionEvents);
            var values = page.Contains("Song: Test Song") &&
                         page.Contains("Artist: Test Artist") &&
                         page.Contains("Audio source: Spotify, Windows media session, position live") &&
                         page.Contains("Timing: Clock: player position live; lyric source: lrclib.net") &&
                         page.Contains("Style: Neon") &&
                         page.Contains("Size: Medium") &&
                         page.Contains("Frame profile: min 9.000 ms, avg 11.200 ms, worst 14.800 ms");
            var counts = page.Contains("Placed: 14") &&
                         page.Contains("Refused: 2") &&
                         page.Contains("Split: 3") &&
                         page.Contains("Faded: 5") &&
                         page.Contains("Dropped: 1") &&
                         page.Contains("Settings: 4 value(s)") &&
                         page.Contains("Events: 2 shown, last 50 at most");

            var writer = new BugReportWriter(Path.Combine(root, "full"));
            string path;
            string error;
            var wrote = writer.Write(facts, "Test Song", new DateTime(2026, 12, 16, 12, 34, 56),
                out path, out error);
            var disk = wrote ? File.ReadAllText(path) : string.Empty;
            var fileOk = wrote && File.Exists(path) &&
                         Path.GetFileName(path).StartsWith("report-Test-Song-", StringComparison.Ordinal) &&
                         path.EndsWith(".txt", StringComparison.Ordinal) &&
                         path.IndexOf(Path.Combine("full", "logs"), StringComparison.Ordinal) >= 0 &&
                         disk.Contains(BugReport.SectionEvents) && disk.Contains("Placed: 14");

            Program.Check(sections && values && counts && fileOk,
                "a full report has every section and a real count: 6 sections, 14 placed, 2 refused, 3 split, 5 faded, 1 dropped, 4 settings");
        }

        private static void EventRing()
        {
            var ring = new ReportEventRing();
            var when = new DateTime(2026, 12, 16, 12, 0, 0);
            for (var i = 0; i < 80; i++)
            {
                ring.Add(when.AddMilliseconds(i), "event " + i + (i % 9 == 0 ? "\nsecond line" : string.Empty));
            }

            var copy = ring.Copy();
            var oneLine = true;
            for (var i = 0; i < copy.Count; i++)
            {
                if (copy[i].IndexOf('\n') >= 0 || copy[i].IndexOf('\r') >= 0 ||
                    copy[i].Length < 14 || copy[i][2] != ':' || copy[i][5] != ':')
                {
                    oneLine = false;
                }
            }

            Program.Check(ring.Cap == 50 && ring.Count == 50 && copy.Count == 50 && oneLine &&
                          copy[0].Contains("event 30") && copy[copy.Count - 1].Contains("event 79"),
                "the event ring never grows past its cap: 50 of 80 kept, oldest event 30, newest 79");
        }

        private static void TrimOld(string root)
        {
            var writer = new BugReportWriter(Path.Combine(root, "trim"));
            var paths = new List<string>();
            var facts = new BugReportFacts { SongTitle = "Old Song", When = "2026-12-16 10:00:00" };
            for (var i = 0; i < 7; i++)
            {
                string path;
                string error;
                var when = new DateTime(2026, 12, 16, 10, 0, i);
                if (writer.Write(facts, "Old Song", when, out path, out error))
                {
                    paths.Add(path);
                }
            }

            var files = Directory.GetFiles(writer.Folder, "report-*.txt");
            var kept = files.Length == 5 && paths.Count == 7 &&
                       !File.Exists(paths[0]) && !File.Exists(paths[1]) && File.Exists(paths[6]);
            Program.Check(kept, "old report files are trimmed to the last five: 7 writes, 5 kept, 2 oldest removed");
        }

        private static void SizeCap(string root)
        {
            var facts = new BugReportFacts
            {
                SongTitle = "Big",
                Settings = new List<string> { "huge = " + new string('x', 100000) },
                Events = new List<string> { "12:00:00.000 start" }
            };
            var writer = new BugReportWriter(Path.Combine(root, "cap"));
            string path;
            string error;
            var wrote = writer.Write(facts, "Big", new DateTime(2026, 12, 16, 11, 0, 0), out path,
                out error);
            var length = wrote ? new FileInfo(path).Length : -1;
            var capped = wrote && length > 0 && length <= BugReportWriter.MaxBytes &&
                         File.ReadAllText(path).Contains("[report cut at " + BugReportWriter.MaxBytes + " bytes]");
            Program.Check(capped, "the report file is capped at " + BugReportWriter.MaxBytes + " bytes: wrote " + length + " bytes");
        }

        private static void CorruptSettings(string root)
        {
            var folder = Path.Combine(root, "corrupt");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "LiftoffLyrics.cfg");
            var bad = "[1 - General\nWord height (m) = not a number\n\0broken";
            File.WriteAllText(path, bad);
            var result = SettingsFileGuard.Prepare(path, null);
            var backupKept = !string.IsNullOrEmpty(result.BackupPath) &&
                             File.Exists(result.BackupPath) &&
                             File.ReadAllText(result.BackupPath) == bad;
            var defaults = result.State == SettingsFileState.Corrupt && result.NeedsDefaults &&
                           !File.Exists(path) && result.Message.Contains("Defaults are used");
            Program.Check(defaults && backupKept,
                "corrupt settings fall back to defaults with a backup kept: " +
                (backupKept ? Path.GetFileName(result.BackupPath) : "no backup"));
        }

        private static void OldSettings(string root)
        {
            var folder = Path.Combine(root, "old");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "LiftoffLyrics.cfg");
            var old = "[1 - General]\r\nSettings version = 0\r\nWord height (m) = 999\r\n" +
                      "Quality (Low, Normal or High) = Broken\r\n";
            File.WriteAllText(path, old);
            SettingsFileResult oldResult = null;
            var threw = false;
            try
            {
                oldResult = SettingsFileGuard.Prepare(path, null);
            }
            catch (Exception)
            {
                threw = true;
            }

            var upgraded = !threw && oldResult != null &&
                           oldResult.State == SettingsFileState.OldVersion &&
                           !oldResult.NeedsDefaults && oldResult.VersionSeen == 0 &&
                           File.Exists(path) && File.ReadAllText(path) == old &&
                           string.IsNullOrEmpty(oldResult.BackupPath) &&
                           oldResult.Message.Contains("Known values are kept");
            Program.Check(upgraded,
                "very old settings version 0 upgrades in place without throwing: known values kept, no reset");

            var currentPath = Path.Combine(folder, "LiftoffLyrics.cfg");
            var current = "[1 - General]\r\nSettings version = 1\r\nWord height (m) = 0.50\r\n";
            File.WriteAllText(currentPath, current);
            var currentResult = SettingsFileGuard.Prepare(currentPath, null);
            Program.Check(currentResult.State == SettingsFileState.Current &&
                          !currentResult.NeedsDefaults && File.Exists(currentPath) &&
                          File.ReadAllText(currentPath) == current,
                "a current settings file is kept as it is");
        }

        private static void Wiring()
        {
            var plugin = Read("src/LiftoffLyrics/Plugin.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var settings = Read("src/LiftoffLyrics/Settings.cs");
            Program.Check(plugin.Contains("SettingsFileGuard.Prepare") &&
                          plugin.Contains("LoadSettingsSafe") &&
                          plugin.Contains("Config.Clear()") &&
                          plugin.Contains("SettingsStore.Save(settings") &&
                          plugin.Contains("SettingsStore.PrepareInMemory(Config)") &&
                          settings.Contains("SettingsFileGuard.VersionKey") &&
                          runtime.Contains("WriteBugReport") &&
                          runtime.Contains("new BugReportWriter(plugin.PluginFolder)") &&
                          runtime.Contains("_events") &&
                          painter.Contains("WordRunStats") &&
                          painter.Contains("LogEvent") &&
                          painter.Contains("_wordStats.Placed++") &&
                          painter.Contains("_wordStats.Split++") &&
                          painter.Contains("_wordStats.Dropped"),
                "the runtime writes the report on F7, counts words and guards the settings load");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
