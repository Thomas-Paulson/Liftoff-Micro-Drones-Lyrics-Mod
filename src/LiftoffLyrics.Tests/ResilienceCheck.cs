using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.89.0 checks for bad or missing files: config, LyricOffsets.txt, status.txt,
    /// commands, lyrics, Music and logs. Every case must give a safe default, one plain
    /// line, no throw and a .bad-&lt;time&gt; backup before a corrupt file is replaced.
    /// </summary>
    internal static class ResilienceCheck
    {
        public static void Run()
        {
            Program.Section("bad or missing files (1.89.0)");
            var root = Path.Combine("testout", "resilience-check");
            if (Directory.Exists(root))
            {
                ClearReadOnlyTree(root);
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            SafeReadCases(root);
            SettingsCases(root);
            OffsetCases(root);
            StatusCases(root);
            CommandCases(root);
            LyricCases(root);
            MusicCases(root);
            LogCases(root);
            Wiring();
        }

        private static void SafeReadCases(string root)
        {
            var folder = Path.Combine(root, "safe-read");
            Directory.CreateDirectory(folder);

            var missing = FileResilience.ReadText(Path.Combine(folder, "missing.txt"));
            Program.Check(missing.State == SafeFileState.Missing &&
                          missing.Message.IndexOf("not found", StringComparison.Ordinal) >= 0,
                "a missing file is reported as missing, not an error");

            var emptyPath = Path.Combine(folder, "empty.txt");
            File.WriteAllBytes(emptyPath, new byte[0]);
            var empty = FileResilience.ReadText(emptyPath);
            Program.Check(empty.State == SafeFileState.Empty,
                "an empty file is reported as empty");

            var garbagePath = Path.Combine(folder, "garbage.bin");
            File.WriteAllBytes(garbagePath, new byte[] { 0x00, 0x41, 0x00 });
            var garbage = FileResilience.ReadText(garbagePath);
            Program.Check(garbage.State == SafeFileState.Corrupt &&
                          garbage.Message.IndexOf("broken", StringComparison.Ordinal) >= 0,
                "garbage bytes are reported as corrupt");

            var wrongPath = Path.Combine(folder, "wrong-encoding.txt");
            File.WriteAllBytes(wrongPath, Encoding.Unicode.GetBytes("settings version = 1\n"));
            var wrong = FileResilience.ReadText(wrongPath);
            Program.Check(wrong.State == SafeFileState.Corrupt &&
                          wrong.Message.IndexOf("UTF-8", StringComparison.Ordinal) >= 0,
                "wrong encoding is reported as corrupt, not silently decoded");

            var latinPath = Path.Combine(folder, "latin.txt");
            File.WriteAllBytes(latinPath, new byte[] { 0x63, 0x61, 0x66, 0xE9 });
            var latin = FileResilience.ReadTextWithLatin1Fallback(latinPath);
            Program.Check(latin.State == SafeFileState.Ok && latin.Text == "caf\u00e9" &&
                          latin.Message.IndexOf("Latin-1", StringComparison.Ordinal) >= 0,
                "a one-byte accent file is read as Latin-1 with a plain note");

            var bomPath = Path.Combine(folder, "bom.txt");
            File.WriteAllBytes(bomPath, new byte[] { 0xEF, 0xBB, 0xBF, 0x68, 0x69 });
            var bom = FileResilience.ReadText(bomPath);
            Program.Check(bom.State == SafeFileState.Ok && bom.Text == "hi",
                "a UTF-8 BOM is accepted and removed");

            var corruptWrite = Path.Combine(folder, "corrupt-write.txt");
            File.WriteAllBytes(corruptWrite, new byte[] { 0xFF, 0xFE, 0x00 });
            string error;
            var wrote = FileResilience.WriteAtomic(corruptWrite, "fresh\n", out error);
            var backups = Directory.GetFiles(folder, "corrupt-write.txt.bad-*");
            Program.Check(wrote && error == null && backups.Length == 1 &&
                          File.ReadAllText(corruptWrite) == "fresh\n" &&
                          File.ReadAllBytes(backups[0]).Length == 3,
                "a corrupt file is backed up as .bad-<time> before a fresh write");

            var readOnlyPath = Path.Combine(folder, "read-only.txt");
            File.WriteAllText(readOnlyPath, "keep\n");
            SetReadOnly(readOnlyPath);
            try
            {
                var read = FileResilience.ReadText(readOnlyPath);
                var wroteReadOnly = FileResilience.WriteAtomic(readOnlyPath, "new\n", out error);
                Program.Check(read.State == SafeFileState.Ok && read.Text == "keep\n" &&
                              FileResilience.IsReadOnly(readOnlyPath) &&
                              !wroteReadOnly && error != null &&
                              error.IndexOf("read-only", StringComparison.Ordinal) >= 0 &&
                              File.ReadAllText(readOnlyPath) == "keep\n",
                    "a read-only file is read, not overwritten, and says why");
            }
            finally
            {
                ClearReadOnly(readOnlyPath);
            }
        }

        private static void SettingsCases(string root)
        {
            var folder = Path.Combine(root, "settings");
            Directory.CreateDirectory(folder);

            var missing = SettingsFileGuard.Prepare(Path.Combine(folder, "missing.cfg"), null);
            Program.Check(missing.State == SettingsFileState.Missing && !missing.NeedsDefaults &&
                          missing.Message.IndexOf("defaults", StringComparison.Ordinal) >= 0,
                "a missing config gives defaults and says so");

            var emptyPath = Path.Combine(folder, "empty.cfg");
            File.WriteAllBytes(emptyPath, new byte[0]);
            var empty = SettingsFileGuard.Prepare(emptyPath, null);
            Program.Check(empty.State == SettingsFileState.Corrupt && empty.NeedsDefaults &&
                          !File.Exists(emptyPath) && BackupExists(emptyPath),
                "an empty config is backed up and defaults are used");

            var garbagePath = Path.Combine(folder, "garbage.cfg");
            File.WriteAllBytes(garbagePath, new byte[] { 0x00, 0xFF, 0xFE, 0x41 });
            var garbage = SettingsFileGuard.Prepare(garbagePath, null);
            Program.Check(garbage.State == SettingsFileState.Corrupt && garbage.NeedsDefaults &&
                          !File.Exists(garbagePath) && BackupExists(garbagePath),
                "a garbage config is backed up and defaults are used");

            var wrongPath = Path.Combine(folder, "wrong.cfg");
            File.WriteAllBytes(wrongPath, Encoding.Unicode.GetBytes(
                "[1 - General]\r\nSettings version = 1\r\nWord height (m) = 0.35\r\n"));
            var wrong = SettingsFileGuard.Prepare(wrongPath, null);
            Program.Check(wrong.State == SettingsFileState.Corrupt && wrong.NeedsDefaults &&
                          !File.Exists(wrongPath) && BackupExists(wrongPath),
                "a wrong-encoding config is backed up and defaults are used");

            var hugePath = Path.Combine(folder, "huge.cfg");
            File.WriteAllText(hugePath,
                "[1 - General]\nSettings version = 999999999999999999999999\nWord height (m) = 1e300\n");
            var huge = SettingsFileGuard.Prepare(hugePath, null);
            Program.Check(huge.State == SettingsFileState.Corrupt && huge.NeedsDefaults &&
                          !File.Exists(hugePath) && BackupExists(hugePath),
                "a huge settings version is backed up and defaults are used");

            var readOnlyBadPath = Path.Combine(folder, "read-only-bad.cfg");
            File.WriteAllBytes(readOnlyBadPath, new byte[] { 0xFF, 0xFE, 0x00 });
            SetReadOnly(readOnlyBadPath);
            try
            {
                var readOnlyBad = SettingsFileGuard.Prepare(readOnlyBadPath, null);
                Program.Check(readOnlyBad.State == SettingsFileState.Corrupt &&
                              readOnlyBad.NeedsDefaults && File.Exists(readOnlyBadPath) &&
                              BackupExists(readOnlyBadPath) &&
                              readOnlyBad.Message.IndexOf("could not be removed",
                                  StringComparison.Ordinal) >= 0,
                    "a corrupt read-only config is backed up, left in place and defaults are used");
            }
            finally
            {
                ClearReadOnly(readOnlyBadPath);
            }

            var readOnlyGoodPath = Path.Combine(folder, "read-only-good.cfg");
            var good = "[1 - General]\r\nSettings version = 1\r\nWord height (m) = 0.35\r\n";
            File.WriteAllText(readOnlyGoodPath, good);
            SetReadOnly(readOnlyGoodPath);
            try
            {
                var readOnlyGood = SettingsFileGuard.Prepare(readOnlyGoodPath, null);
                Program.Check(readOnlyGood.State == SettingsFileState.Current &&
                              !readOnlyGood.NeedsDefaults && File.Exists(readOnlyGoodPath) &&
                              File.ReadAllText(readOnlyGoodPath) == good,
                    "a read-only current config is read and kept as it is");
            }
            finally
            {
                ClearReadOnly(readOnlyGoodPath);
            }
        }

        private static void OffsetCases(string root)
        {
            var folder = Path.Combine(root, "offsets");
            Directory.CreateDirectory(folder);

            var missingLogs = new List<string>();
            var missing = new NudgeFile(Path.Combine(folder, "missing.txt"), missingLogs.Add);
            Program.Check(missing.Count == 0 && missing.Get("A", "B") == 0.0 &&
                          missing.UsedDefault && missingLogs.Count == 1 &&
                          missingLogs[0].IndexOf("default", StringComparison.Ordinal) >= 0,
                "a missing LyricOffsets.txt gives 0.0 s and one plain default line");

            var emptyPath = Path.Combine(folder, "empty.txt");
            File.WriteAllBytes(emptyPath, new byte[0]);
            var emptyLogs = new List<string>();
            var empty = new NudgeFile(emptyPath, emptyLogs.Add);
            Program.Check(empty.Count == 0 && empty.UsedDefault && !File.Exists(emptyPath) &&
                          BackupExists(emptyPath) && emptyLogs.Count == 1,
                "an empty LyricOffsets.txt is backed up and offsets default to 0.0 s");

            var garbagePath = Path.Combine(folder, "garbage.txt");
            File.WriteAllBytes(garbagePath, new byte[] { 0xFF, 0xFE, 0x00, 0x41 });
            var garbageLogs = new List<string>();
            var garbage = new NudgeFile(garbagePath, garbageLogs.Add);
            Program.Check(garbage.Count == 0 && garbage.UsedDefault && !File.Exists(garbagePath) &&
                          BackupExists(garbagePath) && garbageLogs.Count == 1,
                "a garbage LyricOffsets.txt is backed up and offsets default to 0.0 s");

            var wrongPath = Path.Combine(folder, "wrong.txt");
            File.WriteAllBytes(wrongPath, Encoding.Unicode.GetBytes("artist|song\t0.40\n"));
            var wrongLogs = new List<string>();
            var wrong = new NudgeFile(wrongPath, wrongLogs.Add);
            Program.Check(wrong.Count == 0 && wrong.UsedDefault && !File.Exists(wrongPath) &&
                          BackupExists(wrongPath) && wrongLogs.Count == 1,
                "a wrong-encoding LyricOffsets.txt is backed up and offsets default to 0.0 s");

            var hugePath = Path.Combine(folder, "huge.txt");
            File.WriteAllText(hugePath, "artist|song\t1000000\n");
            var hugeLogs = new List<string>();
            var huge = new NudgeFile(hugePath, hugeLogs.Add);
            Program.Check(huge.Count == 0 && huge.Get("Artist", "Song") == 0.0 &&
                          huge.UsedDefault && !File.Exists(hugePath) &&
                          BackupExists(hugePath) && hugeLogs.Count == 1 &&
                          hugeLogs[0].IndexOf("out of range", StringComparison.Ordinal) >= 0,
                "a huge offset is rejected, backed up and the 0.0 s default is used");

            var partialPath = Path.Combine(folder, "partial.txt");
            File.WriteAllText(partialPath, "# comment\ngarbage line\nartist|song\t-0.35\n");
            var partialLogs = new List<string>();
            var partial = new NudgeFile(partialPath, partialLogs.Add);
            Program.Check(partial.Get("Artist", "Song") == -0.35 && BackupExists(partialPath) &&
                          partialLogs.Count == 1,
                "a partly bad LyricOffsets.txt keeps the good line and backs up the bad file");

            var readOnlyPath = Path.Combine(folder, "read-only.txt");
            File.WriteAllText(readOnlyPath, "artist|song\t0.40\n");
            SetReadOnly(readOnlyPath);
            try
            {
                var readOnlyLogs = new List<string>();
                var readOnly = new NudgeFile(readOnlyPath, readOnlyLogs.Add);
                readOnly.Set("Other", "Song", 0.20);
                Program.Check(readOnly.Get("Artist", "Song") == 0.40 &&
                              readOnly.Get("Other", "Song") == 0.20 &&
                              readOnlyLogs.Count == 1 &&
                              readOnlyLogs[0].IndexOf("could not be saved", StringComparison.Ordinal) >= 0 &&
                              File.ReadAllText(readOnlyPath) == "artist|song\t0.40\n",
                    "a read-only LyricOffsets.txt is read, kept in memory and not overwritten");
            }
            finally
            {
                ClearReadOnly(readOnlyPath);
            }

            var readOnlyBadPath = Path.Combine(folder, "read-only-bad.txt");
            File.WriteAllBytes(readOnlyBadPath, new byte[] { 0xFF, 0xFE, 0x00 });
            SetReadOnly(readOnlyBadPath);
            try
            {
                var readOnlyBadLogs = new List<string>();
                var readOnlyBad = new NudgeFile(readOnlyBadPath, readOnlyBadLogs.Add);
                Program.Check(readOnlyBad.Count == 0 && readOnlyBad.UsedDefault &&
                              File.Exists(readOnlyBadPath) && BackupExists(readOnlyBadPath) &&
                              readOnlyBadLogs.Count == 1,
                    "a corrupt read-only LyricOffsets.txt is backed up, left in place and defaults are used");
            }
            finally
            {
                ClearReadOnly(readOnlyBadPath);
            }

            var clampPath = Path.Combine(folder, "clamp.txt");
            var clamp = new NudgeFile(clampPath);
            clamp.Set("A", "B", 1e9);
            Program.Check(clamp.Get("A", "B") == NudgeFile.MaxOffsetSeconds,
                "a huge offset set in memory is clamped to the safe limit");
        }

        private static void StatusCases(string root)
        {
            var folder = Path.Combine(root, "status");
            Directory.CreateDirectory(folder);
            var statusPath = Path.Combine(folder, "status.txt");
            const double now = 2000.0;

            var missing = ControlStatusReader.Read(statusPath, now);
            Program.Check(missing.State == ControlStatusReadState.Missing && missing.Status == null,
                "a missing status.txt is reported as missing");

            File.WriteAllBytes(statusPath, new byte[0]);
            var empty = ControlStatusReader.Read(statusPath, now);
            Program.Check(empty.State == ControlStatusReadState.Invalid && empty.Status == null &&
                          empty.Message.IndexOf("corrupt", StringComparison.Ordinal) >= 0,
                "an empty status.txt is reported as corrupt, not applied");

            File.WriteAllBytes(statusPath, new byte[] { 0x00, 0xFF, 0xFE, 0x41 });
            var garbage = ControlStatusReader.Read(statusPath, now);
            Program.Check(garbage.State == ControlStatusReadState.Invalid && garbage.Status == null,
                "a garbage status.txt is reported as corrupt, not applied");

            File.WriteAllBytes(statusPath, Encoding.Unicode.GetBytes("protocol=2\nversion=1.89.0\n"));
            var wrong = ControlStatusReader.Read(statusPath, now);
            Program.Check(wrong.State == ControlStatusReadState.Invalid && wrong.Status == null,
                "a wrong-encoding status.txt is reported as corrupt, not applied");

            var status = new ControlStatus
            {
                Version = "1.89.0",
                UpdatedUnix = 1999.5,
                Song = "Artist - Song",
                Source = "YouTube",
                SourceDetail = "chrome.exe",
                HasPosition = true,
                Position = 12.5,
                Duration = 200.0,
                Playing = true,
                LyricLine = "first line",
                WatcherRunning = true,
                Listening = true,
                OffsetLabel = "0.0 s",
                OffsetStatus = "Default.",
                Colour = "ff8a3d",
                Preset = "Medium 0.35 m",
                LookQuality = "Normal",
                LastError = "none",
                StatusMessage = "ready"
            };
            var text = ControlProtocol.FormatStatus(status);
            File.WriteAllText(statusPath, text, new UTF8Encoding(false));
            var ok = ControlStatusReader.Read(statusPath, now);
            Program.Check(ok.State == ControlStatusReadState.Ok && ok.Status != null &&
                          ok.Status.Song == "Artist - Song",
                "a valid status.txt is read");

            SetReadOnly(statusPath);
            try
            {
                var readOnly = ControlStatusReader.Read(statusPath, now);
                Program.Check(readOnly.State == ControlStatusReadState.Ok &&
                              readOnly.Status != null && readOnly.Status.Song == "Artist - Song",
                    "a read-only status.txt is read without a crash");
            }
            finally
            {
                ClearReadOnly(statusPath);
            }

            var huge = text.Replace("updated_unix=1999.500", "updated_unix=1e300")
                .Replace("position=12.500", "position=1e300")
                .Replace("duration=200.000", "duration=1e300")
                .Replace("word_height=0.35", "word_height=1e300")
                .Replace("max_visible_words=12", "max_visible_words=999999")
                .Replace("max_distance=200.0", "max_distance=1e300")
                .Replace("fade_out=1.20", "fade_out=1e300")
                .Replace("tube_thickness=0.032", "tube_thickness=1e300")
                .Replace("glow_strength=1.00", "glow_strength=1e300");
            ControlStatus parsed;
            string problem;
            Program.Check(ControlProtocol.TryParseStatus(huge, out parsed, out problem) &&
                          parsed.UpdatedUnix == 0.0 && parsed.Position == -1.0 &&
                          !parsed.HasPosition && parsed.Duration == 0.0 &&
                          Math.Abs(parsed.WordHeight - ControlSettings.WordHeightDefault) < 1e-9 &&
                          parsed.MaxVisibleWords == ControlSettings.MaxVisibleWordsDefault &&
                          Math.Abs(parsed.MaxDistance - ControlSettings.MaxDistanceDefault) < 1e-9 &&
                          Math.Abs(parsed.FadeOut - ControlSettings.FadeOutDefault) < 1e-9 &&
                          Math.Abs(parsed.TubeThickness - ControlSettings.TubeThicknessDefault) < 1e-9 &&
                          Math.Abs(parsed.GlowStrength - ControlSettings.GlowStrengthDefault) < 1e-9,
                "huge status numbers fall back to safe defaults and the status is stale");

            File.WriteAllText(statusPath, huge, new UTF8Encoding(false));
            var hugeRead = ControlStatusReader.Read(statusPath, now);
            Program.Check(hugeRead.State == ControlStatusReadState.Stale && hugeRead.Status == null,
                "a status with huge numbers is reported as stale, not applied");

            Program.Check(!ControlProtocol.TryParseStatus("protocol=2\nversion=1.89.0\0\n",
                              out parsed, out problem),
                "a status with a broken character is rejected");
        }

        private static void CommandCases(string root)
        {
            ControlCommand parsed;
            string problem;
            Program.Check(!ControlProtocol.TryParseCommand("protocol=2\naction=nudge\nvalue=1000000\n",
                              out parsed, out problem),
                "a command with a huge nudge is rejected");
            Program.Check(!ControlProtocol.TryParseCommand("protocol=2\naction=preset\nvalue=Huge\n",
                              out parsed, out problem),
                "a command with an unknown preset is rejected");
            Program.Check(!ControlProtocol.TryParseCommand("protocol=2\naction=nudge\nvalue=0.1\0\n",
                              out parsed, out problem),
                "a command with a broken character is rejected");

            var pluginFolder = Path.Combine(root, "bridge-old");
            var control = Path.Combine(pluginFolder, "control");
            var commands = Path.Combine(control, "commands");
            Directory.CreateDirectory(commands);
            var oldPath = Path.Combine(commands, "old.cmd");
            File.WriteAllText(oldPath, "protocol=2\naction=fly_away\n");
            File.SetLastWriteTimeUtc(oldPath, DateTime.UtcNow.AddMinutes(-5));
            var notes = new List<string>();
            var bridge = new ControlBridge(pluginFolder);
            bridge.Tick(1000.0, () => MakeStatus(1000.0), command => true, notes.Add);
            Program.Check(!File.Exists(oldPath) && BackupExists(oldPath) && notes.Count == 1 &&
                          notes[0].IndexOf("Control command ignored", StringComparison.Ordinal) >= 0 &&
                          bridge.LastProblem.IndexOf("Control command ignored", StringComparison.Ordinal) >= 0,
                "an old invalid .cmd file is ignored, backed up, logged once and removed");

            var pluginFolder2 = Path.Combine(root, "bridge-apply");
            var commands2 = Path.Combine(pluginFolder2, "control", "commands");
            Directory.CreateDirectory(commands2);
            var badValuePath = Path.Combine(commands2, "bad-value.cmd");
            File.WriteAllText(badValuePath, "protocol=2\naction=preset\nvalue=Large\n");
            var notes2 = new List<string>();
            var bridge2 = new ControlBridge(pluginFolder2);
            bridge2.Tick(1000.0, () => MakeStatus(1000.0), command => false, notes2.Add);
            Program.Check(!File.Exists(badValuePath) && BackupExists(badValuePath) && notes2.Count == 1 &&
                          notes2[0].IndexOf("was ignored", StringComparison.Ordinal) >= 0,
                "a command the mod cannot apply is backed up, logged once and removed");

            var pluginFolder3 = Path.Combine(root, "bridge-status");
            var control3 = Path.Combine(pluginFolder3, "control");
            Directory.CreateDirectory(control3);
            var status3 = Path.Combine(control3, "status.txt");
            File.WriteAllBytes(status3, new byte[] { 0xFF, 0xFE, 0x00 });
            var notes3 = new List<string>();
            var bridge3 = new ControlBridge(pluginFolder3);
            bridge3.Tick(1000.0, () => MakeStatus(1000.0), command => true, notes3.Add);
            var statusWritten = WaitFor(delegate
            {
                return File.Exists(status3) && BackupExists(status3) &&
                       ControlStatusReader.Read(status3, 1000.0).State == ControlStatusReadState.Ok;
            });
            var read3 = ControlStatusReader.Read(status3, 1000.0);
            Program.Check(statusWritten && read3.State == ControlStatusReadState.Ok &&
                          read3.Status != null && read3.Status.Song == "Artist - Song",
                "a corrupt status.txt is backed up and replaced with a fresh status");

            var pluginFolder4 = Path.Combine(root, "bridge-read-only");
            var control4 = Path.Combine(pluginFolder4, "control");
            Directory.CreateDirectory(control4);
            var status4 = Path.Combine(control4, "status.txt");
            File.WriteAllText(status4, ControlProtocol.FormatStatus(MakeStatus(1000.0)),
                new UTF8Encoding(false));
            SetReadOnly(status4);
            try
            {
                var notes4 = new List<string>();
                var bridge4 = new ControlBridge(pluginFolder4);
                bridge4.Tick(1000.0, () => MakeStatus(1000.0), command => true, notes4.Add);
                Thread.Sleep(150);
                bridge4.Tick(1000.6, () => MakeStatus(1000.6), command => true, notes4.Add);
                Program.Check(notes4.Count == 1 &&
                              notes4[0].IndexOf("Control status", StringComparison.Ordinal) >= 0 &&
                              notes4[0].IndexOf("read-only", StringComparison.Ordinal) >= 0 &&
                              File.Exists(status4),
                    "a read-only status.txt logs one plain line and does not crash the bridge");
            }
            finally
            {
                ClearReadOnly(status4);
            }
        }

        private static void LyricCases(string root)
        {
            var folder = Path.Combine(root, "lyrics");
            Directory.CreateDirectory(folder);

            var missingLogs = new List<string>();
            var missingFolder = Path.Combine(folder, "missing-folder");
            var missingLibrary = new LyricLibrary(missingFolder, null, missingLogs.Add);
            var missingFiles = missingLibrary.Refresh();
            Program.Check(missingFiles.Count == 0 && missingLogs.Count == 1 &&
                          missingLogs[0].IndexOf("folder not found", StringComparison.Ordinal) >= 0,
                "a missing lyrics folder gives an empty list and one plain line");

            var emptyPath = Path.Combine(folder, "empty.lrc");
            File.WriteAllBytes(emptyPath, new byte[0]);
            var emptyLogs = new List<string>();
            var emptyLibrary = new LyricLibrary(folder, null, emptyLogs.Add);
            var emptyTrack = emptyLibrary.Load(emptyPath, 3.4);
            Program.Check(emptyTrack == null &&
                          emptyLibrary.LastProblem.IndexOf("empty", StringComparison.Ordinal) >= 0 &&
                          emptyLogs.Count == 1,
                "an empty lyric file is skipped with one plain line");

            var garbagePath = Path.Combine(folder, "garbage.lrc");
            File.WriteAllBytes(garbagePath, new byte[] { 0xFF, 0xFE, 0x00, 0x41 });
            var garbageLogs = new List<string>();
            var garbageLibrary = new LyricLibrary(folder, null, garbageLogs.Add);
            var garbageTrack = garbageLibrary.Load(garbagePath, 3.4);
            Program.Check(garbageTrack == null &&
                          garbageLibrary.LastProblem.IndexOf("corrupt", StringComparison.Ordinal) >= 0 &&
                          garbageLogs.Count == 1,
                "a garbage lyric file is skipped with one plain line");

            var latinPath = Path.Combine(folder, "latin.lrc");
            File.WriteAllBytes(latinPath, new byte[]
            {
                0x5B, 0x30, 0x30, 0x3A, 0x30, 0x31, 0x2E, 0x30, 0x30, 0x5D,
                0x63, 0x61, 0x66, 0xE9, 0x0A
            });
            var latinLogs = new List<string>();
            var latinLibrary = new LyricLibrary(folder, null, latinLogs.Add);
            var latinTrack = latinLibrary.Load(latinPath, 3.4);
            Program.Check(latinTrack != null && latinTrack.Count == 1 &&
                          latinTrack.Lines[0].Text == "caf\u00e9" &&
                          latinLibrary.LastProblem.IndexOf("Latin-1", StringComparison.Ordinal) >= 0 &&
                          latinLogs.Count == 1,
                "a one-byte accent lyric file is read as Latin-1 with one plain line");

            var readOnlyPath = Path.Combine(folder, "read-only.lrc");
            File.WriteAllText(readOnlyPath, "[00:01.00]read only line\n");
            SetReadOnly(readOnlyPath);
            try
            {
                var readOnlyLibrary = new LyricLibrary(folder);
                var readOnlyTrack = readOnlyLibrary.Load(readOnlyPath, 3.4);
                Program.Check(readOnlyTrack != null && readOnlyTrack.Count == 1,
                    "a read-only lyric file is read without a crash");
            }
            finally
            {
                ClearReadOnly(readOnlyPath);
            }

            var cacheFolder = Path.Combine(root, "lyrics-cache");
            Directory.CreateDirectory(cacheFolder);
            var cachePath = LyricCache.PathFor(cacheFolder, "Artist", "Song");
            File.WriteAllBytes(cachePath, new byte[] { 0xFF, 0xFE, 0x00 });
            var before = LyricCache.ReadAll(cacheFolder, "Artist", "Song");
            var candidate = new LyricCandidate
            {
                Id = "test #1",
                Artist = "Artist",
                Title = "Song",
                Duration = 200.0,
                Timed = true,
                Lines = 1,
                Source = "lrclib.net",
                Text = "[00:01.00]fresh line\n"
            };
            var wrote = LyricCache.WriteSet(cacheFolder, "Artist", "Song", candidate, 200.0);
            var after = LyricCache.ReadAll(cacheFolder, "Artist", "Song");
            Program.Check(before.Count == 0 && wrote && after.Count == 1 &&
                          BackupExists(cachePath),
                "a corrupt lyric cache file is backed up before a fresh set is written");

            var missPath = LyricCache.PathFor(cacheFolder, "Miss", "Song");
            File.WriteAllBytes(missPath, new byte[] { 0xFF, 0xFE, 0x00 });
            var missWrote = LyricCache.WriteMiss(cacheFolder, "Miss", "Song",
                new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc), "no lyrics");
            Program.Check(missWrote && BackupExists(missPath) &&
                          LyricCache.IsMiss(File.ReadAllText(missPath)),
                "a corrupt miss cache file is backed up before a fresh miss is written");
        }

        private static void MusicCases(string root)
        {
            var folder = Path.Combine(root, "music");
            Directory.CreateDirectory(folder);

            var missingFolder = Path.Combine(folder, "new-music");
            string problem;
            List<string> notes;
            var missing = LocalPlaylists.ScanFolder(missingFolder, out problem, out notes);
            Program.Check(missing.Count == 0 && string.IsNullOrEmpty(problem) &&
                          Directory.Exists(missingFolder),
                "a missing Music folder is made and gives an empty list");

            var emptyFolder = Path.Combine(folder, "empty-music");
            Directory.CreateDirectory(emptyFolder);
            var empty = LocalPlaylists.ScanFolder(emptyFolder, out problem, out notes);
            Program.Check(empty.Count == 0 && string.IsNullOrEmpty(problem),
                "an empty Music folder gives an empty list");

            var badFolder = Path.Combine(folder, "bad-music");
            Directory.CreateDirectory(badFolder);
            File.WriteAllText(Path.Combine(badFolder, "one.mp3"), "x");
            File.WriteAllBytes(Path.Combine(badFolder, "bad.m3u"), new byte[] { 0xFF, 0xFE, 0x00 });
            File.WriteAllBytes(Path.Combine(badFolder, "empty.m3u"), new byte[0]);
            var bad = LocalPlaylists.ScanFolder(badFolder, out problem, out notes);
            Program.Check(bad.Count == 1 && bad[0].Name == LocalPlaylists.AllSongsName &&
                          bad[0].Files.Count == 1 && notes.Count == 2 &&
                          notes[0].IndexOf("corrupt", StringComparison.Ordinal) >= 0 &&
                          notes[1].IndexOf("empty", StringComparison.Ordinal) >= 0,
                "a corrupt or empty playlist is skipped with one plain note");

            var latinFolder = Path.Combine(folder, "latin-music");
            Directory.CreateDirectory(latinFolder);
            File.WriteAllText(Path.Combine(latinFolder, "caf\u00e9.mp3"), "x");
            var latinBytes = new List<byte>();
            latinBytes.AddRange(Encoding.ASCII.GetBytes("caf"));
            latinBytes.Add(0xE9);
            latinBytes.AddRange(Encoding.ASCII.GetBytes(".mp3\n"));
            File.WriteAllBytes(Path.Combine(latinFolder, "list.m3u"), latinBytes.ToArray());
            var latin = LocalPlaylists.ScanFolder(latinFolder, out problem, out notes);
            Program.Check(latin.Count == 2 && latin[1].Name == "list" &&
                          latin[1].Files.Count == 1 && notes.Count == 1 &&
                          notes[0].IndexOf("Latin-1", StringComparison.Ordinal) >= 0,
                "a one-byte accent playlist is read as Latin-1 with one plain note");

            var fileAsFolder = Path.Combine(folder, "not-a-folder");
            File.WriteAllText(fileAsFolder, "x");
            var badFolderResult = LocalPlaylists.ScanFolder(fileAsFolder, out problem, out notes);
            Program.Check(badFolderResult.Count == 0 &&
                          problem.IndexOf("could not be read", StringComparison.Ordinal) >= 0,
                "a Music path that is a file gives a plain problem, not a crash");
        }

        private static void LogCases(string root)
        {
            var folder = Path.Combine(root, "logs");
            Directory.CreateDirectory(folder);
            var reportPath = Path.Combine(folder, "logs", "report.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllBytes(reportPath, new byte[] { 0xFF, 0xFE, 0x00 });
            var rules = new DiagnosticsResult();
            rules.Pass("Word groups", "4 words cut 3 + 1");
            string path;
            string error;
            var wrote = DiagnosticsReportFile.Write(folder, rules, "1.89.0", "Artist - Song",
                "Spotify", "none", new DateTime(2026, 12, 17, 12, 0, 0), out path, out error);
            var text = File.Exists(reportPath) ? File.ReadAllText(reportPath) : string.Empty;
            Program.Check(wrote && error == null && BackupExists(reportPath) &&
                          text.Contains("Liftoff Lyrics 1.89.0 - report"),
                "a corrupt log report is backed up before a fresh report is written");

            var readOnlyPlugin = Path.Combine(folder, "read-only-plugin");
            var readOnlyReport = Path.Combine(readOnlyPlugin, "logs", "report.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(readOnlyReport));
            File.WriteAllText(readOnlyReport, "old report\n");
            SetReadOnly(readOnlyReport);
            try
            {
                var wroteReadOnly = DiagnosticsReportFile.Write(readOnlyPlugin, rules, "1.89.0",
                    "Artist - Song", "Spotify", "none", new DateTime(2026, 12, 17, 12, 0, 0),
                    out path, out error);
                Program.Check(!wroteReadOnly && error != null &&
                              error.IndexOf("read-only", StringComparison.Ordinal) >= 0 &&
                              File.ReadAllText(readOnlyReport) == "old report\n",
                    "a read-only log report is not overwritten and says why");
            }
            finally
            {
                ClearReadOnly(readOnlyReport);
            }

            var runFolder = Path.Combine(folder, "run");
            Directory.CreateDirectory(runFolder);
            var runPath = Path.Combine(runFolder, RunReport.FileName);
            File.WriteAllBytes(runPath, new byte[] { 0xFF, 0xFE, 0x00 });
            var writer = new RunReportWriter(runFolder);
            var runWrote = writer.WriteText("fresh run report\n", out error);
            Program.Check(runWrote && error == null && BackupExists(runPath) &&
                          File.Exists(writer.OldPathName) &&
                          File.ReadAllText(runPath) == "fresh run report\n",
                "a corrupt run report is backed up before a fresh report is written");
        }

        private static void Wiring()
        {
            var plugin = Read("src/LiftoffLyrics/Plugin.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var bridge = Read("src/LiftoffLyrics/ControlBridge.cs");
            var form = Read("app/LiftoffLyricsControl/MainForm.cs");
            var music = Read("src/LiftoffLyrics/LocalMusic.cs");
            var nudge = Read("src/LiftoffLyrics.Core/NudgeStore.cs");
            var settings = Read("src/LiftoffLyrics.Core/SettingsFile.cs");
            var report = Read("src/LiftoffLyrics/ReportWriter.cs");

            Program.Check(plugin.Contains("SettingsFileState.Missing") &&
                          plugin.Contains("no settings file yet; defaults are used.") &&
                          runtime.Contains("new NudgeFile(Path.Combine(_plugin.PluginFolder, NudgeFile.FileName),") &&
                          runtime.Contains("new SongStore(Path.Combine(_plugin.PluginFolder, SongStore.FileName),") &&
                          runtime.Contains("new LyricLibrary(_settings.LyricsFolderPath, _settings.SongFolderPath)") &&
                          runtime.Contains("Log = line => SafeLogWarning(line)") &&
                          runtime.Contains("_controlBridge.LastProblem"),
                "the plugin and runtime pass a plain logger to the config, offsets, songs, lyrics and control files");
            Program.Check(bridge.Contains("FileResilience.ReadText") &&
                          bridge.Contains("NoteInvalidCommand") &&
                          bridge.Contains("FileResilience.BackupBad") &&
                          bridge.Contains("FileResilience.IsReadOnly") &&
                          form.Contains("ShowStatusError(\"Status file is corrupt: \"") &&
                          form.Contains("ShowStatusError(\"Status file is old; waiting for the mod.\")") &&
                          form.Contains("Status: waiting for the mod status file") &&
                          !form.Contains("_lblMessage.Text = \"Status: status file") &&
                          !form.Contains("Status file not found; waiting for the mod."),
                "the bridge and control app show a clear status for bad, old or missing files without repeating it");
            Program.Check(music.Contains("LocalPlaylists.ScanFolder") &&
                          music.Contains("LogProblemOnce") &&
                          nudge.Contains("FileResilience.WriteAtomic") &&
                          nudge.Contains("MaxOffsetSeconds") &&
                          settings.Contains("FileResilience.ReadText") &&
                          report.Contains("FileResilience.WriteAtomic"),
                "Music, offsets, config and logs use the shared safe-file helpers");
        }

        private static ControlStatus MakeStatus(double unix)
        {
            return new ControlStatus
            {
                Version = "1.89.0",
                UpdatedUnix = unix,
                Song = "Artist - Song",
                Source = "YouTube",
                SourceDetail = "chrome.exe",
                HasPosition = true,
                Position = 12.5,
                Duration = 200.0,
                Playing = true,
                LyricLine = "first line",
                WatcherRunning = true,
                Listening = true,
                OffsetLabel = "0.0 s",
                OffsetStatus = "Default.",
                Colour = "ff8a3d",
                Preset = "Medium 0.35 m",
                LookQuality = "Normal",
                LastError = "none",
                StatusMessage = "ready"
            };
        }

        private static bool BackupExists(string path)
        {
            try
            {
                var folder = Path.GetDirectoryName(path);
                var name = Path.GetFileName(path);
                return !string.IsNullOrEmpty(folder) && Directory.Exists(folder) &&
                       Directory.GetFiles(folder, name + FileResilience.BadTag + "*").Length > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool WaitFor(Func<bool> condition)
        {
            var end = DateTime.UtcNow.AddSeconds(2.0);
            while (DateTime.UtcNow < end)
            {
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(20);
            }

            return condition();
        }

        private static void SetReadOnly(string path)
        {
            try
            {
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
            }
            catch (Exception)
            {
            }
        }

        private static void ClearReadOnly(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void ClearReadOnlyTree(string folder)
        {
            try
            {
                var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
                for (var i = 0; i < files.Length; i++)
                {
                    ClearReadOnly(files[i]);
                }
            }
            catch (Exception)
            {
            }
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
