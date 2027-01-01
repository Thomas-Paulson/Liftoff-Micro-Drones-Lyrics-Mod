using System;
using System.IO;
using System.Text;
#if PLUGIN_SETTINGS_AVAILABLE
using BepInEx.Configuration;
#endif
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.89 round 44: the "Rays per second" setting text against what the loader does.
    /// The config help said "Keep it between 1 and 4000" and the config rule allowed 1 to
    /// 4000, but the settings constructor raised every saved value under 100 to 600 for the
    /// dense scan. A player who lowered the surface scan cost on a heavy map to 60 got 600
    /// back with no note. The help text, the config rule and SETTINGS.md now name the real
    /// minimum of 100 and the lift to 600; the loader behaviour is unchanged.
    /// </summary>
    internal static class RoundFortyFourScanRateCheck
    {
        public static void Run()
        {
            Program.Section("round 44 rays-per-second help text against the loader (1.161.89)");

            var settingsSource = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var doc = Norm(Read("SETTINGS.md"));
            var rule = ConfigRules.RaysPerSecond;

            // The rule now names the range the loader really honours. Before the fix the
            // rule allowed 1 to 4000 and accepted 50, which the loader then raised to 600.
            double used;
            var lowRefused = rule.Check(50.0, out used);
            Program.Check(Math.Abs(rule.Min - 100.0) < 1e-9 && Math.Abs(rule.Max - 4000.0) < 1e-9 &&
                          Math.Abs(rule.Fallback - 600.0) < 1e-9 && lowRefused &&
                          Math.Abs(used - 100.0) < 1e-9 && rule.Range.Contains("100 to 4000"),
                "the Rays per second config rule allows 100 to 4000 with default 600 and refuses 50 (range '" +
                rule.Range + "', 50 refused " + lowRefused + ")");

            // The help text states the real range and the raise to 600, so a player who
            // lowers the scan cost knows 100 is the cheapest value that is kept.
            var bind = Between(settingsSource, "RaysPerSecond = config.Bind(", "CurveFlatness = config.Bind(");
            Program.Check(bind.Contains("Keep it between 100 and 4000.") &&
                          bind.Contains("Values under 100") && bind.Contains("are raised to 600") &&
                          !bind.Contains("between 1 and 4000"),
                "the settings help for Rays per second states the 100 to 4000 range and the raise to 600");

            Program.Check(doc.Contains("| Rays per second | 1 - General | 100 to 4000 | 600 |") &&
                          !doc.Contains("| Rays per second | 1 - General | 1 to 4000 | 600 |"),
                "SETTINGS.md lists the Rays per second range as 100 to 4000");

#if PLUGIN_SETTINGS_AVAILABLE
            // Real loader with saved files: 50 and 99 are raised to 600, 100 and 120 are
            // kept, and 5000 is put back to the 4000 limit. This proves the true minimum
            // is 100, which is what the help text and the rule now state.
            var dir = Path.Combine(Path.GetTempPath(), "ll-round44-scan-rate-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                float v50 = LoadRays(dir, "50");
                float v99 = LoadRays(dir, "99");
                float v100 = LoadRays(dir, "100");
                float v120 = LoadRays(dir, "120");
                float v5000 = LoadRays(dir, "5000");
                Program.Check(Math.Abs(v50 - 600f) < 0.01f && Math.Abs(v99 - 600f) < 0.01f &&
                              Math.Abs(v100 - 100f) < 0.01f && Math.Abs(v120 - 120f) < 0.01f &&
                              Math.Abs(v5000 - 4000f) < 0.01f,
                    "the loader raises 50 and 99 to 600, keeps 100 and 120, and limits 5000 to 4000 (" +
                    v50 + ", " + v99 + ", " + v100 + ", " + v120 + ", " + v5000 + ")");
            }
            finally
            {
                try
                {
                    Directory.Delete(dir, true);
                }
                catch (Exception)
                {
                }
            }
#else
            Program.Skip("BepInEx.dll 5.4 is not present; real Rays per second loader checks skipped");
#endif
        }

#if PLUGIN_SETTINGS_AVAILABLE
        private static float LoadRays(string dir, string valueText)
        {
            var path = Path.Combine(dir, "rays-" + valueText + ".cfg");
            File.WriteAllText(path,
                "[1 - General]\nSettings version = 1\nRays per second = " + valueText + "\n",
                new UTF8Encoding(false));
            var config = new ConfigFile(path, false);
            LiftoffLyrics.SettingsStore.PrepareInMemory(config);
            var settings = new LiftoffLyrics.Settings(config, dir);
            LiftoffLyrics.SettingsCheck.Apply(settings, null);
            return settings.RaysPerSecond.Value;
        }
#endif

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
