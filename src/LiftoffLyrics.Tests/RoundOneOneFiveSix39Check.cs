using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.45 checks: old layout migration, backup limit, write faults, real running
    /// state and last-good config recovery.
    /// </summary>
    internal static class RoundOneOneFiveSix39Check
    {
        public static void Run()
        {
            Program.Section("1.156.45 upgrade, backup, fault, status and last-good checks");
            OldLayoutMigratesOnceWithoutLoss();
            OldCacheNameReadsAndRenamesOnce();
            BackupRuleKeepsNewestFiveAndNeverOverwrites();
            LockedLogFailsFastAndLogsOneLine();
            FailedSaveStatusAndRealRunningState();
            LastGoodConfigRestoresFromHalfWrittenFile();
            HalfWrittenControlFilesDoNotResetSettings();
            InstallDocHasExactStepsAndPaths();
        }

        private static void OldLayoutMigratesOnceWithoutLoss()
        {
            var root = Temp("layout");
            try
            {
                var plugin = Path.Combine(root, "BepInEx", "plugins", "LiftoffLyrics");
                var lyrics = Path.Combine(plugin, "lyrics");
                var music = Path.Combine(plugin, "Music");
                Directory.CreateDirectory(plugin);
                Directory.CreateDirectory(lyrics);
                Directory.CreateDirectory(music);

                var oldCache = Path.Combine(plugin, "Cache");
                var oldSongs = Path.Combine(plugin, "Songs");
                var oldLyrics = Path.Combine(plugin, "Lyrics");
                Directory.CreateDirectory(oldCache);
                Directory.CreateDirectory(oldSongs);
                // Windows paths ignore case, so Lyrics and lyrics are one folder there.
                var sameLyricsFolder = Directory.Exists(oldLyrics);
                if (!sameLyricsFolder)
                {
                    Directory.CreateDirectory(oldLyrics);
                }

                var oldCacheName = "Old Artist - Old Title old name.lrc";
                var oldCachePath = Path.Combine(oldCache, oldCacheName);
                File.WriteAllText(oldCachePath,
                    "[ar:Daft Punk]\n[ti:Get Lucky]\n[ll-source:lrclib]\n[00:01.00]old line\n");
                File.WriteAllText(Path.ChangeExtension(oldCachePath, ".emph.json"), "{\"old\":true}");
                File.WriteAllText(Path.ChangeExtension(oldCachePath, ".emph.txt"), "old emph text");

                File.WriteAllText(Path.Combine(oldSongs, "song.ogg"), "audio-one");
                File.WriteAllText(Path.Combine(oldSongs, "same.ogg"), "same-audio");
                File.WriteAllText(Path.Combine(music, "same.ogg"), "same-audio");
                File.WriteAllText(Path.Combine(music, "kept.ogg"), "music-kept");

                if (!sameLyricsFolder)
                {
                    File.WriteAllText(Path.Combine(oldLyrics, "keep.lrc"), "old lyric");
                }

                File.WriteAllText(Path.Combine(lyrics, "keep.lrc"), "new lyric");
                File.WriteAllText(Path.Combine(sameLyricsFolder ? lyrics : oldLyrics, "fresh.lrc"),
                    "[00:01.00]fresh old lyric");

                var offsets = Path.Combine(plugin, "LyricOffsets.txt");
                var songs = Path.Combine(plugin, "Songs.txt");
                var oldLog = Path.Combine(plugin, "logs", "old.log");
                var oldControl = Path.Combine(plugin, "control", "status.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(oldLog));
                Directory.CreateDirectory(Path.GetDirectoryName(oldControl));
                File.WriteAllText(offsets, "offset data");
                File.WriteAllText(songs, "songs data");
                File.WriteAllText(oldLog, "old log data");
                File.WriteAllText(oldControl, "old control data");
                var config = Path.Combine(root, "BepInEx", "config", "com.freebuff.liftofflyrics.cfg");
                Directory.CreateDirectory(Path.GetDirectoryName(config));
                File.WriteAllText(config, "config data");

                var result = LegacyLayout.Migrate(plugin, lyrics, lyrics, music);
                var newCache = LyricCache.PathFor(lyrics, "Daft Punk", "Get Lucky");
                var sameCount = Directory.GetFiles(music, "same.ogg").Length;

                Program.Check(result.Changed && result.FilesMoved >= 4 && result.CachesRenamed == 1 &&
                              result.EmphasisRenamed == 2 &&
                              File.Exists(newCache) &&
                              !File.Exists(oldCachePath) &&
                              !File.Exists(Path.ChangeExtension(oldCachePath, ".emph.json")) &&
                              File.Exists(EmphasisFile.JsonPathFor(newCache)) &&
                              File.Exists(EmphasisFile.TxtPathFor(newCache)) &&
                              File.Exists(Path.Combine(music, "song.ogg")) &&
                              File.Exists(Path.Combine(music, "kept.ogg")) &&
                              sameCount == 1 &&
                              !Directory.Exists(oldSongs) && !Directory.Exists(oldCache) &&
                              (sameLyricsFolder || !Directory.Exists(oldLyrics)) &&
                              File.Exists(Path.Combine(lyrics, "fresh.lrc")) &&
                              File.Exists(Path.Combine(lyrics, "keep.lrc")) &&
                              (sameLyricsFolder ||
                               (File.Exists(Path.Combine(lyrics, "keep.legacy-2.lrc")) &&
                                File.ReadAllText(Path.Combine(lyrics, "keep.legacy-2.lrc")) == "old lyric")) &&
                              File.ReadAllText(Path.Combine(lyrics, "keep.lrc")) == "new lyric",
                    "old Cache, Songs and Lyrics folders move into the current folders; old cache and .emph names are renamed once; music is not duplicated and different lyrics are both kept");

                Program.Check(File.ReadAllText(offsets) == "offset data" &&
                              File.ReadAllText(songs) == "songs data" &&
                              File.ReadAllText(oldLog) == "old log data" &&
                              File.ReadAllText(oldControl) == "old control data" &&
                              File.ReadAllText(config) == "config data",
                    "old LyricOffsets.txt, Songs.txt, logs, control and BepInEx config stay untouched");

                var second = LegacyLayout.Migrate(plugin, lyrics, lyrics, music);
                Program.Check(!second.Changed &&
                              Directory.GetFiles(music, "same.ogg").Length == 1 &&
                              (sameLyricsFolder || File.Exists(Path.Combine(lyrics, "keep.legacy-2.lrc"))) &&
                              !File.Exists(Path.Combine(lyrics, "keep.legacy-3.lrc")),
                    "a second start does nothing: migration runs once and makes no duplicate files");

                var install = Read("Install.ps1");
                Program.Check(InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\Cache\\a.lrc") &&
                              InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\Songs\\a.ogg") &&
                              InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\Lyrics\\a.lrc") &&
                              install.Contains("foreach ($oldDirName in @('Cache', 'Lyrics'))") &&
                              install.Contains("$oldSongsDir = Join-Path $gameRoot (Join-Path $pluginRel 'Songs')") &&
                              install.Contains("foreach ($name in @('cache', 'songs'))"),
                    "installer protects the old folders and counts their files so example.lrc is not added over an old library");

                var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
                Program.Check(runtime.Contains("MigrateLegacyLayout();") &&
                              runtime.IndexOf("MigrateLegacyLayout();", StringComparison.Ordinal) <
                              runtime.IndexOf("InitHolder();", StringComparison.Ordinal) &&
                              runtime.Contains("LegacyLayout.Migrate(_plugin.PluginFolder") &&
                              runtime.Contains("SafeLogWarning(result.Message)"),
                    "startup migrates the old layout before the library and logs one plain line");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void OldCacheNameReadsAndRenamesOnce()
        {
            var root = Temp("oldcache");
            try
            {
                var folder = Path.Combine(root, "lyrics");
                Directory.CreateDirectory(folder);
                var oldPath = Path.Combine(folder, "Daft Punk - Get Lucky (old-cache-name).lrc");
                var text = "[ar:Daft Punk]\n[ti:Get Lucky]\n[ll-source:lrclib]\n[00:01.00]old cache line\n";
                File.WriteAllText(oldPath, text);
                File.WriteAllText(Path.ChangeExtension(oldPath, ".emph.json"), "{\"old\":1}");
                var canonical = LyricCache.PathFor(folder, "Daft Punk", "Get Lucky");

                var read = LyricCache.Read(folder, "Daft Punk", "Get Lucky");
                Program.Check(read == text && File.Exists(canonical) && !File.Exists(oldPath) &&
                              File.Exists(EmphasisFile.JsonPathFor(canonical)) &&
                              !File.Exists(Path.ChangeExtension(oldPath, ".emph.json")),
                    "a lookup for an old cache name moves the lyric and its .emph file to the current name and returns the text");
                Program.Check(LyricCache.Read(folder, "Daft Punk", "Get Lucky") == text &&
                              Directory.GetFiles(folder, "*.lrc").Length == 1,
                    "a second lookup uses the current name and does not duplicate the cache file");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void BackupRuleKeepsNewestFiveAndNeverOverwrites()
        {
            var when = new DateTime(2026, 12, 20, 14, 5, 6, DateTimeKind.Utc);
            var names = new List<string>();
            for (var day = 10; day <= 20; day++)
            {
                names.Add(InstallerRules.BackupFolderName(new DateTime(2026, 12, day, 9, 0, 0), 1));
            }

            names.Add(InstallerRules.BackupFolderName(when, 1));
            names.Add(InstallerRules.BackupFolderName(when, 2));
            names.Add(InstallerRules.BackupFolderName(when, 10));
            names.Add("LiftoffLyrics-backup-not-a-date");
            var all = names.ToArray();
            var remove = InstallerRules.OldBackupsToRemove(all, InstallerRules.BackupKeepCount,
                "LiftoffLyrics-backup-20261220-140506-10");

            Program.Check(InstallerRules.BackupKeepCount == 5 &&
                          InstallerRules.BackupFolderName(when, 1) == "LiftoffLyrics-backup-20261220-140506" &&
                          InstallerRules.BackupFolderName(when, 2) == "LiftoffLyrics-backup-20261220-140506-2" &&
                          InstallerRules.BackupFolderName(when, 1) != InstallerRules.BackupFolderName(when, 2),
                "same-day backup names get a different suffix so an earlier backup is never overwritten");

            Program.Check(remove.Length == all.Length - 1 - InstallerRules.BackupKeepCount &&
                          Array.IndexOf(remove, "LiftoffLyrics-backup-20261220-140506-10") < 0 &&
                          Array.IndexOf(remove, "LiftoffLyrics-backup-20261220-140506-2") < 0 &&
                          Array.IndexOf(remove, "LiftoffLyrics-backup-20261220-140506") < 0 &&
                          Array.IndexOf(remove, "LiftoffLyrics-backup-20261219-090000") < 0 &&
                          Array.IndexOf(remove, "LiftoffLyrics-backup-20261210-090000") >= 0 &&
                          Array.IndexOf(remove, "LiftoffLyrics-backup-not-a-date") < 0,
                "backup cleanup removes only older valid backups, keeps the newest five, and leaves unknown folders alone");

            var clockBack = new[]
            {
                "LiftoffLyrics-backup-20261220-100000",
                "LiftoffLyrics-backup-20261220-110000",
                "LiftoffLyrics-backup-20261220-120000",
                "LiftoffLyrics-backup-20261220-130000",
                "LiftoffLyrics-backup-20261220-140000",
                "LiftoffLyrics-backup-20261220-150000",
                "LiftoffLyrics-backup-20261201-090000"
            };
            var backRemove = InstallerRules.OldBackupsToRemove(clockBack, 5,
                "LiftoffLyrics-backup-20261201-090000");
            Program.Check(Array.IndexOf(backRemove, "LiftoffLyrics-backup-20261201-090000") < 0 &&
                          backRemove.Length == 2 &&
                          Array.IndexOf(backRemove, "LiftoffLyrics-backup-20261220-150000") < 0,
                "the backup made by the current run is always kept even when the clock moved back");

            var install = Norm(Read("Install.ps1"));
            Program.Check(install.Contains("while (Test-Path -LiteralPath $backupDir)") &&
                          install.Contains("$suffix++") &&
                          install.Contains("$backupKeepCount = 5") &&
                          install.Contains("Remove-Item -LiteralPath $candidate.FullName -Recurse -Force") &&
                          install.Contains("Write-Pass \"Old backups\"") &&
                          install.IndexOf("Write-Pass \"Old backups\"", StringComparison.Ordinal) >
                          install.IndexOf("Write-Pass \"Verify\"", StringComparison.Ordinal),
                "installer never reuses an existing backup folder and prunes old backups only after Verify passes");
        }

        private static void LockedLogFailsFastAndLogsOneLine()
        {
            var root = Temp("log");
            try
            {
                var path = Path.Combine(root, "logs", "LiftoffLyrics.log");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines = new List<string>();
                var log = new RotatingLogFile(path, 1024 * 1024);
                log.OnError = delegate(string line) { lines.Add(line); };

                var held = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
                try
                {
                    var watch = Stopwatch.StartNew();
                    var first = log.Write("first line");
                    var second = log.Write("second line");
                    watch.Stop();
                    Program.Check(!first && !second && watch.ElapsedMilliseconds < 1500 &&
                                  lines.Count == 1 &&
                                  lines[0].Contains("Log file could not be written") &&
                                  lines[0].Contains("the game keeps running") &&
                                  !string.IsNullOrEmpty(log.LastError),
                        "a locked log file fails fast, does not stall, and writes one plain error line for the whole failure run");
                }
                finally
                {
                    held.Dispose();
                }

                var after = log.Write("third line");
                Program.Check(after && lines.Count == 1 && File.ReadAllText(path).Contains("third line"),
                    "after the lock is released the log writes again");

                using (var heldAgain = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    log.Write("fourth line");
                    log.Write("fifth line");
                }

                Program.Check(lines.Count == 2,
                    "a new lock after a good write logs one new plain line, not a flood");

                var modLog = Norm(Read("src/LiftoffLyrics/ModLog.cs"));
                Program.Check(modLog.Contains("_file.OnError = delegate(string line)") &&
                              modLog.Contains("log.Log(LogLevel.Warning, WithPrefix(line))") &&
                              modLog.Contains("BackgroundFileWriter.OnError = delegate(string line)") &&
                              Norm(Read("src/LiftoffLyrics.Core/BackgroundFileWriter.cs")).Contains("public static void ReportError(string error)") &&
                              Norm(Read("src/LiftoffLyrics.Core/OnlineLyrics.cs")).Contains("BackgroundFileWriter.ReportError") &&
                              Read("src/LiftoffLyrics/Plugin.cs").Contains("SettingsStore.Save(settings, out saveError)") &&
                              Norm(Read("src/LiftoffLyrics/ControlBridge.cs")).Contains("StatusWriterLoop") &&
                              Norm(Read("src/LiftoffLyrics/ControlBridge.cs")).Contains("ReportStatusError"),
                    "a locked log file also leaves one line in the BepInEx log; read-only config and control failures stay non-fatal");

                var failedRoot = Path.Combine(root, "file-as-folder");
                File.WriteAllText(failedRoot, "not a folder");
                var badConfig = Path.Combine(failedRoot, "config.cfg");
                var watch2 = Stopwatch.StartNew();
                var coreRead = FileResilience.WriteAtomicShared(badConfig, "x", out var writeError);
                watch2.Stop();
                Program.Check(!coreRead && !string.IsNullOrEmpty(writeError) && watch2.ElapsedMilliseconds < 1500,
                    "a failed config write returns a plain error quickly instead of throwing");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void FailedSaveStatusAndRealRunningState()
        {
            var status = new ControlStatus
            {
                Version = "1.156.45",
                UpdatedUnix = 1000,
                Song = "Demo",
                SettingsSaved = false,
                SettingsError = "disk full"
            };
            var text = ControlProtocol.FormatStatus(status);
            ControlStatus parsed;
            string problem;
            var ok = ControlProtocol.TryParseStatus(text, out parsed, out problem);
            Program.Check(ok && text.Contains("settings_saved=off") &&
                          text.Contains("settings_error=disk full") &&
                          !parsed.SettingsSaved && parsed.SettingsError == "disk full",
                "status carries a failed setting save and its error to the app");

            var saved = new ControlStatus { Version = "1.156.45", UpdatedUnix = 1000 };
            var savedText = ControlProtocol.FormatStatus(saved);
            ControlStatus oldParsed;
            Program.Check(ControlProtocol.TryParseStatus(savedText, out oldParsed, out problem) &&
                          oldParsed.SettingsSaved && !savedText.Contains("settings_saved="),
                "saved status text stays unchanged and an older status file without the new key is treated as saved");

            var form = Norm(Read("app/LiftoffLyricsControl/MainForm.cs"));
            Program.Check(form.Contains("var gameRunning = IsGameProcessRunning();") &&
                          form.Contains("if (!gameRunning)") &&
                          form.Contains("ShowNotConnected(false);") &&
                          form.Contains("Game is not running; the status file is left from the last session.") &&
                          form.Contains("if (gameRunning && _connected && _lastStatus != null") &&
                          form.Contains("if (!IsGameProcessRunning())") &&
                          form.Contains("if (!status.SettingsSaved)") &&
                          form.Contains("\"Setting not saved: \"") &&
                          form.Contains("if (_statusErrorText.Length == 0)"),
                "the app checks the game process on every poll, drops a stale running state, and shows a failed setting save until the next status");

            var runtime = Norm(Read("src/LiftoffLyrics/LyricRuntime.cs"));
            Program.Check(runtime.Contains("_settingsSaved = false;") &&
                          runtime.Contains("_settingsSaveError = string.IsNullOrEmpty(error)") &&
                          runtime.Contains("status.SettingsSaved = _settingsSaved;") &&
                          runtime.Contains("status.SettingsError = _settingsSaveError;") &&
                          runtime.Contains("Setting not saved: "),
                "the mod marks a failed config write and reports it in status instead of claiming it was saved");
        }

        private static void LastGoodConfigRestoresFromHalfWrittenFile()
        {
            var root = Temp("lastgood");
            try
            {
                var path = Path.Combine(root, "com.freebuff.liftofflyrics.cfg");
                var goodText = "[1 - General]\nSettings version = 1\nChosen style = Neon\n";
                var goodPath = SettingsFileGuard.LastGoodPathFor(path);
                Program.Check(goodPath == path + ".good", "the last-good file sits next to the config with a .good suffix");
                File.WriteAllText(goodPath, goodText);
                File.WriteAllText(path, "half written line without equals\n");

                var log = new List<string>();
                var prepared = SettingsFileGuard.Prepare(path, delegate(string line) { log.Add(line); });
                var bad = Directory.GetFiles(root, "*.bad-*");
                Program.Check(prepared.State == SettingsFileState.Current &&
                              !prepared.NeedsDefaults &&
                              prepared.RestoredFromLastGood &&
                              File.ReadAllText(path) == goodText &&
                              bad.Length == 1 &&
                              File.ReadAllText(bad[0]).Contains("half written line") &&
                              log.Count == 1 &&
                              log[0].Contains("last good settings file") &&
                              log[0].Contains("damaged file is kept") &&
                              prepared.Message.Contains("last good settings file"),
                    "a half-written config is replaced by the last good file, the bad file is backed up once, and one plain log line says so");

                File.WriteAllText(path, string.Empty);
                var emptied = SettingsFileGuard.Prepare(path, null);
                Program.Check(emptied.RestoredFromLastGood && File.ReadAllText(path) == goodText &&
                              Directory.GetFiles(root, "*.bad-*").Length == 2,
                    "an empty half-written config also restores the last good file");

                var plain = Path.Combine(root, "no-good.cfg");
                File.WriteAllText(plain, "broken without equals\n");
                var fallback = SettingsFileGuard.Prepare(plain, null);
                Program.Check(fallback.State == SettingsFileState.Corrupt &&
                              fallback.NeedsDefaults &&
                              !fallback.RestoredFromLastGood &&
                              !File.Exists(plain) &&
                              Directory.GetFiles(root, "no-good.cfg.bad-*").Length == 1,
                    "without a last-good copy the old damaged-file backup and defaults rule still works");

                var store = Norm(Read("src/LiftoffLyrics/SettingsStore.cs"));
                var plugin = Norm(Read("src/LiftoffLyrics/Plugin.cs"));
                Program.Check(store.Contains("SettingsFileGuard.LastGoodPathFor(path)") &&
                              store.Contains("FileResilience.WriteAtomicShared(goodPath, text, out goodError)") &&
                              store.Contains("the last good settings copy could not be saved") &&
                              plugin.Contains("prepared.RestoredFromLastGood") &&
                              plugin.Contains("Config.Reload();") &&
                              plugin.Contains("SettingsLoadNote = \"Settings: \" + prepared.Message;"),
                    "every good save also writes the last-good copy; startup reloads it and logs the restored message");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void HalfWrittenControlFilesDoNotResetSettings()
        {
            var root = Temp("controlhalf");
            try
            {
                var commandText = "protocol=2\naction=set\nkey=ghost_line\nvalue=off\n";
                ControlCommand command;
                string problem;
                var complete = ControlProtocol.TryParseCommand(commandText, out command, out problem);
                var cut = ControlProtocol.TryParseCommand(commandText.Substring(0, commandText.Length - 6),
                    out command, out problem);
                Program.Check(complete && !cut && !string.IsNullOrEmpty(problem),
                    "a half-written command file is rejected and changes no setting");

                var statusPath = Path.Combine(root, ControlProtocol.StatusFileName);
                var fullStatus = ControlProtocol.FormatStatus(new ControlStatus
                {
                    Version = "1.156.45",
                    UpdatedUnix = 2000,
                    Song = "Demo",
                    GhostLine = true
                });
                File.WriteAllText(statusPath, fullStatus);
                var fresh = ControlStatusReader.Read(statusPath, 2000.5);
                File.WriteAllText(statusPath, fullStatus.Substring(0, fullStatus.Length / 2));
                var half = ControlStatusReader.Read(statusPath, 2000.5);
                Program.Check(fresh != null && fresh.State == ControlStatusReadState.Ok &&
                              half != null && half.State == ControlStatusReadState.Invalid,
                    "a complete control status reads normally and a half-written status is reported invalid, not applied");

                var form = Norm(Read("app/LiftoffLyricsControl/MainForm.cs"));
                var bridge = Norm(Read("src/LiftoffLyrics/ControlBridge.cs"));
                Program.Check(form.Contains("case ControlStatusReadState.Invalid:") &&
                              form.Contains("Status file is corrupt: ") &&
                              form.Contains("KeepCurrentOrStale(now);") &&
                              bridge.Contains("if (!ControlProtocol.TryParseCommand(raw, out command, out problem))") &&
                              bridge.Contains("NoteInvalidCommand(problem, note);") &&
                              bridge.Contains("DeleteOldInvalid(path);") &&
                              bridge.Contains("BackupBad(_statusPath)"),
                    "the app keeps the last good display and the mod ignores a half-written command, with one logged error line");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void InstallDocHasExactStepsAndPaths()
        {
            var path = "INSTALL_1.161.63.md";
            if (!File.Exists(path))
            {
                Program.Check(false, "INSTALL_1.161.63.md exists");
                return;
            }

            var doc = Read(path);
            Program.Check(doc.Contains("1.161.63") &&
                          doc.Contains("BepInEx\\plugins\\LiftoffLyrics") &&
                          doc.Contains("BepInEx\\config\\com.freebuff.liftofflyrics.cfg") &&
                          doc.Contains("%APPDATA%\\LiftoffLyrics\\groq.key") &&
                          doc.Contains("INSTALL.bat") &&
                          doc.Contains("Verify.bat") &&
                          doc.Contains("LiftoffLyricsControl.exe") &&
                          doc.Contains("newest 5") &&
                          doc.Contains("The game does not show the mod") &&
                          doc.Contains("BepInEx\\LogOutput.log") &&
                          doc.Contains("BepInEx 5.4.23.3") &&
                          doc.Contains("LyricOffsets.txt") &&
                          doc.Contains("Songs.txt") &&
                          doc.Contains("Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs` and `control`"),
                "INSTALL_1.161.63.md gives exact paths, step-by-step install and upgrade, the backup rule and what to do when the mod does not show");
        }

        private static string Read(string relative)
        {
            return File.ReadAllText(Path.Combine(FindRoot(), relative));
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n");
        }

        private static string FindRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "LiftoffLyrics.sln")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }

            return Directory.GetCurrentDirectory();
        }

        private static string Temp(string name)
        {
            var dir = Path.Combine(Path.GetTempPath(), "ll-15639-" + name + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void Cleanup(string dir)
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
