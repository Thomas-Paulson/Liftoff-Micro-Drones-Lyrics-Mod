using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.3 bug-hunt checks for older paths: control status defaults, corrupt online
    /// cache files, gradient colour validation, watcher-only restart and backup order.
    /// </summary>
    internal static class BugHunt1563Check
    {
        public static void Run()
        {
            Program.Section("1.156.3 bug hunt: status defaults, corrupt cache, colours, watcher, backups");

            var root = Path.Combine(Path.GetTempPath(), "liftoff-bughunt-1563-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                ControlStatusDefaults();
                CorruptOnlineCache(root);
                GradientColours();
                WatcherOnlyRestart();
                BackupOrder();
            }
            finally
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
        }

        private static void ControlStatusDefaults()
        {
            var status = new ControlStatus();
            var text = ControlProtocol.FormatStatus(status)
                .Replace("emphasis_colour=on", "emphasis_colour=maybe")
                .Replace("most_recent_colour=off", "most_recent_colour=maybe");
            ControlStatus parsed;
            string problem;
            var ok = ControlProtocol.TryParseStatus(text, out parsed, out problem) &&
                     parsed.EmphasisColour == ControlSettings.EmphasisColourDefault &&
                     parsed.MostRecentColour == ControlSettings.MostRecentColourDefault;
            Program.Check(ok,
                "a bad optional colour value in status.txt falls back to the safe defaults, on for emphasis and off for most recent");

            var explicitOff = ControlProtocol.FormatStatus(new ControlStatus
            {
                EmphasisColour = false,
                MostRecentColour = true
            });
            var explicitOk = ControlProtocol.TryParseStatus(explicitOff, out parsed, out problem) &&
                             !parsed.EmphasisColour && parsed.MostRecentColour;
            Program.Check(explicitOk,
                "an explicit emphasis off and most-recent on still read as before");
        }

        private static void CorruptOnlineCache(string root)
        {
            var artist = "Cache Artist";
            var title = "Broken Song";
            var folder = Path.Combine(root, "cache");
            Directory.CreateDirectory(folder);
            var path = LyricCache.PathFor(folder, artist, title);
            var corrupt = "[ll-id:lrclib #7]\n[ll-source:lrclib.net]\n[ll-word:word]\n";

            File.WriteAllText(path, corrupt);
            var offline = LyricLookup.Fetch(folder, artist, title, 180.0,
                "http://127.0.0.1:1", 400, DateTime.UtcNow, false, "http://127.0.0.1:1");
            Program.Check(offline.Outcome != LyricLookupOutcome.Hit && !offline.FromCache &&
                          offline.Reason != "cached hit",
                "an online cache file with tags but no lyric words is not used as a cached hit; lookup runs again, got " +
                offline.Outcome + "/" + offline.Reason);

            var corruptWrite = LyricCache.WriteMiss(folder, artist, title, DateTime.UtcNow, "no lyrics");
            var afterMiss = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            Program.Check(corruptWrite && LyricCache.IsMiss(afterMiss),
                "a cache miss can replace a corrupt online cache file that has no real words");

            var userText = "[00:01.00]My own words are here\n";
            File.WriteAllText(path, userText);
            var userWrite = LyricCache.WriteMiss(folder, artist, title, DateTime.UtcNow, "no lyrics");
            Program.Check(!userWrite && File.ReadAllText(path) == userText,
                "a cache miss still never overwrites a lyric file that really has words");

            var good = "[ll-id:lrclib #8]\n[ll-source:lrclib.net]\n[ll-word:word]\n[00:01.00]Real cached words\n";
            File.WriteAllText(path, good);
            var cached = LyricLookup.Fetch(folder, artist, title, 180.0,
                "http://127.0.0.1:1", 400, DateTime.UtcNow, false, "http://127.0.0.1:1");
            Program.Check(cached.Outcome == LyricLookupOutcome.Hit && cached.FromCache &&
                          cached.Reason == "cached hit",
                "a valid cached online hit with real words is still used with no network");
        }

        private static void GradientColours()
        {
            var notes = new List<string>();
            var clean = PaletteCheck.FixGradient(CustomShaderDefaults.Colours, notes);
            Program.Check(clean == CustomShaderDefaults.Colours && notes.Count == 0 &&
                          PaletteCheck.IsColour(PaletteCheck.EmphasisGold) &&
                          PaletteCheck.IsColour(PaletteCheck.MostRecentColour),
                "the shipped shader gradient colours and the two emphasis colours are valid hex and unchanged");

            notes.Clear();
            var fixedValue = PaletteCheck.FixGradient("zzz,00ff00", notes);
            Program.Check(fixedValue == "55cfa6,00ff00,72f6a4,ffd23a" && notes.Count == 1 &&
                          notes[0].IndexOf("not a colour", StringComparison.Ordinal) >= 0,
                "a bad shader gradient colour is replaced by the shipped colour in its slot and reported, got '" +
                fixedValue + "'");

            notes.Clear();
            var allBad = PaletteCheck.FixGradient("#abc,#zzzzzz", notes);
            Program.Check(allBad == CustomShaderDefaults.Colours && notes.Count == 1 &&
                          notes[0].IndexOf("2 entry", StringComparison.Ordinal) >= 0,
                "short and bad hex entries in the shader gradient fall back to the shipped colours");

            var settingsCheck = Read("src/LiftoffLyrics/SettingsCheck.cs").Replace("\r\n", "\n");
            Program.Check(settingsCheck.Contains("PaletteCheck.FixGradient(settings.ShaderGradientColours.Value, notes)") &&
                          settingsCheck.Contains("settings.ShaderGradientColours.Value = gradient;"),
                "SettingsCheck writes the validated shader gradient colours back into the config");
        }

        private static void WatcherOnlyRestart()
        {
            var media = Read("src/LiftoffLyrics/MediaSource.cs").Replace("\r\n", "\n");
            Program.Check(media.Contains("if (_direct == null && _watcher != null && !WatcherRunning && now - _startedAt > 1.0)") &&
                          media.Contains("StartScript(\"the watcher stopped\")"),
                "with direct reading off, a stopped MediaWatcher.ps1 process is started again on the next poll");
            Program.Check(media.Contains("_watcher.Kill();") && media.Contains("_watcher.WaitForExit(1000);"),
                "shutdown still kills and waits for the watcher process so no helper is left behind");
        }

        private static void BackupOrder()
        {
            var stamp = "20261219-120000";
            var newer = InstallerRules.BackupFolderName(new DateTime(2026, 12, 19, 12, 0, 0), 10);
            var older = InstallerRules.BackupFolderName(new DateTime(2026, 12, 19, 12, 0, 0), 2);
            Program.Check(newer == "LiftoffLyrics-backup-20261219-120000-10" &&
                          InstallerRules.BackupSortKey(newer) > InstallerRules.BackupSortKey(older) &&
                          InstallerRules.BackupSortKey("LiftoffLyrics-backup-" + stamp) <
                          InstallerRules.BackupSortKey(older),
                "backup order treats suffix -10 as newer than -2 instead of sorting names as text");

            var uninstall = Read("Uninstall.ps1");
            Program.Check(uninstall.Contains("Descending = $true") &&
                          uninstall.Contains("$matches[1].Replace('-', '')") &&
                          !uninstall.Contains("Sort-Object Name -Descending"),
                "Uninstall.ps1 sorts backups with the same numeric timestamp and suffix order");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
