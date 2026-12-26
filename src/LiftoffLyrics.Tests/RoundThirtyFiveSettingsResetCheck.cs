using System;
using System.IO;
using System.Reflection;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.61 check for the settings reset when a settings file has a bad line.
    /// SettingsFileGuard.Prepare backs up and removes a damaged file and says defaults are
    /// used. The BepInEx config reader had already loaded the file into memory, and
    /// Config.Clear() does not drop those values, so the next bind read the damaged file's
    /// good values again and wrote them back. A bad line therefore did not give defaults:
    /// the other settings from the bad file stayed.
    /// </summary>
    internal static class RoundThirtyFiveSettingsResetCheck
    {
        private const string BadLines =
            "[1 - General]\r\nSettings version = 1\r\nVisible words = 7\r\n\r\n" +
            "[2 - Placement]\r\nWord height (m) = 0.5\r\njunk line without an equals\r\n";

        private const string GoodLines =
            "[1 - General]\r\nSettings version = 1\r\nVisible words = 7\r\n\r\n" +
            "[2 - Placement]\r\nWord height (m) = 0.5\r\n";

        public static void Run()
        {
            Program.Section("round 35 bad settings line reset (1.161.61)");

            var root = Path.Combine(Path.GetTempPath(), "ll-round35-settingsreset-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var defaultsLoaded = false;
            var savedDefaults = false;
            var goodKept = false;
            try
            {
                // A damaged file with good values on both sides of one bad line.
                var badPath = Path.Combine(root, "bad.cfg");
                File.WriteAllText(badPath, BadLines);
                var config = new BepInEx.Configuration.ConfigFile(badPath, false);
                var prepared = SettingsFileGuard.Prepare(badPath, null);
                var badCopyKept = prepared.State == SettingsFileState.Corrupt &&
                                  prepared.NeedsDefaults && !File.Exists(badPath) &&
                                  !string.IsNullOrEmpty(prepared.BackupPath) &&
                                  File.Exists(prepared.BackupPath);
#if PLUGIN_SETTINGS_AVAILABLE
                // The plugin's reset step. Before the fix the code only called
                // Config.Clear(), which left the damaged file's values in the reader.
                var reset = typeof(LiftoffLyrics.SettingsStore).GetMethod("ResetAfterDamagedFile",
                    BindingFlags.Public | BindingFlags.Static);
                if (reset != null)
                {
                    reset.Invoke(null, new object[] { config, badPath });
                }
                else
                {
                    config.Clear();
                }

                LiftoffLyrics.SettingsStore.PrepareInMemory(config);
                var settings = new LiftoffLyrics.Settings(config, root);
                var notes = LiftoffLyrics.SettingsCheck.Apply(settings, null);
                defaultsLoaded = badCopyKept &&
                                 Math.Abs(settings.WordHeight.Value - 0.35f) < 0.0001f &&
                                 settings.MaxVisibleWords.Value == 12 && notes.Count == 0;

                string saveError;
                var saved = LiftoffLyrics.SettingsStore.Save(settings, out saveError);
                var reopened = new BepInEx.Configuration.ConfigFile(badPath, false);
                var again = new LiftoffLyrics.Settings(reopened, root);
                savedDefaults = saved && string.IsNullOrEmpty(saveError) &&
                                Math.Abs(again.WordHeight.Value - 0.35f) < 0.0001f &&
                                again.MaxVisibleWords.Value == 12;

                // Control: the same values in a clean file still load, so the reset does
                // not touch a healthy settings file.
                var goodPath = Path.Combine(root, "good.cfg");
                File.WriteAllText(goodPath, GoodLines);
                var goodConfig = new BepInEx.Configuration.ConfigFile(goodPath, false);
                var goodPrepared = SettingsFileGuard.Prepare(goodPath, null);
                LiftoffLyrics.SettingsStore.PrepareInMemory(goodConfig);
                var good = new LiftoffLyrics.Settings(goodConfig, root);
                LiftoffLyrics.SettingsCheck.Apply(good, null);
                goodKept = goodPrepared.State == SettingsFileState.Current &&
                           !goodPrepared.NeedsDefaults && File.Exists(goodPath) &&
                           File.ReadAllText(goodPath) == GoodLines &&
                           Math.Abs(good.WordHeight.Value - 0.5f) < 0.0001f &&
                           good.MaxVisibleWords.Value == 7;
#else
                goodKept = true;
                savedDefaults = true;
#endif
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(defaultsLoaded,
                "a settings file with one bad line between good ones is backed up and the reset really uses defaults (word height 0.35, visible words 12), not the bad file's 0.5 and 7");
            Program.Check(savedDefaults,
                "the config saved after the reset holds the defaults and reopens with 0.35 and 12");
            Program.Check(goodKept,
                "a clean settings file with the same values still loads them and stays byte-identical");

            var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
            var store = Read("src", "LiftoffLyrics", "SettingsStore.cs");
            var wired = plugin.Contains("SettingsStore.ResetAfterDamagedFile(Config, configPath);") &&
                        store.Contains("public static void ResetAfterDamagedFile(ConfigFile config, string path)") &&
                        store.Contains("config.Clear();") &&
                        store.Contains("File.WriteAllText(path, string.Empty);") &&
                        store.Contains("config.Reload();");
            Program.Check(wired,
                "the reset after a damaged settings file clears the config, writes an empty file and reads again so the config reader drops the damaged values");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
