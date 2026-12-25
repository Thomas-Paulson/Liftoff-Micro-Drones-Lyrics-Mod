using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;
#if PLUGIN_SETTINGS_AVAILABLE
using BepInEx.Configuration;
#endif
using UnityEngine;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 upgrade data safety round. Saved file sets from older builds load
    /// without a crash or reset: old config keys keep their values, new keys get safe
    /// defaults, LineSpots.txt, SongLooks.txt, Songs.txt and LyricOffsets.txt stay
    /// byte-identical, a song with no lyric file stays in the songs list, a newer
    /// version config is left alone with one plain log line, and a missing or broken
    /// file falls back to defaults without wiping the rest.
    /// </summary>
    internal static class UpgradeDataSafetyCheck
    {
        private const string Version = "1.161.45";

        public static void Run()
        {
            Program.Section("1.161.16 upgrade data safety: old config and saved files, newer config left alone, missing and broken files");
            var root = Temp("ll-upgradesafe-");
            try
            {
                OlderSavedSetChecks(root);
                NewerConfigChecks(root);
                MissingAndBrokenChecks(root);
                WiringAndDefaultsChecks();
            }
            finally
            {
                Cleanup(root);
            }

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "upgrade-data-safety-1.161.16.txt"),
                "1.161.16 upgrade data safety checks passed.\n");
        }

        // ------------------------------------------------------------------ older saved set

        private static void OlderSavedSetChecks(string root)
        {
            var setRoot = Path.Combine(root, "old-set");
            var plugin = PluginFolder(setRoot);
            var lyrics = Path.Combine(plugin, "lyrics");
            var music = Path.Combine(plugin, "Music");
            Directory.CreateDirectory(plugin);
            Directory.CreateDirectory(lyrics);
            Directory.CreateDirectory(music);
            var files = WriteOldDataFixture(plugin, lyrics, music);
            var configPath = SongDataTransfer.ConfigPathFor(plugin);
            var oldConfig = OldConfigText();
            WriteFile(configPath, Encoding.UTF8.GetBytes(oldConfig));

            var coreLog = new List<string>();
            var oldPrepared = SettingsFileGuard.Prepare(configPath, coreLog.Add);
            var oldFileOk = (oldPrepared.State == SettingsFileState.Current ||
                             oldPrepared.State == SettingsFileState.OldVersion) &&
                            !oldPrepared.NeedsDefaults && oldPrepared.VersionSeen == 1 &&
                            string.IsNullOrEmpty(oldPrepared.BackupPath) &&
                            File.ReadAllText(configPath) == oldConfig && coreLog.Count == 0;
            Program.Check(oldFileOk,
                "an old config with fewer keys and unknown old keys is accepted as an older file and is not reset or backed up");

#if PLUGIN_SETTINGS_AVAILABLE
            var dataOk = true;
            var detail = string.Empty;
            try
            {
                var config = new ConfigFile(configPath, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(config);
                var prepared = SettingsFileGuard.Prepare(configPath, null);
                var settings = new LiftoffLyrics.Settings(config, plugin);
                var notes = LiftoffLyrics.SettingsCheck.Apply(settings, null);
                string saveError;
                var saved = LiftoffLyrics.SettingsStore.Save(settings, out saveError);
                var savedText = File.Exists(configPath) ? File.ReadAllText(configPath) : string.Empty;
                var kept = (prepared.State == SettingsFileState.Current ||
                            prepared.State == SettingsFileState.OldVersion) && !prepared.NeedsDefaults &&
                           notes != null && notes.Count == 0 && saved && string.IsNullOrEmpty(saveError) &&
                           settings.Quality.Value == "High" && settings.StartPreset.Value == "Off" &&
                           settings.PaintOnStart.Value &&
                           Close(settings.WordHeight.Value, 0.42f) && Close(settings.MaxDistance.Value, 35f) &&
                           settings.Palette.Value == "e6a0ff,79c0ff" && !settings.EmphasisColour.Value &&
                           settings.KeyLater.Value == KeyCode.F12 && settings.KeyStyle.Value == KeyCode.F6 &&
                           settings.KeysMovedToNumberPad.Value;
                var safeDefaults = !settings.RememberSpots.Value && !settings.NextLinePreview.Value &&
                                   !settings.RememberSongLook.Value && !settings.NudgeLine.Value &&
                                   !settings.KeepCentreClear.Value && !settings.QuietWhilePaused.Value &&
                                   !settings.HoldFinishedLines.Value && !settings.GhostLineOn.Value &&
                                   settings.KeyStatusCard.Value == KeyCode.BackQuote;
                var cleanSave = savedText.Contains("Settings version = 1") &&
                                savedText.Contains("Quality (Low, Normal or High) = High") &&
                                savedText.Contains("Word height (m) = 0.42") &&
                                savedText.Contains("Max distance (m) = 35") &&
                                savedText.IndexOf("Old removed key", StringComparison.Ordinal) < 0 &&
                                savedText.IndexOf("Old removed look key", StringComparison.Ordinal) < 0 &&
                                savedText.IndexOf("Removed old binding", StringComparison.Ordinal) < 0 &&
                                savedText.IndexOf("Old section", StringComparison.Ordinal) < 0;
                var again = new ConfigFile(configPath, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(again);
                var reloaded = new LiftoffLyrics.Settings(again, plugin);
                var reloadNotes = LiftoffLyrics.SettingsCheck.Apply(reloaded, null);
                var reloadOk = again != null && reloadNotes != null && reloadNotes.Count == 0 &&
                               reloaded.Quality.Value == "High" && Close(reloaded.WordHeight.Value, 0.42f) &&
                               Close(reloaded.MaxDistance.Value, 35f) &&
                               reloaded.KeyLater.Value == KeyCode.F12 &&
                               reloaded.Palette.Value == "e6a0ff,79c0ff" &&
                               !reloaded.RememberSpots.Value && !reloaded.NextLinePreview.Value &&
                               !reloaded.RememberSongLook.Value && !reloaded.NudgeLine.Value &&
                               !reloaded.KeepCentreClear.Value && !reloaded.QuietWhilePaused.Value &&
                               !reloaded.HoldFinishedLines.Value && !reloaded.GhostLineOn.Value;
                dataOk = kept && safeDefaults && cleanSave && reloadOk;
                if (!dataOk)
                {
                    detail = " [kept=" + kept + " defaults=" + safeDefaults + " clean=" + cleanSave +
                             " reload=" + reloadOk + " notes=" + (notes == null ? -1 : notes.Count) +
                             " saved=" + saved + " err=" + saveError + "]";
                }
            }
            catch (Exception exception)
            {
                dataOk = false;
                detail = " [threw " + exception.GetType().Name + ": " + exception.Message + "]";
            }

            Program.Check(dataOk,
                "an old config with fewer keys, unknown old keys and old sections binds without a crash, keeps every current setting, gives new keys safe defaults, drops only old keys and reopens cleanly" + detail);
#else
            Program.Skip("BepInEx.dll 5.4 is not present; old config binding to current Settings defaults skipped");
#endif

            var bytesOk = BytesEqual(File.ReadAllBytes(Path.Combine(plugin, SongDataTransfer.LineSpotsFileName)),
                                files[SongDataTransfer.LineSpotsFileName]) &&
                          BytesEqual(File.ReadAllBytes(Path.Combine(plugin, SongDataTransfer.SongLooksFileName)),
                                files[SongDataTransfer.SongLooksFileName]) &&
                          BytesEqual(File.ReadAllBytes(Path.Combine(plugin, SongDataTransfer.LyricOffsetsFileName)),
                                files[SongDataTransfer.LyricOffsetsFileName]) &&
                          BytesEqual(File.ReadAllBytes(Path.Combine(plugin, SongDataTransfer.SongsFileName)),
                                files[SongDataTransfer.SongsFileName]);
            var cache = SpotCache.Load(SpotCache.FilePath(plugin));
            var looks = SongLookStore.Load(SongLookStore.FilePath(plugin));
            var offsetNotes = new List<string>();
            var offsets = new NudgeFile(Path.Combine(plugin, NudgeFile.FileName), offsetNotes.Add);
            var songNotes = new List<string>();
            var songs = new SongStore(Path.Combine(plugin, SongStore.FileName), songNotes.Add);
            var alphaKey = TitleClean.Key("Alpha", "First");
            var goneKey = TitleClean.Key("Gone Artist", "No Lyrics Song");
            var goneSong = songs.Get("Gone Artist", "No Lyrics Song");
            var liveKeys = new HashSet<string>(StringComparer.Ordinal) { alphaKey, goneKey };
            var marked = songs.MarkUnusedForMissing(liveKeys);
            var noLyricFile = !File.Exists(Path.Combine(lyrics, "Gone Artist - No Lyrics Song.lrc"));
            var library = new LyricLibrary(lyrics, music);
            var found = library.Refresh().Count;
            Program.Check(bytesOk && cache.Count == 1 && cache.Get(alphaKey) != null &&
                          looks.Count == 2 && looks.Get(alphaKey) != null &&
                          looks.Get(goneKey) != null &&
                          offsetNotes.Count == 0 && offsets.Count == 3 &&
                          Math.Abs(offsets.Get("Alpha", "First") - 0.15) < 1e-9 &&
                          Math.Abs(offsets.Get("Alpha", "First", 200) + 0.40) < 1e-9 &&
                          Math.Abs(offsets.Get("Gone Artist", "No Lyrics Song") - 0.25) < 1e-9 &&
                          songNotes.Count == 0 && songs.Count == 2 &&
                          goneSong.Style == "LED" && !goneSong.Unused &&
                          noLyricFile && found == 1 && marked == 0 &&
                          BytesEqual(File.ReadAllBytes(Path.Combine(plugin, SongDataTransfer.SongsFileName)),
                              files[SongDataTransfer.SongsFileName]),
                "line spots, song looks, offsets and the songs list survive the old-config upgrade byte for byte, and a song whose lyric file is gone stays in the list and is not pruned");
        }

        private static Dictionary<string, byte[]> WriteOldDataFixture(string plugin, string lyrics, string music)
        {
            var alphaKey = TitleClean.Key("Alpha", "First");
            var goneKey = TitleClean.Key("Gone Artist", "No Lyrics Song");
            var spots = Encoding.UTF8.GetBytes(
                SongDataManager.LineSpotsHeader + "\r\n" +
                "song\t" + alphaKey + "\trun_alpha\t2\r\n" +
                SpotLine(0, "Hold") + "\r\n" +
                SpotLine(1, "Now") + "\r\n");
            var looks = Encoding.UTF8.GetBytes(
                SongDataManager.SongLooksHeader + "\r\n" +
                "look\t" + alphaKey + "\tpreset=Large\tscale=0.40\tdistance=60\r\n" +
                "look\t" + goneKey + "\tdistance=75\r\n");
            var offsets = Encoding.UTF8.GetBytes(
                "# Liftoff Lyrics - your timing shift per recording, in seconds.\r\n" +
                NudgeFile.FormatMarker + "\r\n" +
                alphaKey + "\t0.15\r\n" +
                alphaKey + "|200\t-0.40\r\n" +
                goneKey + "\t0.25\r\n");
            var songs = Encoding.UTF8.GetBytes(
                "# Liftoff Lyrics - what you chose for each song.\r\n" +
                SongStore.FormatMarker + "\r\n" +
                alphaKey + "\ttap=0.15\ttaps=2\tstyle=Block\tcolour=ff8a3d\tlocal=on\r\n" +
                goneKey + "\ttap=-0.25\ttaps=1\tstyle=LED\tcolour=79c0ff\tlocal=on\r\n");
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
            {
                { SongDataTransfer.LineSpotsFileName, spots },
                { SongDataTransfer.SongLooksFileName, looks },
                { SongDataTransfer.LyricOffsetsFileName, offsets },
                { SongDataTransfer.SongsFileName, songs }
            };
            foreach (var pair in files)
            {
                WriteFile(Path.Combine(plugin, pair.Key), pair.Value);
            }

            WriteFile(Path.Combine(lyrics, "Alpha - First.lrc"),
                Encoding.UTF8.GetBytes("[00:01.00] Alpha line\r\n"));
            WriteFile(Path.Combine(music, "Alpha - First.ogg"), new byte[] { 1, 2, 3, 4 });
            return files;
        }

        private static string OldConfigText()
        {
            return
                "[1 - General]\r\n" +
                "Settings version = 1\r\n" +
                "Quality (Low, Normal or High) = High\r\n" +
                "Start preset (Small, Medium, Large or Off) = Off\r\n" +
                "Play the song in the Music folder at start = true\r\n" +
                "Old removed key = hello =\r\n" +
                "[2 - Placement]\r\n" +
                "Word height (m) = 0.42\r\n" +
                "Max distance (m) = 35\r\n" +
                "[4 - Look]\r\n" +
                "Line colours = e6a0ff,79c0ff\r\n" +
                "Emphasis colour = false\r\n" +
                "Old removed look key = 99\r\n" +
                "[9 - Keys]\r\n" +
                "Keys moved to the number pad = true\r\n" +
                "Words 100 ms later = F12\r\n" +
                "Word style = F6\r\n" +
                "Removed old binding = F4\r\n" +
                "[Old section]\r\n" +
                "Old option = 7\r\n";
        }

        // ------------------------------------------------------------------ newer config

        private static void NewerConfigChecks(string root)
        {
            var gameRoot = Path.Combine(root, "newer-config");
            var plugin = PluginFolder(gameRoot);
            Directory.CreateDirectory(plugin);
            var configPath = SongDataTransfer.ConfigPathFor(plugin);
            var goodPath = SettingsFileGuard.LastGoodPathFor(configPath);
            var newerText =
                "[1 - General]\r\n" +
                "Settings version = 2\r\n" +
                "Quality (Low, Normal or High) = High\r\n" +
                "Future option = keep me\r\n" +
                "[2 - Placement]\r\n" +
                "Word height (m) = 0.50\r\n";
            var goodText =
                "[1 - General]\r\n" +
                "Settings version = 1\r\n" +
                "Quality (Low, Normal or High) = Normal\r\n";
            WriteFile(configPath, Encoding.UTF8.GetBytes(newerText));
            WriteFile(goodPath, Encoding.UTF8.GetBytes(goodText));

            var log = new List<string>();
            var prepared = SettingsFileGuard.Prepare(configPath, log.Add);
            var backups = Directory.GetFiles(Path.GetDirectoryName(configPath), "*.bad-*").Length +
                          Directory.GetFiles(Path.GetDirectoryName(configPath), "*.old-*").Length;
            var unchanged = BytesEqual(File.ReadAllBytes(configPath), Encoding.UTF8.GetBytes(newerText)) &&
                            BytesEqual(File.ReadAllBytes(goodPath), Encoding.UTF8.GetBytes(goodText));
            var firstLog = log.Count == 1 ? log[0] : string.Empty;
            var resultOk = prepared.State == SettingsFileState.NewerVersion &&
                           prepared.NeedsDefaults && prepared.VersionSeen == 2 &&
                           string.IsNullOrEmpty(prepared.BackupPath) &&
                           prepared.Message.Contains("newer version") &&
                           prepared.Message.Contains("left unchanged") &&
                           unchanged && backups == 0 &&
                           firstLog.Length > 0 && firstLog.Contains("newer version") &&
                           firstLog.Contains("left unchanged");
            Program.Check(resultOk,
                "a config from a newer version is left byte-for-byte alone, no backup is made, and one plain log line says it was left unchanged");

            var againLog = new List<string>();
            var again = SettingsFileGuard.Prepare(configPath, againLog.Add);
            var stillSame = again.State == SettingsFileState.NewerVersion &&
                            againLog.Count == 1 &&
                            BytesEqual(File.ReadAllBytes(configPath), Encoding.UTF8.GetBytes(newerText)) &&
                            Directory.GetFiles(Path.GetDirectoryName(configPath), "*.bad-*").Length == 0 &&
                            Directory.GetFiles(Path.GetDirectoryName(configPath), "*.old-*").Length == 0;
#if PLUGIN_SETTINGS_AVAILABLE
            var sessionError = string.Empty;
            var sessionSaved = false;
            var sessionDefaults = false;
            var sessionPath = Path.Combine(root, "session-" + Guid.NewGuid().ToString("N") + ".cfg");
            try
            {
                var session = new ConfigFile(sessionPath, true);
                LiftoffLyrics.SettingsStore.PrepareInMemory(session);
                var sessionSettings = new LiftoffLyrics.Settings(session, plugin);
                var notes = LiftoffLyrics.SettingsCheck.Apply(sessionSettings, null);
                sessionSaved = LiftoffLyrics.SettingsStore.Save(sessionSettings, out sessionError);
                sessionDefaults = notes != null && notes.Count == 0 &&
                                  sessionSettings.StartPreset.Value == "Medium" &&
                                  !sessionSettings.RememberSpots.Value &&
                                  !sessionSettings.HoldFinishedLines.Value;
            }
            catch (Exception exception)
            {
                sessionError = exception.GetType().Name + ": " + exception.Message;
            }

            var isolated = sessionSaved && string.IsNullOrEmpty(sessionError) && sessionDefaults &&
                           BytesEqual(File.ReadAllBytes(configPath), Encoding.UTF8.GetBytes(newerText)) &&
                           BytesEqual(File.ReadAllBytes(goodPath), Encoding.UTF8.GetBytes(goodText)) &&
                           Directory.GetFiles(Path.GetDirectoryName(configPath), "*.bad-*").Length == 0;
#else
            var isolated = true;
#endif
            Program.Check(stillSame && isolated,
                "starting on defaults for a newer config writes only a separate session file and never changes the newer config or its last-good copy");
        }

        // ------------------------------------------------------------------ missing and broken files

        private static void MissingAndBrokenChecks(string root)
        {
            var missingRoot = Path.Combine(root, "missing-config");
            var missingPlugin = PluginFolder(missingRoot);
            var missingLyrics = Path.Combine(missingPlugin, "lyrics");
            var missingMusic = Path.Combine(missingPlugin, "Music");
            Directory.CreateDirectory(missingPlugin);
            Directory.CreateDirectory(missingLyrics);
            Directory.CreateDirectory(missingMusic);
            var missingFiles = WriteOldDataFixture(missingPlugin, missingLyrics, missingMusic);
            var missingConfig = SongDataTransfer.ConfigPathFor(missingPlugin);
            var missing = SettingsFileGuard.Prepare(missingConfig, null);
            var missingOk = missing.State == SettingsFileState.Missing && !missing.NeedsDefaults &&
                            string.IsNullOrEmpty(missing.BackupPath) &&
                            !Directory.Exists(Path.GetDirectoryName(missingConfig)) &&
                            DataFilesEqual(missingPlugin, missingFiles) &&
                            DataStoresOk(missingPlugin);
            Program.Check(missingOk,
                "a missing config falls back to defaults and leaves the line spots, song looks, offsets and songs list untouched");

            var brokenRoot = Path.Combine(root, "broken-config");
            var brokenPlugin = PluginFolder(brokenRoot);
            var brokenLyrics = Path.Combine(brokenPlugin, "lyrics");
            var brokenMusic = Path.Combine(brokenPlugin, "Music");
            Directory.CreateDirectory(brokenPlugin);
            Directory.CreateDirectory(brokenLyrics);
            Directory.CreateDirectory(brokenMusic);
            var brokenFiles = WriteOldDataFixture(brokenPlugin, brokenLyrics, brokenMusic);
            var brokenConfig = SongDataTransfer.ConfigPathFor(brokenPlugin);
            var corruptText = "[1 - General]\nSettings version = 1\nWord height (m) = 0.35\n[2 - Placement\n";
            WriteFile(brokenConfig, Encoding.UTF8.GetBytes(corruptText));
            var corrupt = SettingsFileGuard.Prepare(brokenConfig, null);
            var corruptBackupKept = !string.IsNullOrEmpty(corrupt.BackupPath) &&
                                    File.Exists(corrupt.BackupPath) &&
                                    File.ReadAllText(corrupt.BackupPath) == corruptText;
            var brokenOk = corrupt.State == SettingsFileState.Corrupt && corrupt.NeedsDefaults &&
                           corruptBackupKept && !File.Exists(brokenConfig) &&
                           DataFilesEqual(brokenPlugin, brokenFiles) && DataStoresOk(brokenPlugin);
            Program.Check(brokenOk,
                "a broken config falls back to defaults with a backup kept and leaves the user data files and their values untouched");

            var targets = new[]
            {
                SongDataTransfer.LineSpotsFileName,
                SongDataTransfer.SongLooksFileName,
                SongDataTransfer.LyricOffsetsFileName,
                SongDataTransfer.SongsFileName
            };
            var brokenDataOk = true;
            var brokenDetail = string.Empty;
            for (var i = 0; i < targets.Length; i++)
            {
                var folder = Path.Combine(root, "broken-data-" + i.ToString(CultureInfo.InvariantCulture));
                var lyrics = Path.Combine(folder, "lyrics");
                var music = Path.Combine(folder, "Music");
                Directory.CreateDirectory(folder);
                Directory.CreateDirectory(lyrics);
                Directory.CreateDirectory(music);
                var valid = WriteOldDataFixture(folder, lyrics, music);
                WriteFile(Path.Combine(folder, targets[i]),
                    Encoding.UTF8.GetBytes("this file is broken and has no tab\n"));

                var otherFilesOk = true;
                for (var j = 0; j < targets.Length; j++)
                {
                    if (j == i)
                    {
                        continue;
                    }

                    var path = Path.Combine(folder, targets[j]);
                    if (!File.Exists(path) || !BytesEqual(File.ReadAllBytes(path), valid[targets[j]]))
                    {
                        otherFilesOk = false;
                    }
                }

                var cache = SpotCache.Load(SpotCache.FilePath(folder));
                var looks = SongLookStore.Load(SongLookStore.FilePath(folder));
                var offsets = new NudgeFile(Path.Combine(folder, NudgeFile.FileName));
                var songs = new SongStore(Path.Combine(folder, SongStore.FileName));
                var brokenDefault = false;
                if (i == 0)
                {
                    brokenDefault = cache.Count == 0 && looks.Count == 2 && offsets.Count == 3 && songs.Count == 2;
                }
                else if (i == 1)
                {
                    brokenDefault = cache.Count == 1 && looks.Count == 0 && offsets.Count == 3 && songs.Count == 2;
                }
                else if (i == 2)
                {
                    brokenDefault = cache.Count == 1 && looks.Count == 2 && offsets.UsedDefault &&
                                    offsets.Count == 0 && songs.Count == 2;
                }
                else
                {
                    brokenDefault = cache.Count == 1 && looks.Count == 2 && offsets.Count == 3 &&
                                    songs.Count == 0 && songs.UsedDefault;
                }

                if (!otherFilesOk || !brokenDefault)
                {
                    brokenDataOk = false;
                    brokenDetail += " [" + targets[i] + ": files=" + otherFilesOk + " default=" + brokenDefault +
                                    " spots=" + cache.Count + " looks=" + looks.Count + " offsets=" + offsets.Count +
                                    " songs=" + songs.Count + "]";
                }
            }

            Program.Check(brokenDataOk,
                "a broken LineSpots.txt, SongLooks.txt, LyricOffsets.txt or Songs.txt falls back to safe defaults without wiping or changing the other files" + brokenDetail);
        }

        private static bool DataFilesEqual(string folder, Dictionary<string, byte[]> files)
        {
            foreach (var pair in files)
            {
                var path = Path.Combine(folder, pair.Key);
                if (!File.Exists(path) || !BytesEqual(File.ReadAllBytes(path), pair.Value))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool DataStoresOk(string folder)
        {
            var cache = SpotCache.Load(SpotCache.FilePath(folder));
            var looks = SongLookStore.Load(SongLookStore.FilePath(folder));
            var offsets = new NudgeFile(Path.Combine(folder, NudgeFile.FileName));
            var songs = new SongStore(Path.Combine(folder, SongStore.FileName));
            return cache.Count == 1 && looks.Count == 2 && offsets.Count == 3 && songs.Count == 2;
        }

        // ------------------------------------------------------------------ wiring and defaults

        private static void WiringAndDefaultsChecks()
        {
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var guard = Norm(Read("src", "LiftoffLyrics.Core", "SettingsFile.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var branch = Between(plugin, "var newerConfig = false;", "else if (prepared.State == SettingsFileState.Missing)");
            var sessionBranch = Between(plugin, "if (newerConfig)", "else");
            var session = Between(plugin, "private Settings LoadSessionDefaults()", "/// <summary>The game calls this too");
            var wiringOk = guard.Contains("NewerVersion") &&
                           guard.Contains("The file was left unchanged; defaults are used for this session.") &&
                           guard.Contains("log(newer.Message);") &&
                           branch.Contains("SettingsFileState.NewerVersion") &&
                           branch.Contains("newerConfig = true;") &&
                           branch.Contains("SettingsLoadNote = \"Settings: \" + prepared.Message;") &&
                           sessionBranch.Contains("settings = LoadSessionDefaults();") &&
                           sessionBranch.IndexOf("Config.Clear()", StringComparison.Ordinal) < 0 &&
                           session.Contains("LiftoffLyrics-session-") &&
                           session.Contains("SettingsStore.PrepareInMemory(fallback)") &&
                           session.Contains("SettingsStore.PrepareInMemory(safe)") &&
                           plugin.Contains("Logger.Warn(SettingsLoadNote);");
            Program.Check(wiringOk,
                "the plugin detects a newer config before any clear or reset, binds defaults in a separate session config, and logs one plain line");

            var defaultsOk = settings.Contains("RememberSpots = config.Bind(style, \"Remember lyric spots\", false,") &&
                             settings.Contains("NextLinePreview = config.Bind(style, \"Next line preview\", false,") &&
                             settings.Contains("RememberSongLook = config.Bind(style, \"Remember song look\", false,") &&
                             settings.Contains("NudgeLine = config.Bind(style, \"Nudge the current line\", false,") &&
                             settings.Contains("KeepCentreClear = config.Bind(style, \"Keep the middle of the view clear\", false,") &&
                             settings.Contains("QuietWhilePaused = config.Bind(style, \"Quiet while paused or in a menu\", false,") &&
                             settings.Contains("HoldFinishedLines = config.Bind(style, \"Hold finished lines a little longer\", false,") &&
                             settings.Contains("GhostLineOn = config.Bind(general, \"Ghost line\", false,") &&
                             LiftoffLyrics.Core.ControlProtocol.AppVersion == Version;
            Program.Check(defaultsOk,
                "no default changed: every new switch stays off and the version is 1.161.45");
        }

        // ------------------------------------------------------------------ helpers

        private static string SpotLine(int line, string text)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "spot\t{0}\t{1}\twall\tWall\t1\t42\t0,0,0\t1,2,3\t0,0,1\t1,0,0\t0,1,0\t0.35\t0.45\t1.15\t4.2\t2.1\t2.3\t0.35",
                line, text);
        }

        private static string PluginFolder(string gameRoot)
        {
            return Path.Combine(Path.Combine(Path.Combine(gameRoot, "BepInEx"), "plugins"), "LiftoffLyrics");
        }

        private static bool Close(float a, float b)
        {
            return Math.Abs(a - b) < 0.0001f;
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

        private static string Between(string text, string start, string end)
        {
            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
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
