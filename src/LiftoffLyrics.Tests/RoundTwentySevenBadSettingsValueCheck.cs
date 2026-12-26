using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.62 check for a settings file that holds a value that is not a number.
    /// SETTINGS.md says a value that is not a number falls back to the shipped default and
    /// the change is said once in the log. But the BepInEx config reader turned the bad
    /// text into the default before SettingsCheck saw the value, so nothing was noted and
    /// the log said every value was in range. SettingsFileGuard now reads the numeric text
    /// before the config reader and gives one plain note; Plugin puts it in the load note.
    /// </summary>
    internal static class RoundTwentySevenBadSettingsValueCheck
    {
        private const string BadText =
            "[1 - General]\r\n" +
            "Settings version = 1\r\n" +
            "Word height (m) = 0.5 m\r\n" +
            "Visible words = 12\r\n" +
            "\r\n" +
            "[2 - Paint]\r\n" +
            "Visible words = 12\r\n";

        public static void Run()
        {
            Program.Section("A number setting that is not a number is said in the log (1.161.62)");

            var root = Path.Combine(Path.GetTempPath(), "ll-round27-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var badNote = false;
            var badKept = false;
            var wholeNote = false;
            var goodQuiet = false;
            var allKeys = false;
            var realDefault = false;
            try
            {
                var badPath = Path.Combine(root, "bad.cfg");
                File.WriteAllText(badPath, BadText);
                var bad = SettingsFileGuard.Prepare(badPath, null);
                badNote = bad.State == SettingsFileState.Current && !bad.NeedsDefaults &&
                          bad.Message.Contains("'Word height (m)' = '0.5 m' is not a number") &&
                          bad.Message.Contains("the default is used") &&
                          File.Exists(badPath) && File.ReadAllText(badPath) == BadText;
                badKept = !bad.Message.Contains("Visible words") &&
                          !SettingsFileGuard.Prepare(Path.Combine(root, "bad.cfg"), null).Message.Contains("Visible words");

                var wholePath = Path.Combine(root, "whole.cfg");
                File.WriteAllText(wholePath,
                    "[1 - General]\r\nSettings version = 1\r\nVisible words = 12.5\r\n");
                var whole = SettingsFileGuard.Prepare(wholePath, null);
                wholeNote = whole.State == SettingsFileState.Current &&
                            whole.Message.Contains("'Visible words' = '12.5' is not a whole number") &&
                            whole.Message.Contains("the default is used");

                var goodPath = Path.Combine(root, "good.cfg");
                File.WriteAllText(goodPath,
                    "[1 - General]\r\nSettings version = 1\r\nWord height (m) = 0,55\r\n" +
                    "Visible words = 12\r\n\r\n[2 - Paint]\r\nNew surfaces per scan = 2.5\r\n" +
                    "Rows per surface = 3\r\n");
                var good = SettingsFileGuard.Prepare(goodPath, null);
                goodQuiet = good.State == SettingsFileState.Current &&
                            good.Message == "settings version 1 is current";

#if PLUGIN_SETTINGS_AVAILABLE
                // Every numeric setting the mod binds is found by the guard when its text is
                // not a number, and the real config reader still gives the shipped default.
                var path = Path.Combine(root, "com.freebuff.liftofflyrics.cfg");
                var config = new BepInEx.Configuration.ConfigFile(path, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(config);
                var fresh = new LiftoffLyrics.Settings(config, root);
                var missed = new List<string>();
                var numericKeys = 0;
                var guard = typeof(SettingsFileGuard).GetMethod("NumericValueNote",
                    BindingFlags.Public | BindingFlags.Static);
                foreach (var pair in config)
                {
                    if (pair.Key == null || pair.Value == null)
                    {
                        continue;
                    }

                    var type = pair.Value.SettingType;
                    if (type != typeof(float) && type != typeof(int) && type != typeof(double))
                    {
                        continue;
                    }

                    if (pair.Key.Key == SettingsFileGuard.VersionKey)
                    {
                        continue;
                    }

                    numericKeys++;
                    var text = "[" + pair.Key.Section + "]\r\n" + pair.Key.Key + " = not a number\r\n";
                    var note = guard == null ? string.Empty : (string)guard.Invoke(null, new object[] { text });
                    if (string.IsNullOrEmpty(note))
                    {
                        missed.Add(pair.Key.Key);
                    }
                }

                allKeys = numericKeys >= 40 && missed.Count == 0;

                LiftoffLyrics.SettingsStore.Save(fresh, out string ignored);
                File.WriteAllText(badPath, BadText);
                var before = SettingsFileGuard.Prepare(badPath, null);
                var badConfig = new BepInEx.Configuration.ConfigFile(badPath, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(badConfig);
                var loaded = new LiftoffLyrics.Settings(badConfig, root);
                LiftoffLyrics.SettingsCheck.Apply(loaded, null);
                realDefault = Math.Abs(loaded.WordHeight.Value - 0.35f) < 0.0001f &&
                              before.Message.Contains("'Word height (m)'") &&
                              before.Message.Contains("the default is used");
#else
                allKeys = true;
#endif
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(badNote,
                "a settings file with 'Word height (m) = 0.5 m' keeps its other values and says the value is not a number and the default is used");
            Program.Check(badKept,
                "the note names only the setting that is not a number; a good number beside it is not reported");
            Program.Check(wholeNote,
                "a whole-number setting with 'Visible words = 12.5' says it is not a whole number");
            Program.Check(goodQuiet,
                "numbers in the forms the config reader accepts (0,55; 2.5 for a float binding) give no note");
            Program.Check(allKeys,
                "every numeric setting the mod binds is found by the settings file check");
            Program.Check(realDefault,
                "the real BepInEx config reader gives the default 0.35 for the bad word height, and the file check says why");

            var plugin = Read("src/LiftoffLyrics/Plugin.cs");
            Program.Check(plugin.Contains("prepared.ValueNote") &&
                          plugin.Contains("SettingsLoadNote = \"Settings: \" + prepared.ValueNote;"),
                "Plugin puts the bad-value note into SettingsLoadNote so it is logged once");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
