using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
#if PLUGIN_SETTINGS_AVAILABLE
using BepInEx.Configuration;
#endif
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 66 probe: files written by a newer build of the mod. A settings file or a
    /// SongLooks entry can hold keys this build does not know. The known values must load,
    /// play must work, an unknown value must never be shown or logged as a real setting,
    /// and a later save must keep the unknown keys.
    /// </summary>
    internal static class RoundSixtySixNewerFilesCheck
    {
        public static void Run()
        {
            Program.Section("round 66 files written by a newer build");
            var root = Path.Combine(Path.GetTempPath(), "ll-round66-newer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
#if PLUGIN_SETTINGS_AVAILABLE
                SettingsNewerChecks(root);
                SettingsLowerAndMissingChecks(root);
#else
                Program.Skip("BepInEx.dll 5.4 is not present; real newer-settings binding checks skipped");
#endif
                SongLooksNewerChecks(root);
                SongLooksVersionChecks(root);
                SongLooksUnknownValueNotLoggedChecks(root);
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

#if PLUGIN_SETTINGS_AVAILABLE
        private static void SettingsNewerChecks(string root)
        {
            var dir = Path.Combine(root, "newer-settings");
            Directory.CreateDirectory(dir);
            var configPath = Path.Combine(dir, "com.freebuff.liftofflyrics.cfg");
            var goodPath = SettingsFileGuard.LastGoodPathFor(configPath);

            // A full settings file from this build, all known keys present, then marked as
            // version 2 with extra keys a newer build could have added.
            var basePath = Path.Combine(dir, "base.cfg");
            var baseConfig = new ConfigFile(basePath, false);
            LiftoffLyrics.SettingsStore.PrepareInMemory(baseConfig);
            var baseSettings = new LiftoffLyrics.Settings(baseConfig, dir);
            var baseText = LiftoffLyrics.SettingsStore.Serialize(baseConfig);
            File.Delete(basePath);
            var newerText = baseText.Replace("Settings version = 1", "Settings version = 2") +
                "[8 - Future]\n" +
                "Future slider = 99\n" +
                "Future switch = true\n" +
                "Unknown number = ULTRA_SECRET_FUTURE\n";
            File.WriteAllText(configPath, newerText, new UTF8Encoding(false));
            var newerBytes = Encoding.UTF8.GetBytes(newerText);
            var goodText = "good copy from the newer build\n";
            File.WriteAllText(goodPath, goodText, new UTF8Encoding(false));

            var log = new List<string>();
            var prepared = SettingsFileGuard.Prepare(configPath, log.Add);
            var unchanged = BytesEqual(File.ReadAllBytes(configPath), newerBytes);
            var goodUnchanged = File.ReadAllText(goodPath) == goodText;
            var noBackups = Directory.GetFiles(dir, "*.bad-*").Length == 0 &&
                            Directory.GetFiles(dir, "*.old-*").Length == 0;
            var logText = string.Join("\n", log.ToArray());
            var noSecretInLog = !logText.Contains("ULTRA_SECRET_FUTURE") &&
                                !logText.Contains("Future slider") &&
                                !logText.Contains("Future switch");
            Program.Check(prepared.State == SettingsFileState.NewerVersion &&
                          prepared.NeedsDefaults && prepared.VersionSeen == 2 &&
                          unchanged && goodUnchanged && noBackups &&
                          log.Count == 1 && logText.Contains("newer version") &&
                          logText.Contains("left unchanged") && noSecretInLog &&
                          string.IsNullOrEmpty(prepared.ValueNote),
                "a newer settings file with every known key and extra unknown keys is left byte-for-byte alone, makes no backup, and logs no unknown value " +
                "(state " + prepared.State + ", version " + prepared.VersionSeen + ", unchanged " + unchanged +
                ", good unchanged " + goodUnchanged + ", log lines " + log.Count +
                ", no secret " + noSecretInLog + ", note '" + prepared.ValueNote + "')");

            // Same flow as Plugin.LoadSettingsSafe for a newer file: bind this session's
            // own values in a separate session file, check, save, and never write the
            // newer file. The unknown keys must still be in the newer file.
            string sessionError;
            var sessionSaved = false;
            var sessionNotes = new List<string>();
            var sessionOk = false;
            var sessionPath = Path.Combine(dir, "session.cfg");
            try
            {
                var session = new ConfigFile(sessionPath, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(session);
                var sessionSettings = new LiftoffLyrics.Settings(session, dir);
                sessionNotes = LiftoffLyrics.SettingsCheck.Apply(sessionSettings, null);
                sessionSaved = LiftoffLyrics.SettingsStore.Save(sessionSettings, out sessionError);
                sessionOk = sessionSaved && sessionNotes.Count == 0 &&
                            sessionSettings.SettingsVersion.Value == SettingsFileGuard.CurrentVersion &&
                            sessionSettings.StartPreset.Value == "Medium" &&
                            Math.Abs(sessionSettings.WordHeight.Value - 0.35f) < 0.0001f;
            }
            catch (Exception exception)
            {
                sessionError = exception.GetType().Name + ": " + exception.Message;
            }

            var stillUnchanged = BytesEqual(File.ReadAllBytes(configPath), newerBytes);
            var stillGood = File.ReadAllText(goodPath) == goodText;
            Program.Check(sessionOk && stillUnchanged && stillGood,
                "a newer settings file works normally on this build's own values in a separate session file, and a save keeps its unknown keys untouched " +
                "(saved " + sessionSaved + ", notes " + sessionNotes.Count +
                ", newer unchanged " + stillUnchanged + ", good unchanged " + stillGood +
                (sessionOk ? string.Empty : ", error " + sessionError) + ")");
        }

        private static void SettingsLowerAndMissingChecks(string root)
        {
            var dir = Path.Combine(root, "lower-settings");
            Directory.CreateDirectory(dir);
            var cases = new[]
            {
                new[] { "lower", "[1 - General]\nSettings version = 0\nUnknown number = ULTRA_LOWER_SECRET\n[2 - Placement]\nWord height (m) = 0.40\n" },
                new[] { "missing", "[1 - General]\nUnknown number = ULTRA_MISSING_SECRET\n[2 - Placement]\nWord height (m) = 0.40\n" }
            };
            var allOk = true;
            var detail = string.Empty;
            for (var i = 0; i < cases.Length; i++)
            {
                var caseDir = Path.Combine(dir, cases[i][0]);
                Directory.CreateDirectory(caseDir);
                var path = Path.Combine(caseDir, "com.freebuff.liftofflyrics.cfg");
                File.WriteAllText(path, cases[i][1], new UTF8Encoding(false));
                var log = new List<string>();
                try
                {
                    var prepared = SettingsFileGuard.Prepare(path, log.Add);
                    var config = new ConfigFile(path, false);
                    LiftoffLyrics.SettingsStore.PrepareInMemory(config);
                    var settings = new LiftoffLyrics.Settings(config, caseDir);
                    var notes = LiftoffLyrics.SettingsCheck.Apply(settings, null);
                    var logs = string.Join("\n", log.ToArray());
                    var ok = prepared.State == SettingsFileState.OldVersion &&
                             !prepared.NeedsDefaults &&
                             string.IsNullOrEmpty(prepared.BackupPath) &&
                             notes != null && notes.Count == 0 &&
                             !logs.Contains("ULTRA_LOWER_SECRET") &&
                             !logs.Contains("ULTRA_MISSING_SECRET") &&
                             !prepared.Message.Contains("ULTRA_LOWER_SECRET") &&
                             !prepared.Message.Contains("ULTRA_MISSING_SECRET") &&
                             Math.Abs(settings.WordHeight.Value - 0.40f) < 0.0001f &&
                             settings.StartPreset.Value == "Medium" &&
                             settings.MaxVisibleWords.Value == 12;
                    allOk = allOk && ok;
                    if (!ok)
                    {
                        detail += " [" + cases[i][0] + ": state=" + prepared.State + " needs=" +
                                  prepared.NeedsDefaults + " notes=" + (notes == null ? -1 : notes.Count) +
                                  " height=" + settings.WordHeight.Value + " preset=" + settings.StartPreset.Value + " words=" + settings.MaxVisibleWords.Value + "]";
                    }
                }
                catch (Exception exception)
                {
                    allOk = false;
                    detail += " [" + cases[i][0] + " threw " + exception.GetType().Name + "]";
                }
            }

            Program.Check(allOk,
                "a lower or missing settings version loads without a crash, gives missing keys their plain defaults, keeps a known value, and never logs the unknown key's value" + detail);
        }
#endif

        private static void SongLooksNewerChecks(string root)
        {
            var dir = Path.Combine(root, "newer-looks");
            Directory.CreateDirectory(dir);
            var path = SongLookStore.FilePath(dir);
            var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
            var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
            var text = SongLookStore.Header + "\n" +
                       "look\t" + keyA + "\tpreset=Large\tscale=0.40\tdistance=60\tfutureflag=ULTRA_LOOK_SECRET\tfuturelevel=9\n" +
                       "look\t" + keyB + "\tpreset=Small\tfutureb=keep-me\n";
            File.WriteAllText(path, text, new UTF8Encoding(false));

            var loaded = SongLookStore.Load(path);
            var a = loaded.Get(keyA);
            var b = loaded.Get(keyB);
            var knownOk = loaded.Count == 2 && a != null && b != null &&
                          a.Preset == "Large" && a.HasScale &&
                          Math.Abs(a.Scale - 0.40) < 0.001 && a.HasDistance &&
                          Math.Abs(a.Distance - 60.0) < 0.001 &&
                          b.Preset == "Small";
            Program.Check(knownOk,
                "a newer SongLooks entry loads its known look values and does not read an unknown key's value as a setting (count " +
                loaded.Count + ", presetA " + (a != null ? a.Preset : "none") + ", scaleA " +
                (a != null ? a.Scale.ToString("0.###", CultureInfo.InvariantCulture) : "none") +
                ", distanceA " + (a != null ? a.Distance.ToString("0.###", CultureInfo.InvariantCulture) : "none") +
                ", presetB " + (b != null ? b.Preset : "none") + ")");

            // Same flow as the game: the look memory loads the newer file, the song plays
            // with its saved look, a hand change saves again, and a fresh load must still
            // have the known value and every unknown key.
            var logs = new List<string>();
            var threw = string.Empty;
            var memory = new SongLookMemory(dir, logs.Add, null,
                delegate(string p, SongLookStore snapshot)
                {
                    string error;
                    SongLookStore.Save(p, snapshot, out error);
                });
            try
            {
                memory.Update("Song A", "Band", true);
                memory.NoteScaleChanged(0.42);
            }
            catch (Exception exception)
            {
                threw = exception.GetType().Name + ": " + exception.Message;
            }

            var afterSave = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            var reloaded = SongLookStore.Load(path);
            var ra = reloaded.Get(keyA);
            var rb = reloaded.Get(keyB);
            var kept = threw.Length == 0 && ra != null && rb != null &&
                       ra.Preset == "Large" && ra.HasScale &&
                       Math.Abs(ra.Scale - 0.42) < 0.001 && ra.HasDistance &&
                       Math.Abs(ra.Distance - 60.0) < 0.001 &&
                       rb.Preset == "Small" &&
                       afterSave.Contains("futureflag=ULTRA_LOOK_SECRET") &&
                       afterSave.Contains("futurelevel=9") &&
                       afterSave.Contains("futureb=keep-me");
            Program.Check(kept,
                "after a newer SongLooks load, a hand change and save keep every unknown per-song key and the other song's unknown key on reload " +
                "(threw " + (threw.Length > 0 ? threw : "no") +
                ", presetA " + (ra != null ? ra.Preset : "none") +
                ", scaleA " + (ra != null ? ra.Scale.ToString("0.###", CultureInfo.InvariantCulture) : "none") +
                ", futureflag " + afterSave.Contains("futureflag=ULTRA_LOOK_SECRET") +
                ", futurelevel " + afterSave.Contains("futurelevel=9") +
                ", futureb " + afterSave.Contains("futureb=keep-me") + ")");

            var logText = string.Join("\n", logs.ToArray());
            var noSecret = !logText.Contains("ULTRA_LOOK_SECRET") &&
                           !logText.Contains("futureflag") &&
                           !logText.Contains("futureb") &&
                           !logText.Contains("ULTRA_SECRET_FUTURE");
            Program.Check(noSecret,
                "loading and saving a newer SongLooks file never shows or logs an unknown key's value as a real setting (log lines " +
                logs.Count + ", no secret " + noSecret + ")");
        }

        private static void SongLooksVersionChecks(string root)
        {
            var dir = Path.Combine(root, "look-versions");
            Directory.CreateDirectory(dir);
            var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
            var newerPath = SongLookStore.FilePath(dir) + ".v2";
            var newerText = "# LiftoffLyrics song looks v2\n" +
                            "look\t" + keyA + "\tpreset=Medium\tscale=0.44\tfuturev2=keep-v2\n";
            File.WriteAllText(newerPath, newerText, new UTF8Encoding(false));
            var newerLoaded = SongLookStore.Load(newerPath);
            var na = newerLoaded.Get(keyA);
            string error;
            SongLookStore.Save(newerPath, newerLoaded, out error);
            var newerSaved = File.Exists(newerPath) ? File.ReadAllText(newerPath) : string.Empty;
            var newerOk = na != null && na.Preset == "Medium" && na.HasScale &&
                          Math.Abs(na.Scale - 0.44) < 0.001 &&
                          newerSaved.Contains("futurev2=keep-v2");
            Program.Check(newerOk,
                "a SongLooks file with a higher version header loads its known look values and keeps its unknown keys on save " +
                "(preset " + (na != null ? na.Preset : "none") +
                ", futurev2 " + newerSaved.Contains("futurev2=keep-v2") + ")");

            var lowerPath = SongLookStore.FilePath(dir) + ".v0";
            File.WriteAllText(lowerPath,
                "# LiftoffLyrics song looks v0\nlook\t" + keyA + "\tpreset=Large\n", new UTF8Encoding(false));
            var missingPath = SongLookStore.FilePath(dir) + ".none";
            File.WriteAllText(missingPath, "look\t" + keyA + "\tpreset=Large\n", new UTF8Encoding(false));
            var lowerOk = true;
            var lowerDetail = string.Empty;
            var paths = new[] { lowerPath, missingPath };
            for (var i = 0; i < paths.Length; i++)
            {
                try
                {
                    var store = SongLookStore.Load(paths[i]);
                    if (store == null || store.Count != 0)
                    {
                        lowerOk = false;
                        lowerDetail += " [count " + (store != null ? store.Count : -1) + "]";
                    }
                }
                catch (Exception exception)
                {
                    lowerOk = false;
                    lowerDetail += " [threw " + exception.GetType().Name + "]";
                }
            }

            Program.Check(lowerOk,
                "a lower or missing SongLooks version loads plain defaults with no crash and no wrong look values" + lowerDetail);
        }

        private static void SongLooksUnknownValueNotLoggedChecks(string root)
        {
            var dir = Path.Combine(root, "look-logs");
            Directory.CreateDirectory(dir);
            var path = SongLookStore.FilePath(dir);
            var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
            File.WriteAllText(path,
                SongLookStore.Header + "\nlook\t" + keyA + "\tpreset=Large\tfuture=DO_NOT_LOG_THIS\n",
                new UTF8Encoding(false));
            var logs = new List<string>();
            var saveThrew = false;
            var memory = new SongLookMemory(dir, logs.Add, null,
                delegate(string p, SongLookStore snapshot)
                {
                    try
                    {
                        string error;
                        SongLookStore.Save(p, snapshot, out error);
                    }
                    catch (Exception)
                    {
                        saveThrew = true;
                    }
                });
            memory.Update("Song A", "Band", true);
            memory.NoteDistanceChanged(70.0);
            var logText = string.Join("\n", logs.ToArray());
            var ok = !saveThrew && logs.Count > 0 &&
                     logText.Contains("Song A") &&
                     !logText.Contains("DO_NOT_LOG_THIS") &&
                     !logText.Contains("future=");
            Program.Check(ok,
                "a newer SongLooks load logs the song it applies but never logs an unknown key's value as a real setting (log lines " +
                logs.Count + ", no value " + !logText.Contains("DO_NOT_LOG_THIS") + ")");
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
    }
}
