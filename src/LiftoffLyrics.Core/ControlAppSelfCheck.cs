using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    public sealed class ControlSelfCheckItem
    {
        public string Name = string.Empty;
        public bool Passed;
        public string Detail = string.Empty;
    }

    public sealed class ControlSelfCheckResult
    {
        public bool Passed;
        public int Checks;
        public int Failures;
        public List<ControlSelfCheckItem> Items = new List<ControlSelfCheckItem>();

        public string ToText()
        {
            var sb = new StringBuilder();
            for (var i = 0; i < Items.Count; i++)
            {
                var item = Items[i];
                sb.Append(item.Passed ? "PASS  " : "FAIL  ");
                sb.Append(item.Name);
                if (!string.IsNullOrEmpty(item.Detail))
                {
                    sb.Append(": ").Append(item.Detail);
                }

                sb.AppendLine();
            }

            sb.Append(Checks.ToString()).Append(" checks, ").Append(Failures.ToString()).AppendLine(" failed.");
            return sb.ToString();
        }
    }

    /// <summary>
    /// Small self-check for the desktop control app. It runs on any OS without Windows,
    /// uses only temporary folders, and changes nothing in the game folder. 1.73.0.
    /// </summary>
    public static class ControlAppSelfCheck
    {
        public static ControlSelfCheckResult Run()
        {
            var result = new ControlSelfCheckResult();
            var root = Path.Combine(Path.GetTempPath(),
                "LiftoffLyricsControlSelfCheck-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                RunChecks(result, root);
            }
            catch (Exception exception)
            {
                Add(result, false, "self-check runs without an exception",
                    ControlAppText.OneLine(exception.Message));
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

            result.Passed = result.Failures == 0 && result.Checks > 0;
            return result;
        }

        private static void RunChecks(ControlSelfCheckResult result, string root)
        {
            // One-line text.
            var one = ControlAppText.OneLine("  first line\r\nsecond\tpart  ", 200);
            Add(result, one == "first line second part" && !one.Contains("\n") && !one.Contains("\r") &&
                       ControlAppText.OneLine("abcdef", 5) == "ab..." && ControlAppText.OneLine(null) == string.Empty,
                "one-line error text removes breaks and caps the length", one);

            // Paths with spaces and non-ASCII characters.
            var gameRoot = Path.Combine(root, "Liftoff Caf\u00e9 Game Folder");
            var pluginFolder = Path.Combine(Path.Combine(Path.Combine(gameRoot, "BepInEx"), "plugins"),
                "LiftoffLyrics");
            Directory.CreateDirectory(pluginFolder);
            File.WriteAllText(Path.Combine(pluginFolder, ControlAppPaths.PluginDllName), "stub");

            var beside = ControlAppPaths.FindPluginFolder(pluginFolder, null);
            Add(result, beside.Found && SamePath(beside.PluginFolder, pluginFolder),
                "finds the plugin folder beside the app in a path with spaces and non-ASCII text",
                beside.How);

            var gameBase = ControlAppPaths.FindPluginFolder(gameRoot, null);
            Add(result, gameBase.Found && SamePath(gameBase.PluginFolder, pluginFolder),
                "finds the plugin folder when the app sits in the game folder", gameBase.How);

            var bepBase = ControlAppPaths.FindPluginFolder(Path.Combine(gameRoot, "BepInEx"), null);
            Add(result, bepBase.Found && SamePath(bepBase.PluginFolder, pluginFolder),
                "finds the plugin folder when the app sits in BepInEx", bepBase.How);

            var pluginsBase = ControlAppPaths.FindPluginFolder(Path.Combine(Path.Combine(gameRoot, "BepInEx"), "plugins"), null);
            Add(result, pluginsBase.Found && SamePath(pluginsBase.PluginFolder, pluginFolder),
                "finds the plugin folder when the app sits in plugins", pluginsBase.How);

            var elsewhere = Path.Combine(root, "Some Other Place");
            Directory.CreateDirectory(elsewhere);
            var noRoot = ControlAppPaths.FindPluginFolder(elsewhere, null);
            Add(result, !noRoot.Found && !string.IsNullOrEmpty(noRoot.Message),
                "a missing plugin folder returns a short message instead of throwing",
                noRoot.Message);

            var withRoot = ControlAppPaths.FindPluginFolder(elsewhere, new[] { gameRoot });
            Add(result, withRoot.Found && SamePath(withRoot.PluginFolder, pluginFolder),
                "finds the plugin folder in the game folder when the app sits elsewhere",
                withRoot.How);

            var explicitFolder = ControlAppPaths.FromExplicitFolder(pluginFolder, elsewhere);
            Add(result, explicitFolder.Found && SamePath(explicitFolder.PluginFolder, pluginFolder),
                "accepts an explicit plugin folder path", explicitFolder.How);

            var missingExplicit = ControlAppPaths.FromExplicitFolder("no such folder \u00e9", elsewhere);
            Add(result, !missingExplicit.Found && !string.IsNullOrEmpty(missingExplicit.Message),
                "a bad explicit plugin folder returns a short message", missingExplicit.Message);

            Add(result,
                SamePath(ControlAppPaths.ControlFolder(pluginFolder), Path.Combine(pluginFolder, "control")) &&
                SamePath(ControlAppPaths.CommandsFolder(pluginFolder),
                    Path.Combine(Path.Combine(pluginFolder, "control"), "commands")) &&
                SamePath(ControlAppPaths.StatusPath(pluginFolder),
                    Path.Combine(Path.Combine(pluginFolder, "control"), "status.txt")) &&
                SamePath(ControlAppPaths.ReportPath(pluginFolder),
                    Path.Combine(Path.Combine(pluginFolder, "logs"), "report.txt")),
                "control, commands, status and report paths stay under the plugin folder", string.Empty);

            // Steam libraryfolders.vdf parsing.
            var vdf = "\"libraryfolders\"\r\n{\r\n" +
                      "\t\"0\"\r\n\t{\r\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\r\n\t}\r\n" +
                      "\t\"1\"\r\n\t{\r\n\t\t\"path\"\t\t\"D:\\\\Steam Library\\\\Caf\u00e9\"\r\n\t}\r\n" +
                      "\t\"2\"\t\t\"E:\\\\Old Games\"\r\n}\r\n";
            var libs = ControlAppPaths.ParseLibraryFoldersVdf(vdf);
            Add(result, libs.Count == 3 &&
                       libs[0] == "C:\\Program Files (x86)\\Steam" &&
                       libs[1] == "D:\\Steam Library\\Caf\u00e9" &&
                       libs[2] == "E:\\Old Games",
                "reads current and old Steam library folder paths with spaces and non-ASCII",
                libs.Count.ToString());

            // Status file reads: missing, valid, half-written, stale and bad.
            var statusFolder = Path.Combine(pluginFolder, "control");
            Directory.CreateDirectory(statusFolder);
            var statusPath = Path.Combine(statusFolder, "status.txt");
            const double now = 2000.0;
            var missing = ControlStatusReader.Read(statusPath, now);
            Add(result, missing.State == ControlStatusReadState.Missing && missing.Status == null,
                "a missing status file is reported as missing, not an error", missing.Message);

            var status = new ControlStatus
            {
                Version = "1.161.23",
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
                StatusMessage = "ready",
                TimingMode = "word timing",
                OffsetHint = "Length differs; align if line one is off."
            };
            var statusText = ControlProtocol.FormatStatus(status);
            var utf8 = new UTF8Encoding(false);
            File.WriteAllText(statusPath, statusText, utf8);
            var ok = ControlStatusReader.Read(statusPath, now);
            Add(result, ok.State == ControlStatusReadState.Ok && ok.Status != null &&
                       ok.Status.Song == "Artist - Song" && ok.Status.LyricLine == "first line" &&
                       ok.Status.TimingMode == "word timing" &&
                       ok.Status.OffsetHint == "Length differs; align if line one is off.",
                "a valid status file is read while the mod can still write it", ok.Message);

            File.WriteAllText(statusPath, statusText.Substring(0, statusText.Length / 2), utf8);
            var half = ControlStatusReader.Read(statusPath, now);
            Add(result, half.State == ControlStatusReadState.Invalid && half.Status == null,
                "a half-written status file is ignored and not partly applied", half.Message);

            File.WriteAllText(statusPath, string.Empty, utf8);
            var empty = ControlStatusReader.Read(statusPath, now);
            Add(result, empty.State == ControlStatusReadState.Invalid && empty.Status == null,
                "an empty status file is ignored", empty.Message);

            status.UpdatedUnix = 1000.0;
            File.WriteAllText(statusPath, ControlProtocol.FormatStatus(status), utf8);
            var stale = ControlStatusReader.Read(statusPath, now);
            Add(result, stale.State == ControlStatusReadState.Stale && stale.Status == null,
                "an old status file is reported as stale", stale.Message);

            status.UpdatedUnix = 9999.0;
            File.WriteAllText(statusPath, ControlProtocol.FormatStatus(status), utf8);
            var future = ControlStatusReader.Read(statusPath, now);
            Add(result, future.State == ControlStatusReadState.Stale && future.Status == null,
                "a status time far in the future is reported as stale", future.Message);

            var badProtocol = statusText.Replace("protocol=2", "protocol=9");
            File.WriteAllText(statusPath, badProtocol, utf8);
            var bad = ControlStatusReader.Read(statusPath, now);
            Add(result, bad.State == ControlStatusReadState.Invalid && bad.Status == null,
                "a status file with the wrong protocol is ignored", bad.Message);

            var emptyPath = ControlStatusReader.Read(string.Empty, now);
            Add(result, emptyPath.State == ControlStatusReadState.Missing &&
                       !string.IsNullOrEmpty(emptyPath.Message),
                "an empty status path is reported safely", emptyPath.Message);

            // Short report file: write, overwrite the same file, read, and missing.
            var rules = new DiagnosticsResult();
            rules.Pass("Word groups", "4 words cut 3 + 1");
            rules.Skip("Timing", "no song playing");
            string reportPath;
            string reportError;
            var reportWhen = new DateTime(2026, 12, 17, 12, 0, 0);
            var wroteReport = DiagnosticsReportFile.Write(pluginFolder, rules, "1.161.23",
                "Artist - Song", "Spotify", "none", reportWhen, out reportPath, out reportError);
            var reportText = File.Exists(reportPath) ? File.ReadAllText(reportPath) : string.Empty;
            Add(result, wroteReport && reportError == null &&
                       SamePath(reportPath, ControlAppPaths.ReportPath(pluginFolder)) &&
                       reportText.Contains("Liftoff Lyrics 1.161.23 - report") &&
                       reportText.Contains("Song: Artist - Song") &&
                       reportText.Contains("Source: Spotify") &&
                       reportText.Contains("Last error: none") &&
                       reportText.Contains("Word groups: 4 words cut 3 + 1 - PASS") &&
                       reportText.Contains("Timing: no song playing - SKIPPED"),
                "the report file carries version, song, source, last error and the rule lines",
                reportError);

            string secondPath;
            string secondError;
            var wroteAgain = DiagnosticsReportFile.Write(pluginFolder, rules, "1.161.23",
                "Other - Song", "Local file", "none", reportWhen, out secondPath, out secondError);
            var reportFiles = Directory.Exists(Path.Combine(pluginFolder, "logs"))
                ? Directory.GetFiles(Path.Combine(pluginFolder, "logs"), "report*.txt").Length
                : 0;
            string readError;
            var readText = DiagnosticsReportFile.Read(secondPath, out readError);
            Add(result, wroteAgain && secondError == null && reportFiles == 1 &&
                       readError == null && readText != null &&
                       readText.Contains("Song: Other - Song") &&
                       !readText.Contains("Song: Artist - Song"),
                "the report file is overwritten as one short file and can be read",
                readError);

            string missingError;
            var missingReport = DiagnosticsReportFile.Read(
                Path.Combine(pluginFolder, "logs", "missing-report.txt"), out missingError);
            Add(result, missingReport == null && !string.IsNullOrEmpty(missingError),
                "a missing report file returns a short error instead of throwing", missingError);
        }

        private static void Add(ControlSelfCheckResult result, bool passed, string name, string detail)
        {
            result.Checks++;
            if (!passed)
            {
                result.Failures++;
            }

            result.Items.Add(new ControlSelfCheckItem
            {
                Name = name,
                Passed = passed,
                Detail = ControlAppText.OneLine(detail, 160)
            });
        }

        private static bool SamePath(string left, string right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
            {
                return false;
            }

            var a = left.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var b = right.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
