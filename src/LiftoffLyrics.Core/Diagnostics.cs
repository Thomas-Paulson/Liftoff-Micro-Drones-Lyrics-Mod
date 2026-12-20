using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Result of one standing-rule check: measured pass, measured fail, or skipped.</summary>
    public enum RuleCheckState
    {
        Pass,
        Fail,
        Skipped
    }

    /// <summary>One short line for the F10 screen, the self-test log and logs\report.txt.</summary>
    public sealed class RuleCheck
    {
        public string Name = string.Empty;
        public RuleCheckState State;
        public string Detail = string.Empty;

        public string Verdict
        {
            get
            {
                if (State == RuleCheckState.Pass)
                {
                    return "PASS";
                }

                return State == RuleCheckState.Fail ? "FAIL" : "SKIPPED";
            }
        }

        public string Line
        {
            get { return Name + ": " + Detail + " - " + Verdict; }
        }
    }

    /// <summary>The standing-rule checks from one F10 run.</summary>
    public sealed class DiagnosticsResult
    {
        public readonly List<RuleCheck> Checks = new List<RuleCheck>();

        public int PassedCount
        {
            get { return Count(RuleCheckState.Pass); }
        }

        public int FailedCount
        {
            get { return Count(RuleCheckState.Fail); }
        }

        public int SkippedCount
        {
            get { return Count(RuleCheckState.Skipped); }
        }

        public string Summary
        {
            get
            {
                return Checks.Count.ToString(CultureInfo.InvariantCulture) + " checks: " +
                       PassedCount.ToString(CultureInfo.InvariantCulture) + " PASS, " +
                       FailedCount.ToString(CultureInfo.InvariantCulture) + " FAIL, " +
                       SkippedCount.ToString(CultureInfo.InvariantCulture) + " SKIPPED";
            }
        }

        public void Pass(string name, string detail)
        {
            Add(name, RuleCheckState.Pass, detail);
        }

        public void Fail(string name, string detail)
        {
            Add(name, RuleCheckState.Fail, detail);
        }

        public void Skip(string name, string reason)
        {
            Add(name, RuleCheckState.Skipped,
                string.IsNullOrEmpty(reason) ? "not measured in this run" : reason);
        }

        public void Add(string name, RuleCheckState state, string detail)
        {
            Checks.Add(new RuleCheck
            {
                Name = name ?? string.Empty,
                State = state,
                Detail = detail ?? string.Empty
            });
        }

        public void AddRange(DiagnosticsResult other)
        {
            if (other == null)
            {
                return;
            }

            for (var i = 0; i < other.Checks.Count; i++)
            {
                Checks.Add(other.Checks[i]);
            }
        }

        public string[] Lines()
        {
            var lines = new string[Checks.Count];
            for (var i = 0; i < Checks.Count; i++)
            {
                lines[i] = Checks[i].Line;
            }

            return lines;
        }

        private int Count(RuleCheckState state)
        {
            var count = 0;
            for (var i = 0; i < Checks.Count; i++)
            {
                if (Checks[i].State == state)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>
    /// 1.101.0: the full F10 report state. The game fills this in; the builder has no Unity
    /// and no game, so every field can be checked offline. Keep the values short and plain.
    /// </summary>
    public sealed class DiagnosticsReportFacts
    {
        public string Version = string.Empty;
        public string BepInExVersion = string.Empty;
        public string GameVersion = string.Empty;
        public string Platform = string.Empty;
        public string Vr = string.Empty;
        public string MusicSource = string.Empty;
        public string MusicState = string.Empty;
        public string Song = string.Empty;
        public string LyricFile = string.Empty;
        public string LyricMatch = string.Empty;
        public string Style = string.Empty;
        public string PlaybackRate = string.Empty;
        public string FrameRate = string.Empty;
        public string Offset = string.Empty;
        public string Line = string.Empty;
        public string CueTime = string.Empty;
        public int LivePhrases;
        public int WallWords;
        public int AirWords;
        public int HudWords;
        public int PlacedWords;
        public string LastError = string.Empty;
        public List<string> LogLines = new List<string>();
    }

    /// <summary>
    /// One short logs\report.txt for the control app and F10: version, platform and VR,
    /// music source and state, song, lyric file and match reason, offset, current line and
    /// cue time, live phrase and word counts, errors, warnings, last log lines and the same
    /// rule lines as F10. It overwrites the same file and never throws.
    /// </summary>
    public static class DiagnosticsReportFile
    {
        public const string FileName = "report.txt";

        public static string PathFor(string pluginFolder)
        {
            return Path.Combine(pluginFolder ?? string.Empty, "logs", FileName);
        }

        /// <summary>1.156.18: the report keeps at most the last 200 log lines and about 64 KB.</summary>
        public const int MaxLogLines = 200;
        public const int MaxReportBytes = 64 * 1024;

        /// <summary>1.101.0: the full report from a sample or live state. 1.156.18: machine
        /// details are scrubbed, the last 200 log lines are kept and the oldest lines are
        /// dropped first when the page would go over 64 KB.</summary>
        public static string BuildText(DiagnosticsReportFacts facts, DiagnosticsResult result, DateTime when)
        {
            if (facts == null)
            {
                facts = new DiagnosticsReportFacts();
            }

            var logs = facts.LogLines ?? new List<string>();
            var first = Math.Max(0, logs.Count - MaxLogLines);
            string text = string.Empty;
            for (var skip = 0; skip <= logs.Count - first; skip++)
            {
                var start = Math.Min(logs.Count, first + skip);
                text = BuildTextPage(facts, result, when, logs, start);
                if (Encoding.UTF8.GetByteCount(text) <= MaxReportBytes)
                {
                    return text;
                }
            }

            return TrimToBytes(text, MaxReportBytes);
        }

        private static string BuildTextPage(DiagnosticsReportFacts facts, DiagnosticsResult result,
            DateTime when, List<string> logs, int logStart)
        {
            var text = new StringBuilder(4096);
            text.Append("Liftoff Lyrics ");
            AppendSafe(text, facts.Version);
            text.AppendLine(" - report");
            text.Append("When: ").AppendLine(when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            text.Append("BepInEx version: ");
            AppendSafe(text, facts.BepInExVersion, true);
            text.AppendLine();
            text.Append("Game version: ");
            AppendSafe(text, facts.GameVersion, true);
            text.AppendLine();
            text.Append("Platform: ");
            AppendSafe(text, facts.Platform);
            text.AppendLine();
            text.Append("VR: ");
            AppendSafe(text, facts.Vr);
            text.AppendLine();
            text.Append("Music source: ");
            AppendSafe(text, facts.MusicSource);
            text.AppendLine();
            text.Append("Music state: ");
            AppendSafe(text, facts.MusicState);
            text.AppendLine();
            text.Append("Song: ");
            AppendSafe(text, facts.Song);
            text.AppendLine();
            text.Append("Lyric file: ");
            AppendSafe(text, facts.LyricFile);
            text.AppendLine();
            text.Append("Lyric match: ");
            AppendSafe(text, facts.LyricMatch);
            text.AppendLine();
            text.Append("Style: ");
            AppendSafe(text, facts.Style);
            text.AppendLine();
            text.Append("Playback rate: ");
            AppendSafe(text, facts.PlaybackRate);
            text.AppendLine();
            text.Append("Per-song offset: ");
            AppendSafe(text, facts.Offset);
            text.AppendLine();
            text.Append("Line: ");
            AppendSafe(text, facts.Line);
            text.AppendLine();
            text.Append("Cue time: ");
            AppendSafe(text, facts.CueTime);
            text.AppendLine();
            text.Append("Live phrases: ").Append(facts.LivePhrases).AppendLine();
            text.Append("Placed words: ").Append(facts.PlacedWords).AppendLine();
            text.Append("Word counts: wall ").Append(facts.WallWords)
                .Append(", air ").Append(facts.AirWords)
                .Append(", HUD ").Append(facts.HudWords).AppendLine();
            text.Append("Frame rate average: ");
            AppendSafe(text, facts.FrameRate);
            text.AppendLine();
            text.Append("Last error: ");
            AppendSafe(text, facts.LastError);
            text.AppendLine();

            var errors = new List<string>();
            var warnings = new List<string>();
            for (var i = logStart; i < logs.Count; i++)
            {
                var level = LogLevelOf(logs[i]);
                if (string.Equals(level, "Error", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(level, "Fatal", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add(logs[i]);
                }
                else if (string.Equals(level, "Warning", StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add(logs[i]);
                }
            }

            AppendLogGroup(text, "Recent errors", errors);
            AppendLogGroup(text, "Recent warnings", warnings);

            var shownLogs = logs.Count - logStart;
            if (shownLogs <= 0)
            {
                text.AppendLine("Last log lines: none");
            }
            else
            {
                text.Append("Last log lines: ").Append(shownLogs).AppendLine();
                for (var i = logStart; i < logs.Count; i++)
                {
                    AppendLogLine(text, logs[i]);
                }
            }

            if (result != null)
            {
                for (var i = 0; i < result.Checks.Count; i++)
                {
                    var check = result.Checks[i];
                    text.Append(ReportSanitizer.Sanitize(check.Name ?? string.Empty)).Append(": ")
                        .Append(ReportSanitizer.Sanitize(check.Detail ?? string.Empty)).Append(" - ")
                        .AppendLine(ReportSanitizer.Sanitize(check.Verdict ?? string.Empty));
                }

                text.AppendLine(ReportSanitizer.Sanitize(result.Summary ?? string.Empty));
            }
            else
            {
                text.AppendLine("no diagnostics result");
            }

            return text.ToString();
        }

        private static string TrimToBytes(string text, int maxBytes)
        {
            if (string.IsNullOrEmpty(text) || Encoding.UTF8.GetByteCount(text) <= maxBytes)
            {
                return text;
            }

            var bytes = Encoding.UTF8.GetBytes(text);
            var length = Math.Min(bytes.Length, maxBytes);
            while (length > 0 && length > maxBytes - 4 && (bytes[length] & 0xC0) == 0x80)
            {
                length--;
            }

            if (length > maxBytes - 4)
            {
                length = maxBytes - 4;
            }

            return Encoding.UTF8.GetString(bytes, 0, length) + "...";
        }

        private static string LogLevelOf(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return string.Empty;
            }

            var space = line.IndexOf(' ');
            if (space < 0)
            {
                return string.Empty;
            }

            var colon = line.IndexOf(':', space + 1);
            if (colon <= space + 1)
            {
                return string.Empty;
            }

            return line.Substring(space + 1, colon - space - 1).Trim();
        }

        private static void AppendLogGroup(StringBuilder text, string label, List<string> lines)
        {
            if (lines.Count == 0)
            {
                text.Append(label).AppendLine(": none");
                return;
            }

            text.Append(label).Append(": ").Append(lines.Count).AppendLine();
            for (var i = 0; i < lines.Count; i++)
            {
                AppendLogLine(text, lines[i]);
            }
        }

        private static void AppendLogLine(StringBuilder text, string line)
        {
            text.Append("  ");
            var clean = ReportSanitizer.Sanitize(line ?? string.Empty)
                .Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (clean.Length > ReportTextLimit)
            {
                clean = clean.Substring(0, ReportTextLimit - 3) + "...";
            }

            text.AppendLine(clean.Length > 0 ? clean : "(blank)");
        }

        /// <summary>The original short report signature, kept for existing callers and checks.</summary>
        public static string BuildText(DiagnosticsResult result, string version, string song,
            string source, string lastError, DateTime when)
        {
            var text = new StringBuilder(1024);
            text.Append("Liftoff Lyrics ").Append(version ?? string.Empty).AppendLine(" - report");
            text.Append("When: ").AppendLine(when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            text.Append("Song: ");
            AppendClean(text, song);
            text.AppendLine();
            text.Append("Source: ");
            AppendClean(text, source);
            text.AppendLine();
            text.Append("Last error: ");
            AppendClean(text, lastError);
            text.AppendLine();
            if (result != null)
            {
                for (var i = 0; i < result.Checks.Count; i++)
                {
                    var check = result.Checks[i];
                    text.Append(check.Name ?? string.Empty).Append(": ")
                        .Append(check.Detail ?? string.Empty).Append(" - ")
                        .AppendLine(check.Verdict);
                }

                text.AppendLine(result.Summary);
            }
            else
            {
                text.AppendLine("no diagnostics result");
            }

            return text.ToString();
        }

        public static bool Write(string pluginFolder, DiagnosticsResult result, string version,
            string song, string source, string lastError, DateTime when, out string path,
            out string error)
        {
            path = PathFor(pluginFolder);
            error = null;
            try
            {
                var text = BuildText(result, version, song, source, lastError, when);
                if (FileResilience.WriteAtomic(path, text, out error))
                {
                    return true;
                }

                return false;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary>1.101.0: write the full report with every F10 debugging field.</summary>
        public static bool Write(string pluginFolder, DiagnosticsReportFacts facts,
            DiagnosticsResult result, DateTime when, out string path, out string error)
        {
            path = PathFor(pluginFolder);
            error = null;
            try
            {
                var text = BuildText(facts, result, when);
                return FileResilience.WriteAtomic(path, text, out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public static string Read(string path, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    error = "report file path is empty";
                    return null;
                }

                if (!File.Exists(path))
                {
                    error = "report file not found";
                    return null;
                }

                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    return reader.ReadToEnd();
                }
            }
            catch (Exception exception)
            {
                error = ControlAppText.OneLine(exception.Message, 160);
                return null;
            }
        }

        private const int ReportTextLimit = 160;

        /// <summary>
        /// Append the same one-line text as ControlAppText.OneLine(value, 160), or "none"
        /// when it is empty. 1.78.0: no temporary builder or string for each field.
        /// </summary>
        private static void AppendSafe(StringBuilder text, string value, bool version = false)
        {
            AppendClean(text, ReportSanitizer.Sanitize(value ?? string.Empty, null, !version));
        }

        private static void AppendClean(StringBuilder text, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                text.Append("none");
                return;
            }

            var start = text.Length;
            var written = 0;
            var started = false;
            var pendingSpace = false;
            var hasMore = false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    if (started)
                    {
                        pendingSpace = true;
                    }

                    continue;
                }

                if (written >= ReportTextLimit)
                {
                    hasMore = true;
                    break;
                }

                if (pendingSpace)
                {
                    if (written >= ReportTextLimit)
                    {
                        hasMore = true;
                        break;
                    }

                    text.Append(' ');
                    written++;
                    pendingSpace = false;
                }

                if (written >= ReportTextLimit)
                {
                    hasMore = true;
                    break;
                }

                text.Append(c);
                written++;
                started = true;
            }

            if (!started)
            {
                text.Length = start;
                text.Append("none");
                return;
            }

            if (!hasMore)
            {
                return;
            }

            var keep = ReportTextLimit - 3;
            if (written > keep)
            {
                written = keep;
            }

            while (written > 0 && text[start + written - 1] == ' ')
            {
                written--;
            }

            text.Length = start + written;
            text.Append("...");
        }
    }
}
