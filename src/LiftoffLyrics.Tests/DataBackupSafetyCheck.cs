using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 data backup safety round. Export and import cover every user file
    /// (Music, lyrics, LyricOffsets.txt, Songs.txt, LineSpots.txt, SongLooks.txt,
    /// config and prediction), refusals keep existing data, newer local files need
    /// a plain Yes before overwrite, and the plugin starts clean with no user files.
    /// </summary>
    internal static class DataBackupSafetyCheck
    {
        private const string Version = "1.161.16";
        private static readonly DateTime ExportTime =
            new DateTime(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime ImportTime =
            new DateTime(2026, 12, 23, 11, 0, 0, DateTimeKind.Utc);

        public static void Run()
        {
            Program.Section("1.161.16 data backup safety: every user file byte for byte, newer-file question, refusals, missing/extra files, clean start and missing backup path");
            var root = Temp("ll-databackup-");
            try
            {
                FullRoundTripChecks(root);
                NewerFileQuestionChecks(root);
                BadExportChecks(root);
                MissingAndExtraFileChecks(root);
                CleanStartCheck(root);
                MissingBackupPathChecks(root);
                AppAndDocsChecks();
            }
            finally
            {
                Cleanup(root);
            }

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "data-backup-safety.txt"),
                "1.161.16 data backup safety checks passed.\n");
        }

        // ------------------------------------------------------------------ full round trip

        private static void FullRoundTripChecks(string root)
        {
            var sourceRoot = Path.Combine(root, "full-source");
            var targetRoot = Path.Combine(root, "full-target");
            var sourcePlugin = PluginFolder(sourceRoot);
            var targetPlugin = PluginFolder(targetRoot);
            Directory.CreateDirectory(sourcePlugin);
            Directory.CreateDirectory(targetPlugin);

            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
            {
                { SongDataTransfer.LineSpotsFileName, WithBom("# LiftoffLyrics lyric spots v1\r\nsong|line|surface\r\n") },
                { SongDataTransfer.SongLooksFileName, Encoding.UTF8.GetBytes("# LiftoffLyrics song looks v1\r\nsong|Neon|20|0.35\r\n") },
                { SongDataTransfer.SongsFileName, Encoding.UTF8.GetBytes("song A|tap=0.15|style=Neon\r\nsong B|tap=-0.20\r\n") },
                { SongDataTransfer.LyricOffsetsFileName, WithBom("song A\t0.25\r\nsong B\t-1.5\r\n") },
                { "Music/song one.ogg", new byte[] { 0x4F, 0x67, 0x67, 0x53, 0, 1, 2, 3, 0xFF, 0x80 } },
                { "Music/Album/track two.mp3", new byte[] { 0x49, 0x44, 0x33, 4, 0, 0, 0, 0, 7, 9 } },
                { "lyrics/Artist - Song.lrc", WithBom("[00:01.00] Caf\u00e9 line\r\n[00:03.00] Second line\r\n") },
                { "lyrics/Cache/Artist - Song.lrc", Encoding.UTF8.GetBytes("[00:01.00] Cached\n") },
                { "prediction/song-a-map-1234abcd.pred", Encoding.UTF8.GetBytes(PredictionStore.Header + "\r\nsong\tsong a\r\nmap\tmap\r\n") },
                { "prediction/sub/other-5678ef90.pred", Encoding.UTF8.GetBytes(PredictionStore.Header + "\nsong\tother\n") },
                { SongDataTransfer.ConfigEntryPath, Encoding.UTF8.GetBytes("[1 - General]\r\nSettings version = 1\r\n[9 - Keys]\r\nBackquote = True\r\n") }
            };
            foreach (var pair in files)
            {
                WriteFile(PathFor(sourceRoot, pair.Key), pair.Value);
            }

            var beforeCount = CountFiles(sourceRoot);
            var exportPath = Path.Combine(root, "full-backup.txt");
            string message;
            var exported = SongDataTransfer.Export(sourcePlugin, exportPath, Version, ExportTime, out message);
            var text = exported && File.Exists(exportPath) ? File.ReadAllText(exportPath) : string.Empty;
            var sourceOk = FilesEqual(sourceRoot, files) && CountFiles(sourceRoot) == beforeCount;
            Program.Check(exported && message.Contains("Data exported") &&
                          text.StartsWith(SongDataTransfer.Magic + "\n", StringComparison.Ordinal) &&
                          text.Contains("format=2\n") && text.Contains("version=" + Version + "\n") &&
                          text.Contains("date=2026-12-23T10:00:00Z\n") &&
                          text.Contains("entry.count=") && text.EndsWith("end=ok\n", StringComparison.Ordinal) &&
                          text.Contains("Music/song one.ogg") && text.Contains("config/com.freebuff.liftofflyrics.cfg") &&
                          sourceOk,
                "export writes one format 2 file with Music, lyrics, offsets, Songs.txt, LineSpots.txt, SongLooks.txt, config and prediction, and leaves the live files untouched");

            var result = SongDataTransfer.Import(targetPlugin, exportPath, ImportTime);
            Program.Check(result.Ok && result.BackupPaths.Length == 0 &&
                          result.Message.Contains("Data imported") &&
                          FilesEqual(targetRoot, files) && CountFiles(targetRoot) == files.Count,
                "export then import into an empty plugin folder gives back every user file byte for byte, including the config and both folders");
        }

        // ------------------------------------------------------------------ newer local file

        private static void NewerFileQuestionChecks(string root)
        {
            var sourceRoot = Path.Combine(root, "newer-source");
            var targetRoot = Path.Combine(root, "newer-target");
            var sourcePlugin = PluginFolder(sourceRoot);
            var targetPlugin = PluginFolder(targetRoot);
            Directory.CreateDirectory(sourcePlugin);
            Directory.CreateDirectory(targetPlugin);
            var files = BaseFullFiles();
            foreach (var pair in files)
            {
                WriteFile(PathFor(sourceRoot, pair.Key), pair.Value);
            }

            var exportPath = Path.Combine(root, "newer-base.txt");
            string message;
            var exported = SongDataTransfer.Export(sourcePlugin, exportPath, Version, ExportTime, out message);
            var slotsPath = Path.Combine(targetPlugin, SongDataTransfer.LineSpotsFileName);
            var configPath = SongDataTransfer.ConfigPathFor(targetPlugin);
            var oldSpots = Encoding.UTF8.GetBytes("newer local spots that must not be lost\r\n");
            var oldConfig = Encoding.UTF8.GetBytes("[1 - General]\r\nSettings version = 1\r\nLocal change = yes\r\n");
            WriteFile(slotsPath, oldSpots);
            WriteFile(configPath, oldConfig);
            var newerTime = ExportTime.AddMinutes(10);
            File.SetLastWriteTimeUtc(slotsPath, newerTime);
            File.SetLastWriteTimeUtc(configPath, newerTime);

            var refused = SongDataTransfer.Import(targetPlugin, exportPath, ImportTime);
            var refusedOk = exported && !refused.Ok && refused.NeedsNewerConfirmation &&
                            refused.NewerPaths.Length == 2 && refused.Message == SongDataTransfer.NewerLocalMessage &&
                            BytesEqual(File.ReadAllBytes(slotsPath), oldSpots) &&
                            BytesEqual(File.ReadAllBytes(configPath), oldConfig) &&
                            CountBackups(targetRoot) == 0 &&
                            !File.Exists(Path.Combine(targetPlugin, SongDataTransfer.SongsFileName));
            Program.Check(refusedOk,
                "a local file newer than the export is not overwritten without asking: import is refused, names the newer files and changes nothing");

            var accepted = SongDataTransfer.Import(targetPlugin, exportPath, ImportTime, true);
            var backupOk = false;
            var backupFiles = Directory.GetFiles(targetRoot, "*" + SongDataTransfer.ImportSuffix + "*",
                SearchOption.AllDirectories);
            for (var i = 0; i < backupFiles.Length; i++)
            {
                var bytes = File.ReadAllBytes(backupFiles[i]);
                if (BytesEqual(bytes, oldSpots) || BytesEqual(bytes, oldConfig))
                {
                    backupOk = true;
                }
            }

            Program.Check(accepted.Ok && accepted.BackupPaths.Length == 2 && backupOk &&
                          BytesEqual(File.ReadAllBytes(slotsPath), files[SongDataTransfer.LineSpotsFileName]) &&
                          BytesEqual(File.ReadAllBytes(configPath), files[SongDataTransfer.ConfigEntryPath]) &&
                          BytesEqual(File.ReadAllBytes(Path.Combine(targetPlugin, SongDataTransfer.SongsFileName)),
                              files[SongDataTransfer.SongsFileName]),
                "after the user says Yes, import overwrites the newer files, keeps exact backups and restores the rest of the data");
        }

        // ------------------------------------------------------------------ bad exports

        private static void BadExportChecks(string root)
        {
            var sourceRoot = Path.Combine(root, "bad-source");
            var targetRoot = Path.Combine(root, "bad-target");
            var sourcePlugin = PluginFolder(sourceRoot);
            var targetPlugin = PluginFolder(targetRoot);
            Directory.CreateDirectory(sourcePlugin);
            Directory.CreateDirectory(targetPlugin);
            var files = BaseFullFiles();
            foreach (var pair in files)
            {
                WriteFile(PathFor(sourceRoot, pair.Key), pair.Value);
            }

            var goodPath = Path.Combine(root, "good-full.txt");
            string message;
            SongDataTransfer.Export(sourcePlugin, goodPath, Version, ExportTime, out message);
            var goodText = File.ReadAllText(goodPath);

            var keepSpots = Encoding.UTF8.GetBytes("keep local spots\r\n");
            var keepSongs = Encoding.UTF8.GetBytes("keep local songs\r\n");
            var slotsPath = Path.Combine(targetPlugin, SongDataTransfer.LineSpotsFileName);
            var songsPath = Path.Combine(targetPlugin, SongDataTransfer.SongsFileName);
            WriteFile(slotsPath, keepSpots);
            WriteFile(songsPath, keepSongs);

            var halfPath = Path.Combine(root, "half-full.txt");
            File.WriteAllText(halfPath, goodText.Substring(0, goodText.Length / 2));
            var partialPath = Path.Combine(root, "partial-full.txt");
            var endAt = goodText.LastIndexOf(SongDataTransfer.EndMarker, StringComparison.Ordinal);
            File.WriteAllText(partialPath, endAt > 0 ? goodText.Substring(0, endAt) : goodText.Substring(0, 20));
            var corruptPath = Path.Combine(root, "corrupt-full.txt");
            var corruptText = goodText.Replace("entry.0.size=", "entry.0.size=999");
            if (corruptText == goodText)
            {
                corruptText = goodText + "junk\n";
            }

            File.WriteAllText(corruptPath, corruptText);

            var half = SongDataTransfer.Import(targetPlugin, halfPath, ImportTime);
            var partial = SongDataTransfer.Import(targetPlugin, partialPath, ImportTime);
            var corrupt = SongDataTransfer.Import(targetPlugin, corruptPath, ImportTime);
            var unchanged = BytesEqual(File.ReadAllBytes(slotsPath), keepSpots) &&
                            BytesEqual(File.ReadAllBytes(songsPath), keepSongs) &&
                            CountBackups(targetRoot) == 0;
            Program.Check(!half.Ok && !partial.Ok && !corrupt.Ok &&
                          half.Message == SongDataTransfer.BadFileMessage &&
                          partial.Message == SongDataTransfer.BadFileMessage &&
                          corrupt.Message == SongDataTransfer.BadFileMessage &&
                          unchanged,
                "a half-written, partial or corrupt full export is refused with one plain message and leaves every existing file untouched");
        }

        // ------------------------------------------------------------------ missing or extra files

        private static void MissingAndExtraFileChecks(string root)
        {
            // A target missing exported files plus extra unrelated files must import cleanly
            // and leave the extra files alone.
            var sourceRoot = Path.Combine(root, "missing-source");
            var targetRoot = Path.Combine(root, "missing-target");
            var sourcePlugin = PluginFolder(sourceRoot);
            var targetPlugin = PluginFolder(targetRoot);
            Directory.CreateDirectory(sourcePlugin);
            Directory.CreateDirectory(targetPlugin);
            var files = BaseFullFiles();
            files.Remove("prediction/song-a-map-1234abcd.pred");
            foreach (var pair in files)
            {
                WriteFile(PathFor(sourceRoot, pair.Key), pair.Value);
            }

            var extra = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "extra-note.txt", Encoding.UTF8.GetBytes("keep this extra note\n") },
                { "logs/report.txt", Encoding.UTF8.GetBytes("extra report\n") },
                { "Music/extra-song.ogg", new byte[] { 1, 2, 3, 4, 5 } },
                { "lyrics/extra-lyric.lrc", Encoding.UTF8.GetBytes("[00:01.00] extra\n") },
                { "prediction/extra-0000.pred", Encoding.UTF8.GetBytes("extra prediction\n") }
            };
            foreach (var pair in extra)
            {
                WriteFile(PathFor(targetRoot, pair.Key), pair.Value);
            }

            var exportPath = Path.Combine(root, "missing-base.txt");
            string message;
            var exported = SongDataTransfer.Export(sourcePlugin, exportPath, Version, ExportTime, out message);
            var result = SongDataTransfer.Import(targetPlugin, exportPath, ImportTime);
            var restored = true;
            foreach (var pair in files)
            {
                var path = PathFor(targetRoot, pair.Key);
                if (!File.Exists(path) || !BytesEqual(File.ReadAllBytes(path), pair.Value))
                {
                    restored = false;
                }
            }

            var extrasKept = true;
            foreach (var pair in extra)
            {
                var path = PathFor(targetRoot, pair.Key);
                if (!File.Exists(path) || !BytesEqual(File.ReadAllBytes(path), pair.Value))
                {
                    extrasKept = false;
                }
            }

            Program.Check(exported && result.Ok && restored && extrasKept &&
                          result.BackupPaths.Length == 0,
                "missing files in the export and extra files in the target folder do not break import; exported files come back and extra files stay byte-identical");

            // A file missing from the source folder is still a valid export, and an old
            // copy of that file is backed up and removed; another extra file stays.
            var sourceRoot2 = Path.Combine(root, "missing2-source");
            var targetRoot2 = Path.Combine(root, "missing2-target");
            var sourcePlugin2 = PluginFolder(sourceRoot2);
            var targetPlugin2 = PluginFolder(targetRoot2);
            Directory.CreateDirectory(sourcePlugin2);
            Directory.CreateDirectory(targetPlugin2);
            WriteFile(Path.Combine(sourcePlugin2, SongDataTransfer.LineSpotsFileName),
                Encoding.UTF8.GetBytes("# LiftoffLyrics lyric spots v1\nsong|line|surface\n"));
            WriteFile(Path.Combine(sourcePlugin2, "Music", "one.ogg"), new byte[] { 9, 8, 7 });
            var oldSongs = Encoding.UTF8.GetBytes("old songs that the export did not have\n");
            var oldSongsPath = Path.Combine(targetPlugin2, SongDataTransfer.SongsFileName);
            WriteFile(oldSongsPath, oldSongs);
            File.SetLastWriteTimeUtc(oldSongsPath, ExportTime.AddMinutes(-10));
            var extra2Path = Path.Combine(targetPlugin2, "keep-me.txt");
            var extra2 = Encoding.UTF8.GetBytes("extra file stays\n");
            WriteFile(extra2Path, extra2);
            var exportPath2 = Path.Combine(root, "missing2-base.txt");
            var exported2 = SongDataTransfer.Export(sourcePlugin2, exportPath2, Version, ExportTime, out message);
            var result2 = SongDataTransfer.Import(targetPlugin2, exportPath2, ImportTime);
            var backupOldSongs = false;
            var backups2 = Directory.GetFiles(targetRoot2, "*" + SongDataTransfer.ImportSuffix + "*",
                SearchOption.AllDirectories);
            for (var i = 0; i < backups2.Length; i++)
            {
                if (BytesEqual(File.ReadAllBytes(backups2[i]), oldSongs))
                {
                    backupOldSongs = true;
                }
            }

            Program.Check(exported2 && result2.Ok && !File.Exists(oldSongsPath) && backupOldSongs &&
                          BytesEqual(File.ReadAllBytes(extra2Path), extra2) &&
                          BytesEqual(File.ReadAllBytes(Path.Combine(targetPlugin2, "Music", "one.ogg")),
                              new byte[] { 9, 8, 7 }),
                "a source folder with a missing user file still exports and imports, backs up the old file, and leaves extra files alone");
        }

        // ------------------------------------------------------------------ clean start

        private static void CleanStartCheck(string root)
        {
            var gameRoot = Path.Combine(root, "clean-start");
            var plugin = PluginFolder(gameRoot);
            Directory.CreateDirectory(plugin);
            var configPath = SongDataTransfer.ConfigPathFor(plugin);
            var threw = false;
            SettingsFileResult prepared = null;
            SongStore songs = null;
            NudgeFile offsets = null;
            SpotCache spots = null;
            SongLookStore looks = null;
            PredictionCache prediction = null;
            var note = string.Empty;
            try
            {
                prepared = SettingsFileGuard.Prepare(configPath, null);
                songs = new SongStore(Path.Combine(plugin, SongStore.FileName), null);
                offsets = new NudgeFile(Path.Combine(plugin, NudgeFile.FileName), null);
                spots = SpotCache.Load(SpotCache.FilePath(plugin));
                looks = SongLookStore.Load(SongLookStore.FilePath(plugin));
                prediction = PredictionStore.Load(PredictionStore.FilePath(plugin, "song", "map"), out note);
            }
            catch (Exception)
            {
                threw = true;
            }

            var noFiles = CountFiles(gameRoot) == 0 &&
                          !Directory.Exists(Path.Combine(gameRoot, "BepInEx", "config"));
            Program.Check(!threw && prepared != null && prepared.State == SettingsFileState.Missing &&
                          !prepared.NeedsDefaults && string.IsNullOrEmpty(prepared.BackupPath) &&
                          songs != null && songs.Count == 0 &&
                          offsets != null && offsets.Count == 0 &&
                          spots != null && spots.Count == 0 &&
                          looks != null && looks.Count == 0 &&
                          prediction != null && note.Contains("missing") && noFiles,
                "with no user files at all, the settings guard, Songs.txt, LyricOffsets.txt, LineSpots.txt, SongLooks.txt and prediction cache all load clean defaults without a throw and write nothing");
        }

        // ------------------------------------------------------------------ missing backup path

        private static void MissingBackupPathChecks(string root)
        {
            var targetRoot = Path.Combine(root, "gone-backup");
            var plugin = PluginFolder(targetRoot);
            Directory.CreateDirectory(plugin);
            var keepPath = Path.Combine(plugin, SongDataTransfer.SongsFileName);
            var keep = Encoding.UTF8.GetBytes("keep songs while backup path is gone\n");
            WriteFile(keepPath, keep);
            var goneExport = Path.Combine(root, "gone-folder", "removed-backup.txt");
            var missing = SongDataTransfer.Import(plugin, goneExport, ImportTime);
            Program.Check(!missing.Ok && missing.Message == SongDataTransfer.BadFileMessage &&
                          !missing.NeedsNewerConfirmation &&
                          BytesEqual(File.ReadAllBytes(keepPath), keep) &&
                          CountBackups(targetRoot) == 0,
                "an import from a backup path that no longer exists is refused with one plain message, changes nothing and never throws");

            var blocked = Path.Combine(root, "not-a-folder");
            File.WriteAllText(blocked, "file blocks the path");
            var blockedExport = Path.Combine(blocked, "backup.txt");
            string message;
            var failed = SongDataTransfer.Export(plugin, blockedExport, Version, ExportTime, out message);
            Program.Check(!failed && message.Contains("Export data failed") &&
                          BytesEqual(File.ReadAllBytes(keepPath), keep),
                "an export to a backup path that does not exist or cannot be used fails with one plain message and never throws");

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var bridge = Norm(Read("src", "LiftoffLyrics", "ControlBridge.cs"));
            var pluginSource = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var isolated = runtime.IndexOf("SongDataTransfer", StringComparison.Ordinal) < 0 &&
                           bridge.IndexOf("SongDataTransfer", StringComparison.Ordinal) < 0 &&
                           pluginSource.IndexOf("SongDataTransfer", StringComparison.Ordinal) < 0 &&
                           runtime.IndexOf("NewerLocal", StringComparison.Ordinal) < 0 &&
                           bridge.IndexOf("NewerLocal", StringComparison.Ordinal) < 0;
            Program.Check(isolated,
                "the game plugin never reads or writes the data backup path, so the game keeps running whatever happens to that path");
        }

        // ------------------------------------------------------------------ app and docs

        private static void AppAndDocsChecks()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var appSection = controls.Substring(controls.IndexOf("## Control app", StringComparison.Ordinal));
            var dataLine = LineStartingWith(appSection, "- Data backup group:");
            var askIndex = form.IndexOf("if (result.NeedsNewerConfirmation)", StringComparison.Ordinal);
            var retryIndex = form.IndexOf("SongDataTransfer.Import(_pluginFolder, path, DateTime.UtcNow, true)",
                StringComparison.Ordinal);
            var wiringOk = askIndex > 0 && retryIndex > askIndex &&
                           form.Contains("SongDataTransfer.NewerLocalQuestion") &&
                           form.Contains("MessageBoxButtons.YesNo") &&
                           form.Contains("MessageBoxDefaultButton.Button2") &&
                           form.Contains("Import cancelled. The newer files were not changed.") &&
                           form.Contains("Save and restore your data files, folders and settings together.") &&
                           dataLine.Contains("Music") && dataLine.Contains("lyrics") &&
                           dataLine.Contains("LyricOffsets.txt") && dataLine.Contains("Songs.txt") &&
                           dataLine.Contains("config") && dataLine.Contains("prediction") &&
                           dataLine.Contains("newer");
            Program.Check(wiringOk,
                "the companion app asks with No as the safe default before overwriting newer files, and the Data backup docs list every user file");

            var transfer = Norm(Read("src", "LiftoffLyrics.Core", "SongDataTransfer.cs"));
            Program.Check(SongDataTransfer.FormatVersion == 1 && SongDataTransfer.FullFormatVersion == 2 &&
                          SongDataTransfer.LineSpotsFileName == SpotCache.FileName &&
                          SongDataTransfer.SongLooksFileName == SongLookStore.FileName &&
                          SongDataTransfer.SongsFileName == SongStore.FileName &&
                          SongDataTransfer.LyricOffsetsFileName == NudgeFile.FileName &&
                          transfer.Contains("NewerLocalQuestion") &&
                          transfer.IndexOf("Process", StringComparison.Ordinal) < 0 &&
                          transfer.IndexOf("Timer", StringComparison.Ordinal) < 0,
                "data backup keeps the old format 1 reader for old exports, uses format 2 for all user files, and still does no game frame, timer or process work");
        }

        // ------------------------------------------------------------------ helpers

        private static Dictionary<string, byte[]> BaseFullFiles()
        {
            return new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
            {
                { SongDataTransfer.LineSpotsFileName, Encoding.UTF8.GetBytes("# LiftoffLyrics lyric spots v1\nsong|line|surface\n") },
                { SongDataTransfer.SongLooksFileName, Encoding.UTF8.GetBytes("# LiftoffLyrics song looks v1\nsong|Neon|20|0.35\n") },
                { SongDataTransfer.SongsFileName, Encoding.UTF8.GetBytes("song A|tap=0.15\n") },
                { SongDataTransfer.LyricOffsetsFileName, Encoding.UTF8.GetBytes("song A\t0.25\n") },
                { "Music/song.ogg", new byte[] { 1, 2, 3, 4 } },
                { "lyrics/song.lrc", Encoding.UTF8.GetBytes("[00:01.00] line\n") },
                { "prediction/song-a-map-1234abcd.pred", Encoding.UTF8.GetBytes(PredictionStore.Header + "\n") },
                { SongDataTransfer.ConfigEntryPath, Encoding.UTF8.GetBytes("[1 - General]\nSettings version = 1\n") }
            };
        }

        private static string PluginFolder(string gameRoot)
        {
            return Path.Combine(Path.Combine(Path.Combine(gameRoot, "BepInEx"), "plugins"), "LiftoffLyrics");
        }

        private static string PathFor(string gameRoot, string display)
        {
            if (string.Equals(display, SongDataTransfer.ConfigEntryPath, StringComparison.Ordinal))
            {
                return SongDataTransfer.ConfigPathFor(PluginFolder(gameRoot));
            }

            return Path.Combine(PluginFolder(gameRoot),
                display.Replace('/', Path.DirectorySeparatorChar));
        }

        private static void WriteFile(string path, byte[] bytes)
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllBytes(path, bytes);
        }

        private static bool FilesEqual(string gameRoot, Dictionary<string, byte[]> files)
        {
            foreach (var pair in files)
            {
                var path = PathFor(gameRoot, pair.Key);
                if (!File.Exists(path) || !BytesEqual(File.ReadAllBytes(path), pair.Value))
                {
                    return false;
                }
            }

            return true;
        }

        private static int CountFiles(string folder)
        {
            return Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length
                : 0;
        }

        private static int CountBackups(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return 0;
            }

            var count = 0;
            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
            for (var i = 0; i < files.Length; i++)
            {
                if (files[i].IndexOf(SongDataTransfer.ImportSuffix, StringComparison.Ordinal) >= 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static string LineStartingWith(string text, string prefix)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith(prefix, StringComparison.Ordinal))
                {
                    return lines[i];
                }
            }

            return string.Empty;
        }

        private static byte[] WithBom(string text)
        {
            var body = Encoding.UTF8.GetBytes(text);
            var bytes = new byte[body.Length + 3];
            bytes[0] = 0xEF;
            bytes[1] = 0xBB;
            bytes[2] = 0xBF;
            Buffer.BlockCopy(body, 0, bytes, 3, body.Length);
            return bytes;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(parts));
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Temp(string prefix)
        {
            var path = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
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
            catch (Exception)
            {
            }
        }
    }
}
